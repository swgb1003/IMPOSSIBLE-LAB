using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace ImpossibleLab
{
    /// <summary>
    /// 組み立ての演出（2026-12-16、利用者の希望で派手さを優先。D-102）。
    /// 試作品は最後まで隠しておき、仕上げの光と同時に出す（同じ日の利用者の希望）。
    /// 起動：アームが構え、工具の先から発明台の中央へ小さな稲妻が走り、中央に光の玉が生まれる。うなりが高まる。
    /// 部品ごと：左右のアームが交互に振り下ろし、工具の先から光の玉へ稲妻が落ちて火花が散る。打つたびに玉が大きく明るくなる。
    /// 仕上げ：光の輪が試作品の現れる高さまで下から上へなぞり、両腕の稲妻が玉に集まって玉が一気にふくらむ。
    /// 視界全体が青白く光り、いちばん明るい瞬間に試作品を出す。光が引くと青白く光った試作品が立っていて、一回転して正面に戻る。
    /// 見た目と音だけで、組み立ての結果は変えない。設定の「明滅：止める」のときは使わない（LabApp が判断する）。
    /// 音は素材ファイルを使わずコードで作る（LabFx と同じ。ライセンスの確認が不要）。
    /// </summary>
    public sealed class BuildShow : MonoBehaviour
    {
        // ---- 調整値 ----
        const float CockShoulder = -18f, CockElbow = -30f;   // 構え（工具を引いて上げる）
        const float StrikeShoulder = 14f, StrikeElbow = 22f; // 振り下ろし（工具を発明台へ向ける）
        // 研究所は白く明るいので、加算で光らせると背景に溶けて見えない（2026-12-16 の撮影で確認）。
        // 稲妻は「外側の淡い青・濃い青・白い芯」の3層を普通の半透明で重ね、白い背景の上でも形が読めるようにする
        static readonly Color[] BoltColors = { new Color(0.30f, 0.62f, 1f, 0.28f), new Color(0.18f, 0.50f, 1f, 0.92f), new Color(1f, 1f, 1f, 1f) };
        static readonly float[] BoltWidths = { 0.15f, 0.05f, 0.017f };
        static readonly Color FlashColor = new Color(0.45f, 0.72f, 1f, 1f);
        static readonly Color GlowColor = new Color(0.55f, 0.82f, 1f, 0.85f);
        static readonly Color CoreOuter = new Color(0.15f, 0.45f, 1f, 0.9f), CoreInner = new Color(0.8f, 0.92f, 1f, 1f);
        // 視界全体の光：真っ白の手前の青白さで、短く（VR で目の前がすべて真っ白になると強すぎる）
        static readonly Color WhiteoutColor = new Color(0.86f, 0.94f, 1f, 0.85f);
        const float WhiteoutRise = 0.1f, WhiteoutHold = 0.06f, WhiteoutFall = 0.55f;

        LabApp _app;
        Transform _display;
        Material _line, _soft, _hot;
        ParticleSystem _sparks, _glows;
        Light _light;
        float _lightPeak, _lightFrom, _lightLen;
        LineRenderer _ring;
        AudioSource _audio;
        AudioClip _charge, _boom, _chord;
        readonly AudioClip[] _zaps = new AudioClip[3];
        readonly List<Arm> _arms = new List<Arm>();
        readonly List<Bolt> _bolts = new List<Bolt>();
        readonly List<GameObject> _hotObjects = new List<GameObject>();
        bool _driving, _prepared;
        ScreenFader _fader;
        // 試作品の現れる範囲（隠す前に測る）と、中央の光の玉
        Bounds _target;
        Vector3 _core;
        bool _coreOn;
        float _coreLevel, _corePulse, _coreBoost = 1f, _coreMax = 0.3f, _nextCrackle;
        // 隠している試作品の描画（側面カバーや部品のつなぎ目は「部品」の外にあるので、部品を隠すだけでは残る）
        readonly List<Renderer> _concealed = new List<Renderer>();
        // 光の玉の芯（白）と殻（青）。粒のにじみだけではぼやけて、白い研究所の中で見えにくかった（撮影で確認）
        MeshRenderer _coreIn, _coreShell;
        MaterialPropertyBlock _coreMpb;

        sealed class Arm
        {
            public Transform Shoulder, Elbow, Tip;
            public Quaternion ElbowRest;
            public float SSign = 1f, ESign = 1f;
            public float S, E, SVel, EVel, ST, ET, Smooth = 0.12f;
        }

        sealed class Bolt
        {
            public LineRenderer[] Layers;
            public Transform From;
            public Vector3 A, B;
            public float Start, Until, NextJitter, Width;
            public bool Busy;
            public readonly Vector3[] Points = new Vector3[17];
        }

        /// <summary>演出に使う素材とアームがそろっているか。</summary>
        public bool Ready => _line != null && _soft != null && _arms.Count > 0 && _display != null;

        public void Init(LabApp app)
        {
            _app = app;
            _display = app.DisplayPoint;
            _fader = app.Fader;
            var assets = app.Assets;
            if (assets != null && assets.RainParticle != null)
            {
                // 粒の素材（頂点の色を使う・半透明）を写して使う。シェーダーは既存の素材と同じなので、Quest のビルドでも外れない
                _line = Front(new Material(assets.RainParticle) { name = "FxBolt" });
                _line.SetTexture("_BaseMap", null);
                _soft = Front(new Material(assets.RainParticle) { name = "FxSpark" });
                var tex = assets.LensGlow != null && assets.LensGlow.HasProperty("_BaseMap") ? assets.LensGlow.GetTexture("_BaseMap") : null;
                if (tex != null) _soft.SetTexture("_BaseMap", tex);
            }
            if (assets != null && assets.LensGlow != null)
            {
                // 部品が青白く光って現れるときの重ね（普通の半透明・頂点の色を使わない）
                _hot = Front(new Material(assets.LensGlow) { name = "FxHot" });
                _hot.SetTexture("_BaseMap", null);
                _hot.SetFloat("_Cull", 2f);
            }
            if (app.RobotArmJoints != null)
                foreach (var j in app.RobotArmJoints)
                {
                    if (j == null) continue;
                    var elbow = j.Find("ARM_Fore") ?? j.Find("Elbow");
                    if (elbow == null) continue;
                    _arms.Add(new Arm { Shoulder = j, Elbow = elbow, ElbowRest = elbow.localRotation });
                }
            if (_soft != null) { _sparks = MakeSparks(); _glows = MakeGlows(); }
            var lg = new GameObject("FxFlashLight");
            lg.transform.SetParent(transform, false);
            _light = lg.AddComponent<Light>();
            _light.type = LightType.Point; _light.range = 2.6f; _light.color = FlashColor; _light.intensity = 0f;
            _light.shadows = LightShadows.None; _light.enabled = false;
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false; _audio.spatialBlend = 0f; _audio.volume = 0.45f;
            for (int i = 0; i < _zaps.Length; i++) _zaps[i] = Zap("zap" + i, 11 + i * 7);
            _charge = Charge("charge", 1.0f);
            _boom = Boom("boom");
            _chord = Chord("done", new[] { 523f, 784f, 1047f, 1568f }, 0.09f);
        }

        /// <summary>普通の半透明で、ガラスの筒より後に描く（筒の向こうでも稲妻が隠れない）。</summary>
        static Material Front(Material m)
        {
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetColor("_BaseColor", Color.white);
            m.renderQueue = (int)RenderQueue.Transparent + 10;
            return m;
        }

        // ================= 流れ（LabApp.BuildRoutine から呼ぶ） =================

        /// <summary>
        /// 試作品の現れる範囲を測る。試作品を隠す前（組み立てた直後で、全部の部品が見えているとき）に呼ぶ。
        /// 光の玉はこの範囲の真ん中に浮かべ、仕上げの光の輪はこの範囲をなぞる。
        /// </summary>
        public void Measure(Transform view)
        {
            if (_display == null) return;
            var b = view != null ? BoundsOf(view) : new Bounds();
            if (b.size.sqrMagnitude < 1e-4f) b = new Bounds(_display.position + Vector3.up * 0.3f, Vector3.one * 0.5f);
            _target = b;
            _core = b.center;
            _coreMax = Mathf.Clamp(Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) * 0.5f, 0.25f, 0.5f);
        }

        /// <summary>試作品の描画をすべて止める（仕上げの光の瞬間か、End で戻す）。</summary>
        public void Conceal(Transform view)
        {
            Unconceal();
            if (view == null) return;
            foreach (var r in view.GetComponentsInChildren<Renderer>(true))
                if (r.enabled) { r.enabled = false; _concealed.Add(r); }
        }

        void Unconceal()
        {
            foreach (var r in _concealed) if (r != null) r.enabled = true;
            _concealed.Clear();
        }

        /// <summary>起動：アームが構え、工具の先から中央へ小さな稲妻が走り、光の玉が生まれる。うなりが高まる。</summary>
        public IEnumerator Charge(float seconds, Func<bool> skip)
        {
            Prepare();
            _driving = true;
            if (_target.size.sqrMagnitude < 1e-4f) Measure(null);
            _coreOn = true; _coreLevel = 0f; _corePulse = 0f; _coreBoost = 1f;
            Play(_charge, 0.9f);
            foreach (var a in _arms) Pose(a, CockShoulder, CockElbow, 0.3f);
            float t0 = Time.time, next = 0f;
            while (Time.time - t0 < seconds)
            {
                if (skip()) yield break;
                float k = (Time.time - t0) / seconds;
                _coreLevel = 0.12f * k;
                if (Time.time >= next)
                {
                    var a = _arms[Random.Range(0, _arms.Count)];
                    Fire(a.Tip, _core + Random.insideUnitSphere * 0.05f, 0.06f + 0.08f * k, 0.5f + 0.6f * k);
                    Flash(_core, 0.1f + 0.35f * k, 0.12f);
                    if (k > 0.5f) Sparks(_core, 4 + (int)(10 * k), Vector3.up, 0.8f, 2.2f);
                    next = Time.time + Mathf.Lerp(0.16f, 0.04f, k);
                }
                yield return null;
            }
        }

        /// <summary>次の部品の前：当てる側のアームが振り下ろし、反対のアームは構える。</summary>
        public void WindUp(int i)
        {
            if (!Ready) return;
            for (int k = 0; k < _arms.Count; k++)
            {
                if (k == i % _arms.Count) Pose(_arms[k], StrikeShoulder, StrikeElbow, 0.05f);
                else Pose(_arms[k], CockShoulder, CockElbow, 0.14f);
            }
        }

        /// <summary>部品 i 個目（全部で total 個）：工具の先から光の玉へ稲妻、火花、光、ジジッという音。玉が大きく明るくなる。</summary>
        public void Strike(int i, int total)
        {
            if (!Ready) return;
            var a = _arms[i % _arms.Count];
            _coreOn = true;
            _coreLevel = 0.12f + 0.88f * Mathf.Clamp01(i / (float)Mathf.Max(1, total));
            _corePulse = 1f;
            float r = CoreSize() * 0.5f;
            var from = a.Tip.position;
            var hit = _core + (from - _core).normalized * r * 0.6f;
            Fire(a.Tip, hit, 0.3f, 1.2f);
            Fire(a.Tip, hit + Random.insideUnitSphere * 0.05f, 0.22f, 0.7f);
            for (int b = 0; b < 3; b++)
            {
                var p = Vector3.Lerp(from, hit, Random.Range(0.3f, 0.85f));
                Fire(null, p + Random.onUnitSphere * Random.Range(0.15f, 0.35f), 0.14f, 0.5f, p);
            }
            Sparks(hit, 60, (hit - from).normalized * 0.6f + Vector3.up * 0.8f, 1.6f, 4.5f);
            Flash(_core, CoreSize() * 3f, 0.18f);
            LightUp(_core, 9f, 0.22f);
            Play(_zaps[Random.Range(0, _zaps.Length)], 0.95f);
        }

        /// <summary>
        /// 仕上げ：光の輪が下から上へなぞり、両腕の稲妻が光の玉に集まって玉がふくらむ。視界全体が青白く光り、
        /// いちばん明るい瞬間に reveal で試作品を出す。光が引くあいだに、青白く光った試作品が一回転して正面に戻る。
        /// </summary>
        public IEnumerator Finale(Transform view, Func<bool> skip, Action reveal)
        {
            if (!Ready || view == null) { Unconceal(); reveal?.Invoke(); yield break; }
            var b = _target;
            foreach (var a in _arms) Pose(a, StrikeShoulder, StrikeElbow, 0.08f);
            Play(_charge, 0.6f);
            float t0 = Time.time, nextBolt = 0f, nextZap = 0f, nextSpark = 0f;
            const float sweep = 0.75f;
            float radius = Mathf.Max(b.extents.x, b.extents.z) * 1.25f + 0.05f;
            // 玉は、試作品の大きさくらいまでふくらむ
            float grow = Mathf.Max(1.5f, Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) * 1.1f / Mathf.Max(0.05f, CoreSize()));
            _ring.enabled = true;
            int side = 0;
            while (Time.time - t0 < sweep)
            {
                if (skip()) { _ring.enabled = false; yield break; }
                float k = (Time.time - t0) / sweep;
                _coreBoost = Mathf.Lerp(1f, grow * 0.7f, k * k);
                SetRing(new Vector3(b.center.x, Mathf.Lerp(b.min.y - 0.03f, b.max.y + 0.03f, k), b.center.z), radius, 1f - 0.4f * k);
                if (Time.time >= nextBolt)
                {
                    float r = CoreSize() * 0.5f;
                    foreach (var a in _arms) Fire(a.Tip, _core + (a.Tip.position - _core).normalized * r * 0.7f + Random.insideUnitSphere * r * 0.3f, 0.12f, 1f);
                    var extra = _arms[side++ % _arms.Count];
                    Fire(extra.Tip, _core + Random.insideUnitSphere * r * 0.5f, 0.08f, 0.6f);
                    LightUp(_core, 6f, 0.1f);
                    nextBolt = Time.time + 0.06f;
                }
                if (Time.time >= nextSpark) { Sparks(_core + Random.onUnitSphere * CoreSize() * 0.5f, 18, Vector3.up, 1.2f, 3.5f); nextSpark = Time.time + 0.1f; }
                if (Time.time >= nextZap) { Play(_zaps[Random.Range(0, _zaps.Length)], 0.6f); nextZap = Time.time + 0.13f; }
                yield return null;
            }
            _ring.enabled = false;

            // 視界全体が青白く光る（上がる）
            float w0 = Time.time;
            while (Time.time - w0 < WhiteoutRise)
            {
                if (skip()) { SetWhiteout(0f); yield break; }
                float k = (Time.time - w0) / WhiteoutRise;
                _coreBoost = Mathf.Lerp(grow * 0.7f, grow, k);
                SetWhiteout(k * k);
                yield return null;
            }
            // いちばん明るい瞬間に試作品を出す
            SetWhiteout(1f);
            _coreOn = false;
            ShowCoreBalls(false);
            Unconceal();
            reveal?.Invoke();
            Hot(view, 1.3f, 1f);
            LightUp(b.center, 16f, 0.6f);
            Sparks(b.center, 260, Vector3.up * 0.4f, 2f, 6.5f, radial: true);
            Play(_boom, 1f);
            Play(_chord, 0.7f);
            foreach (var a in _arms) Pose(a, 0f, 0f, 0.35f);

            // 光が引くあいだに一回転（最後は正面に戻る）
            const float spin = 1.3f;
            float s0 = Time.time;
            var baseRot = _display.rotation;
            while (Time.time - s0 < spin)
            {
                if (skip()) break;
                float t = Time.time - s0;
                float fall = Mathf.Clamp01((t - WhiteoutHold) / WhiteoutFall);
                SetWhiteout((1f - fall) * (1f - fall));
                float k = t / spin;
                float e = 1f - Mathf.Pow(1f - k, 3f);
                view.rotation = baseRot * Quaternion.Euler(0f, 360f * e, 0f);
                yield return null;
            }
            SetWhiteout(0f);
            view.rotation = baseRot;
        }

        /// <summary>視界全体の青白い光（0〜1）。暗転の板を使う（Quest のカメラの直前にあり、録画もこれを写す）。</summary>
        void SetWhiteout(float k)
        {
            if (_fader == null) return;
            var c = WhiteoutColor; c.a *= Mathf.Clamp01(k);
            _fader.SetFlash(c);
        }

        float CoreSize() => Mathf.Lerp(0.08f, _coreMax, _coreLevel) * (1f + 0.45f * _corePulse) * _coreBoost;

        /// <summary>演出を終える（飛ばしたときも）。稲妻・光の輪・光の玉・視界の光を消し、アームを元の姿勢に戻す。</summary>
        public void End()
        {
            foreach (var bo in _bolts) { bo.Busy = false; foreach (var l in bo.Layers) l.enabled = false; }
            if (_ring != null) _ring.enabled = false;
            if (_light != null) { _light.enabled = false; _lightPeak = 0f; }
            foreach (var go in _hotObjects) if (go != null) Destroy(go);
            _hotObjects.Clear();
            _coreOn = false; _coreLevel = 0f; _corePulse = 0f; _coreBoost = 1f;
            ShowCoreBalls(false);
            SetWhiteout(0f);
            Unconceal();
            foreach (var a in _arms)
            {
                a.S = a.E = a.ST = a.ET = a.SVel = a.EVel = 0f;
                a.Shoulder.localRotation = Quaternion.identity;
                a.Elbow.localRotation = a.ElbowRest;
            }
            _driving = false;
        }

        // ================= 準備 =================

        /// <summary>工具の先の位置と、腕を発明台へ向ける回転の向きを、最初の 1 回だけ求める。</summary>
        void Prepare()
        {
            if (_prepared) return;
            _prepared = true;
            var target = _display.position + Vector3.up * 0.3f;
            foreach (var a in _arms)
            {
                a.Shoulder.localRotation = Quaternion.identity;
                a.Elbow.localRotation = a.ElbowRest;
                a.Tip = FindTip(a);
                a.SSign = TowardSign(a.Shoulder, Quaternion.identity, a.Tip, target);
                a.ESign = TowardSign(a.Elbow, a.ElbowRest, a.Tip, target);
                a.Shoulder.localRotation = Quaternion.identity;
                a.Elbow.localRotation = a.ElbowRest;
            }
            _ring = NewLine("FxSweepRing", 48, true, 3);
            _ring.widthMultiplier = 0.04f;
            if (_hot != null)
            {
                _coreMpb = new MaterialPropertyBlock();
                _coreShell = CoreBall("FxCoreShell", new Color(0.2f, 0.5f, 1f, 0.6f), 5);
                _coreIn = CoreBall("FxCoreIn", Color.white, 6);
            }
        }

        MeshRenderer CoreBall(string name, Color c, int order)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = _hot;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.sortingOrder = order; // 殻を先に、白い芯をその上に描く
            _coreMpb.SetColor("_BaseColor", c);
            r.SetPropertyBlock(_coreMpb);
            r.enabled = false;
            return r;
        }

        void ShowCoreBalls(bool on)
        {
            if (_coreIn != null) _coreIn.enabled = on;
            if (_coreShell != null) _coreShell.enabled = on;
        }

        /// <summary>
        /// 工具の先：前腕のメッシュの範囲（読み書きの許可が要らない bounds）の角のうち、いちばん低く、肩からいちばん遠い所。
        /// 腕の幅の向きは真ん中に取る。プリミティブの腕（モデルがないとき）は Tool の球を使う。
        /// </summary>
        static Transform FindTip(Arm a)
        {
            var tool = a.Elbow.Find("Tool");
            if (tool != null) return tool;
            var go = new GameObject("FxArmTip").transform;
            go.SetParent(a.Elbow, false);
            var mf = a.Elbow.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return go;
            var bb = mf.sharedMesh.bounds;
            var ext = bb.extents;
            int lateral = ext.x <= ext.y && ext.x <= ext.z ? 0 : ext.y <= ext.z ? 1 : 2;
            int a1 = (lateral + 1) % 3, a2 = (lateral + 2) % 3;
            float best = float.MinValue;
            Vector3 bestLocal = bb.center;
            foreach (float s1 in new[] { -1f, 1f })
                foreach (float s2 in new[] { -1f, 1f })
                {
                    var p = bb.center;
                    p[a1] += s1 * ext[a1];
                    p[a2] += s2 * ext[a2];
                    var w = a.Elbow.TransformPoint(p);
                    var flat = w - a.Shoulder.position; flat.y = 0f;
                    float score = -w.y * 2f + flat.magnitude;
                    if (score > best) { best = score; bestLocal = p; }
                }
            go.localPosition = bestLocal;
            return go;
        }

        /// <summary>関節を X 軸まわりに少し回し、工具の先が発明台へ近づく向きを +1／-1 で返す。</summary>
        static float TowardSign(Transform joint, Quaternion rest, Transform tip, Vector3 target)
        {
            joint.localRotation = rest;
            float d0 = Vector3.Distance(tip.position, target);
            joint.localRotation = rest * Quaternion.Euler(8f, 0f, 0f);
            float d1 = Vector3.Distance(tip.position, target);
            joint.localRotation = rest;
            return d1 < d0 ? 1f : -1f;
        }

        static void Pose(Arm a, float s, float e, float smooth) { a.ST = s; a.ET = e; a.Smooth = smooth; }

        // ================= 毎フレーム =================

        void Update()
        {
            if (_driving)
                foreach (var a in _arms)
                {
                    a.S = Mathf.SmoothDamp(a.S, a.ST, ref a.SVel, a.Smooth);
                    a.E = Mathf.SmoothDamp(a.E, a.ET, ref a.EVel, a.Smooth);
                    a.Shoulder.localRotation = Quaternion.Euler(a.S * a.SSign, 0f, 0f);
                    a.Elbow.localRotation = a.ElbowRest * Quaternion.Euler(a.E * a.ESign, 0f, 0f);
                }
            float now = Time.time;
            if (_coreOn) UpdateCore(now);
            foreach (var bo in _bolts)
            {
                if (!bo.Busy) continue;
                if (now >= bo.Until) { bo.Busy = false; foreach (var l in bo.Layers) l.enabled = false; continue; }
                if (bo.From != null) bo.A = bo.From.position;
                if (now >= bo.NextJitter) { Jag(bo); bo.NextJitter = now + 0.035f; }
                float k = (now - bo.Start) / Mathf.Max(0.01f, bo.Until - bo.Start);
                float fade = k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f;
                float flick = Random.Range(0.6f, 1f);
                for (int li = 0; li < bo.Layers.Length; li++)
                {
                    var l = bo.Layers[li];
                    l.widthMultiplier = BoltWidths[li] * bo.Width * flick;
                    var c = BoltColors[li]; c.a *= fade;
                    l.startColor = l.endColor = c;
                    l.SetPositions(bo.Points);
                }
            }
            if (_light != null && (_light.enabled || _coreOn))
            {
                float k = (now - _lightFrom) / Mathf.Max(0.01f, _lightLen);
                float flash = k >= 1f ? 0f : _lightPeak * (1f - k) * (1f - k);
                if (k >= 1f) _lightPeak = 0f;
                // 光の玉が出ているあいだは、玉の明るさの分だけ光らせておく
                float glow = _coreOn ? 1.5f + 4f * _coreLevel : 0f;
                if (_coreOn) _light.transform.position = _core;
                _light.intensity = Mathf.Max(flash, glow);
                _light.enabled = _light.intensity > 0.01f;
            }
        }

        /// <summary>光の玉：外側の青と白い芯の、短く消える光を毎フレーム重ねて揺らがせ、表面から小さな稲妻を散らす。</summary>
        void UpdateCore(float now)
        {
            _corePulse = Mathf.MoveTowards(_corePulse, 0f, Time.deltaTime * 4f);
            float size = CoreSize();
            float life = Mathf.Max(0.09f, Time.deltaTime * 2.5f); // コマが遅くても途切れない
            Flash(_core + Random.insideUnitSphere * size * 0.05f, size * Random.Range(2.2f, 2.6f), life, CoreOuter);
            Flash(_core, size * Random.Range(1.0f, 1.2f), life * 0.8f, CoreInner);
            if (_coreIn != null)
            {
                ShowCoreBalls(true);
                _coreIn.transform.position = _coreShell.transform.position = _core;
                _coreIn.transform.localScale = Vector3.one * size * 0.5f * Random.Range(0.92f, 1.08f);
                _coreShell.transform.localScale = Vector3.one * size * 0.78f * Random.Range(0.9f, 1.12f);
            }
            if (now >= _nextCrackle)
            {
                var from = _core + Random.onUnitSphere * size * 0.25f;
                Fire(null, _core + Random.onUnitSphere * size * Random.Range(0.8f, 1.5f), 0.07f, 0.3f + 0.4f * _coreLevel, from);
                _nextCrackle = now + Mathf.Lerp(0.16f, 0.05f, _coreLevel) / Mathf.Max(1f, _coreBoost * 0.6f);
            }
        }

        // ================= 稲妻 =================

        /// <summary>稲妻を出す。from があれば毎フレームその位置から（動く工具の先に付いていく）。</summary>
        void Fire(Transform from, Vector3 to, float seconds, float width, Vector3? fromPoint = null)
        {
            var bo = FreeBolt();
            bo.From = from;
            bo.A = from != null ? from.position : fromPoint ?? to;
            bo.B = to;
            bo.Start = Time.time;
            bo.Until = Time.time + seconds;
            bo.NextJitter = 0f;
            bo.Width = width;
            bo.Busy = true;
            Jag(bo);
            // 太さと色もここで入れる（入れないと、出したコマだけ LineRenderer の初めの値＝幅 1 m の白で描かれる）
            for (int li = 0; li < bo.Layers.Length; li++)
            {
                var l = bo.Layers[li];
                l.widthMultiplier = BoltWidths[li] * width;
                l.startColor = l.endColor = BoltColors[li];
                l.SetPositions(bo.Points);
                l.enabled = true;
            }
        }

        Bolt FreeBolt()
        {
            foreach (var b in _bolts) if (!b.Busy) return b;
            if (_bolts.Count >= 24)
            {
                // いちばん早く終わるものを使い回す
                Bolt oldest = _bolts[0];
                foreach (var b in _bolts) if (b.Until < oldest.Until) oldest = b;
                return oldest;
            }
            var nb = new Bolt { Layers = new[] { NewLine("FxBoltOuter", 17, false, 0), NewLine("FxBoltGlow", 17, false, 1), NewLine("FxBoltCore", 17, false, 2) } };
            _bolts.Add(nb);
            return nb;
        }

        /// <summary>中点をずらしていく折れ線（17 点）。両端は動かさない。</summary>
        static void Jag(Bolt bo)
        {
            var p = bo.Points;
            int n = p.Length - 1;
            p[0] = bo.A; p[n] = bo.B;
            var dir = bo.B - bo.A;
            float len = dir.magnitude;
            var axis = len > 1e-4f ? dir / len : Vector3.up;
            var u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var v = Vector3.Cross(axis, u);
            float amp = len * 0.16f;
            for (int step = n; step > 1; step /= 2, amp *= 0.5f)
                for (int i = 0; i < n; i += step)
                {
                    int m = i + step / 2;
                    var mid = (p[i] + p[i + step]) * 0.5f;
                    p[m] = mid + (u * Random.Range(-1f, 1f) + v * Random.Range(-1f, 1f)) * amp;
                }
        }

        LineRenderer NewLine(string name, int count, bool loop, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = _line;
            lr.positionCount = count;
            lr.loop = loop;
            lr.useWorldSpace = true;
            lr.numCapVertices = 2;
            lr.numCornerVertices = 1;
            lr.alignment = LineAlignment.View;
            lr.textureMode = LineTextureMode.Stretch;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.sortingOrder = order; // 外側の光 → 濃い青 → 白い芯の順に重ねる
            lr.enabled = false;
            return lr;
        }

        /// <summary>試作品を囲む光の輪（仕上げで下から上へなぞる）。</summary>
        void SetRing(Vector3 center, float radius, float alpha)
        {
            int n = _ring.positionCount;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n * Mathf.PI * 2f;
                _ring.SetPosition(i, center + new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t)) * radius);
            }
            var c = new Color(0.2f, 0.62f, 1f, alpha);
            _ring.startColor = _ring.endColor = c;
            _ring.widthMultiplier = 0.04f * Random.Range(0.8f, 1.1f);
        }

        // ================= 火花・光 =================

        ParticleSystem MakeSparks()
        {
            var go = new GameObject("FxSparks");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = true; main.duration = 1000f; main.maxParticles = 800;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 0.6f; main.startSpeed = 0f; main.gravityModifier = 1.1f;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.92f, 0.45f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.08f), 0.3f), new GradientColorKey(new Color(0.9f, 0.18f, 0.02f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.35f));
            // 床で跳ねる（平面 1 枚との当たりだけなので軽い）
            var floor = new GameObject("FxSparkFloor").transform;
            floor.SetParent(transform, false);
            float floorY = _display != null && _display.parent != null ? _display.parent.position.y : 0f;
            floor.position = new Vector3(0f, floorY + 0.005f, 0f);
            var c = ps.collision; c.enabled = true; c.type = ParticleSystemCollisionType.Planes;
            c.SetPlane(0, floor);
            c.dampen = 0.45f; c.bounce = 0.35f; c.lifetimeLoss = 0.25f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _soft;
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.05f; r.lengthScale = 2.2f;
            r.sortingOrder = 3;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        void Sparks(Vector3 at, int count, Vector3 bias, float speedMin, float speedMax, bool radial = false)
        {
            if (_sparks == null) return;
            var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                var d = radial ? Random.onUnitSphere : (Random.onUnitSphere + bias).normalized;
                ep.position = at + Random.insideUnitSphere * 0.03f;
                ep.velocity = d * Random.Range(speedMin, speedMax);
                ep.startLifetime = Random.Range(0.35f, 0.9f);
                ep.startSize = Random.Range(0.022f, 0.045f);
                _sparks.Emit(ep, 1);
            }
        }

        /// <summary>青白い光のにじみ（動かない大きい粒を 1 つ）。</summary>
        void Flash(Vector3 at, float size, float seconds, Color? color = null)
        {
            if (_glows == null) return;
            var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false, position = at, velocity = Vector3.zero, startSize = size, startLifetime = seconds, startColor = color ?? GlowColor };
            _glows.Emit(ep, 1);
        }

        ParticleSystem MakeGlows()
        {
            var go = new GameObject("FxGlows");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = true; main.duration = 1000f; main.maxParticles = 200;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f; main.gravityModifier = 0f; main.startColor = GlowColor;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.2f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _soft;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.sortingOrder = 4;
            ps.Play();
            return ps;
        }

        void LightUp(Vector3 at, float intensity, float seconds)
        {
            if (_light == null) return;
            _light.transform.position = at;
            _lightPeak = Mathf.Max(intensity, _lightPeak);
            _lightFrom = Time.time; _lightLen = seconds;
            _light.intensity = _lightPeak;
            _light.enabled = true;
        }

        /// <summary>部品（または試作品全体）に白い光を重ね、すぐ消す。部品の素材は変えない。</summary>
        void Hot(Transform root, float seconds, float strength)
        {
            if (_hot == null || root == null) return;
            var made = new List<(MeshRenderer r, MaterialPropertyBlock b)>();
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!mr.enabled || mr.name.StartsWith("Fx")) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var go = new GameObject("FxHot");
                go.transform.SetParent(mr.transform, false);
                go.transform.localScale = Vector3.one * 1.01f;
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var r = go.AddComponent<MeshRenderer>();
                var mats = new Material[mf.sharedMesh.subMeshCount];
                for (int i = 0; i < mats.Length; i++) mats[i] = _hot;
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                _hotObjects.Add(go);
                made.Add((r, new MaterialPropertyBlock()));
            }
            if (made.Count > 0) StartCoroutine(FadeHot(made, seconds, strength));
        }

        IEnumerator FadeHot(List<(MeshRenderer r, MaterialPropertyBlock b)> list, float seconds, float strength)
        {
            float t0 = Time.time;
            while (Time.time - t0 < seconds)
            {
                float k = (Time.time - t0) / seconds;
                var c = new Color(0.45f, 0.75f, 1f, Mathf.Clamp01(strength * (1f - k) * (1f - k)));
                foreach (var (r, b) in list)
                {
                    if (r == null) continue;
                    b.SetColor("_BaseColor", c);
                    r.SetPropertyBlock(b);
                }
                yield return null;
            }
            foreach (var (r, _) in list) if (r != null) { _hotObjects.Remove(r.gameObject); Destroy(r.gameObject); }
        }

        static Bounds BoundsOf(Transform root)
        {
            bool any = false;
            var b = new Bounds(root.position, Vector3.zero);
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r.name.StartsWith("Fx")) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        /// <summary>範囲の表面の上の、でたらめな 1 点。</summary>
        static Vector3 OnBounds(Bounds b)
        {
            var p = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f));
            int axis = Random.Range(0, 3);
            p[axis] = Random.value < 0.5f ? -1f : 1f;
            return b.center + Vector3.Scale(p, b.extents);
        }

        void Play(AudioClip clip, float volume)
        {
            if (clip == null || _audio == null || (_app != null && _app.Fx != null && !_app.Fx.SoundOn)) return;
            _audio.PlayOneShot(clip, volume);
        }

        // ================= 音（コードで作る） =================
        const int Rate = 44100;

        static float Saw(double phase) => (float)(2.0 * (phase / (2 * Math.PI) - Math.Floor(phase / (2 * Math.PI) + 0.5)));

        static AudioClip Make(string name, float[] data)
        {
            float peak = 1e-4f;
            foreach (var x in data) peak = Mathf.Max(peak, Mathf.Abs(x));
            float k = 0.9f / peak;
            for (int i = 0; i < data.Length; i++) data[i] *= k;
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>ジジッという放電：途切れる雑音と低いうなり。</summary>
        static AudioClip Zap(string name, int seed)
        {
            var r = new System.Random(seed);
            int n = (int)(0.26f * Rate);
            var d = new float[n];
            float gate = 1f, prev = 0f; int hold = 0; double ph = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                if (hold-- <= 0) { gate = r.NextDouble() < 0.55 ? 1f : 0.12f; hold = r.Next(40, 260); }
                float noise = (float)(r.NextDouble() * 2 - 1);
                float hp = noise - prev * 0.65f; prev = noise;
                ph += 2 * Math.PI * (95 + 40 * Math.Sin(2 * Math.PI * 7 * t)) / Rate;
                float env = Mathf.Exp(-9f * t) * Mathf.Clamp01(i / (0.002f * Rate));
                d[i] = (hp * gate * 0.6f + Saw(ph) * 0.45f) * env;
            }
            return Make(name, d);
        }

        /// <summary>高まるうなり（起動と仕上げ）。</summary>
        static AudioClip Charge(string name, float seconds)
        {
            var r = new System.Random(3);
            int n = (int)(seconds * Rate);
            var d = new float[n];
            double ph = 0, ph2 = 0; float gate = 0f; int hold = 0;
            for (int i = 0; i < n; i++)
            {
                float k = (float)i / n;
                float f = Mathf.Lerp(45f, 260f, Mathf.Pow(k, 1.5f));
                ph += 2 * Math.PI * f / Rate;
                ph2 += 2 * Math.PI * f * 1.5f / Rate;
                if (hold-- <= 0) { gate = r.NextDouble() < 0.25 + 0.5 * k ? 1f : 0f; hold = r.Next(60, 400); }
                float crackle = (float)(r.NextDouble() * 2 - 1) * gate * k;
                float env = Mathf.Pow(k, 0.6f) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.9f, 1f, k)));
                d[i] = (Saw(ph) * 0.5f + Saw(ph2) * 0.2f + crackle * 0.35f) * env;
            }
            return Make(name, d);
        }

        /// <summary>大きく光るときの音：低いドンと、はじける雑音と、高い余韻。</summary>
        static AudioClip Boom(string name)
        {
            var r = new System.Random(5);
            int n = (int)(1.1f * Rate);
            var d = new float[n];
            double ph = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, k = (float)i / n;
                ph += 2 * Math.PI * Mathf.Lerp(110f, 38f, Mathf.Sqrt(k)) / Rate;
                float low = (float)Math.Sin(ph) * Mathf.Exp(-3.5f * t);
                float noise = (float)(r.NextDouble() * 2 - 1) * Mathf.Exp(-14f * t) * 0.6f;
                float shimmer = Mathf.Sin(2 * Mathf.PI * 1800f * t) * Mathf.Exp(-5f * t) * 0.12f + Mathf.Sin(2 * Mathf.PI * 2700f * t) * Mathf.Exp(-6f * t) * 0.08f;
                d[i] = (low + noise + shimmer) * Mathf.Clamp01(i / (0.003f * Rate));
            }
            return Make(name, d);
        }

        static AudioClip Chord(string name, float[] notes, float noteSeconds)
        {
            int per = (int)(noteSeconds * Rate), n = per * notes.Length + Rate / 2;
            var d = new float[n];
            for (int j = 0; j < notes.Length; j++)
                for (int i = 0; j * per + i < n; i++)
                {
                    float t = (float)i / Rate;
                    float env = Mathf.Exp(-5f * t) * Mathf.Clamp01(i / (0.004f * Rate));
                    d[j * per + i] += Mathf.Sin(2 * Mathf.PI * notes[j] * t) * env * 0.4f;
                }
            return Make(name, d);
        }
    }
}

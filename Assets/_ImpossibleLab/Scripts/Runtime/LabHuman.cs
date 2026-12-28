using System.Collections.Generic;
using UnityEngine;

namespace ImpossibleLab
{
    /// <summary>
    /// 実験に出る人（男性）。2026-12-26 から写真のような人（Art/Characters/LabHumanPhoto、D-117）で、骨と動きは MPFB で作った前の人（Art/Characters/LabHuman）と同じ。2026-12-01 に白い人型の模型を置き換えた。3D Builds で作り直した人（D-109）は、利用者の決定で 2026-12-25 にこの人へ戻した（D-114）。
    /// 姿勢は人型（Humanoid）の筋肉の値で作り（HumanPoseHandler。決まった動きのファイルを持たない）、
    /// 道具を持つ手は、道具の位置へ 2 本の骨の IK で合わせる（発明の形が毎回違っても手が届くように）。
    /// 計算（雨の当たり方など）は判定用の円筒で行い、この人の形は見た目だけ。足の裏が原点、前は +Z、頭のてっぺんは 1.75 m。
    ///
    /// 2 つの使い方がある。
    /// ・Mode（Stand／HandsBusy）：自分で毎フレーム動く（雨の実験の判定用マネキンの見た目）。
    /// ・Drive（2026-12-02）：実験の段取り（LabHumanDirector）が毎フレーム D を決めて ApplyDriven を呼ぶ。
    ///   立つ・歩く・座る・しゃがむ・前かがみ、手を物へ伸ばす（握る・指で押す）、見る、を組み合わせる。
    /// </summary>
    public sealed class LabHuman : MonoBehaviour
    {
        /// <summary>Stand：自然に立つ。HandsBusy：左手でスマホを見て、右手に紙袋を提げる（両手がふさがっていても雨に濡れない、を見せる。時々上の雨よけを見上げる）。</summary>
        public enum Act { Stand, HandsBusy }
        /// <summary>体の構え。</summary>
        public enum Body { Stand, Walk, Sit, Crouch }
        /// <summary>手の形。Point は人さし指を伸ばす（ボタンを押す）、Flat は指を伸ばす（手のひらで触れる）。</summary>
        public enum Grip { Relax, Hold, Fist, Point, Flat, Pinch }

        /// <summary>手を伸ばす先。Pos は手のひらの中心（Tip なら人さし指の先）、Dir は指先の向き、Palm は手のひらの向き（どちらも 0 なら合わせない）。</summary>
        public struct HandGoal
        {
            public float W;
            public Vector3 Pos, Dir, Palm;
            public Grip Grip;
            public bool Tip;
            public static HandGoal None => default;
        }

        /// <summary>段取りが決める、この時刻の人。位置と向きはワールド。</summary>
        public sealed class Drive
        {
            public Vector3 Pos;
            public float Yaw;
            public Body Body;
            /// <summary>歩いた道のり（m。足の運びの位相になる）と、歩く動きの強さ（0 で立つ、1 で歩く）。</summary>
            public float Walked, Moving;
            /// <summary>しゃがむ深さ（0〜1）・前かがみ（-1〜1）・座面の高さ（ワールドの y）・腕を広げて釣り合いを取る（0〜1）。</summary>
            public float Crouch, Lean, SeatY, ArmsOut;
            /// <summary>腰から前へ曲げる（0〜1、床の物を拾う・机にかがむ）。</summary>
            public float Bend;
            /// <summary>座ったときに背をもたれる（0〜1）。</summary>
            public float Recline;
            public HandGoal L, R;
            public Vector3 Look;
            public float LookW;
            /// <summary>雨の実験と同じ小物：左手のスマホ（PhoneW は持つ重み）・右手の紙袋。</summary>
            public float PhoneW;
            public bool Bag;
            /// <summary>スマホで写真を撮る：スマホを目と PhoneAim の間に構える（PhoneAimW は重み）。</summary>
            public Vector3 PhoneAim;
            public float PhoneAimW;
            public void Clear()
            {
                Body = Body.Stand; Walked = 0f; Moving = 0f; Crouch = 0f; Lean = 0f; SeatY = 0f; ArmsOut = 0f; Recline = 0f; Bend = 0f;
                L = default; R = default; LookW = 0f; PhoneW = 0f; Bag = false; PhoneAimW = 0f;
            }
        }

        public Act Mode { get; private set; } = Act.Stand;
        /// <summary>頭に付ける発明を使っているとき：頭を大きく傾けない（目でスマホを見る。見上げない）。</summary>
        public bool HeadSteady;
        Act _from = Act.Stand;
        float _switchAt = -10f;

        /// <summary>段取りに動かされている間は true（自分では動かない）。</summary>
        public bool Driven { get; private set; }
        public readonly Drive D = new Drive();

        /// <summary>書き出したときの休みの姿勢（T ポーズ）の筋肉の値（確認用）。</summary>
        public float[] BindMuscles { get; private set; }
        Animator _anim;
        HumanPoseHandler _poser;
        HumanPose _pose;
        Vector3 _bodyPos0;
        Quaternion _bodyRot0;
        float _t, _ankleH = 0.08f;
        Vector3 _faceLocal = Vector3.forward; // 頭の骨の座標での顔の前
        Transform _phone, _bag;
        Vector3 _phoneScreen = Vector3.back, _phoneLong = Vector3.up; // スマホの画面の向き・長い辺（スマホの座標）
        Vector3 _bagDown = Vector3.down, _bagWide = Vector3.right;    // 紙袋の下（持ち手から本体の中心へ）・幅の向き（袋の座標）
        Transform _hips, _neck, _head, _chest, _lFoot, _rFoot, _lThigh, _rThigh, _lCalf, _rCalf;
        readonly Arm _left = new Arm(), _right = new Arm();

        sealed class Arm
        {
            public Transform Upper, Lower, Hand, Index, Middle, Little, IndexMid, IndexTip;
            public bool IsLeft;
            /// <summary>休みの姿勢（T ポーズ）での、前腕から見た手の向き。</summary>
            public Quaternion RestHand = Quaternion.identity;
        }

        /// <summary>LabAssets.LabHuman があれば、parent の下に作る（足の裏を parent の原点に、前を parent の +Z に）。無ければ null。</summary>
        public static LabHuman Create(LabAssets a, Transform parent)
        {
            if (a == null || a.LabHuman == null) return null;
            var go = Instantiate(a.LabHuman, parent, false);
            go.name = "LabHuman";
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            var renderers = go.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (var r in renderers)
            {
                // 画面の外では体の変形を計算しない（2026-12-03。前は updateWhenOffscreen で常に計算していた）。
                // 姿勢で手が体の外へ出ても消えないよう、判定の範囲を四方に 0.6 m 広げておく
                r.updateWhenOffscreen = false;
                var b = r.localBounds;
                b.Expand(1.2f);
                r.localBounds = b;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                // 通し検証の画像は、フレームの途中で撮る。その時点の姿勢で描く（そうしないと、身に付けた物だけが 1 フレーム先へ進んで写る）
                if (Application.isBatchMode) r.forceMatrixRecalculationPerRender = true;
            }
            ShowFeet(renderers, false, false);
            var h = go.AddComponent<LabHuman>();
            if (h == null) { Debug.LogWarning("[ILAB] human: AddComponent failed"); return null; }
            h._renderers = renderers;
            h.TuckPants(false, false); // 取り込んだモデルの変形の初めの値に頼らない
            h.Init(a);
            return h;
        }

        /// <summary>靴を脱いで素足にする（靴の部品をはく発明のとき。左右別に）。戻すと自分の靴に戻る。素足の無いモデルでは、靴だけを隠す。</summary>
        public void Barefoot(bool left, bool right)
        {
            ShowFeet(_renderers, left, right);
        }

        /// <summary>ズボンのすそを長ぐつの中に入れる（服のメッシュの変形 TuckL・TuckR）。変形の無いモデルでは何もしない。</summary>
        public void TuckPants(bool left, bool right)
        {
            foreach (var r in _renderers)
            {
                if (r == null || r.sharedMesh == null) continue;
                for (int i = 0; i < r.sharedMesh.blendShapeCount; i++)
                {
                    string n = r.sharedMesh.GetBlendShapeName(i);
                    if (n.EndsWith("TuckL")) r.SetBlendShapeWeight(i, left ? 100f : 0f);
                    else if (n.EndsWith("TuckR")) r.SetBlendShapeWeight(i, right ? 100f : 0f);
                }
            }
        }

        /// <summary>靴と素足のメッシュの名前は、shoes05_l・_r と LabHuman_feet_l・_r。</summary>
        static void ShowFeet(SkinnedMeshRenderer[] renderers, bool left, bool right)
        {
            foreach (var r in renderers)
            {
                if (r == null) continue;
                bool bare = r.name.EndsWith("_l") ? left : r.name.EndsWith("_r") ? right : left || right;
                if (r.name.IndexOf("shoes", System.StringComparison.OrdinalIgnoreCase) >= 0) r.gameObject.SetActive(!bare);
                else if (r.name.IndexOf("feet", System.StringComparison.OrdinalIgnoreCase) >= 0) r.gameObject.SetActive(bare);
            }
        }

        void Init(LabAssets a)
        {
            _anim = GetComponent<Animator>();
            _anim.applyRootMotion = false;
            _anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _a = new float[HumanTrait.MuscleCount]; _b = new float[HumanTrait.MuscleCount];
            _poser = new HumanPoseHandler(_anim.avatar, transform);
            _poser.GetHumanPose(ref _pose);
            _bodyPos0 = _pose.bodyPosition; _bodyRot0 = _pose.bodyRotation;
            BindMuscles = (float[])_pose.muscles.Clone();
            Transform B(HumanBodyBones b) => _anim.GetBoneTransform(b);
            _hips = B(HumanBodyBones.Hips); _neck = B(HumanBodyBones.Neck); _head = B(HumanBodyBones.Head); _chest = B(HumanBodyBones.Chest);
            _lFoot = B(HumanBodyBones.LeftFoot); _rFoot = B(HumanBodyBones.RightFoot);
            _lThigh = B(HumanBodyBones.LeftUpperLeg); _rThigh = B(HumanBodyBones.RightUpperLeg);
            _lCalf = B(HumanBodyBones.LeftLowerLeg); _rCalf = B(HumanBodyBones.RightLowerLeg);
            _left.IsLeft = true;
            _left.Upper = B(HumanBodyBones.LeftUpperArm); _left.Lower = B(HumanBodyBones.LeftLowerArm); _left.Hand = B(HumanBodyBones.LeftHand);
            _left.Index = B(HumanBodyBones.LeftIndexProximal); _left.Middle = B(HumanBodyBones.LeftMiddleProximal); _left.Little = B(HumanBodyBones.LeftLittleProximal);
            _left.IndexMid = B(HumanBodyBones.LeftIndexIntermediate); _left.IndexTip = B(HumanBodyBones.LeftIndexDistal);
            _right.Upper = B(HumanBodyBones.RightUpperArm); _right.Lower = B(HumanBodyBones.RightLowerArm); _right.Hand = B(HumanBodyBones.RightHand);
            _right.Index = B(HumanBodyBones.RightIndexProximal); _right.Middle = B(HumanBodyBones.RightMiddleProximal); _right.Little = B(HumanBodyBones.RightLittleProximal);
            _right.IndexMid = B(HumanBodyBones.RightIndexIntermediate); _right.IndexTip = B(HumanBodyBones.RightIndexDistal);
            foreach (var arm in new[] { _left, _right })
                if (arm.Lower != null && arm.Hand != null) arm.RestHand = Quaternion.Inverse(arm.Lower.rotation) * arm.Hand.rotation;
            // 休みの姿勢（T ポーズ）：顔の前は体の前、足首の高さ
            if (_head != null) _faceLocal = Quaternion.Inverse(_head.rotation) * transform.forward;
            if (_lFoot != null && _rFoot != null) _ankleH = Mathf.Max(0.03f, Mathf.Min(_lFoot.position.y, _rFoot.position.y) - transform.position.y);
            FitHeight();
            if (a.LabHumanProps != null)
            {
                var props = Instantiate(a.LabHumanProps);
                _phone = props.transform.Find("PROP_Phone");
                _bag = props.transform.Find("PROP_Bag");
                if (_phone != null) _phone.SetParent(transform, false);
                if (_bag != null) _bag.SetParent(transform, false);
                if (Application.isPlaying) Destroy(props); else DestroyImmediate(props);
                if (_phone != null) LearnPhoneAxes();
                if (_bag != null) LearnBagAxes();
            }
            ShowProps(false, false);
            Apply(0f);
        }

        /// <summary>休みの姿勢での、頭の骨から頭のてっぺんまでの高さ（姿勢で変わらない）。</summary>
        float _headToTop = 0.16f;
        /// <summary>背の高さを計算の人にそろえた倍率（1 なら縮めていない）。</summary>
        public float HeightScale { get; private set; } = 1f;
        /// <summary>今の姿勢での頭のてっぺんの高さ（ワールド）。</summary>
        public float HeadTopY => _head != null ? _head.position.y + _headToTop * transform.lossyScale.y : transform.position.y + Core.BodyGeometry.Height;

        /// <summary>
        /// 立った背を、計算の人（頭のてっぺん 1.75 m、BodyGeometry.Height）にそろえる（2026-12-07）。
        /// このモデルは、人型の姿勢を読み書きするだけで（HumanPoseHandler の往復）脚と背が伸び、立った背が約 1.91 m になっていた。
        /// 頭に付ける発明は計算どおり 1.75 m に置くので、あごの高さに見えていた。頭の骨からてっぺんまでは姿勢で変わらないので、
        /// 姿勢を当てたあとの足首から頭の骨までに足して背を出し、全体を同じ倍率で縮める。
        /// </summary>
        void FitHeight()
        {
            if (_head == null || _lFoot == null || _rFoot == null || _poser == null) return;
            _headToTop = Core.BodyGeometry.Height - (_head.position.y - transform.position.y);
            var probe = _pose;
            probe.muscles = (float[])_pose.muscles.Clone();
            _poser.SetHumanPose(ref probe);
            float standing = _head.position.y - Mathf.Min(_lFoot.position.y, _rFoot.position.y) + _ankleH + _headToTop;
            if (standing < 1f || standing > 3f) return;
            HeightScale = Core.BodyGeometry.Height / standing;
            transform.localScale = Vector3.one * HeightScale;
            _ankleH *= HeightScale;
        }

        /// <summary>スマホの長い辺と画面の向きを、メッシュの大きさと画面の板の位置から読む（書き出しの軸の向きに頼らない）。</summary>
        void LearnPhoneAxes()
        {
            var body = _phone.GetComponent<MeshFilter>();
            var screen = _phone.Find("PROP_PhoneScreen");
            if (body == null || body.sharedMesh == null) return;
            var e = body.sharedMesh.bounds.extents;
            _phoneLong = e.y >= e.x && e.y >= e.z ? Vector3.up : e.x >= e.z ? Vector3.right : Vector3.forward;
            var thin = e.y <= e.x && e.y <= e.z ? Vector3.up : e.x <= e.z ? Vector3.right : Vector3.forward;
            var sm = screen != null ? screen.GetComponent<MeshFilter>() : null;
            if (sm != null && sm.sharedMesh != null)
            {
                var c = _phone.InverseTransformPoint(screen.TransformPoint(sm.sharedMesh.bounds.center));
                _phoneScreen = Vector3.Dot(c, thin) >= 0f ? thin : -thin;
            }
            else _phoneScreen = -thin;
        }

        /// <summary>紙袋の下の向き（原点＝持ち手の上の端から本体の中心へ）と、幅の向き（本体の大きさのうち、下の向きでない長い方）。</summary>
        void LearnBagAxes()
        {
            var mf = _bag.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            var b = mf.sharedMesh.bounds;
            if (b.center.sqrMagnitude > 1e-6f) _bagDown = b.center.normalized;
            var e = b.extents;
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            float best = -1f;
            foreach (var ax in axes)
            {
                if (Mathf.Abs(Vector3.Dot(ax, _bagDown)) > 0.7f) continue;
                float len = Mathf.Abs(Vector3.Dot(e, ax));
                if (len > best) { best = len; _bagWide = ax; }
            }
        }

        public void SetMode(Act mode)
        {
            if (mode == Mode) return;
            _from = Mode; Mode = mode; _switchAt = _t;
            _posePending = true;
            ShowProps(mode == Act.HandsBusy, mode == Act.HandsBusy);
        }

        void ShowProps(bool phone, bool bag)
        {
            if (_phone != null && _phone.gameObject.activeSelf != phone) _phone.gameObject.SetActive(phone);
            if (_bag != null && _bag.gameObject.activeSelf != bag) _bag.gameObject.SetActive(bag);
        }

        /// <summary>段取りに動かされ始める（自分の動きと小物を止める）。</summary>
        public void BeginDrive()
        {
            Driven = true;
            D.Clear();
            D.Pos = transform.position; D.Yaw = transform.eulerAngles.y;
            ShowProps(false, false);
        }

        /// <summary>段取りが終わったら、元の場所（親の原点）でふだんの立ち方に戻る。</summary>
        public void EndDrive()
        {
            Driven = false;
            D.Clear();
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            Mode = Act.Stand; _from = Act.Stand; _switchAt = -10f;
            ShowProps(false, false);
            Apply(_t);
        }

        SkinnedMeshRenderer[] _renderers;
        /// <summary>作ったあとと、ふだんの姿勢を切り替えたあとは、見えていなくても姿勢を作り切る（手の小物の位置を合わせておく）。</summary>
        bool _posePending = true;

        void LateUpdate()
        {
            if (Driven) return;
            _t += Time.deltaTime;
            // 見えていない間は姿勢を作らない（雨の実験場の人は、研究室にいる間も置いてある。2026-12-03）
            if (!_posePending && !Visible()) return;
            Apply(_t);
            if (_t - _switchAt > 0.6f) _posePending = false;
        }

        /// <summary>どれかのカメラに写っているか（影だけが写る場合は含まないことがある）。</summary>
        bool Visible()
        {
            if (_renderers == null || _renderers.Length == 0) return true;
            foreach (var r in _renderers) if (r != null && r.isVisible) return true;
            return false;
        }

        // ================= 骨と手の位置（段取りが使う） =================
        public Transform Bone(HumanBodyBones b) => _anim != null ? _anim.GetBoneTransform(b) : null;
        /// <summary>手のひらの中心（ワールド）。</summary>
        public Vector3 Palm(bool left) { var a = left ? _left : _right; return PalmCenter(a.Hand, a.Middle); }
        /// <summary>人さし指の先（ワールド）。</summary>
        public Vector3 Tip(bool left) => TipOf(left ? _left : _right);
        /// <summary>右の耳の位置（ワールド、見当）。</summary>
        public Vector3 Ear => _head != null ? _head.position + transform.right * 0.085f - transform.up * 0.04f : transform.position + Vector3.up * 1.6f;
        /// <summary>目の位置（ワールド、見当。スマホの持つ高さもこれから決める）。</summary>
        public Vector3 Eye => _head != null ? _head.position + transform.up * 0.09f + transform.forward * 0.09f : transform.position + Vector3.up * 1.62f;
        /// <summary>足首の高さ（足の裏から、m）。</summary>
        public float AnkleHeight => _ankleH;

        static Vector3 TipOf(Arm a)
        {
            if (a.IndexTip == null) return PalmCenter(a.Hand, a.Middle);
            var from = a.IndexMid != null ? a.IndexMid.position : a.Index.position;
            return a.IndexTip.position + (a.IndexTip.position - from).normalized * 0.022f;
        }

        // ================= 姿勢（筋肉の値） =================
        static Dictionary<string, int> _muscle;
        static int Mi(string name)
        {
            if (_muscle == null)
            {
                _muscle = new Dictionary<string, int>();
                for (int i = 0; i < HumanTrait.MuscleCount; i++) _muscle[HumanTrait.MuscleName[i]] = i;
            }
            return _muscle.TryGetValue(name, out int k) ? k : -1;
        }

        float[] _a, _b; // 筋肉の値（Init で作る。HumanTrait はフィールドの初期化では呼べない）

        static void Set(float[] m, string name, float v) { int i = Mi(name); if (i >= 0) m[i] = v; }
        static void Set(float[] m, int i, float v) { if (i >= 0) m[i] = v; }
        static void Add(float[] m, string name, float v) { int i = Mi(name); if (i >= 0) m[i] += v; }
        static float Get(float[] m, string name) { int i = Mi(name); return i >= 0 ? m[i] : 0f; }
        static void Both(float[] m, string part, float v) { Set(m, Mi("Left", part), v); Set(m, Mi("Right", part), v); }

        // 左右・指ごとの筋肉の番号を、名前をつなげる前の組で覚えておく（毎フレーム文字列を作らない。2026-12-03）
        static readonly Dictionary<(string, string), int> _pair = new Dictionary<(string, string), int>();
        static readonly Dictionary<(string, string, string), int> _triple = new Dictionary<(string, string, string), int>();
        static int Mi(string a, string b)
        {
            if (!_pair.TryGetValue((a, b), out int i)) { i = Mi(a + " " + b); _pair[(a, b)] = i; }
            return i;
        }
        static int Mi(string a, string b, string c)
        {
            if (!_triple.TryGetValue((a, b, c), out int i)) { i = Mi(a + " " + b + " " + c); _triple[(a, b, c)] = i; }
            return i;
        }
        static readonly string[] FingerNames = { "Index", "Middle", "Ring", "Little" };

        /// <summary>指：curl は 0 で軽く伸ばす・1 で握る（T ポーズの値は 1 番目の関節 0.67・2〜3 番目 0.81、親指 -0.44・0.21・0.65）。</summary>
        static void Fingers(float[] m, string side, float curl, float thumb)
        {
            foreach (var f in FingerNames) Finger(m, side, f, curl);
            Set(m, Mi(side, "Thumb 1 Stretched"), Mathf.Lerp(-0.44f, -0.05f, thumb));
            Set(m, Mi(side, "Thumb Spread"), Mathf.Lerp(-0.8f, -0.3f, thumb));
            Set(m, Mi(side, "Thumb 2 Stretched"), Mathf.Lerp(0.2f, -0.35f, thumb));
            Set(m, Mi(side, "Thumb 3 Stretched"), Mathf.Lerp(0.5f, -0.4f, thumb));
        }

        static void Finger(float[] m, string side, string f, float curl)
        {
            Set(m, Mi(side, f, "1 Stretched"), Mathf.Lerp(0.45f, -0.75f, curl));
            Set(m, Mi(side, f, "2 Stretched"), Mathf.Lerp(0.55f, -0.85f, curl));
            Set(m, Mi(side, f, "3 Stretched"), Mathf.Lerp(0.6f, -0.7f, curl));
            Set(m, Mi(side, f, "Spread"), f == "Index" || f == "Little" ? -0.46f : -0.61f);
        }

        static void HandShape(float[] m, string side, Grip g)
        {
            switch (g)
            {
                case Grip.Hold: Fingers(m, side, 0.62f, 0.45f); break;
                case Grip.Fist: Fingers(m, side, 0.95f, 0.8f); break;
                case Grip.Flat: Fingers(m, side, 0.02f, 0.05f); break;
                case Grip.Pinch: Fingers(m, side, 0.75f, 0.6f); Finger(m, side, "Index", 0.45f); break;
                case Grip.Point:
                    Fingers(m, side, 0.92f, 0.75f);
                    Finger(m, side, "Index", 0.0f);
                    Set(m, Mi(side, "Index 1 Stretched"), 0.62f);
                    break;
                default: Fingers(m, side, 0.3f, 0.2f); break;
            }
        }

        /// <summary>立つ姿勢の基本（腕を下ろし、肘と指を少し曲げる）。t で呼吸と重心の揺れを足す。
        /// 値は T ポーズ（脚：前後 0.59・ねじり -0.52／0.37、腕：上下 0.4・前後 0.3）からの見当で決めた。</summary>
        static void Base(float[] m, float t)
        {
            System.Array.Clear(m, 0, m.Length);
            float breath = Mathf.Sin(t * Mathf.PI * 2f / 4.2f);
            float sway = Mathf.Sin(t * Mathf.PI * 2f / 9f);
            Set(m, "Spine Front-Back", 0.03f);
            Set(m, "Chest Front-Back", 0.02f + 0.02f * breath);
            Set(m, "UpperChest Front-Back", 0.015f * breath);
            Set(m, "Spine Left-Right", 0.025f * sway);
            Set(m, "Neck Nod Down-Up", -0.05f);
            Both(m, "Shoulder Down-Up", -0.05f + 0.02f * breath);
            Both(m, "Arm Down-Up", -0.78f);
            Both(m, "Arm Front-Back", 0.34f);
            Both(m, "Arm Twist In-Out", 0.05f);
            Both(m, "Forearm Stretch", 0.88f);
            Both(m, "Forearm Twist In-Out", 0.1f);
            Both(m, "Hand Down-Up", 0.05f);
            Both(m, "Upper Leg Front-Back", 0.6f);
            Both(m, "Upper Leg In-Out", -0.12f);
            Both(m, "Upper Leg Twist In-Out", -0.52f);
            Both(m, "Lower Leg Stretch", 0.97f);
            Both(m, "Lower Leg Twist In-Out", 0.37f);
            Both(m, "Foot Up-Down", 0f);
            Both(m, "Foot Twist In-Out", 0.03f);
            // 重心をゆっくり左右に移す（片方の脚を少し曲げる）
            Set(m, "Left Lower Leg Stretch", 0.97f - 0.03f * Mathf.Max(0f, sway));
            Set(m, "Right Lower Leg Stretch", 0.97f - 0.03f * Mathf.Max(0f, -sway));
            Fingers(m, "Left", 0.3f, 0.2f);
            Fingers(m, "Right", 0.3f, 0.2f);
        }

        /// <summary>歩く：phase は 1 周（2 歩）を 2π。amt で強さ（0 で立つ）。左脚が前に出るとき右腕が前へ。</summary>
        public const float StrideCycleM = 1.3f;
        static void Gait(float[] m, float phase, float amt)
        {
            if (amt <= 0f) return;
            float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
            float swingL = Mathf.Max(0f, c), swingR = Mathf.Max(0f, -c);
            Set(m, "Left Upper Leg Front-Back", Mathf.Lerp(Get(m, "Left Upper Leg Front-Back"), 0.6f - 0.36f * s - 0.12f * swingL, amt));
            Set(m, "Right Upper Leg Front-Back", Mathf.Lerp(Get(m, "Right Upper Leg Front-Back"), 0.6f + 0.36f * s - 0.12f * swingR, amt));
            Set(m, "Left Lower Leg Stretch", Mathf.Lerp(Get(m, "Left Lower Leg Stretch"), 0.95f - 0.9f * swingL * swingL - 0.06f, amt));
            Set(m, "Right Lower Leg Stretch", Mathf.Lerp(Get(m, "Right Lower Leg Stretch"), 0.95f - 0.9f * swingR * swingR - 0.06f, amt));
            Set(m, "Left Foot Up-Down", Mathf.Lerp(Get(m, "Left Foot Up-Down"), 0.25f * swingL - 0.1f * Mathf.Max(0f, -s), amt));
            Set(m, "Right Foot Up-Down", Mathf.Lerp(Get(m, "Right Foot Up-Down"), 0.25f * swingR - 0.1f * Mathf.Max(0f, s), amt));
            Set(m, "Left Arm Front-Back", Mathf.Lerp(Get(m, "Left Arm Front-Back"), 0.34f - 0.24f * s, amt));
            Set(m, "Right Arm Front-Back", Mathf.Lerp(Get(m, "Right Arm Front-Back"), 0.34f + 0.24f * s, amt));
            Both(m, "Forearm Stretch", Mathf.Lerp(Get(m, "Left Forearm Stretch"), 0.78f, amt));
            Add(m, "Spine Twist Left-Right", 0.06f * s * amt);
            Add(m, "Chest Twist Left-Right", -0.04f * s * amt);
            Add(m, "Spine Front-Back", 0.04f * amt);
        }

        /// <summary>しゃがむ（膝と腰を曲げ、上体を前へ）。c は 0〜1。</summary>
        static void CrouchPose(float[] m, float c)
        {
            if (c <= 0f) return;
            // 脚は IK で曲げる（足を床に置いたまま腰を下げる）。ここでは上体を前へ倒すだけ
            Add(m, "Spine Front-Back", 0.28f * c);
            Add(m, "Chest Front-Back", 0.1f * c);
            Both(m, "Upper Leg In-Out", -0.12f + 0.08f * c);
        }

        /// <summary>座る（太ももを水平に、膝を直角に）。recline は背をもたれる。</summary>
        static void SitPose(float[] m, float recline)
        {
            // 脚は IK で曲げる（座面に腰、床に足）。ここでは上体と腕だけ
            Both(m, "Upper Leg In-Out", 0.0f);
            Set(m, "Spine Front-Back", 0.05f - 0.25f * recline);
            Add(m, "Chest Front-Back", -0.1f * recline);
            Both(m, "Arm Front-Back", 0.45f);
            Both(m, "Forearm Stretch", 0.35f);
        }

        /// <summary>見上げる重み（0〜1）：7 秒ごとに、4.5〜6.3 秒の間だけ上の雨よけを見る。</summary>
        static float LookUp(float t)
        {
            float p = Mathf.Repeat(t, 7f);
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4.3f, 4.9f, p)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5.8f, 6.4f, p)));
        }

        void Muscles(Act act, float t, float[] m)
        {
            Base(m, t);
            if (act != Act.HandsBusy) return;
            BusyMuscles(m, HeadSteady ? 0f : LookUp(t), HeadSteady ? 0.35f : 1f, 1f);
        }

        /// <summary>雨の実験の姿（スマホを見る・紙袋を提げる）の筋肉。w は混ぜる重み。</summary>
        static void BusyMuscles(float[] m, float up, float down, float w)
        {
            void L(string n, float v) { int i = Mi(n); if (i >= 0) m[i] = Mathf.Lerp(m[i], v, w); }
            // 頭：ふだんはスマホを見て、時々上の雨よけを見上げる（頭に付ける発明では、頭はほとんど動かさず目で見る）
            L("Neck Nod Down-Up", Mathf.Lerp(-0.35f * down, 0.25f, up));
            L("Head Nod Down-Up", Mathf.Lerp(-0.45f * down, 0.45f, up));
            L("Head Turn Left-Right", Mathf.Lerp(0.08f, 0f, up));
            L("Left Eye Down-Up", -0.6f * (1f - up));
            L("Right Eye Down-Up", -0.6f * (1f - up));
            // 左手：スマホを持つ（位置は IK で合わせる。指は本体を包む）
            L("Left Arm Down-Up", -0.5f);
            L("Left Arm Front-Back", 0.45f);
            L("Left Forearm Stretch", -0.2f);
            if (_tmp == null || _tmp.Length != m.Length) _tmp = new float[m.Length];
            System.Array.Copy(m, _tmp, m.Length);
            PhoneFingers(_tmp);
            for (int i = 0; i < m.Length; i++)
            {
                var n = HumanTrait.MuscleName[i];
                if (n.StartsWith("Left ") && (n.Contains(" Stretched") || n.Contains(" Spread"))) m[i] = Mathf.Lerp(m[i], _tmp[i], w);
            }
        }

        static float[] _tmp;

        /// <summary>
        /// 左手でスマホを持つ形（2026-12-25）。手のひらはスマホの裏の左下に当て、4 本の指は裏を斜めに通って右の縁に掛け、親指は左の縁に沿わせる。
        /// 値は LabHumanPhoneGrip（手の皮とスマホの箱の距離を計算する道具）で求めた。
        /// 0〜15：人差し指・中指・薬指・小指の、T ポーズからの曲げ角（付け根・第 2・第 3 関節、度）と開き。16〜19：親指（付け根・開き・第 2・第 3 関節の筋肉の値）。
        /// 20〜23：スマホの中心から手のひらの中心まで（裏・下・左、m）と、スマホの長い辺から手を傾ける角度（度）。
        /// </summary>
        public static readonly float[] PhoneGrip =
        {
            -10.23f, 36f, 42.87f, -1f,
            -11.32f, 80.13f, 55.71f, -0.53f,
            -8.81f, 86.02f, 56.44f, -0.78f,
            0.63f, 76.55f, 48.94f, -0.63f,
            -0.2868f, -0.1481f, -0.2f, 0.6344f,
            0.0299f, 0.055f, 0.0248f, 52f,
        };

        static readonly string[] PhoneFingerNames = { "Index", "Middle", "Ring", "Little" };

        static void PhoneFingers(float[] m)
        {
            var g = PhoneGrip;
            for (int f = 0; f < 4; f++)
            {
                // まっすぐ伸ばした指は、1 番目 0.67・2〜3 番目 0.81。曲げは 1 番目が 1＝50°、2〜3 番目が 1＝45°
                Set(m, Mi("Left", PhoneFingerNames[f], "1 Stretched"), 0.67f - g[f * 4] / 50f);
                Set(m, Mi("Left", PhoneFingerNames[f], "2 Stretched"), 0.81f - g[f * 4 + 1] / 45f);
                Set(m, Mi("Left", PhoneFingerNames[f], "3 Stretched"), 0.81f - g[f * 4 + 2] / 45f);
                Set(m, Mi("Left", PhoneFingerNames[f], "Spread"), g[f * 4 + 3]);
            }
            Set(m, Mi("Left", "Thumb 1 Stretched"), g[16]);
            Set(m, Mi("Left", "Thumb Spread"), g[17]);
            Set(m, Mi("Left", "Thumb 2 Stretched"), g[18]);
            Set(m, Mi("Left", "Thumb 3 Stretched"), g[19]);
        }

        static void BagMuscles(float[] m)
        {
            Set(m, "Right Arm Down-Up", -0.55f);
            Set(m, "Right Forearm Stretch", 0.95f);
            Fingers(m, "Right", 0.85f, 0.6f);
        }

        /// <summary>時刻 t の姿勢を作り、手と小物を合わせる（実行中は LateUpdate、確認の画像では直接呼ぶ）。段取りに動かされている間は ApplyDriven。</summary>
        public void Apply(float t)
        {
            if (_poser == null) return;
            if (Driven) { ApplyDriven(t); return; }
            _t = t;
            float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - _switchAt) / 0.6f));
            Muscles(_from, t, _a);
            Muscles(Mode, t, _b);
            if (Mode == Act.HandsBusy) BagMuscles(_b);
            if (_pose.muscles == null || _pose.muscles.Length != _a.Length) _pose.muscles = new float[_a.Length];
            for (int i = 0; i < _a.Length; i++) _pose.muscles[i] = Mathf.Lerp(_a[i], _b[i], w);
            _pose.bodyPosition = _bodyPos0;
            _pose.bodyRotation = _bodyRot0;
            _poser.SetHumanPose(ref _pose);
            StandOnFloor();
            if (Mode == Act.HandsBusy) { HoldPhone(t, w, HeadSteady ? 0f : LookUp(t)); HoldBag(t); }
        }

        /// <summary>
        /// ふだんの立ち方でも、低い方の足首を床から足首の高さに置く（2026-12-07）。姿勢を当てると足が床に 9 cm ほど沈んでいた
        /// （段取りで動かすときは Ground で直していた）。ふだんの姿勢は立つ構えだけなので、座る・しゃがむの扱いは要らない。
        /// </summary>
        void StandOnFloor()
        {
            if (_hips == null || _lFoot == null || _rFoot == null) return;
            float lowest = Mathf.Min(_lFoot.position.y, _rFoot.position.y);
            _hips.position += Vector3.up * (transform.position.y + _ankleH - lowest);
        }

        // ================= 段取りに動かされる姿勢 =================
        /// <summary>D の通りに姿勢を作る（位置と向き → 筋肉 → 足を床へ・座面へ → 手を伸ばす → 見る → 小物）。</summary>
        public void ApplyDriven(float t)
        {
            if (_poser == null) return;
            _t = t;
            var d = D;
            transform.SetPositionAndRotation(d.Pos, Quaternion.Euler(0f, d.Yaw, 0f));
            var m = _b;
            Base(m, t);
            if (d.Body == Body.Sit) SitPose(m, d.Recline);
            else
            {
                Gait(m, d.Walked / StrideCycleM * Mathf.PI * 2f, Mathf.Clamp01(d.Moving) * (1f - 0.55f * Mathf.Clamp01(d.Crouch))); // しゃがんだまま歩くときは小股に
                CrouchPose(m, Mathf.Clamp01(d.Crouch));
            }
            if (Mathf.Abs(d.Lean) > 1e-3f) { Add(m, "Spine Front-Back", 0.25f * d.Lean); Add(m, "Chest Front-Back", 0.15f * d.Lean); }
            if (d.ArmsOut > 0f)
            {
                Both(m, "Arm Down-Up", Mathf.Lerp(Get(m, "Left Arm Down-Up"), -0.15f, d.ArmsOut));
                Both(m, "Arm Front-Back", Mathf.Lerp(Get(m, "Left Arm Front-Back"), 0.4f, d.ArmsOut));
                Both(m, "Forearm Stretch", Mathf.Lerp(Get(m, "Left Forearm Stretch"), 0.8f, d.ArmsOut));
                Fingers(m, "Left", 0.15f, 0.1f); Fingers(m, "Right", 0.15f, 0.1f);
            }
            if (d.PhoneW > 0f) BusyMuscles(m, 0f, 0.8f, Mathf.Clamp01(d.PhoneW));
            if (d.Bag) BagMuscles(m);
            if (d.L.W > 0f) HandShape(m, "Left", d.L.Grip);
            if (d.R.W > 0f) HandShape(m, "Right", d.R.Grip);
            if (_pose.muscles == null || _pose.muscles.Length != m.Length) _pose.muscles = new float[m.Length];
            System.Array.Copy(m, _pose.muscles, m.Length);
            _pose.bodyPosition = _bodyPos0;
            _pose.bodyRotation = _bodyRot0;
            _poser.SetHumanPose(ref _pose);
            Ground(d);
            if (d.Bend > 0.001f && d.Body != Body.Sit) BendOver(Mathf.Clamp01(d.Bend));
            if (d.PhoneW > 0f) HoldPhone(t, Mathf.Clamp01(d.PhoneW), 0f);
            if (d.Bag) HoldBag(t);
            if (d.L.W > 0f) Reach(_left, d.L);
            if (d.R.W > 0f) Reach(_right, d.R);
            if (d.LookW > 0f) LookAt(d.Look, Mathf.Clamp01(d.LookW));
            ShowProps(d.PhoneW > 0.01f, d.Bag);
        }

        /// <summary>足を床へ（立つ・歩く：低い方の足首を床から足首の高さに）。
        /// しゃがむ：足を床に置いたまま腰を下げ、脚を IK で曲げる（膝は前へ）。座る：腰を座面の上に、足を床の前に置く。</summary>
        void Ground(Drive d)
        {
            if (_hips == null || _lFoot == null || _rFoot == null) return;
            float floor = d.Pos.y;
            var root = transform;
            if (d.Body == Body.Sit)
            {
                Quaternion lr = _lFoot.rotation, rr = _rFoot.rotation;
                // 腰の骨（股関節の間）を座面から 0.10 m 上に
                _hips.position += Vector3.up * (d.SeatY + 0.10f - _hips.position.y);
                // 足：膝の真下より少し前の床。座面が高くて届かなければ、届くところまで（浮く）
                float side = 0.11f;
                Vector3 kneeFwd = root.forward * 0.44f;
                Vector3 lt = new Vector3(_lThigh.position.x, floor + _ankleH, _lThigh.position.z) + kneeFwd - root.right * 0.02f;
                Vector3 rt = new Vector3(_rThigh.position.x, floor + _ankleH, _rThigh.position.z) + kneeFwd + root.right * 0.02f;
                LegIK(_lThigh, _lCalf, _lFoot, lt, root.forward + Vector3.up * 0.5f);
                LegIK(_rThigh, _rCalf, _rFoot, rt, root.forward + Vector3.up * 0.5f);
                _lFoot.rotation = lr; _rFoot.rotation = rr;
                _ = side;
                return;
            }
            float lowest = Mathf.Min(_lFoot.position.y, _rFoot.position.y);
            _hips.position += Vector3.up * (floor + _ankleH - lowest);
            float c = Mathf.Clamp01(d.Crouch);
            if (c > 0.001f)
            {
                // 足の位置と向きを覚えて、腰を下げ（少し後ろへ）、脚を曲げて足を元の場所に戻す
                Vector3 lp = _lFoot.position, rp = _rFoot.position;
                Quaternion lr = _lFoot.rotation, rr = _rFoot.rotation;
                _hips.position += Vector3.down * (0.48f * c) - root.forward * (0.1f * c);
                LegIK(_lThigh, _lCalf, _lFoot, lp, root.forward - root.right * 0.25f);
                LegIK(_rThigh, _rCalf, _rFoot, rp, root.forward + root.right * 0.25f);
                _lFoot.rotation = lr; _rFoot.rotation = rr;
            }
        }

        /// <summary>腰から前へ曲げる：足を床に置いたまま、腰の骨を前へ 55° まで倒し、釣り合うように腰を後ろへ引く。</summary>
        void BendOver(float b)
        {
            if (_hips == null || _lFoot == null || _rFoot == null) return;
            var root = transform;
            Vector3 lp = _lFoot.position, rp = _rFoot.position;
            Quaternion lr = _lFoot.rotation, rr = _rFoot.rotation;
            _hips.rotation = Quaternion.AngleAxis(55f * b, root.right) * _hips.rotation;
            _hips.position -= root.forward * (0.14f * b) + Vector3.up * (0.03f * b);
            LegIK(_lThigh, _lCalf, _lFoot, lp, root.forward - root.right * 0.15f);
            LegIK(_rThigh, _rCalf, _rFoot, rp, root.forward + root.right * 0.15f);
            _lFoot.rotation = lr; _rFoot.rotation = rr;
        }

        /// <summary>脚の IK：太もも→すね→足首を target へ。膝は kneeDir の側へ曲げる。</summary>
        static void LegIK(Transform thigh, Transform calf, Transform foot, Vector3 target, Vector3 kneeDir)
        {
            if (thigh == null || calf == null || foot == null) return;
            TwoBoneIK(thigh, calf, foot, target, thigh.position + (calf.position - thigh.position) * 0.5f + kneeDir.normalized * 0.6f);
        }

        /// <summary>手を伸ばす：手のひらの中心（または人さし指の先）を goal.Pos へ。指先と手のひらの向きも合わせ、W で元の姿勢と混ぜる。</summary>
        void Reach(Arm a, HandGoal g)
        {
            if (a.Upper == null || a.Lower == null || a.Hand == null) return;
            Quaternion fu = a.Upper.rotation, fl = a.Lower.rotation, fh = a.Hand.rotation;
            var root = transform;
            Vector3 side = a.IsLeft ? -root.right : root.right;
            Vector3 pole = a.Upper.position - Vector3.up * 0.55f + side * 0.35f - root.forward * 0.15f;
            for (int k = 0; k < 2; k++)
            {
                Vector3 off = (g.Tip ? TipOf(a) : PalmCenter(a.Hand, a.Middle)) - a.Hand.position;
                TwoBoneIK(a.Upper, a.Lower, a.Hand, g.Pos - off, pole);
                if (g.Dir.sqrMagnitude > 1e-6f && g.Palm.sqrMagnitude > 1e-6f) AlignHand(a.Hand, a.Index, a.Middle, a.Little, a.IsLeft, g.Dir.normalized, g.Palm.normalized);
            }
            if (g.W < 0.999f)
            {
                Quaternion iu = a.Upper.rotation, il = a.Lower.rotation, ih = a.Hand.rotation;
                a.Upper.rotation = Quaternion.Slerp(fu, iu, g.W);
                a.Lower.rotation = Quaternion.Slerp(fl, il, g.W);
                a.Hand.rotation = Quaternion.Slerp(fh, ih, g.W);
            }
        }

        /// <summary>首と頭を回して target を見る（首 35%・頭 65%、最大 75°）。</summary>
        void LookAt(Vector3 target, float w)
        {
            if (_head == null) return;
            for (int k = 0; k < 2; k++)
            {
                var bone = k == 0 ? _neck : _head;
                if (bone == null) continue;
                Vector3 face = _head.rotation * _faceLocal;
                Vector3 want = target - Eye;
                if (want.sqrMagnitude < 1e-4f) return;
                var r = Quaternion.FromToRotation(face, want.normalized);
                r.ToAngleAxis(out float ang, out Vector3 axis);
                if (ang > 180f) ang -= 360f;
                ang = Mathf.Clamp(ang, -75f, 75f) * w * (k == 0 ? 0.35f : 1f);
                if (axis.sqrMagnitude < 1e-6f) continue;
                bone.rotation = Quaternion.AngleAxis(ang, axis) * bone.rotation;
            }
        }

        // ================= 小物と手 =================
        void HoldPhone(float t, float w, float look)
        {
            if (_phone == null || _left.Hand == null || _head == null) return;
            var root = transform;
            Vector3 fwd = root.forward, up = root.up, left = -root.right;
            // スマホ：胸の前（目の 0.30 m 下・体の 0.40 m 前、左へ 0.05 m。目から見て 50° ほど下）。画面を目に向け、見上げる間は少し下げる
            Vector3 eye = Eye;
            // 目からの位置で決める（しゃがむ・座るときも胸の前に来る）
            Vector3 p = eye - up * (0.30f + 0.08f * look) + fwd * (0.31f - 0.05f * look) + left * 0.05f;
            // 写真を撮る：目と撮る物を結ぶ線の上、目から 0.33 m
            if (D.PhoneAimW > 0f && Driven)
            {
                var aimDir = (D.PhoneAim - eye).normalized;
                p = Vector3.Lerp(p, eye + aimDir * 0.33f - up * 0.04f, D.PhoneAimW);
            }
            Vector3 toEye = (eye - p).normalized;
            Vector3 longUp = Vector3.ProjectOnPlane(up, toEye).normalized;
            var targetRot = Quaternion.LookRotation(toEye, longUp) * Quaternion.Inverse(Quaternion.LookRotation(_phoneScreen, _phoneLong));
            _phone.SetPositionAndRotation(Vector3.Lerp(_left.Hand.position, p, w), targetRot);
            // 左手：手のひらをスマホの裏の左下に当て、指は裏を右上へ斜めに通す（手首は左下。ひじは体のわき）
            float s = root.lossyScale.y;
            Vector3 phoneUp = _phone.rotation * _phoneLong, screenN = _phone.rotation * _phoneScreen;
            Vector3 phoneRight = Vector3.Cross(phoneUp, screenN).normalized; // 本人から見て右
            if (Vector3.Dot(phoneRight, root.right) < 0f) phoneRight = -phoneRight;
            var g = PhoneGrip;
            float slant = g[23] * Mathf.Deg2Rad;
            Vector3 handDir = (phoneUp * Mathf.Cos(slant) + phoneRight * Mathf.Sin(slant)).normalized;
            Vector3 palmAt = _phone.position + (-screenN * g[20] - phoneUp * g[21] - phoneRight * g[22]) * s;
            Vector3 pole = _left.Upper.position - up * 0.6f + left * 0.12f - fwd * 0.05f;
            for (int k = 0; k < 3; k++)
            {
                Vector3 handOff = PalmCenter(_left.Hand, _left.Middle) - _left.Hand.position;
                TwoBoneIK(_left.Upper, _left.Lower, _left.Hand, palmAt - handOff, pole);
                AlignHand(_left.Hand, _left.Index, _left.Middle, _left.Little, left: true, wantDir: handDir, wantPalm: screenN);
            }
            ShareTwist(_left, 0.6f);
        }

        /// <summary>手首のねじれを前腕に分ける（手の向きは変えない）。手だけを回すと、手首の皮が雑巾のように絞れて見える（2026-12-25）。</summary>
        static void ShareTwist(Arm a, float share)
        {
            Vector3 axis = (a.Hand.position - a.Lower.position).normalized;
            if (axis.sqrMagnitude < 0.5f) return;
            var hand = a.Hand.rotation;
            var delta = hand * Quaternion.Inverse(a.Lower.rotation * a.RestHand); // 休みの姿勢の手からの回り
            var v = new Vector3(delta.x, delta.y, delta.z);
            float ang = 2f * Mathf.Atan2(Vector3.Dot(v, axis), delta.w) * Mathf.Rad2Deg;
            ang = Mathf.DeltaAngle(0f, ang);
            a.Lower.rotation = Quaternion.AngleAxis(ang * share, axis) * a.Lower.rotation;
            a.Hand.rotation = hand;
        }

        void HoldBag(float t)
        {
            // 紙袋：右手の指の付け根で持ち手を握り、まっすぐ下に提げる（少し揺れる）
            if (_bag == null || _right.Hand == null || _right.Middle == null) return;
            var root = transform;
            Vector3 grip = PalmCenter(_right.Hand, _right.Middle) + (_right.Middle.position - _right.Hand.position).normalized * 0.02f;
            float swing = Mathf.Sin(t * Mathf.PI * 2f / 2.6f) * 2.5f;
            // 袋の下を真下に、幅を体の前後に向ける
            var hang = Quaternion.AngleAxis(swing, root.forward) * Quaternion.LookRotation(-Vector3.up, root.forward);
            _bag.SetPositionAndRotation(grip, hang * Quaternion.Inverse(Quaternion.LookRotation(_bagDown, _bagWide)));
        }

        static Vector3 PalmCenter(Transform hand, Transform middle) => middle != null ? Vector3.Lerp(hand.position, middle.position, 0.6f) : hand.position;

        /// <summary>手の向きを合わせる：指先の向き（手首→中指の付け根）を wantDir に、手のひらの向きを wantPalm に。</summary>
        static void AlignHand(Transform hand, Transform index, Transform middle, Transform little, bool left, Vector3 wantDir, Vector3 wantPalm)
        {
            if (index == null || middle == null || little == null) return;
            Vector3 dir = (middle.position - hand.position).normalized;
            Vector3 across = (index.position - little.position).normalized;
            Vector3 palm = (left ? Vector3.Cross(across, dir) : Vector3.Cross(dir, across)).normalized;
            if (dir.sqrMagnitude < 1e-6f || palm.sqrMagnitude < 1e-6f) return;
            var r = Quaternion.LookRotation(wantDir, wantPalm) * Quaternion.Inverse(Quaternion.LookRotation(dir, palm));
            hand.rotation = r * hand.rotation;
        }

        /// <summary>2 本の骨の IK：a（肩）→b（肘）→c（手首）。c を target へ、肘は pole の側に曲げる。</summary>
        static void TwoBoneIK(Transform a, Transform b, Transform c, Vector3 target, Vector3 pole)
        {
            Vector3 ap = a.position;
            float la = (b.position - ap).magnitude, lb = (c.position - b.position).magnitude;
            Vector3 toT = target - ap;
            float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(la - lb) + 1e-3f, la + lb - 1e-3f);
            Vector3 dir = toT.normalized;
            float cosA = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f);
            float angA = Mathf.Acos(cosA);
            Vector3 n = Vector3.Cross(dir, pole - ap);
            if (n.sqrMagnitude < 1e-8f) n = Vector3.Cross(dir, Vector3.up);
            Vector3 bend = Vector3.Cross(n.normalized, dir).normalized;
            Vector3 elbow = ap + dir * (cosA * la) + bend * (Mathf.Sin(angA) * la);
            a.rotation = Quaternion.FromToRotation(b.position - ap, elbow - ap) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, ap + dir * d - b.position) * b.rotation;
        }
    }
}

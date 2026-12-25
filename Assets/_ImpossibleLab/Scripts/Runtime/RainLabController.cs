using System;
using System.Collections.Generic;
using ImpossibleLab.Core;
using UnityEngine;

namespace ImpossibleLab
{
    /// <summary>
    /// RainLab（実験場）。RainSimulator を実時間で進め、計算された雨粒の軌跡と同じものだけを粒子で描く（見た目と計測を一致させる）。
    /// </summary>
    public sealed class RainLabController : MonoBehaviour
    {
        public ParticleSystem Rain;
        public Transform MannequinHeadTop;   // 判定円筒の頭頂（y = 1.75）
        public Renderer WetZone;             // 判定用シルエット
        public Material WetZoneNormal, WetZoneHit;
        public Transform DeviceAnchor;
        public Transform PlayerSpot;
        public Transform ConsoleSpot;
        public Transform BridgeSpot;
        public int MaxVisualDropsPerSecond = 450;

        RainSimulator _sim;
        float _elapsed, _duration, _hitFlash;
        // 床の濡れ（写真版の実験場。Art/LabPhoto/LabPhoto.shader の _WET）：降っている間に濡れていき、やむとゆっくり乾く。計算には使わない
        static readonly int RainId = Shader.PropertyToID("_IlabRain");
        float _fall, _wet, _rainHalf = 2.5f;
        readonly List<RainSimulator.DropSample> _samples = new List<RainSimulator.DropSample>(512);
        int _visualBudget;
        // はねた水（写真版だけ。見た目だけで、計算には使わない）：粒が布・床に当たった時刻に、そこから小さな水が跳ねる
        ParticleSystem _splash;
        readonly Queue<(float at, Vector3 pos)> _onCloth = new Queue<(float, Vector3)>(), _onFloor = new Queue<(float, Vector3)>();
        System.Random _rnd;
        public bool Running => _sim != null && !_sim.Finished;
        public float Elapsed => _elapsed;
        public RainSimulator Simulator => _sim;
        public event Action<RainExperimentResult> Completed;

        /// <summary>判定用マネキンの見た目：実験に出る人（LabHuman）。判定の円筒と計算は今までどおり（2026-12-01）。無ければ簡易の人型のまま。</summary>
        public LabHuman Human { get; private set; }

        /// <summary>簡易の人型（Torso・Head・Legs）を隠し、同じ場所に実験に出る人を立たせる。前は +Z（取り付け位置の前後と同じ）。</summary>
        public void SetupHuman(LabAssets a)
        {
            if (Human != null || MannequinHeadTop == null || MannequinHeadTop.parent == null) return;
            var man = MannequinHeadTop.parent;
            Human = LabHuman.Create(a, man);
            if (Human == null) return;
            foreach (var n in new[] { "Torso", "Head", "Legs" })
            {
                var t = man.Find(n);
                if (t != null) t.gameObject.SetActive(false);
            }
            // 名札も人に合わせる（「判定用の円筒モデル」は簡易の人型のときの文。円筒は計算にだけ使う。2026-12-08）
            var zl = man.Find("ZoneLabel");
            var label = zl != null ? zl.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
            if (label != null) label.text = $"人物モデル\n<size=75%>濡れ方は半径{RainSimulator.BodyRadius:0.##}mの円筒で計算</size>";
            // 判定の円筒は薄くし、奥側の面だけを描く（人の服・顔・髪に色が重ならない。2026-12-25）
            WetZoneNormal = Fainter(WetZoneNormal, 0.06f);
            WetZoneHit = Fainter(WetZoneHit, 0.16f);
            SetHit(false);
        }

        static Material Fainter(Material m, float alpha)
        {
            if (m == null) return null;
            var c = new Material(m);
            if (c.HasProperty("_BaseColor")) { var col = c.GetColor("_BaseColor"); col.a = alpha; c.SetColor("_BaseColor", col); }
            if (c.HasProperty("_Cull")) c.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Front);
            return c;
        }

        /// <summary>人の動きと向き（yaw：+Z からの角度）。headSteady は頭に付ける発明のとき（頭を大きく動かさない）。</summary>
        public void PoseHuman(LabHuman.Act act, float yawDeg, bool headSteady = false)
        {
            if (Human == null) return;
            Human.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            Human.HeadSteady = headSteady;
            Human.SetMode(act);
        }

        public void Begin(RainSimulator sim, RainExperimentConfig cfg)
        {
            _sim = sim; _elapsed = 0f; _duration = cfg.Clamped().DurationSec; _rainHalf = sim.RainHalf;
            if (Rain != null) { Rain.Clear(); Rain.Play(); }
            _onCloth.Clear(); _onFloor.Clear();
            if (_splash == null) _splash = MakeSplash();
            if (_splash != null) { _splash.Clear(); _splash.Play(); }
        }

        ParticleSystem MakeSplash()
        {
            var from = Rain != null ? Rain.GetComponent<ParticleSystemRenderer>() : null;
            if (from == null || from.sharedMaterial == null || from.sharedMaterial.shader.name != "ImpossibleLab/RainDrop") return null;
            var go = new GameObject("RainSplash");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false; main.startSpeed = 0f; main.startSize = 0.006f; main.maxParticles = 500;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = 1f;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.012f; r.lengthScale = 1f;
            r.sharedMaterial = from.sharedMaterial; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _rnd = new System.Random(5);
            return ps;
        }

        void Splash(Queue<(float at, Vector3 pos)> hits, int drops)
        {
            while (hits.Count > 0 && hits.Peek().at <= Time.time)
            {
                var h = hits.Dequeue();
                for (int k = 0; k < drops; k++)
                {
                    float a = (float)_rnd.NextDouble() * Mathf.PI * 2f, side = 0.25f + 0.55f * (float)_rnd.NextDouble();
                    _splash.Emit(new ParticleSystem.EmitParams
                    {
                        position = h.pos + Vector3.up * 0.004f,
                        velocity = new Vector3(Mathf.Cos(a) * side, 0.6f + 0.7f * (float)_rnd.NextDouble(), Mathf.Sin(a) * side),
                        startLifetime = 0.10f + 0.08f * (float)_rnd.NextDouble(),
                        startColor = new Color32(235, 242, 248, 200),
                        applyShapeToPosition = false,
                    }, 1);
                }
            }
        }

        public void Abort()
        {
            _sim = null;
            if (Rain != null) Rain.Clear();
            if (_splash != null) _splash.Clear();
            _onCloth.Clear(); _onFloor.Clear();
            SetHit(false);
        }

        void OnDisable() { _fall = _wet = 0f; Shader.SetGlobalVector(RainId, Vector4.zero); }

        void WetFloor()
        {
            float want = Running ? Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(RainExperimentConfig.MinIntensity, 50f, _sim.Result.Config.RainIntensity)) : 0f;
            _fall = Mathf.MoveTowards(_fall, want, Time.deltaTime * 1.5f);
            _wet = Mathf.MoveTowards(_wet, _fall > 0f ? 1f : 0f, Time.deltaTime * (_fall > 0f ? 0.1f + 0.3f * _fall : 0.02f));
            Shader.SetGlobalVector(RainId, new Vector4(_fall, _wet, Time.time % 1000f, _rainHalf));
        }

        void Update()
        {
            WetFloor();
            if (_splash != null) { Splash(_onCloth, 3); Splash(_onFloor, 2); }
            if (_hitFlash > 0f) { _hitFlash -= Time.deltaTime; if (_hitFlash <= 0f) SetHit(false); }
            if (_sim == null || _sim.Finished) return;
            _elapsed += Time.deltaTime;
            int target = Mathf.Min(_sim.TotalDrops, Mathf.CeilToInt(_sim.TotalDrops * Mathf.Clamp01(_elapsed / _duration)));
            int due = target - Mathf.RoundToInt(_sim.Progress * _sim.TotalDrops);
            if (due <= 0) return;
            _samples.Clear();
            _sim.Step(due, _samples);
            _visualBudget = Mathf.CeilToInt(MaxVisualDropsPerSecond * Time.deltaTime);
            int stride = Mathf.Max(1, _samples.Count / Mathf.Max(1, _visualBudget));
            var origin = transform.position;
            for (int i = 0; i < _samples.Count; i++)
            {
                var s = _samples[i];
                if (s.Outcome == RainSimulator.DropOutcome.HitBody) { _hitFlash = 0.15f; SetHit(true); }
                if (i % stride != 0 || Rain == null) continue;
                var ep = new ParticleSystem.EmitParams
                {
                    position = origin + s.Start,
                    velocity = _sim.DropVelocity,
                    startLifetime = Mathf.Max(0.02f, s.EndT),
                    startColor = s.Outcome == RainSimulator.DropOutcome.HitBody ? (Color32)LabTheme.AccentWarning : (Color32)new Color(0.75f, 0.85f, 0.95f, 0.8f),
                    applyShapeToPosition = false,
                };
                Rain.Emit(ep, 1);
                if (_splash == null) continue;
                var end = (Time.time + s.EndT, origin + s.Start + _sim.DropVelocity * s.EndT);
                if (s.Outcome == RainSimulator.DropOutcome.Blocked) _onCloth.Enqueue(end);
                else if (s.Outcome == RainSimulator.DropOutcome.Miss && i % (stride * 3) == 0) _onFloor.Enqueue(end);
            }
            if (_sim.Finished)
            {
                var r = _sim.Result;
                Completed?.Invoke(r);
            }
        }

        void SetHit(bool on)
        {
            if (WetZone != null && WetZoneNormal != null && WetZoneHit != null) WetZone.sharedMaterial = on ? WetZoneHit : WetZoneNormal;
        }
    }
}

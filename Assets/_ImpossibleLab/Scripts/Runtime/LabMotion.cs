using System.Collections.Generic;
using System.Linq;
using ImpossibleLab.Core;
using UnityEngine;

namespace ImpossibleLab
{
    /// <summary>
    /// 実験中の動きの表現（2026-12-01）。水・風・霧・ほこり・えさの粒、床を回る掃除、回る羽根やドラム、ふくらむ袋、折りたたみなど。
    /// 値は計算済みの結果と同じモデル（Core）から取り、時刻だけで決める（同じ実験なら同じ動き）。見た目だけで、計測の値は変えない。
    /// 部品の位置・回転・大きさを変えたときは、終わりに元へ戻す。
    /// </summary>
    public sealed partial class LabMotion
    {
        interface IFx { void Tick(float t); void Finish(); }

        readonly Transform _props;
        readonly LabAssets _assets;
        readonly Vector3 _mountOffset;
        readonly List<IFx> _fx = new List<IFx>();
        readonly Dictionary<Transform, (Vector3 p, Quaternion r, Vector3 s)> _saved = new Dictionary<Transform, (Vector3, Quaternion, Vector3)>();
        InventionView _view;
        CourseRun _run;
        float _dur;
        Material _soft;

        /// <summary>計算の向きの値（前から左へ 25°。CourseLabController の相手の置き方と同じ）。</summary>
        const float SideDeg = -25f, PropFarM = 3.5f;

        public LabMotion(Transform props, LabAssets assets, Vector3 mountOffset)
        {
            _props = props; _assets = assets; _mountOffset = mountOffset;
        }

        // ---------------- 入口 ----------------

        public void Begin(CourseRun run, InventionView view)
        {
            _run = run; _view = view; _dur = Mathf.Max(1f, run.Duration);
            var plan = run.Result.Plan; var dna = view != null ? view.Dna : null;
            if (plan == null || dna == null) return;
            bool Has(string b) => dna.FindBehavior(b) != null;
            string sc = run.Result.Scenario;
            if (sc == ExperimentCatalog.Stand)
            {
                if (Has("spray_water") && plan.Has("garden")) Add(new SprayFx(this, dna, plan));
                if (Has("blow_air")) Add(new BreezeFx(this, dna, plan));
                if ((Has("vacuum") || Has("scrub")) && plan.Has("floor")) Add(new SweepFx(this, dna, plan));
                if (Has("purify_air") && plan.Has("room")) Add(new DustFx(this, dna, plan));
                if (Has("humidify") && plan.Has("room")) Add(new MistFx(this, dna));
                if (Has("dispense") && plan.Has("dispense")) Add(new KibbleFx(this, dna, plan));
                if (Has("convey") && plan.Has("items")) Add(new ConveyFx(this, dna, plan));
                if (Has("rotate_table") && plan.Has("payload")) Add(new SpinFx(this, dna, plan));
                if (Has("fold") && plan.Has("bag")) Add(new FoldFx(this, dna, plan));
                if (Has("blow_air") || Has("vacuum") || Has("purify_air")) Add(new SpinChildrenFx(this, dna.Parts.Where(p => p.Type == "fan"), new[] { "BLADE", "HUB", "FAN" }, Vector3.up, 900f, 0f, _dur));
            }
            if (sc == ExperimentCatalog.SitStill && Has("massage")) Add(new KneadFx(this, dna));
            if (sc == ExperimentCatalog.SafetyCheck && Has("support_body")) Add(new SeatLoadFx(this, dna));
            if (sc == ExperimentCatalog.DropTest && Has("inflate")) Add(new InflateFx(this, dna, plan));
            if (sc == ExperimentCatalog.DailyUse && Has("generate_power")) Add(new CrankFx(this, dna, plan));
            if (sc == ExperimentCatalog.LiftTask && Has("hoist"))
            {
                var lift = run.Result.Metric("liftTime");
                float until = lift != null && lift.Value < ExperimentCatalog.LiftTimeout ? lift.Value : 0f;
                Add(new SpinChildrenFx(this, dna.Parts.Where(p => p.Type == "winch"), new[] { "DRUM" }, Vector3.right, -Mathf.Rad2Deg * dna.GetParameter("hoist", "speed", 0.15f) / 0.03f, 0f, until));
            }
            if (Spot.On) BeginField(sc, dna, plan); // 分野の実験 15 種類（LabMotionField.cs）
        }

        void Add(IFx fx) => _fx.Add(fx);

        /// <summary>毎フレーム（発明の位置を決めたあと）。t は実験の経過時間（秒）。</summary>
        public void Tick(float t) { foreach (var f in _fx) f.Tick(t); }

        /// <summary>実験が終わったとき：飛んでいる粒（水・霧・風）を消す。床のゴミや皿の中身はそのまま残す。</summary>
        public void Finish() { foreach (var f in _fx) f.Finish(); }

        /// <summary>片付け：動かした部品を元へ戻す（作った物は CourseProps と一緒に消える）。</summary>
        public void End()
        {
            foreach (var kv in _saved)
                if (kv.Key != null) { kv.Key.localPosition = kv.Value.p; kv.Key.localRotation = kv.Value.r; kv.Key.localScale = kv.Value.s; }
            _saved.Clear();
            _fx.Clear();
            EndField();
            // 実験ごとに作る粒の素材を消す（作った物は CourseProps と一緒に消える。2026-12-03 まで残っていた）
            if (_soft != null) { Object.Destroy(_soft); _soft = null; }
        }

        // ---------------- 共通の道具 ----------------

        void Save(Transform t)
        {
            if (t != null && !_saved.ContainsKey(t)) _saved[t] = (t.localPosition, t.localRotation, t.localScale);
        }

        (Vector3 p, Quaternion r, Vector3 s) Original(Transform t) => _saved.TryGetValue(t, out var v) ? v : (t.localPosition, t.localRotation, t.localScale);

        Transform Part(string id) => id != null && _view != null && _view.Parts.TryGetValue(id, out var t) ? t : null;

        /// <summary>部品（と子）の見た目の外形（ワールド）。</summary>
        static Bounds WorldBounds(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        /// <summary>ワールドの点を実験場（CourseProps）の座標へ。</summary>
        Vector3 Local(Vector3 world) => _props.InverseTransformPoint(world);
        Vector3 LocalDir(Vector3 world) => _props.InverseTransformDirection(world);

        static Vector3 Ahead(float d, float y)
        {
            float a = SideDeg * Mathf.Deg2Rad;
            return new Vector3(d * Mathf.Sin(a), y, d * Mathf.Cos(a));
        }

        static float Hash(int i, int salt = 0)
        {
            uint h = (uint)(i * 374761393 + salt * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f;
        }

        static float Frac(float x) => x - Mathf.Floor(x);

        Material Soft
        {
            get
            {
                if (_soft == null && _assets != null && _assets.RainParticle != null)
                {
                    _soft = new Material(_assets.RainParticle) { name = "FxSoft" };
                    var tex = _assets.LensGlow != null && _assets.LensGlow.HasProperty("_BaseMap") ? _assets.LensGlow.GetTexture("_BaseMap") : null;
                    if (tex != null) _soft.SetTexture("_BaseMap", tex);
                }
                return _soft;
            }
        }

        GameObject Prim(PrimitiveType type, string name, Vector3 localPos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_props, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (m != null) r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            LabProps.Dress(go, _assets);
            return go;
        }

        /// <summary>粒を位置で描く（ParticleSystem を描くだけに使う。動きは毎フレームこちらで決める）。</summary>
        sealed class Dots
        {
            readonly ParticleSystem _ps;
            readonly ParticleSystem.Particle[] _buf;
            readonly bool _solid;
            int _n;

            /// <summary>mesh：粒を板ではなく形で描く（餌の粒など）。</summary>
            public Dots(Transform parent, Material mat, int max, bool stretch, Mesh mesh = null)
            {
                var go = new GameObject(stretch ? "FxStreaks" : "FxDots");
                go.transform.SetParent(parent, false);
                _ps = go.AddComponent<ParticleSystem>();
                _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = _ps.main;
                main.playOnAwake = false; main.loop = true; main.duration = 1000f; main.maxParticles = max;
                main.simulationSpace = ParticleSystemSimulationSpace.Local; main.startLifetime = 1000f; main.startSpeed = 0f; main.gravityModifier = 0f;
                var em = _ps.emission; em.enabled = false;
                var sh = _ps.shape; sh.enabled = false;
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                r.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
                // 粒の速さはごく小さくして向きだけに使い（シミュレーションで位置がずれない）、伸ばす長さは velocityScale で決める
                if (stretch) { r.velocityScale = 4f; r.lengthScale = 1f; }
                if (mesh != null) { r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = mesh; r.enableGPUInstancing = false; r.alignment = ParticleSystemRenderSpace.Local; _solid = true; }
                _buf = new ParticleSystem.Particle[max];
                _ps.Play();
            }

            public void Clear() => _n = 0;

            /// <summary>vel：伸ばす向き × 長さ（m）。</summary>
            public void Add(Vector3 pos, float size, Color c, Vector3 vel = default)
            {
                if (_n >= _buf.Length) return;
                _buf[_n] = new ParticleSystem.Particle
                {
                    position = pos, startSize = size, startColor = c, velocity = vel * 0.25f,
                    remainingLifetime = 900f, startLifetime = 1000f, randomSeed = (uint)(_n + 1),
                };
                if (_solid) _buf[_n].rotation3D = new Vector3(Hash(_n, 21), Hash(_n, 22), Hash(_n, 23)) * 360f;
                _n++;
            }

            public void Commit() => _ps.SetParticles(_buf, _n);
        }

        static readonly Color Water = new Color(0.62f, 0.82f, 1f, 0.9f), Air = new Color(0.92f, 0.97f, 1f, 0.7f), Mist = new Color(0.94f, 0.97f, 1f, 0.32f),
            Dust = new Color(0.55f, 0.47f, 0.36f, 0.95f), Kibble = new Color(0.55f, 0.36f, 0.2f, 1f);

        // ================= 水を出す：花壇へ降る水の粒 =================
        sealed class SprayFx : IFx
        {
            readonly LabMotion _m; readonly Dots _dots; readonly Transform _nozzle; readonly SpinChildrenFx _spin;
            readonly bool _rot; readonly float _spray, _theta, _near, _reach, _gardenZ;
            const int N = 140;

            public SprayFx(LabMotion m, InventionDna dna, ExperimentPlan plan)
            {
                _m = m;
                var b = dna.FindBehavior("spray_water");
                var spec = dna.FindPart(b.TargetPart ?? "");
                _nozzle = m.Part(b.TargetPart);
                _rot = spec?.Type == "sprinkler";
                _spray = _rot ? 360f : dna.GetParameter("spray_water", "sprayDeg", 30f);
                _theta = Mathf.Clamp(dna.GetParameter("spray_water", "aimDeg", 20f), -10f, 75f) * Mathf.Deg2Rad;
                float h = BlockHeight(dna, spec);
                var r = SprayModel.Evaluate(dna.GetParameter("spray_water", "flowLpm", 2f), dna.GetParameter("spray_water", "pressureKPa", 150f), _spray, dna.GetParameter("spray_water", "aimDeg", 20f), h, null, _rot);
                float d = plan.Get("garden", "distanceM"), k = d > PropFarM ? PropFarM / d : 1f;
                _reach = Mathf.Max(0.1f, r.ReachM * k); _near = Mathf.Clamp(r.NearM * k, 0.05f, _reach);
                _dots = new Dots(m._props, m._assets.RainDrop != null ? m._assets.RainDrop : m._assets.RainParticle, N, true);
                _gardenZ = Mathf.Min(d, PropFarM);
                if (_rot && spec != null) _spin = new SpinChildrenFx(m, new[] { spec }, new[] { "HEAD", "ARM", "TIP", "ACC" }, Vector3.up, 120f, 0f, m._dur);
            }

            static float BlockHeight(InventionDna dna, PartSpec p) =>
                (dna.Mount == "ground" || dna.Mount == "fixed") && p != null ? Mathf.Max(0.05f, p.Position.y) : BodyGeometry.MountHeight(dna.Mount);

            Vector3 Start()
            {
                if (_nozzle == null) return _m.Local(_m._view.transform.position);
                var b = WorldBounds(_nozzle);
                return _m.Local(new Vector3(b.center.x, b.max.y, b.center.z));
            }

            public void Tick(float t)
            {
                _spin?.Tick(t);
                _dots.Clear();
                var s0 = Start();
                // 花壇の真ん中へ向ける（発明は人型モデルの左にあるので、真正面から少し右へ）
                var to = new Vector3(0f, 0f, _gardenZ) - s0; to.y = 0f;
                float yaw0 = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                float g = RealityModel.Gravity, cos = Mathf.Cos(_theta), tan = Mathf.Tan(_theta);
                for (int i = 0; i < N; i++)
                {
                    float R = Mathf.Lerp(_near, _reach, Mathf.Sqrt(Hash(i, 1)));
                    float hgt = Mathf.Max(0.02f, s0.y + R * tan);
                    float v = Mathf.Sqrt(g * R * R / (2f * cos * cos * hgt));
                    float T = R / Mathf.Max(0.01f, v * cos);
                    if (t < Hash(i, 3) * T + 0.2f) continue; // 出し始めは手前から順に
                    float yaw = _rot ? t * 120f + (i % 3) * 120f + (Hash(i, 2) - 0.5f) * 14f : yaw0 + (Hash(i, 2) - 0.5f) * _spray;
                    float p = Frac(t / T + Hash(i, 3)) * T;
                    var dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    var pos = s0 + dir * (v * cos * p) + Vector3.up * (v * Mathf.Sin(_theta) * p - 0.5f * g * p * p);
                    var vel = dir * (v * cos) + Vector3.up * (v * Mathf.Sin(_theta) - g * p);
                    _dots.Add(pos, 0.006f + 0.005f * Hash(i, 9), Water, vel.normalized * 0.05f);
                }
                _dots.Commit();
            }

            public void Finish() { _dots.Clear(); _dots.Commit(); }
        }

        // ================= 風を送る：吹き出しの筋と、相手の吹き流し =================
        sealed class BreezeFx : IFx
        {
            readonly LabMotion _m; readonly Dots _dots; readonly Transform _fan, _flag;
            readonly float _radius, _reach, _speed, _windAtTarget;
            readonly Vector3 _target;
            readonly bool _hasTarget;
            const int N = 40;

            public BreezeFx(LabMotion m, InventionDna dna, ExperimentPlan plan)
            {
                _m = m;
                var b = dna.FindBehavior("blow_air");
                var spec = dna.FindPart(b.TargetPart ?? "");
                _fan = m.Part(b.TargetPart);
                _radius = spec != null ? BlockParts.FaceDiameter(spec) * 0.45f : 0.04f;
                _speed = Mathf.Clamp(dna.GetParameter("blow_air", "airSpeed", 4f) * 0.5f, 0.8f, 3f);
                var reach = m._run.Result.Metric("breezeReachM");
                _reach = Mathf.Clamp(reach != null ? reach.Value : 2f, 0.4f, PropFarM);
                _dots = new Dots(m._props, m.Soft, N, true);
                _hasTarget = plan.Has("breeze");
                if (_hasTarget)
                {
                    float d = Mathf.Min(plan.Get("breeze", "distanceM"), PropFarM);
                    _target = Ahead(d, 1.0f);
                    var at = m._run.Result.Metric("breezeAtTargetMs");
                    _windAtTarget = at != null ? at.Value : 0f;
                    // 吹き流し：棒の上（高さ 1.6 m）から下がる細い布
                    var pivot = new GameObject("BreezeFlag").transform;
                    pivot.SetParent(m._props, false);
                    pivot.localPosition = Ahead(d, 1.58f);
                    var cloth = m.Prim(PrimitiveType.Cube, "FlagCloth", Vector3.zero, new Vector3(0.025f, 0.2f, 0.004f), m._assets != null ? m._assets.AccentOrange : null);
                    cloth.transform.SetParent(pivot, false);
                    cloth.transform.localPosition = new Vector3(0f, -0.1f, 0f);
                    _flag = pivot;
                }
            }

            Vector3 Dir(Vector3 start)
            {
                var up = _fan != null ? _m.LocalDir(_fan.up) : Vector3.forward;
                var want = _hasTarget ? (_target - start) : _m.LocalDir(_m._view.transform.forward);
                if (Vector3.Dot(up, want) < 0f) up = -up;
                return up.normalized;
            }

            public void Tick(float t)
            {
                _dots.Clear();
                var s0 = _fan != null ? _m.Local(WorldBounds(_fan).center) : _m.Local(_m._view.transform.position);
                var dir = Dir(s0);
                var side = Vector3.Cross(dir, Vector3.up).sqrMagnitude > 1e-4f ? Vector3.Cross(dir, Vector3.up).normalized : Vector3.right;
                var up2 = Vector3.Cross(side, dir);
                for (int i = 0; i < N; i++)
                {
                    if (t < Hash(i, 5) * 0.8f) continue;
                    float s = Frac(t * _speed / _reach + Hash(i, 4)) * _reach;
                    float a = Hash(i, 6) * Mathf.PI * 2f, rr = _radius * Mathf.Sqrt(Hash(i, 7)) + s * 0.18f * Hash(i, 8);
                    var pos = s0 + dir * s + (side * Mathf.Cos(a) + up2 * Mathf.Sin(a)) * rr;
                    float alpha = Air.a * (1f - s / _reach) * Mathf.Clamp01(s / 0.08f);
                    _dots.Add(pos, 0.02f, new Color(Air.r, Air.g, Air.b, alpha), dir * 0.12f);
                }
                _dots.Commit();
                if (_flag != null)
                {
                    // 相手に届く風が強いほど、吹き流しが風下へ上がる（風を感じる速さの 3 倍で水平近く）
                    float k = Mathf.Clamp01(_windAtTarget / (3f * BlockCoefficients.V("breezeFeelMs")));
                    var w = _target - s0; w.y = 0f;
                    float yaw = Mathf.Atan2(w.x, w.z) * Mathf.Rad2Deg;
                    float lift = Mathf.Clamp01(t / 1.2f) * (70f * k + 8f * k * Mathf.Sin(t * 9f));
                    _flag.localRotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(lift, 0f, 0f);
                }
            }

            public void Finish() { _dots.Clear(); _dots.Commit(); }
        }

        // ================= 吸い込む・拭く：床を行き来し、通った所のゴミ・汚れを取る =================
        sealed class SweepFx : IFx
        {
            readonly LabMotion _m;
            readonly List<Vector3> _path = new List<Vector3>();
            readonly List<float> _len = new List<float>();
            readonly float _total, _lift, _hx, _hz, _picked, _stainLeft;
            readonly bool _vacuum, _scrub;
            readonly List<(Transform t, Vector3 s, Vector3 p, bool pick)> _debris = new List<(Transform, Vector3, Vector3, bool)>();
            readonly List<(Transform t, Vector3 s)> _stains = new List<(Transform, Vector3)>();
            readonly Dictionary<Transform, float> _hit = new Dictionary<Transform, float>();
            float _yaw;

            public SweepFx(LabMotion m, InventionDna dna, ExperimentPlan plan)
            {
                _m = m;
                _vacuum = dna.FindBehavior("vacuum") != null; _scrub = dna.FindBehavior("scrub") != null;
                var pr = m._run.Result.Metric("pickedRatio"); _picked = pr != null ? pr.Value : 0f;
                var sl = m._run.Result.Metric("stainLeft"); _stainLeft = sl != null ? sl.Value : 1f;
                // 発明の外形（発明の座標）：底の高さと、前後・左右の半分
                var v = m._view.transform;
                Vector3 lo = Vector3.one * float.MaxValue, hi = Vector3.one * float.MinValue;
                foreach (var r in v.GetComponentsInChildren<Renderer>())
                {
                    var b = r.bounds;
                    for (int k = 0; k < 8; k++)
                    {
                        var c = v.InverseTransformPoint(new Vector3((k & 1) == 0 ? b.min.x : b.max.x, (k & 2) == 0 ? b.min.y : b.max.y, (k & 4) == 0 ? b.min.z : b.max.z));
                        lo = Vector3.Min(lo, c); hi = Vector3.Max(hi, c);
                    }
                }
                if (lo.x > hi.x) { lo = -Vector3.one * 0.1f; hi = Vector3.one * 0.1f; }
                _lift = -lo.y + 0.007f;
                _hx = Mathf.Max(0.05f, Mathf.Max(-lo.x, hi.x)); _hz = Mathf.Max(0.05f, Mathf.Max(-lo.z, hi.z));
                // 道具の幅で床を行き来する（横に進むので、発明の奥行きが横の幅になる）
                float s = Mathf.Min(2.4f, Mathf.Sqrt(Mathf.Max(0.5f, plan.Get("floor", "areaM2")))), cz = 0.35f + s * 0.5f;
                var toolSpec = dna.FindPart((dna.FindBehavior("vacuum") ?? dna.FindBehavior("scrub")).TargetPart ?? "");
                float tool = toolSpec != null ? (toolSpec.Type == "roller" ? ScrubModel.WidthM(toolSpec) : Mathf.Abs(toolSpec.Scale.x)) : 0.2f;
                float lane = Mathf.Clamp(Mathf.Max(tool, _hx * 1.6f), 0.12f, s * 0.5f);
                float x0 = -s * 0.5f + _hz, x1 = s * 0.5f - _hz, z0 = cz - s * 0.5f + _hx, z1 = cz + s * 0.5f - _hx;
                if (x1 < x0) { x0 = x1 = 0f; }
                if (z1 < z0) { z0 = z1 = cz; }
                bool right = true;
                for (float z = z0; z <= z1 + 1e-4f; z += lane)
                {
                    _path.Add(new Vector3(right ? x0 : x1, 0f, z));
                    _path.Add(new Vector3(right ? x1 : x0, 0f, z));
                    right = !right;
                }
                for (int i = 1; i < _path.Count; i++) { _len.Add((_path[i] - _path[i - 1]).magnitude); _total += _len[_len.Count - 1]; }
                foreach (Transform c in m._props)
                {
                    if (c.name == "Debris") _debris.Add((c, c.localScale, c.localPosition, Hash(_debris.Count, 9) < _picked));
                    else if (c.name == "Stain") _stains.Add((c, c.localScale));
                }
                _yaw = 90f;
            }

            void Pose(float t, out Vector3 p, out float yawTarget)
            {
                const float Start = 0.4f;
                float avail = Mathf.Max(1f, _m._dur - Start - 0.6f);
                float d = Mathf.Clamp01((t - Start) / avail) * _total;
                p = _path.Count > 0 ? _path[0] : Vector3.zero; yawTarget = 90f;
                for (int i = 0; i < _len.Count; i++)
                {
                    var a = _path[i]; var b = _path[i + 1];
                    var dir = b - a;
                    if (dir.sqrMagnitude > 1e-6f) yawTarget = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                    if (d <= _len[i] || i == _len.Count - 1) { p = Vector3.Lerp(a, b, _len[i] > 1e-5f ? Mathf.Clamp01(d / _len[i]) : 1f); break; }
                    d -= _len[i];
                }
            }

            public void Tick(float t)
            {
                Pose(t, out var p, out float want);
                _yaw = Mathf.MoveTowardsAngle(_yaw, want, 360f * Time.deltaTime);
                var rot = Quaternion.Euler(0f, _yaw, 0f);
                var v = _m._view.transform;
                v.SetPositionAndRotation(_m._props.TransformPoint(p + Vector3.up * _lift), _m._props.rotation * rot);
                var inv = Quaternion.Inverse(rot);
                // 通った所：発明の外形の下にあるゴミ・汚れ
                foreach (var (dt, s, pos, pick) in _debris)
                {
                    if (dt == null) continue;
                    var rel = inv * (pos - p);
                    if (!_hit.ContainsKey(dt) && Mathf.Abs(rel.x) < _hx && Mathf.Abs(rel.z) < _hz + 0.02f && _vacuum && pick) _hit[dt] = t;
                    if (_hit.TryGetValue(dt, out float at))
                    {
                        float k = Mathf.Clamp01((t - at) / 0.2f);
                        dt.localScale = s * (1f - k);
                        dt.localPosition = Vector3.Lerp(pos, new Vector3(p.x, pos.y + 0.02f, p.z), k);
                    }
                }
                foreach (var (st, s) in _stains)
                {
                    if (st == null || !_scrub) continue;
                    var rel = inv * (st.localPosition - p);
                    if (!_hit.ContainsKey(st) && Mathf.Abs(rel.x) < _hx + 0.08f && Mathf.Abs(rel.z) < _hz + 0.06f) _hit[st] = t;
                    if (_hit.TryGetValue(st, out float at))
                    {
                        float k = Mathf.Clamp01((t - at) / 0.6f), f = Mathf.Lerp(1f, Mathf.Sqrt(Mathf.Clamp01(_stainLeft)), k);
                        st.localScale = new Vector3(s.x * f, s.y, s.z * f);
                    }
                }
            }

            public void Finish() { }
        }

        // ================= 空気をきれいにする：部屋のほこりが吸い込まれて減る =================
        sealed class DustFx : IFx
        {
            readonly LabMotion _m; readonly Dots _dots; readonly Transform _intake;
            readonly Vector3[] _home; readonly float[] _gone;
            const int N = 54;

            public DustFx(LabMotion m, InventionDna dna, ExperimentPlan plan)
            {
                _m = m;
                _intake = m.Part(dna.FindBehavior("purify_air").TargetPart);
                var ach = m._run.Result.Metric("airChangesH");
                float n = Mathf.Max(0.01f, ach != null ? ach.Value : 1f);
                float s = Mathf.Min(3f, Mathf.Sqrt(Mathf.Max(1f, plan.Get("room", "areaM2"))));
                var c = Ahead(s * 0.5f + 0.4f, 0f);
                var q = Quaternion.Euler(0f, SideDeg, 0f);
                _home = new Vector3[N]; _gone = new float[N];
                float hour = Mathf.Max(1f, m._dur - 1.5f); // 実験の時間で 1 時間を見せる
                for (int i = 0; i < N; i++)
                {
                    _home[i] = c + q * new Vector3((Hash(i, 1) - 0.5f) * s * 0.9f, 0.25f + Hash(i, 2) * 1.6f, (Hash(i, 3) - 0.5f) * s * 0.9f);
                    // 空気がよく混ざる部屋：ほこりは e^(−回数 × 時間) で減る。i 番目が吸い込まれる時刻
                    _gone[i] = 0.5f + (-Mathf.Log(1f - Hash(i, 4) * 0.999f) / n) * hour;
                }
                _dots = new Dots(m._props, m.Soft, N, false);
            }

            public void Tick(float t)
            {
                _dots.Clear();
                var to = _intake != null ? _m.Local(WorldBounds(_intake).center) : _m.Local(_m._view.transform.position);
                for (int i = 0; i < N; i++)
                {
                    var home = _home[i] + new Vector3(Mathf.Sin(t * 0.6f + i) * 0.04f, Mathf.Sin(t * 0.45f + i * 1.7f) * 0.03f, Mathf.Cos(t * 0.5f + i * 0.9f) * 0.04f);
                    float k = Mathf.Clamp01((t - _gone[i]) / 1.2f);
                    if (k >= 1f) continue;
                    var pos = Vector3.Lerp(home, to, k * k);
                    _dots.Add(pos, 0.05f * (1f - 0.7f * k), Dust);
                }
                _dots.Commit();
            }

            public void Finish() { }
        }

        // ================= 加湿：霧化器から上がる霧 =================
        sealed class MistFx : IFx
        {
            readonly LabMotion _m; readonly Dots _dots; readonly Transform _atom; readonly int _n;

            public MistFx(LabMotion m, InventionDna dna)
            {
                _m = m;
                _atom = m.Part(dna.FindBehavior("humidify").TargetPart);
                _n = Mathf.Clamp(Mathf.RoundToInt(dna.GetParameter("humidify", "mistMlH", 300f) / 10f), 12, 48);
                _dots = new Dots(m._props, m.Soft, 48, false);
            }

            public void Tick(float t)
            {
                _dots.Clear();
                Vector3 top;
                if (_atom != null) { var b = WorldBounds(_atom); top = _m.Local(new Vector3(b.center.x, b.max.y, b.center.z)); }
                else top = _m.Local(_m._view.transform.position);
                const float Life = 2.6f;
                for (int i = 0; i < _n; i++)
                {
                    if (t < 0.3f + Hash(i, 1) * Life) continue;
                    float p = Frac(t / Life + Hash(i, 1));
                    float a = Hash(i, 2) * Mathf.PI * 2f;
                    var drift = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (0.16f * p) + new Vector3(Mathf.Sin(t * 1.3f + i), 0f, 0f) * 0.02f;
                    var pos = top + Vector3.up * (0.02f + 0.55f * p) + drift;
                    float alpha = Mist.a * (1f - p) * Mathf.Clamp01(p * 6f);
                    _dots.Add(pos, 0.04f + 0.14f * p, new Color(Mist.r, Mist.g, Mist.b, alpha));
                }
                _dots.Commit();
            }

            public void Finish() { _dots.Clear(); _dots.Commit(); }
        }

        // ================= 決まった量を出す：出口から皿へ落ちる粒 =================
        sealed class KibbleFx : IFx
        {
            readonly LabMotion _m; readonly Dots _dots; readonly Transform _disp;
            readonly int _count; readonly float _interval;
            Vector3 _bowl;
            const int PerPortion = 7;
            const float Flight = 0.45f;

            public KibbleFx(LabMotion m, InventionDna dna, ExperimentPlan plan)
            {
                _m = m;
                _disp = m.Part(dna.FindBehavior("dispense").TargetPart);
                _count = Mathf.Clamp(Mathf.RoundToInt(plan.Get("dispense", "count")), 1, 30);
                _interval = Mathf.Max(0.3f, (m._dur - 1.2f) / _count);
                // 粒は、段ボールと同じ茶色の素材を使った小さなかけらの形で描く（形が無ければ、これまでの板）
                var bit = PartKitLibrary.Find(m._assets, "prop_crumb", "box"); var brown = PartKitLibrary.Find(m._assets, "prop_crate", "box");
                bool solid = bit != null && brown != null && bit.Key == "KIT_prop_crumb_box" && brown.Key == "KIT_prop_crate_box";
                _dots = new Dots(m._props, solid ? brown.Material : m._assets.RainParticle, _count * PerPortion, false, solid ? bit.Mesh : null);
            }

            bool _placed;

            /// <summary>皿とはかりを出口の前の床へ寄せる（出口から落ちて入る位置）。発明を実験場に置いたあとに 1 回。</summary>
            void PlaceBowl()
            {
                _placed = true;
                var outlet = Outlet();
                var fwd = _disp != null ? _m.LocalDir(_disp.forward) : Vector3.forward; fwd.y = 0f;
                fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
                var b = _disp != null ? WorldBounds(_disp) : new Bounds(_m._view.transform.position, Vector3.one * 0.1f);
                _bowl = new Vector3(outlet.x, 0f, outlet.z) + fwd * 0.12f;
                foreach (Transform c in _m._props)
                    if (c.name == "Scale" || c.name == "Bowl" || c.name == "BowlRim")
                        c.localPosition = new Vector3(_bowl.x, c.localPosition.y, _bowl.z);
            }

            Vector3 Outlet()
            {
                if (_disp == null) return _m.Local(_m._view.transform.position);
                var b = WorldBounds(_disp);
                var c = _m.Local(b.center);
                var f = _m.LocalDir(_disp.forward); f.y = 0f; f = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
                return new Vector3(c.x, Mathf.Max(0.08f, _m.Local(b.min).y + 0.25f * b.size.y), c.z) + f * (0.5f * Mathf.Max(b.size.x, b.size.z) * 0.9f);
            }

            public void Tick(float t)
            {
                if (!_placed) PlaceBowl();
                _dots.Clear();
                var o = Outlet();
                for (int k = 0; k < _count; k++)
                {
                    float t0 = 0.5f + k * _interval;
                    if (t < t0) break;
                    for (int j = 0; j < PerPortion; j++)
                    {
                        int id = k * PerPortion + j;
                        float a = Mathf.Clamp01((t - t0 - j * 0.04f) / Flight);
                        if (t < t0 + j * 0.04f) continue;
                        float ang = Hash(id, 1) * Mathf.PI * 2f, rad = 0.045f * Mathf.Sqrt(Hash(id, 2));
                        // 皿の底（床から 2.3 cm）に積もり、真ん中ほど高い
                        var end = _bowl + new Vector3(Mathf.Cos(ang) * rad, 0.028f + 0.003f * k * Hash(id, 5) * (1f - rad / 0.06f), Mathf.Sin(ang) * rad);
                        var start = o + new Vector3((Hash(id, 3) - 0.5f) * 0.02f, 0f, 0f);
                        var pos = new Vector3(Mathf.Lerp(start.x, end.x, a), Mathf.Lerp(start.y, end.y, a * a), Mathf.Lerp(start.z, end.z, a));
                        _dots.Add(pos, 0.011f, Kibble);
                    }
                }
                _dots.Commit();
            }

            public void Finish() { }
        }

        // ================= ベルトで運ぶ：ベルトの上を流れる箱 =================
        sealed class ConveyFx : IFx
        {
            readonly LabMotion _m; readonly Transform _belt;
            readonly List<Transform> _items = new List<Transform>();
            readonly float _speed, _interval, _len, _itemLen;
            readonly bool _slips;

            public ConveyFx(LabMotion m, InventionDna dna, ExperimentPlan plan)
            {
                _m = m;
                var b = dna.FindBehavior("convey");
                var spec = dna.FindPart(b.TargetPart ?? "");
                _belt = m.Part(b.TargetPart);
                _speed = Mathf.Max(0.01f, dna.GetParameter("convey", "beltSpeed", 0.2f));
                _itemLen = plan.Get("items", "lengthM");
                var r = ConveyModel.Evaluate(_speed, dna.GetParameter("convey", "inclineDeg", 0f), ConveyModel.LengthM(spec), plan.Get("items", "kg"), _itemLen, plan.Get("items", "perMin"), ConveyModel.CapacityKg(spec));
                _slips = r.Slips;
                float want = Mathf.Max(1f, plan.Get("items", "perMin"));
                _interval = Mathf.Max(r.SpacingM / _speed, 60f / want);
                _len = spec != null ? Mathf.Abs(spec.Scale.z) : 0.6f;
                float w = spec != null ? Mathf.Abs(spec.Scale.x) : 0.3f;
                int n = Mathf.Clamp(Mathf.CeilToInt((_len + 0.8f) / Mathf.Max(0.05f, _speed * _interval)) + 2, 2, 16);
                var mat = m._assets != null ? m._assets.AccentOrange : null;
                for (int i = 0; i < n; i++)
                {
                    var go = m.Prim(PrimitiveType.Cube, "ConveyItem", Vector3.zero, new Vector3(Mathf.Min(_itemLen, w * 0.8f), Mathf.Min(0.2f, _itemLen * 0.6f), _itemLen), mat);
                    go.SetActive(false);
                    _items.Add(go.transform);
                }
            }

            public void Tick(float t)
            {
                if (_belt == null) return;
                // ベルトの上面（部品の座標で y = +0.5）を、後ろ（z = −0.5）から前（+0.5）へ
                var top0 = _m.Local(_belt.TransformPoint(new Vector3(0f, 0.5f, -0.5f)));
                var top1 = _m.Local(_belt.TransformPoint(new Vector3(0f, 0.5f, 0.5f)));
                var along = (top1 - top0).normalized;
                var rot = Quaternion.LookRotation(along, Vector3.up);
                int pool = _items.Count;
                foreach (var it in _items) it.gameObject.SetActive(false);
                int newest = Mathf.FloorToInt((t - 0.4f) / _interval);
                for (int k = Mathf.Max(0, newest - pool + 1); k <= newest; k++)
                {
                    var it = _items[k % pool];
                    float age = t - 0.4f - k * _interval;
                    if (age < 0f) continue;
                    float h = it.localScale.y;
                    float s = _slips ? Mathf.Min(0.05f, age * 0.1f) : age * _speed;      // 傾きで滑る：載せた所から進まない
                    var pos = top0 + along * (_itemLen * 0.5f + s) + Vector3.up * (h * 0.5f);
                    float over = _itemLen * 0.5f + s - _len;
                    if (over > 0f)
                    {
                        // 前の端を越えたら、ベルトの速さのまま前へ飛び出して床へ落ち、床で 0.8 秒止まってから消える
                        float tf = over / _speed, land = Mathf.Sqrt(2f * Mathf.Max(0.01f, top1.y) / RealityModel.Gravity);
                        if (tf > land + 0.8f) continue;
                        float tt = Mathf.Min(tf, land);
                        pos = top1 + along * (_speed * tt) + Vector3.up * (h * 0.5f - 0.5f * RealityModel.Gravity * tt * tt);
                        pos.y = Mathf.Max(h * 0.5f, pos.y);
                    }
                    it.gameObject.SetActive(true);
                    it.localPosition = pos;
                    it.localRotation = rot;
                }
            }

            public void Finish() { }
        }

        // ================= 台を回す：回る皿と載せた物（滑るなら外へずれて落ちる） =================
        sealed class SpinFx : IFx
        {
            readonly LabMotion _m; readonly Transform _table, _platter, _mat, _item;
            readonly float _w, _ramp, _r0, _half, _size, _slipAt, _aOut;
            readonly bool _slides;

            public SpinFx(LabMotion m, InventionDna dna, ExperimentPlan plan)
            {
                _m = m;
                var b = dna.FindBehavior("rotate_table");
                var target = dna.FindPart(b.TargetPart ?? "");
                var spec = target?.Type == "turntable" ? target : dna.Parts.FirstOrDefault(p => p.Type == "turntable") ?? target;
                _table = spec != null ? m.Part(spec.Id) : null;
                _platter = _table != null ? _table.Find("PLATTER") : null;
                _mat = _table != null ? _table.Find("PLATTER_MAT") : null;
                float rpm = dna.GetParameter("rotate_table", "rpm", 5f);
                _w = rpm * 6f; // 度/秒
                _ramp = BlockCoefficients.V("spinRampSec");
                _size = plan.Get("payload", "sizeM");
                var r = SpinModel.Evaluate(rpm, SpinModel.DiameterM(spec), plan.Get("payload", "kg"), _size, SpinModel.CapacityKg(spec));
                _r0 = r.RadiusM; _half = SpinModel.DiameterM(spec) * 0.5f;
                _slides = r.SlideMargin < 1f;
                float wr = rpm * 2f * Mathf.PI / 60f;
                _aOut = Mathf.Max(0.3f, wr * wr * _r0 - BlockCoefficients.V("groundFriction") * RealityModel.Gravity);
                _slipAt = _slides ? _ramp * Mathf.Clamp01(r.SlideMargin) : float.MaxValue;
                var go = m.Prim(PrimitiveType.Cube, "SpinItem", Vector3.zero, Vector3.one * _size, m._assets != null ? m._assets.AccentOrange : null);
                _item = go.transform;
                if (_platter != null) { m.Save(_platter); if (_mat != null) m.Save(_mat); } else if (_table != null) m.Save(_table);
            }

            float Angle(float t) => t < _ramp ? _w * t * t / (2f * _ramp) : _w * (t - _ramp * 0.5f);

            public void Tick(float t)
            {
                if (_table == null) return;
                float ang = Angle(Mathf.Max(0f, t - 0.3f));
                var spinT = _platter != null ? _platter : _table;
                var o = _m.Original(spinT);
                spinT.localRotation = o.r * Quaternion.AngleAxis(ang, Vector3.up);
                if (_platter != null && _mat != null) _mat.localRotation = _m.Original(_mat).r * Quaternion.AngleAxis(ang, Vector3.up);
                var b = WorldBounds(_table);
                var c = _m.Local(b.center); float top = _m.Local(b.max).y;
                float r = _r0, y = top + _size * 0.5f;
                float tt = t - 0.3f;
                if (_slides && tt > _slipAt)
                {
                    float d = tt - _slipAt;
                    r = _r0 + 0.5f * _aOut * d * d;
                    if (r > _half + _size * 0.3f)
                    {
                        // 縁から落ちる
                        float dEdge = Mathf.Sqrt(2f * (_half + _size * 0.3f - _r0) / _aOut), fallT = d - dEdge;
                        r = _half + _size * 0.3f + 0.3f * fallT;
                        y = Mathf.Max(_size * 0.5f, top + _size * 0.5f - 0.5f * RealityModel.Gravity * fallT * fallT);
                        ang = Angle(_slipAt + dEdge);
                    }
                }
                var dir = Quaternion.Euler(0f, ang, 0f) * Vector3.right;
                _item.localPosition = new Vector3(c.x, y, c.z) + dir * r;
                _item.localRotation = Quaternion.Euler(0f, ang, 0f);
            }

            public void Finish() { }
        }

        // ================= 折りたたむ・広げる：たたんだ形から広げ、最後にまたたたむ。横にかばん =================
        sealed class FoldFx : IFx
        {
            readonly LabMotion _m;
            readonly Vector3 _folded, _pivot;
            readonly float _open;

            public FoldFx(LabMotion m, InventionDna dna, ExperimentPlan plan)
            {
                _m = m;
                var b = dna.FindBehavior("fold");
                var target = dna.FindPart(b.TargetPart ?? "");
                var r = FoldModel.Evaluate(dna, target, dna.GetParameter("fold", "sections", 3f), dna.GetParameter("fold", "openSec", 2f));
                FoldModel.Bounds(dna, out var size);
                float n = Mathf.Max(1, r.Sections);
                if (target?.Type == "umbrella_frame") _folded = new Vector3(0.14f, 1f / n, 0.14f);
                else if (target?.Type == "telescopic") _folded = new Vector3(1f, 1f / n, 1f);
                else _folded = size.x >= size.z ? new Vector3(1f / n, 1f, 1f) : new Vector3(1f, 1f, 1f / n);
                _open = Mathf.Clamp(r.DeploySec, 0.4f, m._dur * 0.45f);
                // たたむ・広げる中心：発明のいちばん下の真ん中（発明の座標）
                var v = m._view.transform;
                var bb = WorldBounds(v);
                var lc = v.InverseTransformPoint(new Vector3(bb.center.x, bb.min.y, bb.center.z));
                _pivot = lc;
                m.Save(v);
                // しまうかばん：口の開いた箱（中の長さ = かばんに入る長さ）を、発明の前の床に
                float len = plan.Get("bag", "lengthM");
                var at = m._mountOffset + new Vector3(0.05f, 0f, 0.62f);
                var dark = m._assets != null ? m._assets.DarkMetal : null;
                m.Prim(PrimitiveType.Cube, "BagBottom", at + new Vector3(0f, 0.01f, 0f), new Vector3(len + 0.04f, 0.02f, 0.16f), dark);
                foreach (float sx in new[] { -1f, 1f })
                    m.Prim(PrimitiveType.Cube, "BagWall", at + new Vector3(sx * (len * 0.5f + 0.01f), 0.07f, 0f), new Vector3(0.02f, 0.12f, 0.16f), dark);
                m.Prim(PrimitiveType.Cube, "BagWall", at + new Vector3(0f, 0.07f, -0.07f), new Vector3(len + 0.04f, 0.12f, 0.02f), dark);
            }

            float Openness(float t)
            {
                float close = _m._dur - 2.0f;
                if (t < 0.6f) return 0f;
                if (t < 0.6f + _open) return Mathf.SmoothStep(0f, 1f, (t - 0.6f) / _open);
                if (t < close) return 1f;
                return 1f - Mathf.SmoothStep(0f, 1f, (t - close) / 1.2f);
            }

            public void Tick(float t)
            {
                var v = _m._view.transform;
                float a = Openness(t);
                var s = Vector3.Lerp(_folded, Vector3.one, a);
                var o = _m.Original(v);
                v.localScale = Vector3.Scale(o.s, s);
                // 下の真ん中を動かさない
                v.position += v.rotation * (Vector3.Scale(_pivot, o.s) - Vector3.Scale(_pivot, v.localScale));
            }

            public void Finish() { }
        }

        // ================= もむ：もみ玉が小さく回りながら当たる =================
        sealed class KneadFx : IFx
        {
            readonly LabMotion _m; readonly List<Transform> _balls = new List<Transform>();

            public KneadFx(LabMotion m, InventionDna dna)
            {
                _m = m;
                foreach (var p in dna.Parts.Where(p => p.Type == "massage_ball")) { var t = m.Part(p.Id); if (t != null) { m.Save(t); _balls.Add(t); } }
            }

            public void Tick(float t)
            {
                for (int i = 0; i < _balls.Count; i++)
                {
                    var b = _balls[i]; var o = _m.Original(b);
                    float a = t * 2f * Mathf.PI * 0.9f + i * Mathf.PI;
                    float r = 0.006f * Mathf.Clamp01(t / 0.6f);
                    b.localPosition = o.p + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f);
                    b.localRotation = o.r * Quaternion.AngleAxis(t * 200f * (i % 2 == 0 ? 1f : -1f), Vector3.forward);
                }
            }

            public void Finish() { }
        }

        // ================= 体を支える：座面に人の重さの箱を載せる =================
        sealed class SeatLoadFx : IFx
        {
            readonly LabMotion _m; readonly Transform _seat, _load;
            readonly float _h;

            public SeatLoadFx(LabMotion m, InventionDna dna)
            {
                _m = m;
                var spec = dna.Parts.FirstOrDefault(p => p.Type == "seat") ?? dna.FindPart(dna.FindBehavior("support_body").TargetPart ?? "");
                _seat = spec != null ? m.Part(spec.Id) : null;
                float w = spec != null ? Mathf.Abs(spec.Scale.x) * 0.7f : 0.3f, d = spec != null ? Mathf.Abs(spec.Scale.z) * 0.7f : 0.3f;
                _h = 0.16f;
                _load = m.Prim(PrimitiveType.Cube, "SeatLoad", Vector3.zero, new Vector3(w, _h, d), m._assets != null ? m._assets.AccentOrange : null).transform;
            }

            public void Tick(float t)
            {
                if (_seat == null) return;
                var b = WorldBounds(_seat);
                var top = _m.Local(new Vector3(b.center.x, b.max.y, b.center.z));
                float k = Mathf.Clamp01((t - 0.3f) / 0.7f);
                float drop = 0.45f * (1f - k * k);
                _load.localPosition = top + Vector3.up * (_h * 0.5f + drop);
                _load.localRotation = Quaternion.Inverse(_m._props.rotation) * _m._view.transform.rotation;
            }

            public void Finish() { }
        }

        // ================= ふくらませる：落ち始めに気づいてふくらみ、床でつぶれる =================
        sealed class InflateFx : IFx
        {
            readonly LabMotion _m; readonly List<Transform> _bags = new List<Transform>();
            readonly float _detect, _sec, _fall;
            readonly bool _pre, _inflated;

            public InflateFx(LabMotion m, InventionDna dna, ExperimentPlan plan)
            {
                _m = m;
                var b = dna.FindBehavior("inflate");
                var bag = dna.FindPart(b.TargetPart ?? "");
                float? src = InflateModel.SourceSec(dna, bag, out _);
                _pre = !src.HasValue;
                _detect = BlockCoefficients.V("fallDetectSec");
                _sec = _pre ? 0f : Mathf.Max(dna.GetParameter("inflate", "inflateSec", 0.5f), src.Value);
                _fall = Mathf.Sqrt(2f * plan.Get("drop", "heightM") / RealityModel.Gravity);
                _inflated = _pre || _fall >= _detect + _sec;
                foreach (var p in dna.Parts.Where(p => p.Type == "airbag"))
                {
                    var t = m.Part(p.Id);
                    if (t == null) continue;
                    m.Save(t); _bags.Add(t);
                    // しぼんだ袋：いちばん薄い向き（ふくらむ厚み）は 12%、ほかは 45%
                    var sc = new Vector3(Mathf.Abs(p.Scale.x), Mathf.Abs(p.Scale.y), Mathf.Abs(p.Scale.z));
                    int thin = sc.y <= sc.x && sc.y <= sc.z ? 1 : sc.x <= sc.z ? 0 : 2;
                    var flat = Vector3.one * 0.45f; flat[thin] = 0.12f;
                    _flat.Add((flat, thin));
                }
            }

            readonly List<(Vector3 flat, int thin)> _flat = new List<(Vector3, int)>();

            public void Tick(float t)
            {
                float f = _pre ? 1f : Mathf.Clamp01((t - _detect) / Mathf.Max(0.02f, _sec));
                f = 1f - (1f - f) * (1f - f);
                // 床でつぶれて戻る（ふくらみ切っていれば大きく、間に合わなければ少しだけ）
                float sq = t >= _fall ? (_inflated ? 0.35f : 0.1f) * Mathf.Exp(-(t - _fall) * 7f) : 0f;
                for (int i = 0; i < _bags.Count; i++)
                {
                    var b = _bags[i]; var o = _m.Original(b);
                    var (flat, thin) = _flat[i];
                    var k = Vector3.Lerp(flat, Vector3.one, f) * (1f + sq * 0.4f);
                    k[thin] = Mathf.Lerp(flat[thin], 1f, f) * (1f - sq);
                    b.localScale = Vector3.Scale(o.s, k);
                }
            }

            public void Finish() { }
        }

        // ================= 発電する：回す時間だけクランクが回る =================
        sealed class CrankFx : IFx
        {
            readonly SpinChildrenFx _spin;

            public CrankFx(LabMotion m, InventionDna dna, ExperimentPlan plan)
            {
                float hours = plan.Get("usage", "hoursPerDay"), use0 = EnergyModel.UseStart(hours);
                float crank0 = Mathf.Max(0f, use0 - 1f), minutes = GenerateModel.Minutes(dna);
                float t0 = crank0 / 24f * DailyUseScenario.PlaybackSec;
                float len = Mathf.Max(0.9f, minutes / 60f / 24f * DailyUseScenario.PlaybackSec);
                _spin = new SpinChildrenFx(m, dna.Parts.Where(p => p.Type == "hand_generator"), new[] { "CRANK", "CRANK_KNOB" }, Vector3.right, 720f, t0, t0 + len);
            }

            public void Tick(float t) => _spin.Tick(t);
            public void Finish() { }
        }

        // ================= 子の部品を軸のまわりに回す（ファンの羽根・ドラム・クランク・スプリンクラーの頭） =================
        sealed class SpinChildrenFx : IFx
        {
            readonly LabMotion _m;
            readonly List<Transform> _kids = new List<Transform>();
            readonly Vector3 _axis;
            readonly float _degPerSec, _from, _until;

            public SpinChildrenFx(LabMotion m, IEnumerable<PartSpec> parts, string[] names, Vector3 axis, float degPerSec, float from, float until)
            {
                _m = m; _axis = axis; _degPerSec = degPerSec; _from = from; _until = until;
                foreach (var p in parts)
                {
                    var t = m.Part(p.Id);
                    if (t == null) continue;
                    foreach (var n in names) { var k = t.Find(n); if (k != null) { m.Save(k); _kids.Add(k); } }
                }
            }

            public void Tick(float t)
            {
                float run = Mathf.Clamp(t, _from, Mathf.Max(_from, _until)) - _from;
                // 回り始めと止まるときは 0.3 秒で速さを変える
                float ang = _degPerSec * run;
                foreach (var k in _kids) { var o = _m.Original(k); k.localRotation = o.r * Quaternion.AngleAxis(ang, _axis); }
            }

            public void Finish() { }
        }
    }
}

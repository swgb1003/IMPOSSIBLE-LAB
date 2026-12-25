using System;
using System.Collections.Generic;
using System.Linq;
using ImpossibleLab.Core;
using TMPro;
using UnityEngine;

namespace ImpossibleLab
{
    /// <summary>
    /// ObstacleCourse / FlightDeck（実験場 TestZone 内）。CourseSimulator が計算した軌跡をそのまま再生する（見た目と計測を一致させる）。
    /// 障害物・案内役・人型モデルは実行時にプリミティブで作り、終わったら片付ける。雨の判定用マネキンは実験中だけ隠す。
    /// </summary>
    public sealed class CourseLabController : MonoBehaviour
    {
        LabAssets _assets;
        RainLabController _rain;
        Transform _props, _leader, _pilot;
        readonly List<Renderer> _obstacleRenderers = new List<Renderer>();
        CourseRun _run;
        InventionView _view;
        float _elapsed, _flash;
        int _frame, _collisionsShown;
        TextMeshProUGUI _sign;
        string _signDefault;

        public bool Running => _run != null && _frame < _run.Frames.Count;
        public CourseRun Run => _run;
        public float Elapsed => _elapsed;
        public int CollisionsSoFar => _collisionsShown;
        public CourseFrame? CurrentFrame => _run != null && _run.Frames.Count > 0 ? _run.Frames[Mathf.Min(_frame, _run.Frames.Count - 1)] : (CourseFrame?)null;
        public event Action<RainExperimentResult> Completed;
        /// <summary>実験場で動かしている発明品（確認用）。</summary>
        public Transform DeviceView => _view != null ? _view.transform : null;
        public event Action Collided;

        // ---- 実験に出る人（2026-12-02）：段取り（LabHumanDirector）が、製品を使う動きを決める ----
        LabHuman _actor;
        LabHumanDirector _director;
        float _pre;
        /// <summary>実験に出ている人（確認用）。いなければ null。</summary>
        public LabHuman Actor => _director != null ? _actor : null;
        /// <summary>スイッチを押している間（実験の時計を進める前）か。</summary>
        public bool InPreRoll => _director != null && _pre < _director.PreRoll;
        /// <summary>人の今の細かい動き（確認用）。</summary>
        public string HumanMoment => _director != null ? _director.Moment : "";
        /// <summary>靴の部品をはいているとき、靴と足のずれ（m、確認用）。はいていなければ −1。</summary>
        public float ShoeGap => _director != null ? _director.ShoeGap : -1f;
        /// <summary>スイッチを押し始めてからの時間（確認用）。</summary>
        public float PreElapsed => _pre;

        /// <summary>人を用意して段取りを始める（発明を最初の位置に置いたあと）。人のモデルが無ければ何もしない（簡易の人型のまま）。</summary>
        void StartDirector(string mount)
        {
            if (_assets == null || _assets.LabHuman == null) return;
            if (_actor == null) _actor = LabHuman.Create(_assets, transform);
            if (_actor == null) return;
            _pre = 0f;
            _director = LabHumanDirector.Begin(transform, _props, _assets, _actor, _view, _run, mount, _spot, _deviceSize);
        }

        bool HasActorModel => _assets != null && _assets.LabHuman != null;

        public void Init(LabAssets assets, RainLabController rain)
        {
            _assets = assets; _rain = rain;
            var sign = transform.Find("Sign_RainLab");
            if (sign != null) { _sign = sign.GetComponentInChildren<TextMeshProUGUI>(true); _signDefault = _sign != null ? _sign.text : null; }
        }

        /// <summary>組み立て式の実験（ScenarioLab）で、発明品を人型モデルのどこに見せるか（取り付け位置から決める見た目だけのずれ）。</summary>
        Vector3 _mountOffset;

        public void Begin(CourseRun run, InventionView view, string mount = null)
        {
            Cleanup();
            _run = run; _view = view; _elapsed = 0f; _frame = 0; _collisionsShown = 0;
            // 地面を走る・置く発明は、発明の中心より下にある部品（車輪など）が床に埋まらないよう、いちばん下を床に合わせる
            // 落とす実験も、床に当たったとき発明のいちばん下（袋・緩衝材）が床に着くようにする（2026-12-01。前は原点より下の部品が床に沈んだ）
            bool dropTest = run.Result.IsScenarioLab && (run.Result.Plan?.Scenario ?? run.Result.Scenario) == ExperimentCatalog.DropTest;
            _floorLift = mount == "ground" || mount == "fixed" || dropTest || (mount == null && run.Result.Environment == LabEnvironments.ObstacleCourse) ? FloorLift(view) : 0f;
            SetMannequin(false);
            _props = new GameObject("CourseProps").transform;
            _props.SetParent(transform, false);
            if (run.Result.IsScenarioLab) { BeginScenarioLab(run, mount); return; }
            bool carrier = run.Result.Environment == LabEnvironments.ObstacleCourse;
            if (_sign != null) _sign.text = carrier ? "障害物コース" : "飛行デッキ";
            var L = run.Layout;
            Pad("StartPad", L.Start, _assets != null ? _assets.AccentBlue : null);
            Pad("GoalPad", L.Goal, _assets != null ? _assets.AccentOrange : null);
            for (int i = 1; i < L.Route.Count; i++)
            {
                var a = L.Route[i - 1]; var b = L.Route[i];
                int n = Mathf.Max(1, Mathf.FloorToInt((b - a).magnitude / 0.5f));
                for (int k = 0; k < n; k++)
                {
                    var p = Vector2.Lerp(a, b, (float)k / n);
                    Prim(PrimitiveType.Cube, "RouteDot", new Vector3(p.x, 0.004f, p.y), new Vector3(0.06f, 0.006f, 0.06f), _assets != null ? _assets.DarkMetal : null);
                }
            }
            _obstacleRenderers.Clear();
            foreach (var o in L.Obstacles)
            {
                var go = Prim(PrimitiveType.Cylinder, "Obstacle", new Vector3(o.x, 0.35f, o.y), new Vector3(o.z * 2f, 0.35f, o.z * 2f), _assets != null ? _assets.AccentOrange : null);
                _obstacleRenderers.Add(go.GetComponent<Renderer>());
            }
            if (!HasActorModel)
            {
                if (carrier) _leader = Figure("Leader", _assets != null ? _assets.Mannequin : null);
                else _pilot = Figure("Pilot", _assets != null ? _assets.Mannequin : null);
            }
            if (_view != null)
            {
                _view.SetActive(false); // 試用の追従・浮遊は止め、軌跡で動かす
                _view.ExtraOffset = Vector3.zero;
            }
            Apply(run.Frames.Count > 0 ? run.Frames[0] : default);
            StartDirector(mount);
        }

        /// <summary>
        /// 組み立て式の実験の見た目（プリミティブのみ。明るさ・日差しの見た目は7週目）。計測は開始時に計算済みで、ここでは記録を再生するだけ。
        /// </summary>
        float _floorLift;

        /// <summary>発明の原点から、いちばん下の見た目までの高さ（下にはみ出していなければ 0）。</summary>
        static float FloorLift(InventionView view)
        {
            if (view == null) return 0f;
            float min = float.MaxValue;
            foreach (var r in view.GetComponentsInChildren<Renderer>())
                if (r.enabled && r.gameObject.activeInHierarchy) min = Mathf.Min(min, r.bounds.min.y);
            return min == float.MaxValue ? 0f : Mathf.Max(0f, view.transform.position.y - min);
        }

        void BeginScenarioLab(CourseRun run, string mount)
        {
            var plan = run.Result.Plan;
            string scenario = plan?.Scenario ?? run.Result.Scenario;
            if (_sign != null) _sign.text = PlanCandidates.ScenarioLabel(scenario);
            // 人型モデル（雨の判定用マネキン）は、物を落とす実験以外では立たせておく。近づいて離れる実験では、動く人型モデルを別に置く
            if (_rain != null) _rain.PoseHuman(LabHuman.Act.Stand, 0f); // 前は +Z（取り付け位置の前後と同じ）
            // 人のモデルがあるときは、雨の判定用マネキン（判定の円筒つき）は隠し、実験に出る人を段取りで動かす
            SetMannequin(!HasActorModel && scenario != ExperimentCatalog.DropTest && scenario != ExperimentCatalog.ApproachDevice && scenario != ExperimentCatalog.StepOver
                && scenario != ExperimentCatalog.LiftTask);
            if (scenario == ExperimentCatalog.ApproachDevice && !HasActorModel) _leader = Figure("Approacher", _assets != null ? _assets.Mannequin : null);
            _mountOffset = Vector3.zero;
            bool check = System.Array.IndexOf(ExperimentCatalog.CheckScenarioIds, scenario) >= 0 && scenario != ExperimentCatalog.StepOver;
            if (scenario == ExperimentCatalog.Stand || scenario == ExperimentCatalog.SitStill || scenario == ExperimentCatalog.DailyUse || check)
                _mountOffset = mount == "back" ? new Vector3(0f, 0f, -0.22f) : mount == "head" || mount == "air" ? Vector3.zero
                    // 床に置く・設置する発明は、操作パネルから見て人型モデルの陰にならないよう左に置く（見た目だけ。2026-12-01）
                    : mount == "ground" || mount == "fixed" ? new Vector3(-0.55f, 0f, 0.28f)
                    : new Vector3(0f, 0f, 0.28f);
            // 床に置く発明は床の上に、設置する発明は計算と同じ高さに置く（2026-12-01。前は取り付け位置の高さ 0.3 m・2.4 m に浮いていた）
            _restY = null;
            bool still = scenario == ExperimentCatalog.Stand || scenario == ExperimentCatalog.SitStill || scenario == ExperimentCatalog.DailyUse || (check && scenario != ExperimentCatalog.StepOver);
            var sdna = _view != null ? _view.Dna : null;
            if (still && sdna != null && sdna.Parts.Count > 0)
            {
                if (mount == "ground") _restY = 0f;
                else if (mount == "fixed" && FixedFromFloor(sdna)) _restY = 0f;
            }
            BeginFieldStage(scenario, mount, plan, sdna);
            // 持ち上げ：発明は床に置いたまま（記録の Device.y は持ち上げた高さで、発明の位置ではない）
            var L = run.Layout;
            if (L != null)
            {
                foreach (var t in L.Targets)
                    Prim(PrimitiveType.Cylinder, "Target", new Vector3(t.x, 0.5f, t.y), new Vector3(0.24f, 0.5f, 0.24f), _assets != null ? _assets.AccentBlue : null);
                _obstacleRenderers.Clear();
                foreach (var o in L.Obstacles)
                {
                    var go = Prim(PrimitiveType.Cylinder, "Obstacle", new Vector3(o.x, 0.6f, o.y), new Vector3(o.z * 2f, 0.6f, o.z * 2f), _assets != null ? _assets.AccentOrange : null);
                    _obstacleRenderers.Add(go.GetComponent<Renderer>());
                }
            }
            if (scenario == ExperimentCatalog.LiftTask && plan != null) BeginLift(plan);
            if (scenario == ExperimentCatalog.ClimbSlope && plan != null)
            {
                // 坂：中央を x = 0 に置き、z 軸まわりに傾けた板（計算と同じ寸法）
                float a = plan.Get("slope", "angleDeg"), len = plan.Get("slope", "lengthM"), th = a * Mathf.Deg2Rad;
                var ramp = Prim(PrimitiveType.Cube, "Slope", new Vector3(0f, 0.5f * len * Mathf.Sin(th) - 0.02f, ClimbSlopeScenario.LaneZ), new Vector3(len, 0.04f, 1.0f), _assets != null ? _assets.DarkMetal : null);
                ramp.transform.localRotation = Quaternion.Euler(0f, 0f, a);
                // 板を支える脚（見た目だけ）：高い端と真ん中の両わき。低い所には置かない
                foreach (float k in new[] { 0.44f, 0f })
                {
                    float top = (0.5f + k) * len * Mathf.Sin(th) - 0.045f;
                    if (top < 0.12f) continue;
                    foreach (float sz in new[] { -0.44f, 0.44f })
                        Prim(PrimitiveType.Cylinder, "SlopeLeg", new Vector3(k * len * Mathf.Cos(th), top * 0.5f, ClimbSlopeScenario.LaneZ + sz), new Vector3(0.06f, top * 0.5f, 0.06f), _assets != null ? _assets.DarkMetal : null);
                }
                if (plan.Has("payload"))
                {
                    float size = plan.Get("payload", "sizeM");
                    _payload = Prim(PrimitiveType.Cube, "Payload", Vector3.zero, Vector3.one * size, _assets != null ? _assets.AccentOrange : null).transform;
                }
            }
            // 確かめる実験：水たまり（深さは計算と同じ）と段差の箱
            if (scenario == ExperimentCatalog.OutdoorWeather && plan != null && plan.Get("outdoor", "puddleM") > 0f)
            {
                float d = plan.Get("outdoor", "puddleM");
                Prim(PrimitiveType.Cylinder, "Puddle", new Vector3(0f, d * 0.5f, 0.15f), new Vector3(1.4f, d * 0.5f, 1.1f), _assets != null ? _assets.AccentBlue : null);
            }
            if (scenario == ExperimentCatalog.StepOver && plan != null)
            {
                float h = plan.Get("step", "heightM");
                Prim(PrimitiveType.Cube, "Step", new Vector3(0f, h * 0.5f, CheckScenario.StepEdgeZ + 0.6f), new Vector3(1.2f, h, 1.2f), _assets != null ? _assets.DarkMetal : null);
            }
            if (scenario == ExperimentCatalog.DropTest)
                Prim(PrimitiveType.Cylinder, "DropPad", new Vector3(0f, 0.005f, 0f), new Vector3(0.9f, 0.005f, 0.9f), _assets != null ? _assets.AccentOrange : null);
            if (plan != null) BeginEverydayProps(plan, scenario);
            if (_view != null) { _view.SetActive(false); _view.ExtraOffset = Vector3.zero; }
            // 実験中の動き（水・風・霧・掃除・回る部品など。2026-12-01）
            if (_view != null && plan != null) { _motion = new LabMotion(_props, _assets, _mountOffset) { Spot = _spot, DeviceSize = _deviceSize }; _motion.Begin(run, _view); }
            Apply(run.Frames.Count > 0 ? run.Frames[0] : default);
            StartDirector(mount);
        }

        LabMotion _motion;

        // ---- 分野の実験 15 種類（2026-12-25）：舞台は FieldStage、動きは LabMotionField、人は LabHumanField ----
        FieldStage.Spot _spot;
        Vector3 _deviceSize;

        /// <summary>発明の置き場所を舞台に合わせる：台・床・棚・水槽・空。身に付ける・手に持つ発明は、これまでどおり取り付け位置に置く。</summary>
        void BeginFieldStage(string scenario, string mount, ExperimentPlan plan, InventionDna dna)
        {
            _spot = default; _deviceSize = Vector3.zero;
            if (!FieldCatalog.Is(scenario) || _view == null) return;
            var v = _view.transform;
            var rot = v.rotation;
            v.rotation = Quaternion.identity;
            bool any = false; var b = new Bounds(v.position, Vector3.zero);
            foreach (var r in _view.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (any) b.Encapsulate(r.bounds); else { b = r.bounds; any = true; }
            }
            float lift = v.position.y - b.min.y;     // 発明の原点から、いちばん下まで（原点が下の端より低ければ負）
            v.rotation = rot;
            _deviceSize = b.size;
            // 部品を床からの実際の高さに置いた設計（壁の手すりなど）は、原点を床に合わせて台に載せない
            bool real = mount == "fixed" && PartsAtRealHeight(dna);
            _spot = FieldStage.Of(scenario, mount, real ? Vector3.one * 2f : b.size, plan);
            if (real) { _spot.BaseY = 0f; lift = 0f; }
            if (_spot.Placed) { _mountOffset = _spot.At; _restY = _spot.BaseY; _floorLift = lift; }
            else if (scenario == FieldCatalog.WaterSurface) { _mountOffset = _spot.At; _floorLift = 0f; }
            else if (scenario == FieldCatalog.AirDescent) _floorLift = lift;
            else _mountOffset = mount == "back" ? new Vector3(0f, 0f, -0.22f) : mount == "head" || mount == "air" ? Vector3.zero : new Vector3(0f, 0f, 0.28f);
        }

        /// <summary>留守の実験：看板に何日目かを出す。</summary>
        void ShowDay(float t)
        {
            if (_sign == null || _run.Result.Scenario != FieldCatalog.AwayCare || _run.Result.Plan == null) return;
            int days = Mathf.Max(1, Mathf.RoundToInt(_run.Result.Plan.Get("away", "days")));
            int day = Mathf.Clamp(1 + Mathf.FloorToInt(days * Mathf.InverseLerp(FieldStage.LeaveAt, FieldStage.BackAt, t)), 1, days);
            if (day == _day) return;
            _day = day; _sign.text = $"{PlanCandidates.ScenarioLabel(FieldCatalog.AwayCare)}　{day} 日目";
        }
        int _day;

        Transform _payload;
        float? _restY;
        static readonly HashSet<string> HighFixed = new HashSet<string> { "illuminate", "detect", "alert", "sun_shade", "show_display" };

        /// <summary>設置する発明を、原点を床に置いて見せるか（false は設置の高さ 2.4 m に置く）。
        /// 部品を実際の高さに置いた設計（玄関の板・天井の吊り上げなど）と、高さを使わない機能（水を出す・風を送る・掃除など）は床から。
        /// 照明・検知・知らせる・日よけ・画面は、計算が設置の高さを使うので、その高さに置く。実験場と研究室の試用で同じ決まりを使う。</summary>
        public static bool FixedFromFloor(InventionDna dna)
        {
            if (dna == null || dna.Parts.Count == 0) return true;
            return PartsAtRealHeight(dna) || !dna.Behaviors.Any(b => HighFixed.Contains(b.Type));
        }

        /// <summary>部品を床からの実際の高さに置いた設計か（いちばん下の部品が 0.3 m 以上。玄関の板・天井の吊り上げなど）。</summary>
        public static bool PartsAtRealHeight(InventionDna dna) =>
            dna != null && dna.Parts.Count > 0 && dna.Parts.Min(p => p.Position.y - LayoutFixer.Half(p).y) >= 0.3f;

        /// <summary>見せる距離の上限（m）。これより遠い相手は、実験場の奥の壁の手前まで寄せて置く（計算の距離は変えない）。</summary>
        const float PropFarM = 3.5f;
        /// <summary>相手を置く向き（前から左へ、度）。真正面に置くと、操作パネルから見て人型モデルの陰に隠れるため（距離は計算と同じ）。</summary>
        const float PropSideDeg = -25f;

        static Vector3 Ahead(float d, float y)
        {
            float a = PropSideDeg * Mathf.Deg2Rad;
            return new Vector3(d * Mathf.Sin(a), y, d * Mathf.Cos(a));
        }

        /// <summary>
        /// 機能 第1弾の追加（2026-12-01）の環境：花壇・風を当てる相手・画面を見る人・スマホと間の壁・歩く道。
        /// 発明の前（+z）に置く。プリミティブだけで、計算の値は変えない。
        /// </summary>
        void BeginEverydayProps(ExperimentPlan plan, string scenario)
        {
            Material blue = _assets != null ? _assets.AccentBlue : null, dark = _assets != null ? _assets.DarkMetal : null, orange = _assets != null ? _assets.AccentOrange : null;
            float Near(float d) => Mathf.Min(d, PropFarM);
            if (plan.Has("garden"))
            {
                // 花壇は計算と同じく真正面（水の扇形の向き）。土と、まわりの縁
                float d = Near(plan.Get("garden", "distanceM")), w = plan.Get("garden", "widthM"), dep = plan.Get("garden", "depthM");
                Prim(PrimitiveType.Cube, "Garden", new Vector3(0f, 0.06f, d), new Vector3(w, 0.12f, dep), dark);
                foreach (float sz in new[] { -1f, 1f })
                {
                    Prim(PrimitiveType.Cube, "GardenEdge", new Vector3(0f, 0.08f, d + sz * dep * 0.5f), new Vector3(w + 0.08f, 0.16f, 0.04f), orange);
                    Prim(PrimitiveType.Cube, "GardenEdge", new Vector3(sz * w * 0.5f, 0.08f, d), new Vector3(0.04f, 0.16f, dep), orange);
                }
            }
            if (plan.Has("breeze"))
            {
                float d = Near(plan.Get("breeze", "distanceM"));
                Prim(PrimitiveType.Cylinder, "BreezeTarget", Ahead(d, 0.8f), new Vector3(0.05f, 0.8f, 0.05f), blue);
                Prim(PrimitiveType.Cylinder, "BreezeBase", Ahead(d, 0.005f), new Vector3(0.4f, 0.005f, 0.4f), blue);
            }
            if (plan.Has("viewer"))
            {
                float d = Near(plan.Get("viewer", "distanceM"));
                Prim(PrimitiveType.Cylinder, "ViewerSpot", Ahead(d, 0.005f), new Vector3(0.6f, 0.005f, 0.6f), blue);
                Prim(PrimitiveType.Cylinder, "ViewerEye", Ahead(d, 0.8f), new Vector3(0.04f, 0.8f, 0.04f), blue);
            }
            if (plan.Has("phone"))
            {
                float d = Near(plan.Get("phone", "distanceM"));
                int walls = Mathf.RoundToInt(plan.Get("phone", "walls"));
                Prim(PrimitiveType.Cylinder, "PhoneStand", Ahead(d, 0.45f), new Vector3(0.04f, 0.45f, 0.04f), dark);
                var phone = Prim(PrimitiveType.Cube, "Phone", Ahead(d, 0.97f), new Vector3(0.075f, 0.15f, 0.009f), blue);
                phone.transform.localRotation = Quaternion.Euler(0f, PropSideDeg, 0f);
                for (int i = 0; i < walls; i++)
                {
                    var wall = Prim(PrimitiveType.Cube, "Wall", Ahead(d * (i + 1) / (walls + 1), 0.4f), new Vector3(1.0f, 0.8f, 0.06f), dark); // スマホ（高さ 1 m）が上から見える高さ
                    wall.transform.localRotation = Quaternion.Euler(0f, PropSideDeg, 0f);
                }
            }
            // 2026-12-01：機能 第2弾。掃除する床（ゴミの粒と汚れ）・部屋の広さ・出した物を受ける皿
            if (plan.Has("floor"))
            {
                float s = Mathf.Min(2.4f, Mathf.Sqrt(Mathf.Max(0.5f, plan.Get("floor", "areaM2"))));
                float cz = 0.35f + s * 0.5f;
                Prim(PrimitiveType.Cube, "Floor", new Vector3(0f, 0.003f, cz), new Vector3(s, 0.006f, s), dark);
                foreach (float k in new[] { -1f, 1f })
                {
                    Prim(PrimitiveType.Cube, "FloorEdge", new Vector3(0f, 0.008f, cz + k * s * 0.5f), new Vector3(s + 0.04f, 0.016f, 0.02f), orange);
                    Prim(PrimitiveType.Cube, "FloorEdge", new Vector3(k * s * 0.5f, 0.008f, cz), new Vector3(0.02f, 0.016f, s), orange);
                }
                // ゴミの粒（見やすいよう 1 cm 以上で描く）と、落ちにくさの段階の数だけ汚れのしみ。位置は決まった並び
                float grain = Mathf.Max(0.01f, plan.Get("floor", "grainMm") / 1000f * 4f);
                var rng = new XorShift(7);
                for (int i = 0; i < 36; i++)
                    Prim(PrimitiveType.Cube, "Debris", new Vector3((rng.NextFloat() - 0.5f) * s * 0.9f, 0.006f + grain * 0.5f, cz + (rng.NextFloat() - 0.5f) * s * 0.9f), Vector3.one * grain, orange);
                int stains = Mathf.RoundToInt(plan.Get("floor", "stainLevel"));
                for (int i = 0; i < stains; i++)
                    Prim(PrimitiveType.Cylinder, "Stain", new Vector3((rng.NextFloat() - 0.5f) * s * 0.7f, 0.0075f, cz + (rng.NextFloat() - 0.5f) * s * 0.7f), new Vector3(0.22f, 0.0015f, 0.16f), blue);
            }
            if (plan.Has("room"))
            {
                // 部屋の広さを床の線で示す（3 m 四方まで）。湿度・空気の計器の柱を奥の角に
                float s = Mathf.Min(3f, Mathf.Sqrt(Mathf.Max(1f, plan.Get("room", "areaM2"))));
                var c = Ahead(s * 0.5f + 0.4f, 0f);
                foreach (float k in new[] { -1f, 1f })
                {
                    var a = Prim(PrimitiveType.Cube, "RoomLine", c + Quaternion.Euler(0f, PropSideDeg, 0f) * new Vector3(0f, 0.004f, k * s * 0.5f), new Vector3(s, 0.008f, 0.03f), orange);
                    a.transform.localRotation = Quaternion.Euler(0f, PropSideDeg, 0f);
                    var b = Prim(PrimitiveType.Cube, "RoomLine", c + Quaternion.Euler(0f, PropSideDeg, 0f) * new Vector3(k * s * 0.5f, 0.004f, 0f), new Vector3(0.03f, 0.008f, s), orange);
                    b.transform.localRotation = Quaternion.Euler(0f, PropSideDeg, 0f);
                }
                var corner = c + Quaternion.Euler(0f, PropSideDeg, 0f) * new Vector3(-s * 0.5f + 0.15f, 0f, s * 0.5f - 0.15f);
                Prim(PrimitiveType.Cylinder, "RoomMeterPole", corner + new Vector3(0f, 0.6f, 0f), new Vector3(0.04f, 0.6f, 0.04f), dark);
                Prim(PrimitiveType.Cylinder, "RoomMeter", corner + new Vector3(0f, 1.22f, 0f), new Vector3(0.18f, 0.02f, 0.18f), blue);
            }
            if (plan.Has("dispense"))
            {
                // 出した物を受ける皿と、はかり（床に置く発明の前。発明は人型モデルの左に置く）
                var at = _mountOffset + new Vector3(0f, 0f, 0.3f);
                Prim(PrimitiveType.Cube, "Scale", at + new Vector3(0f, 0.01f, 0f), new Vector3(0.26f, 0.02f, 0.26f), dark);
                Prim(PrimitiveType.Cylinder, "Bowl", at + new Vector3(0f, 0.045f, 0f), new Vector3(0.2f, 0.025f, 0.2f), blue);
                Prim(PrimitiveType.Cylinder, "BowlRim", at + new Vector3(0f, 0.071f, 0f), new Vector3(0.21f, 0.004f, 0.21f), orange);
            }
            if (scenario == ExperimentCatalog.GuidedWalk && plan.Has("route"))
            {
                // 曲がり角のある道：前へ 1.5 m 進むごとに、左右へ交互に 90° 曲がる（見本）
                int turns = Mathf.RoundToInt(plan.Get("route", "turns"));
                var p = new Vector2(0f, 0.4f); var dir = new Vector2(0f, 1f);
                for (int t = 0; t <= turns; t++)
                {
                    var next = p + dir * 1.5f;
                    for (int k = 0; k < 6; k++)
                    {
                        var q = Vector2.Lerp(p, next, k / 6f);
                        Prim(PrimitiveType.Cube, "RouteDot", new Vector3(q.x, 0.004f, q.y), new Vector3(0.06f, 0.006f, 0.06f), dark);
                    }
                    if (t < turns) Prim(PrimitiveType.Cylinder, "Corner", new Vector3(next.x, 0.005f, next.y), new Vector3(0.25f, 0.005f, 0.25f), orange);
                    p = next;
                    // 左・右へ交互に曲がる（操作パネルの陰にならないよう、先に左へ）
                    dir = t % 2 == 0 ? new Vector2(-dir.y, dir.x) : new Vector2(dir.y, -dir.x);
                }
            }
        }

        // ---- 持ち上げの実験の見た目（2026-11-30）----
        // 発明は床に置いたまま、持ち上げる部分（アーム・つかみ具）だけが荷物を挟んで上がり、棚の高さで荷物を棚へ押し出す。
        // 記録の Device.y（0 → 棚の高さ）を、荷物の底の高さ（持ち上げる部分の上の位置 → 棚の高さ）に読み替える。計測の値は変えない。
        readonly List<(Transform t, Vector3 at)> _carriage = new List<(Transform, Vector3)>();
        Vector3 _holdAt;        // 荷物の中心の位置（発明の中、持ち上げる前）
        float _holdBottom;      // 持ち上げる前の荷物の底の高さ（発明の中）
        float _shelfNearZ;      // 棚の手前の端（発明の中の z）
        float _topAt = -1f;     // 棚の高さに着いた時刻
        const float PushSec = 0.6f;
        /// <summary>持ち上げの実験では発明を横向きにする（前を見る人から右へ向け、上がる様子と棚へ押し出す様子を横から見せる）。</summary>
        static readonly Quaternion LiftFace = Quaternion.Euler(0f, 90f, 0f);

        void BeginLift(ExperimentPlan plan)
        {
            _carriage.Clear();
            _topAt = -1f;
            float h = plan.Get("shelf", "heightM"), size = plan.Get("payload", "sizeM");
            var dna = _view != null ? _view.Dna : null;
            var lifted = new List<PartSpec>();
            Vector3 front = new Vector3(0f, 0f, 0.3f);
            if (dna != null)
            {
                string gripTarget = dna.FindBehavior("grip")?.TargetPart;
                foreach (var p in dna.Parts)
                {
                    if (p.Type == "arm" || p.Type == "gripper" || p.Id == gripTarget) lifted.Add(p);
                    float halfZ = Mathf.Abs(p.Scale.z) * 0.5f;
                    front.z = Mathf.Max(front.z, p.Position.z + halfZ);
                }
            }
            var grips = lifted.Where(p => p.Type == "gripper").ToList();
            var arm = lifted.FirstOrDefault(p => p.Type == "arm");
            if (grips.Count > 0)
            {
                var c = grips.Aggregate(Vector3.zero, (a, p) => a + p.Position) / grips.Count;
                float low = grips.Min(p => p.Position.y - Mathf.Abs(p.Scale.y) * 0.5f);
                if (arm != null) low = Mathf.Max(low, arm.Position.y + Mathf.Abs(arm.Scale.y) * 0.5f);
                _holdBottom = low;
                _holdAt = new Vector3(c.x, low + size * 0.5f, c.z);
            }
            else if (arm != null)
            {
                _holdBottom = arm.Position.y + Mathf.Abs(arm.Scale.y) * 0.5f;
                _holdAt = new Vector3(arm.Position.x, _holdBottom + size * 0.5f, arm.Position.z);
            }
            else
            {
                // 持ち上げる部分が無い発明：荷物だけを発明の前で上げる
                _holdBottom = 0f;
                _holdAt = new Vector3(0f, size * 0.5f, front.z + size * 0.5f + 0.05f);
            }
            if (_view != null)
                foreach (var p in lifted)
                    if (_view.Parts.TryGetValue(p.Id, out var t)) _carriage.Add((t, t.localPosition));
            // 棚は荷物の前。発明の前の端より手前には置かない（土台とぶつからないように）
            _shelfNearZ = Mathf.Max(_holdAt.z + size * 0.5f + 0.02f, front.z + 0.02f);
            var shelfGo = Prim(PrimitiveType.Cube, "Shelf", LiftFace * new Vector3(_holdAt.x, h * 0.5f, _shelfNearZ + 0.25f), new Vector3(0.8f, h, 0.5f), _assets != null ? _assets.DarkMetal : null);
            shelfGo.transform.localRotation = LiftFace;
            _payload = Prim(PrimitiveType.Cube, "Payload", Vector3.zero, Vector3.one * size, _assets != null ? _assets.AccentOrange : null).transform;
            _overhead = false;
            if (dna != null && dna.FindBehavior("hoist") != null)
            {
                if (dna.Mount == "fixed" || dna.Mount == "air") BeginOverheadHoist(dna, h, size);
                else BeginHoistRig(dna, h, size);
            }
        }

        // ---- 天井に付けるウインチ（2026-12-01）：発明を実験の台の上に吊り、発明のロープとフックで荷物を真下から吊り上げる ----
        bool _overhead;
        float _overheadLift;    // 発明の原点の高さ（床から）
        readonly List<(Transform t, Vector3 p, Vector3 s, float top)> _hangRopes = new List<(Transform, Vector3, Vector3, float)>();
        readonly List<(Transform t, Vector3 p, float half)> _hangHooks = new List<(Transform, Vector3, float)>();
        static readonly HashSet<string> HangTypes = new HashSet<string> { "rope", "hook", "gripper", "clip", "holder" };

        void BeginOverheadHoist(InventionDna dna, float shelf, float size)
        {
            _overhead = true;
            _hangRopes.Clear(); _hangHooks.Clear();
            var body = dna.Parts.Where(p => !HangTypes.Contains(p.Type)).ToList();
            if (body.Count == 0) body = dna.Parts.ToList();
            float bodyBottom = body.Min(p => p.Position.y - LayoutFixer.Half(p).y), bodyTop = body.Max(p => p.Position.y + LayoutFixer.Half(p).y);
            // 本体の底が、棚の高さに荷物が着いたときの荷物の上より 0.35 m 上になるように吊る
            _overheadLift = shelf + size + 0.35f - bodyBottom;
            var hooks = dna.Parts.Where(p => p.Type != "rope" && HangTypes.Contains(p.Type) && p.Position.y + LayoutFixer.Half(p).y <= bodyBottom + 1e-3f).ToList();
            var winch = dna.Parts.FirstOrDefault(p => p.Type == "winch") ?? dna.FindPart(dna.FindBehavior("hoist").TargetPart ?? "");
            var col = hooks.Count > 0 ? hooks.Aggregate(Vector3.zero, (a, p) => a + p.Position) / hooks.Count : winch != null ? winch.Position : Vector3.zero;
            _holdAt = new Vector3(col.x, 0f, col.z);
            // 棚（目標の高さの目印）は、吊った荷物のすぐ前へ
            _shelfNearZ = _holdAt.z + size * 0.5f + 0.05f;
            var shelfT = _props.Find("Shelf");
            if (shelfT != null) shelfT.localPosition = LiftFace * new Vector3(_holdAt.x, shelf * 0.5f, _shelfNearZ + 0.25f);
            if (_view != null)
            {
                foreach (var p in dna.Parts.Where(p => p.Type == "rope"))
                    if (_view.Parts.TryGetValue(p.Id, out var t)) _hangRopes.Add((t, t.localPosition, t.localScale, p.Position.y + LayoutFixer.Half(p).y));
                foreach (var p in hooks)
                    if (_view.Parts.TryGetValue(p.Id, out var t)) _hangHooks.Add((t, t.localPosition, LayoutFixer.Half(p).y));
            }
            // 実験の台：発明の後ろ（パネルから見て左）に柱、その上から発明の上へ梁
            var dark = _assets != null ? _assets.DarkMetal : null;
            float topW = _overheadLift + bodyTop + 0.03f;
            float back = dna.Parts.Min(p => p.Position.z - LayoutFixer.Half(p).z) - 0.15f;
            Prim(PrimitiveType.Cylinder, "HoistPost", LiftFace * new Vector3(0f, topW * 0.5f, back), new Vector3(0.06f, topW * 0.5f, 0.06f), dark);
            var beam = Prim(PrimitiveType.Cube, "HoistBeam", LiftFace * new Vector3(0f, topW + 0.02f, back * 0.5f), new Vector3(0.08f, 0.04f, Mathf.Abs(back) + 0.1f), dark);
            beam.transform.localRotation = LiftFace;
            // 発明にロープの部品がなければ、ウインチから荷物へ 1 本のロープを描く
            if (_hangRopes.Count == 0 && winch != null && _view != null && _view.Parts.TryGetValue(winch.Id, out var wt))
            {
                _winch = wt;
                _ropeB = Prim(PrimitiveType.Cylinder, "HoistRope", Vector3.zero, new Vector3(0.008f, 0.1f, 0.008f), dark).transform;
            }
        }

        /// <summary>天井のウインチ：荷物の上（発明の座標）に合わせて、ロープを縮め、フックを動かす。</summary>
        void ApplyOverhead(float topLocal, Vector3 origin, Quaternion rot)
        {
            float hookH = _hangHooks.Count > 0 ? _hangHooks.Max(h => h.half) * 2f : 0f;
            foreach (var (t, p, half) in _hangHooks) if (t != null) t.localPosition = new Vector3(p.x, topLocal + half, p.z);
            float bottom = topLocal + hookH;
            foreach (var (t, p, sc, top) in _hangRopes)
            {
                if (t == null) continue;
                float len = Mathf.Max(0.01f, top - bottom);
                t.localPosition = new Vector3(p.x, (top + bottom) * 0.5f, p.z);
                t.localScale = new Vector3(sc.x, len * 0.5f, sc.z); // 円柱のキットは高さ 2
            }
            if (_ropeB != null && _winch != null)
            {
                var b = new Bounds(_winch.position, Vector3.zero);
                foreach (var r in _winch.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                Stretch(_ropeB, _props.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z)), origin + rot * new Vector3(_holdAt.x, topLocal, _holdAt.z));
            }
        }

        // ---- 巻き上げる（2026-12-01）：荷物の真上の滑車と、それを支える柱。ロープはウインチ → 滑車 → 荷物 ----
        Transform _ropeA, _ropeB, _winch;
        Vector3 _pulley;

        void BeginHoistRig(InventionDna dna, float shelf, float size)
        {
            var dark = _assets != null ? _assets.DarkMetal : null;
            var metal = _assets != null ? _assets.MatteMetal : null;
            var o = Vector3.up * _floorLift;
            float top = shelf + size + 0.3f;                       // 荷物を棚へ押し出せる高さより上
            var post = new Vector3(_holdAt.x - 0.4f, 0f, _holdAt.z); // 操作パネルから見て荷物の奥に柱
            var p = Prim(PrimitiveType.Cylinder, "HoistPost", o + LiftFace * (post + Vector3.up * (top * 0.5f)), new Vector3(0.05f, top * 0.5f, 0.05f), dark);
            var beam = Prim(PrimitiveType.Cube, "HoistBeam", o + LiftFace * new Vector3(_holdAt.x - 0.2f, top + 0.02f, _holdAt.z), new Vector3(0.46f, 0.04f, 0.04f), dark);
            beam.transform.localRotation = LiftFace;
            _pulley = o + LiftFace * new Vector3(_holdAt.x, top - 0.03f, _holdAt.z);
            var wheel = Prim(PrimitiveType.Cylinder, "HoistPulley", _pulley, new Vector3(0.09f, 0.012f, 0.09f), metal);
            wheel.transform.localRotation = LiftFace * Quaternion.Euler(0f, 0f, 90f);
            _ropeA = Prim(PrimitiveType.Cylinder, "HoistRope", _pulley, new Vector3(0.008f, 0.1f, 0.008f), dark).transform;
            _ropeB = Prim(PrimitiveType.Cylinder, "HoistRope", _pulley, new Vector3(0.008f, 0.1f, 0.008f), dark).transform;
            var w = dna.Parts.FirstOrDefault(x => x.Type == "winch") ?? dna.FindPart(dna.FindBehavior("hoist").TargetPart ?? "");
            _winch = w != null && _view != null && _view.Parts.TryGetValue(w.Id, out var wt) ? wt : null;
        }

        static void Stretch(Transform rope, Vector3 a, Vector3 b)
        {
            var d = b - a;
            rope.localPosition = (a + b) * 0.5f;
            rope.localRotation = d.sqrMagnitude > 1e-8f ? Quaternion.FromToRotation(Vector3.up, d.normalized) : Quaternion.identity;
            rope.localScale = new Vector3(0.008f, Mathf.Max(0.001f, d.magnitude * 0.5f), 0.008f); // Unity の円柱は高さ 2
        }

        void ApplyHoistRopes()
        {
            if (_ropeB == null || _payload == null) return;
            Stretch(_ropeB, _pulley, _payload.localPosition + Vector3.up * (_payload.localScale.y * 0.5f));
            if (_winch != null)
            {
                var b = new Bounds(_winch.position, Vector3.zero);
                foreach (var r in _winch.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                Stretch(_ropeA, _props.InverseTransformPoint(new Vector3(b.center.x, b.max.y, b.center.z)), _pulley);
            }
            else _ropeA.gameObject.SetActive(false);
        }

        /// <summary>持ち上げの実験の1こま：持ち上げる部分と荷物を上げ、棚の高さに着いたら荷物を棚の真ん中へ押し出す。</summary>
        void ApplyLift(CourseFrame f, Vector3 origin, Quaternion rot)
        {
            var plan = _run.Result.Plan;
            float shelf = plan != null ? plan.Get("shelf", "heightM") : 0.8f;
            float k = shelf > 1e-4f ? Mathf.Clamp01(f.Device.y / shelf) : 0f;
            if (_overhead)
            {
                float sz = _payload.localScale.y, topW = sz + shelf * k;          // 荷物の上の高さ（床から）
                _payload.localPosition = origin + rot * new Vector3(_holdAt.x, topW - sz * 0.5f - origin.y, _holdAt.z);
                _payload.localRotation = rot;
                ApplyOverhead(topW - origin.y, origin, rot);
                return;
            }
            float bottomLocal = _holdBottom + _floorLift;                       // 持ち上げる前の荷物の底（床から）
            float rise = Mathf.Max(0f, shelf - bottomLocal) * k;                // 持ち上げる部分が上がった量
            foreach (var (t, at) in _carriage) if (t != null) t.localPosition = at + Vector3.up * rise;
            if (k >= 1f - 1e-4f && _topAt < 0f) _topAt = _elapsed;
            float push = _topAt < 0f ? 0f : Mathf.SmoothStep(0f, 1f, (_elapsed - _topAt) / PushSec);
            float size = _payload.localScale.y;
            var local = _holdAt + Vector3.up * rise;
            local.z = Mathf.Lerp(_holdAt.z, _shelfNearZ + 0.25f, push);
            if (push > 0f) local.y = Mathf.Max(local.y, shelf - _floorLift + size * 0.5f); // 棚の上に載せる（origin に床からの持ち上げが入っている分を引く）
            _payload.localPosition = origin + rot * local;
            _payload.localRotation = rot;
            ApplyHoistRopes();
        }

        void RestoreLift()
        {
            foreach (var (t, at) in _carriage) if (t != null) t.localPosition = at;
            _carriage.Clear();
            foreach (var (t, p, sc, _) in _hangRopes) if (t != null) { t.localPosition = p; t.localScale = sc; }
            foreach (var (t, p, _) in _hangHooks) if (t != null) t.localPosition = p;
            _hangRopes.Clear(); _hangHooks.Clear();
            _overhead = false;
            _topAt = -1f;
        }

        public void Abort() { Cleanup(); }

        public void Cleanup()
        {
            _director?.End();
            _director = null;
            if (_actor != null) _actor.gameObject.SetActive(false);
            _motion?.End();
            _motion = null;
            _spot = default; _deviceSize = Vector3.zero; _day = 0;
            _ropeA = _ropeB = _winch = null;
            RestoreLift();
            _run = null;
            if (_props != null) Destroy(_props.gameObject);
            _props = null; _leader = null; _pilot = null; _payload = null;
            _obstacleRenderers.Clear();
            SetMannequin(true);
            if (_sign != null && _signDefault != null) _sign.text = _signDefault;
        }

        void Update()
        {
            if (_flash > 0f) { _flash -= Time.deltaTime; if (_flash <= 0f) Flash(false); }
            if (_run == null || _frame >= _run.Frames.Count) return;
            // 人がスイッチを押す間は、実験の時計を進めない（発明は最初の位置のまま）
            if (InPreRoll)
            {
                _pre += Time.deltaTime;
                _director.Tick(_pre - _director.PreRoll, _run.Frames.Count > 0 ? _run.Frames[0] : default);
                return;
            }
            _elapsed += Time.deltaTime;
            while (_frame < _run.Frames.Count - 1 && _run.Frames[_frame + 1].Time <= _elapsed)
            {
                _frame++;
                if (_run.Frames[_frame].Collision) { _collisionsShown++; _flash = 0.3f; Flash(true); Collided?.Invoke(); }
            }
            Apply(Interpolated());
            if (_elapsed >= _run.Duration)
            {
                _frame = _run.Frames.Count;
                _motion?.Finish();
                Completed?.Invoke(_run.Result);
            }
        }

        CourseFrame Interpolated()
        {
            var a = _run.Frames[_frame];
            if (_frame + 1 >= _run.Frames.Count) return a;
            var b = _run.Frames[_frame + 1];
            float k = Mathf.Clamp01((_elapsed - a.Time) / Mathf.Max(1e-4f, b.Time - a.Time));
            float[] joints = a.Joints;
            if (a.Joints != null && b.Joints != null && a.Joints.Length == b.Joints.Length)
            {
                joints = new float[a.Joints.Length];
                for (int i = 0; i < joints.Length; i++) joints[i] = Mathf.Lerp(a.Joints[i], b.Joints[i], k);
            }
            return new CourseFrame { Time = _elapsed, Device = Vector3.Lerp(a.Device, b.Device, k), Leader = Vector3.Lerp(a.Leader, b.Leader, k), YawDeg = Mathf.LerpAngle(a.YawDeg, b.YawDeg, k), TipDeg = Mathf.Lerp(a.TipDeg, b.TipDeg, k), Joints = joints };
        }

        void Apply(CourseFrame f)
        {
            if (_run == null) return;
            if (_run.Result.IsScenarioLab)
            {
                bool slope = _run.Result.Scenario == ExperimentCatalog.ClimbSlope;
                var tilt = slope ? SlopeTilt(_run.Result.Plan) : Quaternion.identity;
                // 坂は +x へ上るので、前（+Z：車輪の転がる向き）を坂の上へ向け、坂の傾きに合わせる
                var face = slope ? tilt * Quaternion.Euler(0f, 90f, 0f)
                    : _run.Result.Scenario == ExperimentCatalog.LiftTask ? LiftFace
                    : Quaternion.Euler(0f, f.YawDeg + (_spot.On ? _spot.Yaw * (_spot.Placed || _run.Result.Scenario == FieldCatalog.WaterSurface ? 1f : 0f) : 0f), 0f); // 確かめる実験は回して全体を見せる
                var device = _run.Result.Scenario == ExperimentCatalog.LiftTask ? Vector3.zero : f.Device; // 持ち上げの Device.y は荷物の高さ
                if (_restY.HasValue) device.y = _restY.Value;
                var origin = device + _mountOffset + tilt * Vector3.up * _floorLift; // 発明の原点
                if (_overhead) origin.y = _overheadLift;
                var rot = face;
                if (slope && f.TipDeg > 0f)
                {
                    // 後ろに倒れる：後ろの接地を支点に、前を上げる向きに回す
                    var pivot = origin + face * _run.TipPivot;
                    rot = face * Quaternion.Euler(-f.TipDeg, 0f, 0f);
                    origin = pivot - rot * _run.TipPivot;
                }
                if (_view != null) _view.transform.SetPositionAndRotation(transform.TransformPoint(origin), transform.rotation * rot);
                if (_payload != null && slope)
                {
                    // 荷物は計算と同じ場所（格納部の中、または上）に置き、発明と一緒に傾ける
                    var at = _run.PayloadAt ?? new Vector3(0f, 0.25f + _payload.localScale.y * 0.5f, 0f);
                    _payload.localPosition = origin + rot * at;
                    _payload.localRotation = rot;
                }
                else if (_payload != null) ApplyLift(f, origin, rot);
                if (_leader != null && _run.Result.Scenario == ExperimentCatalog.ApproachDevice)
                {
                    _leader.localPosition = f.Leader;
                    var toDevice = new Vector3(-f.Leader.x, 0f, -f.Leader.z); // 発明（原点）の方を向く
                    _leader.localRotation = Quaternion.LookRotation(toDevice.sqrMagnitude > 1e-6f ? toDevice : Vector3.back);
                }
                // 動作プログラムの関節（記録の並びは Result.JointIds）
                if (_view != null && f.Joints != null)
                    for (int i = 0; i < f.Joints.Length && i < _run.Result.JointIds.Count; i++) _view.SetJoint(_run.Result.JointIds[i], f.Joints[i]);
                _motion?.Tick(f.Time);
                if (_spot.On) ShowDay(f.Time);
                if (!InPreRoll) _director?.Tick(f.Time, f);
                return;
            }
            if (_run.Result.Environment == LabEnvironments.ObstacleCourse)
            {
                if (_view != null) _view.transform.SetPositionAndRotation(transform.TransformPoint(f.Device + Vector3.up * _floorLift), transform.rotation * Quaternion.Euler(0f, f.YawDeg, 0f));
                if (_leader != null)
                {
                    var dir = f.Leader - (_leader.localPosition);
                    _leader.localPosition = f.Leader;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 1e-6f) _leader.localRotation = Quaternion.LookRotation(dir);
                }
            }
            else
            {
                // 人型モデルの足元に靴を置く。進行方向（+x）を向き、横揺れで傾ける
                var rot = transform.rotation * Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(0f, 0f, -f.YawDeg);
                if (_pilot != null) { _pilot.localPosition = f.Device; _pilot.rotation = rot; }
                if (_view != null) _view.transform.SetPositionAndRotation(transform.TransformPoint(f.Device), rot);
            }
            if (!InPreRoll) _director?.Tick(f.Time, f);
        }

        /// <summary>坂の板と同じ傾き（z 軸まわり。+x の端が上がる）。</summary>
        static Quaternion SlopeTilt(ExperimentPlan plan) => Quaternion.Euler(0f, 0f, plan != null ? plan.Get("slope", "angleDeg") : 0f);

        void SetMannequin(bool on)
        {
            if (_rain != null && _rain.MannequinHeadTop != null && _rain.MannequinHeadTop.parent != null)
                _rain.MannequinHeadTop.parent.gameObject.SetActive(on);
        }

        MaterialPropertyBlock _hitTint;

        void Flash(bool on)
        {
            // ぶつかった障害物の本体を、短い間だけ赤くする
            if (on && _hitTint == null) { _hitTint = new MaterialPropertyBlock(); _hitTint.SetColor("_BaseColor", new Color(0.80f, 0.06f, 0.04f)); }
            foreach (var r in _obstacleRenderers) if (r != null) r.SetPropertyBlock(on ? _hitTint : null);
        }

        void Pad(string name, Vector2 p, Material m) =>
            Prim(PrimitiveType.Cylinder, name, new Vector3(p.x, 0.005f, p.y), new Vector3(0.9f, 0.005f, 0.9f), m);

        /// <summary>簡易人型（高さ約1.6m、足元が原点）。</summary>
        Transform Figure(string name, Material m)
        {
            var root = new GameObject(name).transform;
            root.SetParent(_props, false);
            Prim(PrimitiveType.Capsule, "Torso", new Vector3(0, 1.0f, 0), new Vector3(0.34f, 0.42f, 0.22f), m, root);
            Prim(PrimitiveType.Sphere, "Head", new Vector3(0, 1.52f, 0), Vector3.one * 0.2f, m, root);
            Prim(PrimitiveType.Capsule, "Legs", new Vector3(0, 0.42f, 0), new Vector3(0.28f, 0.4f, 0.18f), m, root);
            return root;
        }

        GameObject Prim(PrimitiveType type, string name, Vector3 localPos, Vector3 scale, Material m, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent != null ? parent : _props, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (m != null) r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            LabProps.Dress(go, _assets);
            return go;
        }
    }
}

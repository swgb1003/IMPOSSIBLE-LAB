using System.Collections.Generic;
using System.Linq;
using ImpossibleLab.Core;
using UnityEngine;

namespace ImpossibleLab
{
    /// <summary>
    /// 実験の段取り（2026-12-02）：その実験で、人（LabHuman）が製品をどう使うかを毎フレーム決める。
    /// ・スイッチの部品がある発明は、実験が始まる前に人がスイッチを押す（その間は計測の時計を進めない：PreRoll）。
    /// ・身に付ける発明（頭・背中・腰・手首・足・空中）は体の骨に付けて動かし、手に持つ発明は手で握る。
    /// ・置く発明（床・設置）は、スイッチを押したあと、機能ごとの場所へ歩いて使う（風を受ける・画面を見る・スマホを見る・物を載せる・写真を撮るなど）。
    /// ・座る・落とす・押して坂を上る・近づいて捨てる・先導して歩く・乗って飛ぶ・道案内で歩く。
    /// 計算の値・発明の動き（記録の再生と LabMotion）は変えない。人の動きと、身に付ける・持つ発明の見せる位置だけを決める。
    /// 位置は実験場（space）の座標で考え、人にはワールドで渡す。
    /// </summary>
    public sealed partial class LabHumanDirector
    {
        enum Role { Idle, Wear, Hold, Operate, Sit, Drop, Push, Approach, Lead, Pilot, Guide, Sweep, Fold, Field }

        readonly Transform _space, _props;
        readonly LabAssets _assets;
        readonly LabHuman _h;
        readonly InventionView _view;
        readonly InventionDna _dna;
        readonly CourseRun _run;
        readonly ExperimentPlan _plan;
        readonly string _sc, _mount;
        Role _role;
        readonly LabHuman.Drive D;

        // 人の状態（実験場の座標）
        Vector3 _pos;
        float _yaw, _walked, _moving, _lastT = float.NaN, _crouch;
        Vector3 _home;          // 実験中に立つ場所
        Vector3 _focus;         // 見る所
        bool _hasFocus;

        // スイッチ（発明の座標で覚える。持つ発明は動くので、毎フレームそこから求める）
        Vector3 _press, _pressN; bool _hasPress, _pressByPhone, _pressLeft;
        Vector3 _swLocal, _swNLocal;
        Vector3 PressW => _view != null ? _view.transform.TransformPoint(_swLocal) : Wd(_press);
        Vector3 PressNW => _view != null ? _view.transform.TransformDirection(_swNLocal).normalized : WDir(_pressN);
        Vector3 _pressSpot;
        /// <summary>実験の時計を進める前の、人がスイッチを押す時間（秒）。</summary>
        public float PreRoll { get; private set; }
        const float PressSec = 1.5f;

        // 身に付ける・持つ発明
        Transform _attachBone; Vector3 _relPos; Quaternion _relRot = Quaternion.identity; bool _attachRotate = true;
        Vector3 _gripLocal; bool _hasGrip;
        float _standOn; // 足の下の発明の上に立つ高さ

        // 小物
        readonly List<GameObject> _made = new List<GameObject>();
        readonly List<GameObject> _hidden = new List<GameObject>();
        Transform _trash, _chairSeat;
        float _seatY = 0.45f;

        public LabHuman Human => _h;
        /// <summary>今の細かい動き（確認の画像用）：toss・crank・place・wrist・rub。なければ空。</summary>
        public string Moment { get; private set; } = "";

        LabHumanDirector(Transform space, Transform props, LabAssets assets, LabHuman human, InventionView view, CourseRun run, string mount)
        {
            _space = space; _props = props; _assets = assets; _h = human; _view = view; _run = run;
            _renderersOf.Clear(); _childOf.Clear();
            _dna = view != null ? view.Dna : null;
            _plan = run.Result.Plan;
            _sc = run.Result.IsScenarioLab ? (_plan?.Scenario ?? run.Result.Scenario) : (run.Result.Environment == LabEnvironments.ObstacleCourse ? "obstacle_course" : "flight_deck");
            _mount = mount ?? _dna?.Mount ?? "fixed";
            D = human.D;
        }

        /// <summary>実験の初めに作る。人がいなければ null。発明はもう最初の位置に置かれていること。</summary>
        public static LabHumanDirector Begin(Transform space, Transform props, LabAssets assets, LabHuman human, InventionView view, CourseRun run, string mount, FieldStage.Spot spot = default, Vector3 size = default)
        {
            if (human == null || run == null) return null;
            var d = new LabHumanDirector(space, props, assets, human, view, run, mount) { Spot = spot, _size = size };
            human.gameObject.SetActive(true);
            human.BeginDrive();
            try { d.Setup(); }
            catch (System.Exception e) { Debug.LogWarning("[ILAB] human director setup failed: " + e.Message); d._role = Role.Idle; d.PreRoll = 0f; }
            Debug.Log($"[ILAB] human role={d._role} scenario={d._sc} mount={d._mount} preRoll={d.PreRoll:0.0} press={(d._hasPress ? (d._pressByPhone ? "phone" : "switch") : "-")}");
            return d;
        }

        public void End()
        {
            foreach (var g in _made) if (g != null) Object.Destroy(g);
            _made.Clear();
            foreach (var g in _hidden) if (g != null) g.SetActive(true);
            _hidden.Clear();
            TakeOffShoes();
            if (_h != null) { _h.Barefoot(false, false); _h.TuckPants(false, false); _h.EndDrive(); }
        }

        // ================= 準備 =================
        bool Has(string b) => _dna != null && _dna.FindBehavior(b) != null;
        bool Worn => _mount == "head" || _mount == "back" || _mount == "waist" || _mount == "wrist" || _mount == "foot" || _mount == "air";
        bool Placed => _mount == "ground" || _mount == "fixed";
        bool Held => _mount == "hand";

        void Setup()
        {
            _pos = Vector3.zero; _yaw = 0f; _home = Vector3.zero;
            FindSwitch();
            switch (_sc)
            {
                case "obstacle_course": _role = Role.Lead; break;
                case "flight_deck": _role = _mount == "foot" ? Role.Pilot : Role.Lead; break;
                case ExperimentCatalog.WalkRoute: _role = Role.Lead; break;
                case ExperimentCatalog.FlyToTarget: _role = _mount == "foot" ? Role.Pilot : Role.Operate; break;
                case ExperimentCatalog.ApproachDevice: _role = Role.Approach; break;
                case ExperimentCatalog.SitStill: _role = Role.Sit; break;
                case ExperimentCatalog.DropTest: _role = Role.Drop; break;
                case ExperimentCatalog.GuidedWalk: _role = Role.Guide; break;
                case ExperimentCatalog.ClimbSlope: _role = HandlePart() != null && !Worn ? Role.Push : Role.Operate; break;
                case ExperimentCatalog.SafetyCheck:
                    _role = Has("support_body") ? Role.Sit : Worn ? Role.Wear : Held ? Role.Hold : Role.Operate; break;
                default:
                    if (Spot.On) _role = FieldRole();
                    else if (_sc == ExperimentCatalog.Stand && Has("fold") && _plan != null && _plan.Has("bag")) _role = Role.Fold;
                    else if (_sc == ExperimentCatalog.Stand && Held && (Has("vacuum") || Has("scrub")) && _plan != null && _plan.Has("floor")) _role = Role.Sweep;
                    else _role = Worn ? Role.Wear : Held ? Role.Hold : Role.Operate;
                    break;
            }
            switch (_role)
            {
                case Role.Wear: SetupWear(); break;
                case Role.Hold: SetupHold(); break;
                case Role.Operate: SetupOperate(); break;
                case Role.Sit: SetupSit(); break;
                case Role.Drop: SetupDrop(); break;
                case Role.Push: SetupPush(); break;
                case Role.Approach: SetupApproach(); break;
                case Role.Lead: case Role.Pilot: _pos = Vector3.zero; break;
                case Role.Guide: SetupWear(); break;
                case Role.Sweep: SetupSweep(); break;
                case Role.Fold: SetupWear(); break;
                case Role.Field: break;
            }
            if (Spot.On) SetupField();
            // スイッチを押す：置く・持つ発明で、押せる高さにあれば（高すぎればスマホのアプリで動かす）
            bool pressFirst = _hasPress && (_role == Role.Operate || _role == Role.Hold || _role == Role.Sweep || _role == Role.Push || (_role == Role.Field && FieldPresses))
                && _sc != ExperimentCatalog.DailyUse;
            PreRoll = pressFirst ? PressSec : _role == Role.Drop ? 1.0f : 0f;
            if (_hasPress && !_pressByPhone && _role == Role.Operate && _sc == ExperimentCatalog.DailyUse) { _pos = _pressSpot; _yaw = YawTo(_pressSpot, _press); }
            if (pressFirst && !_pressByPhone && _role == Role.Operate)
            {
                // 押す場所に立って始める
                _pos = _pressSpot; _yaw = YawTo(_pressSpot, _press);
            }
            _lastT = float.NaN;
            Tick(-PreRoll, _run.Frames.Count > 0 ? _run.Frames[0] : default);
        }

        // ---- 部品 ----
        PartSpec Spec(System.Func<PartSpec, bool> f)
        {
            if (_dna == null) return null;
            foreach (var p in _dna.Parts) if (f(p)) return p;
            return null;
        }
        Transform PartT(PartSpec p) => p != null && _view != null && _view.Parts.TryGetValue(p.Id, out var t) ? t : null;
        // 部品の Renderer と子の Transform は、実験の間は変わらないので覚えておく（毎フレーム探さない。2026-12-03）
        readonly Dictionary<Transform, Renderer[]> _renderersOf = new Dictionary<Transform, Renderer[]>();
        readonly Dictionary<(Transform, string), Transform> _childOf = new Dictionary<(Transform, string), Transform>();

        Bounds WB(Transform t)
        {
            if (!_renderersOf.TryGetValue(t, out var rs) || System.Array.Exists(rs, r => r == null))
                _renderersOf[t] = rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }
        Bounds DeviceBounds => _view != null ? WB(_view.transform) : new Bounds(_space.position, Vector3.one * 0.2f);
        Vector3 Lc(Vector3 world) => _space.InverseTransformPoint(world);
        Vector3 Wd(Vector3 local) => _space.TransformPoint(local);
        Vector3 WDir(Vector3 local) => _space.TransformDirection(local);
        Vector3 LDir(Vector3 world) => _space.InverseTransformDirection(world);
        PartSpec HandlePart() => Spec(p => p.Type == "handle" || p.Type == "grip");

        void FindSwitch()
        {
            var sw = Spec(p => p.Type == "switch");
            var t = PartT(sw);
            if (t == null || _view == null) return;
            var b = WB(t); var db = DeviceBounds;
            Vector3 c = Lc(b.center), dc = Lc(db.center);
            Vector3 n = c - dc;
            Vector3 nh = new Vector3(n.x, 0f, n.z);
            // 上を向いたボタン（上の面に近い）か、横を向いたボタンか
            bool top = b.max.y >= db.max.y - 0.03f || nh.magnitude < 0.02f || n.y > nh.magnitude * 1.2f;
            _pressN = top ? Vector3.up : nh.normalized;
            Vector3 ext = LDir(b.extents);
            _press = c + _pressN * Mathf.Abs(Vector3.Dot(new Vector3(Mathf.Abs(ext.x), Mathf.Abs(ext.y), Mathf.Abs(ext.z)), new Vector3(Mathf.Abs(_pressN.x), Mathf.Abs(_pressN.y), Mathf.Abs(_pressN.z))));
            _hasPress = true;
            _swLocal = _view.transform.InverseTransformPoint(Wd(_press));
            _swNLocal = _view.transform.InverseTransformDirection(WDir(_pressN));
            _pressByPhone = _press.y > 2.0f; // 天井など：手が届かないので、スマホのアプリで動かす
            // 立つ場所：横向きのボタンはボタンの前、上向きのボタンは発明の手前（見る人の側）
            Vector3 away = top ? FlatDir(new Vector3(0.35f, 0f, -1f)) : _pressN;
            float r = Mathf.Max(0.12f, Mathf.Max(db.extents.x, db.extents.z));
            float h = _press.y;
            float dist = top ? r + 0.30f : 0.42f;
            if (h < 0.7f) dist += 0.08f;
            _pressSpot = new Vector3(_press.x, 0f, _press.z) + away * dist;
            if (top && h < 0.5f) _pressSpot = new Vector3(dc.x, 0f, dc.z) + away * (r + 0.28f);
        }

        static Vector3 FlatDir(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }
        static float YawTo(Vector3 from, Vector3 to) { var d = to - from; d.y = 0f; return d.sqrMagnitude > 1e-6f ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : 0f; }

        // ---- 身に付ける ----
        void SetupWear()
        {
            // 人を原点に立たせ（前は見る人へ少し斜め）、ふだんの姿勢で発明を骨に結び付ける
            _yaw = _mount == "back" ? 25f : 155f;
            _pos = Vector3.zero;
            NeutralPose();
            if (_view == null) return;
            var v = _view.transform;
            switch (_mount)
            {
                case "head":
                case "air":
                {
                    // 頭の上に浮かぶ発明は、雨の実験と同じ高さ（頭のてっぺん＋浮かぶ高さ）に。頭に付ける形は頭に付けて一緒に動かす
                    var follow = _view.Get<FollowHeadBehavior>();
                    var head = _h.Bone(HumanBodyBones.Head);
                    if (follow != null && !follow.Worn)
                    {
                        var p = v.position;
                        p.y = _h.transform.position.y + RainSimulator.BodyHeight + follow.RootAboveHead;
                        v.position = p;
                        BindTo(head, false);
                    }
                    else
                    {
                        if (_mount == "head" && (Spot.On || FacePart() != null)) FitHead(v);
                        BindTo(head, _mount == "head");
                    }
                    break;
                }
                case "back": if (Spot.On || Spec(p => p.Type == "shoulder_pad" || p.Type == "exo_frame" || p.Type == "lumbar_belt") != null) FitBack(v); BindTo(_h.Bone(HumanBodyBones.Chest) ?? _h.Bone(HumanBodyBones.Spine), true); break;
                case "foot":
                {
                    // 足に付ける発明（空飛ぶ靴など）：足の下に置き、人はその上に立つ
                    var b = WB(v);
                    var root = _h.transform;
                    var want = new Vector3(root.position.x, root.position.y + b.extents.y, root.position.z);
                    v.position += want - b.center;
                    _standOn = Mathf.Max(0f, b.size.y - 0.04f);
                    // 靴の部品がある発明は、上に立つのではなく、はく（2026-12-25）
                    var shoe = PartT(Spec(p => p.Type == "shoe"));
                    if (shoe != null)
                    {
                        v.rotation = root.rotation;          // つま先を人の前へ
                        b = WB(v); want.y = root.position.y + b.extents.y;
                        v.position += want - b.center;
                        _standOn = Mathf.Max(0f, WB(shoe).min.y - WB(v).min.y);
                    }
                    _pos.y = _standOn;
                    NeutralPose();
                    BindTo(_h.transform, true);
                    _relPos = Quaternion.Inverse(_h.transform.rotation) * (v.position - _h.transform.position);
                    if (shoe != null) WearShoes(v);
                    break;
                }
                case "waist":
                {
                    // 腰の前に、背中側の面が体に当たるように
                    var hips = _h.Bone(HumanBodyBones.Hips);
                    var b = WB(v);
                    float half = Vector3.Dot(b.extents, new Vector3(Mathf.Abs(_h.transform.forward.x), 0f, Mathf.Abs(_h.transform.forward.z)));
                    var want = new Vector3(hips.position.x, _h.transform.position.y + 0.98f, hips.position.z) + _h.transform.forward * (0.13f + half);
                    v.SetPositionAndRotation(v.position + (want - b.center), _h.transform.rotation);
                    BindTo(hips, true);
                    break;
                }
                case "wrist":
                {
                    var lower = _h.Bone(HumanBodyBones.LeftLowerArm); var hand = _h.Bone(HumanBodyBones.LeftHand);
                    var b = WB(v);
                    var arm = (hand.position - lower.position).normalized;
                    var at = Vector3.Lerp(lower.position, hand.position, 0.8f);
                    var rot = Quaternion.LookRotation(arm, Vector3.Cross(arm, _h.transform.right).sqrMagnitude > 1e-4f ? -_h.transform.forward : Vector3.up);
                    v.SetPositionAndRotation(at + (v.position - b.center), rot);
                    var b2 = WB(v);
                    v.position += at - b2.center;
                    BindTo(lower, true);
                    break;
                }
            }
        }

        void BindTo(Transform bone, bool rotate)
        {
            if (bone == null || _view == null) return;
            _attachBone = bone; _attachRotate = rotate;
            var v = _view.transform;
            _relPos = Quaternion.Inverse(bone.rotation) * (v.position - bone.position);
            _relRot = Quaternion.Inverse(bone.rotation) * v.rotation;
            if (!rotate) _relPos = v.position - bone.position;
        }

        // ---- 靴をはく ----
        struct ShoePart { public Transform Part, Foot; public Vector3 Pos, LocalPos0; public Quaternion Rot, LocalRot0; }
        readonly List<ShoePart> _shoeParts = new List<ShoePart>();

        /// <summary>
        /// 靴の部品を足に合わせる：1 つなら左足、2 つなら左右の足に。靴のまわりの部品（ライト・センサーなど）は、近いほうの靴と一緒に動く。
        /// 人は、はく側の自分の靴を脱ぐ。見た目だけで、発明の設計図と実験の計算は変えない。
        /// </summary>
        void WearShoes(Transform v)
        {
            _shoeParts.Clear();
            var root = _h.transform;
            var shoes = new List<Transform>();
            foreach (var p in _dna.Parts) if (p.Type == "shoe") { var t = PartT(p); if (t != null) shoes.Add(t); }
            shoes.Sort((x, y) => root.InverseTransformPoint(WB(x).center).x.CompareTo(root.InverseTransformPoint(WB(y).center).x)); // 左足が先
            if (shoes.Count > 2) shoes.RemoveRange(2, shoes.Count - 2);
            var feet = new[] { (_h.Bone(HumanBodyBones.LeftFoot), _h.Bone(HumanBodyBones.LeftToes)), (_h.Bone(HumanBodyBones.RightFoot), _h.Bone(HumanBodyBones.RightToes)) };
            var from = new Vector3[shoes.Count]; var to = new Vector3[shoes.Count]; var turn = new Quaternion[shoes.Count];
            for (int i = 0; i < shoes.Count; i++)
            {
                var (foot, toes) = feet[i];
                if (foot == null) return;
                var dir = toes != null ? toes.position - foot.position : root.forward;
                dir.y = 0f; dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : root.forward;
                from[i] = WB(shoes[i]).center;
                turn[i] = Quaternion.LookRotation(dir) * Quaternion.Inverse(Quaternion.LookRotation(root.forward));
                to[i] = foot.position + dir * 0.074f;        // 靴の真ん中は、くるぶしより前（人の靴と同じ位置）
                to[i].y = from[i].y;
            }
            foreach (var p in _dna.Parts)
            {
                var t = PartT(p);
                if (t == null) continue;
                var c = WB(t).center;
                int i = shoes.Count > 1 && (c - from[1]).sqrMagnitude < (c - from[0]).sqrMagnitude ? 1 : 0;
                var foot = feet[i].Item1; var inv = Quaternion.Inverse(foot.rotation);
                _shoeParts.Add(new ShoePart
                {
                    Part = t, Foot = foot, LocalPos0 = t.localPosition, LocalRot0 = t.localRotation,
                    Pos = inv * (to[i] + turn[i] * (t.position - from[i]) - foot.position), Rot = inv * (turn[i] * t.rotation),
                });
            }
            _h.Barefoot(true, shoes.Count > 1);
            // 長ぐつは、ズボンのすそを中に入れる
            bool Tall(int i) => shoes.Count > i && WB(shoes[i]).size.y > 0.2f;
            _h.TuckPants(Tall(0), Tall(1));
        }

        /// <summary>はいた靴の真ん中と、足（くるぶしの少し前）の水平のずれのうち、いちばん大きいもの（m、確認用）。</summary>
        public float ShoeGap
        {
            get
            {
                float gap = -1f;
                foreach (var s in _shoeParts)
                {
                    if (s.Part == null || s.Foot == null || !_dna.Parts.Exists(p => p.Type == "shoe" && PartT(p) == s.Part)) continue;
                    var d = WB(s.Part).center - s.Foot.position; d.y = 0f;
                    gap = Mathf.Max(gap, Mathf.Abs(d.magnitude - 0.074f));
                }
                return gap;
            }
        }

        void TakeOffShoes()
        {
            foreach (var s in _shoeParts) if (s.Part != null) { s.Part.localPosition = s.LocalPos0; s.Part.localRotation = s.LocalRot0; }
            _shoeParts.Clear();
            if (_worn != null) { _worn.localScale = _wornScale; _worn = null; }
        }

        void FollowBone()
        {
            if (_attachBone == null || _view == null) return;
            var v = _view.transform;
            if (_attachRotate) v.SetPositionAndRotation(_attachBone.position + _attachBone.rotation * _relPos, _attachBone.rotation * _relRot);
            else v.position = _attachBone.position + _relPos;
            foreach (var s in _shoeParts) if (s.Part != null && s.Foot != null) s.Part.SetPositionAndRotation(s.Foot.position + s.Foot.rotation * s.Pos, s.Foot.rotation * s.Rot);
        }

        void NeutralPose()
        {
            D.Clear();
            D.Pos = Wd(_pos); D.Yaw = _space.eulerAngles.y + _yaw;
            _h.ApplyDriven(0f);
        }

        // ---- 手に持つ ----
        void SetupHold()
        {
            _yaw = 155f; _pos = Vector3.zero;
            var g = HandlePart() ?? Spec(p => p.Type == "strap") ?? Spec(p => p.Type == "body");
            var t = PartT(g);
            if (t != null && _view != null)
            {
                _gripLocal = _view.transform.InverseTransformPoint(WB(t).center);
                _hasGrip = true;
            }
        }

        /// <summary>持つ発明の置き場所：持つ点が手の自然な位置（体の前・右、腰より少し上）に来るように。</summary>
        void PlaceHeld(Vector3 gripWorld, Quaternion rot)
        {
            if (_view == null) return;
            var v = _view.transform;
            v.rotation = rot;
            var g = _hasGrip ? v.TransformPoint(_gripLocal) : DeviceBounds.center;
            v.position += gripWorld - g;
        }

        // ---- 置いて使う ----
        void SetupOperate()
        {
            var db = DeviceBounds; Vector3 dc = Lc(db.center);
            // 既定：発明の右手前に立って見る
            _home = new Vector3(dc.x, 0f, dc.z) + new Vector3(0.75f, 0f, -0.4f);
            _focus = dc; _hasFocus = true;
            if (_plan == null) return;
            float Near(float d) => Mathf.Min(d, 3.5f);
            if (_plan.Has("breeze"))
            {
                // 風を当てる相手になる：棒と吹き流しを隠し、その場所に立って扇風機の方を向く
                float d = Near(_plan.Get("breeze", "distanceM"));
                _home = Ahead(d); Hide("BreezeTarget"); Hide("BreezeFlag");
            }
            else if (_plan.Has("viewer"))
            {
                float d = Near(_plan.Get("viewer", "distanceM"));
                _home = Ahead(d); Hide("ViewerEye");
                var scr = PartT(Spec(p => p.Type == "display" || p.Type == "projector"));
                _focus = scr != null ? Lc(WB(scr).center) : dc;
                if (Has("show_display") && Spec(p => p.Type == "projector") != null) _focus = new Vector3(dc.x, 2.6f, dc.z + 0.6f); // 天井に映した時刻
            }
            else if (_plan.Has("phone"))
            {
                float d = Near(_plan.Get("phone", "distanceM"));
                _home = Ahead(d) + new Vector3(0.1f, 0f, 0.25f); Hide("Phone"); Hide("PhoneStand");
            }
            else if (_plan.Has("garden"))
            {
                float d = Near(_plan.Get("garden", "distanceM")), w = _plan.Get("garden", "widthM");
                _home = new Vector3(w * 0.5f + 0.55f, 0f, d * 0.6f);
                _focus = new Vector3(0f, 0.2f, d);
            }
            else if (_plan.Has("floor"))
            {
                float s = Mathf.Min(2.4f, Mathf.Sqrt(Mathf.Max(0.5f, _plan.Get("floor", "areaM2")))), cz = 0.35f + s * 0.5f;
                _home = new Vector3(s * 0.5f + 0.55f, 0f, cz - 0.2f);
            }
            else if (_plan.Has("room"))
            {
                float s = Mathf.Min(3f, Mathf.Sqrt(Mathf.Max(1f, _plan.Get("room", "areaM2"))));
                _home = Ahead(s * 0.5f + 0.4f);
            }
            else if (_plan.Has("dispense"))
            {
                _home = dc + new Vector3(0.55f, 0f, 0.15f); _home.y = 0f;
                _focus = dc + new Vector3(0.55f, 0f, 0.3f) * 0f + new Vector3(0f, -0.2f, 0.3f);
            }
            else if (_plan.Has("items"))
            {
                // ベルトの載せる端（後ろの端）の横に立つ
                var belt = PartT(Spec(p => p.Type == "conveyor"));
                if (belt != null)
                {
                    var p0 = Lc(belt.TransformPoint(new Vector3(0f, 0.5f, -0.5f)));
                    var along = FlatDir(Lc(belt.TransformPoint(new Vector3(0f, 0.5f, 0.5f))) - p0);
                    var side = new Vector3(along.z, 0f, -along.x);
                    _home = new Vector3(p0.x, 0f, p0.z) - along * 0.24f + side * 0.2f;
                    _beltStart = p0; _focus = p0;
                }
            }
            else if (_plan.Has("payload") && Has("rotate_table"))
            {
                _home = new Vector3(dc.x, 0f, dc.z) + FlatDir(new Vector3(0.6f, 0f, -1f)) * 0.85f;
            }
            if (_sc == ExperimentCatalog.StepOver) _home = new Vector3(0.9f, 0f, -0.6f);
            if (_sc == ExperimentCatalog.NoiseCheck) _home = new Vector3(dc.x, 0f, dc.z) + FlatDir(new Vector3(1f, 0f, -0.6f)) * 1.6f;
            if (_sc == ExperimentCatalog.SafetyCheck || _sc == ExperimentCatalog.StrengthCheck) _home = new Vector3(dc.x, 0f, dc.z) + FlatDir(new Vector3(1f, 0f, -0.8f)) * (Mathf.Max(db.extents.x, db.extents.z) + 0.36f);
            if (_sc == ExperimentCatalog.LiftTask) _home = new Vector3(dc.x, 0f, dc.z) + FlatDir(new Vector3(1f, 0f, -0.9f)) * 1.3f;
            if (_sc == ExperimentCatalog.ClimbSlope) _home = new Vector3(-1.6f, 0f, -0.9f);
            _pos = _home; _yaw = YawTo(_home, _focus);
        }

        Vector3 _beltStart;

        static Vector3 Ahead(float d)
        {
            float a = -25f * Mathf.Deg2Rad;
            return new Vector3(d * Mathf.Sin(a), 0f, d * Mathf.Cos(a));
        }

        void Hide(string name)
        {
            if (_props == null) return;
            foreach (Transform c in _props)
                if (c.name == name && c.gameObject.activeSelf) { c.gameObject.SetActive(false); _hidden.Add(c.gameObject); }
        }

        // ---- 座る ----
        void SetupSit()
        {
            // 椅子（座面 0.45 m）：見る人から人の横と背中が見えるよう、右へ 35° 向ける
            _yaw = 35f; _pos = Vector3.zero;
            var rot = Quaternion.Euler(0f, _yaw, 0f);
            var dark = _assets != null ? _assets.DarkMetal : null;
            var white = _assets != null ? _assets.RobotWhite : null;
            bool stool = Has("support_body");
            if (stool)
            {
                // 発明の座面に座る（体を支える実験）
                var seat = PartT(Spec(p => p.Type == "seat"));
                if (seat != null)
                {
                    var b = WB(seat); var c = Lc(b.center);
                    _seatY = Lc(b.max).y;
                    var back = PartT(Spec(p => p.Type == "backrest"));
                    var face = back != null ? FlatDir(c - Lc(WB(back).center)) : Vector3.forward;
                    _yaw = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg;
                    _pos = new Vector3(c.x, 0f, c.z) - face * 0.02f;
                }
                Hide("SeatLoad"); // 重さの箱の代わりに人が座る
                return;
            }
            var chair = new GameObject("HumanChair").transform;
            chair.SetParent(_props, false);
            chair.localRotation = rot;
            _made.Add(chair.gameObject);
            bool massager = Has("massage");
            bool backDevice = _mount == "back" && !massager;
            float deviceHalf = 0f, forward = 0f; // もむ発明の厚みの半分と、その分だけ前へ伸ばす座面（人が座面から落ちないように）
            if (massager && _view != null)
            {
                // 厚みは、まっすぐ前を向けて測る（斜めに向けたまま囲む箱で測ると、実際より厚くなって浮く）
                _view.transform.rotation = _space.rotation;
                deviceHalf = WB(_view.transform).extents.z;
                _view.transform.rotation = _space.rotation * rot;
                forward = Mathf.Max(0f, -0.2f + 2f * deviceHalf + 0.1f - 0.02f);
            }
            Box(chair, "Seat", new Vector3(0f, 0.43f, -0.02f + forward * 0.5f), new Vector3(0.44f, 0.04f, 0.42f + forward), white);
            foreach (var (x, z) in new[] { (-0.19f, -0.19f), (0.19f, -0.19f), (-0.19f, 0.16f + forward), (0.19f, 0.16f + forward) })
                Box(chair, "Leg", new Vector3(x, 0.205f, z), new Vector3(0.035f, 0.41f, 0.035f), dark);
            // 背もたれ：背中に付ける発明（ヒーター）は背もたれの低い椅子、もむ発明は背もたれに取り付ける
            float backH = backDevice ? 0.18f : 0.48f;
            Box(chair, "Back", new Vector3(0f, 0.45f + backH * 0.5f, -0.215f), new Vector3(0.42f, backH, 0.03f), white);
            _seatY = 0.45f;
            _pos = rot * new Vector3(0f, 0f, 0.02f);
            if (massager && _view != null)
            {
                // もむ発明は椅子の背もたれに付ける：前を人の背中へ向け、背もたれの前に
                var v = _view.transform;
                var b = WB(v);
                float half = deviceHalf;
                // 背もたれ（高さ 0.48 m）の上寄りに、裏がぴったり付く位置
                var want = Wd(rot * new Vector3(0f, 0.45f + Mathf.Max(0.30f, 0.46f - b.extents.y), -0.2f + half));
                v.position += want - b.center;
                _fixedDevice = true; _fixedPos = v.position; _fixedRot = v.rotation;
                // 人は背当ての前に座る（背中の面が背当ての前の面に当たる位置）
                _pos = rot * new Vector3(0f, 0f, Mathf.Max(0.02f, -0.2f + 2f * half + 0.1f));
            }
            if (backDevice) { NeutralSit(); BindTo(_h.Bone(HumanBodyBones.Chest) ?? _h.Bone(HumanBodyBones.Spine), true); }
        }

        bool _fixedDevice; Vector3 _fixedPos; Quaternion _fixedRot;

        void NeutralSit()
        {
            D.Clear();
            D.Pos = Wd(_pos); D.Yaw = _space.eulerAngles.y + _yaw;
            D.Body = LabHuman.Body.Sit; D.SeatY = Wd(new Vector3(0f, _seatY, 0f)).y;
            _h.ApplyDriven(0f);
            // 背中に付ける発明は、座った背中の後ろへ（背中の面から発明の厚みの半分）
            if (_view != null && _mount == "back")
            {
                var chest = _h.Bone(HumanBodyBones.Chest) ?? _h.Bone(HumanBodyBones.Spine);
                var v = _view.transform;
                v.rotation = _h.transform.rotation;
                var b = WB(v);
                float half = Vector3.Dot(b.extents, new Vector3(Mathf.Abs(v.forward.x), 0f, Mathf.Abs(v.forward.z)));
                var want = chest.position - _h.transform.forward * (0.12f + half) - Vector3.up * 0.08f;
                v.position += want - b.center;
            }
        }

        void Box(Transform parent, string name, Vector3 pos, Vector3 size, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = size;
            if (m != null) go.GetComponent<Renderer>().sharedMaterial = m;
            LabProps.Dress(go, _assets);
            if (name == "Seat") _chairSeat = go.transform;
        }

        // ---- 落とす ----
        void SetupDrop()
        {
            // 発明の左に立ち、右手で落とす高さに持つ（見る人から右手が見える向き）
            _pos = new Vector3(-0.42f, 0f, 0.02f); _yaw = 90f;
            var g = HandlePart() ?? Spec(p => p.Type == "strap");
            var t = PartT(g);
            if (t != null && _view != null) { _gripLocal = _view.transform.InverseTransformPoint(WB(t).center); _hasGrip = true; }
        }

        // ---- 押して坂を上る ----
        Transform _handle;
        void SetupPush()
        {
            _handle = PartT(HandlePart());
            _pos = new Vector3(-1.8f, 0f, -0.6f);
        }

        // ---- 近づいて捨てる ----
        void SetupApproach()
        {
            // 近づく人の出発点は記録の最初の位置（ここから近づいて止まった所でゴミを捨てる）
            _approachZ0 = _run.Frames.Count > 0 ? _run.Frames[0].Leader.z : 3f;
            _pos = new Vector3(0f, 0f, _approachZ0); _yaw = 180f;
            if (Spec(p => p.Type == "container") != null && Has("detect"))
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "HumanTrash";
                Object.Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(_props, false);
                go.transform.localScale = Vector3.one * 0.07f;
                if (_assets != null && _assets.RobotWhite != null) go.GetComponent<Renderer>().sharedMaterial = _assets.RobotWhite;
                LabProps.Dress(go, _assets);
                _trash = go.transform; _made.Add(go);
            }
        }

        // ---- 手で持って床を掃除する ----
        void SetupSweep()
        {
            SetupHold();
            _pos = new Vector3(0.6f, 0f, 0.2f); _yaw = 180f;
        }

        // ================= 毎フレーム =================
        /// <summary>t は実験の経過時間（スイッチを押す間は負）。f は今の記録（落とす・先導・飛ぶ・近づく・坂で使う）。発明の位置を決めたあとに呼ぶ。</summary>
        public void Tick(float t, CourseFrame f)
        {
            if (_h == null) return;
            float dt = float.IsNaN(_lastT) ? 0f : Mathf.Clamp(t - _lastT, 0f, 0.1f);
            _lastT = t; _lastDt = dt;
            D.Clear();
            Moment = "";
            D.Look = Wd(_focus); D.LookW = 0f;
            Vector3 want = _pos; float wantYaw = _yaw; float moving = 0f;
            switch (_role)
            {
                case Role.Wear: TickWear(t, ref want, ref wantYaw, ref moving); break;
                case Role.Hold:
                    _holdWalk = false;
                    TickHold(t, dt);
                    if (_holdWalk) { want = _walkTarget; wantYaw = _walkYaw; moving = _walkMoving; }
                    break;
                case Role.Operate: TickOperate(t, dt, ref want, ref wantYaw, ref moving); break;
                case Role.Sit: TickSit(t); break;
                case Role.Drop: TickDrop(t, f); break;
                case Role.Push: TickPush(t, f, ref want, ref wantYaw, ref moving); break;
                case Role.Approach: TickApproach(t, dt, f, ref want, ref wantYaw, ref moving); break;
                case Role.Lead: TickLead(t, f, ref want, ref wantYaw, ref moving); break;
                case Role.Pilot: TickPilot(t, f, ref want, ref wantYaw); break;
                case Role.Guide: TickGuide(t, ref want, ref wantYaw, ref moving); break;
                case Role.Sweep: TickSweep(t, ref want, ref wantYaw, ref moving); break;
                case Role.Fold: TickFold(t); break;
                case Role.Field: TickField(t, dt, ref want, ref wantYaw, ref moving); break;
            }
            // 歩く：位置の変化から足の運びを決める
            var step = want - _pos; step.y = 0f;
            _walked += step.magnitude;
            _pos = want;
            _moving = Mathf.MoveTowards(_moving, moving, dt * 3f);
            _yaw = Mathf.MoveTowardsAngle(_yaw, wantYaw, dt * 220f);
            if (dt == 0f) { _yaw = wantYaw; _moving = moving; }
            D.Pos = Wd(_pos); D.Yaw = _space.eulerAngles.y + _yaw;
            D.Walked = _walked; D.Moving = _moving;
            if (D.Body == LabHuman.Body.Stand && _moving > 0.01f) D.Body = LabHuman.Body.Walk;
            _h.ApplyDriven(Mathf.Max(0f, t + PreRoll));
            AfterPose(t);
        }

        /// <summary>姿勢が決まったあと：身に付ける発明を骨に、持つ発明を手に、小物を手に。</summary>
        void AfterPose(float t)
        {
            if (_role == Role.Wear || _role == Role.Guide || (_role == Role.Sit && _mount == "back") || (_role == Role.Fold && _foldOnHead)) FollowBone();
            if (_fixedDevice && _view != null) _view.transform.SetPositionAndRotation(_fixedPos, _fixedRot);
            if (_role == Role.Hold || (_role == Role.Drop && t < 0f)) HoldDevicePost(t);
            if (_trash != null) TrashPost(t);
            if (Spot.On) FieldPost(t);
        }

        // ---- スイッチを押す動き（t は押し始めからの時間） ----
        /// <summary>指先でボタンを押す手の目標。0〜0.55 秒で手を伸ばし、0.55〜0.8 秒で 1 cm 押し込み、1.35 秒で戻す。</summary>
        LabHuman.HandGoal PressGoal(float s, out float w)
        {
            w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.55f, s)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.9f, 1.4f, s)));
            float push = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.65f, s)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 0.92f, s)));
            Vector3 n = PressNW;
            Vector3 dir = -n;
            Vector3 palm = Mathf.Abs(n.y) > 0.7f ? FlatDir(PressW - _h.transform.position) : Vector3.ProjectOnPlane(Vector3.down, dir).normalized;
            return new LabHuman.HandGoal { W = w, Pos = PressW + n * (0.012f - 0.012f * push), Dir = Mathf.Abs(n.y) > 0.7f ? palm : dir, Palm = Mathf.Abs(n.y) > 0.7f ? Vector3.down : palm, Grip = LabHuman.Grip.Point, Tip = true };
        }

        /// <summary>押す間の構え：ボタンの高さでしゃがみ・前かがみにする。</summary>
        void PressBody(float s, float w)
        {
            if (_role == Role.Hold) { D.Look = PressW; D.LookW = Mathf.Max(D.LookW, Mathf.Clamp01(w * 1.5f + 0.3f)); return; } // 手に持った発明：しゃがまず、手元を見て押す
            float h = Lc(PressW).y - _pos.y;
            float c = Mathf.Clamp01((1.0f - h) / 0.8f) * 0.85f;
            D.Body = c > 0.05f ? LabHuman.Body.Crouch : D.Body;
            D.Crouch = Mathf.Max(D.Crouch, c * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.1f, 0.4f, s)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.05f, 1.5f, s))));
            D.Lean = Mathf.Max(D.Lean, 0.25f * w);
            D.Look = PressW; D.LookW = Mathf.Max(D.LookW, Mathf.Clamp01(w * 1.5f + 0.3f));
        }

        void DoPress(float s, bool left)
        {
            if (_pressByPhone)
            {
                // 手が届かない所：スマホで動かす（画面を見て、親指で押す見当）
                D.PhoneW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.4f, s)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.1f, 1.5f, s)));
                D.Look = PressW; D.LookW = Mathf.InverseLerp(0.9f, 1.3f, s);
                return;
            }
            var g = PressGoal(s, out float w);
            if (left) D.L = g; else D.R = g;
            PressBody(s, w);
        }

        // ---- 身に付ける ----
        void TickWear(float t, ref Vector3 want, ref float wantYaw, ref float moving)
        {
            if (_sc == ExperimentCatalog.SafetyCheck || _sc == ExperimentCatalog.NoiseCheck) wantYaw = 155f + 25f * Mathf.Max(0f, t); // その場で回って全体を見せる
            bool walk = _sc == ExperimentCatalog.WearWalk || _sc == ExperimentCatalog.OutdoorWeather || _sc == ExperimentCatalog.NightRoad || _sc == ExperimentCatalog.StrengthCheck;
            if (walk)
            {
                WalkBackAndForth(t); want = _walkTarget + Vector3.up * _standOn; wantYaw = _walkYaw; moving = _walkMoving;
                if (_mount == "foot" && _shoeParts.Count == 0) { moving = 0f; D.ArmsOut = 0.45f; D.Body = LabHuman.Body.Crouch; D.Crouch = 0.12f; D.Lean = 0.08f; } // 足の発明で滑るように進む
                return;
            }
            if (Spot.On) { FieldWear(t, ref want, ref wantYaw, ref moving); return; }
            // 頭の上の発明（雨よけ・日よけ）：両手がふさがっていても使える（左手でスマホ・右手に紙袋）
            if ((_mount == "head" || _mount == "air") && (Has("sun_shade") || Has("rain_shield") || Has("follow_head")))
            {
                D.PhoneW = 1f; D.Bag = true;
                return;
            }
            if (_mount == "wrist") WristGlance(t, 3.5f);
            if (_mount == "back" && (Has("detect") || Has("alert")))
            {
                // 後ろの知らせ：ときどき振り返る
                float p = Mathf.Repeat(t, 5f);
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.5f, 3.0f, p)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.8f, 4.3f, p)));
                D.Look = _h.transform.position + Vector3.up * 1.5f - _h.transform.forward * 2f + _h.transform.right * 1.5f; D.LookW = k * 0.8f;
            }
            if (_mount == "waist" && Has("illuminate"))
            {
                D.Look = _h.transform.position + _h.transform.forward * 2.2f; D.LookW = 0.5f;
            }
        }

        /// <summary>手首の発明を見る：周期ごとに左の手首を顔の前へ上げる。</summary>
        void WristGlance(float t, float period)
        {
            float p = Mathf.Repeat(t + 1f, period);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.7f, p)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.6f, 2.1f, p)));
            if (k <= 0f) return;
            var root = _h.transform;
            var at = _h.Eye - Vector3.up * 0.38f + root.forward * 0.3f - root.right * 0.02f;
            D.L = new LabHuman.HandGoal { W = k, Pos = at, Dir = root.right * 0.9f + root.forward * 0.1f, Palm = -Vector3.up * 0.3f - root.forward, Grip = LabHuman.Grip.Relax };
            D.Look = at; D.LookW = k;
            if (k > 0.9f) Moment = "wrist";
        }

        void WalkBackAndForth(float t)
        {
            // 2.4 m を行き来する（端で振り向く）。速さ 0.9 m/s
            const float half = 1.2f, speed = 0.9f;
            float span = half * 2f, cyc = span / speed + 1.2f;
            float u = Mathf.Repeat(Mathf.Max(0f, t), cyc * 2f);
            float x; float dir;
            if (u < cyc) { float k = Mathf.Clamp01(u / (span / speed)); x = -half + span * k; dir = 1f; }
            else { float k = Mathf.Clamp01((u - cyc) / (span / speed)); x = half - span * k; dir = -1f; }
            bool turning = (u > span / speed && u < cyc) || u > cyc + span / speed;
            float z = _sc == ExperimentCatalog.OutdoorWeather ? 0.15f : 0f;
            _walkTarget = new Vector3(x, 0f, z);
            _walkYaw = turning ? (dir > 0f ? -90f : 90f) : (dir > 0f ? 90f : -90f);
            _walkMoving = turning ? 0f : 1f;
            if (_mount == "wrist") WristGlance(t, 4f);
        }

        Vector3 _walkTarget; float _walkYaw, _walkMoving;
        bool _holdWalk;

        // ---- 手に持つ ----
        void TickHold(float t, float dt)
        {
            // 右手で持つ（スイッチは左手で押す）。手回しの発電は右手でクランクを回すので、左手で持つ
            bool crank = Has("generate_power");
            if (t >= 0f && (_sc == ExperimentCatalog.WearWalk || _sc == ExperimentCatalog.OutdoorWeather || _sc == ExperimentCatalog.NightRoad))
            {
                // 持って歩く
                WalkBackAndForth(t);
                _holdWalk = true;
            }
            float press0 = -PreRoll;
            if (_hasPress && t < 0f) DoPress(t - press0, left: !crank ? true : false);
            // 1日使う：使い始める時刻にスイッチを押す
            if (_hasPress && _sc == ExperimentCatalog.DailyUse && _plan != null)
            {
                float use0 = EnergyModel.UseStart(_plan.Get("usage", "hoursPerDay")) / 24f * DailyUseScenario.PlaybackSec;
                float s = t - use0 + 0.6f;
                if (s > 0f && s < PressSec) DoPress(s, left: !crank);
            }
            if (crank && _sc == ExperimentCatalog.DailyUse) CrankHand(t);
            if (Has("illuminate")) { D.Look = _h.transform.position + _h.transform.forward * 2f; D.LookW = Mathf.Max(D.LookW, 0.4f); }
            if (Spot.On && t >= 0f) FieldHold(t);
        }

        /// <summary>手回しの発電：クランクを回す時間だけ、右手でつまみを回す。</summary>
        void CrankHand(float t)
        {
            if (_plan == null || _view == null) return;
            float hours = _plan.Get("usage", "hoursPerDay"), use0 = EnergyModel.UseStart(hours);
            float crank0 = Mathf.Max(0f, use0 - 1f), minutes = GenerateModel.Minutes(_dna);
            float t0 = crank0 / 24f * DailyUseScenario.PlaybackSec, len = Mathf.Max(0.9f, minutes / 60f / 24f * DailyUseScenario.PlaybackSec);
            float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(t0 - 0.5f, t0, t)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(t0 + len, t0 + len + 0.5f, t)));
            if (w <= 0f) return;
            Transform knob = null;
            foreach (var p in _dna.Parts)
            {
                if (p.Type != "hand_generator") continue;
                var pt = PartT(p);
                if (pt == null) continue;
                knob = FindChild(pt, "CRANK_KNOB") ?? FindChild(pt, "CRANK") ?? pt;
                break;
            }
            if (knob == null) return;
            D.R = new LabHuman.HandGoal { W = w, Pos = knob.position, Grip = LabHuman.Grip.Fist };
            if (w > 0.9f) Moment = "crank";
            D.Look = knob.position; D.LookW = Mathf.Max(D.LookW, w * 0.8f);
        }

        Transform FindChild(Transform t, string name)
        {
            // 見つからなかったこと（null）も覚えておく。見つけた子が消えていたら探し直す
            if (_childOf.TryGetValue((t, name), out var hit) && (ReferenceEquals(hit, null) || hit != null)) return hit;
            hit = null;
            foreach (var c in t.GetComponentsInChildren<Transform>()) if (c.name.StartsWith(name)) { hit = c; break; }
            _childOf[(t, name)] = hit;
            return hit;
        }

        /// <summary>持つ発明を手の位置に置き、その手で握る（姿勢が決まったあと）。</summary>
        void HoldDevicePost(float t)
        {
            if (_view == null) return;
            var root = _h.transform;
            bool crank = Has("generate_power") && !Spot.On;
            bool left = crank; // 手回しのときは左手で持つ
            Vector3 side = left ? -root.right : root.right;
            Vector3 grip;
            if (_role == Role.Drop)
            {
                // 落とす高さに持つ（記録の高さ）
                grip = _view.transform.position;
                return;
            }
            bool light = Has("illuminate");
            grip = root.position + Vector3.up * (light ? 1.05f : 0.98f) + root.forward * (light ? 0.36f : 0.3f) + side * 0.17f;
            if (Spot.On) grip = FieldGrip(grip);
            PlaceHeld(grip, Quaternion.LookRotation(root.forward, Vector3.up));
            // 手を持つ点へ（姿勢のあとに手だけ合わせる）
            var g = new LabHuman.HandGoal { W = 1f, Pos = grip, Grip = LabHuman.Grip.Hold };
            if (left) D.L = g; else D.R = g;
            _h.ApplyDriven(Mathf.Max(0f, t + PreRoll));
            if (_hasPress && t < 0f && !_pressByPhone) { } // 押す手の目標は Tick で入れた
        }

        // ---- 置いて使う ----
        void TickOperate(float t, float dt, ref Vector3 want, ref float wantYaw, ref float moving)
        {
            // 1日使う：使い始める時刻にスイッチを押す（押す場所で待つ）
            if (_hasPress && !_pressByPhone && _sc == ExperimentCatalog.DailyUse && _plan != null)
            {
                float use0 = EnergyModel.UseStart(_plan.Get("usage", "hoursPerDay")) / 24f * DailyUseScenario.PlaybackSec;
                float sp = t - use0 + 0.6f;
                want = _pressSpot; wantYaw = YawTo(_pressSpot, Lc(PressW));
                if (sp > 0f && sp < PressSec) DoPress(sp, left: false);
                else { D.Look = Wd(_focus); D.LookW = 0.7f; }
                return;
            }
            // スイッチを押す（実験の時計の前）
            if (_hasPress && t < 0f)
            {
                DoPress(t + PreRoll, left: false);
                want = _pos; wantYaw = YawTo(_pos, _press);
                return;
            }
            // 押した場所から、使う場所へ歩く
            var target = _home;
            var d = target - _pos; d.y = 0f;
            if (d.magnitude > 0.05f)
            {
                float speed = 1.0f;
                want = _pos + d.normalized * Mathf.Min(d.magnitude, speed * dt);
                wantYaw = YawTo(_pos, target);
                moving = 1f;
                D.Look = Wd(target + Vector3.up * 1.5f); D.LookW = 0f;
                return;
            }
            want = target;
            wantYaw = YawTo(_pos, _focus);
            D.Look = Wd(_focus); D.LookW = 0.85f;
            OperateUse(t);
        }

        /// <summary>機能ごとの使い方（使う場所に着いたあと）。</summary>
        void OperateUse(float t)
        {
            var root = _h.transform;
            if (_plan != null && _plan.Has("breeze"))
            {
                // 風を受ける：少し顔を上げ、ときどき手のひらを風に向ける
                D.Look = Wd(_focus) + Vector3.up * 0.3f; D.LookW = 0.6f; D.Lean = -0.1f;
                float p = Mathf.Repeat(t, 5f);
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.0f, 1.6f, p)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.2f, 3.8f, p)));
                if (k > 0f) D.R = new LabHuman.HandGoal { W = k, Pos = root.position + Vector3.up * 1.25f + root.forward * 0.42f + root.right * 0.2f, Dir = Vector3.up, Palm = -root.forward, Grip = LabHuman.Grip.Flat };
                return;
            }
            if (_plan != null && _plan.Has("phone"))
            {
                // 知らせが来たらスマホを見る（2 秒からずっと）
                D.PhoneW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.9f, t));
                D.LookW = 0f;
                return;
            }
            if (_plan != null && _plan.Has("viewer"))
            {
                D.LookW = 1f;
                if (Has("play_audio")) D.Look += Vector3.up * 0.02f * Mathf.Sin(t * 6f);
                return;
            }
            if (Has("play_audio"))
            {
                // 声を聞く：うなずきながら聞く
                D.Look = Wd(_focus) + Vector3.up * 0.05f * Mathf.Sin(t * 4f); D.LookW = 0.9f;
                return;
            }
            if (_plan != null && _plan.Has("items") && _plan != null)
            {
                // ベルトの端に物を載せる（ConveyFx が物を出す時刻に合わせて手を伸ばす）
                float interval = ConveyInterval();
                float since = Mathf.Repeat(t - 0.4f + 0.55f, interval);
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.45f, since)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1.0f, since)));
                if (k > 0f && t > -0.2f) D.R = new LabHuman.HandGoal { W = k, Pos = Wd(_beltStart) + Vector3.up * 0.06f, Dir = WDir(FlatDir(_beltStart - _pos)), Palm = Vector3.down, Grip = LabHuman.Grip.Hold };
                if (k > 0.9f) Moment = "place";
                float beltH = _beltStart.y - _pos.y;
                D.Lean = (beltH < 0.5f ? 0.4f : 0.15f) * Mathf.Max(k, 0.4f);
                float cr = Mathf.Clamp01((0.85f - beltH) / 0.7f) * 0.8f;
                if (cr > 0.02f) { D.Body = LabHuman.Body.Crouch; D.Crouch = cr; }
                return;
            }
            if (_plan != null && _plan.Has("payload") && Has("rotate_table"))
            {
                // 回る台の物をスマホで撮る
                D.PhoneW = 1f; D.PhoneAim = Wd(_focus); D.PhoneAimW = 1f; D.Look = Wd(_focus); D.LookW = 0.3f;
                float th = _focus.y - _pos.y;
                D.Lean = th < 0.6f ? 0.25f : 0.1f;
                return;
            }
            if (_plan != null && _plan.Has("dispense"))
            {
                D.Body = LabHuman.Body.Crouch; D.Crouch = 0.65f; D.LookW = 1f;
                return;
            }
            if (_plan != null && _plan.Has("room"))
            {
                // 部屋の空気：深く息をする（胸を大きく）
                D.LookW = 0.6f;
                return;
            }
            if (_sc == ExperimentCatalog.NoiseCheck)
            {
                // 音を聞く：右手を耳に当てる
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.9f, t));
                D.R = new LabHuman.HandGoal { W = k, Pos = _h.Ear + root.right * 0.035f, Dir = Vector3.up, Palm = -root.right, Grip = LabHuman.Grip.Flat };
                return;
            }
            if (_sc == ExperimentCatalog.SafetyCheck || _sc == ExperimentCatalog.StrengthCheck)
            {
                // 確かめる：しゃがんで近くで見て、指で示す／取り付けを手で押して揺らす
                var db = DeviceBounds;
                // 触れる所：人に近い面の、手の届く高さ（0.95 m 前後。発明の上下の中に収める）
                float floorY = _h.transform.position.y;
                float hy = Mathf.Clamp(floorY + 0.95f, db.min.y + 0.03f, db.max.y - 0.03f);
                var near = db.ClosestPoint(new Vector3(root.position.x, hy, root.position.z));
                float reachH = near.y - floorY;
                D.Body = LabHuman.Body.Crouch; D.Crouch = Mathf.Clamp01((0.95f - reachH) / 0.7f) * 0.8f; D.Lean = 0.2f;
                D.Look = near; D.LookW = 1f;
                bool tug = _sc == ExperimentCatalog.StrengthCheck;
                var outward = FlatDir(root.position - near);
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1.2f, t));
                if (tug) near += outward * 0.012f * (0.5f + 0.5f * Mathf.Sin(t * 9f)); // 手で押さえて揺らす
                D.R = new LabHuman.HandGoal { W = k, Pos = near + outward * (tug ? 0.025f : 0.04f), Dir = tug ? Vector3.up : -outward, Palm = tug ? -outward : Vector3.down, Grip = tug ? LabHuman.Grip.Flat : LabHuman.Grip.Point, Tip = !tug };
                return;
            }
            if (_sc == ExperimentCatalog.LiftTask)
            {
                // 持ち上がる荷物を目で追う
                D.LookW = 1f; return;
            }
        }

        float ConveyInterval()
        {
            var b = _dna.FindBehavior("convey");
            var spec = _dna.FindPart(b?.TargetPart ?? "");
            float speed = Mathf.Max(0.01f, _dna.GetParameter("convey", "beltSpeed", 0.2f));
            var r = ConveyModel.Evaluate(speed, _dna.GetParameter("convey", "inclineDeg", 0f), ConveyModel.LengthM(spec), _plan.Get("items", "kg"), _plan.Get("items", "lengthM"), _plan.Get("items", "perMin"), ConveyModel.CapacityKg(spec));
            return Mathf.Max(r.SpacingM / speed, 60f / Mathf.Max(1f, _plan.Get("items", "perMin")));
        }

        // ---- 座る ----
        void TickSit(float t)
        {
            D.Body = LabHuman.Body.Sit;
            D.SeatY = Wd(new Vector3(0f, _seatY, 0f)).y;
            var root = _h.transform;
            bool massage = Has("massage");
            if (Has("support_body"))
            {
                // 体を支える：座って、背もたれにもたれる
                D.Recline = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.0f, 2.5f, t)) * (Spec(p => p.Type == "backrest") != null ? 1f : 0f);
            }
            else if (massage) D.Recline = 0.6f;
            // 手：太ももの上。ヒーターは寒い間は手をこすり合わせる
            var hips = _h.Bone(HumanBodyBones.Hips);
            float rub = Has("heat") ? (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.5f, 4f, t))) : 0f;
            Vector3 lap = hips != null ? hips.position + root.forward * 0.3f + Vector3.up * 0.06f : root.position + Vector3.up * 0.55f;
            if (rub > 0f)
            {
                float w = Mathf.Sin(t * 10f) * 0.03f;
                var mid = lap + root.forward * 0.08f + Vector3.up * 0.12f;
                D.L = new LabHuman.HandGoal { W = rub, Pos = mid - root.right * 0.03f + root.forward * w, Dir = root.forward, Palm = root.right, Grip = LabHuman.Grip.Flat };
                if (rub > 0.9f) Moment = "rub";
                D.R = new LabHuman.HandGoal { W = rub, Pos = mid + root.right * 0.03f - root.forward * w, Dir = root.forward, Palm = -root.right, Grip = LabHuman.Grip.Flat };
            }
            else
            {
                D.L = new LabHuman.HandGoal { W = 1f, Pos = lap - root.right * 0.12f, Dir = root.forward, Palm = Vector3.down, Grip = LabHuman.Grip.Relax };
                D.R = new LabHuman.HandGoal { W = 1f, Pos = lap + root.right * 0.12f, Dir = root.forward, Palm = Vector3.down, Grip = LabHuman.Grip.Relax };
            }
            D.Look = root.position + Vector3.up * (massage ? 0.9f : 1.2f) + root.forward * 2f; D.LookW = 0.5f;
        }

        // ---- 落とす ----
        void TickDrop(float t, CourseFrame f)
        {
            var root = _h.transform;
            // 落とす前：右手で発明を持つ（指で包む）。0 秒で手を開き、落ちていくのを目で追う
            var dev = _view != null ? DeviceBounds.center : Wd(f.Device);
            if (t < 0f || _view == null)
            {
                D.R = new LabHuman.HandGoal { W = 1f, Pos = dev + (root.position - dev).normalized * 0.0f + Vector3.up * 0.0f, Grip = LabHuman.Grip.Hold };
            }
            else
            {
                float k = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.9f, t));
                var hold = Wd(new Vector3(0f, _plan != null ? _plan.Get("drop", "heightM") : 1f, 0f));
                D.R = new LabHuman.HandGoal { W = Mathf.Max(0.0f, k), Pos = hold + Vector3.up * 0.03f, Grip = LabHuman.Grip.Flat };
            }
            D.Look = dev; D.LookW = 1f;
            float h = _plan != null ? _plan.Get("drop", "heightM") : 1f;
            if (h < 0.75f) { D.Body = LabHuman.Body.Crouch; D.Crouch = Mathf.Clamp01((0.95f - h) / 0.6f) * 0.7f; }
        }

        // ---- 押して坂を上る ----
        void TickPush(float t, CourseFrame f, ref Vector3 want, ref float wantYaw, ref float moving)
        {
            if (_handle == null || _view == null) return;
            var hb = WB(_handle); var hc = Lc(hb.center);
            var fwd = LDir(_view.transform.forward); fwd.y = 0f; fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : Vector3.right;
            // 取っ手の後ろ 0.45 m に立つ（坂の上では坂の高さに）
            var stand = new Vector3(hc.x, 0f, hc.z) - fwd * 0.45f;
            stand.y = SlopeY(stand.x);
            bool done = _run != null && t > _run.Duration - 1.4f;
            float letGo = done ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_run.Duration - 1.4f, _run.Duration - 0.8f, t)) : 0f;
            if (done) stand -= fwd * 0.35f * letGo;
            if (_hasPress && t < 0f) { DoPress(t + PreRoll, left: false); want = stand; wantYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg; return; }
            var mv = stand - _pos; mv.y = 0f;
            moving = mv.magnitude > 0.004f ? 1f : 0f;
            want = stand; wantYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            var root = _h.transform;
            float w = 1f - letGo;
            D.L = new LabHuman.HandGoal { W = w, Pos = hb.center - _h.transform.right * Mathf.Min(0.18f, hb.extents.magnitude * 0.6f), Grip = LabHuman.Grip.Hold };
            D.R = new LabHuman.HandGoal { W = w, Pos = hb.center + _h.transform.right * Mathf.Min(0.18f, hb.extents.magnitude * 0.6f), Grip = LabHuman.Grip.Hold };
            D.Lean = 0.25f * w;
            D.Look = Wd(Lc(DeviceBounds.center)); D.LookW = 0.6f;
        }

        float SlopeY(float x)
        {
            if (_plan == null || _sc != ExperimentCatalog.ClimbSlope) return 0f;
            float a = _plan.Get("slope", "angleDeg") * Mathf.Deg2Rad, len = _plan.Get("slope", "lengthM");
            float x0 = -0.5f * len * Mathf.Cos(a), x1 = 0.5f * len * Mathf.Cos(a);
            if (x <= x0) return 0f;
            if (x >= x1) return len * Mathf.Sin(a);
            return (x - x0) * Mathf.Tan(a);
        }

        // ---- 近づいて捨てる ----
        float _approachZ0 = float.NaN;
        void TickApproach(float t, float dt, CourseFrame f, ref Vector3 want, ref float wantYaw, ref float moving)
        {
            var target = new Vector3(f.Leader.x, 0f, f.Leader.z);
            if (float.IsNaN(_approachZ0)) _approachZ0 = target.z;
            var mv = target - _pos; mv.y = 0f;
            bool coming = mv.z < -1e-4f, going = mv.z > 1e-4f;
            moving = (coming || going) ? 1f : 0f;
            want = target;
            wantYaw = going ? 0f : 180f;
            if (!coming && !going) wantYaw = _yaw;
            var dev = DeviceBounds;
            D.Look = dev.center; D.LookW = going ? 0f : 0.8f;
            if (Has("illuminate") && !going) { D.Look = dev.center + Vector3.up * 0.2f; D.LookW = 1f; }
            // 留まる間：ゴミを投げ入れる（ふたが開いてから）
            if (_trash != null)
            {
                bool dwell = !coming && !going && target.z < _approachZ0 - 0.2f;
                _dwellT = dwell ? _dwellT + dt : 0f;
                if (dwell)
                {
                    float s = _dwellT;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.8f, s)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.3f, 1.8f, s)));
                    var over = new Vector3(dev.center.x, dev.max.y + 0.12f, dev.center.z) + (_h.transform.position - dev.center).normalized * 0.05f;
                    over.y = dev.max.y + 0.12f;
                    D.R = new LabHuman.HandGoal { W = k, Pos = over, Palm = Vector3.down, Dir = _h.transform.forward, Grip = s < 1.0f ? LabHuman.Grip.Hold : LabHuman.Grip.Flat };
                    if (s > 0.9f && s < 1.15f) Moment = "toss";
                    D.Look = over; D.LookW = 1f;
                }
            }
        }
        float _dwellT;

        void TrashPost(float t)
        {
            // 0：手の中 → 1：手を開いたら真下に落ちる → 2：箱の中で止まる（2 回目からは手ぶら）
            if (_trash == null || _role != Role.Approach) return;
            var dev = DeviceBounds;
            if (_trashState == 0)
            {
                _trash.position = _h.Palm(false) + _h.transform.forward * 0.01f;
                if (_dwellT >= 1.0f) { _trashState = 1; _dropFrom = _trash.position; _fallT = 0f; }
                return;
            }
            if (_trashState == 1)
            {
                _fallT += Mathf.Max(0f, _lastDt);
                float y = _dropFrom.y - 0.5f * 9.8f * _fallT * _fallT;
                float floor = dev.min.y + 0.06f;
                _trash.position = new Vector3(_dropFrom.x, Mathf.Max(floor, y), _dropFrom.z);
                if (y <= floor) _trashState = 2;
            }
        }
        Vector3 _dropFrom; int _trashState; float _fallT, _lastDt;

        // ---- 先導して歩く・乗って飛ぶ ----
        void TickLead(float t, CourseFrame f, ref Vector3 want, ref float wantYaw, ref float moving)
        {
            var target = new Vector3(f.Leader.x, 0f, f.Leader.z);
            if (_sc == "flight_deck" && _view != null)
            {
                // 飛行デッキ（足に付けない発明）：発明の横 1.2 m を一緒に歩いて見守る
                var dc = Lc(DeviceBounds.center);
                target = new Vector3(dc.x, 0f, dc.z - 1.2f);
            }
            var mv = target - _pos; mv.y = 0f;
            if (mv.sqrMagnitude > 1e-6f) { wantYaw = Mathf.Atan2(mv.x, mv.z) * Mathf.Rad2Deg; moving = 1f; }
            want = target;
            // ときどき振り返って、ついてくる発明を見る
            float p = Mathf.Repeat(t, 6f);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.5f, 4.0f, p)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4.8f, 5.3f, p)));
            if (_view != null) { D.Look = DeviceBounds.center; D.LookW = k * 0.9f; }
        }

        void TickPilot(float t, CourseFrame f, ref Vector3 want, ref float wantYaw)
        {
            if (_view == null) return;
            // 足に付けた発明の上に立つ：足の裏を発明の上の面に、腕を広げて釣り合いを取る
            var b = DeviceBounds;
            var top = Lc(new Vector3(b.center.x, b.max.y, b.center.z));
            var prev = _pos;
            want = new Vector3(top.x, top.y - 0.03f, top.z);
            var mv = want - prev; mv.y = 0f;
            wantYaw = mv.sqrMagnitude > 1e-6f ? Mathf.Atan2(mv.x, mv.z) * Mathf.Rad2Deg : 90f;
            D.ArmsOut = 0.7f; D.Crouch = 0.18f; D.Body = LabHuman.Body.Crouch; D.Lean = 0.1f;
            D.Look = _h.transform.position + _h.transform.forward * 3f + Vector3.up * 1.2f; D.LookW = 0.5f;
        }

        // ---- 道案内で歩く ----
        void TickGuide(float t, ref Vector3 want, ref float wantYaw, ref float moving)
        {
            if (_plan == null) return;
            int turns = Mathf.RoundToInt(_plan.Get("route", "turns"));
            // 道：前へ 1.5 m ごとに左右へ交互に 90° 曲がる（CourseLabController と同じ並び）
            var pts = new List<Vector3>();
            var p = new Vector2(0f, 0.4f); var dir = new Vector2(0f, 1f);
            pts.Add(new Vector3(p.x, 0f, p.y));
            for (int i = 0; i <= turns; i++)
            {
                p += dir * 1.5f;
                pts.Add(new Vector3(p.x, 0f, p.y));
                dir = i % 2 == 0 ? new Vector2(-dir.y, dir.x) : new Vector2(dir.y, -dir.x);
            }
            float total = 1.5f * (turns + 1);
            float dur = _run != null ? Mathf.Max(2f, _run.Duration - 1f) : 7f;
            float dist = Mathf.Clamp01(Mathf.Max(0f, t) / dur) * total;
            int seg = Mathf.Min(pts.Count - 2, Mathf.FloorToInt(dist / 1.5f));
            float u = dist - seg * 1.5f;
            var a = pts[seg]; var b = pts[seg + 1];
            want = Vector3.Lerp(a, b, u / 1.5f);
            var sdir = (b - a).normalized;
            wantYaw = Mathf.Atan2(sdir.x, sdir.z) * Mathf.Rad2Deg;
            moving = dist < total - 0.01f && t > 0f ? 1f : 0f;
            // 曲がり角の手前で手首の知らせを見る
            if (seg < turns && u > 0.7f)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1.05f, u)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.3f, 1.5f, u)));
                var root = _h.transform;
                var at = _h.Eye - Vector3.up * 0.38f + root.forward * 0.3f;
                D.L = new LabHuman.HandGoal { W = k, Pos = at, Dir = root.right * 0.9f + root.forward * 0.1f, Palm = -Vector3.up * 0.3f - root.forward, Grip = LabHuman.Grip.Relax };
                D.Look = at; D.LookW = k;
            }
        }

        // ---- 手で持って床を掃除する ----
        void TickSweep(float t, ref Vector3 want, ref float wantYaw, ref float moving)
        {
            if (_view == null) return;
            var v = _view.transform;
            var dc = Lc(DeviceBounds.center);
            if (_hasPress && t < 0f)
            {
                // 床の手前で、発明を手に取ってスイッチを押す
                want = new Vector3(dc.x, 0f, dc.z) - new Vector3(0f, 0f, 0.55f); wantYaw = 0f;
                D.Body = LabHuman.Body.Crouch; D.Crouch = 0.75f; D.Lean = 0.3f;
                D.R = new LabHuman.HandGoal { W = 1f, Pos = HoldPoint(), Grip = LabHuman.Grip.Hold };
                DoPress(t + PreRoll, left: true);
                return;
            }
            // 発明の後ろ（進む向きの反対）0.55 m にしゃがんで、右手で発明を動かす
            var fwd = FlatDir(LDir(v.forward));
            var stand = new Vector3(dc.x, 0f, dc.z) - fwd * 0.5f + new Vector3(fwd.z, 0f, -fwd.x) * 0.12f;
            var mv = stand - _pos; mv.y = 0f;
            moving = mv.magnitude > 0.003f ? 1f : 0f;
            want = Vector3.Lerp(_pos, stand, 0.25f);
            wantYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            D.Body = LabHuman.Body.Crouch; D.Crouch = 0.75f; D.Lean = 0.35f;
            D.R = new LabHuman.HandGoal { W = 1f, Pos = HoldPoint(), Grip = LabHuman.Grip.Hold };
            D.Look = DeviceBounds.center; D.LookW = 1f;
        }

        Vector3 HoldPoint() => _hasGrip && _view != null ? _view.transform.TransformPoint(_gripLocal) : DeviceBounds.center + Vector3.up * DeviceBounds.extents.y;

        // ---- 折りたたむ日よけ：広げて頭にかぶり、最後にたたんでかばんへ ----
        bool _foldOnHead = false; // 広げる・たたむ動き（LabMotion の FoldFx）が発明の位置を決めるので、骨には付けない
        void TickFold(float t)
        {
            if (_view == null) return;
            var root = _h.transform;
            float dur = _run != null ? _run.Duration : 10f;
            var b = DeviceBounds;
            float close = dur - 2.0f;
            // 広げる間と、たたむ間は両手で縁を持つ
            bool hands = (t >= 0f && t < 2.2f) || (t > close - 0.4f && t < close + 1.4f);
            float k = hands ? 1f : 0f;
            float kk = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.3f, 0.3f, t)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.8f, 2.4f, t)))
                     + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(close - 0.6f, close - 0.1f, t)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(close + 1.2f, close + 1.7f, t)));
            if (kk > 0f)
            {
                var c = b.center; float r = Mathf.Max(0.08f, Mathf.Min(b.extents.x, b.extents.z) * 0.9f);
                var y = Mathf.Min(b.center.y, _h.Eye.y + 0.25f);
                D.L = new LabHuman.HandGoal { W = kk, Pos = new Vector3(c.x, y, c.z) - root.right * r, Grip = LabHuman.Grip.Hold };
                D.R = new LabHuman.HandGoal { W = kk, Pos = new Vector3(c.x, y, c.z) + root.right * r, Grip = LabHuman.Grip.Hold };
                D.Look = c; D.LookW = 0.6f;
            }
            else { D.Look = b.center; D.LookW = 0.35f; }
            _ = k;
        }
    }
}

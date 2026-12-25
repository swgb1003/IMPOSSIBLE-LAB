using System.Collections.Generic;
using ImpossibleLab.Core;
using UnityEngine;
using Drive = ImpossibleLab.LabHuman.Drive;
using Grip = ImpossibleLab.LabHuman.Grip;
using HandGoal = ImpossibleLab.LabHuman.HandGoal;

namespace ImpossibleLab
{
    /// <summary>
    /// 分野の実験 15 種類（2026-12-25）での人の動き：発明を使う手つきと、立つ場所。
    /// 置き場所と時間割は FieldStage、道具と発明の動きは LabMotionField.cs と同じ物を使い、手と物の時刻をそろえる。
    /// </summary>
    public sealed partial class LabHumanDirector
    {
        FieldStage.Spot Spot;
        Vector3 _size;          // 発明の見た目の大きさ（回す前）
        Transform _box, _item, _book;
        Vector3 _boxFloor; float _boxSize, _itemSize;
        Vector3? _gripAt;       // 手に持つ発明を持っていく所（ワールド）
        float _openW;

        // ---------------- 準備 ----------------

        /// <summary>置く発明・空から降りる・水に浮かべる実験は Field（自分で立つ場所を決める）。身に付ける・持つ発明は、いつもの役に分野の動きを足す。</summary>
        Role FieldRole() => Placed || _sc == FieldCatalog.WaterSurface || _sc == FieldCatalog.AirDescent ? Role.Field : Worn ? Role.Wear : Held ? Role.Hold : Role.Field;

        /// <summary>始めにスイッチを押す実験。</summary>
        bool FieldPresses => _sc == FieldCatalog.CookFood || _sc == FieldCatalog.ReadText || _sc == FieldCatalog.PlaySound || _sc == FieldCatalog.ElectricCheck
            || _sc == FieldCatalog.WaterClean || _sc == FieldCatalog.RepeatMotion || _sc == FieldCatalog.WashDry;

        float Mt(string key, float def) { var m = _run.Result.Metric(key); return m != null ? m.Value : def; }

        void SetupField()
        {
            if (_sc == FieldCatalog.BodyMove && _plan != null && _plan.Get("posture", "liftKg") > 0.5f)
            {
                _boxSize = Mathf.Clamp(0.2f + 0.01f * _plan.Get("posture", "liftKg"), 0.2f, 0.4f);
                _box = Thing(PrimitiveType.Cube, "LiftBox", Vector3.one * _boxSize, _assets != null ? _assets.AccentOrange : null);
            }
            if (_sc == FieldCatalog.PutTake && _plan != null)
            {
                _itemSize = Mathf.Clamp(_plan.Get("shelf_use", "itemSizeM"), 0.03f, 0.2f);
                _item = Thing(PrimitiveType.Cube, "TakeItem", Vector3.one * _itemSize, _assets != null ? _assets.AccentOrange : null);
            }
            if (_sc == FieldCatalog.ReadText && !Spot.Placed) _book = Thing(PrimitiveType.Cube, "Book", new Vector3(0.34f, 0.03f, 0.23f), _assets != null ? _assets.RobotWhite : null);
            if (_role == Role.Wear) { _yaw = WearYaw; _pos = Vector3.up * _standOn; PlaceLoose(0f); return; }
            if (_role != Role.Field) { PlaceLoose(0f); return; }

            var db = DeviceBounds; var dc = Lc(db.center);
            float front = _size.z * 0.5f;
            _home = Spot.P(0.03f, 0f, Spot.OnTable ? FieldStage.TableD * 0.5f + 0.2f : front + 0.42f);
            _focus = dc; _hasFocus = true;
            switch (_sc)
            {
                case FieldCatalog.WaterSurface: _home = new Vector3(0.35f, 0f, FieldStage.BasinZ + FieldStage.BasinD * 0.5f + 0.36f); break;
                case FieldCatalog.AirDescent: _home = new Vector3(1.25f, 0f, 0.55f); break;
                case FieldCatalog.WindSite: _home = Spot.At + new Vector3(0.75f, 0f, 0.4f + _size.x * 0.5f); break;     // 羽根から離れた風下の横
                case FieldCatalog.WaterClean: if (!Spot.OnTable) _home = Spot.P(FieldStage.TableX(Spot, _size) * 0.55f, 0f, FieldStage.TableD * 0.5f + 0.24f); break;
                case FieldCatalog.SoundBlock: _home = Spot.At + new Vector3(0.62f + 0.5f * Mathf.Min(_size.x, _size.z), 0f, 0.05f); _focus = new Vector3(Spot.At.x, 1.2f, Spot.At.z); break;
                case FieldCatalog.SlipLean: _home = LeanPart() != null ? Spot.P(0f, LayoutFixer.Half(LeanPart()).z > 0.15f ? 0.022f : 0f, Lean0) : Spot.P(0f, 0f, 0.2f); break;
                case FieldCatalog.AwayCare: _home = Spot.P(0.2f, 0f, front + 0.85f); break;
                case FieldCatalog.BodyMove: _home = Vector3.zero; break;
                case FieldCatalog.PlaySound: if (Spec(p => p.Type == "swing_seat") != null) _home = Spot.P(0.85f, 0f, 0.75f); break;
            }
            _pos = _home; _yaw = _sc == FieldCatalog.BodyMove ? 60f : YawTo(_home, _focus);
            if (_sc == FieldCatalog.WaterSurface) _yaw = 180f;
            PlaceLoose(0f);
        }

        float WearYaw => _sc == FieldCatalog.BodyMove ? 60f : 155f;

        /// <summary>背中の発明（体の動きを助ける枠など）：向きを人にそろえ、肩当てを肩の少し上に合わせる。</summary>
        void FitBack(Transform v)
        {
            var root = _h.transform;
            v.rotation = root.rotation;
            var pad = Spec(p => p.Type == "shoulder_pad") ?? Spec(p => p.Type == "strap");
            var arm = _h.Bone(HumanBodyBones.LeftUpperArm);
            float y = v.position.y - root.position.y;
            var pt = PartT(pad);
            if (pt != null && arm != null && pad.Type == "shoulder_pad") y += arm.position.y + 0.085f - WB(pt).center.y;
            v.position = root.position + Vector3.up * y - root.forward * 0.165f;
        }

        PartSpec FacePart() => Spec(p => p.Type == "earmuff" || p.Type == "goggles" || p.Type == "face_mask");

        /// <summary>頭に付ける発明：向きを人の顔にそろえる。耳当ては耳に、ゴーグルは目に、マスクは口に合わせる。</summary>
        void FitHead(Transform v)
        {
            var root = _h.transform;
            v.rotation = root.rotation;
            var spec = FacePart(); var t = PartT(spec);
            if (t == null) return;
            var b = WB(t); var eye = _h.Eye - Rgt * Vector3.Dot(_h.Eye - root.position, Rgt);      // 目は顔の真ん中で
            var to = spec.Type == "earmuff" ? eye - Fwd * 0.105f + Vector3.up * (0.27f * b.size.y - 0.055f)
                : spec.Type == "goggles" ? eye + Fwd * 0.012f : eye - Vector3.up * 0.072f + Fwd * 0.012f;
            v.position += to - b.center;
            // 耳当ては、頭にはめると左右に開く（髪の外側に出る）。外したら元の幅に戻す
            if (spec.Type == "earmuff" && b.size.y > 0.1f) { _worn = t; _wornScale = t.localScale; t.localScale = Vector3.Scale(_wornScale, new Vector3(1.16f, 1f, 1f)); }
        }
        Transform _worn; Vector3 _wornScale;

        GameObject ThingGo(PrimitiveType type, string name, Vector3 size, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_props, false);
            go.transform.localScale = size;
            if (m != null) go.GetComponent<Renderer>().sharedMaterial = m;
            LabProps.Dress(go, _assets);
            _made.Add(go);
            return go;
        }
        Transform Thing(PrimitiveType type, string name, Vector3 size, Material m) => ThingGo(type, name, size, m).transform;

        // ---------------- 手つきの道具 ----------------

        static float E(float a, float b, float t) => FieldStage.Ease(a, b, t);
        static float Pu(float t, float a, float b, float c, float d) => FieldStage.Pulse(t, a, b, c, d);
        Vector3 Fwd => _h.transform.forward;
        Vector3 Rgt => _h.transform.right;
        float FloorY => _h.transform.position.y;

        /// <summary>手のひらを下に向けて、上から触れる・押す。</summary>
        HandGoal Down(float w, Vector3 at, Grip g, bool tip = false) => new HandGoal { W = w, Pos = at, Dir = Fwd, Palm = Vector3.down, Grip = g, Tip = tip };

        /// <summary>前の面を指で押す・さす。</summary>
        HandGoal Ahead1(float w, Vector3 at, Vector3 dir) => new HandGoal { W = w, Pos = at, Dir = dir, Palm = Vector3.ProjectOnPlane(Vector3.down, dir).normalized, Grip = Grip.Point, Tip = true };

        static HandGoal Take(float w, Vector3 at, Grip g = Grip.Hold) => new HandGoal { W = w, Pos = at, Grip = g };

        /// <summary>手を伸ばす高さに合わせて、しゃがむ・腰を曲げる。</summary>
        void Stoop(Vector3 target, float w)
        {
            float h = target.y - FloorY, c = Mathf.Clamp01((0.86f - h) / 0.75f) * 0.8f * w;
            if (c > 0.02f) { D.Body = LabHuman.Body.Crouch; D.Crouch = Mathf.Max(D.Crouch, c); D.Bend = Mathf.Max(D.Bend, 0.35f * c); }
            // 遠い所へは、腰から前へ
            var d = target - _h.transform.position; d.y = 0f;
            D.Bend = Mathf.Max(D.Bend, Mathf.Clamp01((d.magnitude - 0.42f) / 0.5f) * 0.5f * w);
        }

        void See(Vector3 world, float w = 1f) { D.Look = world; D.LookW = Mathf.Max(D.LookW, w); }

        /// <summary>歩いて target（実験場の座標）へ。着いたら true。</summary>
        bool Go(Vector3 target, float dt, float speed, ref Vector3 want, ref float wantYaw, ref float moving)
        {
            var d = target - _pos; d.y = 0f;
            if (d.magnitude <= 0.03f) { want = target; return true; }
            want = _pos + d.normalized * Mathf.Min(d.magnitude, speed * dt); wantYaw = YawTo(_pos, target); moving = 1f;
            return false;
        }

        Transform Kid(string type, string child)
        {
            var t = PartT(Spec(p => p.Type == type));
            if (t == null) return null;
            return child != null ? FindChild(t, child) ?? t : t;
        }

        Transform Prop(string name, int skip = 0)
        {
            foreach (Transform c in _props) if (c.name == name && skip-- == 0) return c;
            return null;
        }

        PartSpec LeanPart() => Spec(p => p.Type == "handrail") ?? Spec(p => p.Type == "fence") ?? Spec(p => p.Type == "safety_belt");
        float Lean0 { get { var p = LeanPart(); return p == null ? 0.5f : p.Position.z + Mathf.Min(LayoutFixer.Half(p).z, 0.08f) + 0.17f; } }        // 台つきの手すりは、台の上に立って近くで握る

        // ---------------- 身に付ける ----------------

        void FieldWear(float t, ref Vector3 want, ref float wantYaw, ref float moving)
        {
            wantYaw = WearYaw;
            switch (_sc)
            {
                case FieldCatalog.BodyMove: LiftBox(t); break;
                case FieldCatalog.SlipLean:
                    WalkBackAndForth(t); want = _walkTarget + Vector3.up * _standOn; wantYaw = _walkYaw; moving = _walkMoving; Slip(t);
                    break;
                case FieldCatalog.ReadText: ReadBook(t); break;
                case FieldCatalog.SoundBlock:
                    // 耳当てを両手で押さえて合わせ、そのまま静かに立つ。まだうるさければ、もう一度押さえる
                    float w = Pu(t, 0.2f, 0.8f, 2.2f, 2.8f) + (Mt("insideDb", 60f) > 75f ? Pu(t, 4.2f, 4.8f, 8.6f, 9.2f) : 0f);
                    Ears(w, 0.075f);
                    See(Wd(new Vector3(-1.65f, 1.02f, 0.1f)), Pu(t, 2.6f, 3.2f, 4.4f, 5.0f) * 0.8f);
                    break;
                case FieldCatalog.PutTake:
                    // 腰の袋・ポーチから物を取り出して見る
                    var at = DeviceBounds.center + Vector3.up * DeviceBounds.extents.y;
                    float k = Pu(t, 1.2f, 1.8f, 7.6f, 8.2f), up = Pu(t, 2.8f, 3.6f, 6.4f, 7.2f);
                    D.R = Take(k, Vector3.Lerp(at, Chest(0.02f), up), Grip.Pinch); See(D.R.Pos, k);
                    break;
                case FieldCatalog.RepeatMotion:
                    // 身に付けた発明をくり返し動かす：腕の曲げ伸ばし
                    float s = 0.5f - 0.5f * Mathf.Cos(t * 2.4f);
                    var sh = _h.transform.position + Vector3.up * 1.02f + Fwd * 0.32f;
                    D.L = Take(1f, sh - Rgt * 0.2f + Vector3.up * (0.32f * s), Grip.Fist); D.R = Take(1f, sh + Rgt * 0.2f + Vector3.up * (0.32f * (1f - s)), Grip.Fist);
                    break;
                default:
                    if (_mount == "wrist") WristGlance(t, 3.5f);
                    See(Wd(Spot.Table ? Spot.P(0f, FieldStage.TableTop + 0.1f, 0f) : _focus), Spot.Table ? 0.8f : 0f);
                    break;
            }
        }

        Vector3 Chest(float right) => _h.transform.position + Vector3.up * 1.18f + Fwd * 0.36f + Rgt * right;

        void Ears(float w, float out0)
        {
            if (w <= 0f) return;
            var r = _h.Ear + Rgt * out0; var l = r - Rgt * (0.17f + 2f * out0);
            D.R = new HandGoal { W = w, Pos = r, Dir = Vector3.up, Palm = -Rgt, Grip = Grip.Flat };
            D.L = new HandGoal { W = w, Pos = l, Dir = Vector3.up, Palm = Rgt, Grip = Grip.Flat };
        }

        /// <summary>すべりにくさが足りないときは、歩く途中で足を取られて腕を広げる。</summary>
        void Slip(float t)
        {
            if (Mt("slipMargin", 2f) >= 1f) return;
            float k = Pu(Mathf.Repeat(t, 3.9f), 1.0f, 1.2f, 1.7f, 2.3f);
            D.ArmsOut = k; D.Lean = -0.8f * k; if (k > 0.02f) { D.Body = LabHuman.Body.Crouch; D.Crouch = 0.25f * k; }
        }

        // ---- 体を動かす：かがんで箱を持ち上げ、下ろす ----
        void LiftBox(float t)
        {
            float u = Mathf.Repeat(Mathf.Max(0f, t), 5.6f);
            float down = Pu(u, 0.3f, 1.3f, 1.7f, 2.9f) + Pu(u, 3.7f, 4.7f, 4.9f, 5.55f);     // かがむ深さ
            float up = Pu(u, 1.7f, 2.9f, 3.7f, 4.7f);                                          // 箱の高さ
            float hand = Pu(u, 0.7f, 1.35f, 4.8f, 5.3f);
            D.Body = down > 0.01f ? LabHuman.Body.Crouch : D.Body; D.Crouch = 0.5f * down; D.Bend = 0.95f * down; D.Lean = 0.3f * down;
            _lift = up;
            if (_box == null) { D.R = Down(hand, Knee(0.12f), Grip.Flat); D.L = Down(hand, Knee(-0.12f), Grip.Flat); return; }
            var c = BoxAt(up);
            float half = _boxSize * 0.5f;
            D.R = new HandGoal { W = hand, Pos = c + Rgt * (half + 0.005f), Dir = (Fwd - Vector3.up * 0.7f).normalized, Palm = -Rgt, Grip = Grip.Flat };
            D.L = new HandGoal { W = hand, Pos = c - Rgt * (half + 0.005f), Dir = (Fwd - Vector3.up * 0.7f).normalized, Palm = Rgt, Grip = Grip.Flat };
            See(c, 0.8f * Mathf.Max(down, hand));
        }
        float _lift;

        Vector3 Knee(float right) => _h.transform.position + Vector3.up * 0.42f + Fwd * 0.34f + Rgt * right;

        /// <summary>箱の真ん中：床に置いた所（足の前）と、体の前で持った所のあいだ。</summary>
        Vector3 BoxAt(float up)
        {
            float half = _boxSize * 0.5f;
            var floor = _h.transform.position - Vector3.up * _standOn + Fwd * (0.2f + half) + Vector3.up * half;
            var hold = _h.transform.position - Vector3.up * _standOn + Fwd * (0.17f + half) + Vector3.up * 0.98f;
            // 持ち上げる途中は、体の前を回るように少し前へ
            return Vector3.Lerp(floor, hold, up) + Fwd * (0.09f * Mathf.Sin(up * Mathf.PI));
        }

        // ---- 本を持って読む（めがね・手に持つ虫めがね） ----
        Vector3 BookPos => _h.Eye - Vector3.up * 0.34f + Fwd * 0.3f;

        void ReadBook(float t)
        {
            float near = Mathf.Clamp01(1f - Mt("readRatio", 1f));               // 読みにくければ、顔を近づける
            var c = BookPos; var tilt = Quaternion.AngleAxis(-38f, Rgt);
            var ahead = tilt * Fwd; var palm = tilt * Vector3.up;
            D.L = new HandGoal { W = 1f, Pos = c - Rgt * 0.15f - palm * 0.022f, Dir = (ahead + Rgt * 0.5f).normalized, Palm = palm, Grip = Grip.Hold };
            if (_role != Role.Hold) D.R = new HandGoal { W = 1f, Pos = c + Rgt * 0.15f - palm * 0.022f, Dir = (ahead - Rgt * 0.5f).normalized, Palm = palm, Grip = Grip.Hold };
            D.Lean = 0.25f + 0.5f * near;
            float line = Mathf.Repeat(t, 1.8f) / 1.8f;
            See(c + Rgt * Mathf.Lerp(-0.12f, 0.12f, line) + ahead * (0.06f - 0.03f * (Mathf.FloorToInt(t / 1.8f) % 4)));
        }

        // ---------------- 手に持つ ----------------

        void FieldHold(float t)
        {
            _gripAt = null;
            switch (_sc)
            {
                case FieldCatalog.SlipLean: WalkBackAndForth(t); _holdWalk = true; Slip(t); break;
                case FieldCatalog.ReadText:
                    ReadBook(t);
                    _gripAt = Vector3.Lerp(_h.Eye, BookPos, 0.62f) + Rgt * (0.03f * Mathf.Sin(t * 1.7f));
                    break;
                case FieldCatalog.WaterClean:
                    // きれいな水のびんの上に持つ
                    var jar = Wd(Spot.P(-0.42f, 0f, 0.04f));
                    _gripAt = jar + Vector3.up * (FieldStage.TableTop + 0.36f + _size.y * 0.5f); See(jar + Vector3.up * (FieldStage.TableTop + 0.15f), 0.9f); D.Bend = 0.12f;
                    break;
                case FieldCatalog.RepeatMotion:
                    var knob = Kid("crank", "GRIP");
                    if (knob != null) { D.L = Take(E(0f, 0.5f, t), WB(knob).center, Grip.Fist); See(WB(knob).center, 0.8f); }
                    break;
                case FieldCatalog.PlaySound:
                    // 左手で、鳴らす所を拍に合わせてはじく・押す
                    var tone = PartT(_dna.FindPart(_dna.FindBehavior("play_tone")?.TargetPart ?? _dna.FindBehavior("play_control")?.TargetPart ?? ""));
                    if (tone == null) break;
                    float f = Mathf.Repeat(t / FieldStage.BeatSec(_plan), 1f), hit = Pu(f, 0f, 0.12f, 0.4f, 0.7f);
                    var b = WB(tone); var n = -Fwd;
                    D.L = Ahead1(E(0.1f, 0.6f, t), b.center + n * (Mathf.Abs(Vector3.Dot(b.extents, Abs(n))) + 0.03f * (1f - hit)) , Fwd); See(b.center, 0.9f);
                    break;
                case FieldCatalog.PutTake:
                    var top = DeviceBounds; float k = Pu(t, 1.2f, 1.8f, 7.6f, 8.2f), up = Pu(t, 2.8f, 3.6f, 6.4f, 7.2f);
                    var inside = top.center + Vector3.up * top.extents.y;
                    D.L = Take(k, Vector3.Lerp(inside, inside + Vector3.up * 0.14f - Rgt * 0.14f, up), Grip.Pinch); See(D.L.Pos, 0.9f);
                    break;
                default:
                    See(DeviceBounds.center, 0.7f);
                    break;
            }
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        Vector3 FieldGrip(Vector3 usual) => _gripAt ?? usual;

        // ---------------- 置く・浮かべる・降ろす ----------------

        void TickField(float t, float dt, ref Vector3 want, ref float wantYaw, ref float moving)
        {
            want = _sc == FieldCatalog.AwayCare ? _pos : _home;
            wantYaw = _sc == FieldCatalog.BodyMove ? 60f : _sc == FieldCatalog.WaterSurface ? 180f : YawTo(_home, _focus);
            if (_hasPress && t < 0f) { DoPress(t + PreRoll, left: false); if (!_pressByPhone) Stoop(PressW, D.R.W); return; }
            var dev = DeviceBounds; var c = dev.center;
            switch (_sc)
            {
                case FieldCatalog.RepeatMotion: FieldRepeat(t, dt, c); break;
                case FieldCatalog.BodyMove: LiftBox(t); break;
                case FieldCatalog.WaterSurface:
                    // 動く発明は、スマホで操作しながら目で追う。浮くだけの発明は、縁に手をかけてのぞく
                    if (Has("propel_water")) { D.PhoneW = E(0f, 0.7f, t); D.Lean = 0.15f; }
                    else
                    {
                        float w = E(0.2f, 0.9f, t); float edge = FieldStage.BasinZ + FieldStage.BasinD * 0.5f - 0.02f;
                        D.Bend = 0.32f * w;
                        D.R = Down(w, Wd(new Vector3(_home.x - 0.2f, FieldStage.BasinH + 0.025f, edge)), Grip.Flat); D.L = Down(w, Wd(new Vector3(_home.x + 0.2f, FieldStage.BasinH + 0.025f, edge)), Grip.Flat);
                        Stoop(D.R.Pos, 0.6f * w);
                    }
                    See(c, 0.95f);
                    break;
                case FieldCatalog.WaterClean:
                {
                    // 始めに流し口に手をやり、きれいになっていく水をのぞき、終わりにびんを指さす
                    var tap = Kid("faucet_adapter", null) ?? PartT(Spec(p => p.Type == "water_filter"));
                    var jar = Wd(Spot.P(FieldStage.TableX(Spot, _size) - (Spot.OnTable ? 0.42f : 0.24f), FieldStage.TableTop + 0.14f, 0.04f));
                    float w0 = Pu(t, 0.1f, 0.6f, 1.2f, 1.8f), w1 = Pu(t, 7.2f, 7.9f, 9.6f, 10.2f);
                    if (w0 > 0f && tap != null) { var b = WB(tap); D.R = Take(w0, Toward(b, 0.02f), Grip.Pinch); See(b.center, w0); Stoop(b.center, w0); }
                    D.Bend = Mathf.Max(D.Bend, 0.3f * Pu(t, 2.4f, 3.2f, 6.4f, 7.2f)); D.Lean = 0.3f * Pu(t, 2.4f, 3.2f, 6.4f, 7.2f);
                    if (w1 > 0f) { var dir = FlatDir(jar - _h.transform.position); D.R = Ahead1(w1, jar - dir * 0.17f, dir); }
                    See(jar, 0.9f);
                    break;
                }
                case FieldCatalog.AirDescent:
                {
                    bool falls = _run.Result.Metric("landingSpeedMps") != null;
                    float shade = falls ? Mathf.Clamp01((c.y - FloorY - 1.4f) / 0.5f) : 0f;
                    if (shade > 0f) D.R = new HandGoal { W = shade * E(-0.2f, 0.4f, t), Pos = _h.Eye + Vector3.up * 0.055f + Fwd * 0.07f + Rgt * 0.05f, Dir = (-Rgt + Fwd * 0.25f).normalized, Palm = Vector3.down, Grip = Grip.Flat };
                    // 着いたら、かがんで荷物を確かめる
                    if (falls && c.y - FloorY < 1.0f) { float w = 0.5f; D.Bend = w * 0.5f; D.Lean = w * 0.4f; }
                    See(c, 1f);
                    break;
                }
                case FieldCatalog.WindSite:
                {
                    // 風に手をかざして確かめ、羽根（風よけの後ろ）を見る
                    var rotor = PartT(Spec(p => p.Type == "wind_turbine" || p.Type == "water_wheel" || p.Type == "windshield"));
                    float w = Pu(t, 1.0f, 1.7f, 4.6f, 5.3f);
                    D.R = new HandGoal { W = w, Pos = _h.transform.position + Vector3.up * 1.36f + WDir(Vector3.left) * 0.3f + Fwd * 0.3f, Dir = Vector3.up, Palm = WDir(Vector3.left), Grip = Grip.Flat };
                    See(rotor != null ? WB(rotor).center : c, 0.9f);
                    break;
                }
                case FieldCatalog.CookFood: FieldCook(t, c); break;
                case FieldCatalog.ReadText: FieldRead(t); break;
                case FieldCatalog.ElectricCheck: FieldElectric(t, c); break;
                case FieldCatalog.PutTake: FieldTake(t, c); break;
                case FieldCatalog.SlipLean: FieldLean(t, c, ref want, ref wantYaw, ref moving); break;
                case FieldCatalog.SoundBlock:
                    if (Mt("insideDb", 60f) > 75f) Ears(E(0.4f, 1.0f, t), 0.012f);
                    else { float w = Pu(t, 0.6f, 1.2f, 7.5f, 8.1f); D.R = new HandGoal { W = w, Pos = _h.Ear + Rgt * 0.035f, Dir = Vector3.up, Palm = -Rgt, Grip = Grip.Flat }; }
                    See(Wd(_focus), 0.7f);
                    break;
                case FieldCatalog.WashDry: FieldWash(t, c); break;
                case FieldCatalog.AwayCare: FieldAway(t, dt, c, ref want, ref wantYaw, ref moving); break;
                case FieldCatalog.PlaySound: FieldPlay(t, c); break;
                default: See(c, 0.9f); break;
            }
        }

        /// <summary>物の外形のうち、人に近い側の面の点。</summary>
        Vector3 Toward(Bounds b, float gap)
        {
            var n = _h.transform.position - b.center; n.y = 0f; n = n.sqrMagnitude > 1e-6f ? n.normalized : -Fwd;
            return b.center + n * (Mathf.Min(b.extents.x, b.extents.z) + gap);
        }

        /// <summary>開け閉めする部品の、手をかける点（部品の前の端）。</summary>
        Vector3 MoverGrip(Transform t, PartSpec p)
        {
            bool round = p.ShapeOrDefault == "cylinder";
            Vector3 at = p.Type == "shutter" ? new Vector3(0f, -0.5f, 0.5f) : p.Type == "sliding_door" ? new Vector3(-0.36f, 0f, 0.5f) : new Vector3(0f, round ? 0f : -0.2f, 0.5f);
            return t.TransformPoint(at) + t.forward * 0.012f;
        }

        void FieldRepeat(float t, float dt, Vector3 c)
        {
            var knob = Kid("crank", "GRIP") ?? Kid("mainspring", null);
            var mv = LabMotion.FieldMover(_dna); var mt = PartT(mv);
            float turn = mt != null ? Pu(t, 0f, 0.35f, FieldStage.WindUpSec - 0.25f, FieldStage.WindUpSec + 0.2f) : E(0f, 0.35f, t);
            See(c, 0.9f);
            if (knob != null && turn > 0f) { var k = WB(knob).center; D.R = Take(turn, k, Grip.Fist); See(k); Stoop(k, turn); if (turn > 0.9f) Moment = "crank"; }
            if (mt == null) return;
            // 開ける間だけ端に手をかけ、放して閉まるのを見る
            FieldStage.RepeatOpen(t + 0.22f, _dna.GetParameter("soft_stop", "closeSec", 0f), Has("soft_stop"), out bool opening);
            _openW = Mathf.MoveTowards(_openW, opening ? 1f : 0f, dt * 4.5f);
            if (_openW > 0f) { var g = MoverGrip(mt, mv); D.L = new HandGoal { W = Mathf.SmoothStep(0f, 1f, _openW), Pos = g, Dir = (Fwd + Vector3.up * 0.25f).normalized, Palm = Vector3.up, Grip = Grip.Hold }; See(g); Stoop(g, _openW); }
            else Stoop(c, 0.45f);
        }

        void FieldCook(float t, Vector3 c)
        {
            var dial = PartT(Spec(p => p.Type == "thermostat") ?? Spec(p => p.Type == "potentiometer"));
            var pot = PartT(Spec(p => p.Type == "pot")); var pb = pot != null ? WB(pot) : DeviceBounds;
            See(pb.center + Vector3.up * pb.extents.y, 0.95f);
            Stoop(pb.center + Vector3.up * 0.15f, 0.8f);
            if (dial != null) { float w = Pu(t, 0.05f, 0.5f, 1.3f, 1.8f); var b = WB(dial); D.R = Take(w, Toward(b, 0.01f), Grip.Pinch); See(b.center, w); Stoop(b.center, w); }
            // のぞき込み、手をかざして温かさを確かめる
            float look = Pu(t, 2.4f, 3.2f, 8.4f, 9.2f);
            D.Bend = Mathf.Max(D.Bend, 0.24f * look); D.Lean = 0.35f * look;
            float feel = Pu(t, 4.2f, 4.9f, 7.0f, 7.7f);
            if (feel > 0f) D.L = Down(feel, pb.center + Vector3.up * (pb.extents.y + 0.24f) - Rgt * 0.06f + Fwd * -0.05f, Grip.Flat);
        }

        void FieldRead(float t)
        {
            float z = LabMotion.BookZ(_dna, _size), y = Spot.BaseY + 0.036f;
            float u = Mathf.Repeat(t, 1.9f) / 1.9f; int line = Mathf.FloorToInt(t / 1.9f) % 4;
            // 人から見て左から右へ（舞台の +x から −x へ）、上の行から
            var at = Wd(Spot.P(Mathf.Lerp(0.125f, -0.125f, Mathf.Clamp01(u * 1.15f)), y, z - 0.055f + 0.03f * line));
            float near = Mathf.Clamp01(1.2f - Mt("readRatio", 1f));
            Stoop(at, 1f);
            D.Bend = Mathf.Max(D.Bend, 0.34f + 0.12f * near); D.Lean = 0.5f + 0.3f * near;
            D.R = Down(E(0f, 0.7f, t), at + Vector3.up * (0.03f * Mathf.InverseLerp(0.87f, 1f, u)), Grip.Point, true);
            D.L = Down(E(0f, 0.7f, t), Wd(Spot.P(0.2f, y - 0.01f, z + 0.06f)), Grip.Flat);
            See(at);
        }

        void FieldElectric(float t, Vector3 c)
        {
            var meter = Prop("Ammeter"); var stop = PartT(Spec(p => p.Type == "emergency_stop"));
            var m = meter != null ? meter.position : c;
            Stoop(c, 0.8f);
            D.Bend = Mathf.Max(D.Bend, 0.12f);
            See(t < 1.2f || t > 7.6f ? c : m, 0.95f);
            if (stop != null && _run.Result.Metric("emergencyStopSec") != null)
            {
                // 非常停止を、上から手のひらで押す
                float w = Pu(t, FieldStage.StopAt - 1.6f, FieldStage.StopAt - 0.8f, FieldStage.StopAt + 0.9f, FieldStage.StopAt + 1.5f);
                var b = WB(FindChild(stop, "HEAD") ?? stop); float push = E(FieldStage.StopAt - 0.25f, FieldStage.StopAt, t);
                if (w > 0f) { D.R = Down(w, b.center + Vector3.up * (b.extents.y + 0.018f + 0.07f * (1f - push)), Grip.Flat); See(b.center, w); Stoop(b.center, w); }
                return;
            }
            float p = Pu(t, 2.4f, 3.0f, 4.8f, 5.4f);
            if (p > 0f && meter != null && Vector3.ProjectOnPlane(m - _h.transform.position, Vector3.up).magnitude < 0.8f) { var dir = (m - _h.transform.position - Vector3.up * 1.0f); dir.y = 0f; D.R = Ahead1(p, m - dir.normalized * 0.1f, dir.normalized); }
        }

        PartSpec Store() => Spec(p => p.Type == "pill_case") ?? Spec(p => p.Type == "drawer") ?? Spec(p => p.Type == "basket") ?? Spec(p => p.Type == "container") ?? Spec(p => p.Type == "pouch")
            ?? Spec(p => p.Type == "trash_bin") ?? Spec(p => p.Type == "divider") ?? Spec(p => p.Type == "body");

        Vector3 StoreTop() { var s = PartT(Store()); var b = s != null ? WB(s) : DeviceBounds; return b.center + Vector3.up * (b.extents.y + 0.3f * _itemSize); }

        void FieldTake(float t, Vector3 c)
        {
            var mv = LabMotion.FieldMover(_dna); var mt = PartT(mv); var lk = PartT(Spec(p => p.Type == "code_lock"));
            See(c, 0.9f); Stoop(c, 0.7f);
            var inside = StoreTop();
            // 鍵：始めに番号を 4 回押す
            float tap = lk != null ? Pu(t, -0.3f, 0.12f, 0.95f, 1.25f) : 0f;
            if (lk != null && tap > 0f)
            {
                var b = WB(lk); int n = Mathf.Clamp(Mathf.FloorToInt(t / 0.24f), 0, 3); float push = Mathf.Abs(Mathf.Sin(Mathf.PI * Mathf.Repeat(t / 0.24f, 1f)));
                var front = lk.TransformPoint(new Vector3(((n % 2) - 0.5f) * 0.3f, 0.1f - 0.12f * (n / 2), 0.5f));
                D.R = Ahead1(tap, front + lk.forward * (0.004f + 0.018f * (1f - push)), -lk.forward); See(b.center, tap); Stoop(b.center, tap);
            }
            if (mt != null)
            {
                float w = Pu(t, 0.55f, 0.98f, 1.75f, 2.1f) + Pu(t, 3.6f, 3.98f, 4.75f, 5.1f) + Pu(t, 5.35f, 5.78f, 6.55f, 6.9f) + Pu(t, 8.0f, 8.38f, 9.15f, 9.5f);
                var g = MoverGrip(mt, mv);
                if (w > 0f) { D.L = new HandGoal { W = Mathf.Clamp01(w), Pos = g, Dir = (Fwd + Rgt * 0.3f).normalized, Palm = Vector3.up, Grip = Grip.Hold }; See(g, w); Stoop(g, Mathf.Clamp01(w)); }
            }
            // 右手：中から 1 つ取り出し、目の前で見て、戻す
            float hold = Pu(t, 1.9f, 2.45f, 7.7f, 8.2f);
            if (hold <= 0f || tap > 0.2f) return;
            float away = Pu(t, 2.75f, 3.4f, 6.75f, 7.4f);
            var at = Vector3.Lerp(inside + Vector3.up * 0.03f, Chest(0.06f), away);
            D.R = new HandGoal { W = hold, Pos = at, Dir = Vector3.Slerp((Fwd + Vector3.down * 0.6f).normalized, (Fwd + Vector3.up * 0.4f).normalized, away), Palm = Vector3.Slerp(Vector3.down, -Rgt, away * 0.8f), Grip = Grip.Pinch };
            See(at, hold); Stoop(inside, hold * (1f - away));
            if (away > 0.9f) Moment = "take";
        }

        void FieldLean(float t, Vector3 c, ref Vector3 want, ref float wantYaw, ref float moving)
        {
            var lean = LeanPart(); var lt = PartT(lean);
            if (lt == null)
            {
                // 敷く物：上を行き来する
                float u = Mathf.Repeat(Mathf.Max(0f, t), 6.4f); float k = u < 3.2f ? Mathf.Clamp01(u / 2.6f) : 1f - Mathf.Clamp01((u - 3.2f) / 2.6f); bool turn = (u > 2.6f && u < 3.2f) || u > 5.8f;
                float dir = u < 2.6f || u > 5.8f ? 1f : -1f, half = _size.x * 0.5f + 0.75f;
                want = Spot.P(Mathf.Lerp(-half, half, k), 0f, 0f) + Vector3.up * Mathf.Min(_size.y, 0.03f); moving = turn ? 0f : 1f;
                wantYaw = Spot.Yaw + 90f * (turn ? -dir : dir); if (u > 5.8f) wantYaw = Spot.Yaw + 90f; if (u > 2.6f && u < 3.2f) wantYaw = Spot.Yaw - 90f;
                Slip(t);
                return;
            }
            // 手すり：両手でつかみ、くり返し体重をかける
            var b = WB(lt); float top = b.max.y;
            var line = Spot.Side; float w = E(0f, 0.7f, t), push = 0.5f - 0.5f * Mathf.Cos(Mathf.Max(0f, t - 0.8f) * 1.6f);
            float span = Mathf.Min(0.2f, LayoutFixer.Half(lean).x * 0.6f);
            float weak = Mt("leanMargin", 2f) < 1f ? 0.02f * Mathf.Sin(t * 17f) * push : 0f;       // 支えきれないとき：揺れる
            // つかむ所は、いちばん上の棒（取っ手の部品が上にあれば、その上）
            var hold = Wd(new Vector3(0f, 0f, 0f)); hold = new Vector3(b.center.x, top + 0.018f, b.center.z);
            foreach (var p in _dna.Parts) if (p.Type == "cushion" || p.Type == "grip" || p.Type == "handle") { var pt = PartT(p); if (pt != null && WB(pt).max.y > top - 0.05f) { var pb = WB(pt); hold = new Vector3(pb.center.x, pb.max.y + 0.016f, pb.center.z); } }
            var side = WDir(line);
            D.R = Down(w, hold - side * span + side * weak, Grip.Hold); D.L = Down(w, hold + side * span + side * weak, Grip.Hold);
            D.Bend = (0.2f + 0.24f * push) * w; D.Lean = 0.2f * push;
            if (Mt("slipMargin", 2f) < 1f) { float k = Pu(Mathf.Repeat(t, 4f), 2.0f, 2.2f, 2.8f, 3.3f); D.Body = LabHuman.Body.Crouch; D.Crouch = 0.35f * k; }
            See(hold + Fwd * 0.6f, 0.4f);
            _ = c;
        }

        void FieldWash(float t, Vector3 c)
        {
            See(c, 0.85f);
            bool wash = Has("wash");
            var drum = PartT(Spec(p => p.Type == "rotary_drum" || p.Type == "wringer" || p.Type == "sponge")); var crank = Kid("wringer", "CRANK") ?? Kid("crank", "GRIP");
            if (drum != null) { See(WB(drum).center, 0.9f); float look = Pu(t, 0.4f, 1.0f, 2.4f, 3.0f); Stoop(WB(drum).center, 0.75f * look); }
            if (crank != null && wash) { float w = Pu(t, 0.1f, 0.6f, 2.4f, 2.9f); D.R = Take(w, WB(crank).center, Grip.Fist); Stoop(WB(crank).center, w); }
            // 服を順に干す：両手で上の端を持ち、つるす所へ
            for (int i = 0; i < 4; i++)
            {
                var s = Prop("ShirtPivot", i);
                if (s == null) break;
                float at = FieldStage.ShirtAt(i, wash), w = Pu(t, at - 0.75f, at - 0.1f, at + 0.3f, at + 0.8f);
                if (w <= 0f) continue;
                var side = s.right * 0.09f; var p = s.position + Vector3.up * 0.01f - Fwd * 0.015f;
                D.R = Take(w, p + (Vector3.Dot(side, Rgt) >= 0f ? side : -side), Grip.Pinch); D.L = Take(w, p - (Vector3.Dot(side, Rgt) >= 0f ? side : -side), Grip.Pinch);
                See(p, 1f); Stoop(p, w); Moment = "hang";
            }
        }

        void FieldAway(float t, float dt, Vector3 c, ref Vector3 want, ref float wantYaw, ref float moving)
        {
            var away = new Vector3(2.5f, 0f, 2.3f);
            if (t < FieldStage.LeaveAt)
            {
                // 出かける前：発明に声をかけるように手を振る
                want = _home; wantYaw = YawTo(_home, _focus);
                float w = Pu(t, 0f, 0.35f, 0.9f, 1.2f);
                D.R = new HandGoal { W = w, Pos = _h.transform.position + Vector3.up * 1.42f + Fwd * 0.28f + Rgt * (0.24f + 0.05f * Mathf.Sin(t * 12f)), Dir = Vector3.up, Palm = Fwd, Grip = Grip.Flat };
                See(c, 0.8f);
                return;
            }
            if (t < FieldStage.BackAt)
            {
                D.Bag = true;
                if (Go(away, dt, 1.25f, ref want, ref wantYaw, ref moving)) wantYaw = 50f;     // 奥で背を向けて立つ（留守）
                return;
            }
            if (!Go(_home, dt, 1.7f, ref want, ref wantYaw, ref moving)) { D.Bag = true; See(c, 0.5f); return; }
            // 戻ったら、かがんで猫をなでる・葉にさわる
            wantYaw = YawTo(_home, _focus);
            var pet = Prop("Cat"); var plant = Prop("PlantPot");
            var target = pet != null ? pet.TransformPoint(new Vector3(0f, 0.42f, 0f)) : plant != null ? plant.position + Vector3.up * (0.7f * plant.lossyScale.y) : c;
            _backT = _backT < 0f ? t : _backT;
            float k = E(_backT, _backT + 0.7f, t);
            Stoop(target, k); D.Bend = Mathf.Max(D.Bend, 0.25f * k);
            D.R = Down(k, target + Vector3.up * 0.015f + Fwd * (0.02f * Mathf.Sin(t * 5f)), Grip.Flat);
            See(target);
        }
        float _backT = -1f;

        void FieldPlay(float t, Vector3 c)
        {
            float beatSec = FieldStage.BeatSec(_plan), u = t / beatSec; int beat = Mathf.FloorToInt(u); float f = u - beat;
            bool on = t > 0.6f && t < _run.Duration - 0.4f;
            float w = Pu(t, 0.05f, 0.6f, _run.Duration - 0.5f, _run.Duration), hit = on ? Pu(f, 0f, 0.12f, 0.5f, 0.75f) : 0f;
            See(c, 0.95f);
            if (Spec(p => p.Type == "swing_seat") != null) return;                    // ぶらんこは、揺れるのを見守る
            Stoop(c, 0.8f);
            var ts = _dna.FindPart(_dna.FindBehavior("play_tone")?.TargetPart ?? ""); var tone = PartT(ts);
            var stick = PartT(Spec(p => p.Type == "joystick")); var ball = Spec(p => p.Type == "ball");
            if (tone != null)
            {
                var b = WB(tone);
                if (ts.Type == "keyboard_keys")
                {
                    // 右手の人さし指で、次の鍵へ移りながら押す
                    float go = E(0.75f, 1f, f);
                    var at = Vector3.Lerp(KeyTop(tone, FieldStage.Note(beat)), KeyTop(tone, FieldStage.Note(beat + 1)), go);
                    D.R = Down(w, at + Vector3.up * (0.003f + 0.022f * (1f - hit)), Grip.Point, true); See(at); Stoop(at, w);
                    if (hit > 0.9f) Moment = "key";
                }
                else if (ts.Type == "drum_skin")
                {
                    bool left = beat % 2 != 0; float r = 0.45f * Mathf.Min(b.extents.x, b.extents.z);
                    var top = new Vector3(b.center.x, b.max.y + 0.018f, b.center.z);
                    D.R = Down(w, top + Rgt * r + Vector3.up * (0.09f * (1f - (left ? 0f : hit))), Grip.Flat); D.L = Down(w, top - Rgt * r + Vector3.up * (0.09f * (1f - (left ? hit : 0f))), Grip.Flat);
                }
                else D.R = Down(w, new Vector3(b.center.x, b.max.y + 0.004f + 0.05f * (1f - hit), b.center.z), Grip.Point, true);   // 鈴・弦：上から指で
            }
            if (stick != null)
            {
                var s = WB(FindChild(stick, "STICK") ?? stick);
                var g = Down(w, new Vector3(s.center.x, s.max.y + 0.012f, s.center.z) + Rgt * (0.006f * Mathf.Sin(t * 2.1f)) + Fwd * (0.006f * Mathf.Cos(t * 1.7f)), Grip.Pinch);
                if (tone != null) D.L = g; else D.R = g;
                Stoop(s.center, w);
            }
            if (ball != null && tone == null && stick == null)
            {
                var b = DeviceBounds; D.R = Down(w, new Vector3(b.center.x, Mathf.Max(b.max.y + 0.015f, Wd(new Vector3(0f, Spot.BaseY, 0f)).y + 0.3f), b.center.z), Grip.Flat); See(b.center); Stoop(D.R.Pos, w);
            }
            var block = tone == null && stick == null && ball == null ? PartT(Spec(p => p.Type == "toy_block")) : null;
            if (block != null) { var b = WB(block); D.R = Take(w, new Vector3(b.center.x, b.max.y + 0.01f, b.center.z), Grip.Pinch); Stoop(b.center, w); }
        }

        /// <summary>鍵盤の i 番目の鍵の、指を置く所（手前寄りの上の面）。鍵が分かれていない鍵盤では、幅を 8 等分する。</summary>
        Vector3 KeyTop(Transform keys, int i)
        {
            i %= 8;
            var k = FindChild(keys, "KEY" + (char)('A' + i)); var front = keys.forward * (0.22f * Mathf.Abs(keys.lossyScale.z));
            if (k != null) { var b = WB(k); return new Vector3(b.center.x, b.max.y, b.center.z) + front; }
            var a = keys.TransformPoint(new Vector3((i + 0.5f) / 8f - 0.5f, 0.5f, 0f));
            return a + front;
        }

        // ---------------- 姿勢が決まったあと ----------------

        /// <summary>手に持つ小物（箱・取り出した物・本）を、決まった姿勢の手に合わせる。</summary>
        void FieldPost(float t) => PlaceLoose(t);

        void PlaceLoose(float t)
        {
            if (_box != null) { _box.SetPositionAndRotation(BoxAt(_lift), _h.transform.rotation); }
            if (_book != null) _book.SetPositionAndRotation(BookPos, Quaternion.LookRotation(Quaternion.AngleAxis(-38f, Rgt) * -Fwd, Quaternion.AngleAxis(-38f, Rgt) * Vector3.up));
            if (_item != null)
            {
                bool inHand = t > FieldStage.TakeAt && t < FieldStage.ReturnAt && _role == Role.Field;
                if (inHand) { _item.position = _h.Palm(false) + Fwd * (0.045f + 0.35f * _itemSize) - Vector3.up * 0.01f; _item.rotation = _h.transform.rotation * Quaternion.Euler(0f, 25f, 0f); }
                else { _item.position = StoreTop() - Vector3.up * (0.35f * _itemSize); _item.rotation = _view != null ? _view.transform.rotation : Quaternion.identity; }
            }
        }
    }
}

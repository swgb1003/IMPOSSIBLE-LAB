using System.Collections.Generic;
using System.Linq;
using ImpossibleLab.Core;
using UnityEngine;

namespace ImpossibleLab
{
    /// <summary>
    /// 分野の実験 15 種類の道具と動き（2026-12-25）。置き場所と時間割は FieldStage、人の動きは LabHumanField.cs。
    /// 計算済みの結果（Metric）を読んで見せ方を決めるだけで、計測の値は変えない。
    /// </summary>
    public sealed partial class LabMotion
    {
        /// <summary>舞台（分野の実験だけ On）。</summary>
        public FieldStage.Spot Spot;
        /// <summary>発明の見た目の大きさ（回す前）。</summary>
        public Vector3 DeviceSize;

        readonly List<Mesh> _tubes = new List<Mesh>();
        float _tableX;

        float Metric(string key, float def) { var m = _run.Result.Metric(key); return m != null ? m.Value : def; }

        void BeginField(string sc, InventionDna dna, ExperimentPlan plan)
        {
            _tableX = FieldStage.TableX(Spot, DeviceSize);
            if (Spot.Table)
            {
                float side = Spot.Placed && !Spot.OnTable ? 0.05f : 0f;
                Put(PrimitiveType.Cube, "Table", _tableX, FieldStage.TableTop * 0.5f, side, new Vector3(FieldStage.TableW, FieldStage.TableTop, FieldStage.TableD), Mat(a => a.RobotWhite));
            }
            switch (sc)
            {
                case FieldCatalog.RepeatMotion:
                    Add(new OpenCloseFx(this, dna, t => FieldStage.RepeatOpen(t, dna.GetParameter("soft_stop", "closeSec", 0f), dna.FindBehavior("soft_stop") != null, out _)));
                    // ふたなどがあれば、クランクは始めに巻くだけ。無ければずっと回す
                    Wheels(dna, FieldMover(dna) != null ? FieldStage.WindUpSec : _dur);
                    break;
                case FieldCatalog.WaterSurface: Add(new PondFx(this, dna, plan)); break;
                case FieldCatalog.WaterClean: Add(new CleanFx(this, dna, plan)); break;
                case FieldCatalog.AirDescent: Add(new DescentFx(this, dna, plan)); break;
                case FieldCatalog.WindSite: Add(new WindFx(this, dna, plan)); break;
                case FieldCatalog.CookFood: Add(new CookFx(this, dna)); break;
                case FieldCatalog.ReadText: if (Spot.Placed) Put(PrimitiveType.Cube, "Book", 0f, Spot.BaseY + 0.017f, BookZ(dna, DeviceSize), new Vector3(0.34f, 0.03f, 0.23f), Mat(a => a.RobotWhite)); break;
                case FieldCatalog.ElectricCheck: Add(new CircuitFx(this, dna, plan)); break;
                case FieldCatalog.PutTake:
                    if (Spot.Placed && Spot.BaseY > 0.05f)
                        Put(PrimitiveType.Cube, "Shelf", 0f, Spot.BaseY * 0.5f, -0.04f, new Vector3(Mathf.Max(0.8f, DeviceSize.x + 0.1f), Spot.BaseY, Mathf.Max(0.5f, DeviceSize.z + 0.08f)), Mat(a => a.DarkMetal));
                    Add(new OpenCloseFx(this, dna, FieldStage.TakeOpen));
                    break;
                case FieldCatalog.SlipLean:
                    // 床：ぬれていれば薄い水たまり
                    if (plan.Get("slip_floor", "wet") < 0.5f) break;
                    var c = Spot.Placed ? Spot.P(0.05f, 0f, 0.25f) : new Vector3(0f, 0f, 0f);
                    Prim(PrimitiveType.Cylinder, "Puddle", c + Vector3.up * 0.003f, new Vector3(Spot.Placed ? 1.5f : 3.0f, 0.003f, Spot.Placed ? 1.3f : 1.1f), Mat(a => a.AccentBlue));
                    break;
                case FieldCatalog.SoundBlock: Add(new HushFx(this)); break;
                case FieldCatalog.WashDry: Add(new LaundryFx(this, dna, plan)); break;
                case FieldCatalog.AwayCare: Add(new AwayFx(this, dna, plan)); break;
                case FieldCatalog.PlaySound: Add(new PlayFx(this, dna, plan)); break;
            }
        }

        // ---------------- 道具 ----------------

        Material Mat(System.Func<LabAssets, Material> f) => _assets != null ? f(_assets) : null;

        /// <summary>舞台の座標に道具を置く（舞台の向きに合わせる）。円柱の大きさは [直径, 高さ, 直径]。</summary>
        GameObject Put(PrimitiveType type, string name, float x, float y, float z, Vector3 size, Material m, float yaw = 0f)
        {
            if (type == PrimitiveType.Cylinder) size.y *= 0.5f;
            var go = Prim(type, name, Spot.P(x, y, z), size, m);
            go.transform.localRotation = Spot.Rot * Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        /// <summary>道具の色を変える（素材は共有のまま）。</summary>
        static void Tint(GameObject go, Color c)
        {
            var b = new MaterialPropertyBlock(); b.SetColor("_BaseColor", c);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.SetPropertyBlock(b);
        }

        /// <summary>道具の回る部分（羽根・針）を、大きさの掛かっていない軸に付け替える（つぶれずに回るように）。at は道具の座標での軸の位置（−0.5〜0.5）。</summary>
        Transform Pivot(GameObject prop, Vector3 at, params string[] names)
        {
            var p = new GameObject("Pivot").transform;
            p.SetParent(_props, false);
            p.localPosition = Local(prop.transform.TransformPoint(at));
            p.localRotation = prop.transform.localRotation;
            foreach (var n in names) { var k = prop.transform.Find(n); if (k != null) k.SetParent(p, true); }
            return p;
        }

        /// <summary>管・電線：点を通るなめらかな曲線に沿った丸い管（実験場の座標）。</summary>
        GameObject Tube(string name, Material m, float r, params Vector3[] pts)
        {
            const int Seg = 8;
            var path = Curve(pts, 9);
            var v = new Vector3[path.Count * Seg]; var nrm = new Vector3[v.Length]; var tri = new int[(path.Count - 1) * Seg * 6];
            var side = Vector3.zero;
            for (int i = 0; i < path.Count; i++)
            {
                var d = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(0, i - 1)]).normalized;
                if (side == Vector3.zero) side = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right);
                side = Vector3.ProjectOnPlane(side, d).normalized;
                var up = Vector3.Cross(d, side);
                for (int k = 0; k < Seg; k++)
                {
                    float a = k * Mathf.PI * 2f / Seg;
                    nrm[i * Seg + k] = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    v[i * Seg + k] = path[i] + nrm[i * Seg + k] * r;
                }
            }
            int q = 0;
            for (int i = 0; i + 1 < path.Count; i++)
                for (int k = 0; k < Seg; k++)
                {
                    int a = i * Seg + k, b = i * Seg + (k + 1) % Seg, c = a + Seg, e = b + Seg;
                    tri[q++] = a; tri[q++] = b; tri[q++] = c; tri[q++] = b; tri[q++] = e; tri[q++] = c;
                }
            var mesh = new Mesh { name = name, vertices = v, normals = nrm, triangles = tri };
            mesh.RecalculateBounds();
            _tubes.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(_props, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>点を通るなめらかな曲線（Catmull-Rom）。</summary>
        static List<Vector3> Curve(Vector3[] p, int per)
        {
            var o = new List<Vector3>();
            for (int i = 0; i + 1 < p.Length; i++)
            {
                Vector3 a = p[Mathf.Max(0, i - 1)], b = p[i], c = p[i + 1], d = p[Mathf.Min(p.Length - 1, i + 2)];
                for (int k = 0; k < per; k++)
                {
                    float t = (float)k / per, t2 = t * t, t3 = t2 * t;
                    o.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t2 + (3f * b - a - 3f * c + d) * t3));
                }
            }
            o.Add(p[p.Length - 1]);
            return o;
        }

        static Vector3 On(List<Vector3> path, float k)
        {
            float f = Mathf.Clamp01(k) * (path.Count - 1); int i = Mathf.Min(path.Count - 2, Mathf.FloorToInt(f));
            return Vector3.Lerp(path[i], path[i + 1], f - i);
        }

        /// <summary>記録の高さ（Device.y）を時刻から読む。</summary>
        float HeightAt(float t)
        {
            var f = _run.Frames;
            if (f.Count == 0) return 0f;
            int lo = 0, hi = f.Count - 1;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (f[mid].Time <= t) lo = mid; else hi = mid; }
            return Mathf.Lerp(f[lo].Device.y, f[hi].Device.y, Mathf.InverseLerp(f[lo].Time, f[hi].Time, t));
        }

        void EndField()
        {
            foreach (var m in _tubes) if (m != null) Object.Destroy(m);
            _tubes.Clear();
        }

        /// <summary>読む実験の本の位置（舞台の z）：レンズがあれば真下。土台とは重ねない。</summary>
        public static float BookZ(InventionDna dna, Vector3 size)
        {
            var lens = dna.Parts.FirstOrDefault(p => p.Type == "lens");
            float low = dna.Parts.Min(p => p.Position.y - LayoutFixer.Half(p).y);
            float front = dna.Parts.Where(p => p.Position.y - LayoutFixer.Half(p).y < low + 0.035f).Max(p => p.Position.z + LayoutFixer.Half(p).z);
            return Mathf.Clamp(Mathf.Max(lens != null ? lens.Position.z : -1f, front + 0.118f), 0f, 0.6f);
        }

        // ---------------- 回る部品 ----------------

        /// <summary>機械の部品を回す：カム・はずみ車・歯車・送りねじ・自在継手・クランク・モーターの軸に付いた物。crankUntil はクランクを回し終える時刻。</summary>
        void Wheels(InventionDna dna, float crankUntil)
        {
            foreach (var p in dna.Parts)
            {
                float w;
                switch (p.Type)
                {
                    case "cam": w = 90f; break;
                    case "flywheel": w = 300f; break;
                    case "gear": case "pulley": w = 90f; break;
                    case "lead_screw": case "universal_joint": w = 150f; break;
                    case "crank": w = 180f; break;
                    default: w = 0f; break;
                }
                if (w <= 0f) continue;
                var t = Part(p.Id);
                if (t == null) continue;
                if (p.Type == "crank")
                {
                    string model = p.ModelInfo?.Id ?? "";
                    if (model == "crk-shaft") Add(new TurnFx(this, t, Vector3.right, new Vector3(0f, -0.1f, 0f), w, 0.3f, crankUntil));
                    else Add(new TurnFx(this, t, Vector3.forward, new Vector3(model == "crk-disc" ? -0.286f : -0.34f, 0f, 0f), w, 0.3f, crankUntil));
                }
                else if (p.ShapeOrDefault == "cylinder") Add(new TurnFx(this, t, Vector3.up, Vector3.zero, w, 0.3f, _dur));
            }
        }

        /// <summary>部品を、その座標の軸のまわりに回す（軸の位置 pivot は部品の座標、−0.5〜0.5）。until で止まる（0.4 秒で減速）。</summary>
        sealed class TurnFx : IFx
        {
            readonly LabMotion _m; readonly Transform _t; readonly Vector3 _axis, _pivot; readonly float _w, _from, _until, _back;

            /// <summary>back：この秒数ごとに向きを変える（洗濯のドラム）。0 なら同じ向き。</summary>
            public TurnFx(LabMotion m, Transform t, Vector3 axis, Vector3 pivot, float degPerSec, float from, float until, float back = 0f)
            {
                _m = m; _t = t; _axis = axis; _pivot = pivot; _w = degPerSec; _from = from; _until = until; _back = back;
                m.Save(t);
            }

            public void Tick(float t)
            {
                var o = _m.Original(_t);
                float u = Mathf.Clamp(t, _from, Mathf.Max(_from, _until)) - _from + (t > _until ? 0.2f * (1f - Mathf.Exp(-(t - _until) * 5f)) : 0f);
                float a = _back > 0f ? _w * (_back * 0.5f - Mathf.Abs(Mathf.Repeat(u, _back) - _back * 0.5f)) : _w * u;
                _t.localRotation = o.r * Quaternion.AngleAxis(a, _axis);
                if (_pivot != Vector3.zero) { var s = Vector3.Scale(o.s, _pivot); _t.localPosition = o.p + o.r * s - _t.localRotation * s; }
            }

            public void Finish() { }
        }

        // ================= 開け閉め：ふた・引き出し・引き戸・シャッター =================
        sealed class OpenCloseFx : IFx
        {
            readonly LabMotion _m; readonly System.Func<float, float> _open;
            readonly string _kind; readonly Vector3 _pivot, _axis, _slide; readonly float _deg, _top, _height;
            readonly List<Transform> _group = new List<Transform>();

            public OpenCloseFx(LabMotion m, InventionDna dna, System.Func<float, float> open)
            {
                _m = m; _open = open;
                var mv = FieldMover(dna);
                if (mv == null) return;
                _kind = mv.Type;
                var h = LayoutFixer.Half(mv);
                Take(mv);
                if (_kind == "lid")
                {
                    // ちょうつがいのある辺（無ければ後ろの辺）を軸に、反対の辺が上がる。ふたの上に載った部品も一緒に
                    var hinge = dna.Parts.Where(p => p.Type == "hinge").OrderBy(p => (p.Position - mv.Position).sqrMagnitude).FirstOrDefault();
                    var d = hinge != null ? hinge.Position - mv.Position : Vector3.back * h.z;
                    bool z = Mathf.Abs(d.z) / Mathf.Max(0.001f, h.z) >= Mathf.Abs(d.x) / Mathf.Max(0.001f, h.x);
                    float s = z ? Mathf.Sign(d.z) : Mathf.Sign(d.x);
                    _pivot = mv.Position + (z ? new Vector3(0f, -h.y, s * h.z) : new Vector3(s * h.x, -h.y, 0f));
                    _axis = z ? Vector3.right : Vector3.forward;
                    _deg = (z ? s : -s) * 100f;
                    foreach (var p in dna.Parts) if (p != mv && p.Type != "hinge" && p.Type != "damper" && p.Position.y > mv.Position.y && Inside(p, mv, h)) Take(p);
                }
                else if (_kind == "drawer") { _slide = Vector3.forward * (h.z * 1.3f); foreach (var p in dna.Parts) if (p != mv && Inside(p, mv, h) && Mathf.Abs(p.Position.y - mv.Position.y) <= h.y + 0.02f) Take(p); }
                else if (_kind == "sliding_door") _slide = h.x >= h.z ? Vector3.right * (h.x * 1.7f) : Vector3.forward * (h.z * 1.7f);
                else { _height = h.y * 2f; _top = mv.Position.y + h.y; }
            }

            static bool Inside(PartSpec p, PartSpec box, Vector3 h) => Mathf.Abs(p.Position.x - box.Position.x) <= h.x && Mathf.Abs(p.Position.z - box.Position.z) <= h.z;

            void Take(PartSpec p) { var t = _m.Part(p.Id); if (t != null) { _m.Save(t); _group.Add(t); } }

            public void Tick(float t)
            {
                if (_group.Count == 0) return;
                float k = _open(t);
                foreach (var g in _group)
                {
                    if (g == null) continue;
                    var o = _m.Original(g);
                    if (_kind == "lid")
                    {
                        var q = Quaternion.AngleAxis(_deg * k, _axis);
                        g.localPosition = _pivot + q * (o.p - _pivot); g.localRotation = q * o.r;
                    }
                    else if (_kind == "shutter")
                    {
                        // 下の端が上がる（巻き取られて短くなる）
                        float left = 1f - 0.8f * k;
                        g.localScale = new Vector3(o.s.x, o.s.y * left, o.s.z);
                        g.localPosition = new Vector3(o.p.x, _top - _height * left * 0.5f, o.p.z);
                    }
                    else g.localPosition = o.p + _slide * k;
                }
            }

            public void Finish() { }
        }

        /// <summary>開け閉めで動く部品（計算と同じ順）。人が手をかけるのもこの部品。</summary>
        public static PartSpec FieldMover(InventionDna dna)
        {
            foreach (var type in new[] { "lid", "sliding_door", "shutter", "drawer" })
            {
                var p = dna.Parts.FirstOrDefault(x => x.Type == type && x.Joint == null);
                if (p != null) return p;
            }
            return null;
        }

        // ================= 水に浮かべる：水槽を横切る =================
        sealed class PondFx : IFx
        {
            readonly LabMotion _m; readonly Dots _dots; readonly Transform _water; readonly SpinChildrenFx _screw;
            readonly float _ratio, _draft, _low, _half, _wave, _tilt; readonly bool _goes, _push;

            public PondFx(LabMotion m, InventionDna dna, ExperimentPlan plan)
            {
                _m = m;
                m.Prim(PrimitiveType.Cube, "Basin", new Vector3(0f, FieldStage.BasinH * 0.5f, FieldStage.BasinZ), new Vector3(FieldStage.BasinL, FieldStage.BasinH, FieldStage.BasinD), m.Mat(a => a.Glass));
                float depth = FieldStage.WaterY - FieldStage.BasinFloor;
                _water = m.Prim(PrimitiveType.Cube, "BasinWater", new Vector3(0f, FieldStage.BasinFloor + depth * 0.5f, FieldStage.BasinZ), new Vector3(FieldStage.BasinL - 0.06f, depth, FieldStage.BasinD - 0.06f), m.Mat(a => a.Glass)).transform;
                _ratio = m.Metric("buoyancyRatio", 0f);
                _push = dna.FindBehavior("propel_water") != null;
                _goes = _push && m.Metric("waterSpeedMps", 0f) > 0f && _ratio >= 1f && !m._run.Result.Limits.Any(l => l.Contains("前に進めない"));
                // 浮きの部品の、底から（1 ÷ 浮く力の余裕）の高さまで沈む
                var fl = dna.Parts.Where(p => p.Type == "float" || p.Type == "airbag").ToList();
                if (fl.Count == 0) { var b = dna.FindPart(dna.FindBehavior("float_on_water")?.TargetPart ?? ""); fl = b != null ? new List<PartSpec> { b } : dna.Parts.ToList(); }
                float lo = fl.Min(p => p.Position.y - LayoutFixer.Half(p).y), hi = fl.Max(p => p.Position.y + LayoutFixer.Half(p).y);
                _draft = Mathf.Lerp(lo, hi, Mathf.Clamp(1f / Mathf.Max(0.05f, _ratio), 0.12f, 1f));
                _low = dna.Parts.Min(p => p.Position.y - LayoutFixer.Half(p).y);
                _half = dna.Parts.Max(p => Mathf.Abs(p.Position.z) + LayoutFixer.Half(p).z);
                _wave = Mathf.Min(0.025f, 0.006f + plan.Get("pond", "waveM") * 0.12f);
                _tilt = Mathf.Clamp(plan.Get("pond", "waveM") * 40f, 1f, 7f);
                _screw = new SpinChildrenFx(m, dna.Parts.Where(p => p.Type == "screw_prop"), new[] { "BLADE", "HUB" }, Vector3.up, 900f, 0f, m._dur);
                _dots = new Dots(m._props, m.Soft, 70, false);
            }

            public void Tick(float t)
            {
                var v = _m._view.transform;
                float dx = _m.Local(v.position).x;                                       // 記録の位置（−1.5〜1.5）
                float room = FieldStage.BasinL * 0.5f - 0.08f - _half;
                float x = _goes ? Mathf.Clamp(dx / (FieldScenario.PondLengthM * 0.5f), -1f, 1f) * room : _push && _ratio >= 1f ? -room + 0.12f * Mathf.Sin(t * 0.8f) : 0.05f * Mathf.Sin(t * 0.7f);
                float bob = _wave * Mathf.Sin(t * 2.6f), y = FieldStage.WaterY - _draft + bob;
                float roll = _tilt * Mathf.Sin(t * 2.1f + 0.6f), pitch = 0.5f * _tilt * Mathf.Sin(t * 2.6f + 1.4f);
                if (_ratio < 1f)
                {
                    // 沈む：2 秒浮かべたあと、ゆっくり水槽の底へ
                    float k = FieldStage.Ease(1.5f, 5.5f, t), floor = FieldStage.BasinFloor + 0.01f - _low;
                    y = Mathf.Lerp(y, floor, k); roll = Mathf.Lerp(roll, 9f, k); pitch *= 1f - k;
                }
                v.position = _m._props.TransformPoint(new Vector3(x, y, FieldStage.BasinZ));
                v.rotation = _m._props.rotation * Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(-pitch, 0f, roll);
                _water.localScale = new Vector3(_water.localScale.x, (FieldStage.WaterY - FieldStage.BasinFloor) * (1f + 0.02f * Mathf.Sin(t * 2.6f)), _water.localScale.z);
                if (_push) _screw.Tick(t);
                _dots.Clear();
                // 進む船の後ろの泡（水面に沿って広がりながら消える）、沈む発明から上がる泡
                if (_goes)
                    for (int i = 0; i < 46; i++)
                    {
                        float age = Frac(t * 0.55f + Hash(i, 1)) * 1.8f;
                        if (age > t) continue;
                        float speed = 2f * room / _m._dur, wx = x - _half - speed * age - 0.02f;
                        if (wx < -FieldStage.BasinL * 0.5f + 0.06f) continue;
                        float wz = (Hash(i, 2) - 0.5f) * (0.08f + 0.22f * age);
                        _dots.Add(new Vector3(wx, FieldStage.WaterY + 0.006f, FieldStage.BasinZ + wz), 0.025f + 0.03f * age, new Color(1f, 1f, 1f, 0.5f * (1f - age / 1.8f)));
                    }
                else if (_ratio < 1f && t > 1.5f)
                    for (int i = 0; i < 30; i++)
                    {
                        float p = Frac(t * 0.9f + Hash(i, 3)), y0 = y;
                        if (y0 > FieldStage.WaterY) continue;
                        _dots.Add(new Vector3(x + (Hash(i, 4) - 0.5f) * _half * 1.4f, Mathf.Lerp(y0, FieldStage.WaterY, p), FieldStage.BasinZ + (Hash(i, 5) - 0.5f) * 0.2f), 0.012f + 0.014f * Hash(i, 6), new Color(1f, 1f, 1f, 0.7f));
                    }
                _dots.Commit();
            }

            public void Finish() { _dots.Clear(); _dots.Commit(); }
        }

        // ================= 水をきれいにする：にごった水のびん → 発明 → きれいな水のびん =================
        sealed class CleanFx : IFx
        {
            const float H = 0.3f, D = 0.2f;
            readonly LabMotion _m; readonly Dots _dots; readonly Transform _in, _out; readonly bool _hold;
            readonly Vector3 _inAt, _outAt; List<Vector3> _pathA, _pathB; readonly float _clear;

            public CleanFx(LabMotion m, InventionDna dna, ExperimentPlan plan)
            {
                _m = m;
                _hold = !m.Spot.Placed;
                float top = FieldStage.TableTop, off = m.Spot.OnTable ? 0.42f : 0.24f;
                float before = Mathf.Max(1f, plan.Get("dirty_water", "turbidity")), after = m.Metric("clearTurbidity", before);
                _clear = Mathf.Clamp01(1f - after / before);
                _inAt = m.Spot.P(m._tableX + off, top, 0.04f); _outAt = m.Spot.P(m._tableX - off, top, 0.04f);
                Vector3 jar = new Vector3(D + 0.02f, H, D + 0.02f);
                foreach (float s in new[] { off, -off }) m.Put(PrimitiveType.Cylinder, "Jar", m._tableX + s, top + H * 0.5f, 0.04f, jar, m.Mat(a => a.Glass));
                var dirty = new Color(0.36f, 0.27f, 0.13f, 0.92f);
                var clean = Color.Lerp(dirty, new Color(0.62f, 0.80f, 0.90f, 0.45f), Mathf.Pow(_clear, 0.5f));
                var a0 = m.Put(PrimitiveType.Cylinder, "Liquid", m._tableX + off, top + 0.02f, 0.04f, new Vector3(D, H, D), m.Mat(a => a.Glass)); Tint(a0, dirty); _in = a0.transform;
                var b0 = m.Put(PrimitiveType.Cylinder, "Liquid", m._tableX - off, top + 0.02f, 0.04f, new Vector3(D, H, D), m.Mat(a => a.Glass)); Tint(b0, clean); _out = b0.transform;
                _dots = new Dots(m._props, m._assets != null && m._assets.RainDrop != null ? m._assets.RainDrop : m.Soft, 60, true);
            }

            /// <summary>管：にごった水のびん → 発明の上、発明の下 → きれいな水のびん。発明を置いたあとに 1 回だけ作る。</summary>
            void Pipes()
            {
                var b = WorldBounds(_m._view.transform);
                Vector3 c = _m.Local(b.center), hi = _m.Local(b.max), lo = _m.Local(b.min);
                Vector3 topIn = new Vector3(c.x, hi.y + 0.01f, c.z), a = _inAt + Vector3.up * 0.08f, rim = _inAt + Vector3.up * (H + 0.1f);
                var a1 = new[] { a, rim, Vector3.Lerp(rim, topIn, 0.5f) + Vector3.up * 0.03f, topIn + Vector3.up * 0.05f, topIn - Vector3.up * 0.03f };
                float outY = Mathf.Max(lo.y + 0.035f, Mathf.Min(lo.y + 0.09f, c.y));
                var dir = _outAt - new Vector3(c.x, _outAt.y, c.z); dir.y = 0f; dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.right;
                Vector3 e0 = new Vector3(c.x, outY, c.z) + dir * (0.5f * Mathf.Min(b.size.x, b.size.z)), rim2 = _outAt + Vector3.up * (H + 0.06f) - dir * 0.06f;
                var b1 = new[] { e0, e0 + dir * 0.05f, Vector3.Lerp(e0, rim2, 0.5f) + dir * 0.03f, rim2, _outAt + Vector3.up * (H - 0.02f) };
                _m.Tube("PipeIn", _m.Mat(x => x.Glass), 0.008f, a1); _m.Tube("PipeOut", _m.Mat(x => x.Glass), 0.008f, b1);
                _pathA = Curve(a1, 9); _pathB = Curve(b1, 9);
            }

            static void Level(Transform t, Vector3 at, float k)
            {
                k = Mathf.Clamp(k, 0.02f, 1f);
                t.gameObject.SetActive(k > 0.021f);
                t.localScale = new Vector3(t.localScale.x, (H - 0.03f) * k * 0.5f, t.localScale.z);
                t.localPosition = new Vector3(at.x, at.y + 0.012f + (H - 0.03f) * k * 0.5f, at.z);
            }

            public void Tick(float t)
            {
                float k = FieldStage.Ease(0.8f, 9.4f, t), fill = Mathf.Lerp(0.82f, 0.08f, k), got = Mathf.Lerp(0f, 0.74f, FieldStage.Ease(1.6f, 9.8f, t));
                Level(_in, _inAt, fill); Level(_out, _outAt, got);
                _dots.Clear();
                bool run = t > 0.8f && t < 9.6f;
                if (!_hold && _pathA == null) Pipes();
                if (run && !_hold)
                    for (int i = 0; i < 22; i++)
                    {
                        float u = Frac(t * 0.42f + i / 22f);
                        var p = On(_pathA, u); _dots.Add(p, 0.011f, new Color(0.45f, 0.34f, 0.18f, 0.95f), (On(_pathA, u + 0.02f) - p).normalized * 0.03f);
                        if (t < 1.6f) continue;
                        var q = On(_pathB, u); _dots.Add(q, 0.010f, Water, (On(_pathB, u + 0.02f) - q).normalized * 0.03f);
                    }
                if (run && t > 1.6f)
                {
                    // びんの中へ落ちる水。手に持つ発明では、発明の下からびんへ
                    var from = _hold ? _m.Local(WorldBounds(_m._view.transform).center) : _outAt + Vector3.up * (H - 0.02f);
                    float end = _outAt.y + 0.012f + (H - 0.03f) * got;
                    for (int i = 0; i < 14; i++)
                    {
                        float u = Frac(t * 2.6f + i / 14f), y = Mathf.Lerp(from.y, end, u * u);
                        _dots.Add(new Vector3(Mathf.Lerp(from.x, _outAt.x, Mathf.Min(1f, u * 2f)), y, Mathf.Lerp(from.z, _outAt.z, Mathf.Min(1f, u * 2f))), 0.009f, Water, Vector3.down * 0.05f);
                    }
                }
                _dots.Commit();
            }

            public void Finish() { _dots.Clear(); _dots.Commit(); }
        }

        // ================= 空から降りる：揺れながら着地の印へ =================
        sealed class DescentFx : IFx
        {
            readonly LabMotion _m; readonly bool _drops, _wing, _shute; readonly float _wind; readonly Dots _dots;
            readonly SpinChildrenFx _blades; float _calm;

            public DescentFx(LabMotion m, InventionDna dna, ExperimentPlan plan)
            {
                _m = m;
                var g = dna.FindBehavior("glide_down");
                _drops = g != null && m._run.Result.Metric("landingSpeedMps") != null;
                _wing = dna.FindPart(g?.TargetPart ?? "")?.Type == "wing"; _shute = dna.Parts.Any(p => p.Type == "parachute");
                _wind = plan.Has("wind") ? plan.Get("wind", "speed") : 0f;
                m.Prim(PrimitiveType.Cylinder, "DropPad", new Vector3(0f, 0.005f, 0f), new Vector3(1.1f, 0.005f, 1.1f), m.Mat(a => a.AccentOrange));
                _blades = new SpinChildrenFx(m, dna.Parts.Where(p => p.Type == "fan" || p.Type == "thruster" || p.Type == "screw_prop"), new[] { "BLADE", "HUB", "FAN" }, Vector3.up, 1080f, 0f, m._dur);
                _dots = new Dots(m._props, m.Soft, 40, true);
            }

            public void Tick(float t)
            {
                _blades.Tick(t);
                var v = _m._view.transform;
                float h = _m.HeightAt(t);
                if (!_drops)
                {
                    // 降りる機能が無い発明：胸の高さに吊って、ゆっくり回して見せる
                    v.position = _m._props.TransformPoint(new Vector3(0f, 1.25f, 0f)); v.rotation = _m._props.rotation * Quaternion.Euler(0f, t * 24f, 0f);
                    return;
                }
                bool air = h > 0.01f;
                _calm = air ? Mathf.MoveTowards(_calm, 1f, Time.deltaTime) : Mathf.MoveTowards(_calm, 0f, Time.deltaTime * 3f);
                float k = _calm * Mathf.Clamp01((t - 0.2f) / 1f);
                float up = Mathf.Clamp01(h / FieldScenario.ShownHeightM);
                float drift = Mathf.Min(1.1f, _wind * 0.18f) * up;                       // 風上から流されてきて、印の上に着く
                if (_wing)
                {
                    v.position += _m._props.TransformVector(new Vector3(-2.2f * up, 0f, 0.3f * up));
                    v.rotation = _m._props.rotation * Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(4f * k, 0f, 5f * k * Mathf.Sin(t * 1.3f));
                }
                else
                {
                    float sw = 7f * k * Mathf.Sin(t * 1.9f);
                    // パラシュートの真ん中を支えに、下の荷物が振り子のように揺れる
                    var q = Quaternion.Euler(0.5f * sw, t * 12f * k, sw);
                    var top = new Vector3(0f, _shute ? 0.8f : 0.2f, 0f);
                    v.position += _m._props.TransformVector(new Vector3(-drift, 0f, 0f) + (top - q * top) * 0.6f);
                    v.rotation = _m._props.rotation * q;
                }
                _dots.Clear();
                if (air && t > FieldScenario.HoldSec)
                {
                    var c = _m.Local(WorldBounds(v).center);
                    for (int i = 0; i < 24; i++)
                    {
                        float u = Frac(t * 0.9f + Hash(i, 1)), a = Hash(i, 2) * Mathf.PI * 2f, r = 0.25f + 0.4f * Hash(i, 3);
                        _dots.Add(c + new Vector3(Mathf.Cos(a) * r, -0.5f + 1.4f * u, Mathf.Sin(a) * r), 0.012f, new Color(Air.r, Air.g, Air.b, 0.5f * Mathf.Sin(u * Mathf.PI)), Vector3.up * 0.16f);
                    }
                }
                _dots.Commit();
            }

            public void Finish() { _dots.Clear(); _dots.Commit(); }
        }

        // ================= 風や流れの中に置く：送風機の風で羽根が回る =================
        sealed class WindFx : IFx
        {
            readonly LabMotion _m; readonly Dots _dots, _water; readonly Transform _fan; readonly SpinChildrenFx _rotor;
            readonly List<Transform> _vanes = new List<Transform>(); readonly List<(Transform t, float r)> _wheels = new List<(Transform, float)>();
            readonly float _wind, _stream; readonly bool _shield; readonly Vector3 _from; readonly List<IFx> _more = new List<IFx>();
            float _last;

            public WindFx(LabMotion m, InventionDna dna, ExperimentPlan plan)
            {
                _m = m;
                _wind = plan.Get("power_site", "windMps"); _stream = plan.Get("power_site", "streamMps");
                bool needsWind = dna.Parts.Any(p => p.Type == "wind_turbine" || p.Type == "windshield" || p.Type == "sail" || p.Type == "wind_vane") || !dna.Parts.Any(p => p.Type == "water_wheel");
                _shield = dna.Parts.Any(p => p.Type == "windshield" || p.Type == "sail") && !dna.Parts.Any(p => p.Type == "wind_turbine");
                _from = m.Spot.Placed ? m.Spot.P(0f, 1.08f, 1.75f) : new Vector3(-1.75f, 1.35f, 0.2f);
                if (needsWind)
                {
                    var face = m.Spot.Placed ? -m.Spot.Front : Vector3.right;
                    var b = m.Prim(PrimitiveType.Cube, "Blower", new Vector3(_from.x, 0.75f, _from.z), new Vector3(0.8f, 1.5f, 0.5f), m.Mat(a => a.RobotWhite));
                    b.transform.localRotation = Quaternion.LookRotation(face);
                    _fan = m.Pivot(b, new Vector3(0f, 0.22f, 0f), "BLADE", "HUB");
                }
                else _wind = 0f;
                float w = Mathf.Min(1080f, 110f * _wind);
                _rotor = new SpinChildrenFx(m, dna.Parts.Where(p => p.Type == "wind_turbine"), new[] { "BLADE", "HUB", "HUBBOLT" }, Vector3.forward, w, 0.6f, m._dur);
                foreach (var p in dna.Parts)
                {
                    var t = m.Part(p.Id);
                    if (t == null) continue;
                    if (p.Type == "wind_vane") { m.Save(t); _vanes.Add(t); }
                    if (p.Type == "water_wheel" && _stream > 0f) { _more.Add(new TurnFx(m, t, Vector3.up, Vector3.zero, Mathf.Min(540f, 200f * _stream), 0.4f, m._dur)); _wheels.Add((t, Mathf.Max(LayoutFixer.Half(p).x, Mathf.Max(LayoutFixer.Half(p).y, LayoutFixer.Half(p).z)))); }
                }
                _dots = new Dots(m._props, m.Soft, 56, true);
                if (_wheels.Count > 0) _water = new Dots(m._props, m._assets != null && m._assets.RainDrop != null ? m._assets.RainDrop : m.Soft, 90, true);
            }

            public void Tick(float t)
            {
                float dt = Mathf.Clamp(t - _last, 0f, 0.1f); _last = t;
                if (_fan != null) _fan.localRotation = _fan.localRotation * Quaternion.AngleAxis(dt * Mathf.Min(1400f, 160f * _wind + 120f), Vector3.forward);
                _rotor.Tick(t); foreach (var f in _more) f.Tick(t);
                foreach (var v in _vanes) v.localRotation = _m.Original(v).r * Quaternion.Euler(0f, 4f * Mathf.Sin(t * 2.3f), 0f);
                var b = WorldBounds(_m._view.transform);
                Vector3 to = _m.Local(b.center); to.y = Mathf.Clamp(_m.Local(b.max).y - 0.25f, 0.5f, 1.4f);
                Vector3 dir = to - _from; dir.y = 0f; float len = dir.magnitude + (_shield ? -0.08f : 0.9f); dir = dir.normalized;
                _dots.Clear();
                if (_wind > 0f)
                {
                    var side = Vector3.Cross(Vector3.up, dir);
                    for (int i = 0; i < 56; i++)
                    {
                        if (t < 0.4f + Hash(i, 5)) continue;
                        float s = 0.3f + Frac(t * Mathf.Clamp(_wind * 0.35f, 0.5f, 3f) / len + Hash(i, 1)) * (len - 0.3f);
                        float a = Hash(i, 2) * Mathf.PI * 2f, r = 0.36f * Mathf.Sqrt(Hash(i, 3));
                        var p = _from + dir * s + side * (Mathf.Cos(a) * r) + Vector3.up * (Mathf.Sin(a) * r + (to.y - _from.y) * Mathf.Clamp01(s / len));
                        _dots.Add(p, 0.016f, new Color(Air.r, Air.g, Air.b, 0.6f * Mathf.Sin(Mathf.Clamp01(s / len) * Mathf.PI)), dir * 0.16f);
                    }
                }
                _dots.Commit();
                if (_water == null) return;
                // 水車に当たって流れ落ちる水
                _water.Clear();
                foreach (var (w, r) in _wheels)
                {
                    var wb = WorldBounds(w); var c = _m.Local(wb.center); float top = _m.Local(wb.max).y, floor = Mathf.Max(0.02f, _m.Local(b.min).y);
                    for (int i = 0; i < 80 / _wheels.Count; i++)
                    {
                        float u = Frac(t * (0.7f + 0.5f * _stream) + Hash(i, 7)), off = (Hash(i, 8) - 0.5f) * 0.7f * Mathf.Min(wb.size.x, wb.size.z);
                        Vector3 p = u < 0.4f
                            ? c + dir * Mathf.Lerp(-r * 2.4f, -r * 0.4f, u / 0.4f) + Vector3.up * (top - c.y + 0.05f - 0.03f * u)
                            : c + dir * Mathf.Lerp(r * 0.5f, r * 1.1f, (u - 0.4f) / 0.6f) + Vector3.up * Mathf.Lerp(top - c.y, floor - c.y, (u - 0.4f) / 0.6f * (u - 0.4f) / 0.6f);
                        _water.Add(p + Vector3.Cross(Vector3.up, dir) * off, 0.012f, Water, (u < 0.4f ? dir : Vector3.down) * 0.06f);
                    }
                }
                _water.Commit();
            }

            public void Finish() { _dots.Clear(); _dots.Commit(); if (_water != null) { _water.Clear(); _water.Commit(); } }
        }

        // ================= 温めて調理する：湯気とかき混ぜ =================
        sealed class CookFx : IFx
        {
            readonly LabMotion _m; readonly Dots _dots; readonly Transform _pot; readonly SpinChildrenFx _stir; readonly bool _lid, _hood;
            const float Life = 2.2f;

            public CookFx(LabMotion m, InventionDna dna)
            {
                _m = m;
                var pot = dna.Parts.FirstOrDefault(p => p.Type == "pot") ?? dna.FindPart(dna.FindBehavior("heat_cook")?.TargetPart ?? "");
                _pot = pot != null ? m.Part(pot.Id) : null; _lid = dna.Parts.Any(p => p.Type == "lid"); _hood = dna.Parts.Any(p => p.Type == "range_hood");
                float rpm = dna.GetParameter("stir", "rpm", 0f);
                if (rpm > 0f) _stir = new SpinChildrenFx(m, dna.Parts.Where(p => p.Type == "stirrer"), new[] { "SHAFT", "ARM", "PADDLE", "WIRE", "BAND", "BAR" }, Vector3.up, Mathf.Clamp(rpm * 6f, 30f, 540f), 0.5f, m._dur);
                _dots = new Dots(m._props, m.Soft, 44, false);
            }

            public void Tick(float t)
            {
                _stir?.Tick(t);
                _dots.Clear();
                var src = _pot != null ? _pot : _m._view.transform;
                var b = WorldBounds(src);
                float top = _m.Local(b.max).y; var c = _m.Local(b.center); float r = 0.4f * Mathf.Min(b.size.x, b.size.z);
                float hot = FieldStage.Ease(2f, 6.5f, t); int n = Mathf.RoundToInt(44 * hot);
                for (int i = 0; i < n; i++)
                {
                    float p = Frac(t / Life + Hash(i, 1)), a = Hash(i, 2) * Mathf.PI * 2f;
                    float r0 = _lid ? r * (0.85f + 0.15f * Hash(i, 3)) : r * Mathf.Sqrt(Hash(i, 3)), rr = r0 * (_hood ? 1f - 0.4f * p : 1f + 0.5f * p);
                    var pos = new Vector3(c.x + Mathf.Cos(a) * rr + 0.02f * Mathf.Sin(t * 1.4f + i), top + 0.01f + 0.42f * p, c.z + Mathf.Sin(a) * rr);
                    _dots.Add(pos, 0.035f + 0.1f * p, new Color(1f, 1f, 1f, 0.3f * (1f - p) * Mathf.Clamp01(p * 6f)));
                }
                _dots.Commit();
            }

            public void Finish() { _dots.Clear(); _dots.Commit(); }
        }

        // ================= 電気をつなぐ：電流計の針と、回るモーター。非常停止で止まる =================
        sealed class CircuitFx : IFx
        {
            readonly LabMotion _m; readonly Transform _needle; readonly List<IFx> _spin = new List<IFx>(); readonly float _stop, _level; readonly GameObject _meter;
            readonly string _feed, _load; bool _wired; readonly Transform _button;

            public CircuitFx(LabMotion m, InventionDna dna, ExperimentPlan plan)
            {
                _m = m;
                bool stop = m._run.Result.Metric("emergencyStopSec") != null;
                _stop = stop ? FieldStage.StopAt + m.Metric("emergencyStopSec", 0.2f) : float.MaxValue;
                float margin = m.Metric("currentMargin", 2f);
                _level = Mathf.Clamp(1f / Mathf.Max(0.05f, margin), 0.08f, 1.15f);       // 決められた電流のところが、赤い線の始まり
                if (m.Spot.Table || m.Spot.Placed)
                {
                    // 文字盤は、見る人の側へ向ける
                    float x = m.Spot.OnTable || !m.Spot.Placed ? -Mathf.Max(0.36f, m.DeviceSize.x * 0.5f + 0.16f) : m._tableX - 0.34f;
                    _meter = m.Put(PrimitiveType.Cube, "Ammeter", x, (m.Spot.Table ? FieldStage.TableTop : 0f) + 0.076f, 0.02f, new Vector3(0.2f, 0.15f, 0.12f), m.Mat(a => a.DarkMetal), 180f);
                    _needle = m.Pivot(_meter, new Vector3(0f, -22f / 150f, 0f), "NEEDLE");
                }
                foreach (var p in dna.Parts)
                {
                    var t = m.Part(p.Id);
                    if (t == null) continue;
                    if (p.Type == "flywheel" || p.Type == "gear" || p.Type == "cam" || p.Type == "wheel") _spin.Add(new TurnFx(m, t, Vector3.up, Vector3.zero, 900f, 0.8f, _stop));
                }
                _spin.Add(new SpinChildrenFx(m, dna.Parts.Where(p => p.Type == "fan" || p.Type == "thruster" || p.Type == "screw_prop"), new[] { "BLADE", "HUB", "FAN" }, Vector3.up, 900f, 0.8f, _stop));
                _button = m.Part(dna.Parts.FirstOrDefault(p => p.Type == "emergency_stop")?.Id)?.Find("HEAD");
                if (_button != null) m.Save(_button);
                _feed = (dna.Parts.FirstOrDefault(p => p.Type == "battery") ?? dna.Parts.FirstOrDefault(p => p.Type == "power_plug" || p.Type == "charge_controller" || p.Type == "voltage_converter"))?.Id;
                _load = (dna.Parts.FirstOrDefault(p => p.Type == "fuse" || p.Type == "relay" || p.Type == "motor_driver" || p.Type == "control_board") ?? dna.Parts.FirstOrDefault(p => p.Type == "motor"))?.Id;
            }

            /// <summary>電流計から発明へ 2 本の線（赤と黒）。発明を置いたあとに 1 回だけ作る。</summary>
            void Wire()
            {
                _wired = true;
                if (_meter == null || !_m.Spot.Placed) return;
                foreach (var (id, x, red) in new[] { (_feed, 0.25f, true), (_load, -0.25f, false) })
                {
                    var t = _m.Part(id);
                    if (t == null) continue;
                    var b = WorldBounds(t);
                    // 端子は前の面（文字盤の下）
                    Vector3 a = _m.Local(_meter.transform.TransformPoint(new Vector3(-x, -0.36f, 0.5f))), e = _m.Local(new Vector3(b.center.x, b.max.y, b.center.z)), f = -_m.Spot.Front;
                    float low = a.y - 0.015f;
                    _m.Tube(red ? "WireRed" : "WireBlack", _m.Mat(s => red ? s.AccentOrange : s.PartRubber), 0.0028f, a, a + f * 0.035f, new Vector3(Mathf.Lerp(a.x, e.x, 0.55f), low, Mathf.Lerp(a.z, e.z, 0.55f)) + f * 0.06f, e + Vector3.up * 0.03f, e);
                }
            }

            public void Tick(float t)
            {
                if (!_wired) Wire();
                foreach (var s in _spin) s.Tick(t);
                if (_button != null) _button.localPosition = _m.Original(_button).p + Vector3.down * (0.1f * FieldStage.Ease(FieldStage.StopAt - 0.12f, FieldStage.StopAt, t)); // 押すと下がったまま止まる
                if (_needle == null) return;
                // 目盛りは +50°（0）から −50°。赤い線（−28° より右）が、決められた電流の 1 倍から
                float on = t < 0.8f ? 0f : t < _stop ? 1f - Mathf.Exp(-(t - 0.8f) * 6f) * Mathf.Cos((t - 0.8f) * 14f) : Mathf.Exp(-(t - _stop) * 7f);
                float deg = Mathf.Lerp(50f, -28f, _level * on) + (on > 0.5f ? 0.8f * Mathf.Sin(t * 21f) : 0f);
                _needle.localRotation = _meter.transform.localRotation * Quaternion.Euler(0f, 0f, Mathf.Max(-52f, deg));
            }

            public void Finish() { }
        }

        // ================= 音をさえぎる：スピーカーから広がる音の輪が、発明を過ぎると弱くなる =================
        sealed class HushFx : IFx
        {
            readonly LabMotion _m; readonly Dots _dots; readonly float _pass; readonly Vector3 _from;
            const int Rings = 7, Per = 26;

            public HushFx(LabMotion m)
            {
                _m = m;
                _pass = Mathf.Clamp01(Mathf.Pow(10f, -m.Metric("reductionDb", 0f) / 20f));
                _from = new Vector3(-1.65f, 1.02f, m.Spot.Placed ? m.Spot.At.z : 0.1f);
                var s = m.Prim(PrimitiveType.Cube, "Speaker", new Vector3(_from.x, 0.65f, _from.z), new Vector3(0.34f, 1.3f, 0.32f), m.Mat(a => a.DarkMetal));
                s.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                _dots = new Dots(m._props, m.Soft, Rings * Per, false);
            }

            public void Tick(float t)
            {
                _dots.Clear();
                var wb = WorldBounds(_m._view.transform);
                float stop = _m.Local(wb.center).x - _from.x, reach = stop + 0.75f, y1 = _m.Spot.Placed ? 1.35f : _m.Local(wb.center).y;
                var tone = _m._assets != null ? new Color(0.98f, 0.62f, 0.2f) : Color.white;
                for (int r = 0; r < Rings; r++)
                {
                    float s = Frac(t * 0.55f + (float)r / Rings) * reach;
                    if (s > t * 1.4f) continue;
                    float k = s > stop ? _pass : 1f, a = 0.75f * (1f - 0.35f * s / reach) * Mathf.Clamp01(s / 0.15f) * Mathf.Clamp(k, 0.05f, 1f) * Mathf.Clamp01((reach - s) / 0.15f), rad = 0.1f + 0.17f * s;
                    for (int i = 0; i < Per; i++)
                    {
                        float ang = i * Mathf.PI * 2f / Per;
                        _dots.Add(new Vector3(_from.x + 0.17f + s, Mathf.Lerp(_from.y, y1, s / reach) + Mathf.Sin(ang) * rad, _from.z + Mathf.Cos(ang) * rad), 0.028f, new Color(tone.r, tone.g, tone.b, a));
                    }
                }
                _dots.Commit();
            }

            public void Finish() { _dots.Clear(); _dots.Commit(); }
        }

        // ================= 洗って乾かす：ドラムの回転、しずく、風で揺れる洗濯物 =================
        sealed class LaundryFx : IFx
        {
            readonly LabMotion _m; readonly Dots _dots; readonly List<IFx> _spin = new List<IFx>(); readonly Transform _drum;
            readonly List<(Transform t, float at)> _shirts = new List<(Transform, float)>(); readonly float _air; readonly bool _wash;

            public LaundryFx(LabMotion m, InventionDna dna, ExperimentPlan plan)
            {
                _m = m;
                _air = dna.GetParameter("dry", "airSpeed", 0f); _wash = dna.FindBehavior("wash") != null;
                foreach (var p in dna.Parts.Where(p => p.Type == "rotary_drum")) { var t = m.Part(p.Id); if (t == null) continue; _drum = t; _spin.Add(new TurnFx(m, t, Vector3.up, Vector3.zero, 260f, 0.3f, m._dur, 5f)); }
                _spin.Add(new SpinChildrenFx(m, dna.Parts.Where(p => p.Type == "fan"), new[] { "BLADE", "HUB", "FAN" }, Vector3.up, 900f, 2f, m._dur));
                _dots = new Dots(m._props, m._assets != null && m._assets.RainDrop != null ? m._assets.RainDrop : m.Soft, 60, true);
                // 干す所：物干しざお、無ければハンガー
                var rod = dna.Parts.FirstOrDefault(p => p.Type == "drying_rod"); var hang = dna.Parts.Where(p => p.Type == "hanger").ToList();
                if (rod == null && hang.Count == 0) return;
                float low = dna.Parts.Min(p => p.Position.y - LayoutFixer.Half(p).y), baseY = m.Spot.Placed ? m.Spot.BaseY - low : 0f;
                var spots = new List<(Vector3 at, float w)>();
                if (rod != null)
                {
                    var h = LayoutFixer.Half(rod); bool x = h.x >= h.z; float span = 2f * Mathf.Max(h.x, h.z);
                    // さおの下で、いちばん高い部品までの長さに合わせた大きさの服にする
                    float under = dna.Parts.Where(p => p != rod && p.Type != "frame" && Mathf.Abs((x ? p.Position.z - rod.Position.z : p.Position.x - rod.Position.x)) < (x ? LayoutFixer.Half(p).z : LayoutFixer.Half(p).x) + 0.03f)
                        .Select(p => p.Position.y + LayoutFixer.Half(p).y).DefaultIfEmpty(low).Max();
                    float tall = Mathf.Clamp(rod.Position.y - Mathf.Min(under, rod.Position.y - 0.18f) - 0.03f, 0.16f, 0.6f), w = tall * 0.64f / 0.62f;
                    int n = Mathf.Clamp(Mathf.FloorToInt((span + 0.02f) / (w + 0.02f)), 1, 4);
                    for (int i = 0; i < n; i++) { float o = (i - (n - 1) * 0.5f) * Mathf.Min(span / n, w + 0.06f); spots.Add((rod.Position + new Vector3(x ? o : 0f, -tall * 0.5f + 0.01f, x ? 0f : o), w)); }
                }
                else foreach (var g in hang.Take(3)) { float w = Mathf.Max(0.2f, 2f * Mathf.Max(LayoutFixer.Half(g).x, LayoutFixer.Half(g).z)) * 1.25f; spots.Add((g.Position + Vector3.down * (w * 0.62f / 0.64f * 0.5f - 0.02f), w)); }
                var colors = new[] { new Color(0.80f, 0.81f, 0.82f), new Color(0.40f, 0.58f, 0.74f), new Color(0.82f, 0.64f, 0.38f), new Color(0.56f, 0.68f, 0.54f) };
                for (int i = 0; i < spots.Count; i++)
                {
                    var (at, w) = spots[i];
                    var go = m.Prim(PrimitiveType.Cube, "Shirt", Vector3.zero, new Vector3(w, w * 0.62f / 0.64f, w * 0.06f / 0.64f), m.Mat(a => a.PartFabric));
                    Tint(go, colors[i % colors.Length]);
                    // 上の辺（つるす所）を軸に揺らす
                    var pv = new GameObject("ShirtPivot").transform; pv.SetParent(m._props, false);
                    var local = at + Vector3.up * (w * 0.62f / 0.64f * 0.5f);
                    pv.localPosition = m.Spot.Placed ? m.Spot.P(local.x, baseY + local.y, local.z) : local; pv.localRotation = m.Spot.Placed ? m.Spot.Rot : Quaternion.identity;
                    go.transform.SetParent(pv, false); go.transform.localPosition = Vector3.down * (w * 0.62f / 0.64f * 0.5f); go.transform.localRotation = Quaternion.identity;
                    _shirts.Add((pv, FieldStage.ShirtAt(i, _wash)));
                    pv.gameObject.SetActive(false);
                }
            }

            public void Tick(float t)
            {
                foreach (var s in _spin) s.Tick(t);
                for (int i = 0; i < _shirts.Count; i++)
                {
                    var (s, at) = _shirts[i];
                    s.gameObject.SetActive(t >= at);
                    float amp = Mathf.Clamp(5f + 6f * _air, 4f, 26f), lean = Mathf.Clamp(5f * _air, 0f, 18f);
                    s.localRotation = (_m.Spot.Placed ? _m.Spot.Rot : Quaternion.identity) * Quaternion.Euler(-(lean + amp * 0.5f * Mathf.Sin(t * (2.2f + 0.5f * _air) + i * 0.9f)), 2.5f * Mathf.Sin(t * 1.7f + i), 0f);
                }
                _dots.Clear();
                if (_drum != null && _wash)
                {
                    var b = WorldBounds(_drum); var c = _m.Local(b.center); float r = 0.34f * Mathf.Min(b.size.y, Mathf.Max(b.size.x, b.size.z)), floor = _m.Local(b.min).y;
                    for (int i = 0; i < 40; i++)
                    {
                        float u = Frac(t * 1.3f + Hash(i, 1)), a = Hash(i, 2) * Mathf.PI * 2f;
                        var from = c + _m.Spot.Rot * new Vector3((Hash(i, 3) - 0.5f) * b.size.x * 0.5f, Mathf.Sin(a) * r, Mathf.Cos(a) * r * 0.9f);
                        _dots.Add(new Vector3(from.x, Mathf.Max(floor, from.y - 0.5f * 2.5f * u * u * 0.2f), from.z), 0.008f, Water, Vector3.down * 0.02f);
                    }
                }
                _dots.Commit();
            }

            public void Finish() { _dots.Clear(); _dots.Commit(); }
        }

        // ================= 留守のあいだ世話をする：鉢植え・猫・水のしずく =================
        sealed class AwayFx : IFx
        {
            readonly LabMotion _m; readonly Dots _dots; readonly List<(Transform t, Vector3 s)> _plants = new List<(Transform, Vector3)>(); readonly Transform _cat; readonly Quaternion _catRot;
            readonly float _water; readonly List<Vector3> _roots = new List<Vector3>();

            public AwayFx(LabMotion m, InventionDna dna, ExperimentPlan plan)
            {
                _m = m;
                _water = m.Metric("waterDaysRatio", 1f);
                bool green = dna.FindBehavior("grow") != null || dna.Parts.Any(p => p.Type == "potting_soil" || p.Type == "hydro_tray" || p.Type == "planter" || p.Type == "sprinkler" || p.Type == "greenhouse_cover");
                bool animal = dna.Parts.Any(p => p.Type == "pet_bowl" || p.Type == "hopper" || p.Type == "pet_collar" || p.Type == "pet_leash" || p.Type == "perch");
                if (green)
                {
                    int n = Mathf.Clamp(Mathf.RoundToInt(plan.Get("away", "plants")), 0, 6);
                    float low = dna.Parts.Min(p => p.Position.y - LayoutFixer.Half(p).y);
                    var bed = dna.Parts.FirstOrDefault(p => p.Type == "hydro_tray" || p.Type == "planter" || p.Type == "potting_soil");
                    var cover = dna.Parts.FirstOrDefault(p => p.Type == "greenhouse_cover");
                    if (bed != null)
                    {
                        // 苗床の上に、小さな株を並べる
                        var h = LayoutFixer.Half(bed); float top = bed.Position.y + h.y, tall = cover != null ? Mathf.Clamp(cover.Position.y + LayoutFixer.Half(cover).y - top - 0.03f, 0.08f, 0.3f) : 0.24f;
                        int cols = h.x >= h.z ? Mathf.Min(n, 3) : Mathf.Min(n, 2);
                        for (int i = 0; i < n; i++)
                        {
                            int rows = Mathf.CeilToInt((float)n / Mathf.Max(1, cols));
                            float x = bed.Position.x + ((i % cols + 0.5f) / cols - 0.5f) * 2f * h.x * 0.86f, z = bed.Position.z + ((i / cols + 0.5f) / rows - 0.5f) * 2f * h.z * 0.8f;
                            float s = tall * (0.8f + 0.2f * Hash(i, 4));
                            Plant(new Vector3(x, m.Spot.BaseY + top - low - s * 0.18f, z), s, i);
                        }
                    }
                    else for (int i = 0; i < n; i++) Plant(new Vector3((i - (n - 1) * 0.5f) * 0.36f, 0f, m.DeviceSize.z * 0.5f + 0.3f), 0.42f, i);
                }
                if (animal && plan.Get("away", "petKg") > 0f)
                {
                    // 猫はいつも同じ見た目（重さに合わせて少しだけ大きさを変える）。器の前に座り、器のほうを向く
                    float k = Mathf.Clamp(Mathf.Pow(plan.Get("away", "petKg") / 4f, 1f / 3f), 0.7f, 1.3f);
                    var bowl = dna.Parts.FirstOrDefault(p => p.Type == "pet_bowl"); float bx = bowl != null ? bowl.Position.x : 0f, bz = bowl != null ? bowl.Position.z + LayoutFixer.Half(bowl).z : m.DeviceSize.z * 0.5f;
                    _cat = m.Put(PrimitiveType.Cube, "Cat", bx, 0.2f * k, Mathf.Max(bz, m.DeviceSize.z * 0.5f) + 0.24f * k, new Vector3(0.21f, 0.4f, 0.33f) * k, m.Mat(a => a.PartFoam), 180f).transform;
                    _catRot = _cat.localRotation;
                }
                _dots = new Dots(m._props, m._assets != null && m._assets.RainDrop != null ? m._assets.RainDrop : m.Soft, 40, true);
            }

            void Plant(Vector3 at, float tall, int i)
            {
                var go = _m.Put(PrimitiveType.Cylinder, "PlantPot", at.x, at.y + tall * 0.5f, at.z, new Vector3(tall * 0.65f, tall, tall * 0.65f), _m.Mat(a => a.AccentOrange), i * 77f);
                _plants.Add((go.transform, go.transform.localScale));
                _roots.Add(_m.Spot.P(at.x, at.y + tall * 0.42f, at.z));
            }

            public void Tick(float t)
            {
                // 水が留守の日数もたないときは、最後のほうで葉が低くなる
                float dry = _water < 1f ? FieldStage.Ease(3.5f + 4f * _water, 8.5f, t) * 0.32f : 0f, grow = _water >= 1f ? 0.1f * FieldStage.Ease(1.5f, 8f, t) : 0f;
                foreach (var (p, s) in _plants) p.localScale = new Vector3(s.x * (1f + 0.4f * grow), s.y * (1f - dry + grow), s.z * (1f + 0.4f * grow));
                if (_cat != null)
                {
                    float nod = FieldStage.Pulse(Mathf.Repeat(t, 4f), 1.4f, 2.0f, 3.0f, 3.5f);
                    _cat.localRotation = _catRot * Quaternion.Euler(9f * nod, 4f * Mathf.Sin(t * 0.9f), 0f);
                }
                _dots.Clear();
                if (_water >= 1f || t < 3.5f + 4f * _water)
                    for (int i = 0; i < _roots.Count * 4; i++)
                    {
                        float u = Frac(t * 0.8f + Hash(i, 2));
                        var r = _roots[i % _roots.Count];
                        _dots.Add(r + new Vector3((Hash(i, 3) - 0.5f) * 0.05f, 0.09f * (1f - u * u), (Hash(i, 4) - 0.5f) * 0.05f), 0.007f, Water, Vector3.down * 0.02f);
                    }
                _dots.Commit();
            }

            public void Finish() { _dots.Clear(); _dots.Commit(); }
        }

        // ================= 鳴らす・遊ぶ：下がる鍵盤と音の輪、はずむボール、ゆれる座面 =================
        sealed class PlayFx : IFx
        {
            readonly LabMotion _m; readonly Dots _dots; readonly Transform _tone, _ball, _swing; readonly List<Transform> _keys = new List<Transform>(); readonly float _beat, _vol; readonly Transform[] _ropes = new Transform[2];
            readonly Vector3 _hang; readonly float _seatHalf;

            public PlayFx(LabMotion m, InventionDna dna, ExperimentPlan plan)
            {
                _m = m;
                _beat = FieldStage.BeatSec(plan);
                var tone = dna.FindPart(dna.FindBehavior("play_tone")?.TargetPart ?? "");
                _tone = tone != null ? m.Part(tone.Id) : null; _vol = Mathf.InverseLerp(20f, 80f, m.Metric("toneDb", 50f));
                if (_tone != null && tone.Type == "keyboard_keys")
                    for (char c = 'A'; c <= 'H'; c++) { var k = _tone.Find("KEY" + c); if (k != null) { m.Save(k); _keys.Add(k); } }
                var ball = dna.Parts.FirstOrDefault(p => p.Type == "ball");
                if (ball != null && dna.Parts.Count <= 3) { _ball = m._view.transform; m.Save(_ball); }
                var sw = dna.Parts.FirstOrDefault(p => p.Type == "swing_seat");
                if (sw != null && m.Spot.Placed)
                {
                    // 座面をつるす枠（実験の台）：高さ 2 m の梁から 2 本のロープ
                    _swing = m._view.transform; m.Save(_swing); _seatHalf = Mathf.Max(0.15f, LayoutFixer.Half(sw).x);
                    _hang = m.Spot.P(0f, 2f, 0f);
                    var dark = m.Mat(a => a.DarkMetal);
                    foreach (float s in new[] { -1f, 1f }) m.Put(PrimitiveType.Cylinder, "HoistPost", s * (_seatHalf + 0.32f), 1f, 0f, new Vector3(0.06f, 2f, 0.06f), dark);
                    m.Put(PrimitiveType.Cube, "HoistBeam", 0f, 2f, 0f, new Vector3(_seatHalf * 2f + 0.74f, 0.05f, 0.08f), dark);
                    for (int i = 0; i < 2; i++) _ropes[i] = m.Prim(PrimitiveType.Cylinder, "HoistRope", _hang, new Vector3(0.012f, 0.1f, 0.012f), dark).transform;
                }
                _dots = new Dots(m._props, m.Soft, 96, false);
            }

            public void Tick(float t)
            {
                float u = t / _beat; int beat = Mathf.FloorToInt(u); float f = u - beat; bool on = t > 0.6f && t < _m._dur - 0.4f;
                int note = FieldStage.Note(beat);
                for (int i = 0; i < _keys.Count; i++)
                {
                    float down = on && i == note % _keys.Count ? FieldStage.Pulse(f, 0.0f, 0.12f, 0.5f, 0.75f) : 0f;
                    var o = _m.Original(_keys[i]);
                    _keys[i].localPosition = o.p + Vector3.down * (0.13f * down);        // 鍵の高さの 13%
                }
                if (_ball != null)
                {
                    // 置いた場所の上で、つくたびにはずむ
                    _ball.position += Vector3.up * (0.3f * Mathf.Abs(Mathf.Sin(Mathf.PI * t / Mathf.Max(0.5f, _beat))));
                    _ball.rotation *= Quaternion.Euler(0f, t * 60f, 0f);
                }
                if (_swing != null)
                {
                    var q = _m.Spot.Rot * Quaternion.Euler(16f * Mathf.Clamp01(t / 2f) * Mathf.Sin(t * 2.2f), 0f, 0f);
                    var seat = _hang + q * new Vector3(0f, -1.5f, 0f);
                    _swing.position = _m._props.TransformPoint(seat); _swing.rotation = _m._props.rotation * q;
                    for (int i = 0; i < 2; i++)
                    {
                        float s = i == 0 ? -1f : 1f; Vector3 a = _hang + _m.Spot.Rot * new Vector3(s * _seatHalf, 0f, 0f), b = seat + q * new Vector3(s * _seatHalf * 0.96f, 0f, 0f), d = b - a;
                        _ropes[i].localPosition = (a + b) * 0.5f; _ropes[i].localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized); _ropes[i].localScale = new Vector3(0.012f, d.magnitude * 0.5f, 0.012f);
                    }
                }
                _dots.Clear();
                if (_tone != null && on)
                {
                    // 鳴らした所から広がる音の輪（大きい音ほど濃く、広い）
                    var b = WorldBounds(_tone); var c = _m.Local(b.center); c.y = _m.Local(b.max).y;
                    for (int r = 0; r < 4; r++)
                    {
                        float age = (f + r) * _beat, k = age / (4f * _beat);
                        if (beat - r < 1) continue;
                        float x = _keys.Count > 0 ? (FieldStage.Note(beat - r) % _keys.Count + 0.5f) / _keys.Count - 0.5f : 0f;
                        var o = c + _m.Spot.Rot * new Vector3(-x * b.size.x * 0.8f, 0f, 0f) + Vector3.up * (0.03f + 0.34f * k);
                        float rad = 0.025f + (0.07f + 0.14f * _vol) * k;
                        for (int i = 0; i < 24; i++)
                        {
                            float a = i * Mathf.PI / 12f;
                            _dots.Add(o + new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad), 0.013f, new Color(0.98f, 0.66f, 0.25f, (0.3f + 0.6f * _vol) * (1f - k)));
                        }
                    }
                }
                _dots.Commit();
            }

            public void Finish() { _dots.Clear(); _dots.Commit(); }
        }
    }
}

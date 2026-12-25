using System.Collections.Generic;
using ImpossibleLab.Core;
using UnityEngine;

namespace ImpossibleLab
{
    /// <summary>
    /// 部品の形のメッシュ（FormMesher）。組み立てるときに作る DNA の形（ドーム・円すい・輪）と、
    /// 形の仕上げ（見た目のみ。DNA の形・実験の計算・当たり判定は変えない）。
    /// ・薄い円柱の覆い → 傘のドーム。部品の Transform の大きさ（展開の動きで半径が変わる）に合わせて伸び縮みするよう、部品の座標で作る。
    /// ・傘の中棒と受け骨（CanopyMast）。
    /// </summary>
    public static class ProductForm
    {
        /// <summary>切り替え（見比べ用）。</summary>
        public static bool Enabled = true;

        static readonly Dictionary<string, Mesh> _cache = new Dictionary<string, Mesh>();
        const int CacheLimit = 64;

        /// <summary>組み立てるときに作る形（ドーム・円すい・輪）のメッシュ。部品の Transform の大きさ（size）を掛けると実寸になる。</summary>
        public static Mesh MadeShapeMesh(string shape, Vector3 size)
        {
            string key = $"{shape}|{size.x:F4}|{size.y:F4}|{size.z:F4}";
            if (_cache.TryGetValue(key, out var hit) && hit != null) return hit;
            var m = FormMesher.MadeShape(shape, size);
            var mesh = new Mesh { name = "Shape_" + shape };
            mesh.SetVertices(m.Vertices);
            mesh.SetNormals(m.Normals);
            mesh.SetTriangles(m.Triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            if (_cache.Count >= CacheLimit) _cache.Clear();
            _cache[key] = mesh;
            return mesh;
        }

        /// <summary>形を差し替えた部品の ID（確かめ用）。</summary>
        public static List<string> Apply(InventionView view, InventionDna dna, LabAssets assets = null)
        {
            var ids = new List<string>();
            if (!Enabled || view == null || dna == null) return ids;
            foreach (var plan in CanopyMast.Plans(dna)) AddMast(view, plan, assets);
            AddSkirt(view, dna, assets);
            var kit = PartKitLibrary.Find(assets, "canopy", "dome"); // CAD で作った傘布（8枚の布・縁・骨。D-103）
            foreach (var p in dna.Parts)
            {
                if (!FormMesher.IsDomeCanopy(p) || !view.Parts.TryGetValue(p.Id, out var t)) continue;
                var mf = t.GetComponent<MeshFilter>();
                if (mf == null) continue;
                // 部品の Transform は (直径, 厚さ/2, 直径)（円柱の基準は高さ 2。雨よけは機能の半径で直径を決め直す）。
                // 今の大きさの実寸で作って部品の座標に直す（あとで展開の動きで大きさが変わっても、同じ形のまま伸び縮みする）
                var s = t.localScale;
                if (Mathf.Abs(s.x) < 1e-5f || Mathf.Abs(s.y) < 1e-5f || Mathf.Abs(s.z) < 1e-5f) continue;
                float radius = Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z)) * 0.5f, thick = Mathf.Abs(s.y) * 2f;
                float height = FormMesher.DomeHeight(radius);
                if (kit != null && kit.Fit != null && UseKit(t, mf, kit, s, thick, height)) { ids.Add(p.Id); continue; }
                string key = $"dome|{s.x:F4}|{s.y:F4}|{s.z:F4}";
                if (!_cache.TryGetValue(key, out var mesh) || mesh == null)
                {
                    var d = FormMesher.Dome(radius, thick, height);
                    var verts = new Vector3[d.Vertices.Count];
                    var normals = new Vector3[d.Vertices.Count];
                    var inv = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
                    for (int i = 0; i < verts.Length; i++)
                    {
                        verts[i] = Vector3.Scale(d.Vertices[i], inv);
                        normals[i] = Vector3.Scale(d.Normals[i], s).normalized;
                    }
                    mesh = new Mesh { name = "Dome_" + p.Id };
                    mesh.vertices = verts;
                    mesh.normals = normals;
                    mesh.SetTriangles(d.Triangles, 0);
                    mesh.RecalculateBounds();
                    mesh.RecalculateTangents();
                    if (_cache.Count >= CacheLimit) _cache.Clear();
                    _cache[key] = mesh;
                }
                mf.sharedMesh = mesh;
                // キットの飾り（縁など平らな円盤の形のもの）は、ドームの縁と合わないので隠す
                foreach (Transform child in t)
                    if (child.GetComponent<MeshRenderer>() is MeshRenderer r && child.name != "LensGlow") r.enabled = false;
                ids.Add(p.Id);
            }
            return ids;
        }

        /// <summary>傘布のキットを、縁が円盤の縁の高さ・中央が height だけ盛り上がる大きさで入れる。飾り（縁・骨・石突き）は同じ名前の子に入れる。</summary>
        static bool UseKit(Transform t, MeshFilter body, PartKitLibrary.Entry kit, Vector3 s, float thick, float height)
        {
            var into = new List<(MeshFilter mf, Mesh mesh)> { (body, kit.Mesh) };
            foreach (var x in kit.Extras)
            {
                var child = t.Find(x.Name);
                var mf = child != null ? child.GetComponent<MeshFilter>() : null;
                if (mf == null) return false;
                into.Add((mf, x.Mesh));
            }
            foreach (var (_, mesh) in into) if (mesh == null || !mesh.isReadable) return false;
            foreach (var (mf, src) in into) mf.sharedMesh = Raised(src, s, thick, height);
            return true;
        }

        /// <summary>傘のキット（高さ 1）を、円柱の部品の座標（大きさ s）で、縁が円盤の縁・中央が height だけ高い大きさにしたもの。</summary>
        static Mesh Raised(Mesh src, Vector3 s, float thick, float height)
        {
            string key = $"canopy|{src.name}|{s.x:F4}|{s.y:F4}|{s.z:F4}";
            if (_cache.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            float tall = height + thick;
            mesh = Object.Instantiate(src);
            mesh.name = src.name + "_dome";
            var v = src.vertices; var n = src.normals;
            for (int i = 0; i < v.Length; i++) v[i].y = (v[i].y * tall + height * 0.5f) / s.y;
            for (int i = 0; i < n.Length; i++) n[i] = new Vector3(n[i].x, n[i].y * s.y / tall, n[i].z).normalized;
            mesh.vertices = v;
            mesh.normals = n;
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            if (_cache.Count >= CacheLimit) _cache.Clear();
            _cache[key] = mesh;
            return mesh;
        }

        /// <summary>傘の中棒と受け骨（CanopyMast）。受け骨は布の部品の子にして一緒に開閉させ、中棒は太さが変わらないよう発明の根元に置く。</summary>
        static void AddMast(InventionView view, CanopyMast.Plan plan, LabAssets assets)
        {
            if (!view.Parts.TryGetValue(plan.Canopy, out var cloth)) return;
            var struts = PartKitLibrary.Find(assets, "canopy", "mast");
            var pole = PartKitLibrary.Find(assets, "canopy", plan.Rod ? "rod" : "pole");
            var spec = view.Dna.Parts.Find(p => p.Id == plan.Canopy);
            if (plan.Struts && struts != null && struts.Mesh.isReadable)
            {
                bool flat = FormMesher.IsDomeCanopy(spec);
                var s = cloth.localScale;
                float height = FormMesher.DomeHeight(Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z)) * 0.5f);
                Pieces(cloth, struts, m => flat ? Raised(m, s, Mathf.Abs(s.y) * 2f, height) : m, "Mast");
            }
            if (!plan.HasPole || pole == null || pole.Fit == null) return;
            var go = new GameObject("Mast_" + plan.Canopy);
            go.transform.SetParent(view.transform, false);
            go.transform.localPosition = (plan.Bottom + plan.Top) * 0.5f;
            float wide = plan.Diameter * pole.Fit.Design.x / (plan.Rod ? 0.017f : 0.018f);
            go.transform.localScale = new Vector3(wide, plan.Top.y - plan.Bottom.y, wide);
            Pieces(go.transform, pole, m => ProductLook.Sized(m, go.transform.localScale, false, pole.Fit), "Mast");
            view.Masts[plan.Canopy] = go;
        }

        /// <summary>雨よけの横の覆い（RainShieldBehavior が作る円柱）を、傘の縁に沿って下がる布に替える。</summary>
        static void AddSkirt(InventionView view, InventionDna dna, LabAssets assets)
        {
            var shield = view.GetComponent<RainShieldBehavior>();
            var spec = shield == null ? null : dna.Parts.Find(p => p.Id == dna.FindBehavior("rain_shield")?.TargetPart);
            var kit = PartKitLibrary.Find(assets, "canopy", "skirt");
            if (spec == null || !CanopyMast.LooksDome(spec) || kit == null || kit.Fit == null) return;
            var t = shield.UseHem(CanopyMast.Hem(spec, shield.Radius));
            if (t == null) return;
            var body = t.GetComponent<MeshRenderer>();
            Pieces(t, kit, m => ProductLook.Sized(m, t.localScale, false, kit.Fit), "Skirt");
            var cloth = t.Find("Skirt").GetComponent<MeshRenderer>();
            cloth.sharedMaterial = body.sharedMaterial;
            var mpb = new MaterialPropertyBlock();
            view.Parts[spec.Id].GetComponent<Renderer>().GetPropertyBlock(mpb);
            cloth.SetPropertyBlock(mpb);
            body.enabled = false;
        }

        static void Pieces(Transform parent, PartKitLibrary.Entry kit, System.Func<Mesh, Mesh> fit, string name)
        {
            void Add(string n, Mesh mesh, Material mat)
            {
                var g = new GameObject(n);
                g.transform.SetParent(parent, false);
                g.AddComponent<MeshFilter>().sharedMesh = fit(mesh);
                g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            Add(name, kit.Mesh, kit.Material);
            foreach (var x in kit.Extras) Add(name + "_" + x.Name, x.Mesh, x.Material);
        }
    }
}

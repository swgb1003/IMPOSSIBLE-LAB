using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ImpossibleLab.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace ImpossibleLab
{
    /// <summary>
    /// 確かめ用：品番を 1 つずつ組み立てて撮り、一覧の画像にする（アプリと同じ組み立て・素材・陰り）。
    /// 起動は Editor の PartGalleryRunner（-ilabGallery）。画像は Logs/verify/parts/page-N.png、並びは index.json。
    /// Samples のときは見本の発明を 4 方向から撮る（部品のすき間・浮きを見るため。Logs/verify/samples/&lt;見本&gt;.png）。
    /// </summary>
    public sealed class PartGallery : MonoBehaviour
    {
        public LabAssets Assets;
        public string OutputDir;
        public bool Samples;
        /// <summary>見本の代わりに撮る発明の DNA（*.json）のフォルダ（AI の設計の確認用）。空なら見本。</summary>
        public string SamplesDir;
        /// <summary>サイトの入口に載せる1枚を大きく撮る見本の名前（null なら撮らない）。</summary>
        public string HeroName;
        /// <summary>品番ではなく部品キットの形を大きく撮る（カンマ区切りの名前の一部。空文字は全部、null は撮らない）。</summary>
        public string Kits;
        public static bool Finished;
        public static int ExitCode;

        const int Cell = 220, Cols = 10, Rows = 6;

        internal static InventionDna OnePart(PartModelInfo m)
        {
            var dna = new InventionDna { Id = "gallery", Name = "見本", Purpose = "品番の見本", Mount = "fixed" };
            dna.Tags.Add("daily");
            dna.Parts.Add(new PartSpec { Id = "p", Type = m.Type, Shape = m.Shape, Scale = m.Size, Model = m.Id });
            dna.FunctionMap.Add(new FunctionNeed { Need = "見本", Status = "unverifiable", Note = "見本の部品" });
            return dna;
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(OutputDir);
            // 周りの明るさと映り込み：アプリと同じ研究所の光（D-105）。無いときは、明るい空から作る（背景は暗いまま）
            RenderSettings.skybox = new Material(Shader.Find("Skybox/Procedural"));
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1.1f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            DynamicGI.UpdateEnvironment();
            var light = new GameObject("Key").AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.3f; light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            if (Assets != null && Assets.HubEnv != null)
            {
                Assets.HubEnv.Apply(new Vector3(0f, -1.3f, 0f));      // 発明台の上に置いたときの光
                light.intensity = 0.55f; light.color = new Color(1f, 0.96f, 0.90f); light.shadowStrength = 0.8f;
                light.transform.rotation = Quaternion.Euler(52f, 150f, 0f);     // 撮る側（部品の前＝+Z）の左上から
            }
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.085f, 0.1f);
            cam.fieldOfView = 24f; cam.nearClipPlane = 0.001f; cam.farClipPlane = 50f;
            var rt = new RenderTexture(Cell, Cell, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;

            var builder = new InventionBuilder(Assets);
            if (Kits != null) { yield return ShootKits(builder); yield break; }
            if (Samples && HeroName != null) { yield return ShootHero(builder, light); yield break; }
            if (Samples) { yield return ShootSamples(builder, light); yield break; }
            var models = PartModels.All;
            var index = new JArray();
            int perPage = Cols * Rows, pages = (models.Count + perPage - 1) / perPage, fails = 0;
            for (int page = 0; page < pages; page++)
            {
                var sheet = new Texture2D(Cell * Cols, Cell * Rows, TextureFormat.RGB24, false);
                var fill = new Color32[sheet.width * sheet.height];
                for (int i = 0; i < fill.Length; i++) fill[i] = new Color32(18, 22, 26, 255);
                sheet.SetPixels32(fill);
                for (int k = 0; k < perPage; k++)
                {
                    int n = page * perPage + k;
                    if (n >= models.Count) break;
                    var m = models[n];
                    var built = builder.Build(OnePart(m), transform);
                    if (built.View == null) { fails++; Debug.LogWarning($"[ILAB_GALLERY] FAIL {m.Id}: {string.Join(" / ", built.Warnings)}"); continue; }
                    yield return null;
                    var b = new Bounds();
                    bool first = true;
                    foreach (var r in built.View.GetComponentsInChildren<Renderer>())
                    {
                        if (!r.enabled) continue;
                        if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
                    }
                    float radius = Mathf.Max(0.004f, b.extents.magnitude);
                    // 前（+Z）の右上から見る
                    float yaw = 30f * Mathf.Deg2Rad, pitch = 26f * Mathf.Deg2Rad;
                    var off = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
                    cam.transform.position = b.center + off * (radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.08f);
                    cam.transform.LookAt(b.center);
                    cam.Render();
                    RenderTexture.active = rt;
                    int col = k % Cols, row = k / Cols;
                    sheet.ReadPixels(new Rect(0, 0, Cell, Cell), col * Cell, (Rows - 1 - row) * Cell);
                    RenderTexture.active = null;
                    index.Add(new JObject { ["id"] = m.Id, ["page"] = page, ["col"] = col, ["row"] = row });
                    Destroy(built.View.gameObject);
                }
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(OutputDir, $"page-{page + 1}.png"), sheet.EncodeToPNG());
                Destroy(sheet);
            }
            File.WriteAllText(Path.Combine(OutputDir, "index.json"), new JObject { ["cell"] = Cell, ["cols"] = Cols, ["rows"] = Rows, ["items"] = index }.ToString());
            Debug.Log($"[ILAB_GALLERY] {models.Count} models, {pages} pages, {fails} failed");
            ExitCode = fails == 0 ? 0 : 1;
            Finished = true;
        }

        /// <summary>
        /// CAD で作った部品キットの形を、1つずつ右前の上から大きく撮って一覧にする（Logs/verify/kits/kits-N.png）。
        /// 品番のある形はその中で設計に一番近い大きさの品番、無い形は設計の大きさで組み立てる。
        /// </summary>
        IEnumerator ShootKits(InventionBuilder builder)
        {
            const int Big = 400, NCols = 5, NRows = 4;
            var cam = GameObject.Find("Cam").GetComponent<Camera>();
            var rt = new RenderTexture(Big, Big, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            cam.targetTexture = rt;
            var fits = KitFit.Parse(Resources.Load<TextAsset>(KitFit.ResourcePath).text);
            var want = Kits.Split(',').Where(x => x.Length > 0).ToList();
            var keys = PartKitLibrary.Keys(Assets).Where(k => want.Count == 0 ? fits.ContainsKey(k) : want.Any(w => k.Contains(w))).OrderBy(k => k).ToList();
            int per = NCols * NRows, fails = 0, total = 0;
            for (int page = 0; page * per < keys.Count; page++)
            {
                var sheet = new Texture2D(Big * NCols, Big * NRows, TextureFormat.RGB24, false);
                var fill = new Color32[sheet.width * sheet.height];
                for (int i = 0; i < fill.Length; i++) fill[i] = new Color32(18, 22, 26, 255);
                sheet.SetPixels32(fill);
                for (int k = 0; k < per && page * per + k < keys.Count; k++)
                {
                    string key = keys[page * per + k], bare = key.Substring(4), variant = "";
                    int at = bare.IndexOf('@');
                    if (at >= 0) bare = bare.Substring(0, at);
                    int dash = bare.IndexOf('-');
                    if (dash >= 0) { variant = bare.Substring(dash + 1); bare = bare.Substring(0, dash); }
                    int us = bare.LastIndexOf('_');
                    string type = bare.Substring(0, us), shape = bare.Substring(us + 1);
                    var size = fits.TryGetValue(key, out var fit) ? fit.Design : Vector3.one * 0.1f;
                    var model = PartModels.All.Where(m => m.Type == type && m.Shape == shape && PartKitLibrary.Find(Assets, type, shape, m.Variant, m.Id)?.Key == key)
                        .OrderBy(m => Mathf.Abs(Mathf.Log(m.Size.x * size.y / (m.Size.y * size.x))) + Mathf.Abs(Mathf.Log(m.Size.x * size.z / (m.Size.z * size.x)))).FirstOrDefault();
                    var dna = OnePart(model ?? new PartModelInfo { Id = "", Type = type == "any" ? "body" : type, Shape = shape, Size = size });
                    if (variant == "fanguard") dna.Parts.Add(new PartSpec { Id = "f", Type = "fan", Shape = "box", Scale = new Vector3(0.12f, 0.04f, 0.12f), Position = new Vector3(0, -0.03f, 0) });
                    // 実験の道具（KIT_prop_*）は、部品としてではなく、実験場に置くときと同じ作り方で、操作パネルの側から見る
                    bool prop = key.StartsWith("KIT_prop_", System.StringComparison.Ordinal);
                    GameObject shown;
                    if (prop) shown = LabProps.Sample(key, Assets, transform, size);
                    else
                    {
                        var built = builder.Build(dna, transform);
                        shown = built.View != null ? built.View.gameObject : null;
                        if (shown == null) Debug.LogWarning($"[ILAB_KITS] {string.Join(" / ", built.Warnings)}");
                    }
                    if (shown == null) { fails++; Debug.LogWarning($"[ILAB_KITS] FAIL {key}"); continue; }
                    yield return null;
                    var b = new Bounds(); bool first = true; int tris = 0;
                    foreach (var r in shown.GetComponentsInChildren<MeshRenderer>())
                    {
                        if (!r.enabled) continue;
                        if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
                        tris += (int)(r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3);
                    }
                    total += tris;
                    float radius = Mathf.Max(0.002f, b.extents.magnitude), yaw = (prop ? 148f : 32f) * Mathf.Deg2Rad, pitch = 28f * Mathf.Deg2Rad;
                    var off = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
                    cam.transform.position = b.center + off * (radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.98f);
                    cam.transform.LookAt(b.center);
                    cam.Render();
                    RenderTexture.active = rt;
                    sheet.ReadPixels(new Rect(0, 0, Big, Big), (k % NCols) * Big, (NRows - 1 - k / NCols) * Big);
                    RenderTexture.active = null;
                    Debug.Log($"[ILAB_KITS] {page + 1}-{k / NCols + 1}-{k % NCols + 1} {key} {model?.Id} {tris}");
                    Destroy(shown);
                }
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(OutputDir, $"kits-{page + 1}.png"), sheet.EncodeToPNG());
                Destroy(sheet);
            }
            Debug.Log($"[ILAB_KITS] {keys.Count} kits, {total} tris, {fails} failed");
            ExitCode = fails == 0 ? 0 : 1;
            Finished = true;
        }

        /// <summary>
        /// サイトの入口に載せる1枚：見本1件を右前の少し上から 1920×2400 で撮る。背景はサイトの板の色（#0e1519）、
        /// 床はサイトの板の色で影だけを受ける。縮小して JPEG にするのは proxy 側（画素の粗さが出ないよう大きく撮る）。
        /// </summary>
        IEnumerator ShootHero(InventionBuilder builder, Light light)
        {
            const int W = 1920, H = 2400; // サイトの枠（縦長）に合わせる
            var ta = Resources.Load<TextAsset>("ImpossibleLabSamples/" + HeroName);
            var parsed = ta != null ? DnaJson.Parse(ta.text) : null;
            if (parsed == null || !parsed.IsValid) { Debug.LogWarning("[ILAB_GALLERY] hero: no sample " + HeroName); ExitCode = 1; Finished = true; yield break; }
            var built = builder.Build(parsed.Dna, transform);
            if (built.View == null) { ExitCode = 1; Finished = true; yield break; }
            yield return null;
            var b = new Bounds(); bool first = true;
            foreach (var r in built.View.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            var bg = new Color(14f / 255f, 21f / 255f, 25f / 255f); // サイトの板の色（#0e1519）。地の黒と分けて、画像の枠が見えるように
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.position = new Vector3(b.center.x, b.min.y - 0.001f, b.center.z);
            floor.transform.localScale = Vector3.one * 3f;
            var fm = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(19f / 255f, 29f / 255f, 34f / 255f) };
            fm.SetFloat("_Smoothness", 0.25f);
            floor.GetComponent<Renderer>().sharedMaterial = fm;
            var cam = new GameObject("HeroCam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = bg;
            cam.fieldOfView = 24f; cam.nearClipPlane = 0.01f; cam.farClipPlane = 60f;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = bg;
            float radius = Mathf.Max(0.05f, b.extents.magnitude);
            float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.2f;
            RenderSettings.fogStartDistance = dist * 0.95f; RenderSettings.fogEndDistance = dist * 1.6f; // 床が奥で地の黒に溶ける
            float yaw = 32f * Mathf.Deg2Rad, pitch = 14f * Mathf.Deg2Rad;
            var off = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
            cam.transform.position = b.center + off * dist;
            cam.transform.LookAt(b.center);
            light.transform.rotation = Quaternion.Euler(50f, -40f, 0f);
            light.shadowStrength = 0.85f;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            cam.targetTexture = rt;
            QualitySettings.shadowDistance = dist * 3f;
            yield return null;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(OutputDir, "hero-" + HeroName + ".png"), tex.EncodeToPNG());
            Debug.Log("[ILAB_GALLERY] hero " + HeroName);
            ExitCode = 0; Finished = true;
        }

        /// <summary>見本の発明を、右前・右横・左後ろ・前の下から撮って 2×2 の 1 枚にする。</summary>
        IEnumerator ShootSamples(InventionBuilder builder, Light light)
        {
            const int Big = 640;
            var cam = new GameObject("SampleCam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.085f, 0.1f);
            cam.fieldOfView = 22f; cam.nearClipPlane = 0.001f; cam.farClipPlane = 50f;
            var rt = new RenderTexture(Big, Big, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var views = new (float yaw, float pitch)[] { (35f, 22f), (90f, 8f), (215f, 22f), (20f, -40f) };
            int fails = 0, count = 0;
            var sources = string.IsNullOrEmpty(SamplesDir)
                ? Resources.LoadAll<TextAsset>("ImpossibleLabSamples").Select(t => (name: t.name, text: t.text)).ToList()
                : Directory.GetFiles(SamplesDir, "*.json").OrderBy(f => f).Select(f => (name: Path.GetFileNameWithoutExtension(f), text: File.ReadAllText(f))).ToList();
            foreach (var ta in sources)
            {
                var parsed = DnaJson.Parse(ta.text);
                if (!parsed.IsValid) { fails++; Debug.LogWarning($"[ILAB_GALLERY] FAIL {ta.name}: {parsed.Summary}"); continue; }
                var built = builder.Build(parsed.Dna, transform);
                if (built.View == null) { fails++; Debug.LogWarning($"[ILAB_GALLERY] FAIL {ta.name}: {string.Join(" / ", built.Warnings)}"); continue; }
                yield return null;
                var b = new Bounds(); bool first = true;
                foreach (var r in built.View.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled) continue;
                    if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
                }
                var glb = ProductExport.FromView(built.View);
                Debug.Log($"[ILAB_GLB] {ta.name} parts={parsed.Dna.Parts.Count} KB={glb.Glb.Length / 1024} tris={glb.Triangles} compact={glb.Compact}");
                float radius = Mathf.Max(0.004f, b.extents.magnitude);
                var sheet = new Texture2D(Big * 2, Big * 2, TextureFormat.RGB24, false);
                for (int k = 0; k < views.Length; k++)
                {
                    float yaw = views[k].yaw * Mathf.Deg2Rad, pitch = views[k].pitch * Mathf.Deg2Rad;
                    var off = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
                    cam.transform.position = b.center + off * (radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.02f);
                    cam.transform.LookAt(b.center);
                    light.transform.rotation = Quaternion.LookRotation(-off + Vector3.down * 0.8f) * Quaternion.Euler(0f, 25f, 0f);
                    cam.Render();
                    RenderTexture.active = rt;
                    sheet.ReadPixels(new Rect(0, 0, Big, Big), (k % 2) * Big, (1 - k / 2) * Big);
                    RenderTexture.active = null;
                }
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(OutputDir, ta.name + ".png"), sheet.EncodeToPNG());
                Destroy(sheet);
                Destroy(built.View.gameObject);
                count++;
            }
            Debug.Log($"[ILAB_GALLERY] {count} samples, {fails} failed");
            ExitCode = fails == 0 ? 0 : 1;
            Finished = true;
        }
    }
}

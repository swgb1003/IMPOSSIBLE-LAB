using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ImpossibleLab.EditorTools
{
    /// <summary>
    /// 写真のような研究所（D-104）と、雨と風の実験場（D-105）。形と画像は ArtSource/blender/lab_photo/ の export.py・images.py が Art/LabPhoto/・Art/RainPhoto/ へ書き出す。
    /// ここでは画像・形の取り込みと素材（Import）、部屋の組み立て（Place。SceneBuilder が LabHub に置く）を行う。
    /// 部屋だけを組み立てて決めた場所から撮る（シーンは保存しない。画像は Logs/verify/labphoto/）：
    /// Unity.exe -batchmode -projectPath . -executeMethod ImpossibleLab.EditorTools.LabPhotoBuilder.Run -ilabViews stand,overview
    /// 組み込んだ LabHub を同じ場所から撮る：-executeMethod ImpossibleLab.EditorTools.LabPhotoBuilder.RunHub
    /// </summary>
    public static class LabPhotoBuilder
    {
        const string Dir = "Assets/_ImpossibleLab/Art/LabPhoto/";

        /// <summary>部屋 1 つ分：画像と形の置き場所、部屋の形、映り込みを写した場所（ArtSource/blender/lab_photo/conf.py と同じ値）。</summary>
        sealed class Site
        {
            public string Dir, Name;
            public bool Rain;
            public Vector3 At, Probe;
            public Vector4 Lo, Hi;
            public int Cube;
            public string[] Lights;
        }
        static readonly Site Lab = new Site { Dir = Dir, Name = "LabPhoto", Probe = new Vector3(0, 1.9f, -1.6f), Lo = new Vector4(10.9f, 8f, 0, 0), Cube = 256, Lights = new[] { "floor", "room", "dev", "top", "arm", "door" } };
        /// <summary>実験場：試験棟（±10 m × −12〜8 m）と、奥のトンネル（19 m まで）。</summary>
        static readonly Site Hall = new Site
        {
            Dir = "Assets/_ImpossibleLab/Art/RainPhoto/", Name = "RainPhoto", Rain = true, At = SceneBuilder.RainLabPos, Probe = new Vector3(0, 1.7f, -1.5f),
            Lo = new Vector4(-10f, 0f, -12f, 0f), Hi = new Vector4(10f, 8.6f, 8.2f, 19f), Cube = 512, Lights = new[] { "floor", "room", "dev", "top", "tun" },
        };
        static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "verify", "labphoto"));

        /// <summary>見る場所：目の位置・見る所・縦の画角（ArtSource/blender/lab_photo/view.py と同じ）。</summary>
        static readonly Dictionary<string, (Vector3 eye, Vector3 look, float fov)> Views = new Dictionary<string, (Vector3, Vector3, float)>
        {
            ["overview"] = (new Vector3(4.6f, 3.1f, -5.7f), new Vector3(0f, 1.5f, 0f), 62f),
            ["stand"] = (new Vector3(0f, 1.6f, -3.3f), new Vector3(0f, 1.75f, 0f), 72f),
            ["concept"] = (new Vector3(-3.4f, 1.6f, -6.6f), new Vector3(0.9f, 2.25f, 1.6f), 62f),
            ["left"] = (new Vector3(-1.2f, 1.6f, -1.9f), new Vector3(-8.5f, 1.35f, 0.4f), 60f),
            ["right"] = (new Vector3(-2.8f, 1.6f, -4.4f), new Vector3(4.8f, 2.3f, 4.6f), 62f),
            ["table"] = (new Vector3(1.5f, 1.45f, -3.1f), new Vector3(0.1f, 0.75f, -0.7f), 50f),
            ["arm"] = (new Vector3(0.2f, 1.5f, -2.9f), new Vector3(-1.9f, 1.2f, 0.5f), 46f),
            ["up"] = (new Vector3(-1f, 1.6f, -4.2f), new Vector3(0.2f, 5f, 0.4f), 66f),
            ["gate"] = (new Vector3(3.4f, 1.6f, -1.2f), new Vector3(8f, 1.9f, 0f), 60f),
            ["sign"] = (new Vector3(0f, 1.6f, -3.3f), new Vector3(-3.1f, 3.2f, 6.9f), 36f),
            ["stairs"] = (new Vector3(-4.5f, 5.4f, -7f), new Vector3(1f, 2.5f, 1f), 70f),
            // 近くから見る（机・展示台・アーム・発明台・2 階）
            ["near_desk"] = (new Vector3(-7.49f, 1.5f, 0.92f), new Vector3(-8.88f, 0.95f, 1.09f), 62f),
            ["near_case"] = (new Vector3(-2.26f, 1.55f, 5.07f), new Vector3(-2.75f, 0.9f, 6.17f), 62f),
            ["near_arm"] = (new Vector3(1.35f, 1.55f, -1.75f), new Vector3(2.05f, 1.1f, 0.4f), 56f),
            ["near_table"] = (new Vector3(-0.9f, 1.45f, -2.3f), new Vector3(-0.55f, 0.7f, -1.2f), 56f),
            ["near_lounge"] = (new Vector3(-3.6f, 1.5f, -3.4f), new Vector3(-5.4f, 0.5f, -2.3f), 62f),
            ["near_cabinet"] = (new Vector3(-7.6f, 1.6f, -2.4f), new Vector3(-9.99f, 1.75f, -3.3f), 62f),
            ["near_walk"] = (new Vector3(6.2f, 5.35f, -6.4f), new Vector3(8.6f, 4.6f, 1.5f), 70f),
            // 雨の実験場（名前が rain で始まる。光は実験場のものにして撮る）
            ["rain"] = (new Vector3(0f, 1.6f, -84.5f), new Vector3(0f, 1.75f, -80f), 72f),
            ["rain_back"] = (new Vector3(1f, 1.6f, -81f), new Vector3(0f, 1.9f, -91f), 72f),
            ["rain_left"] = (new Vector3(0.6f, 1.6f, -85.2f), new Vector3(-7f, 1.9f, -80.4f), 72f),
            ["rain_right"] = (new Vector3(-0.6f, 1.6f, -85.2f), new Vector3(7f, 1.7f, -79.6f), 72f),
            ["rain_gear"] = (new Vector3(3.2f, 1.6f, -83.2f), new Vector3(6.6f, 1.2f, -78.4f), 62f),
            ["rain_control"] = (new Vector3(-2.6f, 1.6f, -83.8f), new Vector3(-7.6f, 1.4f, -84.8f), 66f),
            ["rain_ext"] = (new Vector3(-5.6f, 1.1f, -83.0f), new Vector3(-7.05f, 0.4f, -82.55f), 34f),
            ["rain_cable"] = (new Vector3(5.2f, 1.5f, -83.4f), new Vector3(7.4f, 0.1f, -80.6f), 70f),
            ["rain_hose"] = (new Vector3(5.4f, 1.5f, -77.6f), new Vector3(7.6f, 0.1f, -75.2f), 70f),
            ["rain_fans"] = (new Vector3(-6.0f, 0.9f, -83.0f), new Vector3(-6.3f, 0.55f, -82.33f), 60f),
            ["rain_low"] = (new Vector3(-0.8f, 0.5f, -85.4f), new Vector3(0.4f, 1.5f, -78f), 66f),
            ["rain_tunnel"] = (new Vector3(0f, 1.6f, -72f), new Vector3(0f, 2.2f, -60f), 72f),
            ["rain_overview"] = (new Vector3(6.5f, 4.4f, -89.5f), new Vector3(-0.8f, 1.6f, -78f), 66f),
        };

        static string Arg(string name, string or)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : or;
        }

        /// <summary>写真版の形と画像がそろっているか（無ければ SceneBuilder は従来の部屋を組み立てる）。</summary>
        public static bool Ready => Has(Lab);
        /// <summary>写真版の実験場の形と画像がそろっているか（無ければ従来の簡単な実験場）。</summary>
        public static bool RainReady => Ready && Has(Hall);
        static bool Has(Site s) => File.Exists(s.Dir + s.Name + ".json") && File.Exists(s.Dir + $"Models/{s.Name}_Room.fbx") && File.Exists(s.Dir + "Textures/LM_room.png");

        [MenuItem("IMPOSSIBLE LAB/8. 研究所（写真版）だけを組み立てて撮る")]
        public static void Run()
        {
            try
            {
                Import();
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.35f, 0.36f, 0.38f);
                Place(new GameObject("Lab").transform);
                Shoot("");
            }
            catch (Exception e) { Debug.LogException(e); if (Application.isBatchMode) EditorApplication.Exit(1); return; }
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        /// <summary>組み込んだ研究所（LabHub）を同じ場所から撮る（シーンは保存しない）。</summary>
        public static void RunHub()
        {
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath, OpenSceneMode.Single);
            Shoot(Arg("-ilabPrefix", "hub_"));
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        // ---------------- 取り込み ----------------
        static string _dir = Dir;       // 取り込んでいる部屋の置き場所

        static void Import(string file, bool srgb, bool mips, int max, TextureImporterFormat fmt, bool normal = false, bool alpha = false, TextureWrapMode wrap = TextureWrapMode.Repeat, int aniso = 1)
        {
            var t = (TextureImporter)AssetImporter.GetAtPath(_dir + "Textures/" + file);
            if (t == null) throw new FileNotFoundException("画像がありません: " + file);
            var before = EditorJsonUtility.ToJson(t);
            t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            t.sRGBTexture = srgb && !normal;
            t.mipmapEnabled = mips;
            t.streamingMipmaps = false;
            t.npotScale = TextureImporterNPOTScale.None;
            t.wrapMode = wrap;
            t.anisoLevel = aniso;
            t.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            t.alphaIsTransparency = false;
            t.mipMapsPreserveCoverage = false;
            t.maxTextureSize = max;
            var p = t.GetPlatformTextureSettings("Android");
            p.overridden = true; p.maxTextureSize = max; p.format = fmt; p.compressionQuality = 100;
            t.SetPlatformTextureSettings(p);
            if (EditorJsonUtility.ToJson(t) != before) t.SaveAndReimport();
        }

        static Texture2D Tex(string file, string dir = null) => AssetDatabase.LoadAssetAtPath<Texture2D>((dir ?? _dir) + "Textures/" + file);

        static T Save<T>(T asset, string path) where T : UnityEngine.Object
        {
            var old = AssetDatabase.LoadAssetAtPath<T>(path);
            if (old != null) { EditorUtility.CopySerialized(asset, old); EditorUtility.SetDirty(old); UnityEngine.Object.DestroyImmediate(asset); return old; }
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        /// <summary>素材の名前 → 素材。Place が使う。</summary>
        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>(), RainMats = new Dictionary<string, Material>();

        /// <summary>画像・形を取り込み、素材を作る（研究所と、あれば実験場）。</summary>
        public static void Import()
        {
            AssetDatabase.Refresh();
            Import(Lab, Mats);
            if (RainReady) Import(Hall, RainMats);
            var a = AssetDatabase.LoadAssetAtPath<LabAssets>(ProjectSetup.LabAssetsPath);
            if (a != null) { a.HubEnv = HubEnv; EditorUtility.SetDirty(a); }
            AssetDatabase.SaveAssets();
        }

        /// <summary>写真版の部屋の画像・素材・光と、部品キットの素材だけを取り込み直す（シーンは作り直さない）。</summary>
        [MenuItem("IMPOSSIBLE LAB/写真版の部屋と部品の素材を取り込み直す")]
        public static void Refresh() { Import(); ProjectSetup.ReimportPartKit(); }

        static void Import(Site site, Dictionary<string, Material> mats)
        {
            string Dir = _dir = site.Dir;
            var info = JObject.Parse(File.ReadAllText(Dir + site.Name + ".json"));
            foreach (var n in site.Lights) Import($"LM_{n}.png", false, false, 4096, TextureImporterFormat.ASTC_5x5, alpha: site.Rain && n == "floor", wrap: TextureWrapMode.Clamp);
            if (!site.Rain)
            {
                Import("TableSide.png", false, true, 1024, TextureImporterFormat.ASTC_4x4);
                Import("Backdrop.png", true, true, 8192, TextureImporterFormat.ASTC_6x6, wrap: TextureWrapMode.Clamp, aniso: 4);
            }
            Import("Screens.png", true, true, 2048, TextureImporterFormat.ASTC_5x5, aniso: 4);
            foreach (var n in site.Rain ? new string[0] : new[] { "floor", "concrete", "oak" })
            {
                Import(n + "_BR.png", true, true, 2048, TextureImporterFormat.ASTC_5x5, alpha: true, aniso: 8);
                Import(n + "_N.png", false, true, 2048, TextureImporterFormat.ASTC_5x5, normal: true, aniso: 4);
            }
            foreach (var m in info.Properties().Select(p => p.Value).Where(v => (string)v["kind"] == "prop"))
            {
                if (m["base"] != null) Import("Props/" + (string)m["base"], true, true, 1024, TextureImporterFormat.ASTC_6x6, alpha: (bool)m["alpha"], aniso: 2);
                if (m["normal"] != null) Import("Props/" + (string)m["normal"], false, true, 1024, TextureImporterFormat.ASTC_6x6, normal: true, aniso: 2);
                if (m["arm"] != null) Import("Props/" + (string)m["arm"], false, true, 512, TextureImporterFormat.ASTC_6x6);
            }
            foreach (var n in new[] { "Room", "Props" })
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(Dir + $"Models/{site.Name}_{n}.fbx");
                var before = EditorJsonUtility.ToJson(mi);
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false; mi.importBlendShapes = false; mi.importCameras = false; mi.importLights = false; mi.importVisibility = false;
                mi.isReadable = false;
                mi.importNormals = ModelImporterNormals.Import;
                mi.importTangents = ModelImporterTangents.CalculateMikk;
                mi.meshCompression = ModelImporterMeshCompression.Off;
                mi.generateSecondaryUV = false;
                if (EditorJsonUtility.ToJson(mi) != before) mi.SaveAndReimport();
            }

            // 色の仕上げの表と、映り込みのキューブマップ
            var lut = site.Rain ? AssetDatabase.LoadAssetAtPath<Texture3D>(Lab.Dir + "Lut.asset") : new Texture3D(32, 32, 32, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB, UnityEngine.Experimental.Rendering.TextureCreationFlags.None) { name = "Lut", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            if (!site.Rain)
            {
                lut.SetPixelData(File.ReadAllBytes(Dir + "Textures/Lut.bytes"), 0);
                lut.Apply(false, false);
                lut = Save(lut, Dir + "Lut.asset");
            }
            var cube = Cube("EnvCube", site.Cube);
            var sky = site.Rain ? AssetDatabase.LoadAssetAtPath<Cubemap>(Lab.Dir + "SkyCube.asset") : Cube("SkyCube", 128);

            // 素材
            Directory.CreateDirectory(Dir + "Materials");
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Lab.Dir + "LabPhoto.shader");
            if (ShaderUtil.ShaderHasError(shader)) throw new Exception("シェーダーに誤りがあります");
            var amb = JArray.Parse(File.ReadAllText(Dir + "Textures/Ambient.json")).Select(x => (float)x).ToArray();
            // 描く順番：手前にある物から先に描き、隠れる所の計算を省く（部屋の外側・床・窓は最後）
            int Order(string n, string kind) => (int)RenderQueue.Geometry + (n == "paint.dev" || n == "paint.top" || n == "paint.arm" || n == "paint.tun" || Moving(n) ? 0 : n == "paint.work" || kind == "prop" || kind == "screen" ? 2 : kind == "glow" ? 3 : n == "paint.grate" ? 4 : n == "paint.room" ? 6 : n == "floor" ? 8 : kind == "window" || kind == "sky" ? 12 : 10);
            mats.Clear();
            var kinds = new Dictionary<string, int> { ["paint"] = 0, ["tex"] = 1, ["flat"] = 2, ["prop"] = 3, ["glow"] = 4, ["screen"] = 5, ["window"] = 6, ["glass"] = 7, ["sky"] = 6 };
            foreach (var p in info.Properties())
            {
                string kind = (string)p.Value["kind"];
                var m = new Material(shader) { name = p.Name };
                m.shaderKeywords = Array.Empty<string>();       // 作った時に付く初めの種類（PAINT）を外す。種類が 2 つ残ると、Quest 用のシェーダーを選べない
                m.SetFloat("_Kind", kinds[kind]);
                m.EnableKeyword("_KIND_" + (kind == "sky" ? "window" : kind).ToUpperInvariant());
                m.SetVector("_RoomAt", site.At); m.SetVector("_RoomLo", site.Lo); m.SetVector("_RoomHi", site.Hi); m.SetVector("_RoomProbe", site.Probe);
                if (site.Rain) { m.EnableKeyword("_ROOM_BOX"); m.SetFloat("_RoomBox", 1); }
                if (site.Rain && (string)p.Value["lm"] == "LM_floor") { m.EnableKeyword("_WET"); m.SetFloat("_Wet", 1); }
                m.SetTexture("_Lut", lut);
                m.SetTexture("_EnvCube", cube); m.SetTexture("_SkyCube", sky);
                m.SetVector("_Amb0", new Vector4(amb[0], amb[1], amb[2], amb[3])); m.SetVector("_Amb1", new Vector4(amb[4], amb[5], amb[6], amb[7])); m.SetFloat("_Amb2", amb[8]);
                m.renderQueue = Order(p.Name, kind);
                if (p.Value["lm"] != null) m.SetTexture("_LightTex", Tex((string)p.Value["lm"] + ".png"));
                if (p.Name == "floor" || p.Name == "paint.grate" || p.Name == "paint.dev" && !site.Rain) { m.EnableKeyword("_RECEIVE_MOVING"); m.SetFloat("_ReceiveMoving", 1); }
                if (p.Name.EndsWith(".DL", StringComparison.Ordinal) || p.Name.EndsWith(".DR", StringComparison.Ordinal)) { m.EnableKeyword("_GATE_CLIP"); m.SetFloat("_GateClip", 1); }
                switch (kind)
                {
                    case "tex":
                        string t = p.Name == "slabtop" ? "floor" : p.Name;
                        m.SetTexture("_BaseMap", Tex(t + "_BR.png", Lab.Dir));
                        m.SetTexture("_BumpMap", Tex(t + "_N.png", Lab.Dir)); m.EnableKeyword("_NORMALMAP");
                        m.SetFloat("_BumpScale", t == "concrete" ? 0.8f : t == "oak" ? 0.5f : 0.35f);
                        m.SetFloat("_Rough", p.Name == "slabtop" ? 0.25f : p.Name == "floor" && site.Rain ? 0.20f : 0f);
                        if (p.Name == "floor" && !site.Rain) { m.EnableKeyword("_TABLE_REFLECTION"); m.SetTexture("_TableSide", Tex("TableSide.png")); }
                        break;
                    case "flat":
                        ColorUtility.TryParseHtmlString("#dcdbd7", out var c);
                        m.SetColor("_BaseColor", c); m.SetFloat("_Rough", 0.8f);
                        break;
                    case "prop":
                        var col = p.Value["color"].Select(x => (float)x).ToArray();
                        m.SetFloat("_Rough", p.Value["arm"] != null ? 1f : (float)p.Value["rough"]);
                        m.SetFloat("_Metal", p.Value["arm"] != null ? 1f : (float)p.Value["metal"]);
                        if (p.Value["base"] != null) m.SetTexture("_BaseMap", Tex("Props/" + (string)p.Value["base"]));
                        else m.SetColor("_BaseColor", new Color(col[0], col[1], col[2]).gamma);
                        if (p.Value["normal"] != null) { m.SetTexture("_BumpMap", Tex("Props/" + (string)p.Value["normal"])); m.EnableKeyword("_NORMALMAP"); }
                        if (p.Value["arm"] != null) m.SetTexture("_ArmMap", Tex("Props/" + (string)p.Value["arm"]));
                        if ((bool)p.Value["alpha"]) { m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_AlphaClip", 1); m.SetFloat("_A2M", 1); m.SetFloat("_Mask", 14); m.SetFloat("_Cull", 0); m.renderQueue = (int)RenderQueue.AlphaTest; }
                        break;
                    case "glow": m.SetFloat("_Power", p.Name == "glow_lamp" ? 2.6f : p.Name == "glow_sign" ? 1.5f : 2.2f); break;      // 見える明るさ。照らす強さは焼いた光に入っている（強いままだと白く飛ぶ）
                    case "screen": m.SetTexture("_BaseMap", Tex("Screens.png")); m.SetFloat("_Power", 1.9f); break;
                    case "window": case "sky": m.SetTexture("_BaseMap", Tex("Backdrop.png", Lab.Dir)); m.SetFloat("_Cull", 0); m.SetFloat("_Power", kind == "sky" ? 0 : 1); break;
                    case "glass":
                        m.SetFloat("_Src", (float)BlendMode.One); m.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0);
                        m.renderQueue = (int)RenderQueue.Transparent;
                        break;
                }
                mats[p.Name] = Save(m, Dir + $"Materials/{p.Name}.mat");
            }

            if (!site.Rain) mats["Beam"] = Save(new Material(AssetDatabase.LoadAssetAtPath<Shader>(Dir + "LabBeam.shader")) { name = "Beam" }, Dir + "Materials/Beam.mat");
            // 部屋の素材に使わなくなったものを片づける
            foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { Dir + "Materials" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                if (!mats.ContainsKey(Path.GetFileNameWithoutExtension(path))) AssetDatabase.DeleteAsset(path);
            }
            Surroundings(site, cube, sky);
            var env = ScriptableObject.CreateInstance<PhotoEnvAsset>();
            env.name = "Env"; env.Cube = cube; env.Sky = sky; env.Lut = lut;
            env.At = site.At; env.Probe = site.Probe; env.Box = site.Rain; env.Lo = site.Lo; env.Hi = site.Hi;
            env.Ambient = AmbientProbe(site, cube, sky);
            Save(env, Dir + "Env.asset");
        }

        /// <summary>部屋の光（PhotoLab が、場所を移るときに切り替える）。</summary>
        public static PhotoEnvAsset HubEnv => AssetDatabase.LoadAssetAtPath<PhotoEnvAsset>(Lab.Dir + "Env.asset");
        public static PhotoEnvAsset RainEnv => RainReady ? AssetDatabase.LoadAssetAtPath<PhotoEnvAsset>(Hall.Dir + "Env.asset") : null;

        /// <summary>動く物（kit.py の MOVE）：左右のアームの上腕・前腕、ゲートの左右の扉。</summary>
        static bool Moving(string n) => new[] { ".LU", ".LF", ".RU", ".RF", ".DL", ".DR" }.Any(x => n.EndsWith(x, StringComparison.Ordinal));

        /// <summary>置いた部屋の、アプリが動かす所。</summary>
        public sealed class Parts
        {
            public GameObject Room;
            public Renderer Ring, Beam;
            public Transform[] Shoulders;
            public Transform DoorL, DoorR;
            public Renderer[] Upstairs, BehindGate;
        }

        /// <summary>
        /// 部屋を置く。アームの肩・肘と扉は、モデルの中の位置（ArtSource/blender/lab_photo/room.py）に軸を作り、その下へ付け替える。
        /// 軸の名前と向きは従来のアームと同じ（ARM_Upper ＞ ARM_Fore ＞ Tool。休みの向きは回転なし、X まわりに動く）。
        /// </summary>
        public static Parts Place(Transform lab)
        {
            var root = new GameObject("PhotoRoom");
            root.transform.SetParent(lab, false);
            var o = new Parts { Room = root };
            var by = new Dictionary<string, List<Renderer>>();
            foreach (var n in new[] { "Room", "Props" })
            {
                foreach (var (r, key) in Model(Lab, n, root.transform, Mats))
                {
                    string end = key.Contains(".") ? key.Substring(key.LastIndexOf('.') + 1) : "";
                    if (!Moving(key)) end = "";
                    if (!by.TryGetValue(end, out var list)) by[end] = list = new List<Renderer>();
                    list.Add(r);
                    if (r.name == "glow_lamp__ring") o.Ring = r;
                }
            }
            if (o.Ring == null) throw new Exception("光の輪（glow_lamp__ring）がありません");
            var all = root.GetComponentsInChildren<Renderer>();
            o.Upstairs = all.Where(r => r.name.EndsWith("U", StringComparison.Ordinal)).ToArray();
            o.BehindGate = all.Where(r => r.name.EndsWith("G", StringComparison.Ordinal)).ToArray();

            // ロボットアーム：根元は ±2.1, 0.6 に置き、従来のアームと同じく前（＋Z）を発明台の中心へ向ける。肩の高さ 0.95
            o.Shoulders = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1 : 1;
                var b = Pivot(i == 0 ? "RobotArm_L" : "RobotArm_R", root.transform, new Vector3(2.1f * side, 0, 0.6f));
                b.localRotation = Quaternion.Euler(0, Mathf.Atan2(-2.1f * side, -0.6f) * Mathf.Rad2Deg, 0);
                var up = Pivot("ARM_Upper", b, new Vector3(0, 0.95f, 0));
                var fore = Pivot("ARM_Fore", up, new Vector3(0, 0.83f, 0.30f));
                Pivot("Tool", fore, new Vector3(0, -0.26f - 0.286f, 0.62f));
                foreach (var (t, end) in new[] { (up, i == 0 ? "LU" : "RU"), (fore, i == 0 ? "LF" : "RF") })
                    foreach (var r in by[end]) { r.transform.SetParent(t, true); if (r.name.StartsWith("paint", StringComparison.Ordinal)) r.shadowCastingMode = ShadowCastingMode.On; }
                o.Shoulders[i] = up;
            }
            // 実験ゲート：部屋の内側は −X。扉の x は中央の合わせ目を 0 とする
            var gate = Pivot("Gate", root.transform, new Vector3(7.9f, 0, 0));
            gate.localRotation = Quaternion.Euler(0, 90, 0);
            o.DoorL = Pivot("GATE_DoorL", gate, Vector3.zero); o.DoorR = Pivot("GATE_DoorR", gate, Vector3.zero);
            foreach (var r in by["DL"]) r.transform.SetParent(o.DoorL, true);
            foreach (var r in by["DR"]) r.transform.SetParent(o.DoorR, true);
            // 動く物を付け替えた後の位置を確かめる（左の扉は部屋から見て左＝ゲートの −X）
            if (by["DL"][0].bounds.center.z < 0 || by["DR"][0].bounds.center.z > 0) throw new Exception("扉の左右が逆です");
            var elbow = o.Shoulders[1].Find("ARM_Fore").position;
            if (!by["RF"].Any(r => r.bounds.Contains(elbow))) throw new Exception($"前腕の形が肘 {elbow} から外れています");

            var beam = new GameObject("Beam");
            beam.transform.SetParent(root.transform, false);
            beam.AddComponent<MeshFilter>().sharedMesh = Save(Tube(0.62f, 0.98f, 0.92f, 3.86f, 96), Dir + "Beam.asset");
            var br = beam.AddComponent<MeshRenderer>();
            br.sharedMaterial = Mats["Beam"];
            br.shadowCastingMode = ShadowCastingMode.Off; br.receiveShadows = false;
            br.lightProbeUsage = LightProbeUsage.Off; br.reflectionProbeUsage = ReflectionProbeUsage.Off;
            o.Beam = br;
            return o;
        }

        /// <summary>書き出した形を置いて、素材を割り当てる。</summary>
        static IEnumerable<(MeshRenderer, string)> Model(Site site, string part, Transform root, Dictionary<string, Material> mats)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(site.Dir + $"Models/{site.Name}_{part}.fbx"));
            PrefabUtility.UnpackPrefabInstance(g, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            g.transform.SetParent(root, false);
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>())
            {
                string key = r.name.Substring(0, r.name.LastIndexOf("__", StringComparison.Ordinal));
                if (!mats.TryGetValue(key, out var m)) throw new Exception("素材がありません: " + r.name);
                r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0);
                yield return (r, key);
            }
        }

        /// <summary>実験場の部屋を置く（D-105。動く物は無い）。返り値：部屋。floors：歩ける所（テレポート）。寸法は rain.py と同じ。</summary>
        public static GameObject PlaceRain(Transform hall, out GameObject[] floors)
        {
            var root = new GameObject("PhotoRain");
            root.transform.SetParent(hall, false);
            foreach (var n in new[] { "Room", "Props" }) foreach (var _ in Model(Hall, n, root.transform, RainMats)) { }
            var walls = new GameObject("PhotoRainColliders").transform;
            walls.SetParent(hall, false);
            GameObject Box(string name, Vector3 at, Vector3 size, float yaw = 0f)
            {
                var g = new GameObject(name);
                g.transform.SetParent(walls, false); g.transform.localPosition = at; g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                g.AddComponent<BoxCollider>().size = size;
                return g;
            }
            // 歩ける所：試験棟の床と、トンネルの中ほどまで（その先は景色の面が近いので行けない）
            floors = new[] { Box("Floor", new Vector3(0, -0.05f, -1.9f), new Vector3(18.8f, 0.1f, 18.8f)), Box("FloorTunnel", new Vector3(0, -0.05f, 11.5f), new Vector3(6.4f, 0.1f, 8f)) };
            foreach (float s in new[] { -1f, 1f })
            {
                Box("Wall", new Vector3(10.1f * s, 4f, -2f), new Vector3(0.3f, 8f, 20f));
                Box("WallFront", new Vector3(7.3f * s, 4f, 8.1f), new Vector3(5.4f, 8f, 0.3f));
                Box("TunnelSide", new Vector3(4.2f * s, 2f, 13.5f), new Vector3(0.8f, 4f, 11f));
                Box("Fan", new Vector3(-6.25f, 1f, 1.28f * s), new Vector3(0.9f, 2f, 2.1f));
                Box("Camera", new Vector3(4.28f * s, 0.8f, -3.52f), new Vector3(0.6f, 1.6f, 0.6f));
            }
            Box("WallBack", new Vector3(0, 4f, -11.95f), new Vector3(20f, 8f, 0.6f));
            Box("Control", new Vector3(-8.6f, 1.4f, -5.6f), new Vector3(2.7f, 2.8f, 5.6f));
            Box("Console", new Vector3(5.35f, 0.6f, -1.25f), new Vector3(1.7f, 1.2f, 0.9f), 46f);
            Box("Pump", new Vector3(5.6f, 0.7f, 5.2f), new Vector3(1.8f, 1.4f, 1f));
            Box("Bench", new Vector3(9.4f, 0.5f, -4.4f), new Vector3(0.9f, 1f, 5.6f));
            Box("Cases", new Vector3(7.4f, 0.6f, -5.3f), new Vector3(2f, 1.2f, 1.2f));
            Box("Rack", new Vector3(-9.4f, 1.1f, 4f), new Vector3(0.8f, 2.2f, 4f));
            Box("Tray", new Vector3(0, 7.9f, -2f), new Vector3(20f, 0.4f, 20f));
            return root;
        }

        static Transform Pivot(string name, Transform parent, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false); t.localPosition = at;
            return t;
        }

        /// <summary>歩ける所（テレポート）と、物を通り抜けて指せないようにする当たり判定。部屋の寸法は room.py と同じ。</summary>
        public static GameObject[] Colliders(Transform lab)
        {
            var root = new GameObject("PhotoRoomColliders").transform;
            root.SetParent(lab, false);
            // 床：発明台（半径 1.58）のまわりから外壁の手前まで。ゲートの向き（右）は枠の手前まで
            var floors = new[] { ("Floor", 1.75f, 10.4f, 0f, 7.6f), ("Walkway", 8.0f, 10.4f, 3.75f, 10.4f) }.Select(f =>
            {
                var g = new GameObject(f.Item1);
                g.transform.SetParent(root, false); g.transform.localPosition = new Vector3(0, f.Item4, 0);
                g.AddComponent<MeshCollider>().sharedMesh = Ring(f.Item2, f.Item3, 64, f.Item5);
                return g;
            }).ToArray();
            void Box(string n, Vector3 at, float yaw, Vector3 size, Quaternion? rot = null)
            {
                var g = new GameObject(n);
                g.transform.SetParent(root, false);
                g.transform.localPosition = at; g.transform.localRotation = rot ?? Quaternion.Euler(0, yaw, 0);
                g.AddComponent<BoxCollider>().size = size;
            }
            Vector3 At(float phi, float r, float y) => new Vector3(r * Mathf.Sin(phi * Mathf.Deg2Rad), y, r * Mathf.Cos(phi * Mathf.Deg2Rad));
            for (int k = 0; k < 16; k++) Box("Wall_" + k, At(22.5f * k, 11.1f, 4f), 22.5f * k, new Vector3(4.6f, 8f, 0.2f));
            Box("Wall_Gate", At(90, 8.15f, 1.7f), 90, new Vector3(4.2f, 3.4f, 0.5f));
            foreach (float p in new[] { -44f, -24f, -4f }) Box("Case", At(p, 6.75f, 1f), p, new Vector3(0.96f, 2f, 0.96f));
            foreach (float p in new[] { -105f, -83f, -61f }) Box("Bench", At(p, 8.95f, 0.6f), p, new Vector3(2.2f, 1.2f, 0.8f));
            foreach (float s in new[] { -1f, 1f }) Box("ArmBase", new Vector3(2.1f * s, 0.6f, 0.6f), Mathf.Atan2(2.1f * s, 0.6f) * Mathf.Rad2Deg, new Vector3(0.64f, 1.2f, 0.64f));
            // 階段（右奥。方位 47 度・半径 6.45 を通り、奥の左へ登る）
            var dir = new Vector3(-Mathf.Cos(47 * Mathf.Deg2Rad), 0, Mathf.Sin(47 * Mathf.Deg2Rad));
            Box("Stair", At(47, 6.45f, 1.75f), 0, new Vector3(1.4f, 0.3f, 6.9f), Quaternion.LookRotation(dir * 5.9f + Vector3.up * 3.75f));
            return floors;
        }

        // ---------------- 動く物を照らすまわりの光 ----------------
        const string ProbeFile = "Probe.asset";

        /// <summary>映り込みの画像（部屋＋窓の外。粗さごとのぼかしは images.py が計算済み）を足して、動く物（URP の素材）用の映り込みのキューブマップを作る。</summary>
        static void Surroundings(Site site, Cubemap room, Cubemap sky)
        {
            int skip = site.Cube / 256 - 1;        // 映り込みの画像の、256 の段
            var t = new Cubemap(128, TextureFormat.RGBAHalf, true) { name = "Probe", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            for (int m = 0; m < t.mipmapCount; m++)
                for (int f = 0; f < 6; f++)
                {
                    int n = 128 >> m;
                    var a = room.GetPixels((CubemapFace)f, m + skip); var b = sky.GetPixels((CubemapFace)f, m);
                    var px = new Color[n * n];
                    for (int y = 0; y < n; y++)
                        for (int x = 0; x < n; x++)
                        {
                            var c = Color.clear; var s = Open(b[y * n + x]);
                            foreach (int k in new[] { 0, 1, 2 * n, 2 * n + 1 }) { var p = a[y * 4 * n + x * 2 + k]; c += (Open(p) + s * p.a) * 0.25f; }
                            c.a = 1; px[y * n + x] = c;
                        }
                    t.SetPixels(px, (CubemapFace)f, m);
                }
            t.Apply(false, false);
            Save(t, site.Dir + ProbeFile);
        }

        /// <summary>発明台の上に浮かぶ文字の素材（文字のまわりに濃い青の影を付ける）。</summary>
        public static Material HologramText(Material font)
        {
            var m = new Material(font) { name = "HologramText" };
            m.EnableKeyword("UNDERLAY_ON");
            m.SetColor("_UnderlayColor", new Color(0.02f, 0.10f, 0.22f, 0.85f));
            m.SetFloat("_UnderlayOffsetX", 0); m.SetFloat("_UnderlayOffsetY", 0); m.SetFloat("_UnderlayDilate", 0.6f); m.SetFloat("_UnderlaySoftness", 0.6f);
            return Save(m, Dir + "HologramText.mat");
        }

        public static Texture Probe => AssetDatabase.LoadAssetAtPath<Texture>(Lab.Dir + ProbeFile);
        public static Texture RainProbe => AssetDatabase.LoadAssetAtPath<Texture>(Hall.Dir + ProbeFile);

        static Color Open(Color x)
        {
            float U(float v) { float q = v * v; return q / Mathf.Max(1f / 255f, 1f - q); }
            return new Color(U(x.r), U(x.g), U(x.b), 1);
        }

        /// <summary>映り込みの画像から、まわりの光（球面調和、RGB × 9）を求める。</summary>
        static float[] AmbientProbe(Site site, Cubemap room, Cubemap sky)
        {
            const int mip = 4, n = 256 >> mip; int skip = site.Cube / 256 - 1;
            var sh = new SphericalHarmonicsL2(); var one = new SphericalHarmonicsL2();
            for (int f = 0; f < 6; f++)
            {
                var a = room.GetPixels((CubemapFace)f, mip + skip); var b = sky.GetPixels((CubemapFace)f, mip - 1);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float u = (x + 0.5f) / n * 2 - 1, v = (y + 0.5f) / n * 2 - 1;
                        var d = f == 0 ? new Vector3(1, -v, -u) : f == 1 ? new Vector3(-1, -v, u) : f == 2 ? new Vector3(u, 1, v) : f == 3 ? new Vector3(u, -1, -v) : f == 4 ? new Vector3(u, -v, 1) : new Vector3(-u, -v, -1);
                        float w = 1f / Mathf.Pow(d.sqrMagnitude, 1.5f);
                        var c = Open(a[y * n + x]) + Open(b[y * n + x]) * a[y * n + x].a;
                        sh.AddDirectionalLight(d.normalized, c, w); one.AddDirectionalLight(d.normalized, Color.white, w);
                    }
            }
            // どの向きも 1 の光なら 1 になるようにそろえる
            var res = new Color[1]; one.Evaluate(new[] { Vector3.up }, res);
            var o = new float[27];
            for (int c = 0; c < 3; c++) for (int k = 0; k < 9; k++) o[c * 9 + k] = sh[c, k] / res[0].r;
            var dirs = new[] { Vector3.up, Vector3.down, Vector3.back, Vector3.right }; var got = new Color[4]; sh.Evaluate(dirs, got);
            Debug.Log($"[ILAB_LABPHOTO] {site.Name} まわりの光 上・下・手前・右：" + string.Join(" ", got.Select(c => (c / res[0].r).ToString("F2"))));
            return o;
        }

        static Mesh Ring(float r0, float r1, int seg, float atGate)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg;
                var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                v.Add(d * r0); v.Add(d * (d.x > 0.94f ? atGate : r1));
                if (i < seg) { int k = i * 2; t.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 }); }
            }
            var m = new Mesh { name = "Ring" };
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            if (m.normals[0].y < 0) throw new Exception("床の面が下を向いています");
            return m;
        }

        /// <summary>images.py が書いたキューブマップ（面ごと・段ごと、RGBA 8 bit）。</summary>
        static Cubemap Cube(string name, int size)
        {
            var raw = File.ReadAllBytes(_dir + $"Textures/{name}.bytes");
            var cube = new Cubemap(size, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm, UnityEngine.Experimental.Rendering.TextureCreationFlags.MipChain) { name = name, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            int at = 0;
            for (int f = 0; f < 6; f++)
                for (int m = 0; m < cube.mipmapCount; m++)
                {
                    cube.SetPixelData(raw, m, (CubemapFace)f, at);
                    at += (size >> m) * (size >> m) * 4;
                }
            if (at != raw.Length) throw new Exception($"{name} の大きさが合いません: {at} / {raw.Length}");
            cube.Apply(false, false);
            return Save(cube, _dir + name + ".asset");
        }

        static Mesh Tube(float r0, float r1, float y0, float y1, int seg)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg;
                var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                v.Add(d * r0 + Vector3.up * y0); v.Add(d * r1 + Vector3.up * y1);
                n.Add(d); n.Add(d); uv.Add(new Vector2((float)i / seg, 0)); uv.Add(new Vector2((float)i / seg, 1));
                if (i < seg) { int k = i * 2; t.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 }); }
            }
            var m = new Mesh { name = "Beam" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds();
            return m;
        }

        // ---------------- 撮影 ----------------
        static void Shoot(string prefix)
        {
            Directory.CreateDirectory(OutDir);
            const int w = 1920, h = 1080;
            var cam = new GameObject("Shot") { hideFlags = HideFlags.DontSave }.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 60f;
            var main = Camera.main;
            if (main != null) { cam.clearFlags = main.clearFlags; cam.backgroundColor = main.backgroundColor; }
            // Quest と同じく HDR なし・MSAA 4
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt; cam.allowHDR = false; cam.allowMSAA = true;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var wetArg = Arg("-ilabRain", "").Split(',');      // 実験場の床の濡れ：降り方, 濡れ, 時刻
            if (wetArg.Length == 3) Shader.SetGlobalVector("_IlabRain", new Vector4(float.Parse(wetArg[0]), float.Parse(wetArg[1]), float.Parse(wetArg[2]), 3f));
            foreach (var name in Arg("-ilabViews", "stand,overview,concept,left,right,table,arm,up").Split(','))
            {
                var (eye, look, fov) = Views[name];
                var lab = UnityEngine.Object.FindFirstObjectByType<PhotoLab>();
                if (lab != null) { lab.Enter(name.StartsWith("rain", StringComparison.Ordinal)); lab.SeeFrom(eye); }
                cam.transform.position = eye; cam.transform.LookAt(look); cam.fieldOfView = fov;
                cam.Render(); cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(OutDir, prefix + name + ".png"), tex.EncodeToPNG());
                var planes = GeometryUtility.CalculateFrustumPlanes(cam);
                int draws = 0; long tris = 0, all = 0;
                foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    var mesh = r.enabled ? r.GetComponent<MeshFilter>()?.sharedMesh : null;
                    if (mesh == null) continue;
                    long k = 0; for (int s = 0; s < mesh.subMeshCount; s++) k += mesh.GetIndexCount(s) / 3;
                    all += k;
                    if (!GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                    draws += mesh.subMeshCount; tris += k;
                }
                Debug.Log($"[ILAB_LABPHOTO] {prefix}{name} 描く回数 {draws} 三角形 {tris:N0}（全部で {all:N0}）");
            }
            UnityEngine.Object.DestroyImmediate(cam.gameObject);
        }
    }
}

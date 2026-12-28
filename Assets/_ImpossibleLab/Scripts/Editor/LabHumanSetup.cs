using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ImpossibleLab.EditorTools
{
    /// <summary>
    /// 実験に出る人の取り込み設定：人型（Humanoid）の骨、マテリアル、画像の大きさ、持つ小物。
    /// いまの人は、写真のような見た目の LabHumanPhoto（2026-12-26、D-117。SetupPhoto）。骨・服の形・靴・素足は前の人（LabHuman）と同じ。前の人は SetupPrevious で戻せる。
    /// 元のモデルは ArtSource/blender/lab_human.py・lab_human_props.py が書き出す。冪等。
    /// 3D Builds で作った人（LabPerson、D-109）は、利用者の決定で 2026-12-25 に前の人へ戻したので使っていない（D-114。SetupPerson で替えられる）。
    /// 単独の実行：Unity.exe -batchmode -quit -projectPath . -executeMethod ImpossibleLab.EditorTools.LabHumanSetup.Run
    /// </summary>
    public static class LabHumanSetup
    {
        public const string Dir = ProjectSetup.Root + "/Art/Characters/LabHuman";
        const string MatDir = Dir + "/Materials";
        public const string HumanPath = Dir + "/LabHuman.fbx";
        public const string PhotoDir = ProjectSetup.Root + "/Art/Characters/LabHumanPhoto";
        /// <summary>いまの人のモデル。</summary>
        public const string PhotoPath = PhotoDir + "/LabHumanPhoto.fbx";
        public const string PersonDir = ProjectSetup.Root + "/Art/Characters/LabPerson";
        public const string PersonPath = PersonDir + "/LabPerson.fbx";

        [MenuItem("IMPOSSIBLE LAB/実験に出る人を取り込む")]
        public static void Run()
        {
            var a = AssetDatabase.LoadAssetAtPath<LabAssets>(ProjectSetup.LabAssetsPath);
            if (a == null) { Debug.LogError("ILAB_HUMAN LabAssets not found"); return; }
            Setup(a);
            EditorUtility.SetDirty(a);
            AssetDatabase.SaveAssets();
        }

        public static void Setup(LabAssets a)
        {
            if (AssetDatabase.LoadMainAssetAtPath(PhotoPath) != null) SetupPhoto(a); else SetupPrevious(a);
            SetupProps(a);
            EditorUtility.SetDirty(a);
        }

        /// <summary>前の人（MPFB の男性、D-72・D-114）を取り込む。a.LabHuman をこの人に替える。</summary>
        public static void SetupPrevious(LabAssets a)
        {
            if (AssetDatabase.LoadMainAssetAtPath(HumanPath) == null) { Debug.Log("ILAB_HUMAN model not found (skip)"); return; }
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Dir, "Materials");

            // 画像：肌・服は 2048、ほかは 1024。髪・眉・まつげは透明の部分で切り抜く
            Texture2D Tex(string file, int max, bool normal = false, bool alpha = false)
            {
                string path = $"{Dir}/{file}";
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return null;
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.maxTextureSize = max;
                ti.alphaIsTransparency = alpha;
                ti.mipmapEnabled = true;
                ti.mipMapsPreserveCoverage = alpha; // 小さく見えるときも毛が痩せないように、縮めた画像の濃さを保つ
                ti.alphaTestReferenceValue = 0.45f;
                ti.anisoLevel = 4;
                ti.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            var skin = Tex("LabHuman_young_lightskinned_male_diffuse3.png", 2048);
            var suit = Tex("LabHuman_male_casualsuit01_diffuse.png", 2048);
            var suitN = Tex("LabHuman_male_casualsuit01_normal.png", 2048, normal: true);
            var shoes = Tex("LabHuman_shoes05_diffuse.png", 1024);
            var hair = Tex("LabHuman_short04_diffuse.png", 1024, alpha: true);
            var eye = Tex("LabHuman_brown_eye.png", 512);
            var brow = Tex("LabHuman_eyebrow001.png", 512, alpha: true);
            var feet = Tex("LabHuman_feet.png", 1024); // 靴の部品をはく発明で見せる素足（lab_human.py の 2b）
            var lash = Tex("LabHuman_eyelashes01.png", 512, alpha: true);

            var mSkin = Mat("LabHuman_Skin", skin, Color.white, 0.32f);
            var mSuit = Mat("LabHuman_Clothes", suit, Color.white, 0.18f, suitN);
            var mShoes = Mat("LabHuman_Shoes", shoes, Color.white, 0.3f);
            var mHair = Mat("LabHuman_Hair", hair, Color.white, 0.25f, cutoff: 0.45f, twoSided: true);
            var mEye = Mat("LabHuman_Eyes", eye, Color.white, 0.85f);
            var mBrow = Mat("LabHuman_Eyebrows", brow, Color.white, 0.1f, cutoff: 0.3f, twoSided: true);
            var mFeet = Mat("LabHuman_Feet", feet, Color.white, 0.32f);
            var mLash = Mat("LabHuman_Eyelashes", lash, Color.white, 0.1f, cutoff: 0.3f, twoSided: true);

            // 人：人型の骨（腕を水平にした T ポーズで書き出してある）。マテリアルは名前で置き換える
            string path = HumanPath;
            var mi = (ModelImporter)AssetImporter.GetAtPath(path);
            mi.globalScale = 1f; mi.useFileScale = true;
            mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = true; // ズボンのすそを長ぐつに入れる変形
            mi.importBlendShapeNormals = ModelImporterNormals.None;
            mi.importAnimation = false; mi.addCollider = false;
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.SaveAndReimport();
            foreach (var src in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Select(m => m.name).Distinct().ToList())
            {
                string n = src.ToLowerInvariant();
                var to = n.Contains("body") ? mSkin : n.Contains("casualsuit") ? mSuit : n.Contains("shoes") ? mShoes : n.Contains("feet") ? mFeet : n.Contains("short04") ? mHair
                    : n.Contains("low-poly") || n.Contains("eye") && !n.Contains("eyebrow") && !n.Contains("eyelash") ? mEye
                    : n.Contains("eyebrow") ? mBrow : n.Contains("eyelash") ? mLash : null;
                if (to != null) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), src), to);
                Debug.Log($"ILAB_HUMAN material {src} -> {(to != null ? to.name : "(none)")}");
            }
            mi.SaveAndReimport();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            Debug.Log($"ILAB_HUMAN avatar valid={avatar != null && avatar.isValid} human={avatar != null && avatar.isHuman}");
            a.LabHuman = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Debug.Log("ILAB_HUMAN prefab " + (a.LabHuman != null ? a.LabHuman.name : "null"));

            EditorUtility.SetDirty(a);
        }

        static void SetupProps(LabAssets a)
        {
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Dir, "Materials");
            // 持つ小物：軸の変換をメッシュに焼き込む（原点はスマホの画面の中心・袋の持ち手の上の端）
            string ppath = Dir + "/LabHumanProps.fbx";
            if (AssetImporter.GetAtPath(ppath) is ModelImporter pi)
            {
                pi.importCameras = false; pi.importLights = false; pi.importAnimation = false; pi.animationType = ModelImporterAnimationType.None;
                pi.bakeAxisConversion = true; pi.addCollider = false;
                pi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                var map = new (string, Material)[]
                {
                    ("MAT_PhoneBody", Mat("LabHuman_PhoneBody", null, new Color(0.08f, 0.085f, 0.09f), 0.6f, metallic: 0.6f)),
                    ("MAT_PhoneScreen", Mat("LabHuman_PhoneScreen", null, new Color(0.03f, 0.05f, 0.08f), 0.92f, emission: new Color(0.10f, 0.22f, 0.32f))),
                    ("MAT_Kraft", Mat("LabHuman_Kraft", null, new Color(0.62f, 0.46f, 0.30f), 0.12f)),
                    ("MAT_Rope", Mat("LabHuman_Rope", null, new Color(0.30f, 0.22f, 0.14f), 0.1f)),
                };
                foreach (var (src, m) in map) pi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), src), m);
                pi.SaveAndReimport();
                a.LabHumanProps = AssetDatabase.LoadAssetAtPath<GameObject>(ppath);
            }
        }

        /// <summary>写真のような人（D-117、lab_human.py -- photo と ArtSource/human/photo）を取り込む。a.LabHuman をこの人に替える。</summary>
        public static void SetupPhoto(LabAssets a)
        {
            if (!AssetDatabase.IsValidFolder(PhotoDir + "/Materials")) AssetDatabase.CreateFolder(PhotoDir, "Materials");
            Texture2D Tex(string file, int max, bool normal = false, bool alpha = false) => ImportTexture($"{PhotoDir}/{file}.png", max, normal, alpha);
            ImportHuman(a, PhotoPath, new System.Collections.Generic.Dictionary<string, Material>
            {
                ["LabHumanPhoto_Head"] = Mat("LabHumanPhoto_Head", Tex("Head", 2048), Color.white, 0.38f, Tex("Head_n", 2048, normal: true), bump: 0.8f),
                ["LabHumanPhoto_Hands"] = Mat("LabHumanPhoto_Hands", Tex("Hands", 1024), Color.white, 0.36f, Tex("Hands_n", 1024, normal: true), bump: 0.8f),
                ["LabHumanPhoto_Clothes"] = Mat("LabHumanPhoto_Clothes", Tex("Clothes", 2048), Color.white, 0.12f, Tex("Clothes_n", 2048, normal: true)),
                ["LabHumanPhoto_Shoes"] = Mat("LabHumanPhoto_Shoes", Tex("Shoes", 1024), Color.white, 0.35f, Tex("Shoes_n", 1024, normal: true), bump: 1.0f),
                ["LabHumanPhoto_Hair"] = Mat("LabHumanPhoto_Hair", Tex("Hair", 512, alpha: true), Color.white, 0.35f, cutoff: 0.4f, twoSided: true),
                ["LabHumanPhoto_Eyes"] = Mat("LabHumanPhoto_Eyes", Tex("Eyes", 1024), Color.white, 0.88f),
                ["LabHumanPhoto_Feet"] = Mat("LabHumanPhoto_Feet", Tex("Feet", 1024), Color.white, 0.32f),
            });
        }

        /// <summary>3D Builds で作った人（D-109。2026-12-25 に前の人へ戻したので使っていない）を取り込む。a.LabHuman をこの人に替える。</summary>
        public static void SetupPerson(LabAssets a)
        {
            if (AssetDatabase.LoadMainAssetAtPath(PersonPath) == null) { Debug.Log("ILAB_HUMAN person not found (skip)"); return; }
            if (!AssetDatabase.IsValidFolder(PersonDir + "/Materials")) AssetDatabase.CreateFolder(PersonDir, "Materials");

            Texture2D Tex(string file, int max, bool normal = false, bool alpha = false) => ImportTexture($"{PersonDir}/{file}.png", max, normal, alpha);
            var mats = new System.Collections.Generic.Dictionary<string, Material>
            {
                ["LabPerson_Skin"] = Mat("LabPerson_Skin", Tex("Skin", 2048), Color.white, 0.36f, Tex("Skin_n", 2048, normal: true)),
                ["LabPerson_Clothes"] = Mat("LabPerson_Clothes", Tex("Clothes", 2048), Color.white, 0.08f, Tex("Clothes_n", 2048, normal: true)),
                ["LabPerson_Shoes"] = Mat("LabPerson_Shoes", Tex("Shoes", 1024), Color.white, 0.28f, Tex("Shoes_n", 1024, normal: true)),
                ["LabPerson_Hair"] = Mat("LabPerson_Hair", Tex("Hair", 2048, alpha: true), Color.white, 0.38f, Tex("Hair_n", 2048, normal: true), cutoff: 0.45f, twoSided: true),
                ["LabPerson_Eyes"] = Mat("LabPerson_Eyes", Tex("Eye", 512), Color.white, 0.88f),
            };

            ImportHuman(a, PersonPath, mats);
        }

        /// <summary>画像の取り込み。透明の部分で切り抜く髪は、小さく見えるときも毛が痩せないように、縮めた画像の濃さを保つ。</summary>
        static Texture2D ImportTexture(string path, int max, bool normal, bool alpha)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) { Debug.LogError("ILAB_HUMAN texture not found " + path); return null; }
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.maxTextureSize = max;
            ti.alphaIsTransparency = alpha;
            ti.mipmapEnabled = true;
            ti.mipMapsPreserveCoverage = alpha;
            ti.alphaTestReferenceValue = 0.45f;
            ti.anisoLevel = 4;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>人型の骨（腕を水平にした T ポーズで書き出してある）のモデルを取り込み、a.LabHuman にする。マテリアルは名前で置き換える。</summary>
        static void ImportHuman(LabAssets a, string path, System.Collections.Generic.Dictionary<string, Material> mats)
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(path);
            mi.globalScale = 1f; mi.useFileScale = true;
            mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = true;     // ズボンのすそを長ぐつに入れる変形
            mi.importBlendShapeNormals = ModelImporterNormals.None;
            mi.importAnimation = false; mi.addCollider = false;
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.SaveAndReimport();
            foreach (var src in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Select(m => m.name).Distinct().ToList())
            {
                mats.TryGetValue(src, out var to);
                if (to != null) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), src), to);
                Debug.Log($"ILAB_HUMAN material {src} -> {(to != null ? to.name : "(none)")}");
            }
            mi.SaveAndReimport();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            Debug.Log($"ILAB_HUMAN avatar valid={avatar != null && avatar.isValid} human={avatar != null && avatar.isHuman}");
            a.LabHuman = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Debug.Log("ILAB_HUMAN prefab " + (a.LabHuman != null ? a.LabHuman.name : "null"));
            EditorUtility.SetDirty(a);
        }

        static Material Mat(string name, Texture baseMap, Color color, float smooth, Texture normal = null, float cutoff = -1f, bool twoSided = false,
            float metallic = 0f, Color? emission = null, float bump = 1f)
        {
            string path = $"{(name.StartsWith("LabPerson") ? PersonDir + "/Materials" : name.StartsWith("LabHumanPhoto") ? PhotoDir + "/Materials" : MatDir)}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", baseMap);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metallic);
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", bump); m.EnableKeyword("_NORMALMAP"); }
            else { m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP"); }
            bool clip = cutoff >= 0f;
            m.SetFloat("_AlphaClip", clip ? 1f : 0f);
            m.SetFloat("_Cutoff", clip ? cutoff : 0.5f);
            if (clip) m.EnableKeyword("_ALPHATEST_ON"); else m.DisableKeyword("_ALPHATEST_ON");
            m.renderQueue = clip ? (int)RenderQueue.AlphaTest : (int)RenderQueue.Geometry;
            m.SetFloat("_Cull", twoSided ? 0f : 2f);
            m.doubleSidedGI = twoSided;
            if (emission.HasValue)
            {
                m.SetColor("_EmissionColor", emission.Value);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            // 部屋と同じ光と色の仕上げで描く（D-105）。性質の名前は URP の Lit と同じなので、値はそのまま移る
            var part = Shader.Find("ImpossibleLab/PartLit");
            if (part != null)
            {
                int queue = m.renderQueue;
                m.shader = part;
                m.SetFloat("_A2M", clip ? 1f : 0f); m.SetFloat("_Mask", clip ? 14f : 15f);
                m.shaderKeywords = new[] { normal != null ? "_NORMALMAP" : null, clip ? "_ALPHATEST_ON" : null, emission.HasValue ? "_EMISSION" : null }.Where(k => k != null).ToArray();
                m.renderQueue = queue;
            }
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

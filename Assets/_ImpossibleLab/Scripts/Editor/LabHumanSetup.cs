using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ImpossibleLab.EditorTools
{
    /// <summary>
    /// 実験に出る人（Art/Characters/LabHuman）の取り込み設定：人型（Humanoid）の骨、URP のマテリアル、画像の大きさ、持つ小物。
    /// 元のモデルは ArtSource/blender/lab_human.py・lab_human_props.py が書き出す。冪等。
    /// 単独の実行：Unity.exe -batchmode -quit -projectPath . -executeMethod ImpossibleLab.EditorTools.LabHumanSetup.Run
    /// </summary>
    public static class LabHumanSetup
    {
        public const string Dir = ProjectSetup.Root + "/Art/Characters/LabHuman";
        const string MatDir = Dir + "/Materials";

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
            if (AssetDatabase.LoadMainAssetAtPath(Dir + "/LabHuman.fbx") == null) { Debug.Log("ILAB_HUMAN model not found (skip)"); return; }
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
            var lash = Tex("LabHuman_eyelashes01.png", 512, alpha: true);

            var mSkin = Mat("LabHuman_Skin", skin, Color.white, 0.32f);
            var mSuit = Mat("LabHuman_Clothes", suit, Color.white, 0.18f, suitN);
            var mShoes = Mat("LabHuman_Shoes", shoes, Color.white, 0.3f);
            var mHair = Mat("LabHuman_Hair", hair, Color.white, 0.25f, cutoff: 0.45f, twoSided: true);
            var mEye = Mat("LabHuman_Eyes", eye, Color.white, 0.85f);
            var mBrow = Mat("LabHuman_Eyebrows", brow, Color.white, 0.1f, cutoff: 0.3f, twoSided: true);
            var mLash = Mat("LabHuman_Eyelashes", lash, Color.white, 0.1f, cutoff: 0.3f, twoSided: true);

            // 人：人型の骨（腕を水平にした T ポーズで書き出してある）。マテリアルは名前で置き換える
            string path = Dir + "/LabHuman.fbx";
            var mi = (ModelImporter)AssetImporter.GetAtPath(path);
            mi.globalScale = 1f; mi.useFileScale = true;
            mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false;
            mi.importAnimation = false; mi.addCollider = false;
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.SaveAndReimport();
            foreach (var src in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Select(m => m.name).Distinct().ToList())
            {
                string n = src.ToLowerInvariant();
                var to = n.Contains("body") ? mSkin : n.Contains("casualsuit") ? mSuit : n.Contains("shoes") ? mShoes : n.Contains("short04") ? mHair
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
            EditorUtility.SetDirty(a);
        }

        static Material Mat(string name, Texture baseMap, Color color, float smooth, Texture normal = null, float cutoff = -1f, bool twoSided = false,
            float metallic = 0f, Color? emission = null)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", baseMap);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metallic);
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); }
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
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

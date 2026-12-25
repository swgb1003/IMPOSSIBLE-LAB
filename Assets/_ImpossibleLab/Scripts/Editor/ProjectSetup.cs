using System;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace ImpossibleLab.EditorTools
{
    /// <summary>
    /// プロジェクト設定と素材の生成。冪等（何度実行しても既存アセットを上書き破壊しない）。
    /// バッチ実行: Unity -batchmode -projectPath . -executeMethod ImpossibleLab.EditorTools.ProjectSetup.RunAll -quit
    /// </summary>
    public static class ProjectSetup
    {
        public const string Root = "Assets/_ImpossibleLab";
        public const string MatDir = Root + "/Art/Materials";
        public const string FontDir = Root + "/Art/Fonts";
        public const string ModelDir = Root + "/Art/Models";
        public const string SettingsDir = Root + "/Settings";
        public const string LabAssetsPath = Root + "/Settings/LabAssets.asset";

        [MenuItem("IMPOSSIBLE LAB/1. プロジェクト設定と素材を生成")]
        public static void RunAll()
        {
            ImportTmpEssentials();
            ConfigureUrp();
            ConfigureXr();
            ConfigurePlayer();
            var assets = CreateLabAssets();
            ExportProxyCatalog();
            AssetDatabase.SaveAssets();
            Debug.Log("ILAB_SETUP_DONE font=" + (assets.Font != null) + " materials=" + (assets.Concrete != null));
        }

        [MenuItem("IMPOSSIBLE LAB/2. 研究室シーンを生成")]
        public static void RunAllAndBuildScene()
        {
            RunAll();
            SceneBuilder.Build();
        }

        static void ImportTmpEssentials()
        {
            if (AssetDatabase.FindAssets("t:TMP_Settings").Length > 0) return;
            TMP_PackageResourceImporter.ImportResources(true, false, false);
            AssetDatabase.Refresh();
        }

        // ---------------- URP（Quest向けの軽量設定） ----------------
        static void ConfigureUrp()
        {
            Directory.CreateDirectory(SettingsDir);
            const string path = SettingsDir + "/URP_Quest.asset";
            const string rendererPath = SettingsDir + "/URP_Quest_Renderer.asset";
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (asset == null)
            {
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, rendererPath);
                ResourceReloader.ReloadAllNullIn(renderer, UniversalRenderPipelineAsset.packagePath);
                asset = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(asset, path);
            }
            asset.msaaSampleCount = 4;
            asset.supportsHDR = false;
            asset.renderScale = 1f;
            asset.supportsCameraDepthTexture = false;
            asset.supportsCameraOpaqueTexture = false;
            asset.shadowDistance = 8f; // 動かない物の影は焼き込み（シャドウマスク）。実行中の影は近くの動く物だけなので短くして細かくする
            SoftShadows(asset);
            EditorUtility.SetDirty(asset);
            GraphicsSettings.defaultRenderPipeline = asset;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = asset;
            }
            QualitySettings.SetQualityLevel(current, false);
        }

        /// <summary>
        /// 実行中の影（発明など近くの動く物）の縁を柔らかくする。品質は軽い Low（Quest 向け）。
        /// URP の設定の書き込み口が公開されていないので、保存される値を直接書く。
        /// </summary>
        public static void SoftShadows(UniversalRenderPipelineAsset asset)
        {
            var so = new SerializedObject(asset);
            so.FindProperty("m_SoftShadowsSupported").boolValue = true;
            so.FindProperty("m_SoftShadowQuality").intValue = 1; // Low
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------- XR（OpenXR / Meta Quest） ----------------
        /// <summary>Quest の描き方。MSAA の 4 倍の画像と奥行きをメモリーに書き出さない（切れていると、何も描かなくても 5 ms かかる。2026-12-24 に実機で測った）。</summary>
        static void QuestRendering(OpenXRSettings xr)
        {
            xr.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            xr.optimizeBufferDiscards = true;
            xr.symmetricProjection = true;          // 左右の目を同じ範囲で描く（2 回分の頂点の計算を分け合える）
            // 視界の外側を粗く描く。強さは PhotoLab が起動のときに決める
            xr.foveatedRenderingApi = OpenXRSettings.BackendFovationApi.SRPFoveation;
            xr.GetFeature<FoveatedRenderingFeature>().enabled = true;
            EditorUtility.SetDirty(xr);
        }

        /// <summary>Quest の描き方の設定だけを入れる（素材・シーンは作り直さない）。</summary>
        [MenuItem("IMPOSSIBLE LAB/9. Quest の描き方の設定を入れる")]
        public static void ApplyQuestRendering()
        {
            QuestRendering(OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android));
            AssetDatabase.SaveAssets();
        }

        static void ConfigureXr()
        {
            const BuildTargetGroup group = BuildTargetGroup.Android;
            Directory.CreateDirectory("Assets/XR/Settings");
            AssetDatabase.Refresh();
            if (!EditorBuildSettings.TryGetConfigObject<XRGeneralSettingsPerBuildTarget>(XRGeneralSettings.k_SettingsKey, out var targets))
            {
                targets = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(targets, "Assets/XR/Settings/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, targets, true);
            }
            if (!targets.HasSettingsForBuildTarget(group)) targets.CreateDefaultSettingsForBuildTarget(group);
            if (!targets.HasManagerSettingsForBuildTarget(group)) targets.CreateDefaultManagerSettingsForBuildTarget(group);
            targets.SettingsForBuildTarget(group).InitManagerOnStart = true;
            if (!XRPackageMetadataStore.AssignLoader(targets.ManagerSettingsForBuildTarget(group), "UnityEngine.XR.OpenXR.OpenXRLoader", group))
                Debug.LogWarning("ILAB: OpenXR loader assignment returned false (already assigned?)");
            FeatureHelpers.RefreshFeatures(group);
            var xr = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (xr == null) throw new InvalidOperationException("OpenXR settings are missing.");
            xr.GetFeature<MetaQuestFeature>().enabled = true;
            xr.GetFeature<MetaQuestTouchPlusControllerProfile>().enabled = true;
            xr.GetFeature<OculusTouchControllerProfile>().enabled = true;
            QuestRendering(xr);
            EditorUtility.SetDirty(targets);
            EditorUtility.SetDirty(targets.SettingsForBuildTarget(group));
            EditorUtility.SetDirty(targets.ManagerSettingsForBuildTarget(group));

            // XRI Starter Assets のテレポートは Interaction Layer 31 = "Teleport" を使う
            // InteractionLayerSettings は internal 型のため、アセットをシリアライズ経由で編集する（ビット31はマスクとして名前なしでも機能）
            foreach (var guid in AssetDatabase.FindAssets("t:InteractionLayerSettings"))
            {
                var obj = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                if (obj == null) continue;
                var so = new SerializedObject(obj);
                var names = so.FindProperty("m_LayerNames");
                if (names != null && names.isArray && names.arraySize > 31 && string.IsNullOrEmpty(names.GetArrayElementAtIndex(31).stringValue))
                {
                    names.GetArrayElementAtIndex(31).stringValue = "Teleport";
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(obj);
                }
            }
        }

        /// <summary>AI設計プロキシが読むカタログ（proxy/catalog.json）を C# のカタログから書き出す。</summary>
        /// <summary>部品のすき間の陰りの素材の型と、柔らかい影だけを設定する（ほかの素材・シーンは作り直さない）。</summary>
        [MenuItem("IMPOSSIBLE LAB/7. 部品の陰りと柔らかい影を設定")]
        public static void ApplyPartShade()
        {
            var a = AssetDatabase.LoadAssetAtPath<LabAssets>(LabAssetsPath);
            if (a != null) { a.PartShade = PartShadeMaterial(); EditorUtility.SetDirty(a); }
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(SettingsDir + "/URP_Quest.asset");
            if (urp != null) { SoftShadows(urp); EditorUtility.SetDirty(urp); }
            AssetDatabase.SaveAssets();
            Debug.Log($"PartShade: {(a != null && a.PartShade != null ? a.PartShade.shader.name : "なし")}, soft shadows: {urp?.supportsSoftShadows}");
        }

        [MenuItem("IMPOSSIBLE LAB/6. AIプロキシ用カタログを書き出す")]
        public static void ExportProxyCatalog()
        {
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "proxy");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "catalog.json");
            File.WriteAllText(path, ImpossibleLab.Core.LabCatalog.ToProxyJson() + "\n", new UTF8Encoding(false));
            Debug.Log("ILAB_CATALOG_EXPORTED " + path);
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "ImpossibleLab";
            PlayerSettings.productName = "IMPOSSIBLE LAB";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "jp.impossiblelab.vr");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel35;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            // AI設計プロキシ（開発中は adb reverse 経由の http://127.0.0.1）。HTTP は開発ビルドだけ許可する
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.insecureHttpOption = InsecureHttpOption.DevelopmentOnly;
            // XRI は Input System を使用
            var player = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            player.FindProperty("activeInputHandler").intValue = 1;
            player.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------- 素材 ----------------
        static LabAssets CreateLabAssets()
        {
            Directory.CreateDirectory(MatDir);
            var a = AssetDatabase.LoadAssetAtPath<LabAssets>(LabAssetsPath);
            if (a == null) { a = ScriptableObject.CreateInstance<LabAssets>(); AssetDatabase.CreateAsset(a, LabAssetsPath); }
            a.Font = CreateFont("NotoSansJP-Regular");
            a.FontBold = CreateFont("NotoSansJP-Bold");
            // 質感の画像（ArtSource/textures/make_lab_textures.py で作る。壁は Poly Haven white_plaster_02 CC0）。
            // UV は 1m = 1（Blender の lab_common.box_uv）。くり返し回数は 1m あたり
            a.Concrete = Textured(Lit("Concrete", LabTheme.SurfaceLab, 0.25f, 0f), "plaster", bump: 0.6f, tiling: 0.5f, smooth: 0.4f);
            a.MatteMetal = Textured(Lit("MatteMetal", new Color(0.62f, 0.66f, 0.70f), 0.45f, 0.7f), "brushed", bump: 0.35f, tiling: 4f, smooth: 0.7f);
            a.DarkMetal = Textured(Lit("DarkMetal", new Color(0.16f, 0.19f, 0.23f), 0.4f, 0.6f), "brushed", bump: 0.3f, tiling: 4f, smooth: 0.6f);
            a.RobotWhite = Textured(Lit("RobotWhite", new Color(0.93f, 0.94f, 0.95f), 0.62f, 0.05f), "plastic", bump: 0.5f, tiling: 3f, smooth: 0.7f); // つやのある白い樹脂
            a.Glass = Transparent(Lit("Glass", new Color(0.55f, 0.78f, 0.92f, 0.16f), 0.9f, 0f));
            a.AccentBlue = Emissive(Lit("AccentBlue", LabTheme.AccentPrimary, 0.6f, 0f), LabTheme.AccentPrimary * 0.6f);
            a.AccentOrange = Lit("AccentOrange", LabTheme.AccentWarning, 0.5f, 0f);
            a.Canopy = Transparent(Lit("Canopy", new Color(LabTheme.AccentLight.r, LabTheme.AccentLight.g, LabTheme.AccentLight.b, 0.42f), 0.8f, 0f));
            // 試作品のキャノピー：下の人は透けて見えるが、円盤としてはっきり見える水色（参考：描き直した画像）
            a.LensGlow = LensGlowMaterial();
            a.PartCanopy = Transparent(Lit("PartCanopy", new Color(0.74f, 0.87f, 0.97f, 0.85f), 0.55f, 0f));
            a.Mannequin = Lit("Mannequin", new Color(0.78f, 0.80f, 0.82f), 0.3f, 0f);
            a.WetZone = Transparent(Lit("WetZone", new Color(LabTheme.TextSecondary.r, LabTheme.TextSecondary.g, LabTheme.TextSecondary.b, 0.12f), 0.2f, 0f));
            a.MannequinHit = Transparent(Lit("WetZoneHit", new Color(LabTheme.AccentWarning.r, LabTheme.AccentWarning.g, LabTheme.AccentWarning.b, 0.35f), 0.2f, 0f));
            a.Ground = Lit("Ground", new Color(0.30f, 0.34f, 0.36f), 0.35f, 0f);
            a.RainParticle = Particle("RainParticle");
            a.RainDrop = RainDropMaterial();
            // 部品の素材（DNA の material）。樹脂は RobotWhite、ガラスは Glass を使う
            a.PartAluminum = Textured(Lit("PartAluminum", new Color(0.80f, 0.82f, 0.85f), 0.62f, 0.85f), "brushed", bump: 0.3f, tiling: 2f, smooth: 0.72f);
            a.PartSteel = Textured(Lit("PartSteel", new Color(0.42f, 0.44f, 0.47f), 0.5f, 0.9f), "brushed", bump: 0.3f, tiling: 2f, smooth: 0.62f);
            a.PartFabric = Lit("PartFabric", new Color(0.20f, 0.25f, 0.33f), 0.08f, 0f);
            a.PartFoam = Lit("PartFoam", new Color(0.86f, 0.84f, 0.76f), 0.03f, 0f);
            a.PartRubber = Lit("PartRubber", new Color(0.09f, 0.10f, 0.11f), 0.22f, 0f);
            a.PartShade = PartShadeMaterial();
            Surfaces(a);
            a.GlowOrange = Emissive(Lit("GlowOrange", LabTheme.AccentWarning, 0.4f, 0f), LabTheme.AccentWarning * 1.2f);
            a.LightPanel = Emissive(Lit("LightPanel", new Color(0.95f, 0.96f, 0.97f), 0.5f, 0f), new Color(1f, 0.99f, 0.98f) * 2.2f, bakeGI: true);
            bool old = !LabPhotoBuilder.Ready; // 従来の部屋のモデルは、写真版の研究所が無いときだけ使う（D-104）
            a.FloorConcrete = old ? FloorMaterial() : null;
            a.Screen = Emissive(Lit("Screen", new Color(0.02f, 0.08f, 0.16f), 0.8f, 0f), new Color(0.10f, 0.45f, 0.85f) * 1.6f);
            a.Sky = SkyMaterial();
            a.PlantLeaves = old ? LeavesMaterial() : null;
            a.CentralDevice = old ? ImportModel("CentralDevice", a) : null;
            a.LabRoom = old ? ImportModel("LabRoom", a) : null;
            a.LabDetails = old ? ImportModel("LabDetails", a) : null;
            a.RobotArm = old ? ImportModel("RobotArm", a) : null;
            a.Workbench = old ? ImportModel("Workbench", a) : null;
            a.GalleryCase = old ? ImportModel("GalleryCase", a) : null;
            a.Gate = old ? ImportModel("Gate", a) : null;
            a.Plant = old ? ImportModel("Plant", a) : null;
            a.PartKit = ImportModel("PartKit", a, bakeAxis: true);
            LabHumanSetup.Setup(a);
            a.Fader = Transparent(Unlit("Fader", new Color(0, 0, 0, 0)));
            a.Fader.renderQueue = 4000;
            a.RainSample = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/Data/Samples/Resources/ImpossibleLabSamples/handsfree_rain.json");
            EditorUtility.SetDirty(a);
            return a;
        }

        /// <summary>
        /// Blender で作ったモデル（ArtSource/blender から書き出した FBX）の取り込み設定。
        /// マテリアル（MAT_*）は LabAssets のマテリアルへ置き換え、モデル側のマテリアルは作らない。ファイルが無ければ null（シーンは従来の簡易形状）。
        /// </summary>
        static GameObject ImportModel(string name, LabAssets a, bool bakeAxis = false)
        {
            string path = $"{ModelDir}/{name}.fbx";
            if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) return null;
            mi.globalScale = 1f; mi.useFileScale = true;
            mi.importCameras = false; mi.importLights = false;
            mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
            mi.importBlendShapes = false; mi.addCollider = false;
            mi.isReadable = bakeAxis; // 部品キットは実行時に角の丸みを直す（ProductLook）ので頂点を読める必要がある
            mi.importNormals = ModelImporterNormals.Import;
            mi.generateSecondaryUV = !bakeAxis; // ライトの焼き込み用（部品キットは動く物なので不要）
            // 部品キットは DNA の大きさをそのまま掛けるので、軸の変換をメッシュに焼き込み、各部品の回転を無しにする
            mi.bakeAxisConversion = bakeAxis;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            var map = new (string, Material)[]
            {
                ("MAT_White", a.RobotWhite), ("MAT_Dark", a.DarkMetal), ("MAT_Metal", a.MatteMetal), ("MAT_Blue", a.AccentBlue),
                ("MAT_Orange", a.GlowOrange), ("MAT_Glass", a.Glass), ("MAT_LightWhite", a.LightPanel),
                ("MAT_Rubber", a.PartRubber), ("MAT_Floor", a.FloorConcrete), ("MAT_Wall", a.Concrete), ("MAT_Screen", a.Screen), ("MAT_PlantLeaves", a.PlantLeaves),
            };
            foreach (var (src, m) in map.Concat(bakeAxis ? PartMaterials() : new (string, Material)[0]))
                if (m != null) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), src), m);
            mi.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        /// <summary>CAD で作った部品の細部だけに使う素材（銅・真鍮・基板など。D-103）。名前は ArtSource/cad/part_kit/pd.py の MATS と同じ。</summary>
        static (string, Material)[] PartMaterials() => new (string, Material)[]
        {
            ("MAT_Copper", Surf(Lit("KitCopper", new Color(0.88f, 0.54f, 0.36f), 0.62f, 0.82f), "brushed", 0.7f, 1f, 1f)),
            ("MAT_Brass", Surf(Lit("KitBrass", new Color(0.90f, 0.75f, 0.44f), 0.62f, 0.82f), "brushed", 0.7f, 1f, 1f)),
            ("MAT_Pcb", Surf(Lit("KitPcb", new Color(0.10f, 0.30f, 0.23f), 0.62f, 0f), "pcb", 1f, 1f, 1f, 12.5f)),
            ("MAT_WireRed", Surf(Lit("KitWireRed", new Color(0.62f, 0.10f, 0.08f), 0.5f, 0f), "molded", 0.7f, 1f, 1f)),
            ("MAT_SolarCell", Surf(Lit("KitSolarCell", new Color(0.09f, 0.12f, 0.21f), 0.86f, 0f), "solar", 0.6f, 1f, 1f)),
            ("MAT_Gray", Surf(Lit("KitGray", new Color(0.50f, 0.53f, 0.56f), 0.48f, 0f), "molded", 1f, 1f, 1f)),
            ("MAT_Wood", Surf(Lit("KitWood", new Color(0.70f, 0.55f, 0.38f), 0.42f, 0f), "wood", 1f, 1f, 1f, 1.6f)),
            ("MAT_Paper", Surf(Lit("KitPaper", new Color(0.86f, 0.86f, 0.83f), 0.26f, 0f), "molded", 0.5f, 1f, 1f)),      // 光らない白（MAT_LightWhite は光る）
            ("MAT_Foam", Surf(Lit("KitFoam", new Color(0.80f, 0.78f, 0.70f), 0.1f, 0f), "foam", 1f, 1f, 1f)),
            ("MAT_Cloth", Surf(Lit("KitCloth", new Color(0.21f, 0.25f, 0.31f), 0.30f, 0f), "nylon", 0.8f, 1f, 1f)),
            ("MAT_Soil", Surf(Lit("KitSoil", new Color(0.23f, 0.17f, 0.12f), 0.08f, 0f), "soil", 1f, 1f, 1f)),
            ("MAT_Leaf", Surf(Lit("KitLeaf", new Color(0.27f, 0.46f, 0.18f), 0.45f, 0f), "leaf", 1f, 1f, 1f)),
            ("MAT_PartClear", Clear(Transparent(Lit("KitClear", new Color(0.86f, 0.93f, 0.95f, 0.16f), 0.93f, 0f)), "molded", 0.25f, 0f)),
            // 実験の道具（段ボールの荷物・水たまり・汚れなど。D-106）
            ("MAT_Carton", Surf(Lit("KitCarton", new Color(0.66f, 0.49f, 0.32f), 0.24f, 0f), "carton", 1f, 1f, 1f)),
            ("MAT_Tape", Surf(Lit("KitTape", new Color(0.60f, 0.44f, 0.25f), 0.72f, 0f), "vinyl", 0.25f, 0.5f, 1f)),
            ("MAT_Yellow", Surf(Lit("KitYellow", new Color(0.86f, 0.62f, 0.08f), 0.48f, 0f), "powder", 0.8f, 1f, 1f)),
            ("MAT_Water", Clear(Transparent(Lit("KitWater", new Color(0.42f, 0.52f, 0.56f, 0.30f), 0.97f, 0f)), "vinyl", 0.12f, 0f)),
            ("MAT_Stain", Clear(Transparent(Lit("KitStain", new Color(0.26f, 0.17f, 0.09f, 0.62f), 0.66f, 0f)), "molded", 1f, 1f)),
        };

        /// <summary>
        /// 部品キット（PartKit.fbx）だけを取り込み直す。シーンは作り直さない（光の焼き込みが外れるため。D-64）。
        /// Unity.exe -batchmode -quit -projectPath . -executeMethod ImpossibleLab.EditorTools.ProjectSetup.ReimportPartKit
        /// </summary>
        [MenuItem("IMPOSSIBLE LAB/部品キットを取り込み直す")]
        public static void ReimportPartKit()
        {
            AssetDatabase.Refresh();
            var a = AssetDatabase.LoadAssetAtPath<LabAssets>(LabAssetsPath);
            Surfaces(a);
            LabHumanSetup.Setup(a);
            a.PartKit = ImportModel("PartKit", a, bakeAxis: true);
            EditorUtility.SetDirty(a);
            AssetDatabase.SaveAssets();
            Debug.Log("[ILAB] PartKit を取り込み直しました：" + (a.PartKit != null));
        }

        const string PolyHavenDir = Root + "/Art/Textures/PolyHaven";

        /// <summary>床：Poly Haven の concrete_floor_worn_001（CC0、1K の色・法線）。テクスチャが無ければ単色。</summary>
        static Material FloorMaterial()
        {
            var m = Lit("FloorConcrete", new Color(0.92f, 0.93f, 0.94f), 0.55f, 0f);
            string dir = PolyHavenDir + "/concrete_floor_worn_001";
            var diff = ImportTexture($"{dir}/concrete_floor_worn_001_diff_1k_light.jpg", 1024, normal: false);
            var nor = ImportTexture($"{dir}/concrete_floor_worn_001_nor_gl_1k.jpg", 1024, normal: true);
            if (diff != null) m.SetTexture("_BaseMap", diff);
            if (nor != null) { m.SetTexture("_BumpMap", nor); m.SetFloat("_BumpScale", 0.6f); m.EnableKeyword("_NORMALMAP"); }
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>窓の外の空：Poly Haven の kloofendal_43d_clear（CC0、トーンマップ済みを 2048×1024 に縮小）を正距円筒のスカイボックスに。</summary>
        static Material SkyMaterial()
        {
            var tex = ImportTexture(PolyHavenDir + "/kloofendal_43d_clear/kloofendal_43d_clear_2k.jpg", 2048, normal: false, sky: true);
            if (tex == null) return null;
            string p = $"{MatDir}/Sky.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Skybox/Panoramic")); AssetDatabase.CreateAsset(m, p); }
            m.SetTexture("_MainTex", tex);
            m.SetFloat("_Exposure", 1.0f);
            m.SetFloat("_Rotation", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>観葉植物の葉：色＋切り抜き（アルファ）、両面。Quest では切り抜きの面積が小さいので負荷は小さい。</summary>
        static Material LeavesMaterial()
        {
            string dir = PolyHavenDir + "/potted_plant_02";
            var diff = ImportTexture($"{dir}/potted_plant_02_leaves_diff_alpha_1k.png", 1024, normal: false);
            if (diff == null) return null;
            var nor = ImportTexture($"{dir}/potted_plant_02_leaves_nor_gl_1k.png", 1024, normal: true);
            var m = Lit("PlantLeaves", Color.white, 0.35f, 0f);
            m.SetTexture("_BaseMap", diff);
            if (nor != null) { m.SetTexture("_BumpMap", nor); m.EnableKeyword("_NORMALMAP"); }
            m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.5f); m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.renderQueue = (int)RenderQueue.AlphaTest;
            m.SetOverrideTag("RenderType", "TransparentCutout");
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D ImportTexture(string path, int maxSize, bool normal, bool sky = false)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return null;
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.maxTextureSize = maxSize;
            ti.sRGBTexture = !normal;
            ti.mipmapEnabled = !sky;
            ti.wrapModeU = TextureWrapMode.Repeat;
            ti.wrapModeV = sky ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = !normal && !sky && path.EndsWith(".png");
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static TMP_FontAsset CreateFont(string fileName)
        {
            string fontPath = $"{FontDir}/{fileName}.ttf";
            string assetPath = $"{FontDir}/{fileName} SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null)
            {
                // ソース更新で増えたUI文字を追加で焼き込む
                existing.TryAddCharacters(CollectUiCharacters(), out _);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            if (font == null) { Debug.LogError("ILAB: font file missing " + fontPath + "（ライセンス済み Noto Sans JP を配置してください）"); return null; }
            var fa = TMP_FontAsset.CreateFontAsset(font, 48, 5, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            fa.name = fileName + " SDF";
            AssetDatabase.CreateAsset(fa, assetPath);
            fa.atlasTextures[0].name = fileName + " Atlas";
            AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
            fa.material.name = fileName + " Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            // UIで使う文字は事前に焼き込む（動的追加に依存しすぎない）
            fa.TryAddCharacters(CollectUiCharacters(), out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.LogWarning("ILAB: glyphs missing in " + fileName + ": " + missing.Length);
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            return fa;
        }

        static string CollectUiCharacters()
        {
            var set = new System.Collections.Generic.HashSet<char>();
            for (char c = (char)0x20; c < 0x7F; c++) set.Add(c);
            foreach (var f in Directory.GetFiles(Root, "*.*", SearchOption.AllDirectories).Where(p => p.EndsWith(".cs") || p.EndsWith(".json")))
                foreach (var ch in File.ReadAllText(f, Encoding.UTF8)) if (ch > 0x7F && !char.IsControl(ch) && !char.IsSurrogate(ch)) set.Add(ch);
            foreach (var ch in "ぁあぃいぅうぇえぉおかがきぎくぐけげこごさざしじすずせぜそぞただちぢっつづてでとどなにぬねのはばぱひびぴふぶぷへべぺほぼぽまみむめもゃやゅゆょよらりるれろわをんァアィイゥウェエォオカガキギクグケゲコゴサザシジスズセゼソゾタダチヂッツヅテデトドナニヌネノハバパヒビピフブプヘベペホボポマミムメモャヤュユョヨラリルレロワヲンヴー、。「」・！？（）") set.Add(ch);
            return new string(set.ToArray());
        }

        /// <summary>
        /// 部品のすき間の陰りつきの素材の型（Art/Shaders/PartLit.shader）。実行中に部品の素材の性質を写して使う（PartShading）。
        /// シェーダーをビルドに含めるため、素材の形で LabAssets から指す。
        /// </summary>
        public static Material PartShadeMaterial()
        {
            var shader = Shader.Find("ImpossibleLab/PartLit");
            if (shader == null) { Debug.LogWarning("ImpossibleLab/PartLit が見つかりません"); return null; }
            string p = $"{MatDir}/PartShade.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, p); }
            m.shader = shader;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// 部品・試作品・実験の道具の素材を、部屋と同じ光で描く PartLit／PartClear にし、実寸の質感（ArtSource/textures/part_surfaces.py）を付ける（D-105）。
        /// 色・つや・金属の値は、上で決めたものから、写真で見慣れた実物に近づけたもの。
        /// </summary>
        static void Surfaces(LabAssets a)
        {
            Surf(Look(a.RobotWhite, new Color(0.90f, 0.905f, 0.905f), 0.56f, 0f), "molded", 1f, 1f, 1f);
            Surf(Look(a.MatteMetal, new Color(0.80f, 0.81f, 0.82f), 0.60f, 0.82f), "brushed", 0.8f, 1f, 1f);
            Surf(Look(a.DarkMetal, new Color(0.15f, 0.165f, 0.18f), 0.46f, 0f), "powder", 0.9f, 1f, 1f);
            Surf(Look(a.PartAluminum, new Color(0.84f, 0.845f, 0.855f), 0.54f, 0.72f), "blasted", 1f, 1f, 1f);
            Surf(Look(a.PartSteel, new Color(0.74f, 0.745f, 0.75f), 0.66f, 0.88f), "brushed", 1f, 1f, 1f);
            Surf(Look(a.PartFabric, new Color(0.20f, 0.25f, 0.33f), 0.28f, 0f), "nylon", 0.8f, 1f, 1f);
            Surf(Look(a.PartFoam, new Color(0.86f, 0.84f, 0.76f), 0.06f, 0f), "foam", 1f, 1f, 1f);
            Surf(Look(a.PartRubber, new Color(0.095f, 0.10f, 0.105f), 0.34f, 0f), "rubber", 1f, 1f, 1f);
            // 色の付いた飾り・表示灯：成形樹脂の色が主で、光はわずか（どこも光っていると作り物に見える）
            Surf(Glow(Look(a.AccentBlue, new Color(0.03f, 0.50f, 0.80f), 0.62f, 0f), 0.22f), "molded", 0.8f, 1f, 1f);
            Surf(Glow(Look(a.GlowOrange, new Color(0.93f, 0.46f, 0.05f), 0.55f, 0f), 0.16f), "molded", 1f, 1f, 1f);
            Surf(a.LightPanel, "molded", 0.5f, 0f, 1f);
            Surf(a.Screen, "molded", 0.1f, 0f, 0.6f);
            Surf(Look(a.AccentOrange, LabTheme.AccentWarning, 0.54f, 0f), "molded", 1f, 1f, 1f);
            Surf(a.Mannequin, "molded", 1f, 1f, 1f);
            // 傘の布：半透明のビニール。骨とセンサーがうっすら透け、窓が映る
            Clear(Look(a.PartCanopy, new Color(0.62f, 0.76f, 0.86f, 0.60f), 0.76f, 0f), "vinyl", 0.8f, 0.7f);
            Clear(a.Glass, "molded", 0.15f, 0f);
            if (a.RainDrop == null) a.RainDrop = RainDropMaterial();
        }

        static Material Glow(Material m, float k) { m.SetColor("_EmissionColor", m.GetColor("_BaseColor") * k); return m; }

        static Material Look(Material m, Color c, float smooth, float metal)
        {
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            m.SetTexture("_BaseMap", null); m.SetTextureScale("_BaseMap", Vector2.one); m.SetTexture("_BumpMap", null);
            return m;
        }

        /// <summary>実寸の質感を付ける。bump・color・gloss：凹凸・濃淡・つやのむらの強さ、perMeter：1 m あたりのくり返し（標準は 1 枚 16 cm）。</summary>
        static Material Surf(Material m, string surface, float bump, float color, float gloss, float perMeter = 6.25f, string shader = "ImpossibleLab/PartLit")
        {
            var sh = Shader.Find(shader);
            var t = ImportSurface($"{Root}/Art/Textures/Parts/Surf_{surface}.png");
            if (sh == null || t == null) { Debug.LogWarning($"質感 {surface} または {shader} がありません"); return m; }
            bool glow = m.IsKeywordEnabled("_EMISSION");
            m.shader = sh;
            m.shaderKeywords = glow ? new[] { "_EMISSION", "_SURF" } : new[] { "_SURF" };
            m.SetTexture("_SurfMap", t);
            m.SetFloat("_SurfBump", bump); m.SetFloat("_SurfColor", color); m.SetFloat("_SurfGloss", gloss); m.SetFloat("_SurfTile", perMeter);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>透ける部品（傘の布・ガラス・透明な樹脂）。cloth：1＝布（裏からの光を通す）、0＝すきとおる板。</summary>
        static Material Clear(Material m, string surface, float bump, float cloth)
        {
            Surf(m, surface, bump, 1f, 1f, 6.25f, "ImpossibleLab/PartClear");
            m.SetFloat("_Cloth", cloth); m.SetFloat("_Surface", 1f);
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>質感の画像の取り込み（色ではないので sRGB にしない。Quest では ASTC 4×4）。</summary>
        static Texture2D ImportSurface(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter t)) return null;
            var before = EditorJsonUtility.ToJson(t);
            t.textureType = TextureImporterType.Default; t.sRGBTexture = false; t.mipmapEnabled = true; t.streamingMipmaps = false;
            t.alphaSource = TextureImporterAlphaSource.FromInput; t.alphaIsTransparency = false;
            t.wrapMode = TextureWrapMode.Repeat; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 4; t.maxTextureSize = 512;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            var p = t.GetPlatformTextureSettings("Android");
            p.overridden = true; p.maxTextureSize = 512; p.format = TextureImporterFormat.ASTC_4x4; p.compressionQuality = 100;
            t.SetPlatformTextureSettings(p);
            if (EditorJsonUtility.ToJson(t) != before) t.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material Lit(string name, Color c, float smooth, float metal)
        {
            string p = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// 質感の画像を貼る：色の画像（A＝つやの割合。Smoothness と掛け合わせる）と法線。金属度はマテリアルの値のまま。
        /// 画像が無ければ何もしない（従来の単色）。
        /// </summary>
        static Material Textured(Material m, string set, float bump, float tiling, float smooth)
        {
            string dir = Root + "/Art/Textures/Lab";
            var baseTex = ImportTexture($"{dir}/{set}_base.png", 1024, normal: false);
            string norPath = File.Exists($"{dir}/{set}_nor_gl.png") ? $"{dir}/{set}_nor_gl.png" : $"{dir}/{set}_nor_gl.jpg";
            var nor = ImportTexture(norPath, 1024, normal: true);
            if (baseTex == null || nor == null) return m;
            m.SetTexture("_BaseMap", baseTex);
            m.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            m.SetTexture("_BumpMap", nor);
            m.SetFloat("_BumpScale", bump);
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_SmoothnessTextureChannel", 1f);
            m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            m.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Unlit(string name, Color c)
        {
            string p = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, p); }
            m.SetColor("_BaseColor", c);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material RainDropMaterial()
        {
            var shader = Shader.Find("ImpossibleLab/RainDrop");
            if (shader == null) { Debug.LogWarning("ImpossibleLab/RainDrop が見つかりません"); return null; }
            string p = $"{MatDir}/RainDrop.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, p); }
            m.shader = shader; m.SetFloat("_Alpha", 0.5f); m.SetFloat("_Bright", 1.3f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Particle(string name)
        {
            string p = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, p); }
            m.SetColor("_BaseColor", Color.white);
            Transparent(m);
            return m;
        }

        static Material Emissive(Material m, Color e, bool bakeGI = false)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", e);
            // bakeGI：光る面を焼き込みの光源にする（天井の照明パネルなど。実行中の負担はない）
            m.globalIlluminationFlags = bakeGI ? MaterialGlobalIlluminationFlags.BakedEmissive : MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>URP Lit/Unlit を半透明（アルファブレンド）にする。Questでは使用箇所を最小限にする。</summary>
        /// <summary>レンズの光のにじみ：中心が明るく外へ向かって消える円（64px の画像をコードで作る）を、加算で重ねる。</summary>
        static Material LensGlowMaterial()
        {
            string tp = Root + "/Art/Textures/LensGlow.png";
            if (!File.Exists(tp))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(tp));
                const int n = 64;
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1f - r);
                        a = a * a * (3f - 2f * a); // なめらかに消える
                        t.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                    }
                File.WriteAllBytes(tp, t.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(tp);
            }
            var tex = ImportTexture(tp, 64, normal: false);
            if (tex != null && AssetImporter.GetAtPath(tp) is TextureImporter ti && ti.wrapMode != TextureWrapMode.Clamp)
            {
                ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport();
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
            }
            var m = Transparent(Unlit("LensGlow", new Color(0.35f, 0.75f, 1f, 0.9f)));
            m.SetFloat("_DstBlend", (float)BlendMode.One); // 加算（明るく光る）
            m.SetFloat("_Cull", 0f);                       // 両面
            if (tex != null) m.SetTexture("_BaseMap", tex);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Transparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

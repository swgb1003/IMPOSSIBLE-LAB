using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace ImpossibleLab.EditorTools
{
    /// <summary>
    /// 単一Hubシーン（仕様22章）を生成する。中央研究室＋実験ゲート＋RainLab。
    /// 研究室は写真のような研究所（LabPhotoBuilder、D-104）。その形と画像が無いときだけ、従来の部屋（モデル、無ければ基本形状）を組み立てる。
    /// </summary>
    public static class SceneBuilder
    {
        public const string ScenePath = ProjectSetup.Root + "/Scenes/LabHub.unity";
        const string SamplesRoot = "Assets/Samples/XR Interaction Toolkit/3.0.8";
        static LabAssets A;
        // 実験場は窓（奥の壁 +Z）から見えないよう、窓のない手前の壁の向こうに置く
        internal static readonly Vector3 RainLabPos = new Vector3(0, 0, -80);

        public static void Build()
        {
            A = AssetDatabase.LoadAssetAtPath<LabAssets>(ProjectSetup.LabAssetsPath);
            if (A == null || A.Font == null) throw new System.InvalidOperationException("LabAssets/フォントが未生成です。先に ProjectSetup.RunAll を実行してください。");
            LabTheme.Font = A.Font; LabTheme.FontBold = A.FontBold;

            bool photo = LabPhotoBuilder.Ready;
            if (photo) { LabPhotoBuilder.Import(); DropOldRoom(A); }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.78f, 0.82f, 0.88f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.58f, 0.62f);
            RenderSettings.ambientGroundColor = new Color(0.52f, 0.54f, 0.57f); // 明るい床からの照り返し（天井・下向きの面）
            RenderSettings.fog = false;
            if (A.Sky != null) RenderSettings.skybox = A.Sky;
            var lightGo = new GameObject("Key Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.1f; light.color = new Color(1f, 0.99f, 0.97f); // 白寄り（焼き込みで暖色にくすまないように）
            light.shadows = LightShadows.Soft;
            // 直接光と影は従来どおり実行中に計算し、壁・床で跳ね返る柔らかい光（間接光）と角の暗さだけを焼き込む
            light.lightmapBakeType = LightmapBakeType.Mixed;
            lightGo.transform.rotation = Quaternion.Euler(52, -30, 0);

            var env = new GameObject("Environment").transform;
            LabPhotoBuilder.Parts room = null;
            Transform displayPoint, gateL, gateR; Renderer ring; GameObject hologram; Transform[] arms;
            var lab = photo ? BuildPhotoLab(env, out room, out displayPoint, out ring, out hologram, out arms, out gateL, out gateR)
                : BuildCentralLab(env, out displayPoint, out ring, out hologram, out arms, out gateL, out gateR);
            GameObject hall = null;
            var rain = BuildRainLab(env, photo && LabPhotoBuilder.RainReady, ref hall);

            // ---- XR ----
            new GameObject("XR Interaction Manager").AddComponent<XRInteractionManager>();
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(XRUIInputModule));
            var originPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SamplesRoot + "/Starter Assets/Prefabs/XR Origin (XR Rig).prefab");
            if (originPrefab == null) throw new System.InvalidOperationException("XRI Starter Assets の XR Origin が見つかりません");
            var originGo = (GameObject)PrefabUtility.InstantiatePrefab(originPrefab);
            var playerSpot = lab.Find("WorkshopPlayerSpot");
            originGo.transform.SetPositionAndRotation(playerSpot.position, playerSpot.rotation);
            var origin = originGo.GetComponent<XROrigin>();
            // テレポート＋スナップターンを標準に（仕様21.3）
            foreach (var m in originGo.GetComponentsInChildren<ControllerInputActionManager>(true))
            {
                m.smoothMotionEnabled = false;
                m.smoothTurnEnabled = false;
                EditorUtility.SetDirty(m);
            }
            var cam = origin.Camera;
            cam.nearClipPlane = 0.05f;
            cam.backgroundColor = new Color(0.62f, 0.70f, 0.78f);
            cam.clearFlags = A.Sky != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            var faderQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            faderQuad.name = "Fader";
            Object.DestroyImmediate(faderQuad.GetComponent<Collider>());
            faderQuad.transform.SetParent(cam.transform, false);
            faderQuad.transform.localPosition = new Vector3(0, 0, 0.08f);
            faderQuad.transform.localScale = new Vector3(0.6f, 0.6f, 1f);
            var fr = faderQuad.GetComponent<MeshRenderer>();
            fr.sharedMaterial = A.Fader; fr.shadowCastingMode = ShadowCastingMode.Off; fr.enabled = false;
            var fader = cam.gameObject.AddComponent<ScreenFader>();
            fader.Quad = fr;

            var simPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SamplesRoot + "/XR Device Simulator/XR Device Simulator.prefab");
            if (simPrefab != null)
            {
                var sim = (GameObject)PrefabUtility.InstantiatePrefab(simPrefab);
                sim.AddComponent<EditorOnlyObject>();
            }

            // ---- App / UI ----
            var consoleRoot = new GameObject("ConsoleRoot").transform;
            var appGo = new GameObject("IMPOSSIBLE LAB App");
            var app = appGo.AddComponent<LabApp>();
            app.Assets = A;
            app.DisplayPoint = displayPoint;
            app.WorkshopPlayerSpot = playerSpot;
            app.WorkshopConsoleSpot = lab.Find("WorkshopConsoleSpot");
            app.RobotArmJoints = arms;
            app.RingLight = ring;
            app.Hologram = hologram;
            app.GateDoorLeft = gateL; app.GateDoorRight = gateR;
            if (photo) { app.GateClosed = 0f; app.GateSlide = 1.42f; app.Photo = AddPhotoLab(room, hall, light, origin); }
            app.RainLab = rain;
            app.Origin = origin;
            app.Fader = fader;
            app.ConsoleRoot = consoleRoot;
            var ui = appGo.AddComponent<LabUI>();
            ui.App = app; ui.ConsoleRoot = consoleRoot;

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            if (!photo) AddLightProbes(displayPoint);
            // 雨の実験室は焼き込みに含めない（研究室から離れていて光の基準点が無く、真っ黒になったため）。
            // 従来どおり実行中の光と影、環境光で照らす
            foreach (var r in rain.GetComponentsInChildren<MeshRenderer>(true))
            {
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, GameObjectUtility.GetStaticEditorFlags(r.gameObject) & ~StaticEditorFlags.ContributeGI);
                r.lightProbeUsage = LightProbeUsage.Off;
            }
            BakeLighting(); // 写真版の研究所は対象に入らない（光は画像に焼いてある）。実験場のまわりの光と、空の映り込みを作るために行う
            if (photo) { AddPhotoProbe("DisplayReflectionProbe", new Vector3(0, 4f, 0), new Vector3(24f, 9f, 24f), LabPhotoBuilder.Probe); if (hall != null) AddPhotoProbe("RainReflectionProbe", RainLabPos + new Vector3(0, 4.3f, -2f), new Vector3(21f, 9f, 21f), LabPhotoBuilder.RainProbe); }
            else BakeDisplayProbe(displayPoint);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("ILAB_SCENE_BUILT " + ScenePath);
        }

        // ================= 写真のような研究所（D-104） =================
        /// <summary>従来の部屋のモデルへの参照を外す（アプリに入れないため。モデルのファイルは残す）。</summary>
        static void DropOldRoom(LabAssets a)
        {
            a.CentralDevice = a.LabRoom = a.LabDetails = a.RobotArm = a.Workbench = a.GalleryCase = a.Gate = a.Plant = null;
            a.FloorConcrete = a.PlantLeaves = null;
            EditorUtility.SetDirty(a);
        }

        /// <summary>部屋・当たり判定・役割のある場所（発明品の表示位置、案内の文字、立ち位置、操作パネル）を置く。場所は従来の研究室と同じ。</summary>
        static Transform BuildPhotoLab(Transform env, out LabPhotoBuilder.Parts room, out Transform displayPoint, out Renderer ring, out GameObject hologram,
            out Transform[] arms, out Transform gateL, out Transform gateR)
        {
            var lab = new GameObject("CENTRAL LAB").transform;
            lab.SetParent(env, false);
            room = LabPhotoBuilder.Place(lab);
            foreach (var floor in LabPhotoBuilder.Colliders(lab)) AddTeleport(floor);
            var table = Cyl("InventionTable_Base", lab, new Vector3(0, 0.45f, 0), new Vector3(3.16f, 0.45f, 3.16f), A.RobotWhite);
            Object.DestroyImmediate(table.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(table.GetComponent<MeshFilter>());
            displayPoint = AddDisplayPoint(lab);
            hologram = AddHologram(lab);
            // 後ろが明るい草原なので、白い文字に濃い青の影を付けて読めるようにする
            var holo = hologram.GetComponentInChildren<TMP_Text>();
            holo.color = new Color(0.94f, 0.98f, 1f);
            holo.fontSharedMaterial = LabPhotoBuilder.HologramText(holo.fontSharedMaterial);
            AddWorkshopSpots(lab);
            ring = room.Ring; arms = room.Shoulders; gateL = room.DoorL; gateR = room.DoorR;
            return lab;
        }

        static PhotoLab AddPhotoLab(LabPhotoBuilder.Parts room, GameObject hall, Light key, XROrigin origin)
        {
            var p = new GameObject("PhotoLab").AddComponent<PhotoLab>();
            p.Room = room.Room; p.Upstairs = room.Upstairs; p.BehindGate = room.BehindGate; p.GateDoor = room.DoorR;
            p.Ring = room.Ring; p.Beam = room.Beam;
            p.KeyLight = key; p.Eye = origin.Camera; p.Origin = origin.transform;
            p.RainRoom = hall; p.HubEnv = LabPhotoBuilder.HubEnv; p.RainEnv = hall != null ? LabPhotoBuilder.RainEnv : null;
            // 研究所は、天井の装置の光の輪が真上から照らす向き。実験場は、試験区画の真上のやぐらの灯（写真版が無ければ従来の灯のまま）
            p.Rain = hall != null ? new PhotoLab.Sun { Euler = new Vector3(66, 24, 0), Color = new Color(1f, 0.97f, 0.93f), Intensity = 0.6f, Shadow = 0.6f }
                : new PhotoLab.Sun { Euler = key.transform.eulerAngles, Color = key.color, Intensity = key.intensity, Shadow = key.shadowStrength };
            p.Hub = new PhotoLab.Sun { Euler = new Vector3(62, -24, 0), Color = new Color(1f, 0.96f, 0.90f), Intensity = 0.55f, Shadow = 0.55f };
            return p;
        }

        /// <summary>動く物のつやに映る部屋（部屋と窓の外を写した画像。LabPhotoBuilder が作る）。</summary>
        static void AddPhotoProbe(string name, Vector3 at, Vector3 size, Texture room)
        {
            var go = new GameObject(name);
            go.transform.position = at;
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom;
            probe.size = size;
            probe.importance = 1;
            probe.customBakedTexture = room;
        }

        /// <summary>発明品の表示位置。</summary>
        static Transform AddDisplayPoint(Transform lab)
        {
            var t = new GameObject("DisplayPoint").transform;
            t.SetParent(lab, false);
            t.localPosition = new Vector3(0, 1.45f, 0);
            return t;
        }

        /// <summary>AI INVENTOR のホログラム表示（待機時のみ）。</summary>
        static GameObject AddHologram(Transform lab)
        {
            var g = new GameObject("Hologram");
            g.transform.SetParent(lab, false);
            var c = SignCanvas("HoloText", g.transform, new Vector3(0, 1.75f, -0.2f), Quaternion.identity, new Vector2(900, 300));
            var t = UiKit.Text(c.transform, "<size=60%>どんな発明をしますか？</size>", 90, LabTheme.AccentLight, bold: true, align: TextAlignmentOptions.Center);
            UiKit.Stretch(t.rectTransform);
            return g;
        }

        /// <summary>立ち位置とコンソール（正面約1.2m・やや下向き）。</summary>
        static void AddWorkshopSpots(Transform lab)
        {
            foreach (var (name, at) in new[] { ("WorkshopPlayerSpot", new Vector3(0, 0, -3.3f)), ("WorkshopConsoleSpot", new Vector3(0, 1.0f, -2.1f)) })
            {
                var t = new GameObject(name).transform;
                t.SetParent(lab, false); t.localPosition = at; t.localRotation = Quaternion.identity;
            }
        }

        // ================= CENTRAL LAB（従来の部屋） =================
        static Transform BuildCentralLab(Transform env, out Transform displayPoint, out Renderer ring, out GameObject hologram,
            out Transform[] arms, out Transform gateL, out Transform gateR)
        {
            var lab = new GameObject("CENTRAL LAB").transform;
            lab.SetParent(env, false);
            // 床（約12m×12m＋周辺）・壁・天井梁
            var floor = Box("Floor", lab, new Vector3(0, -0.05f, 0), new Vector3(16, 0.1f, 16), A.Concrete);
            AddTeleport(floor);
            Box("Wall_Back", lab, new Vector3(0, 2.5f, 8), new Vector3(16, 5, 0.2f), A.Concrete);
            Box("Wall_Left", lab, new Vector3(-8, 2.5f, 0), new Vector3(0.2f, 5, 16), A.Concrete);
            Box("Wall_Right_A", lab, new Vector3(8, 2.5f, -4.75f), new Vector3(0.2f, 5, 6.5f), A.Concrete);
            Box("Wall_Right_B", lab, new Vector3(8, 2.5f, 4.75f), new Vector3(0.2f, 5, 6.5f), A.Concrete);
            Box("Wall_Right_Top", lab, new Vector3(8, 4.25f, 0), new Vector3(0.2f, 1.5f, 3f), A.Concrete);
            Box("Wall_Front", lab, new Vector3(0, 2.5f, -8), new Vector3(16, 5, 0.2f), A.Concrete);
            if (A.LabRoom != null) PlaceLabRoom(lab);
            if (A.LabDetails != null) Place(A.LabDetails, "LabDetails", lab, Vector3.zero, Quaternion.identity);
            else
            {
                // 窓（ガラス帯）と柱
                Box("Window_Back", lab, new Vector3(0, 3.2f, 7.88f), new Vector3(13, 1.6f, 0.05f), A.Glass);
                for (int i = -3; i <= 3; i++) Box("Pillar_" + i, lab, new Vector3(i * 2.2f, 2.5f, 7.75f), new Vector3(0.25f, 5, 0.25f), A.MatteMetal);
                Box("CeilingBeam_X", lab, new Vector3(0, 4.9f, 0), new Vector3(16, 0.25f, 0.4f), A.MatteMetal);
                Box("CeilingBeam_Z", lab, new Vector3(0, 4.9f, 0), new Vector3(0.4f, 0.25f, 16), A.MatteMetal);
            }

            if (A.CentralDevice != null) ring = PlaceCentralDevice(lab);
            else
            {
                Cyl("FloorPlate", lab, new Vector3(0, 0.004f, 0), new Vector3(5.2f, 0.004f, 5.2f), A.DarkMetal);
                Cyl("FloorPlateInner", lab, new Vector3(0, 0.008f, 0), new Vector3(4.9f, 0.004f, 4.9f), A.Concrete);
                // 中央発明台（直径3m）
                Cyl("InventionTable_Base", lab, new Vector3(0, 0.42f, 0), new Vector3(3.0f, 0.42f, 3.0f), A.RobotWhite);
                Cyl("InventionTable_Rim", lab, new Vector3(0, 0.86f, 0), new Vector3(3.1f, 0.03f, 3.1f), A.DarkMetal);
                Cyl("InventionTable_Top", lab, new Vector3(0, 0.9f, 0), new Vector3(2.3f, 0.02f, 2.3f), A.MatteMetal);
                for (int i = 0; i < 12; i++)
                {
                    float ang = i * 30f * Mathf.Deg2Rad;
                    Box("Vent_" + i, lab, new Vector3(Mathf.Sin(ang) * 1.51f, 0.45f, Mathf.Cos(ang) * 1.51f), new Vector3(0.5f, 0.25f, 0.02f), A.DarkMetal)
                        .transform.rotation = Quaternion.Euler(0, i * 30f, 0);
                }
                // 天井の円環構造と照明（イベント時のみ明るく）
                Cyl("CeilingRing", lab, new Vector3(0, 4.4f, 0), new Vector3(3.6f, 0.25f, 3.6f), A.MatteMetal);
                var ringGo = Cyl("RingLight", lab, new Vector3(0, 4.13f, 0), new Vector3(3.0f, 0.02f, 3.0f), A.AccentBlue, isStatic: false);
                ring = ringGo.GetComponent<Renderer>();
                Cyl("HoloGlass", lab, new Vector3(0, 1.7f, 0), new Vector3(1.6f, 0.78f, 1.6f), A.Glass);
                Cyl("HoloEmitter", lab, new Vector3(0, 0.93f, 0), new Vector3(1.4f, 0.02f, 1.4f), A.AccentBlue);
            }

            displayPoint = AddDisplayPoint(lab);
            hologram = AddHologram(lab);

            // ロボットアーム（演出物）。モデルがあれば肩（ARM_Upper）を関節として使う
            var joints = new List<Transform>();
            foreach (float side in new[] { -1f, 1f })
            {
                var root = new GameObject(side < 0 ? "RobotArm_L" : "RobotArm_R").transform;
                root.SetParent(lab, false);
                root.localPosition = new Vector3(2.1f * side, 0, 0.6f);
                if (A.RobotArm != null) { joints.Add(PlaceRobotArm(root)); continue; }
                root.localRotation = Quaternion.Euler(0, side < 0 ? 60 : -60, 0);
                Cyl("Base", root, new Vector3(0, 0.15f, 0), new Vector3(0.6f, 0.15f, 0.6f), A.RobotWhite, isStatic: false);
                Cyl("Column", root, new Vector3(0, 0.6f, 0), new Vector3(0.32f, 0.3f, 0.32f), A.RobotWhite, isStatic: false);
                var shoulder = new GameObject("Shoulder").transform;
                shoulder.SetParent(root, false); shoulder.localPosition = new Vector3(0, 0.95f, 0);
                Sphere("Joint", shoulder, Vector3.zero, Vector3.one * 0.28f, A.DarkMetal);
                var upper = Capsule("Upper", shoulder, new Vector3(0, 0.45f, 0.12f), new Vector3(0.2f, 0.42f, 0.2f), A.RobotWhite);
                upper.transform.localRotation = Quaternion.Euler(18, 0, 0);
                var elbow = new GameObject("Elbow").transform;
                elbow.SetParent(shoulder, false); elbow.localPosition = new Vector3(0, 0.88f, 0.27f);
                Sphere("Joint", elbow, Vector3.zero, Vector3.one * 0.2f, A.DarkMetal);
                var fore = Capsule("Fore", elbow, new Vector3(0, 0.05f, -0.35f), new Vector3(0.15f, 0.35f, 0.15f), A.RobotWhite);
                fore.transform.localRotation = Quaternion.Euler(-80, 0, 0);
                Sphere("Tool", elbow, new Vector3(0, 0.0f, -0.72f), Vector3.one * 0.1f, A.AccentBlue);
                joints.Add(shoulder);
            }
            arms = joints.ToArray();

            // 作業台（実務的な机・モニター）
            for (int i = 0; i < 3; i++)
            {
                if (A.Workbench != null) { Place(A.Workbench, "Workbench_" + i, lab, new Vector3(-6.6f, 0, -3 + i * 3), Quaternion.identity); continue; }
                Box("Bench_L" + i, lab, new Vector3(-6.6f, 0.4f, -3 + i * 3), new Vector3(1.2f, 0.8f, 2.2f), A.RobotWhite);
                Box("Monitor_L" + i, lab, new Vector3(-6.8f, 1.15f, -3 + i * 3), new Vector3(0.05f, 0.5f, 0.85f), A.DarkMetal).transform.rotation = Quaternion.Euler(0, 0, -8);
            }
            // 観葉植物（窓際の角と、実験ゲートの横）
            if (A.Plant != null)
            {
                var plants = new[] { new Vector3(-7.1f, 0, 7.0f), new Vector3(7.1f, 0, 7.0f), new Vector3(7.2f, 0, -3.2f) };
                for (int i = 0; i < plants.Length; i++)
                {
                    var pl = Place(A.Plant, "Plant_" + i, lab, plants[i], Quaternion.Euler(0, 70f * i, 0));
                    foreach (var r in pl.GetComponentsInChildren<MeshRenderer>()) if (r.name == "PLANT_Leaves") r.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            // 左の壁の「IMPOSSIBLE LAB」のサインは置かない（2026-12-20 に外した）

            // INVENTION GALLERY（展示台）
            for (int i = 0; i < 3; i++)
            {
                var p = new Vector3(-2.6f + i * 2.6f, 0, 6.6f);
                if (A.GalleryCase != null) { Place(A.GalleryCase, "GalleryCase_" + i, lab, p, Quaternion.identity); continue; }
                Cyl("GalleryPedestal_" + i, lab, p + new Vector3(0, 0.35f, 0), new Vector3(1.0f, 0.35f, 1.0f), A.RobotWhite);
                Cyl("GalleryGlass_" + i, lab, p + new Vector3(0, 1.3f, 0), new Vector3(0.9f, 0.6f, 0.9f), A.Glass);
            }
            // 窓の柱（Z 7.76〜8.0）より手前に出す
            var gsign = SignCanvas("Sign_Gallery", lab, new Vector3(0, 3.9f, 7.6f), Quaternion.identity, new Vector2(3000, 300));
            SignBackground(gsign);
            var gt = UiKit.Text(gsign.transform, "発明品展示室", 140, LabTheme.TextPrimary, bold: true, align: TextAlignmentOptions.Center);
            UiKit.Stretch(gt.rectTransform);

            // EXPERIMENT GATE（可動式扉）
            var gate = new GameObject("EXPERIMENT GATE").transform;
            gate.SetParent(lab, false);
            gate.localPosition = new Vector3(7.9f, 0, 0);
            // ローカル −Z（サイン・光の線の側）が部屋の内側（−X）を向くように
            gate.localRotation = Quaternion.Euler(0, 90, 0);
            if (A.Gate != null) PlaceGate(gate, out gateL, out gateR);
            else
            {
                Box("Frame_L", gate, new Vector3(-1.6f, 1.75f, 0), new Vector3(0.3f, 3.5f, 0.5f), A.MatteMetal);
                Box("Frame_R", gate, new Vector3(1.6f, 1.75f, 0), new Vector3(0.3f, 3.5f, 0.5f), A.MatteMetal);
                Box("Frame_Top", gate, new Vector3(0, 3.55f, 0), new Vector3(3.5f, 0.3f, 0.5f), A.MatteMetal);
                Box("GateLight", gate, new Vector3(0, 3.38f, -0.26f), new Vector3(3.0f, 0.04f, 0.02f), A.AccentBlue);
                gateL = Box("Door_L", gate, new Vector3(-0.6f, 1.7f, 0), new Vector3(1.2f, 3.4f, 0.12f), A.DarkMetal, isStatic: false).transform;
                gateR = Box("Door_R", gate, new Vector3(0.6f, 1.7f, 0), new Vector3(1.2f, 3.4f, 0.12f), A.DarkMetal, isStatic: false).transform;
            }
            // モデルのゲートは上の梁（高さ 3.6〜4.1 m・手前の面 Z −0.4）の上の背板の前に出す
            var gs = SignCanvas("Sign_Gate", gate, A.Gate != null ? new Vector3(0, 4.25f, -0.45f) : new Vector3(0, 4.05f, -0.3f), Quaternion.identity, new Vector2(2800, 300));
            SignBackground(gs);
            var gst = UiKit.Text(gs.transform, "EXPERIMENT GATE ｜ 実験ゲート", 125, LabTheme.TextPrimary, bold: true, align: TextAlignmentOptions.Center);
            UiKit.Stretch(gst.rectTransform);

            AddWorkshopSpots(lab);
            return lab;
        }

        // ================= 研究室のモデル（Blender 制作） =================
        /// <summary>モデルを置く（静的・影は落とす）。</summary>
        static GameObject Place(GameObject model, string name, Transform parent, Vector3 pos, Quaternion rot)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localRotation = rot;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.OccludeeStatic);
                // 光る面（照明パネル）は光源として焼き込みに使うが、自分は焼き込みの画像を貼らない（明るすぎて色が崩れるため）
                if (r.sharedMaterial == A.LightPanel) r.receiveGI = ReceiveGI.LightProbes;
            }
            return go;
        }

        /// <summary>床・壁・窓・天井。当たり判定とテレポートはシーンの箱（Floor・Wall_*）を使い、箱の表示だけ消す。
        /// 天井・壁は影を落とさない（日光で室内を照らすため。Quest の影の負荷も減る）。</summary>
        static void PlaceLabRoom(Transform lab)
        {
            foreach (Transform t in lab)
                if (t.name == "Floor" || t.name.StartsWith("Wall_"))
                    Object.DestroyImmediate(t.GetComponent<MeshRenderer>());
            var go = Place(A.LabRoom, "LabRoom", lab, Vector3.zero, Quaternion.identity);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                if (r.name != "ROOM_Floor") r.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>ロボットアーム。肘（ARM_Fore）の向きから、腕が発明台の中心を向くように根元を回す。肩（ARM_Upper）を返す。</summary>
        static Transform PlaceRobotArm(Transform root)
        {
            var go = Place(A.RobotArm, "Model", root, Vector3.zero, Quaternion.identity);
            var upper = go.transform.Find("ARM_Upper");
            var fore = upper != null ? upper.Find("ARM_Fore") : null;
            if (upper == null || fore == null) throw new System.InvalidOperationException("RobotArm.fbx に ARM_Upper／ARM_Fore がありません");
            foreach (var t in new[] { upper, fore }) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            var reach = go.transform.InverseTransformPoint(fore.position); reach.y = 0f;
            var toCenter = -root.localPosition; toCenter.y = 0f;
            root.localRotation = Quaternion.FromToRotation(reach.normalized, toCenter.normalized);
            return upper;
        }

        /// <summary>実験ゲート。扉は動かすので静的にしない。左右は位置で決める（モデルの座標の向きに依らない）。</summary>
        static void PlaceGate(Transform gate, out Transform doorL, out Transform doorR)
        {
            var go = Place(A.Gate, "GateModel", gate, Vector3.zero, Quaternion.identity);
            var a = go.transform.Find("GATE_DoorL"); var b = go.transform.Find("GATE_DoorR");
            if (a == null || b == null) throw new System.InvalidOperationException("Gate.fbx に GATE_DoorL／GATE_DoorR がありません");
            foreach (var t in new[] { a, b }) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            bool aLeft = a.localPosition.x < b.localPosition.x;
            doorL = aLeft ? a : b; doorR = aLeft ? b : a;
            Debug.Log($"ILAB_GATE doorL={doorL.localPosition} doorR={doorR.localPosition}");
        }

        // ================= 中央装置（Blender 制作のモデル） =================
        /// <summary>中央装置のモデルを置く。下面の光の輪（CL_RingLight）はイベント時に明るくするため静的にしない。発明台の当たり判定は円柱で別に置く。</summary>
        static Renderer PlaceCentralDevice(Transform lab)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(A.CentralDevice);
            go.name = "CentralDevice";
            go.transform.SetParent(lab, false);
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            Renderer ring = null;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name == "CL_RingLight") { ring = r; continue; }
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.OccludeeStatic);
                // ガラス・光の線は影を落とさない
                if (r.name == "CL_HoloGlass" || r.name == "CL_HoloBars" || r.name.Contains("Light") || r.name.Contains("Glow") || r.name == "CL_CeilingHalo")
                    r.shadowCastingMode = ShadowCastingMode.Off;
                if (r.sharedMaterial == A.LightPanel) r.receiveGI = ReceiveGI.LightProbes; // 光る面は焼き込みの画像を貼らない
            }
            if (ring == null) Debug.LogWarning("ILAB: CentralDevice に CL_RingLight がありません");
            var col = Cyl("InventionTable_Base", lab, new Vector3(0, 0.45f, 0), new Vector3(3.1f, 0.45f, 3.1f), A.RobotWhite);
            Object.DestroyImmediate(col.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(col.GetComponent<MeshFilter>());
            return ring;
        }

        // ================= RainLab =================
        static RainLabController BuildRainLab(Transform env, bool photo, ref GameObject hall)
        {
            var root = new GameObject("TestZone_RainLab").transform;
            root.SetParent(env, false);
            root.position = RainLabPos;
            if (photo) { hall = LabPhotoBuilder.PlaceRain(root, out var floors); foreach (var f in floors) AddTeleport(f); }
            else
            {
                var ground = Box("Ground", root, new Vector3(0, -0.05f, 0), new Vector3(24, 0.1f, 24), A.Ground);
                AddTeleport(ground);
                Box("Shelter_Back", root, new Vector3(0, 1.5f, 6), new Vector3(10, 3, 0.2f), A.Concrete);
                for (int i = -2; i <= 2; i++) Box("Marker_" + i, root, new Vector3(i * 1.0f, 0.003f, 0), new Vector3(0.02f, 0.004f, 0.6f), A.AccentOrange);
            }
            // 判定用マネキン：円筒（半径0.22m・高さ1.75m）＋簡易人体
            var man = new GameObject("Mannequin").transform;
            man.SetParent(root, false);
            Capsule("Torso", man, new Vector3(0, 1.05f, 0), new Vector3(0.36f, 0.5f, 0.24f), A.Mannequin);
            Sphere("Head", man, new Vector3(0, 1.62f, 0), Vector3.one * 0.22f, A.Mannequin);
            Capsule("Legs", man, new Vector3(0, 0.42f, 0), new Vector3(0.3f, 0.42f, 0.2f), A.Mannequin);
            var zone = Cyl("WetZone", man, new Vector3(0, ImpossibleLab.Core.RainSimulator.BodyHeight * 0.5f, 0),
                new Vector3(ImpossibleLab.Core.RainSimulator.BodyRadius * 2, ImpossibleLab.Core.RainSimulator.BodyHeight * 0.5f, ImpossibleLab.Core.RainSimulator.BodyRadius * 2), A.WetZone, isStatic: false);
            var headTop = new GameObject("HeadTop").transform;
            headTop.SetParent(man, false); headTop.localPosition = new Vector3(0, ImpossibleLab.Core.RainSimulator.BodyHeight, 0);
            var label = SignCanvas("ZoneLabel", man, new Vector3(0.75f, 1.0f, 0), Quaternion.identity, new Vector2(700, 160));
            SignBackground(label);
            var lt = UiKit.Text(label.transform, "判定用の円筒モデル\n<size=75%>半径0.22m・高さ1.75m</size>", 52, LabTheme.TextPrimary, align: TextAlignmentOptions.Center);
            UiKit.Stretch(lt.rectTransform);

            // 雨粒の可視化（計測と同じ軌跡のみ描く）
            var rainGo = new GameObject("RainParticles");
            rainGo.transform.SetParent(root, false);
            var ps = rainGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.duration = 60f; main.playOnAwake = false;
            main.startSpeed = 0f; main.startSize = 0.012f; main.maxParticles = 3000;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = 0f;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var pr = rainGo.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Stretch; pr.velocityScale = 0.03f; pr.lengthScale = 1f;
            pr.sharedMaterial = A.RainParticle; pr.shadowCastingMode = ShadowCastingMode.Off;
            if (photo && A.RainDrop != null)
            {
                // 写真版：細くすきとおった筋。長さはカメラで写した雨と同じく、1/40 秒ほどの間に落ちる長さ
                pr.sharedMaterial = A.RainDrop; main.startSize = 0.007f; pr.velocityScale = 0.028f;
            }

            var ctrl = root.gameObject.AddComponent<RainLabController>();
            ctrl.Rain = ps;
            ctrl.MannequinHeadTop = headTop;
            ctrl.WetZone = zone.GetComponent<Renderer>();
            ctrl.WetZoneNormal = A.WetZone; ctrl.WetZoneHit = A.MannequinHit;
            var spot = new GameObject("PlayerSpot").transform;
            spot.SetParent(root, false); spot.localPosition = new Vector3(0, 0, -4.5f);
            var cspot = new GameObject("ConsoleSpot").transform;
            cspot.SetParent(root, false); cspot.localPosition = new Vector3(0, 1.0f, -3.3f); cspot.localRotation = Quaternion.identity;
            ctrl.PlayerSpot = spot; ctrl.ConsoleSpot = cspot;
            // 写真版では、やぐらに下げた看板の板（ArtSource/cad/lab の RAIN_sign）の上に文字だけを置く
            var sign = SignCanvas("Sign_RainLab", root, photo ? new Vector3(0, 3.29f, 3.146f) : new Vector3(0, 2.6f, 5.85f), Quaternion.identity, new Vector2(2600, 300));
            if (!photo) SignBackground(sign);
            var t = UiKit.Text(sign.transform, "雨と風の実験場", 140, LabTheme.TextPrimary, bold: true, align: TextAlignmentOptions.Center);
            UiKit.Stretch(t.rectTransform);
            return ctrl;
        }

        // ================= helpers =================
        static void AddTeleport(GameObject floor)
        {
            var area = floor.AddComponent<TeleportationArea>();
            area.interactionLayers = 1 << 31; // "Teleport"
        }

        static Canvas SignCanvas(string name, Transform parent, Vector3 pos, Quaternion rot, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(parent, false);
            var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = size; rt.localScale = Vector3.one * UiKit.MetersPerPixel;
            rt.localPosition = pos; rt.localRotation = rot;
            return c;
        }

        static void SignBackground(Canvas c)
        {
            var img = UiKit.Image("Bg", c.transform, LabTheme.PanelAlpha);
            UiKit.Stretch(img.rectTransform);
            img.transform.SetAsFirstSibling();
        }

        /// <summary>
        /// 研究室の間接光と角の暗さ（アンビエントオクルージョン）を焼き込む。Blender のモデル（2つ目の UV を生成済み）だけがライトマップを使い、
        /// Unity の基本形状の静的な物と、動く物（試作品・ロボットアームなど）はライトプローブから光を受ける。
        /// </summary>
        static void BakeLighting()
        {
            string path = Path.Combine(Path.GetDirectoryName(ScenePath), "LabHub_Lighting.lighting").Replace('\\', '/');
            var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
            if (ls == null) { ls = new LightingSettings { name = "LabHub_Lighting" }; AssetDatabase.CreateAsset(ls, path); }
            ls.bakedGI = true;
            ls.realtimeGI = false;
            // シャドウマスク：動かない物の影も焼き込む（ふちがなめらか）。実行中の影は動く物（試作品・アーム・人型モデル）だけ
            ls.mixedBakeMode = MixedLightingMode.Shadowmask;
            ls.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            ls.lightmapResolution = 16f;       // 1m あたりの画素数（影の境目を細かく。1枚 1024 まで）
            ls.lightmapPadding = 2;
            ls.lightmapMaxSize = 1024;
            ls.lightmapCompression = LightmapCompression.NormalQuality;
            ls.directSampleCount = 32;
            ls.indirectSampleCount = 256;
            ls.maxBounces = 2;
            ls.ao = true;
            ls.aoMaxDistance = 0.8f;
            ls.indirectScale = 1.2f;   // 白い研究室なので跳ね返る光を強めに（くすみを防ぐ）
            ls.albedoBoost = 1.25f;
            EditorUtility.SetDirty(ls);
            Lightmapping.lightingSettings = ls;
            int q = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.shadowmaskMode = ShadowmaskMode.Shadowmask; // 距離に関係なく、動かない物の影は焼き込みを使う
            }
            QualitySettings.SetQualityLevel(q, false);
            var t0 = System.DateTime.Now;
            bool ok = Lightmapping.Bake();
            Debug.Log($"ILAB_LIGHTMAP bake={(ok ? "ok" : "failed")} sec={(System.DateTime.Now - t0).TotalSeconds:0} lightmaps={LightmapSettings.lightmaps.Length}");
        }

        /// <summary>発明台と作業場所のまわりのライトプローブ（動く物・基本形状が間接光を受けるため）。</summary>
        static void AddLightProbes(Transform center, float half = 4f, float step = 2f)
        {
            var go = new GameObject("LightProbes_" + center.name);
            var g = go.AddComponent<LightProbeGroup>();
            var pts = new List<Vector3>();
            Vector3 c = center.position;
            for (float x = -half; x <= half + 0.01f; x += step)
                for (float z = -half; z <= half + 0.01f; z += step)
                    foreach (float y in new[] { 0.3f, 1.3f, 2.5f })
                        pts.Add(new Vector3(c.x + x, y, c.z + z));
            g.probePositions = pts.ToArray();
        }

        /// <summary>
        /// 発明台のまわりの映り込み（樹脂・金属のつや用）。研究室の静的な物を1回だけ写して画像に保存し、実行中は描き直さない（Quest の負担を増やさない）。
        /// </summary>
        static void BakeDisplayProbe(Transform displayPoint)
        {
            var go = new GameObject("DisplayReflectionProbe");
            go.transform.position = displayPoint.position + Vector3.up * 0.3f;
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom;
            probe.size = new Vector3(16f, 8f, 16f);
            probe.resolution = 128;
            probe.importance = 1;
            string path = Path.Combine(Path.GetDirectoryName(ScenePath), "LabHub_DisplayProbe.exr").Replace('\\', '/');
            if (Lightmapping.BakeReflectionProbe(probe, path))
            {
                AssetDatabase.ImportAsset(path);
                probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
                Debug.Log("ILAB_PROBE baked " + path);
            }
            else Debug.LogWarning("ILAB_PROBE bake failed");
        }

        static GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 pos, Vector3 scale, Material m, bool isStatic, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(t);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            // 基本形状のメッシュには焼き込み用の2つ目の UV がないので、静的でもライトプローブから光を受ける
            if (isStatic) go.GetComponent<MeshRenderer>().receiveGI = ReceiveGI.LightProbes;
            if (isStatic) GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            return go;
        }

        static GameObject Box(string n, Transform p, Vector3 pos, Vector3 s, Material m, bool isStatic = true) =>
            Prim(PrimitiveType.Cube, n, p, pos, s, m, isStatic, keepCollider: n == "Floor" || n == "Ground" || n.StartsWith("Wall"));
        static GameObject Cyl(string n, Transform p, Vector3 pos, Vector3 s, Material m, bool isStatic = true) => Prim(PrimitiveType.Cylinder, n, p, pos, s, m, isStatic, n.StartsWith("InventionTable_Base"));
        static GameObject Sphere(string n, Transform p, Vector3 pos, Vector3 s, Material m) => Prim(PrimitiveType.Sphere, n, p, pos, s, m, false, false);
        static GameObject Capsule(string n, Transform p, Vector3 pos, Vector3 s, Material m) => Prim(PrimitiveType.Capsule, n, p, pos, s, m, false, false);
    }
}

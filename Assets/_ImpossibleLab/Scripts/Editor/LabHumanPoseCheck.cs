using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ImpossibleLab.EditorTools
{
    /// <summary>
    /// 実験に出る人の、段取りで使う姿勢（歩く・しゃがんで押す・座る・持つ・腕を広げる・見る）を空の場面で撮って確かめる（Logs/human/pose_*.png）。
    /// Unity.exe -batchmode -quit -projectPath . -executeMethod ImpossibleLab.EditorTools.LabHumanPoseCheck.Run
    /// </summary>
    public static class LabHumanPoseCheck
    {
        static Camera _cam;
        static RenderTexture _rt;
        static LabHuman _h;
        static string _dir;
        static readonly List<string> _shots = new List<string>();

        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var a = AssetDatabase.LoadAssetAtPath<LabAssets>(ProjectSetup.LabAssetsPath);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.3f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.57f, 0.6f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.localScale = new Vector3(8f, 0.02f, 8f); floor.transform.position = new Vector3(0f, -0.01f, 0f);
            if (a.Concrete != null) floor.GetComponent<Renderer>().sharedMaterial = a.Concrete;
            _h = LabHuman.Create(a, null);
            _cam = new GameObject("Cam").AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0.62f, 0.66f, 0.7f);
            _cam.fieldOfView = 40f; _cam.nearClipPlane = 0.05f;
            _rt = new RenderTexture(600, 800, 24);
            _dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "human"));
            Directory.CreateDirectory(_dir);
            _shots.Clear();
            _h.BeginDrive();
            var D = _h.D;
            Vector3 side = new Vector3(3.2f, 1.1f, 0f), front = new Vector3(0.8f, 1.3f, 3.0f), c = new Vector3(0f, 0.9f, 0f);
            Shot("warm", front, c, () => { D.Clear(); });

            // 歩く（1 周を 4 つ）
            for (int i = 0; i < 4; i++)
            {
                int k = i;
                Shot($"walk{k}", side, c, () => { D.Clear(); D.Pos = Vector3.zero; D.Yaw = 0f; D.Body = LabHuman.Body.Walk; D.Moving = 1f; D.Walked = LabHuman.StrideCycleM * k / 4f; });
            }
            // しゃがんでボタンを押す（高さ 0.35 m と 0.8 m）
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.localScale = new Vector3(0.3f, 0.3f, 0.3f); box.transform.position = new Vector3(0f, 0.15f, 0.55f);
            foreach (float cr in new[] { 0.5f, 0.85f })
            {
                float crk = cr;
                Shot($"press_low_{crk:0.00}", new Vector3(2.2f, 0.9f, 1.4f), new Vector3(0f, 0.5f, 0.3f), () =>
                {
                    D.Clear(); D.Body = LabHuman.Body.Crouch; D.Crouch = crk; D.Lean = 0.25f;
                    D.R = new LabHuman.HandGoal { W = 1f, Pos = new Vector3(0f, 0.31f, 0.55f), Dir = Vector3.forward, Palm = Vector3.down, Grip = LabHuman.Grip.Point, Tip = true };
                    D.Look = new Vector3(0f, 0.3f, 0.55f); D.LookW = 1f;
                });
            }
            box.transform.position = new Vector3(0f, 0.65f, 0.6f);
            Shot("press_mid", new Vector3(2.0f, 1.2f, 1.4f), new Vector3(0f, 0.9f, 0.3f), () =>
            {
                D.Clear(); D.Lean = 0.2f;
                D.R = new LabHuman.HandGoal { W = 1f, Pos = new Vector3(0.05f, 0.81f, 0.55f), Dir = Vector3.forward, Palm = Vector3.down, Grip = LabHuman.Grip.Point, Tip = true };
                D.Look = new Vector3(0.05f, 0.8f, 0.55f); D.LookW = 1f;
            });
            Object.DestroyImmediate(box);
            // 座る（座面 0.45 m）
            var seat = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seat.transform.localScale = new Vector3(0.44f, 0.04f, 0.42f); seat.transform.position = new Vector3(0f, 0.43f, -0.02f);
            var back = GameObject.CreatePrimitive(PrimitiveType.Cube);
            back.transform.localScale = new Vector3(0.42f, 0.45f, 0.03f); back.transform.position = new Vector3(0f, 0.68f, -0.215f);
            Shot("sit_side", side, new Vector3(0f, 0.7f, 0f), () =>
            {
                D.Clear(); D.Pos = new Vector3(0f, 0f, 0.02f); D.Body = LabHuman.Body.Sit; D.SeatY = 0.45f;
                var hips = _h.Bone(HumanBodyBones.Hips);
                D.L = new LabHuman.HandGoal { W = 1f, Pos = new Vector3(-0.12f, 0.58f, 0.3f), Dir = Vector3.forward, Palm = Vector3.down };
                D.R = new LabHuman.HandGoal { W = 1f, Pos = new Vector3(0.12f, 0.58f, 0.3f), Dir = Vector3.forward, Palm = Vector3.down };
            });
            Shot("sit_front", front, new Vector3(0f, 0.7f, 0f), () =>
            {
                D.Clear(); D.Pos = new Vector3(0f, 0f, 0.02f); D.Body = LabHuman.Body.Sit; D.SeatY = 0.45f;
                D.L = new LabHuman.HandGoal { W = 1f, Pos = new Vector3(-0.12f, 0.58f, 0.3f), Dir = Vector3.forward, Palm = Vector3.down };
                D.R = new LabHuman.HandGoal { W = 1f, Pos = new Vector3(0.12f, 0.58f, 0.3f), Dir = Vector3.forward, Palm = Vector3.down };
            });
            Shot("sit_recline", side, new Vector3(0f, 0.7f, 0f), () =>
            {
                D.Clear(); D.Pos = new Vector3(0f, 0f, 0.02f); D.Body = LabHuman.Body.Sit; D.SeatY = 0.45f; D.Recline = 1f;
            });
            Object.DestroyImmediate(seat); Object.DestroyImmediate(back);
            // 持つ（右手で体の前に）・腕を広げる・スマホで撮る・耳に手・手首を見る
            Shot("hold", front, c, () => { D.Clear(); D.R = new LabHuman.HandGoal { W = 1f, Pos = new Vector3(0.17f, 0.98f, 0.3f), Grip = LabHuman.Grip.Hold }; });
            Shot("arms_out", front, c, () => { D.Clear(); D.Body = LabHuman.Body.Crouch; D.Crouch = 0.18f; D.ArmsOut = 0.7f; D.Lean = 0.1f; });
            Shot("photo", side, new Vector3(0f, 1.2f, 0.3f), () => { D.Clear(); D.PhoneW = 1f; D.PhoneAim = new Vector3(0f, 0.6f, 0.9f); D.PhoneAimW = 1f; D.Look = new Vector3(0f, 0.6f, 0.9f); D.LookW = 0.3f; });
            Shot("ear", front, new Vector3(0f, 1.3f, 0f), () =>
            {
                D.Clear();
                D.R = new LabHuman.HandGoal { W = 1f, Pos = _h.Ear + Vector3.right * 0.035f, Dir = Vector3.up, Palm = -Vector3.right, Grip = LabHuman.Grip.Flat };
            });
            Shot("wrist", front, new Vector3(0f, 1.3f, 0f), () =>
            {
                D.Clear(); var at = _h.Eye - Vector3.up * 0.38f + Vector3.forward * 0.3f;
                D.L = new LabHuman.HandGoal { W = 1f, Pos = at, Dir = Vector3.right * 0.9f + Vector3.forward * 0.1f, Palm = -Vector3.up * 0.3f - Vector3.forward };
                D.Look = at; D.LookW = 1f;
            });
            Shot("look_side", front, new Vector3(0f, 1.3f, 0f), () => { D.Clear(); D.Look = new Vector3(-2f, 1.6f, 1f); D.LookW = 1f; });
            Shot("walk_crouch", side, new Vector3(0f, 0.6f, 0f), () => { D.Clear(); D.Body = LabHuman.Body.Crouch; D.Crouch = 0.75f; D.Lean = 0.35f; D.Moving = 1f; D.Walked = 0.3f; D.R = new LabHuman.HandGoal { W = 1f, Pos = new Vector3(0.12f, 0.12f, 0.5f), Grip = LabHuman.Grip.Hold }; });
            Sheet();
            Debug.Log("ILAB_POSE done " + _shots.Count);
        }

        static void Shot(string name, Vector3 eye, Vector3 look, System.Action pose)
        {
            pose();
            _h.ApplyDriven(1f);
            _cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
            var baked = new List<GameObject>();
            var smrs = _h.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (var smr in smrs)
            {
                var go = new GameObject("Baked_" + smr.name);
                go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                go.transform.localScale = smr.transform.lossyScale; // 背をそろえる倍率（LabHuman.FitHeight）も入れる
                var mesh = new Mesh(); smr.BakeMesh(mesh, true);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                smr.enabled = false; baked.Add(go);
            }
            _cam.targetTexture = _rt; _cam.Render();
            foreach (var go in baked) Object.DestroyImmediate(go);
            foreach (var smr in smrs) smr.enabled = true;
            var prev = RenderTexture.active; RenderTexture.active = _rt;
            var tex = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0); tex.Apply();
            RenderTexture.active = prev; _cam.targetTexture = null;
            string path = Path.Combine(_dir, $"pose_{name}.png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            _shots.Add(path);
        }

        /// <summary>撮った画像を 1 枚にまとめる（5 列）。</summary>
        static void Sheet()
        {
            int cols = 6, w = 300, h = 400;
            var list = _shots.FindAll(p => !p.EndsWith("pose_warm.png"));
            int rows = (list.Count + cols - 1) / cols;
            var sheet = new Texture2D(cols * w, rows * h, TextureFormat.RGB24, false);
            var fill = new Color[cols * w * rows * h];
            for (int i = 0; i < fill.Length; i++) fill[i] = Color.white;
            sheet.SetPixels(fill);
            for (int i = 0; i < list.Count; i++)
            {
                var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(list[i]));
                var rt = RenderTexture.GetTemporary(w, h); Graphics.Blit(t, rt);
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var small = new Texture2D(w, h, TextureFormat.RGB24, false); small.ReadPixels(new Rect(0, 0, w, h), 0, 0); small.Apply();
                RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                int col = i % cols, row = rows - 1 - i / cols;
                sheet.SetPixels(col * w, row * h, w, h, small.GetPixels());
                Object.DestroyImmediate(t); Object.DestroyImmediate(small);
            }
            sheet.Apply();
            File.WriteAllBytes(Path.Combine(_dir, "pose_sheet.png"), sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
        }
    }
}

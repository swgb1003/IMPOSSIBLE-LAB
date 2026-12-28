using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ImpossibleLab.EditorTools
{
    /// <summary>
    /// 実験に出る人の姿勢を、空の場面で撮って確かめる（Logs/human/unity_*.png）。シーンは保存しない。
    /// Unity.exe -batchmode -quit -projectPath . -executeMethod ImpossibleLab.EditorTools.LabHumanPreview.Run
    /// </summary>
    public static class LabHumanPreview
    {
        public static void Run()
        {
            LabHumanSetup.Run();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var a = AssetDatabase.LoadAssetAtPath<LabAssets>(ProjectSetup.LabAssetsPath); // 新しい場面を開くと読み込んだアセットが外れるので、後で読む
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.3f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.57f, 0.6f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.localScale = new Vector3(6f, 0.02f, 6f); floor.transform.position = new Vector3(0f, -0.01f, 0f);
            if (a.Concrete != null) floor.GetComponent<Renderer>().sharedMaterial = a.Concrete;
            // 判定用の円筒（雨の実験と同じ大きさ）を半透明で重ねて、はみ出し方を見る
            var zone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            zone.transform.localScale = new Vector3(0.44f, 0.875f, 0.44f); zone.transform.position = new Vector3(0f, 0.875f, 0f);
            if (a.WetZone != null) zone.GetComponent<Renderer>().sharedMaterial = a.WetZone;
            if (a.LabHuman == null) a.LabHuman = AssetDatabase.LoadAssetAtPath<GameObject>(LabHumanSetup.PhotoPath);
            if (a.LabHumanProps == null) a.LabHumanProps = AssetDatabase.LoadAssetAtPath<GameObject>(LabHumanSetup.Dir + "/LabHumanProps.fbx");
            Debug.Log($"ILAB_HUMAN preview model={a.LabHuman} props={a.LabHumanProps}");
            LabHuman h = null;
            try { h = LabHuman.Create(a, null); } catch (System.Exception e) { Debug.LogError("ILAB_HUMAN create failed: " + e); }
            Debug.Log("ILAB_HUMAN created " + (h != null) + " objs=" + Object.FindObjectsByType<Animator>(FindObjectsSortMode.None).Length);
            if (h == null) { Debug.LogError("ILAB_HUMAN preview: no model"); return; }
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.62f, 0.66f, 0.7f);
            cam.fieldOfView = 35f; cam.nearClipPlane = 0.05f;
            var rt = new RenderTexture(900, 1200, 24);
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "human"));
            Directory.CreateDirectory(dir);

            void Shot(string name, Vector3 eye, Vector3 look, bool zoneOn = false)
            {
                zone.SetActive(zoneOn);
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
                // 編集中は同じフレームの中で何度撮っても皮のある形が作り直されないので、今の姿勢を形に焼いて撮る
                var baked = new System.Collections.Generic.List<GameObject>();
                var smrs = h.GetComponentsInChildren<SkinnedMeshRenderer>();
                foreach (var smr in smrs)
                {
                    var go = new GameObject("Baked_" + smr.name);
                    go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                    go.transform.localScale = smr.transform.lossyScale; // 背をそろえる倍率（LabHuman.FitHeight）も入れる。入れないと手だけがずれて写る
                    var mesh = new Mesh(); smr.BakeMesh(mesh, true);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                    smr.enabled = false; baked.Add(go);
                }
                cam.targetTexture = rt; cam.Render();
                foreach (var go in baked) Object.DestroyImmediate(go);
                foreach (var smr in smrs) smr.enabled = true;
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                RenderTexture.active = prev; cam.targetTexture = null;
                File.WriteAllBytes(Path.Combine(dir, $"unity_{name}.png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                Debug.Log("ILAB_HUMAN shot " + name);
            }

            {
                // 筋肉の名前と、T ポーズ（書き出したときの休みの姿勢）の値を書き出す
                var an = h.GetComponent<Animator>();
                var hp = new HumanPoseHandler(an.avatar, h.transform);
                var pose = new HumanPose();
                hp.GetHumanPose(ref pose);
                pose.muscles = h.BindMuscles;
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < HumanTrait.MuscleCount; i++) sb.Append(i).Append(' ').Append(HumanTrait.MuscleName[i]).Append(" = ").Append(pose.muscles[i].ToString("0.000")).AppendLine();
                sb.Append("bodyPos ").Append(pose.bodyPosition).Append(" bodyRot ").Append(pose.bodyRotation.eulerAngles).Append(" root fwd ").Append(h.transform.forward).Append(" scale ").Append(h.transform.lossyScale);
                File.WriteAllText(Path.Combine(dir, "unity_tpose_muscles.txt"), sb.ToString());
            }
            foreach (var smr in h.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                Debug.Log($"ILAB_HUMAN smr {smr.name} active={smr.gameObject.activeInHierarchy} enabled={smr.enabled} verts={(smr.sharedMesh ? smr.sharedMesh.vertexCount : 0)} mats={string.Join(",", System.Linq.Enumerable.Select(smr.sharedMaterials, m => m ? m.name : "null"))} bounds={smr.bounds} bones={smr.bones.Length} root={(smr.rootBone ? smr.rootBone.name : "-")}");
            h.Apply(0f);
            Shot("stand_front", new Vector3(0.3f, 1.2f, 3.6f), new Vector3(0f, 0.95f, 0f));
            Shot("stand_side", new Vector3(3.6f, 1.2f, 0f), new Vector3(0f, 0.95f, 0f));
            Shot("stand_back", new Vector3(-0.6f, 1.3f, -3.4f), new Vector3(0f, 0.95f, 0f));
            Shot("face_front", new Vector3(0f, 1.62f, 1.15f), new Vector3(0f, 1.58f, 0f));
            Shot("face_34", new Vector3(0.6f, 1.66f, 1.0f), new Vector3(0f, 1.58f, 0f));
            Shot("face_back", new Vector3(-0.6f, 1.7f, -1.0f), new Vector3(0f, 1.58f, 0f));
            Shot("stand_feet", new Vector3(0.5f, 0.45f, 1.3f), new Vector3(0f, 0.1f, 0f));
            Shot("stand_shin", new Vector3(-0.5f, 0.5f, 1.0f), new Vector3(0f, 0.18f, 0f));
            Shot("stand_heel", new Vector3(0.4f, 0.5f, -1.1f), new Vector3(0f, 0.18f, 0f));
            // 靴の部品をはく発明の足もと：素足、すそを長ぐつに入れた形、片足だけ
            h.Barefoot(true, true);
            Shot("feet_bare", new Vector3(0.45f, 0.4f, 1.0f), new Vector3(0f, 0.1f, 0f));
            Shot("feet_bare_side", new Vector3(1.0f, 0.3f, 0.1f), new Vector3(0f, 0.1f, 0f));
            h.TuckPants(true, true);
            Shot("feet_tuck", new Vector3(0.6f, 0.5f, 1.3f), new Vector3(0f, 0.2f, 0f));
            h.TuckPants(false, false); h.Barefoot(true, false);
            Shot("feet_left", new Vector3(0.45f, 0.4f, 1.0f), new Vector3(0f, 0.1f, 0f));
            h.Barefoot(false, false);
            h.SetMode(LabHuman.Act.HandsBusy);
            h.Apply(2f);
            {
                var an = h.GetComponent<Animator>();
                var lh = an.GetBoneTransform(HumanBodyBones.LeftHand); var rh = an.GetBoneTransform(HumanBodyBones.RightHand);
                var ph = h.transform.Find("PROP_Phone"); var bg = h.transform.Find("PROP_Bag");
                if (ph != null) Debug.Log($"ILAB_HUMAN phone world up={ph.up} fwd={ph.forward} right={ph.right}");
                Debug.Log($"ILAB_HUMAN busy lhand={lh.position} phone={(ph ? ph.position : Vector3.zero)} rhand={rh.position} bag={(bg ? bg.position : Vector3.zero)} head={an.GetBoneTransform(HumanBodyBones.Head).position}");
            }
            Shot("busy_front", new Vector3(0.6f, 1.3f, 3.4f), new Vector3(0f, 1.0f, 0f));
            Shot("busy_34", new Vector3(-2.0f, 1.5f, 2.4f), new Vector3(0f, 1.1f, 0f));
            Shot("busy_side", new Vector3(3.4f, 1.3f, 0.2f), new Vector3(0f, 1.0f, 0f));
            Shot("busy_hands", new Vector3(-0.55f, 1.45f, 0.95f), new Vector3(0f, 1.1f, 0.15f));
            // スマホを持つ手：本人の目・画面側・裏・左・右から寄って見る
            {
                var ph = h.transform.Find("PROP_Phone");
                if (ph != null)
                {
                    var c = ph.position;
                    Shot("phone_eye", h.Eye + (c - h.Eye).normalized * 0.05f, c);
                    Shot("phone_back", c + new Vector3(-0.15f, -0.05f, 0.5f), c);
                    Shot("phone_left", c + new Vector3(-0.5f, 0.1f, 0f), c);
                    Shot("phone_right", c + new Vector3(0.5f, 0.1f, 0.1f), c);
                    Shot("phone_under", c + new Vector3(0.1f, -0.4f, 0.3f), c);
                }
            }
            Shot("busy_zone", new Vector3(0.6f, 1.3f, 3.4f), new Vector3(0f, 1.0f, 0f), zoneOn: true);
            h.Apply(5.4f);
            Shot("busy_lookup", new Vector3(0.6f, 1.3f, 3.4f), new Vector3(0f, 1.0f, 0f));
            Shot("busy_lookup_close", new Vector3(0.9f, 1.75f, 1.2f), new Vector3(0f, 1.55f, 0f));
            Debug.Log("ILAB_HUMAN preview done");
        }
    }
}

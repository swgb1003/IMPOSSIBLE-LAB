using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ImpossibleLab.EditorTools
{
    /// <summary>
    /// Editor Play Mode で DemoAutopilot を走らせる検証。
    /// Unity.exe -batchmode -projectPath . -executeMethod ImpossibleLab.EditorTools.VerifyRunner.Run -ilabVerify
    /// （-nographics なし：撮影のためGPUが必要）
    /// </summary>
    [InitializeOnLoad]
    public static class VerifyRunner
    {
        static bool Requested => Array.IndexOf(Environment.GetCommandLineArgs(), "-ilabVerify") >= 0 || SessionState.GetBool("ilabVerify", false);
        static readonly string OutDir = OutDirFromArgs() ?? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "verify"));

        /// <summary>-ilabVerifyOut &lt;フォルダ&gt;：画像と記録の出力先を変える（一部だけ通すときに、前の通し検証の画像を消さないため。2026-12-07）。</summary>
        static string OutDirFromArgs()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-ilabVerifyOut");
            return i >= 0 && i + 1 < args.Length ? Path.GetFullPath(args[i + 1]) : null;
        }
        static double _deadline;

        static VerifyRunner()
        {
            if (!Requested) return;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Poll;
        }

        [MenuItem("IMPOSSIBLE LAB/3. 自動検証（Play Mode）")]
        public static void Run()
        {
            if (Directory.Exists(OutDir)) foreach (var f in Directory.GetFiles(OutDir)) File.Delete(f);
            Directory.CreateDirectory(OutDir);
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            SessionState.SetBool("ilabVerify", true);
            DemoAutopilot.Finished = false;
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayMode(PlayModeStateChange s)
        {
            if (s != PlayModeStateChange.EnteredPlayMode) return;
            _deadline = EditorApplication.timeSinceStartup + 1800; // 2026-12-02：見本ごとに実験を動かす流れを足した // 検証の流れが増えたため（2026-11-24：製品の見た目・製品の説明のページの画像を追加）
            var go = new GameObject("DemoAutopilot");
            var ap = go.AddComponent<DemoAutopilot>();
            ap.OutputDir = OutDir;
            // -ilabShowcase <フォルダ>：記録した AI の応答を並べて撮るだけ（見比べ用）。画像はそのフォルダの shots に出す
            var args = Environment.GetCommandLineArgs();
            int si = Array.IndexOf(args, "-ilabShowcase");
            if (si >= 0 && si + 1 < args.Length) { ap.ShowcaseDir = args[si + 1]; ap.OutputDir = System.IO.Path.Combine(args[si + 1], "shots"); }
        }

        static void Poll()
        {
            if (!EditorApplication.isPlaying) return;
            bool timeout = _deadline > 0 && EditorApplication.timeSinceStartup > _deadline;
            if (!DemoAutopilot.Finished && !timeout) return;
            int code = timeout ? 2 : DemoAutopilot.ExitCode;
            Debug.Log("[ILAB_VERIFY] exit " + code + (timeout ? " (timeout)" : ""));
            EditorApplication.update -= Poll;
            SessionState.SetBool("ilabVerify", false);
            if (Application.isBatchMode) EditorApplication.Exit(code);
            else EditorApplication.ExitPlaymode();
        }
    }
}

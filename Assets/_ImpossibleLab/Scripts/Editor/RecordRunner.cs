using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ImpossibleLab.EditorTools
{
    /// <summary>
    /// 発表スライドの動画を撮る（開発用）。Editor の Play Mode で DemoRecorder を走らせ、1 コマずつ JPEG に書き出す。
    /// Unity.exe -batchmode -projectPath . -executeMethod ImpossibleLab.EditorTools.RecordRunner.Run -ilabRecord
    ///   -ilabRecordOut &lt;フォルダ&gt; -ilabRecordDesign &lt;記録した AI の応答.json&gt; [-ilabRecordPreview &lt;n コマおき&gt;] [-ilabRecordOnly edit,trial]（工程の名前：ask・build・edit・trial・test・fix・publish）
    /// （-nographics なし：撮影のため GPU が要る）
    /// </summary>
    [InitializeOnLoad]
    public static class RecordRunner
    {
        static bool Requested => Array.IndexOf(Environment.GetCommandLineArgs(), "-ilabRecord") >= 0;
        static double _deadline;

        static RecordRunner()
        {
            if (!Requested) return;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Poll;
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            DemoRecorder.Finished = false;
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayMode(PlayModeStateChange s)
        {
            if (s != PlayModeStateChange.EnteredPlayMode) return;
            _deadline = EditorApplication.timeSinceStartup + 3600;
            var go = new GameObject("DemoRecorder");
            var rec = go.AddComponent<DemoRecorder>();
            rec.OutputDir = Path.GetFullPath(Arg("-ilabRecordOut") ?? Path.Combine(Application.dataPath, "..", "Logs", "record", "frames"));
            var design = Arg("-ilabRecordDesign");
            rec.DesignJson = design != null && File.Exists(design) ? File.ReadAllText(design) : null;
            if (int.TryParse(Arg("-ilabRecordPreview"), out int every)) rec.PreviewEvery = every;
            var only = Arg("-ilabRecordOnly");
            if (!string.IsNullOrEmpty(only)) rec.Only = only.Split(',');
            // 応募資料の表紙用：実験場の静止画だけを書き出す（-ilabRecordStills <フォルダ>）
            var stills = Arg("-ilabRecordStills");
            if (!string.IsNullOrEmpty(stills)) rec.StillDir = Path.GetFullPath(stills);
            rec.GlbJobs = Arg("-ilabRecordGlb");
            // 改良も、記録した AI の応答を使う（-ilabRecordRevisions <フォルダ>。中身は DemoRecorder.RevisionDir を参照）
            var revisions = Arg("-ilabRecordRevisions");
            if (!string.IsNullOrEmpty(revisions)) rec.RevisionDir = Path.GetFullPath(revisions);
        }

        static void Poll()
        {
            if (!EditorApplication.isPlaying) return;
            bool timeout = _deadline > 0 && EditorApplication.timeSinceStartup > _deadline;
            if (!DemoRecorder.Finished && !timeout) return;
            int code = timeout ? 2 : DemoRecorder.ExitCode;
            Debug.Log("[ILAB_RECORD] exit " + code + (timeout ? " (timeout)" : ""));
            EditorApplication.update -= Poll;
            if (Application.isBatchMode) EditorApplication.Exit(code);
            else EditorApplication.ExitPlaymode();
        }
    }
}

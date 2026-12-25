using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ImpossibleLab.EditorTools
{
    /// <summary>
    /// 品番の一覧の画像を撮る（PartGallery）。Play Mode で組み立てる（アプリと同じ見た目）。
    /// Unity.exe -batchmode -projectPath . -executeMethod ImpossibleLab.EditorTools.PartGalleryRunner.Run -ilabGallery
    /// 見本の発明を撮るときは RunSamples と -ilabGallery -ilabGallerySamples（画像は Logs/verify/samples/）。
    /// 好きな発明の DNA（*.json）のフォルダを撮るときは -ilabGallery -ilabGallerySamples -ilabGalleryDir &lt;フォルダ&gt;（画像は Logs/verify/designs/）。
    /// </summary>
    [InitializeOnLoad]
    public static class PartGalleryRunner
    {
        static bool Requested => Array.IndexOf(Environment.GetCommandLineArgs(), "-ilabGallery") >= 0 || SessionState.GetBool("ilabGallery", false);
        static bool SamplesRequested => Array.IndexOf(Environment.GetCommandLineArgs(), "-ilabGallerySamples") >= 0 || SessionState.GetBool("ilabGallerySamples", false);
        /// <summary>-ilabGalleryHero &lt;見本の名前&gt;：サイトの入口に載せる1枚を大きく撮る（Logs/verify/samples/hero-&lt;名前&gt;.png）。</summary>
        static string HeroArg { get { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-ilabGalleryHero"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : SessionState.GetString("ilabGalleryHero", ""); } }
        static string DirArg { get { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-ilabGalleryDir"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : SessionState.GetString("ilabGalleryDir", ""); } }
        /// <summary>-ilabGalleryKits &lt;名前の一部,…｜all&gt;：部品キットの形を大きく撮る（Logs/verify/kits/kits-N.png）。</summary>
        static string KitsArg { get { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-ilabGalleryKits"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : SessionState.GetString("ilabGalleryKits", ""); } }
        static string OutDir => KitsArg.Length > 0 ? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "verify", "kits")) : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "verify", !SamplesRequested ? "parts" : DirArg.Length > 0 ? "designs" : "samples"));
        static double _deadline;

        static PartGalleryRunner()
        {
            if (!Requested) return;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Poll;
        }

        [MenuItem("IMPOSSIBLE LAB/8. 品番の一覧の画像を撮る")]
        public static void Run()
        {
            SessionState.SetBool("ilabGallerySamples", Array.IndexOf(Environment.GetCommandLineArgs(), "-ilabGallerySamples") >= 0);
            SessionState.SetString("ilabGalleryDir", DirArg);
            SessionState.SetString("ilabGalleryHero", HeroArg);
            SessionState.SetString("ilabGalleryKits", KitsArg);
            Start();
        }

        [MenuItem("IMPOSSIBLE LAB/9. 見本の発明の画像を撮る")]
        public static void RunSamples()
        {
            SessionState.SetBool("ilabGallerySamples", true);
            SessionState.SetString("ilabGalleryDir", "");
            Start();
        }

        static void Start()
        {
            if (Directory.Exists(OutDir)) foreach (var f in Directory.GetFiles(OutDir)) File.Delete(f);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool("ilabGallery", true);
            PartGallery.Finished = false;
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayMode(PlayModeStateChange s)
        {
            if (s != PlayModeStateChange.EnteredPlayMode) return;
            _deadline = EditorApplication.timeSinceStartup + 600;
            var g = new GameObject("PartGallery").AddComponent<PartGallery>();
            g.Assets = AssetDatabase.LoadAssetAtPath<LabAssets>(ProjectSetup.LabAssetsPath);
            g.OutputDir = OutDir;
            g.Samples = SamplesRequested;
            g.SamplesDir = DirArg.Length > 0 ? Path.GetFullPath(DirArg) : null;
            g.Kits = KitsArg.Length == 0 ? null : KitsArg == "all" ? "" : KitsArg;
            g.HeroName = HeroArg.Length > 0 ? HeroArg : null;
        }

        static void Poll()
        {
            if (!EditorApplication.isPlaying) return;
            bool timeout = _deadline > 0 && EditorApplication.timeSinceStartup > _deadline;
            if (!PartGallery.Finished && !timeout) return;
            int code = timeout ? 2 : PartGallery.ExitCode;
            Debug.Log("[ILAB_GALLERY] exit " + code + (timeout ? " (timeout)" : ""));
            EditorApplication.update -= Poll;
            SessionState.SetBool("ilabGallery", false);
            SessionState.SetBool("ilabGallerySamples", false);
            SessionState.EraseString("ilabGalleryDir");
            if (Application.isBatchMode) EditorApplication.Exit(code);
            else EditorApplication.ExitPlaymode();
        }
    }
}

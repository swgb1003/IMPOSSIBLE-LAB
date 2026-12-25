using System.Collections;
using System.Diagnostics;
using System.IO;
using ImpossibleLab.Core;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using Debug = UnityEngine.Debug;

namespace ImpossibleLab
{
    /// <summary>
    /// 描く準備を起動時に先に済ませる（2026-12-24、D-107）。
    /// Quest（Vulkan）では、素材・形・描き先の新しい組み合わせを初めて描くときに 1 つ約 10 ms の準備が要る。まとめて起きると、設計ができた瞬間などに 0.4〜1.1 秒止まる。
    /// 実機で記録しておいた組み合わせ（Resources/ImpossibleLabDraw/Quest.graphicsstate）を、起動時に別のスレッドで準備しておく。
    /// 記録が無い・古い組み合わせは、これまでどおり初めて描くときに準備されるだけで、見た目は変わらない。
    /// 記録の取り直し：ArtSource/README.md の「描く準備の記録」。
    /// </summary>
    public static class DrawReady
    {
        const string ResourcePath = "ImpossibleLabDraw/Quest", TraceFlag = "trace.txt", TraceFile = "Quest.graphicsstate";
        static GraphicsStateCollection _trace;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Application.isEditor) return;
            // 開発用のビルドだけ：trace.txt を置いて起動すると、準備をせずに記録を取る
            if (Debug.isDebugBuild && File.Exists(Path.Combine(Application.persistentDataPath, TraceFlag)))
            {
                _trace = new GraphicsStateCollection();
                Debug.Log("[ILAB_DRAW] 記録を始めました " + _trace.BeginTrace());
                return;
            }
            var ready = Resources.Load<GraphicsStateCollection>(ResourcePath);
            if (ready == null || ready.graphicsDeviceType != SystemInfo.graphicsDeviceType || ready.runtimePlatform != Application.platform) return;
            ready.WarmUp();
            if (!Debug.isDebugBuild) return;
            var app = Object.FindFirstObjectByType<LabApp>();
            if (app != null) app.StartCoroutine(Report(ready));
        }

        static IEnumerator Report(GraphicsStateCollection c)
        {
            var w = Stopwatch.StartNew();
            while (!c.isWarmedUp && w.Elapsed.TotalSeconds < 60) yield return null;
            Debug.Log($"[ILAB_DRAW] 描く準備 {c.completedWarmupCount}/{c.totalGraphicsStateCount}（種類 {c.variantCount}）{w.Elapsed.TotalSeconds:F1} 秒 済み={c.isWarmedUp}");
        }

        /// <summary>記録を終えて persistentDataPath に書く（開発用）。</summary>
        public static void SaveTrace()
        {
            if (_trace == null) { Debug.Log("[ILAB_DRAW] 記録を取っていません"); return; }
            _trace.EndTrace();
            string path = Path.Combine(Application.persistentDataPath, TraceFile);
            Debug.Log($"[ILAB_DRAW] 記録 種類 {_trace.variantCount} 組み合わせ {_trace.totalGraphicsStateCount} 保存 {_trace.SaveToFile(path)}");
            _trace = null;
        }

        /// <summary>記録のため、全部の品番と見本の発明を、発明台と画面の写しに 1 つずつ描く（開発用）。</summary>
        public static IEnumerator DrawEverything(LabApp app)
        {
            var builder = new InventionBuilder(app.Assets);
            var preview = ProductPreview.Create(app.Assets);
            int n = 0;
            IEnumerator Draw(InventionDna dna)
            {
                var r = builder.Build(dna, app.DisplayPoint);
                if (r.View == null) yield break;
                preview.Show(dna, -1);
                for (int i = 0; i < 3; i++) yield return null;
                if (dna.Parts.Count > 1) { r.View.SetActive(true); preview.Show(dna, 0); for (int i = 0; i < 12; i++) yield return null; r.View.SetActive(false); }
                builder.Clear(r.View);
                n++;
            }
            foreach (var m in PartModels.All) yield return Draw(PartGallery.OnePart(m));
            foreach (var t in Resources.LoadAll<TextAsset>("ImpossibleLabSamples"))
            {
                var p = DnaJson.Parse(t.text);
                if (p.IsValid) yield return Draw(p.Dna);
            }
            Object.Destroy(preview.gameObject);
            Debug.Log($"[ILAB_DRAW] 描き終わり {n} 件");
        }
    }
}

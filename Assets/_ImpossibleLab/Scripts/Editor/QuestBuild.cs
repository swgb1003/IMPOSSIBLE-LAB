using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ImpossibleLab.EditorTools
{
    /// <summary>
    /// Quest 3S 向け APK ビルド。ビルド成功は「実機で動作する」ことを意味しない（実機確認は別途必要）。
    /// Unity.exe -batchmode -nographics -quit -projectPath . -buildTarget Android -executeMethod ImpossibleLab.EditorTools.QuestBuild.BuildDevelopment
    /// </summary>
    public static class QuestBuild
    {
        [MenuItem("IMPOSSIBLE LAB/4. Quest APK（Development）をビルド")]
        public static void BuildDevelopment() => Build("Builds/Android/ImpossibleLab-dev.apk", BuildOptions.Development);

        [MenuItem("IMPOSSIBLE LAB/5. Quest APK（Release・計測用）をビルド")]
        public static void BuildRelease() => Build("Builds/Android/ImpossibleLab.apk", BuildOptions.None);

        /// <summary>本体と同じ中身の別アプリ「研究所の試作」。実機で実験の流れを命令で進めて測るときに使い、本体の保存データを変えない。測り終えたら Quest から消す。</summary>
        public static void BuildTrial()
        {
            var android = NamedBuildTarget.Android;
            string name = PlayerSettings.productName, id = PlayerSettings.GetApplicationIdentifier(android);
            try
            {
                PlayerSettings.productName = "研究所の試作";
                PlayerSettings.SetApplicationIdentifier(android, "jp.impossiblelab.labtrial");
                Build("Builds/Android/LabTrial.apk", BuildOptions.Development);
            }
            finally { PlayerSettings.productName = name; PlayerSettings.SetApplicationIdentifier(android, id); AssetDatabase.SaveAssets(); }
        }

        static void Build(string path, BuildOptions options)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(NamedBuildTarget.Android, BuildTarget.Android);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            EditorUserBuildSettings.buildAppBundle = false;
            // 日本語フォントに使う文字を登録してから（実機で文字を描くたびに止まらないように）ビルドし、終わったら元に戻す
            FontPrewarm.Prepare();
            BuildReport report;
            try
            {
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { SceneBuilder.ScenePath },
                    target = BuildTarget.Android,
                    locationPathName = path,
                    options = options,
                });
            }
            finally { FontPrewarm.Restore(); }
            Debug.Log($"ILAB_ANDROID_BUILD {report.summary.result} size={report.summary.totalSize} time={report.summary.totalTime}");
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) throw new BuildFailedException("Quest APK build failed: " + report.summary.result);
            CheckShaders();
        }

        /// <summary>自作のシェーダーが Quest 用に変換できたか。変換の失敗があってもビルド自体は成功になり、実機では色が壊れるため、ここで止める。</summary>
        public static void CheckShaders()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets/_ImpossibleLab" }))
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guid));
                if (shader == null || !ShaderUtil.ShaderHasError(shader)) continue;
                foreach (var m in ShaderUtil.GetShaderMessages(shader)) Debug.LogError($"ILAB_SHADER_NG {shader.name}: {m.message} {m.file}:{m.line} ({m.platform})");
                throw new BuildFailedException("シェーダーに誤りがあります: " + shader.name);
            }
            Debug.Log("ILAB_SHADERS OK");
        }
    }
}

using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SabiNoHate.EditorTools
{
    /// <summary>Windows 用の実行ファイルを作る。メニュー「錆の果て > Windows 用に書き出す」。</summary>
    public static class GameBuild
    {
        const string Output = "Build/SabiNoHate.exe";

        [MenuItem("錆の果て/Windows 用に書き出す")]
        public static void BuildWindows()
        {
            var report = BuildPipeline.BuildPlayer(new[] { SceneBuilder.ScenePath }, Output, BuildTarget.StandaloneWindows64, BuildOptions.None);
            Debug.Log($"[Build] {report.summary.result} {report.summary.totalSize / 1048576} MB, エラー {report.summary.totalErrors}, {report.summary.totalTime.TotalSeconds:0} 秒");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}

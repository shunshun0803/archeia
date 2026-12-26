using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace TinkerTinker.Menu.EditorTools
{
    /// <summary>
    /// 提出用の Windows ビルド。メニュー <c>Tinker/Build/Windows (Submission)</c>。
    ///
    /// 【入れるシーン】タイトル・祠（Hub）・第 1〜4 章。タイトルが 0 番目（ビルドしたゲームはここから始まる）。
    /// 第 2〜4 章のオープニング映像は、第 1 章の OpeningMovie が参照する VideoClip として同梱される。
    /// 【出力】プロジェクト直下の <c>Builds/Windows/ARCHEIA.exe</c>（.gitignore の /Builds/ で git 対象外）。
    /// 【注意】エディタだけのデバッグ（Start At Chapter 2・Reset Save On Play）はビルドには入らない＝ビルドは必ずタイトルから。
    /// </summary>
    public static class SubmissionBuild
    {
        public static readonly string[] Scenes =
        {
            "Assets/_Dev/Scenes/Title.unity",
            "Assets/_Dev/Scenes/Dev.unity",
            "Assets/_Dev/Scenes/Hub.unity",
            "Assets/_Dev/Scenes/Chapter2_Harbor.unity",
            "Assets/_Dev/Scenes/Chapter3_Marsh.unity",
            "Assets/_Dev/Scenes/Chapter4_Jungle.unity",
            "Assets/_Dev/Scenes/Chapter5_Fortress.unity",
            "Assets/_Dev/Scenes/Chapter6_Volcano.unity",
        };

        public const string OutputDir = "Builds/Windows";
        public const string ExeName = "ARCHEIA.exe";

        [MenuItem("Tinker/Build/Windows (Submission)")]
        public static void Build() => BuildTo(OutputDir);

        /// <summary>既存の出力に上書きせず、そのまま配布できる空のフォルダにもビルドできる。</summary>
        public static void BuildTo(string outputDir)
        {
            // ビルド設定のシーンの並びも提出用にそろえる（エディタで Play する時の SceneLoader の名前の解決にも使われる）。
            EditorBuildSettings.scenes = Scenes.Select(p => new EditorBuildSettingsScene(p, true)).ToArray();

            // ゲームとしての名前と画面（ウィンドウの題・実行ファイルの名前に出る）。全画面のウィンドウ・1920x1080 を既定に。
            PlayerSettings.productName = "ARCHEIA";
            PlayerSettings.companyName = "shunshun0803";
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            Directory.CreateDirectory(outputDir);
            var options = new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = Path.Combine(outputDir, ExeName),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };
            // 撮影などでエディタ側の値が変わっていても、提出版には従来の設定を使い、ビルド後に値を戻す。
            bool runInBackground = PlayerSettings.runInBackground;
            BuildReport report;
            try
            {
                PlayerSettings.runInBackground = false;
                report = BuildPipeline.BuildPlayer(options);
            }
            finally
            {
                PlayerSettings.runInBackground = runInBackground;
            }
            var s = report.summary;
            string msg = $"[SubmissionBuild] {s.result}: {s.outputPath}  size {s.totalSize / (1024f * 1024f):F0}MB  time {s.totalTime}  errors {s.totalErrors}  warnings {s.totalWarnings}";
            if (s.result == BuildResult.Succeeded) Debug.Log(msg);
            else Debug.LogError(msg);
            File.WriteAllText(Path.Combine(outputDir, "build_result.txt"), msg);
        }
    }
}

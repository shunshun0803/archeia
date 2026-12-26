using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Travel.EditorTools
{
    /// <summary>
    /// 旅の進み具合（セーブ）をエディタから扱う（試遊で「最初から」に戻すため）。
    ///
    /// 【Play を始めるたびにセーブを消す】メニュー <c>Tinker/Progress/Reset Save On Play</c>（既定で ON・チェック付き）。
    /// セーブは PlayerPrefs に残るので、一度プロローグを見ると次の Play では流れず、プロローグや目覚めの演出を試せなかった。
    /// ON の間は Play を押した瞬間（編集モードを抜ける時）にセーブを消す。Play の途中（祠と地方の行き来）では消さない＝
    /// 1 回の Play の中では進み具合が残る。セーブを残したまま試したい時（扉を開けた後・第 1 章を祓った後）は OFF にする。
    ///
    /// 【デバッグ：第 2 章から始める】メニュー <c>Tinker/Progress/Start At Chapter 2 (Debug)</c>（チェック付き・EditorPrefs）。
    /// ON の間は、どのシーンを開いていても Play を押すと第 2 章（港）から始まる（<see cref="EditorSceneManager.playModeStartScene"/>）。
    /// 第 1 章は祓った扱いにする（祠の門・セーブの流れが本番と同じになるように）。エディタだけの設定で、ビルドには影響しない。
    ///
    /// 【デバッグ：強い状態で始める】メニュー <c>Tinker/Progress/Strong Player (Debug)</c>（チェック付き・EditorPrefs）。
    /// ON の間は Play の開始時（セーブを消した後）に成長を引き上げる＝後半の章・ボスを最初から通しで遊ぶ時に、
    /// 第 1 章から鍛え直さなくてよい。値は <see cref="StrongStatLevel"/> などの定数（第 3 章の終わりくらいの強さ）。
    /// </summary>
    [InitializeOnLoad]
    public static class ProgressMenu
    {
        const string ResetOnPlayKey = "TinkerTinker.ResetSaveOnPlay";
        const string ResetOnPlayMenu = "Tinker/Progress/Reset Save On Play";

        const string StartChapter2Key = "TinkerTinker.StartAtChapter2";
        const string StartChapter2Menu = "Tinker/Progress/Start At Chapter 2 (Debug)";
        const string Chapter2ScenePath = "Assets/_Dev/Scenes/Chapter2_Harbor.unity";

        // 第 3 章から始める（第 2 章と同じ仕組み。両方 ON にはしない＝片方を ON にするともう片方は OFF）。
        const string StartChapter3Key = "TinkerTinker.StartAtChapter3";
        const string StartChapter3Menu = "Tinker/Progress/Start At Chapter 3 (Debug)";
        const string Chapter3ScenePath = "Assets/_Dev/Scenes/Chapter3_Marsh.unity";

        static bool StartAtChapter3
        {
            get => EditorPrefs.GetBool(StartChapter3Key, false);
            set => EditorPrefs.SetBool(StartChapter3Key, value);
        }

        [MenuItem(StartChapter3Menu)]
        static void ToggleStartAtChapter3()
        {
            StartAtChapter3 = !StartAtChapter3;
            if (StartAtChapter3) { StartAtChapter2 = false; StartAtChapter4 = false; StartAtChapter5 = false; StartAtChapter6 = false; }
            ApplyStartScene();
            Debug.Log($"[ProgressMenu] Play を第 3 章から始める：{(StartAtChapter3 ? "ON" : "OFF")}");
        }

        [MenuItem(StartChapter3Menu, true)]
        static bool ToggleStartAtChapter3Validate()
        {
            UnityEditor.Menu.SetChecked(StartChapter3Menu, StartAtChapter3);
            return true;
        }

        // 第 4 章から始める（同じ仕組み。ほかの「から始める」とは同時に ON にしない）。
        const string StartChapter4Key = "TinkerTinker.StartAtChapter4";
        const string StartChapter4Menu = "Tinker/Progress/Start At Chapter 4 (Debug)";
        const string Chapter4ScenePath = "Assets/_Dev/Scenes/Chapter4_Jungle.unity";

        static bool StartAtChapter4
        {
            get => EditorPrefs.GetBool(StartChapter4Key, false);
            set => EditorPrefs.SetBool(StartChapter4Key, value);
        }

        [MenuItem(StartChapter4Menu)]
        static void ToggleStartAtChapter4()
        {
            StartAtChapter4 = !StartAtChapter4;
            if (StartAtChapter4) { StartAtChapter2 = false; StartAtChapter3 = false; StartAtChapter5 = false; StartAtChapter6 = false; }
            ApplyStartScene();
            Debug.Log($"[ProgressMenu] Play を第 4 章から始める：{(StartAtChapter4 ? "ON" : "OFF")}");
        }

        [MenuItem(StartChapter4Menu, true)]
        static bool ToggleStartAtChapter4Validate()
        {
            UnityEditor.Menu.SetChecked(StartChapter4Menu, StartAtChapter4);
            return true;
        }

        // 第 5 章から始める（同じ仕組み。ほかの「から始める」とは同時に ON にしない）。
        const string StartChapter5Key = "TinkerTinker.StartAtChapter5";
        const string StartChapter5Menu = "Tinker/Progress/Start At Chapter 5 (Debug)";
        const string Chapter5ScenePath = "Assets/_Dev/Scenes/Chapter5_Fortress.unity";

        static bool StartAtChapter5
        {
            get => EditorPrefs.GetBool(StartChapter5Key, false);
            set => EditorPrefs.SetBool(StartChapter5Key, value);
        }

        [MenuItem(StartChapter5Menu)]
        static void ToggleStartAtChapter5()
        {
            StartAtChapter5 = !StartAtChapter5;
            if (StartAtChapter5) { StartAtChapter2 = false; StartAtChapter3 = false; StartAtChapter4 = false; StartAtChapter6 = false; }
            ApplyStartScene();
            Debug.Log($"[ProgressMenu] Play を第 5 章から始める：{(StartAtChapter5 ? "ON" : "OFF")}");
        }

        [MenuItem(StartChapter5Menu, true)]
        static bool ToggleStartAtChapter5Validate()
        {
            UnityEditor.Menu.SetChecked(StartChapter5Menu, StartAtChapter5);
            return true;
        }

        // 第 6 章から始める（同じ仕組み。ほかの「から始める」とは同時に ON にしない）。
        const string StartChapter6Key = "TinkerTinker.StartAtChapter6";
        const string StartChapter6Menu = "Tinker/Progress/Start At Chapter 6 (Debug)";
        const string Chapter6ScenePath = "Assets/_Dev/Scenes/Chapter6_Volcano.unity";

        static bool StartAtChapter6
        {
            get => EditorPrefs.GetBool(StartChapter6Key, false);
            set => EditorPrefs.SetBool(StartChapter6Key, value);
        }

        [MenuItem(StartChapter6Menu)]
        static void ToggleStartAtChapter6()
        {
            StartAtChapter6 = !StartAtChapter6;
            if (StartAtChapter6) { StartAtChapter2 = false; StartAtChapter3 = false; StartAtChapter4 = false; StartAtChapter5 = false; }
            ApplyStartScene();
            Debug.Log($"[ProgressMenu] Play を第 6 章から始める：{(StartAtChapter6 ? "ON" : "OFF")}");
        }

        [MenuItem(StartChapter6Menu, true)]
        static bool ToggleStartAtChapter6Validate()
        {
            UnityEditor.Menu.SetChecked(StartChapter6Menu, StartAtChapter6);
            return true;
        }

        // 2026-11-17：デバッグ「Strong Player」は撤去した。中身が 能力値・剣・防具・灯片・欠片・強化石 の引き上げだけで、
        // それらの成長がなくなったため。強化を持たせたい時は Tinker/Perks のデバッグメニュー（PerkDebugMenu）を使う。

        static ProgressMenu()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            // playModeStartScene はドメインの再読み込みで消えるので、読み込みのたびに入れ直す。
            EditorApplication.delayCall += ApplyStartScene;
        }

        static bool StartAtChapter2
        {
            get => EditorPrefs.GetBool(StartChapter2Key, false);
            set => EditorPrefs.SetBool(StartChapter2Key, value);
        }

        /// <summary>Play の開始シーンを第 2 章に（OFF なら開いているシーンのまま）。</summary>
        static void ApplyStartScene()
        {
            // テストの実行（Test Runner が作る InitTestScene… を開いて Play する）では差し替えない。
            // 差し替えるとテスト用のシーンの代わりに港が始まり、テストがいつまでも始まらなかった。
            bool testRun = EditorSceneManager.GetActiveScene().path.Contains("InitTestScene");
            string path = testRun ? null : StartAtChapter6 ? Chapter6ScenePath : StartAtChapter5 ? Chapter5ScenePath : StartAtChapter4 ? Chapter4ScenePath : StartAtChapter3 ? Chapter3ScenePath : StartAtChapter2 ? Chapter2ScenePath : null;
            EditorSceneManager.playModeStartScene = path != null ? AssetDatabase.LoadAssetAtPath<SceneAsset>(path) : null;
        }

        [MenuItem(StartChapter2Menu)]
        static void ToggleStartAtChapter2()
        {
            StartAtChapter2 = !StartAtChapter2;
            if (StartAtChapter2) { StartAtChapter3 = false; StartAtChapter4 = false; StartAtChapter5 = false; StartAtChapter6 = false; }
            ApplyStartScene();
            Debug.Log($"[ProgressMenu] Play を第 2 章から始める：{(StartAtChapter2 ? "ON" : "OFF")}");
        }

        [MenuItem(StartChapter2Menu, true)]
        static bool ToggleStartAtChapter2Validate()
        {
            UnityEditor.Menu.SetChecked(StartChapter2Menu, StartAtChapter2);
            return true;
        }

        static bool ResetOnPlay
        {
            get => EditorPrefs.GetBool(ResetOnPlayKey, true);
            set => EditorPrefs.SetBool(ResetOnPlayKey, value);
        }

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.ExitingEditMode) return;
            ApplyStartScene();
            if (ResetOnPlay)
            {
                new ProgressModel(new PlayerPrefsProgressStorage()).ResetAll();
                Debug.Log("[ProgressMenu] Play の開始でセーブを消しました（Tinker/Progress/Reset Save On Play が ON）。");
            }
            // 第 2 章から始める時は、第 1 章を祓った扱いに（消した後に付け直す）。
            if (StartAtChapter2) new ProgressModel(new PlayerPrefsProgressStorage()).MarkCleared("ch1");
            // 第 3 章から始める時は、第 1・2 章を祓った扱いに。
            if (StartAtChapter3)
            {
                var progress = new ProgressModel(new PlayerPrefsProgressStorage());
                progress.MarkCleared("ch1");
                progress.MarkCleared("ch2");
            }
            // 第 4 章から始める時は、第 1〜3 章を祓った扱いに。
            if (StartAtChapter4)
            {
                var progress = new ProgressModel(new PlayerPrefsProgressStorage());
                progress.MarkCleared("ch1");
                progress.MarkCleared("ch2");
                progress.MarkCleared("ch3");
            }
            // 第 5 章から始める時は、第 1〜4 章を祓った扱いに。
            if (StartAtChapter5)
            {
                var progress = new ProgressModel(new PlayerPrefsProgressStorage());
                progress.MarkCleared("ch1");
                progress.MarkCleared("ch2");
                progress.MarkCleared("ch3");
                progress.MarkCleared("ch4");
            }
            // 第 6 章から始める時は、第 1〜5 章を祓った扱いに。
            if (StartAtChapter6)
            {
                var progress = new ProgressModel(new PlayerPrefsProgressStorage());
                progress.MarkCleared("ch1");
                progress.MarkCleared("ch2");
                progress.MarkCleared("ch3");
                progress.MarkCleared("ch4");
                progress.MarkCleared("ch5");
            }
            // ボス戦の直前から始める時は、あらすじを見た扱いに（ここもセーブを消した後）。
            BossDebugStart.PrepareSave();
        }

        [MenuItem(ResetOnPlayMenu)]
        static void ToggleResetOnPlay()
        {
            ResetOnPlay = !ResetOnPlay;
            Debug.Log($"[ProgressMenu] Play の開始でセーブを消す：{(ResetOnPlay ? "ON" : "OFF")}");
        }

        [MenuItem(ResetOnPlayMenu, true)]
        static bool ToggleResetOnPlayValidate()
        {
            UnityEditor.Menu.SetChecked(ResetOnPlayMenu, ResetOnPlay);
            return true;
        }

        [MenuItem("Tinker/Progress/Reset Save")]
        public static void ResetSave()
        {
            new ProgressModel(new PlayerPrefsProgressStorage()).ResetAll();
            Debug.Log("[ProgressMenu] 旅の進み具合を消しました（あらすじ・祓った地方が最初からに戻ります）。");
        }

        [MenuItem("Tinker/Progress/Mark Chapter 1 Cleared")]
        public static void MarkChapter1()
        {
            new ProgressModel(new PlayerPrefsProgressStorage()).MarkCleared("ch1");
            Debug.Log("[ProgressMenu] 第 1 章を祓ったことにしました（祠へ戻る門が開きます）。");
        }
    }
}

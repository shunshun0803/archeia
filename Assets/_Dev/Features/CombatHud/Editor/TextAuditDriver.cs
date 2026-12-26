using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using TinkerTinker.CombatHud;
using TinkerTinker.GameFlow;
using TinkerTinker.Grunt;
using TinkerTinker.Menu;
using TinkerTinker.Navigation;
using TinkerTinker.Story;
using TinkerTinker.Tutorial;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TinkerTinker.CombatHud.EditorTools
{
    /// <summary>
    /// TextOverflowAudit に各 UI の「最悪ケースの文字」を流し込んで点検する Play 用ドライバ。
    /// データ由来の文字（言伝・知らせ・物語・チュートリアル・メニュー）は全件を 1 つずつ View に入れて点検する。
    /// 章シーンの文字は CollectData（編集モード）が Temp/ta_data.tsv に書き出し、Play 側がそれを読む。
    /// </summary>
    public static class TextAuditDriver
    {
        static readonly string DataPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "ta_data.tsv"));

        // ---------------------------------------------------------------- 共通

        static T Find<T>() where T : UnityEngine.Object => UnityEngine.Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);

        static T Get<T>(object o, string field)
        {
            for (var t = o.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                if (f != null) return (T)f.GetValue(o);
            }
            throw new Exception("field not found: " + field + " on " + o.GetType().Name);
        }

        static void Call(object o, string method, params object[] args)
        {
            for (var t = o.GetType(); t != null; t = t.BaseType)
            {
                var m = t.GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                if (m != null) { m.Invoke(o, args); return; }
            }
            throw new Exception("method not found: " + method);
        }

        static readonly StringBuilder Summary = new StringBuilder();

        static int Audit(string state)
        {
            var l = TextOverflowAudit.Run(state, true);
            Summary.AppendLine(state + " : " + l.Count);
            foreach (var f in l)
                Summary.AppendLine("   " + f.Kind + " " + f.Amount.ToString("0") + " " + f.Path + " | " + f.Text.Replace("\n", "\\n") + " | " + f.Detail);
            return l.Count;
        }

        public static string TakeSummary() { var s = Summary.ToString(); Summary.Length = 0; return s; }

        public static void Reset() { TextOverflowAudit.ResetReport(); Summary.Length = 0; }

        // ---------------------------------------------------------------- 編集モード：章シーンの文字を集める

        public static string CollectData()
        {
            var sb = new StringBuilder();
            string[] scenes = {
                "Assets/_Dev/Scenes/Dev.unity", "Assets/_Dev/Scenes/Chapter2_Harbor.unity", "Assets/_Dev/Scenes/Chapter3_Marsh.unity",
                "Assets/_Dev/Scenes/Chapter4_Jungle.unity", "Assets/_Dev/Scenes/Hub.unity" };
            var fields = new Dictionary<string, string>
            {
                { "_text", "HINT" }, { "_notice", "NOTICE" }, { "_openNotice", "NOTICE" }, { "_verb", "VERB" }, { "_label", "LABEL" },
                { "_displayName", "NAME" }, { "_epithet", "EPITHET" }, { "_introLine", "QUOTE" },
            };
            foreach (var path in scenes)
            {
                if (!File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", path)))) continue;
                var sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                foreach (var root in sc.GetRootGameObjects())
                    foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                    {
                        if (mb == null) continue;
                        string tn = mb.GetType().Name;
                        for (var t = mb.GetType(); t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                        {
                            foreach (var kv in fields)
                            {
                                var f = t.GetField(kv.Key, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                                if (f == null || f.FieldType != typeof(string)) continue;
                                string val = (string)f.GetValue(mb);
                                if (string.IsNullOrEmpty(val)) continue;
                                // _text は HintMessage、_label は門・水門・灯籠・封印・仕掛けだけ。ほかの View の _text/_label は除く
                                if (kv.Key == "_text" && tn != "HintMessage") continue;
                                if (kv.Key == "_label" && !(tn == "TravelGate" || tn == "SluiceTower" || tn == "FogLantern" || tn == "LanternSeal" || tn == "TempleGate" || tn == "TempleMechanism")) continue;
                                if ((kv.Key == "_displayName") && tn != "BossView" && tn != "BaseCamp") continue;
                                if ((kv.Key == "_epithet" || kv.Key == "_introLine") && tn != "BossView") continue;
                                sb.Append(kv.Value).Append('\t').Append(Path.GetFileNameWithoutExtension(path)).Append('\t').Append(tn).Append('\t')
                                  .Append(val.Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\r", "")).Append('\n');
                            }
                        }
                    }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(DataPath));
            File.WriteAllText(DataPath, sb.ToString());
            return "collected " + sb.ToString().Split('\n').Length + " lines";
        }

        struct Row { public string Kind, Scene, Type, Text; }

        static List<Row> LoadData()
        {
            var list = new List<Row>();
            if (!File.Exists(DataPath)) return list;
            foreach (var line in File.ReadAllLines(DataPath, Encoding.UTF8))
            {
                var p = line.Split('\t');
                if (p.Length < 4) continue;
                list.Add(new Row { Kind = p[0], Scene = p[1], Type = p[2], Text = p[3].Replace("\\n", "\n").Replace("\\\\", "\\") });
            }
            return list;
        }

        // ---------------------------------------------------------------- Play：章のシーン

        public static string Hud()
        {
            var hud = Find<CombatHudView>();
            var flow = Find<GameFlowView>();
            if (hud == null || flow == null) return "no hud/flow";
            hud.SetPlayerHp(1f); hud.SetSpirit(1f); hud.SetMusou(1f);
            hud.SetBossVisible(true); hud.SetBossName("空墜ちの古竜、ウラノス"); hud.SetBossHp(1f); hud.SetBossPoise(0.7f);
            hud.SetCombo(1234); hud.SetComboTimer(1f); hud.SetKills(150, 150);
            flow.SetEstus(4, 9);
            flow.SetPrompt("休む   [↑ / G]");
            var bases = new List<BaseCampStatus>
            {
                new BaseCampStatus("倉庫街の拠点", BaseCampState.Hostile, 18, true, "狼煙まで 12 秒"),
                new BaseCampStatus("市場の拠点", BaseCampState.Hostile, 10, true, "潮が澱の柱を守る ─ 水門を開け"),
                new BaseCampStatus("僧院の拠点", BaseCampState.Hostile, 12, true, "霧が澱の柱を守る ─ 灯籠を灯せ"),
                new BaseCampStatus("廃塔の拠点", BaseCampState.CommanderOut, 0, true, null),
                new BaseCampStatus("中庭の拠点", BaseCampState.Captured, 0, true, null),
                new BaseCampStatus("北東の浮島の拠点", BaseCampState.Hostile, 8, false, null),
                new BaseCampStatus("封印が澱の柱を守る拠点", BaseCampState.Hostile, 99, true, "封印が澱の柱を守る ─ 高みの封石を解け"),
            };
            hud.SetObjective(BaseObjectiveText.Build(bases, "寺院の守りが崩れた"));
            int n = Audit("HUD full (camps 7, combo 1234, boss bar)");
            // 全拠点制圧の見出し
            var done = new List<BaseCampStatus> { new BaseCampStatus("a", BaseCampState.Captured, 0, true), new BaseCampStatus("b", BaseCampState.Captured, 0, true) };
            hud.SetObjective(BaseObjectiveText.Build(done, "寺院の守りが崩れた"));
            n += Audit("HUD all captured");
            hud.SetObjective(BaseObjectiveText.Build(bases.GetRange(0, 4)));
            hud.SetKills(50, 50);
            n += Audit("HUD kills quota");
            // ボスバーの名前（全ボス）
            foreach (var r in LoadData())
                if (r.Kind == "NAME" && r.Type == "BossView") { hud.SetBossName(r.Text); n += Audit("HUD boss bar name: " + r.Text); }
            hud.SetBossName("空墜ちの古竜、ウラノス");
            return "HUD " + n;
        }

        public static string BossTitles()
        {
            var flow = Find<GameFlowView>();
            if (flow == null) return "no flow";
            var rows = LoadData();
            var names = new List<string>(); var epis = new List<string>(); var quotes = new List<string>();
            foreach (var r in rows)
            {
                if (r.Type != "BossView") continue;
                if (r.Kind == "NAME") names.Add(r.Text); else if (r.Kind == "EPITHET") epis.Add(r.Text); else if (r.Kind == "QUOTE") quotes.Add(r.Text);
            }
            int n = 0;
            string longN = ""; foreach (var s in names) if (s.Length > longN.Length) longN = s;
            string longE = ""; foreach (var s in epis) if (s.Length > longE.Length) longE = s;
            string longQ = ""; foreach (var s in quotes) if (s.Length > longQ.Length) longQ = s;
            flow.ShowBossTitle(longN, longE, longQ, true);
            n += Audit("BossTitle longest (" + longN + " / " + longE + ")");
            foreach (var s in names) { flow.ShowBossTitle(s, "遺跡の番人", "…", false); n += Audit("BossTitle name " + s); }
            foreach (var s in epis) { flow.ShowBossTitle("空墜ちの古竜、ウラノス", s, "…", false); n += Audit("BossTitle epithet " + s); }
            foreach (var s in quotes) { flow.ShowBossTitle("空墜ちの古竜、ウラノス", "遺跡の番人", s, true); n += Audit("BossTitle quote " + s); }
            return "boss titles " + n + " (names " + names.Count + ", epithets " + epis.Count + ", quotes " + quotes.Count + ")";
        }

        public static string MoveNames()
        {
            var v = Find<MoveNameView>();
            if (v == null) return "no movenames";
            int n = 0;
            var all = new List<(string, MoveTier)>();
            foreach (var name in new[] { "スラッシュ", "ツインスラッシュ", "リバースカット", "フィニッシュカット" }) all.Add((name, MoveTier.Normal));
            foreach (var name in new[] { "ヘビースラッシュ", "ブレイクエッジ", "クエイクブロウ", "ロアクリーブ", "ダッシュスラッシュ", "ジャッジメント", "スカイフォール", "ライジングエッジ", "スピンエッジ", "ワールウィンド", "ランドクラッシュ", "ハイキック", "リバースカット" }) all.Add((name, MoveTier.Strong));
            foreach (var name in new[] { "アースレンド", "スカイエッジ", "スワローダンス", "ダイブスラッシュ" }) all.Add((name, MoveTier.Skill));
            foreach (TinkerTinker.Perks.PerkFamily family in System.Enum.GetValues(typeof(TinkerTinker.Perks.PerkFamily)))
            {
                for (int index = 1; index <= 3; index++)
                {
                    var name = TinkerTinker.CombatHud.MoveNames.ResonantSkillName(index, family);
                    if (name != null) all.Add((name, MoveTier.Skill));
                }
            }
            all.Add(("ブレイズストーム", MoveTier.Ultimate));
            foreach (var (name, tier) in all)
            {
                v.Show(name, tier);
                n += Audit("MoveName " + tier + " " + name);
            }
            v.ShowDeathblow();
            n += Audit("LastRites stamp");
            return "move names " + n;
        }

        public static string Notices()
        {
            var flow = Find<GameFlowView>();
            if (flow == null) return "no flow";
            var list = new List<string>();
            string camp = "北東の浮島の拠点";
            list.AddRange(new[] {
                "力尽きた", MenuTexts.BuildTip,
                "機械兵の隊長が現れた", "待ち伏せだ", "見回りの部隊に見つかった", "部隊を退けた", "部位を破壊した ─ その部位の技は封じられた",
                "番人が猛り狂う ─ 息をつかせぬ猛攻", "使徒が構えを変えた ─ 隙を待つ見切りの剣",
                "「" + camp + "」を討ち取った ─ 拠点の守りが崩れた", "最後の波が来る", "第 3 波が来る",
                camp + "に拠点兵長が現れた", "潮が引いた ─ " + camp + "の守りが崩れる", "潮が満ちた ─ " + camp + "の楔が水に守られる",
                "灯の光が澱の柱に届いた ─ " + camp + "の守りが崩れる", "霧が澱の柱を守る ─ 灯籠を灯さねば数えぬ", "封印が解けた ─ " + camp + "の守りが崩れる",
                "封印が澱の柱を守る ─ 高みの封石を解かねば数えぬ", "霧が" + camp + "の澱の柱を覆った", "狼煙台に火が入った ─ 壊さねば増援が来る",
                "狼煙台を壊した ─ 増援は来ない", "狼煙が上がった ─ " + camp + "に増援が来る",
                camp + "を制圧した ─ 全拠点制圧、寺院の守りが崩れた", camp + "を制圧した ─ 次は 東の拠点へ", camp + "を制圧した",
                "体勢が崩れた ─ 倒れている間に近づき、□ でラストライツ（大ダメージ）", "近道が開いた", "灯火台に光が灯った", "休息した",
                "HP が減った ─ ↓ / X で回復薬を飲もう", "休息した ─ 祝福の選び直し +1", "深みには入れない",
                "大灯籠の灯が灯った　（大灯籠 3 / 3）", "残り火が灯った ─ 消える前に渡れ（40 秒）", "封印の水門を解いている ─ 這い出る機械兵を退けろ",
                "光が封印の結晶に届いた ─ 封印が解けた", "月の回廊の扉の封印　1 / 2",
                "「" + TreasureRewards.Name(TreasureKind.Vitality) + "」を手に入れた ─ " + TreasureRewards.Effect(TreasureKind.Vitality),
                "「" + TreasureRewards.Name(TreasureKind.Estus) + "」を手に入れた ─ " + TreasureRewards.Effect(TreasureKind.Estus),
                "「" + TreasureRewards.Name(TreasureKind.Spirit) + "」を手に入れた ─ " + TreasureRewards.Effect(TreasureKind.Spirit),
            });
            foreach (var r in LoadData())
                if (r.Kind == "NOTICE") list.Add(r.Text);
            int n = 0;
            foreach (var s in list)
            {
                // ShowNotice は表示中だと順番待ちになるので、内部の StartNotice を直接呼ぶ
                Call(flow, "StartNotice", s, Color.white);
                n += Audit("Notice: " + s);
            }
            Call(flow, "StartNotice", "", Color.white);
            return "notices " + n + " / " + list.Count;
        }

        public static string Prompts()
        {
            var flow = Find<GameFlowView>();
            if (flow == null) return "no flow";
            var list = new List<string> {
                "休む   [↑ / G]", "振りほどく   [□ / ○ 連打]", "とどめ   [□ / 左クリック]", "吊り荷を落とす   [↑ / G]", "吊り荷を巻き上げている……",
                "扉は固く閉ざされている　─　こちらからは開かない", "扉を開ける   [↑ / G]", "宝箱を開ける   [↑ / G]", "灰文を読む   [↑ / G]", "閉じる   [↑ / G]",
                "機械兵を退けて封印を解け", "鏡の台を回す   [↑ / G]", "残り火　40 秒", "灯火台に光が灯った",
            };
            foreach (var r in LoadData())
            {
                if (r.Kind == "LABEL") { list.Add(r.Text + "へ渡る   [↑ / G]"); list.Add(r.Text + "　─　まだ渡れない"); list.Add(r.Text + "　─　赤い光は祓われた"); list.Add(r.Text + "の封印を解く   [↑ / G]"); list.Add(r.Text + "を開く   [↑ / G]"); }
                if (r.Kind == "VERB") list.Add(r.Text + "   [↑ / G]");
            }
            int n = 0;
            foreach (var s in list) { flow.SetPrompt(s); n += Audit("Prompt: " + s); }
            flow.SetPrompt(null);
            return "prompts " + n + " / " + list.Count;
        }

        public static string Hints()
        {
            var flow = Find<GameFlowView>();
            if (flow == null) return "no flow";
            int n = 0, c = 0;
            foreach (var r in LoadData())
            {
                if (r.Kind != "HINT") continue;
                c++;
                flow.SetMessage(r.Text);
                n += Audit("Hint [" + r.Scene + "]: " + r.Text);
            }
            flow.SetMessage(null);
            return "hints " + n + " / " + c;
        }

        public static string Respawn()
        {
            var flow = Find<GameFlowView>();
            if (flow == null) return "no flow";
            var labels = new List<string>();
            foreach (var d in AssetDatabase.FindAssets("t:StageDefinition"))
            {
                var st = AssetDatabase.LoadAssetAtPath<StageDefinition>(AssetDatabase.GUIDToAssetPath(d));
                foreach (var a in st.Areas) labels.Add(a.Name + "　（最後に休んだ）");
            }
            int n = 0;
            foreach (var s in labels) { flow.ShowRespawnChoice(new[] { s, "灯火台 2", "灯火台 3", "灯火台 4", "灯火台 5" }, 0); n += Audit("Respawn: " + s); }
            flow.HideRespawnChoice();
            return "respawn " + n + " / " + labels.Count;
        }

        public static string Results()
        {
            var flow = Find<GameFlowView>();
            if (flow == null) return "no flow";
            int n = 0;
            string body = "撃破数　9999\n最大ヒット数　9999\n力尽きた回数　99\nクリア時間　99:59:59";
            foreach (var d in AssetDatabase.FindAssets("t:StageDefinition"))
            {
                var st = AssetDatabase.LoadAssetAtPath<StageDefinition>(AssetDatabase.GUIDToAssetPath(d));
                string title = string.IsNullOrEmpty(st.ClearTitle) ? "遺跡の番人を討ち果たした" : st.ClearTitle;
                flow.ShowResult(title, body, "続ける   [Start / Esc]");
                n += Audit("Result: " + title);
            }
            flow.ShowResult("遺跡の番人を討ち果たした", body, "もう一度遊ぶ   [Start / Esc]");
            n += Audit("Result default");
            return "results " + n;
        }

        public static string Story()
        {
            var sv = Find<StoryView>();
            if (sv == null) return "no story";
            int n = 0, c = 0;
            foreach (var d in AssetDatabase.FindAssets("t:StageDefinition"))
            {
                var st = AssetDatabase.LoadAssetAtPath<StageDefinition>(AssetDatabase.GUIDToAssetPath(d));
                if (st == null) continue;
                c++;
                sv.PlayNarration(st.ChapterLabel, st.Title, st.OpeningLines, "続ける   [Start / Esc]");
                sv.AdvanceNarration(); // 全行を出す
                n += Audit("Narration opening: " + st.Title + " (lines " + st.OpeningLines.Length + ")");
                sv.PlayNarration(st.ChapterLabel + "　終", st.Title, st.EndingLines, "祠へ戻る   [Start / Esc]");
                sv.AdvanceNarration();
                n += Audit("Narration ending: " + st.Title + " (lines " + st.EndingLines.Length + ")");
                foreach (var a in st.Areas) { sv.ShowAreaName(a.Name, a.Subtitle); n += Audit("Area: " + a.Name + " / " + a.Subtitle); }
                foreach (var gl in st.GreetingLines) { sv.ShowSubtitle(st.GreetingSpeaker, gl); n += Audit("Subtitle: " + gl); }
            }
            Call(sv, "Update"); // 閉じる前に 1 回
            // 閉じて戻す
            for (int i = 0; i < 3; i++) sv.AdvanceNarration();
            Get<GameObject>(sv, "_narrationRoot").SetActive(false);
            Get<RectTransform>(sv, "_areaRoot").gameObject.SetActive(false);
            Get<RectTransform>(sv, "_subtitleRoot").gameObject.SetActive(false);
            return "story " + n + " (stages " + c + ")";
        }

        public static string Tutorial()
        {
            var tv = Find<TutorialView>();
            if (tv == null) return "no tutorial";
            int n = 0;
            int total = TutorialModel.StepCount;
            for (int i = 0; i <= total; i++)
            {
                var step = (TutorialStep)i;
                string title = TutorialTexts.Title(step), body = TutorialTexts.Body(step);
                string prog = TutorialTexts.Progress(step, 99999f);
                if (i < total) tv.ShowStep(i + 1, total, title, body); else tv.ShowDone(title, body, 99f);
                tv.SetProgress(prog);
                n += Audit("Tutorial " + step);
            }
            tv.Hide();
            return "tutorial " + n;
        }

        public static string Pause()
        {
            var pv = Find<PauseMenuView>();
            if (pv == null) return "no pause";
            int n = 0;
            string status = "Lv 40　　選べる祝福 ×99　　選び直し ×99　　宝箱の欠片 ×99";
            pv.SetOutline(true);
            pv.Show(1f, 1f, 1f, 1f, status);
            var root = (RectTransform)typeof(MenuViewBase).GetProperty("Root", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(pv);
            var pages = new List<RectTransform>();
            foreach (var k in Get<Dictionary<RectTransform, Selectable>>(pv, "_firstSelect").Keys) pages.Add(k);

            foreach (var page in pages)
            {
                foreach (var p in pages) p.gameObject.SetActive(p == page);
                n += Audit("Pause page: " + page.name);
            }
            pv.Hide();
            // 全ページを閉じた状態へ
            foreach (var p in pages) p.gameObject.SetActive(false);
            return "pause " + n + " (pages " + pages.Count + ")";
        }

        // ---------------------------------------------------------------- Title

        public static string Title()
        {
            var tv = Find<TitleView>();
            if (tv == null) return "no title";
            int n = 0;
            tv.Show(true, 1f, 1f, 1f, 1f);
            tv.SkipToMenu();
            tv.SetLogo(1f);
            n += Audit("Title main (hasSave)");
            var pages = new List<RectTransform>();
            foreach (var k in Get<Dictionary<RectTransform, Selectable>>(tv, "_firstSelect").Keys) pages.Add(k);
            foreach (var page in pages)
            {
                foreach (var p in pages) p.gameObject.SetActive(p == page);
                n += Audit("Title page: " + page.name);
            }
            // 元の最初のページへ戻す
            tv.Show(true, 1f, 1f, 1f, 1f);
            tv.SkipToMenu();
            return "title " + n + " (pages " + pages.Count + ")";
        }

        // ---------------------------------------------------------------- 読み込み画面

        public static string Loading()
        {
            var go = new GameObject("LoadingScreen_audit");
            var ls = go.AddComponent<TinkerTinker.Transitions.LoadingScreen>();
            Call(ls, "Build");
            var canvas = Get<Canvas>(ls, "_canvas");
            canvas.enabled = true;
            Get<CanvasGroup>(ls, "_contentGroup").alpha = 1f;
            var tips = TinkerTinker.Transitions.LoadingTips.All;
            int n = 0;
            for (int i = 0; i < TinkerTinker.Transitions.LoadingTable.SceneNames().Length; i++)
            {
                var info = TinkerTinker.Transitions.LoadingTable.ByIndex(i);
                Call(ls, "Apply", info);
                n += Audit("Loading screen: " + info.Title);
            }
            // 長い札・題の最悪ケース＋全ヒント
            var longest = ""; foreach (var t in tips) if (t.Length > longest.Length) longest = t;
            Get<Text>(ls, "_tip").text = longest;
            n += Audit("Loading longest tip");
            foreach (var t in tips)
            {
                Get<Text>(ls, "_tip").text = t;
                n += Audit("Loading tip: " + t);
            }
            canvas.enabled = false;
            UnityEngine.Object.Destroy(go);
            return "loading " + n + " (tips " + tips.Length + ")";
        }

        // ---------------------------------------------------------------- 道しるべ

        public static string NavSetup()
        {
            var nv = Find<NavigationView>();
            if (nv == null) return "no nav";
            var cam = Camera.main;
            var p = cam.transform.position + cam.transform.forward * 30f;
            var targets = new List<NavTarget>
            {
                new NavTarget(NavKind.Base, p, "北東の浮島の拠点", true, true),
                new NavTarget(NavKind.BaseCommander, p + cam.transform.right * 25f, "封印が澱の柱を守る拠点", true),
                new NavTarget(NavKind.General, cam.transform.position - cam.transform.forward * 40f, "静刃将シラヌイ", true),
                new NavTarget(NavKind.BossGate, p - cam.transform.right * 40f, "番人の遺跡の門", true),
                new NavTarget(NavKind.Plain, cam.transform.position + cam.transform.right * 300f, "赤光の平原", true),
            };
            nv.SetTargets(targets);
            return "nav set " + targets.Count;
        }

        public static string NavAudit() => "nav " + Audit("Navigation labels");

        public static string Now(string state) { return "now " + Audit(state); }
    }
}

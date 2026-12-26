using NUnit.Framework;
using TinkerTinker.Story;
using TinkerTinker.Transitions;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Tests
{
    /// <summary>読み込み画面の純粋な部分：行き先 → 内容の表、ヒントの選び方、暗転の曲線。</summary>
    public class TransitionTests
    {
        [TestCase("Assets/_Dev/Scenes/Dev.unity", "第一章", "灯の草原", "ch1")]
        [TestCase("Assets/_Dev/Scenes/Chapter2_Harbor.unity", "第二章", "水没した港", "ch2")]
        [TestCase("Assets/_Dev/Scenes/Chapter3_Marsh.unity", "第三章", "霧の湿地", "ch3")]
        [TestCase("Assets/_Dev/Scenes/Chapter4_Jungle.unity", "第四章", "密林の寺院", "ch4")]
        [TestCase("Assets/_Dev/Scenes/Chapter5_Fortress.unity", "第五章", "嵐の海上要塞", "ch5")]
        [TestCase("Assets/_Dev/Scenes/Chapter6_Volcano.unity", "第六章", "溶岩の火山炉", "ch6")]
        [TestCase("Assets/_Dev/Scenes/Hub.unity", "", "灯守の祠", "hub")]
        [TestCase("Assets/_Dev/Scenes/Title.unity", "", "ARCHEIA", "title")]
        public void Resolve_KnownScenes(string path, string label, string title, string art)
        {
            var info = LoadingTable.Resolve(path);
            Assert.AreEqual(label, info.Label);
            Assert.AreEqual(title, info.Title);
            Assert.AreEqual(art, info.ArtKey);
        }

        [Test]
        public void Resolve_NameOnlyBackslashAndCase()
        {
            Assert.AreEqual("ch2", LoadingTable.Resolve("chapter2_harbor").ArtKey);
            Assert.AreEqual("ch1", LoadingTable.Resolve("Assets\\_Dev\\Scenes\\Dev.unity").ArtKey);
        }

        [Test]
        public void Resolve_UnknownOrEmpty_IsBlank()
        {
            foreach (var path in new[] { null, "", "Assets/Foo/Unknown.unity" })
            {
                var info = LoadingTable.Resolve(path);
                Assert.AreEqual("", info.Label);
                Assert.AreEqual("", info.Title);
                Assert.AreEqual("", info.ArtKey);
            }
        }

        [Test]
        public void Table_MatchesStageDefinitions()
        {
            // 札・題を StageDefinition から写して持っているので、直した時にずれたらここで気づく。
            string[] assets = { "Chapter1_EmberPlain", "Chapter2_SunkenHarbor", "Chapter3_MistMarsh", "Chapter4_JungleTemple", "Chapter5_StormFortress", "Chapter6_VolcanoFurnace" };
            string[] scenes = { "Dev", "Chapter2_Harbor", "Chapter3_Marsh", "Chapter4_Jungle", "Chapter5_Fortress", "Chapter6_Volcano" };
            for (int i = 0; i < assets.Length; i++)
            {
                var guids = AssetDatabase.FindAssets(assets[i] + " t:StageDefinition");
                Assert.IsNotEmpty(guids, assets[i]);
                var def = AssetDatabase.LoadAssetAtPath<StageDefinition>(AssetDatabase.GUIDToAssetPath(guids[0]));
                var info = LoadingTable.Resolve(scenes[i]);
                Assert.AreEqual(def.ChapterLabel, info.Label, scenes[i]);
                Assert.AreEqual(def.Title, info.Title, scenes[i]);
            }
        }

        [Test]
        public void VolcanoFinale_HasSceneAndEndingNarration()
        {
            const string scene = "Assets/_Dev/Scenes/Chapter6_Volcano.unity";
            const string stage = "Assets/_Dev/Features/Story/Data/Chapter6_VolcanoFurnace.asset";
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(scene), scene);
            var definition = AssetDatabase.LoadAssetAtPath<StageDefinition>(stage);
            Assert.IsNotNull(definition, stage);
            Assert.AreEqual("ch6", definition.RegionId);
            Assert.IsNotEmpty(definition.EndingLines);
            Assert.IsTrue(StaffRollLogic.IsFinale(definition.RegionId, definition.NextScenePath));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(TinkerTinker.Menu.MenuTexts.TitleScenePath));
        }

        [Test]
        public void Tips_AllNonEmpty()
        {
            Assert.IsNotEmpty(LoadingTips.All);
            foreach (var t in LoadingTips.All) Assert.IsFalse(string.IsNullOrWhiteSpace(t));
        }

        [Test]
        public void PickIndex_InRangeAndNeverRepeatsLast()
        {
            int n = LoadingTips.All.Length;
            for (int last = -1; last < n; last++)
            for (int k = 0; k <= 20; k++)
            {
                int i = LoadingTips.PickIndex(n, k / 20f, last);
                Assert.That(i, Is.InRange(0, n - 1));
                if (last >= 0) Assert.AreNotEqual(last, i, "last=" + last + " r=" + k / 20f);
            }
        }

        [Test]
        public void PickIndex_CoversEveryTip()
        {
            int n = LoadingTips.All.Length;
            var seen = new bool[n];
            for (int k = 0; k < 200; k++) seen[LoadingTips.PickIndex(n, k / 200f, -1)] = true;
            foreach (var s in seen) Assert.IsTrue(s);
        }

        [Test]
        public void PickIndex_EdgeCounts()
        {
            Assert.AreEqual(-1, LoadingTips.PickIndex(0, 0.5f, -1));
            Assert.AreEqual(0, LoadingTips.PickIndex(1, 0.9f, 0));
            Assert.AreEqual(1, LoadingTips.PickIndex(2, 0.3f, 0));
        }

        [Test]
        public void Ease_EndpointsMonotonicAndClamped()
        {
            Assert.AreEqual(0f, FadeCurve.Ease(-1f));
            Assert.AreEqual(1f, FadeCurve.Ease(2f));
            Assert.AreEqual(0.5f, FadeCurve.Ease(0.5f), 1e-5f);
            float prev = 0f;
            for (int i = 1; i <= 20; i++)
            {
                float v = FadeCurve.Ease(i / 20f);
                Assert.GreaterOrEqual(v, prev);
                prev = v;
            }
            Assert.Less(FadeCurve.Ease(0.1f), 0.1f);   // 始まりはゆっくり
            Assert.Greater(FadeCurve.Ease(0.9f), 0.9f); // 終わりもゆっくり
        }

        [Test]
        public void FadeAlpha_OutAndIn()
        {
            Assert.AreEqual(0f, FadeCurve.FadeOutAlpha(0f, 0.6f));
            Assert.AreEqual(1f, FadeCurve.FadeOutAlpha(0.6f, 0.6f));
            Assert.AreEqual(1f, FadeCurve.FadeInAlpha(0f, 0.8f));
            Assert.AreEqual(0f, FadeCurve.FadeInAlpha(1.5f, 0.8f));
            Assert.AreEqual(1f, FadeCurve.FadeOutAlpha(0f, 0f), "長さ 0 は即完了");
        }

        [Test]
        public void LoadProgress_AndReveal()
        {
            Assert.AreEqual(0f, FadeCurve.NormalizeLoadProgress(0f));
            Assert.AreEqual(1f, FadeCurve.NormalizeLoadProgress(0.9f), 1e-5f);
            Assert.AreEqual(1f, FadeCurve.NormalizeLoadProgress(1f));
            Assert.IsFalse(FadeCurve.CanReveal(0.9f, FadeCurve.MinLoadSeconds - 0.01f), "最低秒数に届くまで閉じない");
            Assert.IsFalse(FadeCurve.CanReveal(0.5f, 10f), "読み込みが済むまで閉じない");
            Assert.IsTrue(FadeCurve.CanReveal(0.9f, FadeCurve.MinLoadSeconds));
        }
    }
}

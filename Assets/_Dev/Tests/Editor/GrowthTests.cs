using NUnit.Framework;
using TinkerTinker.GameFlow;
using TinkerTinker.PlayerController;
using TinkerTinker.Travel;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 経験値の量の表（GrowthRules）と、撤去した旧成長の後始末（古いセーブを読んでも壊れない）。
    /// 【2026-11-17】能力値・レベルの費用・剣と防具の強化・強化石・残り火のテストは、仕組みごと撤去したので削除した。
    /// </summary>
    public sealed class GrowthTests
    {
        sealed class MemoryStorage : IProgressStorage
        {
            public string Json = "";
            public string Load() => Json;
            public void Save(string json) { Json = json; }
        }

        [Test]
        public void EmberAmounts_ByEnemy()
        {
            Assert.AreEqual(1, GrowthRules.GruntEmbers("剣兵", false));
            Assert.AreEqual(2, GrowthRules.GruntEmbers("盾兵", false));
            Assert.AreEqual(4, GrowthRules.GruntEmbers("重装兵", false));
            Assert.AreEqual(10, GrowthRules.GruntEmbers("隊長", false));
            Assert.AreEqual(15, GrowthRules.GruntEmbers("剣兵", true), "兵長は種類に関係なく 15");
            Assert.AreEqual(100, GrowthRules.BossEmbers(true));
            Assert.AreEqual(40, GrowthRules.BossEmbers(false));
        }

        [Test]
        public void OldSave_WithRemovedFields_LoadsAndKeepsTheRest()
        {
            // 旧セーブ：欠片・能力値・剣・防具・強化石・残り火・宝箱の灯片の数が入っている。今の Data には無い項目は読み飛ばされる。
            var storage = new MemoryStorage
            {
                Json = "{\"Cleared\":[\"ch1\"],\"OpenedChests\":[\"ch1:chest:a\"],\"VitalityShards\":3,\"Embers\":500,"
                     + "\"GrowthLevels\":[5,5,5,5,5],\"WeaponLevel\":7,\"ArmorLevel\":4,\"Steel\":9,"
                     + "\"RemnantEmbers\":120,\"RemnantScene\":\"x\",\"RemnantX\":1.0,\"LastScene\":\"Assets/y.unity\"}",
            };
            var p = new ProgressModel(storage);
            Assert.IsTrue(p.IsCleared("ch1"), "残る項目は読める");
            Assert.IsTrue(p.IsChestOpened("ch1:chest:a"));
            Assert.AreEqual("Assets/y.unity", p.LastScene);
            p.MarkCleared("ch2"); // 書き直しても落ちない
            Assert.IsFalse(storage.Json.Contains("WeaponLevel"), "書き直すと旧項目は消える");
            Assert.IsTrue(new ProgressModel(storage).IsCleared("ch2"));
        }

        [Test]
        public void MusouGainScale_MultipliesGaugePerHit()
        {
            var s = PlayerResourceSettings.Default;
            var a = new PlayerResourceModel();
            var b = new PlayerResourceModel { MusouGainScale = 2f };
            a.Reset(s);
            b.Reset(s);
            a.OnHitLanded(false, false, s);
            b.OnHitLanded(false, false, s);
            Assert.AreEqual(a.Musou.CurrentValue * 2f, b.Musou.CurrentValue, 1e-4f);
        }
    }
}

using NUnit.Framework;
using TinkerTinker.GameFlow;
using TinkerTinker.UiKit;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>UI 方向 F1（古代石碑・紋章）：ボタン表記の変換・スプライトの生成・知らせの整形と副題。</summary>
    public class UiStyleTests
    {
        [Test]
        public void KeyLabel_PicksSideByDevice()
        {
            Assert.AreEqual("↑", InputGlyphs.KeyLabel("↑ / G", GlyphDevice.Gamepad));
            Assert.AreEqual("G", InputGlyphs.KeyLabel("↑ / G", GlyphDevice.Keyboard));
            Assert.AreEqual("□", InputGlyphs.KeyLabel("□ / 左クリック", GlyphDevice.Gamepad));
            Assert.AreEqual("左クリック", InputGlyphs.KeyLabel("□ / 左クリック", GlyphDevice.Keyboard));
        }

        [Test]
        public void PadLabel_UsesPlayStationLayout()
        {
            Assert.AreEqual("R1", InputGlyphs.KeyLabel("RB / V", GlyphDevice.Gamepad));
            Assert.AreEqual("OPTIONS", InputGlyphs.KeyLabel("Start / Esc", GlyphDevice.Gamepad));
            Assert.AreEqual("Esc", InputGlyphs.KeyLabel("Start / Esc", GlyphDevice.Keyboard));
            Assert.AreEqual("L2", InputGlyphs.KeyLabel("LT / Q", GlyphDevice.Gamepad));
        }

        [Test]
        public void KeyLabel_NoSeparator_IsSameOnBothDevices()
        {
            Assert.AreEqual("Esc", InputGlyphs.KeyLabel("Esc", GlyphDevice.Gamepad));
            Assert.AreEqual("Esc", InputGlyphs.KeyLabel("Esc", GlyphDevice.Keyboard));
        }

        [Test]
        public void Parse_SplitsVerbAndPlate()
        {
            var segs = InputGlyphs.Parse("雷を呼ぶ   [↑ / G]", GlyphDevice.Keyboard);
            Assert.AreEqual(2, segs.Count);
            Assert.IsFalse(segs[0].IsKey);
            Assert.AreEqual("雷を呼ぶ", segs[0].Text);
            Assert.IsTrue(segs[1].IsKey);
            Assert.AreEqual("G", segs[1].Text);
        }

        [Test]
        public void Parse_PlateInMiddle_AndNoBracket()
        {
            var segs = InputGlyphs.Parse("今やること [↑ / G] を押せ", GlyphDevice.Gamepad);
            Assert.AreEqual(3, segs.Count);
            Assert.AreEqual("↑", segs[1].Text);
            Assert.AreEqual(1, InputGlyphs.Parse("休む", GlyphDevice.Gamepad).Count);
            Assert.IsFalse(InputGlyphs.HasKey("休む"));
            Assert.IsTrue(InputGlyphs.HasKey("休む [↑ / G]"));
            Assert.AreEqual(0, InputGlyphs.Parse("", GlyphDevice.Gamepad).Count);
        }

        [Test]
        public void Plain_RendersSelectedDevice()
        {
            Assert.AreEqual("休む [↑]", InputGlyphs.Plain("休む   [↑ / G]", GlyphDevice.Gamepad));
        }

        [Test]
        public void SpriteFactory_BuildsEverySprite_WithBorders()
        {
            foreach (var spec in StyleSpriteFactory.Specs)
            {
                var s = StyleSpriteFactory.CreateSprite(spec.Name);
                Assert.IsNotNull(s, spec.Name);
                Assert.AreEqual(spec.W, s.texture.width, spec.Name);
                if (spec.Border > 0) Assert.AreEqual(spec.Border, s.border.x, spec.Name + " の 9-slice");
                // 全部が透明ではない（描かれている）
                bool any = false;
                foreach (var px in s.texture.GetPixels()) if (px.a > 0.5f) { any = true; break; }
                Assert.IsTrue(any, spec.Name + " が空");
                Object.DestroyImmediate(s.texture);
                Object.DestroyImmediate(s);
            }
        }

        [Test]
        public void SpriteFactory_IsDeterministic()
        {
            var a = StyleSpriteFactory.CreateTexture("stone_plate");
            var b = StyleSpriteFactory.CreateTexture("stone_plate");
            CollectionAssert.AreEqual(a.GetPixels32(), b.GetPixels32());
            Object.DestroyImmediate(a);
            Object.DestroyImmediate(b);
        }

        [Test]
        public void SpriteFactory_HasExpectedSpritesAndNoOldBrassOnes()
        {
            foreach (var n in new[] { "stone_plate", "hp_frame", "musou_frame", "hp_cap_left", "hp_tip_right", "pip_full", "pip_empty",
                                      "star4", "crest_ring", "compass_disc", "compass_dial", "compass_tip", "notice_plate", "rule_tip", "flask" })
                Assert.IsNotNull(StyleSpriteFactory.Find(n), n);
            foreach (var n in new[] { "slot_frame", "diamond_cap", "end_cap", "flame_full", "flame_empty", "ember_bar", "dial_frame", "dial_back", "plate", "glyph_base", "north_notch" })
                Assert.Throws<System.ArgumentException>(() => StyleSpriteFactory.Find(n), n + " は廃止");
        }

        [Test]
        public void Sprites_AreFlatTwoTone_NoBlurredShadow()
        {
            // 平塗り：pip_full の不透明な画素は、上半分の聖域光・下半分の暗い聖域光・輪郭・中心の芯の少数の色に収まる（グラデーションなし）。
            var tex = StyleSpriteFactory.CreateTexture("pip_full");
            var colors = new System.Collections.Generic.HashSet<Color32>();
            var counts = new System.Collections.Generic.Dictionary<Color32, int>();
            foreach (var px in tex.GetPixels32()) if (px.a == 255) { counts.TryGetValue(px, out var n); counts[px] = n + 1; }
            int major = 0;
            foreach (var kv in counts) if (kv.Value >= 6) major++; // 縁の 1px の混ざり（アンチエイリアス）は数えない
            colors.Clear();
            Assert.LessOrEqual(major, 6, "主な色数");
            Object.DestroyImmediate(tex);
        }

        [Test]
        public void Palette_MatchesApprovedF1Values()
        {
            Assert.AreEqual(UiStyle.Hex(0x8FDCE6), UiStyle.Pale);
            Assert.AreEqual(UiStyle.Hex(0xE89D3C), UiStyle.Amber);
            Assert.AreEqual(UiStyle.Hex(0x0A0D12), UiStyle.Outline);
            Assert.AreEqual(UiStyle.Hex(0xD44856), UiStyle.Danger);
            // 旧名は新しい色の別名（琥珀＝Amber、祓われた＝Pale）
            Assert.AreEqual(UiStyle.Amber, UiStyle.Ember);
            Assert.AreEqual(UiStyle.Pale, UiStyle.Purified);
        }

        [Test]
        public void PhaseShiftNotice_DiffersByApostleAndBoss()
        {
            string varga = GameFlowPresenter.PhaseShiftNotice("使徒ヴァルガ", false);
            string shiranui = GameFlowPresenter.PhaseShiftNotice("使徒シラヌイ", false);
            string vulcan = GameFlowPresenter.PhaseShiftNotice("灰炉の使徒、ヴルカン", false);
            string orthros = GameFlowPresenter.PhaseShiftNotice("炉獣の聖骸、オルトロス", false); // 第 6 章 1 戦目は Final = false
            string archeus = GameFlowPresenter.PhaseShiftNotice("永遠の鋳造者、アルケウス", true);

            Assert.AreNotEqual(varga, shiranui, "大剣のヴァルガと居合のシラヌイで別文言");
            Assert.AreNotEqual(varga, vulcan, "ヴァルガとヴルカンで別文言");
            StringAssert.Contains("居合", shiranui);
            StringAssert.Contains("炉心", vulcan);
            StringAssert.Contains("オルトロス", orthros, "Final=false のオルトロスでも使徒ではなくオルトロス専用文言");
            StringAssert.Contains("古竜", GameFlowPresenter.PhaseShiftNotice("空墜ちの古竜、ウラノス", true), "第 1 章アルケイオン専用文言");
            Assert.AreNotEqual(orthros, archeus, "オルトロスとアルケウスで別文言");
        }

        [Test]
        public void NoticeSubtitles_OnlyForMainNotices()
        {
            string Sub(string t) { NoticeSubtitles.Split(t, out var h, out var d); return NoticeSubtitles.For(h, d); }
            Assert.AreEqual("SANCTUARY RECLAIMED", Sub("西の拠点を制圧した"));
            Assert.AreEqual("ALL SANCTUARIES RECLAIMED", Sub("北の拠点を制圧した\n全拠点制圧、門が開いた"));
            Assert.AreEqual("COMMANDER APPEARS", Sub("市場に拠点兵長が現れた"));
            Assert.AreEqual("COMMANDER APPEARS", Sub("遺兵の鉄衛が現れた"));
            Assert.AreEqual("COMMANDER APPEARS", Sub("市場に拠点兵長が現れた"));
            Assert.AreEqual("COMMANDER APPEARS", Sub("機械兵の隊長が現れた"));
            Assert.AreEqual("APOSTLE FELLED", Sub("「使徒ヴァルガ」を葬った\n拠点の守りが崩れた"));
            Assert.AreEqual("APOSTLE FELLED", Sub("「ヴァルガ」を討ち取った\n拠点の守りが崩れた"));
            Assert.AreEqual("TREASURE OBTAINED", Sub("「命の欠片」を手に入れた\n最大 HP +15%"));
            Assert.AreEqual("BONFIRE LIT", Sub("灯火台に光が灯った"));
            Assert.AreEqual("GATE OPENED", Sub("門が開いた\n雷を呼べば仕掛けが動く"));
            Assert.AreEqual("MECHANISM AWAKENED", Sub("昇降機が動くようになった"));
            Assert.AreEqual("SQUAD CLEARED", Sub("部隊を退けた"));
            Assert.AreEqual("LEVEL UP", NoticeSubtitles.For("レベルアップ", ""));
            // 副題のない知らせ
            Assert.AreEqual("", Sub("力尽きた"));
            Assert.AreEqual("", Sub("待ち伏せだ"));
            Assert.AreEqual("", Sub("休息した\n祝福の選び直し +1"));
            Assert.AreEqual("", Sub("深みには入れない"));
        }

        [Test]
        public void NoticeSubtitles_Split_AndTrack()
        {
            NoticeSubtitles.Split("見出し\n説明の文", out var h, out var d);
            Assert.AreEqual("見出し", h);
            Assert.AreEqual("説明の文", d);
            NoticeSubtitles.Split("見出し ─ 説明", out h, out d);
            Assert.AreEqual("見出し", h);
            Assert.AreEqual("説明", d);
            NoticeSubtitles.Split("だけ", out h, out d);
            Assert.AreEqual("", d);
            Assert.AreEqual("A B   C D", NoticeSubtitles.Track("AB CD"));
        }

        [Test]
        public void FontForLabel_LatinGoesToCinzel_SymbolsFallBack()
        {
            var cinzel = UiStyle.Cinzel;
            if (cinzel == null) Assert.Ignore("Cinzel が無い環境");
            Assert.AreSame(cinzel, UiStyle.FontForLabel("R1"));
            Assert.AreSame(cinzel, UiStyle.FontForLabel("OPTIONS"));
            Assert.AreNotSame(cinzel, UiStyle.FontForLabel("左クリック"));
        }

        [Test]
        public void FormatNotice_NewlineBecomesSmallSecondLine_NoDash()
        {
            string s = GameFlowView.FormatNotice("潮が引いた\n澱の柱が姿を現した");
            StringAssert.StartsWith("潮が引いた\n<size=", s);
            StringAssert.DoesNotContain("─", s);
        }

        [Test]
        public void Spread_InsertsHairSpaces_NotInTagsOrNewlines()
        {
            string s = GameFlowView.Spread("ab\n<size=26>c</size>");
            StringAssert.Contains("a b\n", s);
            StringAssert.Contains("<size=26>", s);
        }
    }
}

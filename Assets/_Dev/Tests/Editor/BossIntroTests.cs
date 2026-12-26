using NUnit.Framework;
using TinkerTinker.Boss;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// ソウル系ボス登場ムービーの純粋レシピ（<see cref="BossIntroProfile"/>）の単体テスト。
    /// </summary>
    public class BossIntroTests
    {
        [Test]
        public void ShouldPlayForFinalBossesAndOrthrusOnly()
        {
            Assert.IsTrue(BossIntroProfile.ShouldPlay("永遠の鋳造者、アルケウス", isFinalBoss: true));
            Assert.IsTrue(BossIntroProfile.ShouldPlay("炉獣の聖骸、オルトロス", isFinalBoss: false));
            Assert.IsTrue(BossIntroProfile.ShouldPlay("蒼白の竜", isFinalBoss: true));
            Assert.IsFalse(BossIntroProfile.ShouldPlay("灰炉の使徒、ヴルカン", isFinalBoss: false), "道中の中ボスはテンポ維持のためムービー無し");
        }

        [TestCase("永遠の鋳造者、アルケウス")]
        [TestCase("炉獣の聖骸、オルトロス")]
        [TestCase("蒼白の竜")]
        [TestCase("潮鉄の巨蟹")]
        [TestCase("嵐牙の番人テュポーン")]
        public void EveryBossHasThreeSoulslikeCutsWithSubtitleAndOverShoulderFinale(string bossName)
        {
            var (shots, fallback) = BossIntroProfile.Build(bossName);
            Assert.AreEqual(3, shots.Length);
            Assert.IsFalse(string.IsNullOrEmpty(fallback));

            float total = 0f;
            for (int i = 0; i < shots.Length; i++)
            {
                Assert.Greater(shots[i].Seconds, 1.0f);
                Assert.GreaterOrEqual(shots[i].Fov, 25f);
                Assert.LessOrEqual(shots[i].Fov, 55f);
                total += shots[i].Seconds;
            }
            Assert.IsTrue(shots[1].ShowSubtitle, "2 カット目で静かな名乗りセリフを表示");
            Assert.IsTrue(shots[2].OverShoulder, "3 カット目は灯守の肩越し対峙構図");
            Assert.GreaterOrEqual(total, 5.0f);
            Assert.LessOrEqual(total, 7.0f);
        }
    }
}

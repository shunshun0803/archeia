using NUnit.Framework;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>
    /// 回避の移動距離倍率（PlayerEvadeSettings.DistanceScale）の単体テスト。
    /// 回避中だけルートモーションの水平変位に倍率が掛かり、攻撃中などは等倍のままであることを確かめる。
    /// </summary>
    public class PlayerEvadeDistanceTests
    {
        const float Dt = 0.1f;

        PlayerModel _model;
        PlayerEvadeSettings _ev;

        [SetUp]
        public void SetUp()
        {
            _model = new PlayerModel();
            _ev = PlayerEvadeSettings.Default;
        }

        [TearDown]
        public void TearDown() => _model.Dispose();

        Vector3 Tick(bool evade = false, bool attack = false, Vector3 root = default)
        {
            return _model.Tick(
                moveDirWorld: Vector3.zero,
                inputMagnitude01: 0f,
                sprintTogglePressed: false,
                attackPressed: attack,
                attackNormalizedTime: -1f,
                evadePressed: evade,
                evadeNormalizedTime: -1f,
                characterForward: Vector3.forward,
                skillPressedIndex: 0,
                skillNormalizedTime: -1f,
                guardHeld: false,
                rootMotionDelta: root,
                grounded: true,
                s: PlayerMoveSettings.Default,
                atk: PlayerAttackSettings.Default,
                ev: _ev,
                g: PlayerGuardSettings.Default,
                sk: PlayerSkillSettings.Default,
                deltaTime: Dt);
        }

        static float Planar(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        [Test]
        public void DefaultEvadeTravelsAboutWarriorDistance()
        {
            // 元の QuickShift（試遊 4 で戻した）。クリップが動く量は Play 実測（倍率 2.5 の時の 前 4.44／後ろ 5.42／左 5.86／右 4.45m）から逆算した
            // 前 1.78／後ろ 2.17／左 2.34／右 1.78 m/倍。既定の倍率と方向の補正で 4 方向とも 3.7〜4.1m（約 3.9m）に収まること。
            float[] unit = { 1.78f, 2.17f, 2.34f, 1.78f };
            for (int dir = 1; dir <= 4; dir++)
            {
                float travel = unit[dir - 1] * PlayerEvadeSettings.Default.DistanceScale * PlayerModel.BlinkDirectionBalance(dir);
                Assert.That(travel, Is.InRange(3.7f, 4.1f), "方向 " + dir);
            }
        }

        [Test]
        public void EvadeScalesRootMotion()
        {
            _ev.DistanceScale = 1.5f;
            Vector3 motion = Tick(evade: true, root: new Vector3(0f, 0f, 0.2f));
            Assert.AreEqual(0.3f, Planar(motion), 1e-4f, "0.2m のルート変位 × 1.5 = 0.3m");
        }

        [Test]
        public void AttackUsesItsOwnScale()
        {
            // 回避の距離倍率は攻撃には効かない。攻撃は PlayerAttackSettings.RootMotionScale（通常コンボの踏み込みを縮める）。
            _ev.DistanceScale = 1.5f;
            Vector3 motion = Tick(attack: true, root: new Vector3(0f, 0f, 0.2f));
            Assert.AreEqual(0.2f * PlayerAttackSettings.Default.RootMotionScale, Planar(motion), 1e-4f);
        }

        [Test]
        public void ZeroScaleFallsBackToOne()
        {
            // 既存シーンに後付けした設定が 0 のまま読み込まれても、回避で動けなくならない保険。
            _ev.DistanceScale = 0f;
            Vector3 motion = Tick(evade: true, root: new Vector3(0f, 0f, 0.2f));
            Assert.AreEqual(0.2f, Planar(motion), 1e-4f);
        }
    }
}

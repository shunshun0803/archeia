using UnityEngine;

namespace TinkerTinker.LockOn
{
    /// <summary>
    /// 場所の広さでカメラの距離を変える（2026-10-28、TASKS.md B）。狭い通路・屋内では寄り、開けた広場では少し引く。
    ///
    /// 【測り方】0.3 秒おきに、プレイヤーの腰の高さ（1.2m）から水平 8 方向へ SpaceProbe(14m) の光線を飛ばし（地形・建物）、
    ///   当たるまでの距離の平均＝周りの開け具合。真上へも光線を飛ばし、天井が低い（屋内・回廊の下）ほど寄せる。
    ///   開け具合 4m 以下＝最も狭い（-25%）、12m 以上＝広い（+10%）、その間はなめらかに。天井 6m 以下ならさらに最大 -15%。
    /// 【反映】普段のカメラの軌道は敵の数で引く割合（_combatZoom）と掛け合わせる（UpdateCombatZoom）。ロックオン中は距離に掛ける。
    ///   1.5 秒ほどかけてなめらかに変える（通路の柱の脇を通るたびに出入りしないように）。ゲームの時間で動かす。
    /// </summary>
    public sealed partial class LockOnView
    {
        const float SpaceProbe = 14f;
        const float SpaceProbeInterval = 0.3f;
        const float NarrowOpenness = 4f, WideOpenness = 12f;
        const float NarrowScale = -0.25f, WideScale = 0.1f, LowCeilingScale = -0.15f, LowCeiling = 6f;

        float _spaceTimer;
        float _spaceWant;    // 測った値から決めた割合（-0.4..0.1）
        float _spaceZoom;    // 今の割合（なめらかに追う）

        /// <summary>広さで決めたカメラの距離の倍率（1＝変えない）。</summary>
        float SpaceScale => 1f + _spaceZoom;

        void UpdateSpace(float dt)
        {
            if (_player == null) return;
            _spaceTimer -= dt;
            if (_spaceTimer <= 0f)
            {
                _spaceTimer = SpaceProbeInterval;
                _spaceWant = MeasureSpace();
            }
            _spaceZoom = Mathf.Lerp(_spaceZoom, _spaceWant,
                 1f - Mathf.Exp(-1.5f * dt));
        }

        float MeasureSpace()
        {
            int mask = LayerMask.GetMask("Default", "Environment");
            Vector3 origin = _player.position + Vector3.up * 1.2f;
            float sum = 0f;
            for (int i = 0; i < 8; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                // 地形はなだらかな坂（法線が上向き）に当たっても壁と数えない（丘の斜面で「狭い」と誤判定しない）。崖・建物だけ壁。
                bool wall = Physics.Raycast(origin, dir, out var hit, SpaceProbe, mask, QueryTriggerInteraction.Ignore)
                            && !(hit.collider is TerrainCollider && hit.normal.y > 0.6f);
                sum += wall ? hit.distance : SpaceProbe;
            }
            float open = sum / 8f;
            float k = Mathf.InverseLerp(NarrowOpenness, WideOpenness, open);
            float scale = Mathf.Lerp(NarrowScale, WideScale, Mathf.SmoothStep(0f, 1f, k));
            // 天井：低いほどさらに寄せる（屋根の下でカメラが屋根にめり込む・屋根越しに見下ろすのを避ける）。
            if (Physics.Raycast(origin, Vector3.up, out var up, LowCeiling, mask, QueryTriggerInteraction.Ignore))
                scale += LowCeilingScale * (1f - Mathf.Clamp01(up.distance / LowCeiling));
            return scale;
        }
    }
}

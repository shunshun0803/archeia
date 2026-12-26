using TinkerTinker.CombatVfx;
using UnityEngine;

namespace TinkerTinker.Boss
{
    /// <summary>
    /// ボスの各部品が同じ台本とプールを使う。複数の当たり区間や潮柱が重なっても発生数を制限する。
    ///
    /// 【自作の部品】（2026-12-06）台本の手の Kind が Prefab 以外なら、シーンの共通部品（ImpactLayersEmitter・GroundMarkEmitter）で出す。
    /// 部品は BossView が渡す（Inspector の配線。無ければ自作の手は黙って飛ばす＝判定には影響しない）。
    /// </summary>
    [RequireComponent(typeof(PrefabFxPool))]
    public sealed class BossPackFx : MonoBehaviour
    {
        const int MaxPerFrame = 6;
        const int MaxPlaying = 24;
        PrefabFxPool _pool;
        BossFxSequence _sequence;
        ImpactLayersEmitter _layers;
        GroundMarkEmitter _marks;
        int _frame = -1;
        int _spawned;

        public bool Ready => _sequence != null;

        public void Configure(string displayName, ImpactLayersEmitter layers = null, GroundMarkEmitter marks = null)
        {
            string name = displayName ?? "";
            // アルケイオンは以前「Guardian」（名前が合わない時の共通の台本）を使っていた。2026-12-06 に専用の台本へ分けた
            // （Guardian は名前が合わない時の受け皿なので、ここで書き換えると巻き込む）。
            string key = name.Contains("ヴァルガ") ? "Varga" :
                name.Contains("ウラノス") || name.Contains("アルケイオン") ? "Arcaion" :
                name.Contains("グラウコス") ? "Glaukos" :
                name.Contains("ネブラ") ? "Nebula" :
                name.Contains("シラヌイ") ? "Shiranui" :
                name.Contains("テュポーン") ? "Typhon" :
                // 2026-12-07：残りの 7 体も専用の台本へ分けた。それまでは全員 Guardian（赤橙）で、
                // 海のカニや沼のカエルでも同じ色の火花が出ていた。色は各ボスの弾の色（BossProjectileLauncher._orbColor）に合わせてある。
                name.Contains("カルキノス") ? "Karkinos" :
                name.Contains("バトラクス") ? "Batrachus" :
                name.Contains("ナーガラジャ") ? "Nagaraja" :
                name.Contains("テンペスタ") ? "Tempesta" :
                name.Contains("ヴルカン") ? "Vulkan" :
                name.Contains("オルトロス") ? "Orthros" :
                name.Contains("アルケウス") ? "Archeus" : "Guardian";
            _sequence = Resources.Load<BossFxSequence>("BossFx/" + key);
            // 専用の台本が無い（消された・名前が新しい）時は共通の台本へ戻す。
            if (_sequence == null) _sequence = Resources.Load<BossFxSequence>("BossFx/Guardian");
            _pool = GetComponent<PrefabFxPool>();
            _layers = layers;
            _marks = marks;
        }

        /// <summary>台本にその合図の手が 1 つでもあるか。無い合図はボス側の自作の見た目（ブレスの筒など）をそのまま見せる。</summary>
        public bool Has(BossFxEvent cue)
        {
            if (_sequence == null) return false;
            foreach (var step in _sequence.Steps)
                if (step.Event == cue && (step.Kind != BossFxStepKind.Prefab || step.Prefab != null)) return true;
            return false;
        }

        /// <summary>素材があれば旧演出を置き換える。予算で省略した場合も旧演出へ戻さない。</summary>
        public bool Play(BossFxEvent cue, Vector3 position, Quaternion rotation, float scale = 1f)
        {
            if (_sequence == null) return false;
            if (_frame != Time.frameCount)
            {
                _frame = Time.frameCount;
                _spawned = 0;
            }

            // 聖骸・ボスの「ドカン！」という迫力を出すため、爆発・衝撃波・咆哮系のプレハブ倍率を底上げする（当たり判定は変えない）。
            float prefabBoost = cue switch
            {
                BossFxEvent.GroundImpact => 1.75f,
                BossFxEvent.ShotImpact => 1.55f,
                BossFxEvent.Geyser => 1.65f,
                BossFxEvent.BreathImpact => 1.55f,
                BossFxEvent.Roar => 1.5f,
                BossFxEvent.PhaseShift => 1.6f,
                _ => 1f,
            };
            float layerBoost = cue switch
            {
                BossFxEvent.GroundImpact => 1.35f,
                BossFxEvent.ShotImpact => 1.25f,
                BossFxEvent.Geyser => 1.3f,
                BossFxEvent.Roar => 1.35f,
                BossFxEvent.PhaseShift => 1.45f,
                _ => 1f,
            };

            bool handled = false;
            bool hasRing = false;
            bool hasDistortion = false;
            bool hasSparks = false;
            // 各聖骸の固有色（CrackGlow）を優先し、GroundCrack 用の真っ白（1,1,1,1）を誤って拾って白飛びするのを防ぐ。
            Color accent = _sequence.CrackGlow.a > 0.01f ? _sequence.CrackGlow : new Color(1f, 0.55f, 0.25f, 1f);
            foreach (var step in _sequence.Steps)
            {
                if (step.Event != cue) continue;
                if (step.Kind == BossFxStepKind.Prefab)
                {
                    if (step.Prefab == null) continue;
                    handled = true;
                    if (_spawned >= MaxPerFrame || _pool.ActiveCount >= MaxPlaying) continue;
                    _pool.SpawnCustom(step.Prefab, step.Tint, position + rotation * (step.Offset * scale),
                        rotation * Quaternion.Euler(step.Euler), step.Scale * scale * prefabBoost);
                    _spawned++;
                }
                else
                {
                    // 自作の部品（ImpactLayers / GroundMarks）が未配線なら再生できないため handled にしない（フォールバック演出を殺さない）。
                    bool ok = step.Kind == BossFxStepKind.GroundCrack ? _marks != null : _layers != null;
                    if (!ok) continue;
                    handled = true;
                    if (step.Kind == BossFxStepKind.GroundRing) hasRing = true;
                    else if (step.Kind == BossFxStepKind.Distortion) hasDistortion = true;
                    else if (step.Kind == BossFxStepKind.Sparks) hasSparks = true;
                    PlayLayer(step, position + rotation * (step.Offset * scale), rotation, scale, layerBoost);
                }
            }

            // 台本にリング・歪み・火花が未設定のイベント（Roar / PhaseShift / Geyser 等）だけ、固有色で 1 回ずつ補完して二重描画・白飛びを防ぐ。
            if (_layers != null && (cue == BossFxEvent.GroundImpact || cue == BossFxEvent.ShotImpact || cue == BossFxEvent.Geyser
                                    || cue == BossFxEvent.PhaseShift || cue == BossFxEvent.Roar))
            {
                float ringRadius = Mathf.Max(2.5f, scale);
                if (!hasRing) _layers.GroundRing(position, ringRadius, accent, 8f);
                if (!hasDistortion) _layers.Distortion(position + Vector3.up * 0.5f, ringRadius * 0.9f, 0.04f);
                if (!hasSparks) _layers.Sparks(position + Vector3.up * 0.3f, Vector3.up, 18, accent, 10f);
            }
            return handled;
        }

        void PlayLayer(in BossFxSequence.Step s, Vector3 pos, Quaternion rotation, float scale, float layerBoost)
        {
            float k = s.Scale > 0f ? s.Scale : 1f;
            switch (s.Kind)
            {
                case BossFxStepKind.GroundCrack:
                    // 台本にひびの色があればボスの色に染める（無ければ溶岩の赤橙）。
                    Color crack = _sequence.CrackGlow;
                    _marks?.Play(pos, k * scale, GroundMarkStyle.Boss, s.Amount, crack.a > 0f ? crack : (Color?)null);
                    break;
                case BossFxStepKind.Distortion:
                    _layers?.Distortion(pos + Vector3.up * 0.4f, k * scale * layerBoost, s.Amount > 0f ? s.Amount : 0.03f);
                    break;
                case BossFxStepKind.GroundRing:
                    // リングの見た目は当たり半径 scale を超えすぎないよう控えめにブーストし、見た目と当たり判定を揃える。
                    _layers?.GroundRing(pos, Mathf.Min(k * scale * 1.15f, Mathf.Max(2.5f, scale * 1.05f)), s.Tint, s.Amount > 0f ? s.Amount : 6f);
                    break;
                case BossFxStepKind.Smoke:
                    _layers?.Smoke(pos, Mathf.RoundToInt(s.Amount * layerBoost), k * 1.2f, s.Tint, 0.4f);
                    break;
                case BossFxStepKind.Sparks:
                    _layers?.Sparks(pos, rotation * Vector3.forward + Vector3.up * 0.5f, Mathf.RoundToInt(s.Amount * layerBoost), s.Tint, 9.5f);
                    break;
                case BossFxStepKind.Embers:
                    _layers?.Embers(pos, Mathf.RoundToInt(s.Amount * layerBoost), s.Tint, k * 1.25f, 1.4f);
                    break;
            }
        }
    }
}

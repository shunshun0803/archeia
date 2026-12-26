using System;
using UnityEngine;

namespace TinkerTinker.CombatFx
{
    /// <summary>
    /// 戦闘スクリーンFX の演出チューニング値。
    /// <see cref="CombatFxConfig"/> に [SerializeField] で持たせ、Inspector から調整する
    /// （PlayerController の PlayerMoveSettings 等と同じ「ロジックと数値を分離」する流儀）。
    ///
    /// 【Step 3】まずはスキル発動バーストのパラメータのみ。
    /// Step 5 で攻撃段の脈動・回避の色収差などのフィールドを追加していく。
    /// </summary>
    [Serializable]
    public struct CombatFxSettings
    {
        [Header("スキル発動バースト")]
        [Tooltip("バーストの長さ(秒)。この時間で強度が 1→0 に減衰する。短いほどパンチが鋭い")]
        public float SkillBurstDuration;

        [Range(0f, 1f)]
        [Tooltip("バースト時の放射ブラー最大強度")]
        public float SkillRadialBlur;

        [Range(0f, 1f)]
        [Tooltip("バースト時の色収差最大強度")]
        public float SkillChroma;

        [Range(0f, 1f)]
        [Tooltip("バースト時のフラッシュ最大強度")]
        public float SkillFlash;

        [ColorUsage(showAlpha: false, hdr: true)]
        [Tooltip("バーストのフラッシュ色（HDR）。Bloom と併用で発光する")]
        public Color SkillFlashColor;

        [Range(0f, 1f)]
        [Tooltip("バースト時のビネット脈動最大強度")]
        public float SkillVignette;

        [Header("スキル発動ヒットストップ（フリーズフレーム）")]
        [Tooltip("時間を止める長さ(実秒)。0 で無効。0.05〜0.12 くらいが“効かせ”の目安")]
        public float SkillHitStopDuration;

        [Range(0f, 1f)]
        [Tooltip("フリーズ中の timeScale。0 に近いほど強い静止（完全 0 は避ける）")]
        public float SkillHitStopScale;

        [Range(0f, 1f)]
        [Tooltip("フリーズ中の彩度ダウン最大強度。時間が止まった脱色感を出す")]
        public float SkillDesaturate;

        [Header("攻撃段の脈動（振りの衝撃。後でヒット判定に置換予定）")]
        [Tooltip("攻撃脈動の長さ(秒)。スキルより短く軽く")]
        public float AttackPulseDuration;

        [Range(0f, 1f)]
        [Tooltip("攻撃時の放射ブラー最大強度（軽め）")]
        public float AttackRadialBlur;

        [Range(0f, 1f)]
        [Tooltip("攻撃時の色収差最大強度（軽め）")]
        public float AttackChroma;

        [Range(0f, 1f)]
        [Tooltip("攻撃時のビネット脈動最大強度（軽め）")]
        public float AttackVignette;

        [Tooltip("攻撃のマイクロヒットストップ長(秒)。0 で無効。打撃の“重み”用にごく短く")]
        public float AttackHitStopDuration;

        [Range(0f, 1f)]
        [Tooltip("攻撃ヒットストップ中の timeScale")]
        public float AttackHitStopScale;

        [Header("回避の演出（ダッシュ感）")]
        [Tooltip("回避演出の長さ(秒)")]
        public float EvadePulseDuration;

        [Range(0f, 1f)]
        [Tooltip("回避時の色収差最大強度")]
        public float EvadeChroma;

        [Range(0f, 1f)]
        [Tooltip("回避時のビネット脈動最大強度")]
        public float EvadeVignette;

        [Header("プレイヤー被弾（食らった衝撃）")]
        [Tooltip("被弾演出の長さ(秒)")]
        public float DamagedPulseDuration;

        [Range(0f, 1f)]
        [Tooltip("被弾時のフラッシュ強度（赤）")]
        public float DamagedFlash;

        [ColorUsage(showAlpha: false, hdr: true)]
        [Tooltip("被弾フラッシュの色。赤系で「痛い」を伝える")]
        public Color DamagedFlashColor;

        [Range(0f, 1f)]
        [Tooltip("被弾時の色収差")]
        public float DamagedChroma;

        [Range(0f, 1f)]
        [Tooltip("被弾時のビネット（縁を暗く締める）")]
        public float DamagedVignette;

        [Tooltip("被弾時のヒットストップ(秒)。食らった重さを出す")]
        public float DamagedHitStopDuration;

        [Header("ガード（盾で受けた衝撃）")]
        [Tooltip("ガード演出の長さ(秒)")]
        public float GuardPulseDuration;

        [Range(0f, 1f)]
        [Tooltip("ガード時のフラッシュ強度（白）")]
        public float GuardFlash;

        [Range(0f, 1f)]
        [Tooltip("ガード時の放射ブラー")]
        public float GuardRadialBlur;

        [Tooltip("ガード時のヒットストップ(秒)。受け止めた手応え")]
        public float GuardHitStopDuration;

        [Header("スプリントの集中線（走っている間ずっと出る持続演出）")]
        [Range(0f, 1f)]
        [Tooltip("スプリント中の集中線の強さ。0 で無効")]
        public float SprintSpeedLines;

        [ColorUsage(showAlpha: false, hdr: true)]
        [Tooltip("集中線の色（HDR）。白〜淡い寒色が定番")]
        public Color SprintSpeedLinesColor;

        [Tooltip("集中線が出る/消えるまでの秒数。0 だとパッと切り替わる")]
        public float SpeedLinesFadeSeconds;

        /// <summary>
        /// Inspector 未設定時の初期値。短く鋭いバースト＋一瞬のフリーズ＝発動の“ドン”という一撃感。
        /// </summary>
        public static CombatFxSettings Default => new CombatFxSettings
        {
            SkillBurstDuration = 0.25f,                      // 0.25 秒で減衰しきる
            SkillRadialBlur = 0.6f,                          // しっかりズーム流れ
            SkillChroma = 0.5f,                              // ほどよい色ずれ
            SkillFlash = 0.5f,                               // 軽い発光フラッシュ
            SkillFlashColor = new Color(0.6f, 0.85f, 1f, 1f),// やや寒色の発光（ZZZ 的なエネルギー感）
            SkillVignette = 0.4f,                            // 縁を軽く締める
            SkillHitStopDuration = 0.03f,                    // 無双のテンポを止めない軽い一瞬の重み
            SkillHitStopScale = 0.30f,
            SkillDesaturate = 0.5f,                          // フリーズ中だけ軽く脱色

            AttackPulseDuration = 0.15f,                     // 短く軽い振りの衝撃
            AttackRadialBlur = 0.25f,
            AttackChroma = 0.2f,
            AttackVignette = 0.15f,
            AttackHitStopDuration = 0.015f,                  // くどくならないごく短い打撃の重み
            AttackHitStopScale = 0.45f,

            EvadePulseDuration = 0.2f,                       // ダッシュの一吹き
            EvadeChroma = 0.35f,
            EvadeVignette = 0.3f,

            DamagedPulseDuration = 0.35f,                    // 攻撃ヒットより長めに残して「食らった」を強調
            DamagedFlash = 0.35f,
            DamagedFlashColor = new Color(1.2f, 0.15f, 0.1f, 1f),
            DamagedChroma = 0.4f,
            DamagedVignette = 0.5f,
            DamagedHitStopDuration = 0.06f,

            GuardPulseDuration = 0.18f,                      // 短く鋭い「ガキン」
            GuardFlash = 0.2f,
            GuardRadialBlur = 0.2f,
            GuardHitStopDuration = 0.05f,

            SprintSpeedLines = 0.35f,                        // 画面の縁にうっすら（主張しすぎない）
            SprintSpeedLinesColor = new Color(1f, 1f, 1f, 1f),
            SpeedLinesFadeSeconds = 0.25f,                   // 走り出しでスッと出て、止まるとスッと消える
        };

        // --- ImpactProfile ビルダー（イベント種別ごとの“演出レシピ”を組み立てる）---
        // 純粋関数なので EditMode テストでも検証できる。

        /// <summary>スキル発動の演出プロファイル（フラッシュ＋フリーズ＋脱色つきの大バースト）。</summary>
        public readonly ImpactProfile BuildSkillImpact() => new ImpactProfile
        {
            Duration = SkillBurstDuration,
            RadialBlur = SkillRadialBlur,
            Chroma = SkillChroma,
            Flash = SkillFlash,
            FlashColor = SkillFlashColor,
            Vignette = SkillVignette,
            Desaturate = SkillDesaturate,
            Center = new Vector2(0.5f, 0.5f),
            HitStopDuration = SkillHitStopDuration,
            HitStopScale = SkillHitStopScale,
        };

        /// <summary>攻撃の振りの演出プロファイル（フラッシュ無し・軽い脈動＋マイクロフリーズ）。</summary>
        public readonly ImpactProfile BuildAttackImpact() => new ImpactProfile
        {
            Duration = AttackPulseDuration,
            RadialBlur = AttackRadialBlur,
            Chroma = AttackChroma,
            Flash = 0f,
            FlashColor = Color.white,
            Vignette = AttackVignette,
            Desaturate = 0f,
            Center = new Vector2(0.5f, 0.5f),
            HitStopDuration = AttackHitStopDuration,
            HitStopScale = AttackHitStopScale,
        };

        /// <summary>プレイヤー被弾の演出プロファイル（赤フラッシュ＋色収差＋ビネット＋ヒットストップ）。</summary>
        public readonly ImpactProfile BuildPlayerDamagedImpact() => new ImpactProfile
        {
            Duration = DamagedPulseDuration,
            RadialBlur = 0f,
            Chroma = DamagedChroma,
            Flash = DamagedFlash,
            FlashColor = DamagedFlashColor,
            Vignette = DamagedVignette,
            Desaturate = 0f,
            Center = new Vector2(0.5f, 0.5f),
            HitStopDuration = DamagedHitStopDuration,
            HitStopScale = 0.1f,
        };

        /// <summary>ガード成功の演出プロファイル（白フラッシュ＋軽い放射ブラー＋短いヒットストップ）。</summary>
        public readonly ImpactProfile BuildGuardImpact() => new ImpactProfile
        {
            Duration = GuardPulseDuration,
            RadialBlur = GuardRadialBlur,
            Chroma = 0.1f,
            Flash = GuardFlash,
            FlashColor = Color.white,
            Vignette = 0f,
            Desaturate = 0f,
            Center = new Vector2(0.5f, 0.5f),
            HitStopDuration = GuardHitStopDuration,
            HitStopScale = 0.1f,
        };

        /// <summary>回避ダッシュの演出プロファイル（色収差＋ビネットのみ・フリーズ無し）。</summary>
        public readonly ImpactProfile BuildEvadeImpact() => new ImpactProfile
        {
            Duration = EvadePulseDuration,
            RadialBlur = 0f,
            Chroma = EvadeChroma,
            Flash = 0f,
            FlashColor = Color.white,
            Vignette = EvadeVignette,
            Desaturate = 0f,
            Center = new Vector2(0.5f, 0.5f),
            HitStopDuration = 0f,
            HitStopScale = 1f,
        };
    }
}

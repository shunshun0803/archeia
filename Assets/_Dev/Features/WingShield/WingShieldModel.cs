using System;
using UnityEngine;

namespace TinkerTinker.WingShield
{
    /// <summary>
    /// 熾火の翼盾の数値（Docs/Notes/WingShield.md「数値の表」）。Inspector で調整する。
    /// ガード・パリィの判定の数値（PlayerGuardSettings など）はここに置かない＝見た目だけの数値。
    /// </summary>
    [Serializable]
    public sealed class WingShieldSettings
    {
        [Tooltip("【畳んだ広がり】4 枚全体の広がり（度）")] public float FoldedSpreadDeg = 12f;
        [Tooltip("【開いた広がり】4 枚全体の広がり（度）。板の角度は ±半分（外）と ±BladeInnerRatio×半分（内）")] public float OpenSpreadDeg = 110f;
        [Tooltip("【開く時間】秒。パリィの受付 0.15 秒より短くする（受付の間に必ず開き切って見える）")] public float OpenSeconds = 0.08f;
        [Tooltip("【畳む時間】秒")] public float FoldSeconds = 0.20f;
        [Tooltip("【開く時の行き過ぎ】度。開き切った直後に足して戻す（ばね）")] public float OpenOvershootDeg = 8f;
        [Tooltip("行き過ぎが戻るまでの秒")] public float OvershootSeconds = 0.12f;
        [Tooltip("【構えの揺れ】度")] public float IdleSwayDeg = 2f;
        [Tooltip("構えの揺れの周期（秒）")] public float IdleSwayPeriod = 1.6f;
        [Tooltip("【膜の明るさ：構え】倍")] public float MembraneIdleIntensity = 1.0f;
        [Tooltip("【膜の明るさ：受け止め】倍")] public float MembraneBlockIntensity = 2.5f;
        [Tooltip("受け止めの明るさ・押されが戻るまでの秒")] public float BlockRecoverSeconds = 0.25f;
        [Tooltip("【受け止めで閉じかける角度】度（広がりから引く）")] public float BlockPushDeg = 15f;
        [Tooltip("【膜の明るさ：パリィ】倍")] public float MembraneParryIntensity = 4.0f;
        [Tooltip("【パリィで広がる角度】度（開いた広がりに足す）")] public float ParryExtraSpreadDeg = 15f;
        [Tooltip("パリィの閃きが最大になるまでの秒")] public float ParryPeakSeconds = 0.03f;
        [Tooltip("パリィの閃きが戻るまでの秒（最大から）")] public float ParryRecoverSeconds = 0.35f;
        [Tooltip("【開いた大きさ】倍。畳んだ板（外 0.32m・内 0.36m）を開くにつれてこの倍まで伸ばし、膜も同じ倍で広げる。" +
                 "腕甲は大きくしない＝普段は腕の装甲、ガードで大きな翼の盾に展開する（2026-12-09 ユーザー「展開時を大きく」）")]
        public float OpenScale = 1.6f;
        [Tooltip("【パリィで伸びる大きさ】倍（開いた大きさに足す）")] public float ParryExtraScale = 0.12f;
        [Tooltip("内側の板の角度＝外側の何倍か（仕様の -55／-18／18／55 → 18÷55）")] public float BladeInnerRatio = 18f / 55f;
    }

    /// <summary>
    /// 翼盾の「状態 → 板の角度・膜の明るさ」の計算（純粋な C#。EditMode でテストする）。
    ///
    /// 設計の意図：
    /// - 入力は「ガード中か」（毎フレーム）と「受け止めた」「弾いた」（その瞬間だけ）の 3 つ。出力は広がり（度）と膜の明るさ。
    ///   描き方（板の置き方・膜のメッシュ・シェーダー）は View が持つので、仮の板から Blender の形に替えてもこの計算は変わらない。
    /// - 開き具合 _openness（0＝畳む〜1＝開き切る）を、開く時は 1/OpenSeconds、畳む時は 1/FoldSeconds の速さで動かす。
    ///   等速に動かした値へ見た目のゆるみ（開く＝最初が速い EaseOut、畳む＝ゆっくり始まる）を掛けて広がりにする。
    /// - 行き過ぎ（ばね）は「開き切った瞬間」から OvershootSeconds の間、sin の山を 1 つ足す（0→8°→0）。
    /// - 受け止め・パリィは時間で減る山（タイマー）。パリィはガードが解けていても翼を開き切らせる（弾くモーション中にガードの
    ///   入力が離れても閃きが見えるように）。
    /// - 膜は開き具合の 2 乗で薄くする＝畳み始めると板より先に消える（仕様「先に消える」）。
    /// </summary>
    public sealed class WingShieldModel
    {
        public WingShieldSettings Settings { get; }

        float _openness;        // 0〜1、等速で動く開き具合
        bool _opening;          // 今は開く向きか（ゆるみの種類と行き過ぎの判定に使う）
        float _overshootTimer = -1f; // 開き切ってからの秒（-1＝行き過ぎ無し）
        float _blockTimer;      // 受け止めの残り秒
        float _parryTimer = -1f; // パリィからの経過秒（-1＝無し）
        float _time;            // 構えの揺れの位相

        public WingShieldModel() : this(new WingShieldSettings()) { }
        public WingShieldModel(WingShieldSettings settings) { Settings = settings ?? new WingShieldSettings(); }

        /// <summary>4 枚全体の広がり（度）。外側の板の角度は ±半分。</summary>
        public float SpreadDeg { get; private set; }
        /// <summary>膜の明るさ（倍）。0 なら膜を出さない。</summary>
        public float MembraneIntensity { get; private set; }
        /// <summary>膜の波打ち（0〜1）。受け止めの瞬間に 1、戻るにつれ 0。</summary>
        public float MembraneRipple { get; private set; }
        /// <summary>板と膜の大きさの倍率。畳んだ時 1、開き切って OpenScale、パリィの閃きで少し足す。</summary>
        public float BladeScale { get; private set; } = 1f;
        /// <summary>開き具合（0〜1、ゆるみ前）。</summary>
        public float Openness => _openness;

        /// <summary>受け止めた（PlayerBlocked）。</summary>
        public void NotifyBlocked() => _blockTimer = Settings.BlockRecoverSeconds;

        /// <summary>弾いた（PlayerParried）。</summary>
        public void NotifyParried() => _parryTimer = 0f;

        /// <summary>
        /// 1 フレーム進める。guarding＝ガードを構えているか。
        /// </summary>
        public void Tick(float dt, bool guarding)
        {
            var s = Settings;
            _time += dt;
            bool parryActive = _parryTimer >= 0f && _parryTimer < s.ParryPeakSeconds + s.ParryRecoverSeconds;
            bool wantOpen = guarding || parryActive;

            // 1) 開き具合を等速で動かす（開く・畳むで速さが違う）。
            float before = _openness;
            if (wantOpen)
            {
                _opening = true;
                _openness = Mathf.MoveTowards(_openness, 1f, dt / Mathf.Max(0.0001f, s.OpenSeconds));
                if (before < 1f && _openness >= 1f) _overshootTimer = 0f; // 開き切った瞬間から行き過ぎ
            }
            else
            {
                _opening = false;
                _openness = Mathf.MoveTowards(_openness, 0f, dt / Mathf.Max(0.0001f, s.FoldSeconds));
                _overshootTimer = -1f;
            }

            // 2) ゆるみ：開く＝EaseOut（最初に速く開いて、パッと見える）／畳む＝SmoothStep（ゆっくり始まり、ゆっくり収まる）。
            float eased = _opening ? 1f - (1f - _openness) * (1f - _openness) : _openness * _openness * (3f - 2f * _openness);
            float spread = Mathf.Lerp(s.FoldedSpreadDeg, s.OpenSpreadDeg, eased);

            // 3) 行き過ぎ（ばね）：0→OpenOvershootDeg→0 を sin の半周で。
            if (_overshootTimer >= 0f)
            {
                _overshootTimer += dt;
                float u = _overshootTimer / Mathf.Max(0.0001f, s.OvershootSeconds);
                if (u >= 1f) _overshootTimer = -1f;
                else spread += s.OpenOvershootDeg * Mathf.Sin(Mathf.PI * u);
            }

            // 4) 構えの揺れ：開き切っている間だけ（開き具合で重みを付ける）。
            spread += s.IdleSwayDeg * _openness * Mathf.Sin(2f * Mathf.PI * _time / Mathf.Max(0.01f, s.IdleSwayPeriod));

            // 5) 受け止め：押されて閉じかけ、明るくなって戻る（残り時間の割合で直線に戻す）。
            float block = 0f;
            if (_blockTimer > 0f)
            {
                _blockTimer = Mathf.Max(0f, _blockTimer - dt);
                block = _blockTimer / Mathf.Max(0.0001f, s.BlockRecoverSeconds);
            }
            spread -= s.BlockPushDeg * block;

            // 6) パリィ：ParryPeakSeconds で最大 → ParryRecoverSeconds で 0。広がりを足し、膜を閃かせる。
            float parry = 0f;
            if (_parryTimer >= 0f)
            {
                _parryTimer += dt;
                if (_parryTimer < s.ParryPeakSeconds) parry = _parryTimer / s.ParryPeakSeconds;
                else if (_parryTimer < s.ParryPeakSeconds + s.ParryRecoverSeconds) parry = 1f - (_parryTimer - s.ParryPeakSeconds) / s.ParryRecoverSeconds;
                else _parryTimer = -1f;
            }
            spread += s.ParryExtraSpreadDeg * parry;

            SpreadDeg = Mathf.Max(0f, spread);
            // 大きさは開き具合のゆるみ（eased）に合わせて伸ばす＝角度と同じ速さで「開きながら大きくなる」。
            // 受け止めの押されでは縮めない（盾が小さくなると受け止めが弱く見える）。
            BladeScale = Mathf.Lerp(1f, s.OpenScale, eased) + s.ParryExtraScale * parry;

            // 7) 膜：構えの明るさに、受け止め・パリィの山を重ねる（強い方）。開き具合の 2 乗で薄く＝畳むと板より先に消える。
            float intensity = s.MembraneIdleIntensity;
            intensity = Mathf.Max(intensity, Mathf.Lerp(s.MembraneIdleIntensity, s.MembraneBlockIntensity, block));
            intensity = Mathf.Max(intensity, Mathf.Lerp(s.MembraneIdleIntensity, s.MembraneParryIntensity, parry));
            MembraneIntensity = intensity * _openness * _openness;
            MembraneRipple = block;
        }

        /// <summary>i 番目（0〜3、外左・内左・内右・外右）の板の角度（度）。</summary>
        public float BladeAngleDeg(int i)
        {
            float half = SpreadDeg * 0.5f;
            float inner = half * Settings.BladeInnerRatio;
            switch (i)
            {
                case 0: return -half;
                case 1: return -inner;
                case 2: return inner;
                default: return half;
            }
        }
    }
}

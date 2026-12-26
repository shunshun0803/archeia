using System;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>空中の行動（ジャンプ・空中攻撃・急降下斬り）。</summary>
    public enum PlayerAirAction
    {
        None,       // 地上
        Jump,       // 跳んでいる／落ちている（左スティックで少し向きを変えられる）
        Attack1,    // 空中攻撃 1 段目（斬り上げ）
        Attack2,    // 空中攻撃 2 段目（斬り下ろし）
        Attack3,    // 空中攻撃 3 段目（前へ突っ込む締め＝吹き飛ばし）
        Plunge,     // 急降下斬り（空中で △：一瞬溜めてから真下へ突っ込む）
        PlungeLand, // 急降下斬りの着地（地面に衝撃波。短い硬直）
        // 以下は強化「天空」で足した行動（番号を既存の後ろに足して、既存の並び・比較を壊さない）。
        Attack4,    // 空中攻撃 4 段目（強化「長い滞空」段階 2。2 段目と同じ斬り下ろしのクリップを使い回す）
        AirEvade,   // 空中回避（強化「空中回避」。水平のブリンク＋無敵、高度は保つ）
    }

    public static class PlayerAirActions
    {
        /// <summary>空中攻撃（1〜4 段）か。enum の並びに頼らず列挙する（Attack4 は後ろに足したため範囲比較できない）。</summary>
        public static bool IsAirAttack(PlayerAirAction a) =>
            a == PlayerAirAction.Attack1 || a == PlayerAirAction.Attack2 || a == PlayerAirAction.Attack3 || a == PlayerAirAction.Attack4;
    }

    /// <summary>
    /// ジャンプと空中攻撃の調整値（PlayerView の Inspector で調整）。
    ///
    /// 【無双のジャンプ攻撃と空中コンボ】
    ///  ・○(B) / C でジャンプ。空中で □ を押すと空中攻撃（最大 3 段）、△ で急降下斬り（着地で周りに衝撃波）。
    ///  ・空中攻撃の最中は重力を弱め、振るたびに少し浮く＝空中に留まって斬り続けられる（お手玉）。
    ///  ・派生攻撃 C2「昇竜斬」（□△）で雑魚を真上へ打ち上げたら、振り終わりに □ / ○ で空中へ追いかけられる。
    /// 空中攻撃のクリップ（Frank Sword2 の Air_Attack01〜03）の当たる進捗は剣先の速さを実測して決めた。
    /// </summary>
    [Serializable]
    public struct PlayerAirSettings
    {
        [Header("ジャンプ")]
        [Tooltip("ジャンプの高さ(m)。初速は v = √(2gh)（g は PlayerMoveSettings.Gravity）")]
        public float JumpHeight;
        [Tooltip("空中で左スティックで動ける速さ(m/s)。踏み切りの勢い（走っていればその速さ）がこれより速ければそちらを保つ")]
        public float AirControlSpeed;
        [Tooltip("空中での速さの変わりやすさ(m/s²)。大きいほど空中で向きを変えやすい")]
        public float AirAcceleration;
        [Tooltip("足場から落ちた時、この秒数だけ宙にいたら「落下中」（空中攻撃ができる）にする（坂の小さな浮きで誤作動しないように）")]
        public float FallGraceSeconds;

        [Header("空中攻撃")]
        [Tooltip("1 回の滞空で出せる空中攻撃の数")]
        public int MaxAirAttacks;
        [Tooltip("空中攻撃を振り始める時の上向きの速さ(m/s)。振るたびに少し浮く")]
        public float AttackHopSpeed;
        [Tooltip("空中攻撃の最中の重力の倍率（小さいほど空中に留まる）")]
        public float AttackGravityScale;
        [Tooltip("当たり区間（クリップ進捗）：斬り上げ／斬り下ろし／突っ込み")]
        public Vector2 HitWindow1, HitWindow2, HitWindow3;
        [Tooltip("先行入力で次の段へつなぐ進捗")]
        public float ChainPoint;
        [Tooltip("空中攻撃の終わり（この進捗で落下中に戻る）")]
        public float EndPoint;
        public float Damage1, Damage2, Damage3;
        [Tooltip("空中攻撃の再生倍率（Animator の AirAttackSpeed）")]
        public float AttackSpeed;

        [Header("急降下斬り")]
        [Tooltip("空中で △ を押してから突っ込むまでの溜め(秒)。一瞬止まって剣を振りかぶる")]
        public float PlungeHoverSeconds;
        [Tooltip("真下へ突っ込む速さ(m/s)")]
        public float PlungeSpeed;
        [Tooltip("着地の衝撃波の半径(m)とダメージ")]
        public float PlungeRadius;
        public float PlungeDamage;
        [Tooltip("着地の硬直が終わる進捗（着地クリップ）")]
        public float PlungeLandEndPoint;

        [Header("昇竜斬からの追いかけ")]
        [Tooltip("昇竜斬（C2）のこの進捗以降に □ / ○ を押すと、空中攻撃／ジャンプへ切り替える（打ち上げた後）")]
        public float LauncherCancelPoint;

        [Tooltip("安全弁：空中の行動がこの秒数を超えたら強制的に終える")]
        public float MaxAirSeconds;

        public static PlayerAirSettings Default => new PlayerAirSettings
        {
            JumpHeight = 1.8f,             // 無双らしい大きなジャンプ（初速 √(2×20×1.8) ≒ 8.5m/s、滞空 ≒ 0.85 秒）
            AirControlSpeed = 4.5f,
            AirAcceleration = 14f,
            FallGraceSeconds = 0.2f,
            MaxAirAttacks = 3,
            AttackHopSpeed = 1.8f,         // 振るたびに ≒ 1.8²/(2×20×0.35) ≒ 0.23m 浮く（2.5 ではコンボ中に 1.3m も昇り続けた）
            AttackGravityScale = 0.35f,
            // 【2026-11-16 試遊 4「ジャンプ攻撃がまだ変」】空中攻撃 3 段と急降下は Frank Sword2 の Air_Attack01〜03 へ戻した
            // （ARPG に空中攻撃が 1 種＋急降下しか無く、無理に 3 本を組むとモーションが不自然だった）。ジャンプ・滞空・着地は ARPG のまま。
            // 当たり区間は Frank の剣先の速さを実測した元の値：
            HitWindow1 = new Vector2(0.28f, 0.47f), // Air_Attack01 斬り上げ
            HitWindow2 = new Vector2(0.28f, 0.48f), // Air_Attack02 斬り下ろし（最速 57m/s）
            HitWindow3 = new Vector2(0.18f, 0.36f), // Air_Attack03 突っ込み（体が 1.2m 前へ）
            ChainPoint = 0.5f,
            EndPoint = 0.72f,
            Damage1 = 8f,
            Damage2 = 9f,
            Damage3 = 12f,
            AttackSpeed = 1.2f,
            PlungeHoverSeconds = 0.12f,
            PlungeSpeed = 22f,
            PlungeRadius = 3.5f,
            PlungeDamage = 20f,
            PlungeLandEndPoint = 0.85f,
            LauncherCancelPoint = 0.45f,   // 昇竜斬の 2 発目（0.40）を当てた直後
            MaxAirSeconds = 6f,
        };

        public readonly Vector2 GetHitWindow(int step) => step switch
        {
            1 => HitWindow1,
            2 => HitWindow2,
            3 => HitWindow3,
            4 => HitWindow2, // 4 段目（強化）は 2 段目と同じ斬り下ろしのクリップなので、同じ当たり区間（0.28〜0.48＝剣先の速さの実測）
            _ => new Vector2(2f, 2f),
        };

        public readonly float GetDamage(int step) => step switch
        {
            1 => Damage1,
            2 => Damage2,
            3 => Damage3,
            4 => Damage3 * 1.1f, // 4 段目（強化）は締めの 3 段目よりひと回り重い（吹き飛ばし）
            _ => 0f,
        };

        /// <summary>ジャンプの初速(m/s)。v = √(2gh)。</summary>
        public readonly float JumpVelocity(float gravity) => Mathf.Sqrt(2f * Mathf.Max(0.01f, gravity) * Mathf.Max(0f, JumpHeight));
    }
}

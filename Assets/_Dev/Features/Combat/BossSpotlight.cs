using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>ボス（最後のボス・中ボス）に画面の主役を渡す節目。</summary>
    public enum BossSpotlightKind
    {
        /// <summary>登場（降りてくる）：カメラをボスへ向け、名乗りまで離さない。</summary>
        Arrive,
        /// <summary>名乗り（咆哮・抜刀）：名前を大きく出し、少ししてからカメラを返す（ロックオンは残す）。</summary>
        Title,
        /// <summary>撃破：崩れ落ちるボスを数秒カメラで見届ける。</summary>
        Defeated,
        /// <summary>取りやめ（プレイヤーが倒れて戦いがやり直しになった）：カメラをすぐ返す。</summary>
        Cancel,
    }

    /// <summary>
    /// ボスの見せ場の合図（BossPresenter → CombatEventHub → ロックオン・知らせの表示）。
    ///
    /// 【なぜハブ経由か】ボスは PlayerControllerScope の子スコープにいて、ロックオン（LockOnModel）は親の Scoped なので
    /// 直接は注入できない（子で解決すると別のインスタンスになる）。Singleton のハブに流せば、親側の Presenter が受け取れる。
    /// Focus はロックオンの注視点（LockOnTarget の付いた Transform）。受け手が GetComponent で読む＝Combat は LockOn を知らない。
    /// </summary>
    public readonly struct BossSpotlight
    {
        public readonly BossSpotlightKind Kind;
        public readonly Transform Focus;
        public readonly string Name;
        /// <summary>名前の上に小さく出す肩書き（「平原を守る機械の将」など）。空なら出さない。</summary>
        public readonly string Epithet;
        public readonly bool Final;
        /// <summary>名乗りの台詞（名前の下に出す。空なら出さない）。</summary>
        public readonly string Line;

        public BossSpotlight(BossSpotlightKind kind, Transform focus, string name, string epithet, bool final, string line = "")
        {
            Kind = kind;
            Focus = focus;
            Name = name;
            Epithet = epithet;
            Final = final;
            Line = line;
        }
    }

    /// <summary>
    /// 見せ場の長さ（実時間の秒）。ロックオンのカメラの固定・上下の黒い帯・背景のぼかしがそろって出入りするよう、ここを唯一の表にする。
    /// 登場＝降りてくる間の上限（名乗りで付け直す）、名乗り＝名前が出てから戦闘へ戻るまで、撃破＝崩れ落ちるのを見届ける間。
    /// </summary>
    public static class BossSpotlightTiming
    {
        public const float Arrive = 8f, Title = 2.4f, Defeated = 3.2f;

        public static float Seconds(BossSpotlightKind kind) => kind switch
        {
            BossSpotlightKind.Arrive => Arrive,
            BossSpotlightKind.Title => Title,
            BossSpotlightKind.Defeated => Defeated,
            _ => 0f, // 取り消し
        };
    }
}

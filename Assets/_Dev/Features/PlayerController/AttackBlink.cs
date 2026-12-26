using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// 攻撃の自動ブリンク（2026-11-18「攻撃で敵へ自動で瞬間移動して近づく」）の調整値。
    /// なぜ構造体か：シーンに保存せず PlayerPresenter が既定値で持つ＝全章で同じ値になり、数値を変えるのはここだけ。
    /// </summary>
    public struct AttackBlinkSettings
    {
        /// <summary>この距離（水平・hurtbox の一番近い点まで）までの敵へはブリンクで詰める（m）。</summary>
        public float BlinkRange;
        /// <summary>この距離以内ならブリンクせず従来の短い吸い付き（スライド）にする（m）。</summary>
        public float MagnetRange;
        /// <summary>ロックオンしていない時、狙う敵を探す前方の半角（度）。</summary>
        public float Angle;
        /// <summary>ブリンクにかける実時間（秒）。回避の残像と合わせて瞬間移動に見える短さ。</summary>
        public float BlinkSeconds;
        /// <summary>スライドにかける秒数（AttackMagnet.PullSeconds と同じ）。</summary>
        public float SlideSeconds;
        /// <summary>敵の手前で止まる距離（m）。hurtbox の最寄りの点から。PlayerModel.AttackStopDistance と同じ＝寄せ切れば踏み込みが二重にならない。</summary>
        public float StopDistance;
        /// <summary>壁・段差の判定でプレイヤーのカプセルを前へ飛ばす時の余白（m）。</summary>
        public float WallMargin;

        public static AttackBlinkSettings Default => new AttackBlinkSettings
        {
            BlinkRange = 8f,
            MagnetRange = 2.5f,
            Angle = 70f,
            BlinkSeconds = 0.1f,
            SlideSeconds = AttackMagnet.PullSeconds,
            StopDistance = PlayerModel.AttackStopDistance,
            WallMargin = 0.05f,
        };
    }

    /// <summary>寄り方の種類。</summary>
    public enum AttackBlinkKind
    {
        /// <summary>向き直るだけ（もう十分近い・遠すぎる）。</summary>
        None,
        /// <summary>短い吸い付き（従来の寄り）。</summary>
        Slide,
        /// <summary>残像つきで一気に詰める。</summary>
        Blink,
    }

    /// <summary>1 回の攻撃開始時の判断結果。Index &lt; 0 なら敵なし（何もしない）。</summary>
    public readonly struct AttackBlinkDecision
    {
        public readonly int Index;
        public readonly AttackBlinkKind Kind;
        /// <summary>寄る距離（m）。止まる距離までの差。</summary>
        public readonly float Distance;
        /// <summary>寄る秒数。</summary>
        public readonly float Seconds;

        public AttackBlinkDecision(int index, AttackBlinkKind kind, float distance, float seconds)
        { Index = index; Kind = kind; Distance = distance; Seconds = seconds; }

        public static AttackBlinkDecision NoTarget => new AttackBlinkDecision(-1, AttackBlinkKind.None, 0f, 0f);
    }

    /// <summary>
    /// 自動ブリンクの「誰を狙い、どう寄るか」だけの純粋関数。物理（壁の判定）や View に依存しないので EditMode テストで確かめられる。
    /// 入力は水平（XZ）の相対位置（プレイヤー → 各敵の hurtbox の最寄りの点）。
    /// </summary>
    public static class AttackBlink
    {
        /// <summary>
        /// 狙う敵と寄り方を決める。
        /// ・ロックオン中（lockedIndex &gt;= 0）：その敵（角度は問わない。BlinkRange 以内なら）。
        /// ・それ以外：前方 Angle 度以内で AttackMagnet.Pick の点数が最良の敵（BlinkRange 以内）。
        /// ・距離が止まる距離以下なら寄らない（向き直るだけ）。MagnetRange 以内ならスライド、それより遠ければブリンク。
        /// ・空中（airborne）はブリンクせず、スライドの範囲だけ寄る（空中で長く横へ飛ばない）。
        /// </summary>
        public static AttackBlinkDecision Decide(Vector3 forward, IReadOnlyList<Vector3> offsets, int lockedIndex,
                                                 in AttackBlinkSettings s, bool airborne)
        {
            if (offsets == null || offsets.Count == 0) return AttackBlinkDecision.NoTarget;
            int i = -1;
            if (lockedIndex >= 0 && lockedIndex < offsets.Count)
            {
                Vector3 d0 = offsets[lockedIndex]; d0.y = 0f;
                if (d0.magnitude <= s.BlinkRange && d0.sqrMagnitude > 1e-6f) i = lockedIndex;
            }
            else
            {
                i = AttackMagnet.Pick(forward, offsets, s.BlinkRange, s.Angle);
            }
            if (i < 0) return AttackBlinkDecision.NoTarget;

            Vector3 d = offsets[i]; d.y = 0f;
            float dist = d.magnitude;
            float need = dist - s.StopDistance;
            if (need <= 0f) return new AttackBlinkDecision(i, AttackBlinkKind.None, 0f, 0f);
            if (dist <= s.MagnetRange) return new AttackBlinkDecision(i, AttackBlinkKind.Slide, need, s.SlideSeconds);
            if (airborne)
                return new AttackBlinkDecision(i, AttackBlinkKind.Slide, Mathf.Min(need, s.MagnetRange - s.StopDistance), s.SlideSeconds);
            return new AttackBlinkDecision(i, AttackBlinkKind.Blink, need, s.BlinkSeconds);
        }

        /// <summary>
        /// 壁で止める：寄りたい距離 want に対し、前方の障害物までの空き（clearance、無ければ +∞）から余白を引いた分まで。
        /// 負にはしない（壁に張り付いていれば 0）。
        /// </summary>
        public static float ClampToWall(float want, float clearance, float margin)
        {
            if (float.IsPositiveInfinity(clearance)) return want;
            return Mathf.Max(0f, Mathf.Min(want, clearance - margin));
        }
    }
}

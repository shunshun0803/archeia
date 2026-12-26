using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>
    /// プレイヤーの 1 振りの「薙ぎ払いの弧」の合図（振りの当たり区間が開いた瞬間に 1 回）。
    /// 見た目（CombatVfxDirector → SkillFxEmitter.PlaySwingArc）が、当たる範囲いっぱいの三日月の光を出す。
    ///
    /// 【なぜスキルの合図（SkillCue）と分けるか】SkillCue は音（AudioDirector のスキルの音）と画面の揺れも鳴らす。
    /// 振りのたびにそれが鳴るとうるさいので、見た目だけの合図にする。
    /// 【なぜ出すか】薙ぎ払いの範囲（半径 4.8m）は剣閃より広く、何も見えないと「離れた敵が勝手に倒れる」ように見える。
    /// 範囲いっぱいの光で「ここまで斬った」を見せる（無双の大きな斬撃）。
    /// </summary>
    public readonly struct SwingArc
    {
        /// <summary>振った人の足元。</summary>
        public readonly Vector3 Position;
        /// <summary>振る向き（水平・正規化）。</summary>
        public readonly Vector3 Direction;
        /// <summary>当たる範囲の半径(m)。</summary>
        public readonly float Radius;
        /// <summary>弧の傾き(度)。0＝水平の横薙ぎ、±で袈裟・逆袈裟、±90 近くで縦の斬り上げ／斬り下ろし。</summary>
        public readonly float Roll;
        /// <summary>振りの高さ(m)。空中攻撃は体の高さ。</summary>
        public readonly float Height;
        /// <summary>重い一振り（締め・強攻撃）か。光を大きく長めに。</summary>
        public readonly bool Heavy;

        public SwingArc(Vector3 position, Vector3 direction, float radius, float roll, float height, bool heavy)
        {
            Position = position;
            Direction = direction;
            Radius = radius;
            Roll = roll;
            Height = height;
            Heavy = heavy;
        }
    }
}

using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.Enemy
{
    /// <summary>
    /// 敵 View の抽象。Presenter はこれ越しに View を操作するので、テストではスタブに差し替えられる。
    /// Animator・Collider・Transform といった Unity 依存はすべて View 側に閉じ込める。
    /// </summary>
    public interface IEnemyView
    {
        /// <summary>Inspector で調整したチューニング値。</summary>
        EnemySettings Settings { get; }

        /// <summary>敵の位置（被弾の左右判定に使う）。</summary>
        Vector3 Position { get; }

        /// <summary>敵の前方向（被弾の左右判定に使う）。</summary>
        Vector3 Forward { get; }

        /// <summary>自分に付いている全 Hurtbox の被弾受け取り先を設定する。Presenter が Start で自分を渡す。</summary>
        void BindHittable(IHittable owner);

        /// <summary>被弾リアクションを再生する（1=Hit_L / 2=Hit_R）。ひるみ中の追撃でも毎回のけぞらせる。</summary>
        void PlayHitReaction(int hitDir);

        /// <summary>死亡状態を Animator に伝える（true で Die へ、false で起き上がり＝復活）。</summary>
        void SetDead(bool dead);

        /// <summary>現在 HP を表示する（今は Inspector の読み取り専用欄。将来 HP バー UI に差し替え）。</summary>
        void ShowHp(float hp, float maxHp);
    }
}

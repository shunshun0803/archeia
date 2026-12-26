using R3;
using UnityEngine;

namespace TinkerTinker.LifeFlame
{
    /// <summary>
    /// 種火（フィールドに落ちて拾える灯火）を置く・拾わせる口。命火の Presenter はこの口だけを知る。
    /// 【なぜ口を分けるか】種火の見た目と吸い寄せ（EmberField、Codex 担当）と、命火の組み込み（Claude）を並行で作るため。
    ///   本体ができるまでは NullEmberField（何もしない）で動く。
    /// </summary>
    public interface IEmberField
    {
        /// <summary>種火を置く（large＝大きな種火）。</summary>
        void Drop(Vector3 position, bool large);
        /// <summary>毎フレーム：吸い寄せ・寿命・拾った判定。</summary>
        void Tick(Vector3 playerPosition, float dt);
        /// <summary>拾った瞬間（true＝大きな種火）。</summary>
        Observable<bool> Picked { get; }
        /// <summary>全部消す（死んで再開・エリアの切り替え）。</summary>
        void Clear();
        /// <summary>吸い寄せる距離の倍率（祝福「火寄せ」。1＝【吸い寄せの距離】のまま）。</summary>
        float MagnetScale { get; set; }
    }

    /// <summary>種火の本体が無い時の代わり（何も置かない）。</summary>
    public sealed class NullEmberField : IEmberField
    {
        public void Drop(Vector3 position, bool large) { }
        public void Tick(Vector3 playerPosition, float dt) { }
        public Observable<bool> Picked => Observable.Empty<bool>();
        public void Clear() { }
        public float MagnetScale { get; set; } = 1f;
    }
}

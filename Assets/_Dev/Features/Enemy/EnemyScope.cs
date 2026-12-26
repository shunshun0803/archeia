using VContainer;
using VContainer.Unity;

namespace TinkerTinker.Enemy
{
    /// <summary>
    /// 敵 1 体ぶんの DI 設定。敵のルート GameObject に付ける。
    ///
    /// 【なぜ敵ごとにスコープを持つか】Model/Presenter は敵ごとに別インスタンスが必要（HP は個体ごと）。
    /// 敵 Prefab に EnemyScope を入れておけば、シーンに置いた数だけ独立した MVP が組み上がる。
    ///
    /// 【UnderTransform が必須な理由】RegisterComponentInHierarchy は既定だとシーン全体から探すため、
    /// 敵が 2 体以上いると全スコープが同じ（最初に見つかった）EnemyView を掴んでしまう。
    /// UnderTransform(transform) で「このスコープの子孫だけ」から探すよう限定する。
    /// </summary>
    public sealed class EnemyScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            // Presenter をエントリポイントとして登録（Start / Tick / Dispose を VContainer が呼ぶ）。
            builder.RegisterEntryPoint<EnemyPresenter>();

            // 個体ごとの状態。スコープ（＝この敵）の寿命と一緒に破棄される。
            builder.Register<EnemyModel>(Lifetime.Scoped);

            // 自分の子孫から EnemyView を探して IEnemyView として注入する。
            builder.RegisterComponentInHierarchy<EnemyView>()
                .UnderTransform(transform)
                .As<IEnemyView>();
        }
    }
}

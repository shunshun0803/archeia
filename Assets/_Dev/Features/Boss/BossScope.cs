using VContainer;
using VContainer.Unity;

namespace TinkerTinker.Boss
{
    /// <summary>
    /// ボス 1 体ぶんの DI 設定。ボスのルートに付ける。
    ///
    /// 【親スコープ】Inspector の Parent に PlayerControllerScope を指定する（子スコープにする）。
    /// こうすると親に登録済みの IPlayerView（プレイヤーの位置）と BossHudModel（HUD）を注入できる。
    /// VContainer は親スコープの構築を待ってから子を組み立てる。
    ///
    /// 【UnderTransform】BossView はこのスコープの子孫からだけ探す（シーン全体から探すと他の敵の View を掴みうる）。
    /// </summary>
    public sealed class BossScope : LifetimeScope
    {
        [UnityEngine.Tooltip("ボス部屋（霧の門）。未設定なら部屋なし＝近づくだけで戦闘開始（EngageDistance）")]
        [UnityEngine.SerializeField] BossArena _arena;

        [UnityEngine.Tooltip("第 5 章の最後のボス（サメ）の戦いの設定。あれば SharkPresenter（形態・嵐の居座り・避雷針の痺れ・甲板の沈み）を動かす")]
        [UnityEngine.SerializeField] TinkerTinker.Fortress.SharkConfig _shark;

        [UnityEngine.Tooltip("第 6 章の最終ボス（ヘルキャット）の 3 段階決戦の設定。あれば HellcatPresenter を動かす")]
        [UnityEngine.SerializeField] TinkerTinker.Volcano.HellcatConfig _hellcat;

        protected override void Configure(IContainerBuilder builder)
        {
            if (_shark != null)
            {
                builder.RegisterInstance(_shark);
                builder.RegisterEntryPoint<TinkerTinker.Fortress.SharkPresenter>();
            }
            if (_hellcat != null)
            {
                builder.RegisterInstance(_hellcat);
                builder.RegisterEntryPoint<TinkerTinker.Volcano.HellcatPresenter>();
            }

            // ボス部屋は任意。無ければ何もしない実装を渡す（Presenter は「部屋があるか」で分岐する）。
            if (_arena != null) builder.RegisterInstance<IBossArenaView>(_arena);
            else builder.RegisterInstance<IBossArenaView>(new NoBossArena());

            builder.RegisterEntryPoint<BossPresenter>();
            builder.Register<BossModel>(Lifetime.Scoped);
            builder.RegisterComponentInHierarchy<BossView>()
                .UnderTransform(transform)
                .As<IBossView>();
        }
    }
}

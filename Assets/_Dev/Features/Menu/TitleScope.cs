using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace TinkerTinker.Menu
{
    /// <summary>
    /// タイトル画面のスコープ（Title.unity の `TitleScope` に付ける）。ゲームのシーンの PlayerControllerScope とは別で、
    /// セーブ（ProgressModel）・設定（SettingsModel）・音（シーンの Audio＝SoundSystem）・タイトルの表示だけを持つ。
    /// </summary>
    public sealed class TitleScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            builder.Register<TinkerTinker.Travel.PlayerPrefsProgressStorage>(Lifetime.Singleton).As<TinkerTinker.Travel.IProgressStorage>();
            builder.Register<TinkerTinker.Travel.ProgressModel>(Lifetime.Singleton);
            builder.Register<PlayerPrefsSettingsStorage>(Lifetime.Singleton).As<ISettingsStorage>();
            builder.Register<SettingsModel>(Lifetime.Singleton);
            builder.RegisterComponentInHierarchy<TinkerTinker.Audio.SoundSystem>().As<TinkerTinker.Audio.ISoundPlayer>();
            builder.RegisterComponentInHierarchy<TitleView>().As<ITitleView>();
            builder.RegisterEntryPoint<TitlePresenter>();
        }
    }
}

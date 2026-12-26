using VContainer;
using VContainer.Unity;
using TinkerTinker.Combat;
using TinkerTinker.CombatFx;
using TinkerTinker.CombatHud;
using TinkerTinker.CombatVfx;
using TinkerTinker.LockOn;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// この Feature の DI 設定。シーン上の空 GameObject にアタッチして使う。
    /// LifetimeScope は MonoBehaviour なので、Inspector から子 GameObject の View を探せる。
    /// </summary>
    public sealed class PlayerControllerScope : LifetimeScope
    {
        [UnityEngine.Tooltip("第 5 章「嵐の海上要塞」の仕掛け（嵐・避雷針・電線・昇降機・大砲・呼び針）。入れたシーンでだけ動く（ほかの章は空のまま）")]
        [UnityEngine.SerializeField] TinkerTinker.Fortress.FortressConfig _fortress;

        [UnityEngine.Tooltip("第 6 章「溶岩の火山炉」の仕掛け（炉の鼓動の溶岩だまり・炉の火の祭壇・下への扉）。入れたシーンでだけ動く")]
        [UnityEngine.SerializeField] TinkerTinker.Volcano.VolcanoConfig _volcano;

        [UnityEngine.Tooltip("【武器の出し入れ】原神風（普段は素手、戦うと武器が現れる）。入れたシーンでだけ動く。空なら今まで通り（いつも武器を持つ）")]
        [UnityEngine.SerializeField] TinkerTinker.WeaponPresence.WeaponPresenceView _weaponPresence;

        [UnityEngine.Tooltip("【熾火の翼盾】ガードで開き、受け止めで波打ち、パリィで閃く左腕の盾の見た目。入れたシーンでだけ動く。空なら今まで通り")]
        [UnityEngine.SerializeField] TinkerTinker.WingShield.WingShieldView _wingShield;

        protected override void Configure(IContainerBuilder builder)
        {
            // 武器の出し入れ（灯守の検証用シーンだけ。Docs/Notes/WeaponPresence.md）。空のシーンでは何も登録しない＝今の主人公は変わらない。
            if (_weaponPresence != null)
            {
                builder.RegisterComponent(_weaponPresence).As<TinkerTinker.WeaponPresence.IWeaponPresenceView>();
                // コンストラクタが 2 つ（テスト用に数値を渡す版）あるので、使う方を明示して作る。
                builder.Register(_ => new TinkerTinker.WeaponPresence.WeaponPresenceModel(), Lifetime.Scoped);
                builder.RegisterEntryPoint<TinkerTinker.WeaponPresence.WeaponPresencePresenter>();
            }

            // 熾火の翼盾（灯守の検証用シーンだけ。Docs/Notes/WingShield.md）。見た目だけでガード・パリィの判定は変えない。
            if (_wingShield != null)
            {
                builder.RegisterComponent(_wingShield).As<TinkerTinker.WingShield.IWingShieldView>();
                var wingSettings = _wingShield.Settings; // 数値は View の Inspector で調整する（WingShieldSettings）
                builder.Register(_ => new TinkerTinker.WingShield.WingShieldModel(wingSettings), Lifetime.Scoped);
                builder.RegisterEntryPoint<TinkerTinker.WingShield.WingShieldPresenter>();
            }

            // 第 5 章の仕掛けの受け口。GameFlowPresenter・NavigationPresenter が全章で受け取る（中身を入れるのは第 5 章の FortressPresenter だけ）。
            builder.Register<TinkerTinker.Fortress.FortressInteractions>(Lifetime.Singleton);
            if (_fortress != null)
            {
                builder.RegisterComponent(_fortress);
                builder.RegisterEntryPoint<TinkerTinker.Fortress.FortressPresenter>();
            }
            if (_volcano != null)
            {
                builder.RegisterComponent(_volcano);
                builder.RegisterEntryPoint<TinkerTinker.Volcano.VolcanoPresenter>();
            }

            // Presenter をエントリポイントとして登録。
            // IStartable / ITickable / IDisposable を実装しているので、
            // VContainer が Start()・毎フレーム Tick()・破棄時 Dispose() を呼んでくれる。
            builder.RegisterEntryPoint<PlayerPresenter>();

            // 移動計算ロジック。Scene/Feature 単位の寿命。IDisposable も自動で破棄される。
            builder.Register<PlayerModel>(Lifetime.Scoped);

            // HP と生死。PlayerPresenter（被弾の受け口）が使う。行動（のけぞり）は PlayerModel、数値はこちらと役割を分ける。
            builder.Register<PlayerHealthModel>(Lifetime.Scoped);

            // 気力（スキルのコスト）と無双ゲージ。PlayerPresenter が増減し、HUD が表示する。
            builder.Register<PlayerResourceModel>(Lifetime.Scoped);

            // シーン階層から PlayerView を検索して登録。
            // Presenter は IPlayerView を要求するので As<IPlayerView>() で解決できるようにする。
            builder.RegisterComponentInHierarchy<PlayerView>()
                .AsSelf()
                .As<IPlayerView>();

            // --- ヒット判定のイベント配信 ---
            // Presenter が「当たった」を流し、FX/VFX の Director が購読する窓口。IDisposable なのでスコープ破棄時に Subject も破棄される。
            // 【Singleton】子スコープのボス（BossScope）も同じハブへ「節目」を流すため（Scoped だと子で別インスタンスになる。BossHudModel と同じ理由）。
            builder.Register<CombatEventHub>(Lifetime.Singleton);

            // --- プレイヤーの行動の記録（ボスの頭脳が読む）---
            // 【Singleton】子スコープのボスと共有するため（CombatEventHub と同じ理由）。書くのは PlayerActivityTracker。
            builder.Register<PlayerActivity>(Lifetime.Singleton);
            builder.RegisterEntryPoint<PlayerActivityTracker>();

            // --- ロックオン ---
            // LockOnModel は PlayerPresenter（敵の方を向く）と LockOnPresenter（選択・カメラ）で共有するので Scoped で 1 つ。
            builder.Register<LockOnModel>(Lifetime.Scoped);
            builder.RegisterEntryPoint<LockOnPresenter>();
            builder.RegisterComponentInHierarchy<LockOnView>().As<ILockOnView>();

            // --- 戦闘 HUD（HP バー）---
            // BossHudModel はボス（子スコープ BossScope）が書き込み、HUD が読む「ボスバーの内容」。
            // 【Singleton にする理由】VContainer の Scoped は「スコープごとに別インスタンス」なので、子スコープのボスが
            // 解決すると HUD とは別物になり、バーが出ない（実際に踏んだ）。Singleton は登録したスコープとその子で共有される。
            builder.Register<BossHudModel>(Lifetime.Singleton);
            builder.RegisterEntryPoint<CombatHudPresenter>();
            builder.Register<ComboCounterModel>(Lifetime.Scoped); // 連続ヒット数
            // 技名の表示（攻撃・スキルを出した瞬間に画面左へ技名）。
            builder.RegisterEntryPoint<MoveNamePresenter>();
            builder.RegisterComponentInHierarchy<MoveNameView>().As<IMoveNameView>();

            // --- 雑魚の群れと戦いの進み具合 ---
            // EncounterModel（撃破数・ボスへの道）は雑魚の群れ（ここ）・HUD（ここ）・ボス（子スコープ）で共有するので Singleton。
            builder.Register<TinkerTinker.Grunt.EncounterModel>(Lifetime.Singleton);
            builder.RegisterEntryPoint<TinkerTinker.Grunt.GruntHordePresenter>();
            builder.RegisterComponentInHierarchy<TinkerTinker.Grunt.GruntHordeConfig>();
            // ラストラッシュとエリア制圧の画面演出（2026-12-06 L1〜L3）。View はシーンに置かず、ここで新しい GameObject に作る。
            builder.RegisterEntryPoint<TinkerTinker.Grunt.MusouRushPresenter>();
            builder.RegisterComponentOnNewGameObject<TinkerTinker.Grunt.MusouRushView>(Lifetime.Scoped, "MusouRushView").As<TinkerTinker.Grunt.IMusouRushView>();
            // 第 2〜6 章の戦場ギミック（爆薬樽・火種灯籠・共振鐘・誘雷針・マグマ間欠泉）。プロップの無い章では何もしない。
            builder.RegisterEntryPoint<TinkerTinker.Grunt.MusouGimmickPresenter>();

            // チュートリアル（初期エリア）：段階ごとの指示、全部できたら出口の障壁が開く。
            builder.Register<TinkerTinker.Tutorial.TutorialModel>(Lifetime.Scoped);
            builder.RegisterEntryPoint<TinkerTinker.Tutorial.TutorialPresenter>();
            builder.RegisterEntryPoint<TinkerTinker.Tutorial.BattleTipsPresenter>(); // 戦いの中の知らせ（初めての場面で 1 行）
            builder.RegisterComponentInHierarchy<TinkerTinker.Tutorial.TutorialArea>();
            builder.RegisterComponentInHierarchy<TinkerTinker.Tutorial.TutorialView>().As<TinkerTinker.Tutorial.ITutorialView>();
            builder.RegisterComponentInHierarchy<CombatHudView>().As<ICombatHudView>();

            // 1 周の流れ：灯火台（復活地点・休む）・灯火の雫・倒れた時の復活・クリア画面。
            // 命火（無双の第 1 章：HP が時間で燃える命。Docs/Notes/LifeFlame.md）。無双でないシーンでは Presenter が何もしない。
            // 種火の物体（EmberField・Codex 作）は実行時に新しい GameObject に作る（シーンには置かない）。
            builder.Register<TinkerTinker.LifeFlame.LifeFlameModel>(Lifetime.Scoped);
            builder.RegisterComponentOnNewGameObject<TinkerTinker.LifeFlame.EmberField>(Lifetime.Scoped, "EmberField").As<TinkerTinker.LifeFlame.IEmberField>();
            builder.RegisterEntryPoint<TinkerTinker.LifeFlame.LifeFlamePresenter>();

            builder.Register<TinkerTinker.GameFlow.GameFlowModel>(Lifetime.Scoped);
            builder.Register<TinkerTinker.GameFlow.EstusModel>(Lifetime.Scoped);
            builder.RegisterEntryPoint<TinkerTinker.GameFlow.GameFlowPresenter>();
            builder.RegisterComponentInHierarchy<TinkerTinker.GameFlow.GameFlowConfig>();
            builder.RegisterComponentInHierarchy<TinkerTinker.GameFlow.GameFlowView>().As<TinkerTinker.GameFlow.IGameFlowView>();

            // 旅の進み具合（祓った地方・見たあらすじ）。PlayerPrefs に保存し、シーンが変わるたびに読み直す。
            builder.Register<TinkerTinker.Travel.PlayerPrefsProgressStorage>(Lifetime.Singleton).As<TinkerTinker.Travel.IProgressStorage>();
            builder.Register<TinkerTinker.Travel.ProgressModel>(Lifetime.Singleton);

            // 物語：章の始まりのあらすじ・地名・結末と次の章への移動（文は StageDefinition、シーンの `Story` に置く）。
            builder.Register<TinkerTinker.Story.StoryModel>(Lifetime.Scoped);
            builder.RegisterEntryPoint<TinkerTinker.Story.StoryPresenter>();
            builder.RegisterComponentInHierarchy<TinkerTinker.Story.StageConfig>();
            builder.RegisterComponentInHierarchy<TinkerTinker.Story.StoryView>().As<TinkerTinker.Story.IStoryView>();

            // 道しるべ：次の目標（拠点・武将・遺跡の門）を指す画面の端の矢印と、右下の地図。
            builder.RegisterEntryPoint<TinkerTinker.Navigation.NavigationPresenter>();
            builder.RegisterComponentInHierarchy<TinkerTinker.Navigation.NavigationView>().As<TinkerTinker.Navigation.INavigationView>();

            // 潮と水門（第 2 章）。潮の無い場面にも空の TideConfig（_enabled OFF）を置く。
            builder.Register<TinkerTinker.Tide.TideModel>(Lifetime.Singleton); // 子スコープのボス（潮柱の予告を水面へ）と共有
            builder.RegisterEntryPoint<TinkerTinker.Tide.TidePresenter>();
            builder.RegisterComponentInHierarchy<TinkerTinker.Tide.TideConfig>();

            // 章ごとの強化（経験値・レベル・選ぶ画面・HUD）。Singleton：セーブの窓口（ProgressModel）と同じく、どの Presenter からも同じ物を見る。
            // 画面（選ぶ画面・HUD）はシーンに置かず、実行時に新しい GameObject を作る（5 つの章のシーンを編集しなくて済む）。
            builder.Register<TinkerTinker.Perks.PerkStore>(Lifetime.Singleton).As<TinkerTinker.Perks.IPerkStore>();
            builder.Register<TinkerTinker.Perks.PerkModel>(resolver =>
            {
                var table = TinkerTinker.Perks.PerkTable.Load();
                var model = new TinkerTinker.Perks.PerkModel(table != null && table.Perks.Count == TinkerTinker.Perks.PerkCatalog.All.Count ? table.Perks : TinkerTinker.Perks.PerkCatalog.Build(),
                                                             resolver.Resolve<TinkerTinker.Perks.IPerkStore>());
                var stage = resolver.Resolve<TinkerTinker.Story.StageConfig>();
                model.Begin(stage != null && stage.Stage != null ? stage.Stage.RegionId : "");
                return model;
            }, Lifetime.Singleton);
            builder.RegisterComponentOnNewGameObject<TinkerTinker.Perks.PerkSelectView>(Lifetime.Scoped, "PerkSelectUi").As<TinkerTinker.Perks.IPerkSelectView>();
            builder.RegisterComponentOnNewGameObject<TinkerTinker.Perks.PerkHudView>(Lifetime.Scoped, "PerkHudUi").As<TinkerTinker.Perks.IPerkHudView>();
            builder.RegisterEntryPoint<TinkerTinker.Perks.PerkPresenter>();
            // ビルド（系統）の共鳴・極みの見た目：剣閃・火花・残像・剣の光の色と、体の周りの粒。実行時に GameObject を作る（シーン編集なし）。
            builder.RegisterEntryPoint<TinkerTinker.Perks.BuildVisualsPresenter>();

            // メニュー：設定（音量。保存先はセーブとは別）とポーズメニュー（Start / Esc）。
            builder.Register<TinkerTinker.Menu.PlayerPrefsSettingsStorage>(Lifetime.Singleton).As<TinkerTinker.Menu.ISettingsStorage>();
            builder.Register<TinkerTinker.Menu.SettingsModel>(Lifetime.Singleton);
            builder.Register<TinkerTinker.Menu.PauseModel>(Lifetime.Scoped);
            builder.RegisterEntryPoint<TinkerTinker.Menu.PauseMenuPresenter>();
            builder.RegisterComponentInHierarchy<TinkerTinker.Menu.PauseMenuView>().As<TinkerTinker.Menu.IPauseMenuView>();

            // 音：出来事を聞いて効果音・BGM を鳴らす（素材は SoundLibrary、鳴らす本体はシーンの Audio＝SoundSystem）。
            builder.RegisterEntryPoint<TinkerTinker.Audio.AudioDirector>();
            builder.RegisterComponentInHierarchy<TinkerTinker.Audio.SoundSystem>().As<TinkerTinker.Audio.ISoundPlayer>();

            // --- 戦闘スクリーンFX（ゼンゼロ風ポスト演出）---
            // Director を毎フレーム駆動のエントリポイントとして登録（PlayerModel の状態を購読して FX を出す）。
            builder.RegisterEntryPoint<CombatFxDirector>();
            // FX の設定＋ランタイム Volume 所有者。シーン階層から検索して注入する。
            builder.RegisterComponentInHierarchy<CombatFxConfig>();
            // ヒットストップ（フリーズフレーム）サービス。Director から注入して使う。
            // Scoped＋AsSelf で同一インスタンスを注入。IDisposable なのでスコープ破棄時に timeScale を等速へ戻す。
            builder.Register<HitStopService>(Lifetime.Scoped).AsSelf();

            // --- 戦闘 VFX（VFX Graph: スラッシュ軌跡 / ヒットスパーク）---
            // Director を毎フレーム駆動のエントリポイントとして登録（PlayerModel の状態を購読して VFX を出す）。
            builder.RegisterEntryPoint<CombatVfxDirector>();
            // VFX 参照＋設定＋スポーンアンカーの窓口。シーン階層から検索して注入する。
            builder.RegisterComponentInHierarchy<CombatVfxConfig>();

            // --- 壊せるフィールド小道具（壺・木箱・灯片の結晶塊）---
            builder.RegisterEntryPoint<TinkerTinker.Field.BreakablePropPresenter>();

            // --- ボス登場ムービー（全 6 章の看板ボス共通：ソウル風 3 カット）---
            builder.RegisterEntryPoint<TinkerTinker.Boss.BossIntroDirector>();

            // --- ダメージ数値ポップアップ・K.O. マイルストーン・熾火フィーバー表示 ---
            builder.RegisterEntryPoint<DamagePopupDirector>();

            // --- ボス第 2 形態オーラ＆撃破時の大型ソウル風バナー＋極大フィニッシュスロー ---
            builder.RegisterEntryPoint<TinkerTinker.Boss.BossClimaxDirector>();

            // --- 章別の動的環境演出（第 6 章の火の粉・灰・溶岩間欠泉、他章の砂塵・嵐・瘴気・胞子）---
            builder.RegisterEntryPoint<AmbientAtmosphereDirector>();
        }
    }
}

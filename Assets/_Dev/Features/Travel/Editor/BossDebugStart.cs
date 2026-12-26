using System;
using System.Reflection;
using R3;
using TinkerTinker.Boss;
using TinkerTinker.Combat;
using TinkerTinker.GameFlow;
using TinkerTinker.Grunt;
using TinkerTinker.PlayerController;
using TinkerTinker.Story;
using UnityEditor;
using UnityEngine;
using VContainer;

namespace TinkerTinker.Travel.EditorTools
{
    /// <summary>
    /// デバッグ：Play を章のボス戦の直前から始める（メニュー <c>Tinker/Progress/Start At Boss (Debug)</c>、チェック付き・EditorPrefs）。
    ///
    /// 【なぜ】ボス戦の調整のたびに、あらすじ → 目覚め → 拠点の制圧 → ボス部屋まで歩く、を繰り返すのが重かった。
    /// 【何をするか】ON の間、Play を押すと：
    ///   1. どの地方もあらすじを見た扱いにする（目覚めの演出・灯火の声を飛ばして「到着」から始まる）。
    ///      <see cref="ProgressMenu"/> がセーブを消した後に呼ぶ（消す前に書くと消えてしまう）。
    ///   2. 遊べる状態（StoryModel.PlayReady）になったら、章のボス（IsFinalBoss）のボス部屋の門の 4m 外へプレイヤーを移す。
    ///      ボスの登場（降りてくる・海から浮かぶ）・名乗り・霧の門は本番と同じ流れで見られる＝門をくぐれば始まる。
    ///   3. ボスの門の施錠（拠点の制圧待ち）を外す（EncounterModel の BossUnlocked を立てる）。
    ///      潮のある場面（第 2 章）は両方の水門を開けて潮を引かせる：祭殿の門の外は防波堤（満潮では沈んでいる）で、
    ///      深みの見張りがプレイヤーを最寄りの陸＝祭殿の中へ戻してしまい、門をくぐる前にカニが現れた。
    ///   4. 倒れて復活したら、灯火台ではなくまた門の前へ戻す＝すぐ再戦できる。
    /// 「第 2 章から始める」と一緒に ON にすれば、どのシーンを開いていても港のカニ戦から始まる。
    /// 実行時のゲームのコードには手を入れない（エディタだけの仕組み。ビルドには入らない）。
    /// </summary>
    [InitializeOnLoad]
    public static class BossDebugStart
    {
        const string Key = "TinkerTinker.StartAtBoss";
        const string MenuPath = "Tinker/Progress/Start At Boss (Debug)";

        /// <summary>門の外へ置く距離(m)。</summary>
        const float OutsideGate = 4f;
        /// <summary>この距離(m)より門に近い部隊は眠らせる。</summary>
        const float GuardClearRadius = 30f;
        /// <summary>遊べる状態になってから移すまでの待ち（実時間）。到着の演出が灯火台へ置き直すのを待つ。</summary>
        const float SettleSeconds = 0.5f;

        static readonly string[] Regions = { "ch1", "ch2", "ch3", "ch4", "ch5", "ch6" };

        static IDisposable _respawnSub;
        static double _readyAt = -1;
        static bool _done;

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(Key, false);
            private set => EditorPrefs.SetBool(Key, value);
        }

        static BossDebugStart()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem(MenuPath)]
        static void Toggle()
        {
            Enabled = !Enabled;
            Debug.Log($"[BossDebugStart] Play をボス戦の直前から始める：{(Enabled ? "ON" : "OFF")}");
        }

        [MenuItem(MenuPath, true)]
        static bool ToggleValidate()
        {
            UnityEditor.Menu.SetChecked(MenuPath, Enabled);
            return true;
        }

        // ---------------------------------------------------------------- ボスを簡単に倒せるモード

        const string WeakMenuPath = "Tinker/Progress/Weak Bosses (Debug)";

        /// <summary>
        /// ボス・武将への HP ダメージを 10 倍にする（BossPresenter.DebugDamageScale が EditorPrefs を読む）。Play 中に切り替えてもすぐ効く。
        /// 体幹（ダウン）はそのまま。第 2 形態・撃破・結末を早く確かめる用。エディタだけ。
        /// </summary>
        [MenuItem(WeakMenuPath)]
        static void ToggleWeak()
        {
            bool on = !EditorPrefs.GetBool(BossPresenter.WeakBossesPrefKey, false);
            EditorPrefs.SetBool(BossPresenter.WeakBossesPrefKey, on);
            Debug.Log($"[BossDebugStart] ボスへのダメージ {BossPresenter.DebugDamageMultiplier} 倍：{(on ? "ON" : "OFF")}");
        }

        [MenuItem(WeakMenuPath, true)]
        static bool ToggleWeakValidate()
        {
            UnityEditor.Menu.SetChecked(WeakMenuPath, EditorPrefs.GetBool(BossPresenter.WeakBossesPrefKey, false));
            return true;
        }

        /// <summary>Play の開始直前（セーブを消した後）に ProgressMenu が呼ぶ：どの地方もあらすじを見た扱いに。</summary>
        public static void PrepareSave()
        {
            if (!Enabled) return;
            var progress = new ProgressModel(new PlayerPrefsProgressStorage());
            foreach (var r in Regions) progress.MarkOpeningSeen(r);
            // 第 3 章：霧の炉の祭殿の入口は赤い霧の壁（大灯籠 3 つで晴れる）で塞がっているので、大灯籠を灯した扱いにする
            // （シーンの始めに GameFlowPresenter.RestoreLanterns が灯し、壁も晴れる）。他の章には影響しない。
            foreach (var id in Chapter3GreatLanterns) progress.SetSwitch("ch3:lantern:" + id, true);
            // 第 4 章：祭壇へは跳ね橋（大歯車）と月の回廊の扉（水車と鐘）を通るので、3 つの機構を動かした扱いにする
            // （シーンの始めに GameFlowPresenter.RestoreMechanisms が動かす）。
            foreach (var id in Chapter4Mechanisms) progress.SetSwitch("ch4:mech:" + id, true);
            // 第 5 章：祭壇の霧の門は拠点の制圧待ち（UnlockBossGate が外す）で、道は桟橋の門・内郭の南門・昇降機が絞る。
            // ボスの門の前へ直接移すので通らないが、倒れて灯火台（桟橋・中庭）から歩き直す時に詰まらないよう、電気の仕掛けを動かした扱いにする
            // （シーンの始めに FortressPresenter が復元：桟橋の門と南門が開き、昇降機が使える）。
            // 第 6 章：炉の火の祭壇 3 つを灯した扱い（扉が開き、溶岩が引いたまま。ボスの直前へ直接移るので通らないが、倒れて灯火台から歩き直す時に詰まらない）。
            for (int layer = 1; layer <= 3; layer++) progress.SetSwitch("ch6:altar:" + layer, true);
            foreach (var key in Chapter5Switches) progress.SetSwitch(TinkerTinker.Fortress.FortressPower.Key("ch5", key), true);
        }

        /// <summary>第 5 章の保存の鍵（FortressPower の Key。GameFlow 側の「地方:鍵」の形）。</summary>
        static readonly string[] Chapter5Switches =
        {
            TinkerTinker.Fortress.FortressPower.KeyPierGate,
            TinkerTinker.Fortress.FortressPower.KeyGate,
            TinkerTinker.Fortress.FortressPower.KeyLiftPowered,
        };

        /// <summary>第 4 章の祭壇への道を開く機構（TempleMechanismBuilder の id）。</summary>
        static readonly string[] Chapter4Mechanisms = { "gear", "waterwheel", "bell" };

        /// <summary>第 3 章の大灯籠（LanternBuilder の Great の id）。</summary>
        static readonly string[] Chapter3GreatLanterns = { "forest", "mill", "lighthouse" };

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && Enabled)
            {
                _done = false;
                _readyAt = -1;
                EditorApplication.update += WaitAndPlace;
            }
            else if (change == PlayModeStateChange.ExitingPlayMode)
            {
                EditorApplication.update -= WaitAndPlace;
                _respawnSub?.Dispose();
                _respawnSub = null;
            }
        }

        /// <summary>毎エディタ更新：スコープが出来て遊べる状態になったら、1 回だけボス部屋の前へ移す。</summary>
        static void WaitAndPlace()
        {
            if (_done || !Application.isPlaying) return;
            var scope = UnityEngine.Object.FindFirstObjectByType<PlayerControllerScope>();
            if (scope == null || scope.Container == null) return;
            var story = scope.Container.Resolve<StoryModel>();
            if (!story.PlayReady.CurrentValue) return;
            if (_readyAt < 0) { _readyAt = EditorApplication.timeSinceStartup; return; }
            if (EditorApplication.timeSinceStartup - _readyAt < SettleSeconds) return;

            _done = true;
            EditorApplication.update -= WaitAndPlace;

            if (!TryFindGate(out Pose pose))
            {
                Debug.LogWarning("[BossDebugStart] このシーンには章のボス（IsFinalBoss）かボス部屋が無いので、移しませんでした。");
                return;
            }

            UnlockBossGate(scope.Container.Resolve<EncounterModel>());
            var tide = scope.Container.Resolve<TinkerTinker.Tide.TideModel>();
            if (tide.IsInitialized)
            {
                tide.SetOpen(TinkerTinker.Tide.Sluice.East, true, instant: true);
                tide.SetOpen(TinkerTinker.Tide.Sluice.West, true, instant: true);
            }
            // 門の前で待つ部隊（第 5 章の祭壇の門前など）は眠らせる。立ったまま移されて囲まれ、門をくぐる前に倒れ続けたため。
            int quiet = 0;
            foreach (var sq in UnityEngine.Object.FindObjectsByType<TinkerTinker.Grunt.GruntSquad>(FindObjectsSortMode.None))
            {
                Vector3 d = sq.transform.position - pose.position; d.y = 0f;
                if (d.magnitude <= GuardClearRadius) { sq.DebugSuppressed = true; quiet++; }
            }
            if (quiet > 0) Debug.Log($"[BossDebugStart] 門の前の部隊 {quiet} 隊を眠らせました。");
            var player = scope.Container.Resolve<IPlayerView>();
            player.Teleport(pose.position, pose.rotation);
            // 倒れたら（灯火台へ戻された直後に）また門の前へ。
            _respawnSub?.Dispose();
            _respawnSub = scope.Container.Resolve<CombatEventHub>().PlayerRespawned
                .Subscribe(_ => player.Teleport(pose.position, pose.rotation));
            Debug.Log($"[BossDebugStart] ボス部屋の門の前へ移しました {pose.position}。門をくぐるとボス戦が始まります。");
        }

        /// <summary>章のボスに一番近いボス部屋の、門の外（中心→門の向きに 4m）の位置と、中心を向く向き。</summary>
        static bool TryFindGate(out Pose pose)
        {
            pose = default;
            BossView boss = null;
            foreach (var v in UnityEngine.Object.FindObjectsByType<BossView>(FindObjectsSortMode.None))
                if (v.IsFinalBoss) { boss = v; break; }
            if (boss == null) return false;

            BossArena arena = null;
            float best = float.MaxValue;
            foreach (var a in UnityEngine.Object.FindObjectsByType<BossArena>(FindObjectsSortMode.None))
            {
                float d = (a.transform.position - boss.transform.position).sqrMagnitude;
                if (d < best) { best = d; arena = a; }
            }
            if (arena == null) return false;

            Vector3 center = arena.Center;
            // 門（FogGate）は private の配列なので SerializedObject で読む。無ければボスと反対側の縁を使う。
            Vector3 gate = center - (boss.transform.position - center).normalized * arena.Radius;
            var gates = new SerializedObject(arena).FindProperty("_gates");
            if (gates != null && gates.arraySize > 0 && gates.GetArrayElementAtIndex(0).objectReferenceValue is Component g)
                gate = g.transform.position;

            Vector3 outward = gate - center;
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.01f) outward = Vector3.back;
            outward.Normalize();
            Vector3 p = gate + outward * OutsideGate;
            // 地面に置く（上から Raycast。地形・床のどちらでも）。
            if (Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore))
                p = hit.point + Vector3.up * 0.05f;
            pose = new Pose(p, Quaternion.LookRotation(-outward, Vector3.up));
            return true;
        }

        /// <summary>拠点の制圧待ちの施錠を外す（BossUnlocked は外から立てる口が無いので、デバッグに限り private を書く）。</summary>
        static void UnlockBossGate(EncounterModel encounter)
        {
            var field = typeof(EncounterModel).GetField("_bossUnlocked", BindingFlags.NonPublic | BindingFlags.Instance);
            if (field?.GetValue(encounter) is ReactiveProperty<bool> unlocked) unlocked.Value = true;
        }
    }
}

using TinkerTinker.Audio;
using TinkerTinker.Combat;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Fortress
{
    /// <summary>
    /// 第 5 章の操作（FortressPresenter の一部）：雷を呼ぶ避雷針・電線の足場・昇降機の案内と実行、灯台の見晴らし、「今やること」の表示。
    /// 案内は GameFlowPresenter が毎フレーム <see cref="Interact"/> を呼ぶ（近い物を優先：雷を呼ぶ避雷針 → 電線 → 昇降機）。
    ///
    /// 【ルールは 1 つ】仕掛けの横の避雷針で ↑ / G → 雷が落ちる → 仕掛けが動いたままになる（2026-11-27 の整理。
    /// 以前は 避雷針の充電・呼び針・大砲・嵐の目の位置 が絡み、遊び手に何も伝わらなかった）。
    /// </summary>
    public sealed partial class FortressPresenter
    {
        public bool Interact(Vector3 player, bool busy, bool pressed, out string prompt)
        {
            prompt = null;
            if (_ride != null) return false;

            // ---- 雷を呼ぶ避雷針（仕掛けの横）。電線・昇降機の案内より先に見る。
            if (_cfg.CallRods != null)
                foreach (var r in _cfg.CallRods)
                {
                    if (r == null || r.IsDone || !HorizNear(player, r.Position, FortressCallRod.Range)) continue;
                    if (r.IsPending) { prompt = "雷が落ちる……"; return true; }
                    prompt = "雷を呼ぶ   [↑ / G]";
                    if (!busy && pressed) CallLightning(r);
                    return true;
                }

            // ---- 電線の足場（いつでも使える）
            foreach (var c in _cfg.Cables)
            {
                if (c == null || !c.IsAtStand(player)) continue;
                prompt = "電線を滑る   [↑ / G]";
                if (!busy && pressed) StartRide(c);
                return true;
            }

            // ---- 昇降機（横の避雷針で雷を呼ぶと動く。一度動けば以後は両端から呼べる）
            var lift = _cfg.Lift;
            if (lift != null)
            {
                bool here = lift.IsRiding(player);
                bool atBottomStand = HorizNear(player, lift.BottomStand, 3.6f);
                bool atTopStand = HorizNear(player, lift.TopStand, 3.6f);
                bool operable = _progress.IsSwitchOn(Key(FortressPower.KeyLiftPowered));
                if (here || atBottomStand || atTopStand)
                {
                    if (lift.Moving) { prompt = "昇降機が動いている……"; return true; }
                    // 床が今いる側の乗り場なら「乗って動かす」、反対側なら「呼ぶ」。
                    bool platformHere = (atBottomStand && lift.AtBottom) || (atTopStand && lift.AtTop);
                    if (platformHere && !here) { prompt = null; /* 床に乗ってから */ }
                    else
                    {
                        if (!operable) { prompt = "昇降機は動かない。横の避雷針で雷を呼べ"; return true; }
                        prompt = here ? "昇降機を動かす   [↑ / G]" : "昇降機を呼ぶ   [↑ / G]";
                        if (!busy && pressed && lift.SendOpposite())
                        {
                            _events.PublishGameCue(GameCue.Sluice);
                            _sound.Play(SoundId.BossStomp, lift.Platform.position, 0.6f);
                        }
                        return true;
                    }
                }
            }
            return false;
        }

        static bool HorizNear(Vector3 a, Vector3 b, float range)
        {
            Vector3 d = a - b; d.y = 0f;
            return d.magnitude <= range && Mathf.Abs(a.y - b.y) <= 4f;
        }

        // ================================================================ 雷を呼ぶ

        /// <summary>呼び針の id → 保存の鍵（呼んだら立てる。シーンの始めに復元する）。</summary>
        static string CallKey(string id)
        {
            switch (id)
            {
                case FortressPower.CallPier: return FortressPower.KeyPierGate;
                case FortressPower.CallKeep: return FortressPower.KeyGate;
                case FortressPower.CallLift: return FortressPower.KeyLiftPowered;
                case FortressPower.CallWall: return FortressPower.KeyWall;
                case FortressPower.CallVault: return FortressPower.KeyVault;
                default: return "call:" + id;
            }
        }

        /// <summary>
        /// 雷を呼ぶ：針の根元に予告の円を出し、約 2 秒後（円の塗りが縁に届く瞬間）に針の先へ雷を落とす。
        /// 嵐の目の位置・運に関係なく必ず落ちる。予告の円の空きが無ければ何もしない（もう一度押せる）。
        /// </summary>
        void CallLightning(FortressCallRod rod)
        {
            int index = System.Array.IndexOf(_cfg.CallRods, rod);
            int warning = AcquireWarning();
            if (index < 0 || warning < 0) return;
            rod.BeginCall();
            // Start を 1 秒先にずらす＝予告の円は「出てから 1 秒は空のまま、次の 1 秒で塗られる」＝合計 2 秒。
            _strikes.Add(new Strike
            {
                Kind = StrikeKind.Rod, Index = -1, Called = true, CallIndex = index,
                Point = rod.TipPosition, Ground = rod.Position, Radius = 2.6f,
                Start = Time.time + 1f, Warning = warning,
            });
            _events.PublishGameCue(GameCue.Mirror); // 「決定」の小さな音（呼んだ合図）
            _fx.Sparks(rod.TipPosition, new Color(0.9f, 0.6f, 2.4f) * 2f, 24, 6f, 0.14f, 0.6f);
        }

        /// <summary>呼んだ雷が針に落ちた：つながった仕掛けを動かして保存する（動いたまま）。</summary>
        void OnCallStruck(int index)
        {
            var rod = _cfg.CallRods[index];
            _fx.Sparks(rod.TipPosition, new Color(0.4f, 1f, 2f) * 2f, 50, 10f, 0.18f, 1f);
            _hub.RodStruck?.Invoke(rod.Id, rod.TipPosition);
            switch (rod.Id)
            {
                case FortressPower.CallPier:
                    bool first = true;
                    foreach (var g in _cfg.PierGates)
                    {
                        if (g == null || g.IsOpen) continue;
                        g.Open(false);
                        if (first) { _events.PublishShowcase(new ShowcaseShot(g.ShowcasePoint, g.ShowcaseRadius, 2.8f)); first = false; }
                    }
                    _events.PublishGameCue(GameCue.Sluice);
                    _view.ShowNotice("門が開いた\n雷を呼べば仕掛けが動く", new Color(1f, 0.78f, 0.45f));
                    break;
                case FortressPower.CallKeep:
                    OpenBarrier(_cfg.KeepGate, FortressPower.KeyGate, "内郭の南門が開いた\n鉄格子が巻き上がる");
                    break;
                case FortressPower.CallLift:
                    _events.PublishGameCue(GameCue.Sluice);
                    _view.ShowNotice("昇降機が動くようになった", new Color(1f, 0.78f, 0.45f));
                    break;
                case FortressPower.CallWall:
                    OpenBarrier(_cfg.HiddenWall, FortressPower.KeyWall, "雷が城壁を崩した\n隠し部屋が現れた");
                    break;
                case FortressPower.CallVault:
                    OpenBarrier(_cfg.VaultSeal, FortressPower.KeyVault, "封印が雷で焼けた\n宝物庫への道が開いた");
                    break;
            }
            _progress.SetSwitch(Key(CallKey(rod.Id)), true);
            rod.MarkDone();
        }

        // ================================================================ 今やること

        float _nextObjective;

        /// <summary>第 5 章の無双モード：エリア 3（東の船渠）制圧で内郭の南門と昇降機を自動開通する。</summary>
        void TickMusouFortress()
        {
            if (_encounter == null || !_encounter.MusouRun) return;
            if (_encounter.MusouArea.Cleared < 3) return;
            if (_cfg.KeepGate != null && !_cfg.KeepGate.IsOpen)
                OpenBarrier(_cfg.KeepGate, FortressPower.KeyGate, "内郭の南門と昇降機が開通した");
            string liftKey = Key(FortressPower.KeyLiftPowered);
            if (!_progress.IsSwitchOn(liftKey))
                _progress.SetSwitch(liftKey, true);
        }

        /// <summary>画面の上に「今やること」を 1 行だけ出す（桟橋の門 → 拠点の制圧 → 内郭の南門 → 祭壇）。矢印は雷を呼ぶ避雷針を指す。</summary>
        void TickObjective()
        {
            if (Time.unscaledTime < _nextObjective) return;
            _nextObjective = Time.unscaledTime + 0.25f;
            Vector3 feet = _player.CharacterPosition;
            int total = _encounter.BasesTotal.CurrentValue, captured = _encounter.BasesCaptured.CurrentValue;
            bool pierOpen = _cfg.PierGates == null || _cfg.PierGates.Length == 0 || IsAllOpen(_cfg.PierGates);
            // 無双モードでは桟橋の門（導入の呼び雷）を開けた後は、無双側のエリア UI・道しるべへ譲る。
            if (_encounter != null && _encounter.MusouRun && pierOpen)
            {
                _view.SetObjectiveLine(null);
                _hub.HasObjectivePoint = false;
                return;
            }
            bool keepOpen = _cfg.KeepGate == null || _cfg.KeepGate.IsOpen;
            bool atAltar = feet.z >= 118f; // 内郭の北の堤道を進んだ先
            var step = FortressObjective.Decide(pierOpen, total, captured, keepOpen, atAltar);
            bool show = _story == null || _story.PlayReady.CurrentValue;
            _view.SetObjectiveLine(show ? FortressObjective.Text(step, total, captured) : null);

            string rodId = step == FortressStep.PierGate ? FortressPower.CallPier : step == FortressStep.KeepGate ? FortressPower.CallKeep : null;
            _hub.HasObjectivePoint = false;
            if (rodId != null && show && _cfg.CallRods != null)
                foreach (var r in _cfg.CallRods)
                    if (r != null && r.Id == rodId) { _hub.HasObjectivePoint = true; _hub.ObjectivePoint = r.Position + Vector3.up * 2f; _hub.ObjectiveLabel = "避雷針"; }
        }

        static bool IsAllOpen(FortressBarrier[] gates)
        {
            foreach (var g in gates) if (g != null && !g.IsOpen) return false;
            return true;
        }

        // ================================================================ 昇降機

        bool _carrying;
        float _carryOffset;

        /// <summary>
        /// 床が動いている間、乗っているプレイヤーを床に付き合わせる。床に乗った瞬間の「床の中心からの高さ」を覚え、毎フレーム
        /// 「床の高さ＋その差」へ Displace で合わせる（差分だけ足す方式だと、モデルの重力（接地中 -2m/s）で少しずつ遅れて床に置いて行かれた）。
        /// 床が止まる・床の外へ歩き出す・決まった動作に入る、で付き合わせをやめる。
        /// </summary>
        void TickLift()
        {
            var lift = _cfg.Lift;
            if (lift == null) return;
            Vector3 feet = _player.CharacterPosition;
            if (!lift.Moving || _model.ScriptedAction != PlayerScriptedAction.None) { _carrying = false; return; }
            if (!_carrying)
            {
                if (!lift.IsRiding(feet)) return;
                _carrying = true;
                _carryOffset = feet.y - lift.PlatformTop;
            }
            Vector3 d = feet - lift.Platform.position; d.y = 0f;
            if (d.magnitude > 3.2f) { _carrying = false; return; } // 歩いて降りた
            float want = lift.PlatformTop + _carryOffset;
            _player.Displace(Vector3.up * (want - feet.y));
        }

        // ================================================================ 灯台の見晴らし

        void TickVista()
        {
            var v = _cfg.Vista;
            if (v == null || _hub.RevealWholeMap) return;
            Vector3 feet = _player.CharacterPosition;
            Vector3 d = feet - v.position; d.y = 0f;
            if (d.magnitude > 3.5f || feet.y < v.position.y - 2f) return;
            _hub.RevealWholeMap = true;
            _progress.SetSwitch(Key(FortressPower.KeyVista), true);
            _view.ShowNotice("灯台の頂\n嵐の海と要塞が見渡せる（地図が開いた）", new Color(0.8f, 0.9f, 1f));
            _events.PublishGameCue(GameCue.Mirror);
        }
    }
}

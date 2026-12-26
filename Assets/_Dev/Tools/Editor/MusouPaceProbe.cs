using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using R3;
using TinkerTinker.Combat;
using TinkerTinker.Grunt;
using TinkerTinker.Perks;
using TinkerTinker.PlayerController;
using TinkerTinker.Story;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using VContainer;

namespace TinkerTinker.Tools.Editor
{
    /// <summary>
    /// 第 1 章の無双試作の「撃破ペース」を毎回同じ条件で測る Play 用の計測ツール（エディタ専用・ゲームの挙動は変えない）。
    ///
    /// 【なぜ】人の手で遊ぶと開始地点・攻撃の仕方・区間がばらつき、調整の前後を比べられない。
    ///   そこで仮想のゲームパッドを足し、「最寄りの敵へ左スティックで寄って □ を連打、R1 は定期的に押す」だけの
    ///   単純で再現できる操作を流し込む。実際の入力経路（InputAction）を通るので、デバッグの即死・転送は使わない。
    /// 【記録】毎秒：撃破数・生存数・画面内の数・距離帯（6m 以内＝接触、6〜15m＝接近中、15m 超）・襲っている数（番）・
    ///   攻撃動作中の数・フレーム時間。終わりに 1 分あたりの撃破数・ダメージ表示の範囲（表示倍率込み、ばらつき・会心は除く）・
    ///   覚醒 1 回の撃破数・50 体以上の時のフレーム時間をまとめ、Captures/musou_v3/ に書く。
    /// 【限界】操作は単純な追いかけ＋連打なので、上手な人より遅く、地形に引っかかることがある（その時は跳ぶ・横へ逃げる）。
    ///   ボス戦（聖骸）は追いかけるだけで、避けない。
    /// </summary>
    public static class MusouPaceProbe
    {
        enum Mode { Plaza1, FullRun }

        static Mode _mode;
        static bool _running;
        static Gamepad _pad;
        static bool _savedRunInBackground, _savedMute;
        static InputSettings.BackgroundBehavior _savedBackground;
        static string _label;

        // 計測の状態
        static PlayerControllerScope _scope;
        static EncounterModel _encounter;
        static GruntHordePresenter _horde;
        static PlayerView _player;
        static IDisposable _hitSub, _musouSub;
        static float _start, _engagedAt = -1f, _apostleAt = -1f, _lastRow;
        // 命火（2026-12-08 追加）：エリアの戦いの間の量の分布と、乱れが積もってから鎮まるまでの長さ（受け入れ条件 LifeFlame.md の数値）。
        static TinkerTinker.LifeFlame.LifeFlameModel _flame;
        static readonly List<float> FlameSamples = new List<float>();
        static readonly List<float> UnrestSpans = new List<float>();
        static float _unrestSince = -1f;
        // フレーム時間の山（16ms 超）を、その時の生存数・覚醒と一緒に覚える（重さの山の原因を絞るため）。
        static readonly List<string> Spikes = new List<string>();
        static int _lastGc;
        static int _engagedKills;
        static readonly StringBuilder Rows = new StringBuilder();
        static readonly List<float> FrameMs = new List<float>();
        static readonly List<float> CrowdFrameMs = new List<float>(); // 50 体以上の時
        static readonly List<float> AwakenFrameMs = new List<float>(); // 50 体以上＋覚醒中
        static float _minPopup = float.MaxValue, _maxPopup;
        static readonly List<float> Popups = new List<float>();
        static bool _wasAwake;
        static int _awakeKillsStart;
        static readonly List<int> AwakeKills = new List<int>();
        static int _maxAttacking, _maxEngaged, _maxAlive;
        static Vector3 _stuckFrom;
        static float _stuckCheck, _escapeUntil;
        static Vector3 _escapeDir;
        static int _frame;
        static float _seconds; // 計測区間の長さ
        static bool _tutorialSkipped;
        /// <summary>祝福の画面を開いたまま待つ実時間（PV の撮影用。WeeklyPvCapture から Play 中に設定する）。</summary>
        public static float PerkHoldSeconds;
        static float _perkOpenedAt = -1f;
        // 【通過点】x, z は位置(m)、y はその点へ進むのに入れる必要のある広場の番号（MusouAreaProgress.CanEnter）。
        // 2026-12-08 道順の変更に合わせて引き直した（中庭の北の門は閉じたままになり、出口は東の裏口へ。最初のエリアは東の岩場）。
        // 前の通過点のままだと閉じた北の門の前で 15 分立ち続け、撃破 0 で計測が終わった。
        // 目覚め → 裏口 → 崖沿いの小道 → ①岩場 → 岩場の霧 → ②平原 → 平原の霧 → ③森 → 森の霧 → ④塔跡 → 塔跡の霧 → 使徒の広場 → 案内灯 → 聖骸の前。
        // 崖沿いの小道の点は、実際に歩かせて通れた位置（2026-12-07 の歩きの試し）から取った。
        static readonly Vector3[] DefaultWaypoints =
        {
            new Vector3(12f, 0f, -74f), new Vector3(32.6f, 0f, -72f), new Vector3(34f, 0f, -67f), new Vector3(47.4f, 0f, -52.7f),
            new Vector3(53.6f, 0f, -42.7f), new Vector3(57.5f, 0f, -36.7f), new Vector3(60f, 0f, -22f),
            new Vector3(46f, 1f, -19f), new Vector3(40f, 1f, -15f), new Vector3(30f, 1f, -9f), new Vector3(16f, 1f, -9f), new Vector3(-2f, 1f, -18f),
            new Vector3(-34f, 2f, -1f), new Vector3(-59f, 2f, 2f), new Vector3(-65f, 3f, 19f), new Vector3(-61f, 3f, 46f),
            new Vector3(-47f, 4f, 51f), new Vector3(-42f, 4f, 55f), new Vector3(-29f, 5f, 62f), new Vector3(0f, 5f, 62f),
        };
        static Vector3[] _activeWaypoints = DefaultWaypoints;
        static int _waypoint;

        /// <summary>今いる所にいちばん近い通過点（復活・転送の後、そこから道をたどり直す）。</summary>
        static int NearestWaypoint(Vector3 me)
        {
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < _activeWaypoints.Length; i++)
            {
                float d = new Vector2(_activeWaypoints[i].x - me.x, _activeWaypoints[i].z - me.z).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }
        static bool _threat, _keepHp;
        static float _apostleDownAt = -1f;
        static Vector3 _lastPos;
        static bool _hasLast, _wasDead;
        static int _warps, _deaths;
        static float _evadeReady, _potionReady, _maxHp;

        [MenuItem("Tinker/Musou/Pace Probe/Plaza 1 (60s)")]
        public static void RunPlaza1() => Begin(Mode.Plaza1, "plaza1", 60f);

        [MenuItem("Tinker/Musou/Pace Probe/Full Run (to Apostle)")]
        public static void RunFull() => Begin(Mode.FullRun, "full", 900f);

        /// <summary>MCP から呼ぶ入口。label は書き出すファイル名に付く（修正前後を分けるため）。</summary>
        public static void Begin(string mode, string label, float seconds) =>
            Begin(mode == "full" ? Mode.FullRun : Mode.Plaza1, label, seconds);

        /// <summary>
        /// 体力を毎フレーム満タンに保って測る（デバッグ）。計測の操作は避けが下手で倒れ続け、目覚めの地点へ戻されて
        /// 先の広場・使徒・聖骸まで届かないため、進行と時間だけを見る時に使う。結果の先頭に keepHp と書く。
        /// </summary>
        public static void BeginKeepHp(string mode, string label, float seconds)
        {
            Begin(mode, label, seconds);
            _keepHp = true;
        }

        static void Begin(Mode mode, string label, float seconds)
        {
            if (_running) Stop("restart");
            _mode = mode;
            _label = label;
            _seconds = seconds;
            _running = true;
            Rows.Length = 0;
            FrameMs.Clear(); CrowdFrameMs.Clear(); AwakenFrameMs.Clear(); Popups.Clear(); AwakeKills.Clear();
            _minPopup = float.MaxValue; _maxPopup = 0f;
            FlameSamples.Clear(); UnrestSpans.Clear(); Spikes.Clear(); _unrestSince = -1f; _flame = null;
            _engagedAt = _apostleAt = _apostleDownAt = -1f; _lastRow = 0f; _maxAttacking = _maxEngaged = _maxAlive = 0;
            _scope = null; _encounter = null; _horde = null; _player = null; _wasAwake = false; _tutorialSkipped = false; _waypoint = 0; _evadeReady = _potionReady = 0f; _maxHp = 0f; _keepHp = false; _hasLast = _wasDead = false; _warps = _deaths = 0;
            Status = "waiting";
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            // Play に入るとドメインが読み直されて静的な状態が消えるので、Play 中に呼ぶこと。
            if (!EditorApplication.isPlaying) { _running = false; EditorApplication.update -= Tick; Status = "not playing"; }
        }

        public static string Status { get; private set; } = "idle";

        static void Setup()
        {
            _savedRunInBackground = Application.runInBackground;
            _savedBackground = InputSystem.settings.backgroundBehavior;
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            // 自動で操作している間は、手元のコントローラーを振動させない（ユーザーの要望 2026-12-05）。
            _savedMute = EditorPrefs.GetBool(TinkerTinker.CombatFx.CombatFxDirector.MuteRumblePrefKey, false);
            EditorPrefs.SetBool(TinkerTinker.CombatFx.CombatFxDirector.MuteRumblePrefKey, true);
            foreach (var g in Gamepad.all) g.SetMotorSpeeds(0f, 0f);
            _pad = InputSystem.AddDevice<Gamepad>("MusouProbePad");
            _encounter = _scope.Container.Resolve<EncounterModel>();
            _flame = _scope.Container.Resolve<TinkerTinker.LifeFlame.LifeFlameModel>();
            _horde = FindHorde();
            _player = UnityEngine.Object.FindFirstObjectByType<PlayerView>();
            // 章ごとの MusouChapterConfig に通過点が設定されていればそれを優先（未設定時のみ第 1 章既定）。
            var cfg = UnityEngine.Object.FindFirstObjectByType<GruntHordeConfig>();
            var custom = cfg != null && cfg.MusouChapter != null ? cfg.MusouChapter.ProbeWaypoints : null;
            _activeWaypoints = custom != null && custom.Length > 0 ? custom : DefaultWaypoints;
            var events = _scope.Container.Resolve<CombatEventHub>();
            // ダメージ表示の範囲：DamagePopupDirector と同じ表示倍率×連撃後の値（ばらつき・会心は除いた芯の値）。
            _hitSub = events.PlayerHitLanded.Subscribe(h =>
            {
                if (h.Damage < 0.5f) return;
                float shown = h.Damage * MusouRunRules.DamageDisplayScale;
                Popups.Add(shown);
                _minPopup = Mathf.Min(_minPopup, shown);
                _maxPopup = Mathf.Max(_maxPopup, shown);
            });
            _start = Time.realtimeSinceStartup;
            _stuckFrom = _player.transform.position;
            _stuckCheck = _start + 2f;
            Rows.AppendLine("t\tkills\talive\tonscreen\tnear6\tmid6_15\tfar15\tengaged\tattacking\tawake\tframe_ms_avg\tplaza\tarea\tarea_left\tflame%\tunrest");
        }

        // 武将（使徒）出現の検出と、雑魚の配列はプレゼンターの中にある。エントリーポイントなので Container からは取りにくく、
        // VContainer が保持する IStartable の一覧から型で探す。
        static GruntHordePresenter FindHorde()
        {
            try { return (GruntHordePresenter)_scope.Container.Resolve(typeof(GruntHordePresenter)); }
            catch { }
            try
            {
                var list = (IEnumerable<VContainer.Unity.IStartable>)_scope.Container.Resolve(typeof(IReadOnlyList<VContainer.Unity.IStartable>));
                foreach (var s in list) if (s is GruntHordePresenter h) return h;
            }
            catch { }
            return null;
        }

        static T Field<T>(object o, string name) =>
            (T)o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(o);

        static void Tick()
        {
            if (!_running) return;
            if (!EditorApplication.isPlaying) { if (Status != "waiting") Stop("exited play"); return; }
            if (_scope == null)
            {
                var s = UnityEngine.Object.FindFirstObjectByType<PlayerControllerScope>();
                if (s == null || s.Container == null) return;
                _scope = s;
                Setup();
                Status = "running";
            }
            try { Step(); }
            catch (Exception e) { Debug.LogException(e); Stop("error " + e.Message); }
        }

        static void Step()
        {
            float now = Time.realtimeSinceStartup;
            float dtMs = Time.unscaledDeltaTime * 1000f;
            // 語り・祝福の画面は飛ばす（祝福は先頭のカードを取る＝人が適当に選んだ時と同じく強化は受ける）。
            var story = UnityEngine.Object.FindFirstObjectByType<StoryView>();
            if (story != null && !story.NarrationDone) story.AdvanceNarration();
            // オープニングのムービー・挨拶の間は Start で飛ばす（1 秒ごとに一瞬押す。押しっぱなしは受け付けないため）。
            if (!_scope.Container.Resolve<StoryModel>().PlayReady.CurrentValue)
            {
                var skip = new GamepadState();
                if ((now % 1f) < 0.15f) skip = skip.WithButton(GamepadButton.Start);
                InputSystem.QueueStateEvent(_pad, skip);
                return;
            }
            // 初期エリアのチュートリアル（光の壁）は計測区間の外なので飛ばす（TutorialPresenter が外から始めた時と同じ処理）。
            if (!_tutorialSkipped)
            {
                _tutorialSkipped = true;
                _scope.Container.Resolve<TinkerTinker.Tutorial.TutorialModel>().Skip();
                var area = UnityEngine.Object.FindFirstObjectByType<TinkerTinker.Tutorial.TutorialArea>();
                if (area != null) area.SetExitOpen(true);
                var tv = UnityEngine.Object.FindFirstObjectByType<TinkerTinker.Tutorial.TutorialView>();
                if (tv != null) tv.Hide();
            }
            var perk = UnityEngine.Object.FindFirstObjectByType<PerkSelectView>();
            if (perk != null && perk.IsOpen)
            {
                // PV の撮影の時だけ、祝福の画面を少し見せてから選ぶ（測定の時は 0＝すぐ選ぶ）。
                if (_perkOpenedAt < 0f) _perkOpenedAt = now;
                if (now - _perkOpenedAt < PerkHoldSeconds) { Release(); return; }
                _perkOpenedAt = -1f;
                Field<Subject<int>>(perk, "_chosen").OnNext(0);
                Release();
                return;
            }

            var models = Field<GruntModel[]>(_horde, "_models");
            var views = Field<GruntView[]>(_horde, "_views");
            var engagedFlags = Field<bool[]>(_horde, "_engaged");
            bool generalActive = Field<bool>(_horde, "_generalActive");
            Vector3 me = _player.transform.position;
            var cam = Camera.main;

            _threat = false;
            int alive = 0, onscreen = 0, near = 0, mid = 0, far = 0, engaged = 0, attacking = 0;
            int nearest = -1; float best = float.MaxValue;
            for (int i = 0; i < models.Length; i++)
            {
                if (!models[i].IsAlive) continue;
                alive++;
                Vector3 p = views[i].Position;
                float d = Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(me.x, 0, me.z));
                if (d < 6f) near++; else if (d < 15f) mid++; else far++;
                if (i < engagedFlags.Length && engagedFlags[i]) engaged++;
                var st = models[i].State;
                if (st == GruntState.Attack || st == GruntState.Lunge || st == GruntState.Cast || st == GruntState.Drop)
                {
                    attacking++;
                    if (d < 3.5f && st != GruntState.Cast) _threat = true;
                }
                if (cam != null)
                {
                    Vector3 vp = cam.WorldToViewportPoint(p + Vector3.up);
                    if (vp.z > 0f && vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 1f) onscreen++;
                }
                if (Mathf.Abs(p.y - me.y) < 4f && d < best) { best = d; nearest = i; }
            }
            _maxAlive = Mathf.Max(_maxAlive, alive);
            _maxEngaged = Mathf.Max(_maxEngaged, engaged);
            _maxAttacking = Mathf.Max(_maxAttacking, attacking);

            // 倒れて復帰した・落ちて戻された：一瞬で 15m 以上動いたら、通過点を最初からたどり直す。
            if (_hasLast && (me - _lastPos).sqrMagnitude > 225f) { _warps++; _waypoint = NearestWaypoint(me); } // 復活はエリアの入口なので、最初（中庭）へ戻らず近い点から
            _lastPos = me; _hasLast = true;
            bool dead = _scope.Container.Resolve<PlayerHealthModel>().IsDead.CurrentValue;
            if (dead && !_wasDead) _deaths++;
            _wasDead = dead;
            int kills = _encounter.Kills.CurrentValue;
            bool awake = _encounter.Awakening.Active;
            // 戦闘開始＝初めて敵が 15m 以内に来た時（「平原に入った」判定より先に、道の途中の群れと戦い始めるため）。
            if (_engagedAt < 0f && nearest >= 0 && best < 15f) { _engagedAt = now; _engagedKills = kills; }
            if (_apostleAt < 0f && generalActive) _apostleAt = now;
            if (awake && !_wasAwake) _awakeKillsStart = kills;
            if (!awake && _wasAwake) AwakeKills.Add(kills - _awakeKillsStart);
            _wasAwake = awake;

            bool measuring = _engagedAt >= 0f;
            if (measuring)
            {
                FrameMs.Add(dtMs);
                if (alive >= 50) { CrowdFrameMs.Add(dtMs); if (awake) AwakenFrameMs.Add(dtMs); }
                // 2026-12-09：60 件で上限に届いて後半が見えなかったので 400 へ。GC（メモリの片付け）がそのフレームに走ったかも添える。
                int gc = System.GC.CollectionCount(0);
                if (dtMs > 16f && Spikes.Count < 400) Spikes.Add($"{now - _engagedAt:0.0}s {dtMs:0.0}ms alive {alive} awake {(awake ? 1 : 0)}{(gc != _lastGc ? " GC" : "")}");
                _lastGc = gc;
                // 命火：エリアの戦いの間（使徒の広場より前）だけ量を集める。乱れは 0 → 1 以上になってから 0 に戻るまでの秒。
                if (_flame != null)
                {
                    if (_encounter.MusouArea.Area < _encounter.MusouArea.BossArea) FlameSamples.Add(_flame.Flame.CurrentValue);
                    int u = _flame.Unrest.CurrentValue;
                    if (u > 0 && _unrestSince < 0f) _unrestSince = now;
                    else if (u == 0 && _unrestSince >= 0f) { UnrestSpans.Add(now - _unrestSince); _unrestSince = -1f; }
                }
            }
            var route = UnityEngine.Object.FindFirstObjectByType<MusouRouteView>();
            int plaza = route != null ? route.CurrentPlaza : -1;
            if (now - _lastRow >= 1f)
            {
                _lastRow = now;
                float t = measuring ? now - _engagedAt : -(now - _start);
                Rows.AppendLine($"{t:0}\t{kills}\t{alive}\t{onscreen}\t{near}\t{mid}\t{far}\t{engaged}\t{attacking}\t{(awake ? 1 : 0)}\t{dtMs:0.0}\t{plaza}\t{_encounter.MusouArea.Area}\t{_encounter.MusouArea.Remaining(kills)}\t{(_flame != null ? _flame.Flame.CurrentValue * 100f : -1f):0}\t{(_flame != null ? _flame.Unrest.CurrentValue : -1)}");
            }

            // 終わりの判定
            if (measuring && now - _engagedAt >= _seconds) { Stop("time"); return; }
            // 使徒を倒した時刻（聖骸の門が開く）を記録し、聖骸まで続ける。終わりは時間の上限か、聖骸の撃破（章の結末で操作が止まる）。
            if (_apostleDownAt < 0f && _apostleAt > 0f && _encounter.BossUnlocked.CurrentValue) _apostleDownAt = now;

            Drive(me, nearest, best, models, views, route, kills, generalActive, now);
        }

        static void Drive(Vector3 me, int nearest, float dist, GruntModel[] models, GruntView[] views, MusouRouteView route, int kills, bool generalActive, float now)
        {
            _frame++;
            // 倒れている間：やり直しの画面が出たら ✕ で決定する（1 秒ごとに一瞬押す）。
            if (_wasDead)
            {
                var retry = new GamepadState();
                if ((now % 1f) < 0.15f) retry = retry.WithButton(GamepadButton.South);
                InputSystem.QueueStateEvent(_pad, retry);
                return;
            }
            Vector3 goal;
            bool fight = nearest >= 0 && dist < 30f;
            // 通しの時：先の霧が晴れていれば戦うより進む（敵は常に追ってくるので、戦い続けると先へ進まない）。
            // 進む間も 4m 以内の敵には □ を振る。最後の通過点（聖骸の前）に着いたら戦う。
            bool advance = false;
            if (_mode == Mode.FullRun && _waypoint + 1 < _activeWaypoints.Length)
            {
                int need = (int)_activeWaypoints[_waypoint + 1].y;
                bool atPlaza = need > 0 && (int)_activeWaypoints[_waypoint].y < need; // 次の点から先の広場へ入る
                advance = _encounter.MusouArea.CanEnter(need, _encounter.BossUnlocked.CurrentValue) || !atPlaza;
                // 使徒と戦っている間は進まない。
                if (generalActive) advance = false;
            }
            if (advance && !(fight && dist < 4f)) fight = false;
            if (fight) goal = views[nearest].Position;
            else
            {
                // 道の通過点を順にたどる（直線で広場へ向かうと崖・岩に当たるため）。次の点が閉じた霧の先なら手前で待つ。
                var w = _activeWaypoints[_waypoint];
                if (new Vector2(w.x - me.x, w.z - me.z).sqrMagnitude < 16f && _waypoint + 1 < _activeWaypoints.Length)
                {
                    int need = (int)_activeWaypoints[_waypoint + 1].y;
                    bool limit = _mode == Mode.Plaza1 && need > 0;
                    if (!limit && _encounter.MusouArea.CanEnter(need, _encounter.BossUnlocked.CurrentValue)) _waypoint++;
                }
                w = _activeWaypoints[_waypoint];
                goal = new Vector3(w.x, me.y, w.z);
            }
            Vector3 dir = goal - me; dir.y = 0f;
            // 引っかかり：2 秒で 0.6m 未満しか動けていなければ、1 秒だけ横へ逃げつつ跳ぶ。
            if (now >= _stuckCheck)
            {
                bool wantMove = !fight || dist > 3f;
                if (wantMove && (me - _stuckFrom).sqrMagnitude < 0.36f)
                {
                    _escapeDir = Quaternion.Euler(0f, (_frame & 1) == 0 ? 90f : -90f, 0f) * dir.normalized;
                    _escapeUntil = now + 1f;
                }
                _stuckFrom = me;
                _stuckCheck = now + 2f;
            }
            bool escaping = now < _escapeUntil;
            if (escaping) dir = _escapeDir;

            Vector2 stick = Vector2.zero;
            var cam = Camera.main;
            if (cam != null && dir.sqrMagnitude > 0.01f)
            {
                Vector3 f = cam.transform.forward; f.y = 0f; f.Normalize();
                Vector3 r = cam.transform.right; r.y = 0f; r.Normalize();
                Vector3 n = dir.normalized;
                stick = new Vector2(Vector3.Dot(n, r), Vector3.Dot(n, f));
                if (stick.sqrMagnitude > 1e-4f) stick.Normalize();
                if (fight && dist < 3f && !escaping) stick *= 0.3f; // 間合いの中では向きだけ合わせる
            }
            // □：近い敵がいる時は 3 フレーム押して 3 フレーム離す連打。R1：1.5 秒ごとに一瞬押す（溜まっていれば覚醒）。
            bool attack = (fight && dist < 7f || nearest >= 0 && dist < 4f) && (_frame / 3) % 2 == 0;
            // 回避：3.5m 以内の敵が振りかぶったら ○（1.2 秒に 1 回）。回復薬：体力が 4 割を切ったら十字キー下（3 秒に 1 回）。
            bool evade = _threat && now >= _evadeReady;
            if (evade) _evadeReady = now + 1.2f;
            var health = _scope.Container.Resolve<PlayerHealthModel>();
            _maxHp = Mathf.Max(_maxHp, health.Hp.CurrentValue);
            if (_keepHp && health.Hp.CurrentValue < _maxHp)
                Field<ReactiveProperty<float>>(health, "_hp").Value = _maxHp;
            bool potion = health.Hp.CurrentValue < _maxHp * 0.4f && now >= _potionReady;
            if (potion) _potionReady = now + 3f;
            bool r1 = fight && ((int)(now / 1.5f) % 2 == 0) && (now % 1.5f) < 0.1f;
            bool jump = escaping && (_frame / 10) % 2 == 0;
            var state = new GamepadState { leftStick = stick };
            if (attack) state = state.WithButton(GamepadButton.West);
            if (r1) state = state.WithButton(GamepadButton.RightShoulder);
            if (jump) state = state.WithButton(GamepadButton.South);
            if (evade) state = state.WithButton(GamepadButton.East);
            if (potion) state = state.WithButton(GamepadButton.DpadDown);
            InputSystem.QueueStateEvent(_pad, state);
        }

        static void Release()
        {
            if (_pad != null) InputSystem.QueueStateEvent(_pad, new GamepadState());
        }

        static float Avg(List<float> l) { if (l.Count == 0) return 0f; float s = 0f; foreach (var v in l) s += v; return s / l.Count; }
        static float Max(List<float> l) { float m = 0f; foreach (var v in l) m = Mathf.Max(m, v); return m; }
        static float Pct(List<float> l, float p)
        {
            if (l.Count == 0) return 0f;
            var c = new List<float>(l); c.Sort();
            return c[Mathf.Clamp(Mathf.RoundToInt(p * (c.Count - 1)), 0, c.Count - 1)];
        }

        public static string LastSummary { get; private set; } = "";

        public static void Stop(string reason)
        {
            if (!_running) return;
            _running = false;
            EditorApplication.update -= Tick;
            _hitSub?.Dispose(); _hitSub = null;
            _musouSub?.Dispose(); _musouSub = null;
            if (_pad != null) { InputSystem.RemoveDevice(_pad); _pad = null; }
            if (Status == "running")
            {
                Application.runInBackground = _savedRunInBackground;
                EditorPrefs.SetBool(TinkerTinker.CombatFx.CombatFxDirector.MuteRumblePrefKey, _savedMute);
                InputSystem.settings.backgroundBehavior = _savedBackground;
            }
            if (_wasAwake && _encounter != null) AwakeKills.Add(_encounter.Kills.CurrentValue - _awakeKillsStart);

            var sb = new StringBuilder();
            sb.AppendLine($"# MusouPaceProbe {_label} mode={_mode}{(_keepHp ? " keepHp(debug)" : "")} reason={reason} {DateTime.Now:yyyy-MM-dd HH:mm}");
            if (_encounter != null && _engagedAt >= 0f)
            {
                float now = Time.realtimeSinceStartup;
                float mins = (now - _engagedAt) / 60f;
                int k = _encounter.Kills.CurrentValue - _engagedKills;
                sb.AppendLine($"measured {(now - _engagedAt):0}s kills {k} => {k / Mathf.Max(0.01f, mins):0.0}/min");
                if (_apostleDownAt > 0f) sb.AppendLine($"apostle defeated (boss gate open) at {(_apostleDownAt - _engagedAt):0}s after engage");
                if (_apostleAt > 0f) sb.AppendLine($"apostle appeared at {(_apostleAt - _engagedAt):0}s after engage ({(_apostleAt - _start):0}s after probe start)");
                sb.AppendLine($"deaths {_deaths}, warps (respawn/fall) {_warps}");
                sb.AppendLine($"max alive {_maxAlive}, max engaged {_maxEngaged}, max attacking at once {_maxAttacking}");
                sb.AppendLine($"popup core range {(Popups.Count > 0 ? _minPopup : 0):0}..{_maxPopup:0}, median {Pct(Popups, 0.5f):0}, p90 {Pct(Popups, 0.9f):0} (n={Popups.Count})");
                sb.AppendLine($"awakenings {AwakeKills.Count}: kills each [{string.Join(",", AwakeKills)}]");
                sb.AppendLine($"frame all avg {Avg(FrameMs):0.00}ms max {Max(FrameMs):0.00} p99 {Pct(FrameMs, 0.99f):0.00} (n={FrameMs.Count})");
                if (FlameSamples.Count > 0)
                {
                    int inBand = 0; foreach (var f in FlameSamples) if (f >= 0.4f && f <= 0.8f) inBand++;
                    sb.AppendLine($"flame (areas) median {Pct(FlameSamples, 0.5f) * 100f:0}% p10 {Pct(FlameSamples, 0.1f) * 100f:0}% p90 {Pct(FlameSamples, 0.9f) * 100f:0}%, in 40-80% {100f * inBand / FlameSamples.Count:0}% of frames");
                }
                sb.AppendLine($"unrest spans (hit -> calm) n={UnrestSpans.Count} median {Pct(UnrestSpans, 0.5f):0.0}s min {(UnrestSpans.Count > 0 ? Pct(UnrestSpans, 0f) : 0f):0.0}s{(_unrestSince >= 0f ? " (still unrested at end)" : "")}");
                sb.AppendLine($"spikes >16ms: {Spikes.Count}{(Spikes.Count > 0 ? "\n  " + string.Join("\n  ", Spikes) : "")}");
                sb.AppendLine($"frame 50+ alive avg {Avg(CrowdFrameMs):0.00} max {Max(CrowdFrameMs):0.00} (n={CrowdFrameMs.Count}); 50+ & awake avg {Avg(AwakenFrameMs):0.00} max {Max(AwakenFrameMs):0.00} (n={AwakenFrameMs.Count})");
            }
            LastSummary = sb.ToString();
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Captures", "musou_v3"));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, $"pace_{_label}.txt"), sb + "\n" + Rows);
            Status = "done: " + reason;
            Debug.Log("[MusouPaceProbe]\n" + sb);
        }
    }
}

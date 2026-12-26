using System;
using System.Collections.Generic;
using R3;

namespace TinkerTinker.Grunt
{
    /// <summary>拠点の出来事の種類。</summary>
    public enum BaseCampEventKind
    {
        CommanderAppeared, // 拠点兵長が現れた
        Captured,          // 制圧した
        TideReceded,       // 潮の拠点：潮が引いて楔が水から出た（守りが崩れる）
        TideReturned,      // 潮の拠点：潮が戻って楔がまた水に浸かった
        BeaconLit,         // 狼煙の拠点：狼煙台に火が入った（壊さないと増援）
        BeaconDestroyed,   // 狼煙の拠点：狼煙台を壊した
        BeaconRaised,      // 狼煙の拠点：狼煙が上がった（増援）
        FogLifted,         // 霧の拠点：灯籠の光が楔に届いた（守りが崩れる）
        FogReturned,       // 霧の拠点：楔がまた霧に覆われた
        FogGuarded,        // 霧の拠点：霧に守られたまま初めて踏み込んだ（灯籠を灯せと知らせる）
        SealBroken,        // 封印の拠点：封石の機構を解いた（守りが崩れる）
        SealGuarded,       // 封印の拠点：封印に守られたまま初めて踏み込んだ（高みの封石を解けと知らせる）
        StormSurge,        // 嵐の拠点：嵐の目が近づいて守備隊が雷をまとった
    }

    /// <summary>拠点の出来事 1 回分（HUD・知らせ・音へ流す）。</summary>
    public readonly struct BaseCampEvent
    {
        public readonly BaseCampEventKind Kind;
        public readonly int Index;
        public readonly string Name;
        public readonly UnityEngine.Vector3 Position;

        public BaseCampEvent(BaseCampEventKind kind, int index, string name, UnityEngine.Vector3 position)
        {
            Kind = kind;
            Index = index;
            Name = name;
            Position = position;
        }
    }

    /// <summary>武将（中ボス）の出来事の種類。</summary>
    public enum GeneralEventKind
    {
        Appeared, // 現れた（平原の中央へ降り立った）
        Defeated, // 討ち取った
        Retreated, // 戦いが取りやめになった（プレイヤーが倒れて灯火台から復活し、武将が登場前に戻った）
    }

    /// <summary>武将の出来事 1 回分（知らせ・群れへ流す）。</summary>
    public readonly struct GeneralEvent
    {
        public readonly GeneralEventKind Kind;
        public readonly string Name;
        public readonly UnityEngine.Vector3 Position;

        public GeneralEvent(GeneralEventKind kind, string name, UnityEngine.Vector3 position)
        {
            Kind = kind;
            Name = name;
            Position = position;
        }
    }

    /// <summary>HUD に出す拠点 1 つの様子。</summary>
    public readonly struct BaseCampStatus
    {
        public readonly string Name;
        public readonly BaseCampState State;
        public readonly int KillsRemaining;
        /// <summary>見つけたか（見つけるまで HUD に残りの敵の数などを出さない。拠点がいくつあるかは最初から分かる）。</summary>
        public readonly bool Discovered;
        /// <summary>拠点の決まりの今の様子（「潮が澱の柱を守る」「狼煙まで 12 秒」など。無ければ null）。HUD の行に添える。</summary>
        public readonly string Note;

        public BaseCampStatus(string name, BaseCampState state, int killsRemaining, bool discovered = false, string note = null)
        {
            Name = name;
            State = state;
            KillsRemaining = killsRemaining;
            Discovered = discovered;
            Note = note;
        }
    }

    /// <summary>
    /// 戦いの進み具合（純粋 C#・VContainer の Singleton）：雑魚の撃破数・拠点の制圧・ボスへの道が開いたか。
    ///
    /// 流れは「平原の拠点を全部制圧する → 北の丘のボス部屋の門が開く → ボス戦」。
    /// 拠点が 1 つも無いシーンでは旧来の「撃破数が規定数（Quota）に届いたら開く」。
    /// 雑魚の群れ（GruntHordePresenter）が書き、ボス（子スコープの BossPresenter）・HUD・知らせ・音が購読する。
    /// 親子のスコープで同じものを使うので Singleton で登録する（BossHudModel・CombatEventHub と同じ理由）。
    /// </summary>
    /// <summary>部隊の出来事の種類。</summary>
    public enum SquadEventKind
    {
        Wave,    // 次の波が現れた（2 波目以降）
        Cleared, // 倒しきった
    }

    /// <summary>部隊の出来事 1 回分（水門の防衛など、部隊の結果を待つ仕掛けが受け取る）。</summary>
    public readonly struct SquadEvent
    {
        public readonly GruntSquad Squad;
        public readonly SquadEventKind Kind;
        public readonly int Wave;
        public readonly int WaveCount;

        public SquadEvent(GruntSquad squad, SquadEventKind kind, int wave, int waveCount)
        {
            Squad = squad;
            Kind = kind;
            Wave = wave;
            WaveCount = waveCount;
        }
    }

    /// <summary>第1章の試作の期限と、二つの目的の進行を保持する。敵の配置や表示は持たない。</summary>
    public sealed class MusouBattlefield
    {
        public const float StartDelay = 30f;
        public const float DefenseDuration = 180f;
        public const int DefenseQuota = 4;
        float _elapsed;

        public bool Started { get; private set; }
        public bool BeaconSaved { get; private set; }
        public bool BeaconLost { get; private set; }
        public bool GateClosed { get; private set; }
        public bool GateOverrun => Started && !GateClosed && _elapsed >= StartDelay + DefenseDuration;
        public int DefeatedAttackers { get; private set; }
        public bool Defending => Started && !BeaconSaved && !BeaconLost;
        public float Remaining => System.Math.Max(0f, StartDelay + DefenseDuration - _elapsed);

        public void Tick(float seconds)
        {
            _elapsed += System.Math.Max(0f, seconds);
            Started = _elapsed >= StartDelay;
            if (Defending && Remaining <= 0f) BeaconLost = true;
        }

        public void DefeatAttacker()
        {
            if (!Defending) return;
            BeaconSaved = ++DefeatedAttackers >= DefenseQuota;
        }

        public void DefeatGateGuard()
        {
            if (Started) GateClosed = true;
        }
    }

    public sealed class EncounterModel : IDisposable
    {
        readonly ReactiveProperty<int> _kills = new(0);
        readonly ReactiveProperty<string> _musouObjective = new(null);
        readonly Subject<string> _musouNotices = new();
        readonly Subject<Unit> _musouCaptainDefeated = new();
        public Observable<Unit> MusouCaptainDefeated => _musouCaptainDefeated;
        public void ReportMusouCaptainDefeated() => _musouCaptainDefeated.OnNext(Unit.Default);
        public ReadOnlyReactiveProperty<string> MusouObjective => _musouObjective;
        public Observable<string> MusouNotices => _musouNotices;
        public MusouBattlefield MusouBattle { get; private set; }
        public bool MusouRun { get; private set; }
        /// <summary>使徒を呼んでよいか（使徒の広場＝エリア制のボスに入った）。群れの Presenter が書き、ボスの Presenter が読む。</summary>
        public bool MusouApostleReady { get; set; }
        /// <summary>無双：今のエリアがラストラッシュ（残り MusouRunRules.LastRushRemaining 体以下）中か。GruntHordePresenter が毎フレーム書く。曲・画面の縁の赤い脈打ちが読む。</summary>
        public bool MusouLastRush { get; set; }
        /// <summary>エリア制の進み具合（第 1 章の無双）。</summary>
        public MusouAreaProgress MusouArea { get; } = new MusouAreaProgress();
        readonly ReactiveProperty<int> _musouAreaVersion = new(0);
        /// <summary>エリア・片付け・残り数が変わるたびに増える（HUD の描き直しの合図）。</summary>
        public ReadOnlyReactiveProperty<int> MusouAreaVersion => _musouAreaVersion;
        public void BumpMusouArea() => _musouAreaVersion.Value++;
        /// <summary>倒れた時の復活先（今のエリアの入口）。無ければ灯火台から（今までどおり）。</summary>
        public UnityEngine.Vector3? MusouRespawnPoint { get; set; }
        public UnityEngine.Vector3 MusouRespawnForward { get; set; } = UnityEngine.Vector3.forward;
        /// <summary>今いる無双の広場の番号（0 始まり、MusouRouteView.CurrentPlaza の写し）。音の監督が BGM を選ぶのに使う（View を直接見ないため）。</summary>
        public int MusouPlaza { get; set; }
        public MusouAwakening Awakening { get; } = new MusouAwakening();
        public UnityEngine.Vector3? MusouCaptainPosition { get; set; }
        public void EnableMusouRun() => MusouRun = true;
        public UnityEngine.Vector3 MusouBeacon { get; private set; }
        public UnityEngine.Vector3 MusouGate { get; private set; }

        public void StartMusouBattle(UnityEngine.Vector3 beacon, UnityEngine.Vector3 gate)
        {
            MusouBattle = new MusouBattlefield();
            MusouBeacon = beacon;
            MusouGate = gate;
            _musouObjective.Value = null;
        }

        public void SetMusouObjective(string text) => _musouObjective.Value = text;
        public void ReportMusouNotice(string text) => _musouNotices.OnNext(text);
        readonly ReactiveProperty<bool> _bossUnlocked = new(true);
        readonly ReactiveProperty<int> _quota = new(0);
        readonly ReactiveProperty<bool> _engaged = new(false);
        readonly ReactiveProperty<int> _basesCaptured = new(0);
        readonly ReactiveProperty<int> _basesTotal = new(0);
        readonly ReactiveProperty<int> _basesVersion = new(0); // 拠点の様子が変わるたびに増える（HUD の描き直しの合図）
        readonly Subject<BaseCampEvent> _baseEvents = new();
        readonly Subject<GeneralEvent> _generalEvents = new();
        readonly Subject<GruntSquad> _squadTriggers = new();
        readonly Subject<SquadEvent> _squadEvents = new();

        /// <summary>
        /// 合図で出る部隊（GruntSquad.ManualTrigger）を出してほしい、という要求。水門の防衛などの仕掛け（GameFlowPresenter）が流し、
        /// 群れ（GruntHordePresenter）が受けて部隊を出す。両者は互いを知らない（同じ Singleton のこのモデルを介す）。
        /// </summary>
        public Observable<GruntSquad> SquadTriggers => _squadTriggers;
        public void TriggerSquad(GruntSquad squad) { if (squad != null) _squadTriggers.OnNext(squad); }

        /// <summary>部隊の次の波・倒しきった（群れが流す）。</summary>
        public Observable<SquadEvent> SquadEvents => _squadEvents;
        public void ReportSquad(in SquadEvent e) => _squadEvents.OnNext(e);

        /// <summary>武将（中ボス）が現れた・討ち取った。</summary>
        public Observable<GeneralEvent> GeneralEvents => _generalEvents;

        /// <summary>武将の出来事を知らせる（武将のボスの Presenter が流す）。</summary>
        public void ReportGeneral(GeneralEventKind kind, string name, UnityEngine.Vector3 position)
        {
            if (MusouRun && kind == GeneralEventKind.Defeated) _bossUnlocked.Value = true;
            _generalEvents.OnNext(new GeneralEvent(kind, name, position));
        }
        readonly List<BaseCampStatus> _bases = new();

        /// <summary>雑魚の群れとの戦いが始まったか（プレイヤーが平原に入った）。HUD の表示はこれ以降に出す。</summary>
        public ReadOnlyReactiveProperty<bool> Engaged => _engaged;

        /// <summary>雑魚の群れとの戦いが始まった（群れが知らせる）。</summary>
        public void Engage() => _engaged.Value = true;

        public ReadOnlyReactiveProperty<int> Kills => _kills;
        public ReadOnlyReactiveProperty<bool> BossUnlocked => _bossUnlocked;
        /// <summary>規定数（購読できるように ReactiveProperty。HUD と群れの Start の順番に関係なく表示が合う）。</summary>
        public ReadOnlyReactiveProperty<int> QuotaProperty => _quota;
        public int Quota => _quota.Value;

        /// <summary>制圧した拠点の数 / 拠点の総数（0 なら拠点なし＝撃破数の規定数で開く）。</summary>
        public ReadOnlyReactiveProperty<int> BasesCaptured => _basesCaptured;
        public ReadOnlyReactiveProperty<int> BasesTotal => _basesTotal;
        /// <summary>拠点の様子（名前・状態・兵長まであと何体）が変わった合図。値は通し番号。</summary>
        public ReadOnlyReactiveProperty<int> BasesVersion => _basesVersion;
        public IReadOnlyList<BaseCampStatus> Bases => _bases;
        /// <summary>拠点兵長が現れた・制圧した。</summary>
        public Observable<BaseCampEvent> BaseEvents => _baseEvents;

        /// <summary>
        /// 戦いを始める。baseNames が空でなければ拠点の制圧で門が開く（quota は無視）。
        /// 拠点が無ければ撃破数 quota で開く（0 なら最初から開いている）。
        /// </summary>
        public void Begin(int quota, IReadOnlyList<string> baseNames = null)
        {
            _kills.Value = 0;
            _bases.Clear();
            if (baseNames != null)
                foreach (var n in baseNames) _bases.Add(new BaseCampStatus(n, BaseCampState.Hostile, 0));
            _basesTotal.Value = _bases.Count;
            _basesCaptured.Value = 0;
            _quota.Value = _bases.Count > 0 ? 0 : Math.Max(0, quota);
            _bossUnlocked.Value = _bases.Count == 0 && _quota.Value == 0;
            _basesVersion.Value++;
        }

        public void AddKill()
        {
            _kills.Value++;
            if (!_bossUnlocked.Value && _bases.Count == 0 && _kills.Value >= Quota) _bossUnlocked.Value = true;
        }

        readonly Dictionary<int, UnityEngine.Vector3> _basePositions = new();

        /// <summary>拠点の位置を覚える（群れの Start が渡す。「次の拠点」を決めるのに使う）。</summary>
        public void SetBasePosition(int index, UnityEngine.Vector3 position) => _basePositions[index] = position;

        /// <summary>
        /// 2026-11-15 試遊2：from にいちばん近い未制圧の拠点の番号（水平距離）。位置が不明な拠点は番号順で最後に回す。無ければ -1。
        /// 拠点を制圧した直後の「次の拠点：◯◯」の知らせに使う。
        /// </summary>
        public int NextBaseIndex(UnityEngine.Vector3 from)
        {
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < _bases.Count; i++)
            {
                if (_bases[i].State == BaseCampState.Captured) continue;
                float d = float.MaxValue / 2f;
                if (_basePositions.TryGetValue(i, out var p)) { var v = p - from; v.y = 0f; d = v.sqrMagnitude; }
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        /// <summary>拠点 index の様子を書き換える（群れが毎回呼ぶ。変わった時だけ HUD へ知らせる）。</summary>
        public void SetBaseStatus(int index, BaseCampState state, int killsRemaining, string note = null)
        {
            if (index < 0 || index >= _bases.Count) return;
            var old = _bases[index];
            if (old.State == state && old.KillsRemaining == killsRemaining && old.Note == note) return;
            // 兵長が出た・制圧した拠点は、そこで戦っている＝見つけている。
            bool discovered = old.Discovered || state != BaseCampState.Hostile;
            _bases[index] = new BaseCampStatus(old.Name, state, killsRemaining, discovered, note);
            _basesVersion.Value++;
        }

        /// <summary>拠点 index を見つけた（道しるべが「近くまで行った／見えたエリアの中にある」と判断した時に呼ぶ）。</summary>
        public void MarkBaseDiscovered(int index)
        {
            if (index < 0 || index >= _bases.Count || _bases[index].Discovered) return;
            var old = _bases[index];
            _bases[index] = new BaseCampStatus(old.Name, old.State, old.KillsRemaining, true, old.Note);
            _basesVersion.Value++;
        }

        /// <summary>拠点の決まりの出来事（潮が引いた・狼煙台に火が入った など）を知らせる。</summary>
        public void ReportBaseEvent(BaseCampEventKind kind, int index, UnityEngine.Vector3 position)
        {
            if (index < 0 || index >= _bases.Count) return;
            _baseEvents.OnNext(new BaseCampEvent(kind, index, _bases[index].Name, position));
        }

        /// <summary>拠点兵長が現れた。</summary>
        public void ReportCommanderAppeared(int index, UnityEngine.Vector3 position)
        {
            if (index < 0 || index >= _bases.Count) return;
            _baseEvents.OnNext(new BaseCampEvent(BaseCampEventKind.CommanderAppeared, index, _bases[index].Name, position));
        }

        /// <summary>拠点を制圧した。全部制圧したらボスへの道が開く。</summary>
        public void ReportCaptured(int index, UnityEngine.Vector3 position)
        {
            if (index < 0 || index >= _bases.Count) return;
            SetBaseStatus(index, BaseCampState.Captured, 0);
            int captured = 0;
            foreach (var b in _bases) if (b.State == BaseCampState.Captured) captured++;
            _basesCaptured.Value = captured;
            _baseEvents.OnNext(new BaseCampEvent(BaseCampEventKind.Captured, index, _bases[index].Name, position));
            if (!MusouRun && captured >= _bases.Count) _bossUnlocked.Value = true;
        }

        public void Dispose()
        {
            _kills.Dispose();
            _musouObjective.Dispose();
            _musouNotices.Dispose();
            _musouCaptainDefeated.Dispose();
            _bossUnlocked.Dispose();
            _quota.Dispose();
            _engaged.Dispose();
            _basesCaptured.Dispose();
            _basesTotal.Dispose();
            _basesVersion.Dispose();
            _baseEvents.Dispose();
            _generalEvents.Dispose();
            _squadTriggers.Dispose();
            _squadEvents.Dispose();
        }
    }
}

using System;

namespace TinkerTinker.Grunt
{
    /// <summary>覚醒の残り時間と終わり際の光の強さ。</summary>
    public sealed class MusouAwakening
    {
        public float Remaining { get; private set; }
        public bool Active => Remaining > 0f;
        public float Glow => Math.Min(1f, Remaining / MusouRunRules.AwakeningFadeSeconds);
        /// <summary>覚醒中の □ 長押し連射ヒットで溜まる「剣嵐」必殺チャージ（0..1）。1.0 で △ 解放可能。</summary>
        public float StormCharge { get; private set; }
        public bool StormReady => Active && StormCharge >= 1f;
        public void AddStormCharge(float amount)
        {
            if (!Active || amount <= 0f) return;
            StormCharge = Math.Min(1f, StormCharge + amount);
        }
        public void ConsumeStormCharge() => StormCharge = 0f;
        /// <param name="bonusSeconds">祝福「名残火」で足す秒。撃破で伸びる上限も同じだけ上がる。</param>
        public bool Start(bool charged, float bonusSeconds = 0f)
        {
            if (!charged || Active) return false;
            _extension = 0f;
            StormCharge = 0f;
            _bonus = Math.Max(0f, bonusSeconds);
            Remaining = MusouRunRules.AwakeningSeconds + _bonus;
            return true;
        }
        float _bonus;
        public void Tick(float seconds)
        {
            Remaining = Math.Max(0f, Remaining - Math.Max(0f, seconds));
            if (Remaining <= 0f) StormCharge = 0f;
        }
        float _extension;
        public void AddKills(int count, float extraPerKill = 0f, float extraMax = 0f)
        {
            if (!Active || count <= 0) return;
            // 基本時間からの伸び上限（不滅の覚醒があれば最大 +extraMax 秒まで延長）。
            float maxExt = MusouRunRules.AwakeningMaximum - MusouRunRules.AwakeningSeconds + Math.Max(0f, extraMax);
            float perKill = MusouRunRules.AwakeningKillExtension + Math.Max(0f, extraPerKill);
            float added = Math.Max(0f, Math.Min(maxExt - _extension, count * perKill));
            _extension += added;
            Remaining += added;
        }
        public void Stop() { Remaining = 0f; StormCharge = 0f; }
    }

    /// <summary>
    /// 覚醒の灯の刃の出入り（純粋 C#・テスト）。刃ごとに「輪へ戻り終える時刻」を持ち、その時刻を過ぎていれば輪にある（撃てる）。
    /// </summary>
    public sealed class AwakeningBlades
    {
        readonly float[] _readyAt = new float[MusouRunRules.AwakeningBladeCount];
        public void Reset(float now) { for (int i = 0; i < _readyAt.Length; i++) _readyAt[i] = now; }
        public float ReadyAt(int slot) => _readyAt[slot];
        public int ReadyCount(float now)
        {
            int n = 0;
            foreach (var t in _readyAt) if (t <= now) n++;
            return n;
        }

        /// <summary>
        /// 輪にある刃を 1 本使う（back＝戻り終える時刻）。無ければ -1。
        /// 一番長く輪で待っている刃を選ぶ（戻ったばかりの同じ刃ばかり飛ぶと、輪の残りが止まって見えるため。連射で輪が順に回る）。
        /// </summary>
        public int TakeOne(float now, float back)
        {
            int best = -1;
            for (int i = 0; i < _readyAt.Length; i++)
                if (_readyAt[i] <= now && (best < 0 || _readyAt[i] < _readyAt[best])) best = i;
            if (best >= 0) _readyAt[best] = back;
            return best;
        }

        /// <summary>輪にある刃を全部使う。k 本目は now + outSec + step×(k+1) に戻り終える（1 本ずつ戻る）。使った数を返す。</summary>
        public int TakeAll(float now, float outSec, float step, System.Collections.Generic.List<int> slots)
        {
            slots.Clear();
            for (int i = 0; i < _readyAt.Length; i++)
            {
                if (_readyAt[i] > now) continue;
                slots.Add(i);
                _readyAt[i] = now + outSec + step * slots.Count;
            }
            return slots.Count;
        }
    }

    /// <summary>隊長の出現間隔と退場期限。時間は戦闘中にだけ渡す。</summary>
    public sealed class MusouCaptainClock
    {
        float _untilSpawn = MusouRunRules.CaptainInterval;
        float _untilLeave;
        public bool Ready => _untilSpawn <= 0f;
        public bool Expired => _untilLeave <= 0f;
        public void Tick(float dt)
        {
            float elapsed = Math.Max(0f, dt);
            _untilSpawn -= elapsed;
            _untilLeave -= elapsed;
        }
        public void CallNow() => _untilSpawn = 0f;

        public void Spawned()
        {
            _untilSpawn = MusouRunRules.CaptainInterval;
            _untilLeave = MusouRunRules.CaptainLifetime;
        }
    }

    /// <summary>
    /// 章ごとの無双ルート定義（純粋 C#・不変データ）。
    ///
    /// 【なぜ純粋 C# で持つか】MusouAreaProgress や EditMode テストが UnityEngine の ScriptableObject や
    /// シーンに依存せず、任意のエリア数（3 エリア章・4 エリア章）と広場座標を検証できるようにするため。
    /// 広場の並びは常に [エリア 0 .. AreaCount-1, 使徒の広場 (BossArea), 聖骸 (BossArea + 1)]。
    /// </summary>
    public sealed class MusouChapterLayout
    {
        readonly int[] _areaKills;
        readonly (float X, float Z)[] _plazas;
        readonly int _wavePlaza;

        public MusouChapterLayout(int[] areaKills, (float X, float Z)[] plazas, int wavePlaza)
        {
            if (areaKills == null || areaKills.Length == 0)
                throw new ArgumentException("エリアの撃破目標が 1 つもありません。", nameof(areaKills));
            if (plazas == null || plazas.Length < areaKills.Length + 2)
                throw new ArgumentException("広場の数はエリア数 + 2（使徒・聖骸）以上が必要です。", nameof(plazas));
            _areaKills = (int[])areaKills.Clone();
            _plazas = ((float X, float Z)[])plazas.Clone();
            // 大群の波の広場は 0..AreaCount-1 の範囲に収める。
            _wavePlaza = Math.Max(0, Math.Min(_areaKills.Length - 1, wavePlaza));
        }

        /// <summary>第 1 章（Dev.unity）の既定レイアウト。既存の数値・座標をそのまま保持する。</summary>
        public static readonly MusouChapterLayout Chapter1 = new MusouChapterLayout(
            new[] { 100, 120, 130, 150 },
            new[] { (60f, -22f), (-2f, -18f), (-59f, 2f), (-61f, 46f), (-42f, 55f), (0f, 62f) },
            wavePlaza: 3);

        public int AreaCount => _areaKills.Length;
        public int BossArea => _areaKills.Length;
        public int PlazaCount => _plazas.Length;
        public int WavePlaza => _wavePlaza;

        public int AreaTarget(int area) => area >= 0 && area < _areaKills.Length ? _areaKills[area] : 0;
        public (float X, float Z) PlazaAt(int index) => _plazas[Math.Max(0, Math.Min(_plazas.Length - 1, index))];

        /// <summary>次に向かう広場の番号（無ければ -1）。今いる広場の 1 つ先。</summary>
        public int NextPlaza(int currentPlaza) => currentPlaza + 1 < _plazas.Length ? currentPlaza + 1 : -1;

        /// <summary>広場の呼び名（方角の帯・道しるべの文字）。0〜AreaCount-1＝エリア 1〜、BossArea＝使徒の広場、その先＝聖骸。</summary>
        public string PlazaLabel(int index) =>
            index < AreaCount ? $"エリア {index + 1}" : index == BossArea ? "使徒の広場" : "聖骸";

        /// <summary>
        /// 戦場の段階（0〜3）をエリアから決める。大群の波の広場（WavePlaza）は必ず最大の段階 3 にし、
        /// 使徒の広場・聖骸は使徒と戦えるよう一段軽く（段階 2）する。
        /// 4 エリア章（WavePlaza=3）では 0→0, 1→1, 2→2, 3→3, Boss→2 となり第 1 章と完全一致する。
        /// </summary>
        public int StageOfArea(int area)
        {
            if (area <= 0) return 0;
            if (area >= AreaCount) return 2;
            if (area == _wavePlaza) return 3;
            return Math.Min(area, 2);
        }

        /// <summary>今のエリアがラストラッシュ（残り 1〜LastRushRemaining 体）中か。</summary>
        public bool IsLastRush(int area, int remaining) =>
            area >= 0 && area < AreaCount && remaining > 0 && remaining <= MusouRunRules.LastRushRemaining;
    }

    /// <summary>
    /// 無双のエリアの進み具合（純粋 C#。EncounterModel が持ち、群れの Presenter が毎フレーム進める）。
    ///
    /// 【なぜ累計でなくエリアごとか】「残り 500 体」の一つの大きな数は先が見えずだれた（2026-12-05 試遊）。
    /// エリアごとに近い目標を見せ、片付けたら門が開いて次へ、を繰り返す。
    /// 【死んだ時】そのエリアの入口から、そのエリアの撃破を 0 からやり直す（片付けたエリアは片付いたまま）。
    /// 【章ごとのデータ化】既定は第 1 章（MusouChapterLayout.Chapter1）。Configure で任意の章のレイアウトへ差し替える。
    /// </summary>
    public sealed class MusouAreaProgress
    {
        MusouChapterLayout _layout;
        int _startKills;
        float _sinceClear = float.PositiveInfinity;

        public MusouAreaProgress(MusouChapterLayout layout = null)
        {
            _layout = layout ?? MusouChapterLayout.Chapter1;
        }

        /// <summary>今使っている章のレイアウト。</summary>
        public MusouChapterLayout Layout => _layout;
        public int AreaCount => _layout.AreaCount;
        public int BossArea => _layout.BossArea;
        public int PlazaCount => _layout.PlazaCount;
        public int WavePlaza => _layout.WavePlaza;

        /// <summary>章のレイアウトを差し替えて進行を初期化する（シーン開始時に GruntHordePresenter が呼ぶ）。</summary>
        public void Configure(MusouChapterLayout layout)
        {
            _layout = layout ?? MusouChapterLayout.Chapter1;
            Area = 0;
            Cleared = 0;
            _startKills = 0;
            _sinceClear = float.PositiveInfinity;
        }

        /// <summary>今いるエリア（0〜AreaCount-1＝エリア 1〜N、BossArea＝使徒、BossArea+1＝聖骸）。</summary>
        public int Area { get; private set; }
        /// <summary>片付けたエリアの数（＝開いた門の数。使徒の門は別）。</summary>
        public int Cleared { get; private set; }
        public bool AreaCleared => Area < _layout.AreaCount && Cleared > Area;
        /// <summary>今のエリアで倒した数。</summary>
        public int AreaKills(int kills) => Math.Max(0, kills - _startKills);
        /// <summary>今のエリアの残り（エリア外・片付け済みは 0）。</summary>
        public int Remaining(int kills) =>
            Area >= _layout.AreaCount || AreaCleared ? 0 : Math.Max(0, _layout.AreaTarget(Area) - AreaKills(kills));

        /// <summary>
        /// 湧きを止めるか：片付けてから次のエリアへ入るまで（パッ）＋入ってからも片付けから【エリアの間の静けさ】が経つまで。
        /// </summary>
        public bool SpawnPaused => AreaCleared || _sinceClear < MusouRunRules.AreaCalmSeconds;

        /// <summary>
        /// エリア制圧後の余韻が明け、次の未制圧エリアへ移動中か。移動中の退屈さを防ぐ少数の道中湧きに使う。
        /// </summary>
        public bool InTransit => AreaCleared && Cleared < _layout.AreaCount && _sinceClear >= MusouRunRules.AreaCalmSeconds;

        /// <summary>撃破数を見て片付いたかを判定する。片付いた瞬間だけ true。</summary>
        public bool Tick(int kills, float dt)
        {
            _sinceClear += Math.Max(0f, dt);
            if (Area >= _layout.AreaCount || AreaCleared) return false;
            if (AreaKills(kills) < _layout.AreaTarget(Area)) return false;
            Cleared = Area + 1;
            _sinceClear = 0f;
            return true;
        }

        /// <summary>次の広場（index）へ入ってよいか。使徒の広場の次（聖骸）は使徒を倒してから。</summary>
        public bool CanEnter(int index, bool apostleDefeated) =>
            index <= 0 || (index < _layout.PlazaCount &&
                           (index <= _layout.BossArea ? index <= Cleared : Cleared >= _layout.BossArea && apostleDefeated));

        /// <summary>次のエリアへ入った。撃破はここから数え直す。</summary>
        public void Enter(int area, int kills)
        {
            if (area <= Area) return;
            Area = area;
            _startKills = kills;
        }

        /// <summary>倒れて入口から復活した：片付いていないエリアは 0 から数え直す。</summary>
        public void Restart(int kills)
        {
            if (!AreaCleared) _startKills = kills;
        }
    }

    /// <summary>第1章の無双試作で共有する撃破の区切りと、戦場の段階。</summary>
    public static class MusouRunRules
    {
        // 2026-12-09 試遊「レベルを上がりやすくする」：45 始まり・8 回 → 25 始まり・10 回へ前倒し＆増量。
        // 1章（約500〜540体撃破）でテンポよく9〜10枚の祝福が集まるよう配分（2026-12-13調整）。
        static readonly int[] BlessingKills = { 20, 50, 85, 130, 180, 235, 295, 360, 430, 510, 600, 700 };

        // ===== エリア制（2026-12-05 試遊「残り 500 体は遠い」→ エリアに区切る。Docs/Notes/MusouCh1.md 2 節）=====
        // 2026-12-06：使っていなかった東の拠点（砕けた岩場）を最初のエリアにして 4 つに（ユーザー「東側の拠点も使うように」）。
        // 道順：中庭の裏口 → 崖沿いの小道 → ①岩場 → ②平原 → ③森 → ④塔跡 → 使徒の広場 → 聖骸。
        // 広場の番号とエリアの番号は同じ：0〜3＝エリア 1〜4、4＝使徒の広場（ボス）、5＝聖骸。
        // 【エリアの撃破目標】体。そのエリアに入ってからの撃破で数える（死んだらそのエリアの 0 から）。
        // 1 つ目を軽くして（70）段々重く。合計 340 体＝3 エリア時代（80/100/120＝300）より少し多いだけで、区切りが 1 つ増える。
        // 2026-12-08 70/80/90/100 → 140/160/180/200（ユーザー採用）：拠点の守備隊も自分から襲いかかるようにして戦いが濃くなり
        // （向かってくる敵 平均 18 → 27 体）、撃破が 60 → 104 体/分に上がって使徒まで 3.4 分になった。目安の 8〜10 分へ戻すため倍に。
        // 2026-12-09 試遊「第一章の撃破する敵数多いかも」：140/160/180/200（計 680）→ 100/120/130/150（計 500）へテンポ調整。
        static readonly int[] AreaKills = { 100, 120, 130, 150 };
        public static int AreaCount => AreaKills.Length;
        public static int AreaTarget(int area) => area >= 0 && area < AreaKills.Length ? AreaKills[area] : 0;
        public const int BossArea = 4; // 使徒の広場の番号
        public const float AreaCalmSeconds = 4f; // 【エリアの間の静けさ】秒。片付けてからこの間は、次のエリアへ入っても湧かせない
        /// <summary>【ラストラッシュ開始の残り体数】体。残りこの数以下で敵が一斉に殺到し、探すストレスを消して一気に締める。</summary>
        /// 2026-12-07 15 → 25：湧きをエリアの残り数までに抑えた（残っているのに制圧と出る不具合の修正）ので、突撃中に画面にいる敵は
        /// 最大でこの数になった。15 では「意外と少ない」（ユーザー試遊）＝仕様の「視界に常に 20 体以上」も割る。25 体で殺到させる。
        public const int LastRushRemaining = 25;
        /// <summary>【ラストラッシュの移動速度倍率】倍。</summary>
        public const float LastRushSpeedScale = 1.25f;
        /// <summary>今のエリアがラストラッシュ（残り 1〜LastRushRemaining 体）中か。</summary>
        public static bool IsLastRush(int area, int remaining) =>
            area >= 0 && area < AreaCount && remaining > 0 && remaining <= LastRushRemaining;

        // 【広場の場所】X/Z は m。最後（聖骸）は既存の聖骸の門の前。
        static readonly (float X, float Z)[] Plazas =
        {
            (60f, -22f), (-2f, -18f), (-59f, 2f), (-61f, 46f), (-42f, 55f), (0f, 62f)
        };
        public static int PlazaCount => Plazas.Length;

        /// <summary>広場の呼び名（方角の帯・道しるべの文字）。0〜AreaCount-1＝エリア 1〜、BossArea＝使徒の広場、その先＝聖骸。</summary>
        public static string PlazaLabel(int index) =>
            index < AreaCount ? $"エリア {index + 1}" : index == BossArea ? "使徒の広場" : "聖骸";

        /// <summary>
        /// 次に向かう広場の番号（無ければ -1）。今いる広場の 1 つ先。
        /// 【なぜ今いる所ではなく次か】今のエリアは目の前で戦っているので案内は要らない。片付けた後にどちらへ行くかを、
        /// 戦っている間から方角の帯で見せておく（2026-12-06 ユーザー「方角の所に次の目的地を」）。
        /// </summary>
        public static int NextPlaza(int currentPlaza) => currentPlaza + 1 < PlazaCount ? currentPlaza + 1 : -1;
        public static (float X, float Z) PlazaAt(int index) => Plazas[index];

        /// <summary>
        /// 戦場の段階（湧く数・攻撃の番・出る種類）をエリアから決める。エリア 1〜4 で段階 0〜3 へ 1 段ずつ重くし、
        /// ④大群の波（塔跡）を一番重く。使徒の広場・聖骸は使徒と戦えるよう一段軽く（段階 2）する。
        /// </summary>
        public static int StageOfArea(int area) => area <= 0 ? 0 : area < AreaCount ? Math.Min(area, 3) : 2;

        public const float PlazaEnterRadius = 17f; // 【広場に入ったとみなす半径】m
        // 【大群の波の広場】番号（0 始まり）。①岩場 ②平原 ③森（隊長）④塔跡（大群の波）⑤使徒 ⑥聖骸 の ④。BGM を重い突撃の曲（MusouWave）に替える。
        public const int WavePlaza = 3;
        public const float PlazaSpawnRadius = 38f; // 【広場の敵の湧く範囲】m
        public const float SpawnNear = 20f; // 【湧き始めの距離】m
        public const float SpawnFar = 35f; // 【湧きの最遠距離】m
        /// <summary>【守備隊の飛び出す距離】m：無双では拠点の守備隊もこの距離に入ったプレイヤーへ自分から襲いかかる（拠点の範囲 11m を待たない）。
        /// 広場の幅（湧く範囲 38m）の中ほど。遠すぎると先の拠点まで一斉に来て囲みが崩れる。</summary>
        public const float GarrisonCharge = 28f;
        public const int FieldSpawnReserve = 20; // 【進行方向の群れに確保する枠】体
        public const int SpawnBatch = 3; // 【一度に補充する数】体
        public const int MaxDrops = 1; // 【同時の飛び降り】体（飛び降り斬りは攻撃の番を待たないため別に絞る）
        public const float SurroundDegrees = 15f; // 【囲み角度のばらつき】度
        public const float SurroundRadius = 1.2f; // 【囲み半径のばらつき】m
        public const float SurroundDelay = 0.6f; // 【動き出しの遅れ】秒
        public const float WanderShare = 0.25f; // 【輪に入らない割合】割合
        // 【置き去りの回収距離】m。湧きの最遠 35m より外で、画面の奥の霧に隠れる距離。これより遠い雑魚は追うのをやめて回収し、
        // 枠を進む先の湧きに回す。近すぎると前方に湧いた群れまで消えるので、SpawnFar より十分大きく取る。
        public const float LeftBehindDistance = 48f;
        /// <summary>野良の雑魚がプレイヤーを追うか（距離だけで決める。平原の中心の綱は見ない）。</summary>
        public static bool FieldChases(float distance) => distance <= LeftBehindDistance;
        /// <summary>置き去りとして回収するか。</summary>
        public static bool LeftBehind(float distance) => distance > LeftBehindDistance;
        public static float SpawnDistance(float sample) => SpawnNear + (SpawnFar - SpawnNear) * Math.Max(0f, Math.Min(1f, sample));

        // 個体ごとのばらつきを固定し、毎フレーム乱数を引いて目標が震えるのを防ぐ。
        public static float UnitSpread(int index, int channel)
        {
            uint bits = unchecked((uint)(index * 1103515245 + channel * 2654435761L));
            bits ^= bits >> 15;
            bits = unchecked(bits * 2246822519u);
            bits ^= bits >> 13;
            return (bits & 65535u) / 65535f;
        }

        public const float DamageDisplayScale = 10f; // 【表示の倍率】倍
        public const float DamageDisplaySpread = 0.10f; // 【表示のばらつき】割合
        public const float CriticalChance = 0.10f; // 【会心の確率】割合
        public const float CriticalDisplayScale = 1.8f; // 【会心の倍率】倍
        public const int ComboCap = 100; // 【連撃の上限】ヒット
        public const float ComboMaxDamage = 1.6f; // 【連撃最大の倍率】倍
        public static float ComboDamage(int hits) =>
            1f + (ComboMaxDamage - 1f) * Math.Max(0, Math.Min(ComboCap, hits)) / ComboCap;

        // 会心とばらつきは表示専用。敵の HP から引かれる値は呼び出し側の damage のまま。
        // 【必ず倒す印】とどめの組みの決めなどが使う 9999。実際の威力ではないので、表示の倍率・ばらつき・会心を掛けずそのまま出す
        // （掛けると 99990 になり、ほかの数字（数百）から桁が浮いていた。2026-12-05）。
        public const float KillMarkerDamage = 9999f;

        public static float PopupDamage(float damage, float variationRoll, float criticalRoll, out bool critical)
        {
            if (damage >= KillMarkerDamage)
            {
                critical = false;
                return KillMarkerDamage;
            }
            critical = criticalRoll < CriticalChance;
            float variation = 1f + (2f * Math.Max(0f, Math.Min(1f, variationRoll)) - 1f) * DamageDisplaySpread;
            return damage * DamageDisplayScale * variation * (critical ? CriticalDisplayScale : 1f);
        }
        public const float CaptainInterval = 105f;
        public const float CaptainLifetime = 55f;
        public const float AwakeningSeconds = 6f; // 【覚醒の長さ】秒（2026-12-09 試遊「覚醒時間長い」：8 → 6）
        public const float AwakeningKillExtension = 0.10f; // 【撃破ごとの延長】秒（0.15 → 0.10）
        public const float AwakeningMaximum = 10f; // 【覚醒の上限】秒（16 → 10）
        // 【渡り（敵から敵への瞬間移動）を使うか】2026-12-05 試遊で「カメラが飛びすぎ・画面が切り替わりすぎ」と NG。
        // 灯の刃の覚醒へ作り直すまでのつなぎとして切る。切っている間、覚醒中の □／△／移動／回避は普段の操作のまま
        // （威力・届く距離・攻撃の速さ・被ダメージ軽減の覚醒の強化だけが乗る）。コードは保留のため消さずに残す。
        public static readonly bool AwakeningWarpEnabled = false; // const だと届かないコードの警告が出るので readonly
        public const float AwakeningTravelRange = 8f; // 【渡りの届く距離】m
        public const float AwakeningBladeRange = 12f; // 【刃の届く距離】m
        public const float AwakeningStepCooldown = 0.34f; // 【一歩の間隔】秒
        public const float AwakeningStepDistance = 4f; // 【一歩の距離】m
        // 【覚醒のダメージ倍率】倍。v3 の 2 倍では撃破の 75% が覚醒中になり、普段の時間の価値が消えた（2026-12-05 計測）→ 1.4。
        public const float AwakeningDamage = 1.4f;
        // ===== 覚醒「灯の刃」（v4）=====
        // 【刃の本数】本。ビルドの系統の数（9）にそろえた（2026-12-05 決定）。共鳴前は 9 本がそれぞれの系統の色で回る。
        // 連射が途切れない最少の本数でもある：刃の往復（ChaseOut＋ChaseBack＝0.55 秒）÷ 連射の間隔 0.07 秒 ≒ 7.9 本。
        public const int AwakeningBladeCount = 9;
        public const float AwakeningChaseRange = 8f;       // 【刃の追い撃ち距離】m
        public const float AwakeningChaseOut = 0.14f;      // 【追い撃ちの飛ぶ時間】秒（届くまで）
        public const float AwakeningChaseBack = 0.4f;      // 【追い撃ちの戻る時間】秒（届いてから輪へ戻るまで）
        public const float AwakeningChaseDamage = 0.6f;    // 【追い撃ちの威力】通常攻撃 2 段目に対する倍率
        // ===== ファンネル型（2026-12-05 作り直し：覚醒中は本人は振らず、刃が飛んで斬る）=====
        public const float AwakeningBarrageInterval = 0.07f; // 【□ 長押しの連射の間隔】秒（約 14 発/秒＝「バババババ」）
        public const float AwakeningBarrageRange = 10f;      // 【連射の届く距離】m
        public const float AwakeningBarrageDamage = 0.4f;    // 【連射 1 本の威力】通常攻撃 2 段目に対する倍率（数で押すので 1 本は軽く）
        public const int AwakeningBarrageSpread = 4;         // 【連射の振り分け】近い順の何体に順番に飛ばすか（1 体に集中しすぎない）
        public const float AwakeningInterceptInterval = 0.45f; // 【自動の迎撃の間隔】秒（□ を押していない時、近くの敵へ勝手に飛ぶ）
        public const float AwakeningInterceptRange = 4.5f;   // 【迎撃の距離】m
        public const float AwakeningCastGesture = 0.35f;     // 【突き出す手の長さ】秒（撃つたびに剣を前へ突き出す上半身の動き）
        public const float AwakeningVolleyAngle = 120f;    // 【一斉の角度】度
        public const float AwakeningVolleyOut = 0.25f;     // 【一斉の飛ぶ時間】秒（12m 先まで）
        // 【刃の戻り】秒/本（一斉の後、1 本ずつ輪へ戻る間隔）。9 本で約 1.5 秒＝△ のクールダウン（全部戻るまで次の △ は撃てない）。
        public const float AwakeningBladeReturn = 0.14f;
        public const float AwakeningFinisherSeconds = 1f;  // 【決めの一撃】覚醒の残り秒
        public const float AwakeningFinisherRadius = 6f;   // 【決めの一撃の半径】m
        public const float AwakeningFloatHeight = 0.4f;    // 【浮きの高さ】m（カメラは追わない）
        /// <summary>一斉・決めの一撃の威力の倍率：刃が全部（9 本）で 1.0、1 本で 0.4（連射を止めて溜めてから撃つほど強い）。</summary>
        public static float VolleyDamageScale(int blades) =>
            0.4f + 0.6f * Math.Max(0, Math.Min(AwakeningBladeCount, blades) - 1) / (AwakeningBladeCount - 1);
        /// <summary>【覚醒 △ チャージ必殺「剣嵐」】最小チャージ秒／最大チャージ秒／最大半径(m)。</summary>
        public const float AwakeningStormMinCharge = 0.25f;
        public const float AwakeningStormMaxCharge = 0.85f;
        public const float AwakeningStormMinRadius = 8.5f;
        public const float AwakeningStormMaxRadius = 13.5f;
        /// <summary>剣嵐のチャージ率（0..1）に応じた威力倍率（1.35〜2.4 倍）。</summary>
        public static float StormDamageScale(float charge01) =>
            1.35f + 1.05f * (charge01 < 0f ? 0f : charge01 > 1f ? 1f : charge01);
        public const float AwakeningBurstRadius = 4f; // 【発動の衝撃波半径】m
        public const float AwakeningFadeSeconds = 1f; // 【覚醒の終わりの減光】秒

        // 前にいる敵を優先し、同じ側では近い順にする。
        public static float TravelTargetScore(float distance, float facing) =>
            distance + (facing < 0f ? AwakeningTravelRange : 0f);

        public const float AwakeningReach = 1.5f;
        public const float AwakeningSpeed = 1.15f;
        /// <summary>【覚醒中の移動速度倍率】倍。浮遊しながら戦場を高速滑空する爽快感を出す。</summary>
        public const float AwakeningMoveSpeed = 1.45f;
        public const float AwakeningTaken = 0.5f;
        public const int AwakeningChainBonus = 4;
        // 【撃破ごとのゲージ】（覚醒中は 0）。2026-12-09 試遊「覚醒溜まりすぎ」：0.55 → 0.35（雑魚戦だけで満タンになりすぎない）。
        public const float AwakeningGaugePerKill = 0.35f;
        // 【ボスへの攻撃ヒットごとのゲージ】2026-12-09 試遊「ボス戦は全然たまらない」：雑魚がいないボス戦でも攻め続ければ覚醒できるよう 1 ヒット +2.5。
        public const float AwakeningGaugePerBossHit = 2.5f;
        /// <summary>撃破で溜まる無双ゲージ。覚醒中は溜めない（覚醒が途切れず続く循環を防ぐ）。</summary>
        public static float GaugeFromKills(int count, bool awakened) =>
            awakened || count <= 0 ? 0f : count * AwakeningGaugePerKill;

        // 【戦場の段階】撃破数（体）／同時に出す上限（体）／攻撃の番の追加（近接・射手）。上限はシーンの MusouCrowd（56）で頭打ち。
        // 2026-12-05：序盤の画面に映る数が平均 13 体（目標 20 体以上）だったため、序盤 2 段階の上限を 28→34・36→42 に上げた。
        // 攻撃の番（同時に殴る数）は変えない。
        static readonly (int Kills, int Alive, int Melee, int Ranged)[] Pressure =
        {
            (0, 34, 0, 0), (100, 42, 0, 0), (255, 46, 1, 0), (470, 56, 1, 1),
        };

        public static int Stage(int kills)
        {
            int stage = 0;
            while (stage + 1 < Pressure.Length && kills >= Pressure[stage + 1].Kills) stage++;
            return stage;
        }

        public static (int Kills, int Alive, int Melee, int Ranged) PressureAt(int stage) => Pressure[stage];

        public static int VariantStage(string name)
        {
            if (name.Contains("隊長") || name.Contains("鉄衛")) return 3;
            if (name.Contains("重装")) return 2;
            if (name.Contains("盾") || name.Contains("射手")) return 1;
            return 0;
        }
        public static int BlessingCount => BlessingKills.Length;
        public static int BlessingAt(int index) => BlessingKills[index];

        public static int ReachedBlessings(int kills)
        {
            int count = 0;
            while (count < BlessingCount && kills >= BlessingKills[count]) count++;
            return count;
        }

        public static float BlessingProgress(int kills)
        {
            int next = ReachedBlessings(kills);
            if (next >= BlessingCount) return 1f;
            int previous = next == 0 ? 0 : BlessingAt(next - 1);
            return (float)Math.Max(0, kills - previous) / (BlessingAt(next) - previous);
        }

        // ---------------------------------------------------------------- バトルエリア結界（全 6 章共通）
        /// <summary>戦闘エリアの結界リング半径(m)。地形差のある全 6 章で破綻せず収まりやすい安全サイズ。</summary>
        public const float ArenaLockRadius = 22f;
        /// <summary>プレイヤーが広場の中心からこの距離以内に入ると結界が立ち上がる(m)。</summary>
        public const float ArenaTriggerRadius = 20f;
        /// <summary>結界内の雑魚湧き余白(m)。リングの縁ギリギリではなく内側に湧かせる。</summary>
        public const float ArenaSpawnMargin = 2f;
    }

    /// <summary>
    /// 無双エリアのバトル結界（封鎖・解除・内側クランプ）を決める純粋 C# ルール（EditMode テスト対象）。
    /// </summary>
    public static class MusouArenaBarrierRules
    {
        /// <summary>
        /// 現在のエリアを結界で封鎖すべきか。
        /// 未制圧エリアで、すでに封鎖中か、プレイヤーが広場中心から triggerRadius 以内に入ったら封鎖する。
        /// </summary>
        public static bool ShouldLock(int areaIndex, int areaCount, bool areaCleared, bool alreadyLocked,
                                      float playerX, float playerZ, float centerX, float centerZ,
                                      float triggerRadius = MusouRunRules.ArenaTriggerRadius)
        {
            if (areaIndex < 0 || areaIndex >= areaCount || areaCleared) return false;
            if (alreadyLocked) return true;
            float dx = playerX - centerX;
            float dz = playerZ - centerZ;
            return dx * dx + dz * dz <= triggerRadius * triggerRadius;
        }

        /// <summary>
        /// 水平座標 (x, z) が結界リング（中心 centerX, centerZ・半径 radius）の外へ出ていれば、
        /// 円周上へ押し戻した座標を返して true を返す。内側なら false。
        /// </summary>
        public static bool TryClampInside(float x, float z, float centerX, float centerZ, float radius,
                                          out float outX, out float outZ)
        {
            float dx = x - centerX;
            float dz = z - centerZ;
            float sq = dx * dx + dz * dz;
            if (sq <= radius * radius || radius <= 0.1f)
            {
                outX = x;
                outZ = z;
                return false;
            }
            float dist = (float)Math.Sqrt(sq);
            float scale = radius / dist;
            outX = centerX + dx * scale;
            outZ = centerZ + dz * scale;
            return true;
        }
    }
}

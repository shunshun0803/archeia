using System;
using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Grunt
{
    /// <summary>
    /// 雑魚がプレイヤーに襲いかかるかの判定（純粋関数）。
    ///  ・拠点の守備隊（home ≥ 0）：プレイヤーがその拠点の中心から aggro 半径以内にいる時だけ。離れれば楔の周りの持ち場へ戻る。
    ///  ・平原を歩き回る雑魚（home = -1）：プレイヤーが平原の追跡範囲（fieldCenter・leash）の中にいる時。
    /// 【なぜ拠点ごとか】全員がどこまでも追ってくると、拠点を 1 つずつ攻める形にならず、平原中の雑魚が 1 か所に集まった。
    /// </summary>
    public static class GruntAggro
    {
        public static bool IsEngaged(Vector3 player, int home, IReadOnlyList<Vector3> baseCenters, IReadOnlyList<float> baseAggro,
            Vector3 fieldCenter, float fieldLeash)
        {
            if (home >= 0 && home < baseCenters.Count)
            {
                Vector3 d = player - baseCenters[home];
                d.y = 0f;
                return d.sqrMagnitude <= baseAggro[home] * baseAggro[home];
            }
            return !HordeDirector.IsBeyondLeash(player, fieldCenter, fieldLeash);
        }

        /// <summary>
        /// 1 体ずつの追いかけ（2026-10-21「敵の追って来る範囲は狭めにしたい」）：持ち場の範囲の中でも、
        /// 追っていない雑魚は notice(m) より近づかれたら気づき、追っている雑魚は giveUp(m) より離されたら諦めて持ち場へ戻る。
        /// 間を空ける（giveUp ＞ notice）＝境目で追う・やめるを繰り返さない。notice が 0 以下なら距離では絞らない（今までどおり）。
        /// </summary>
        public static bool KeepChasing(bool wasChasing, float distance, float notice, float giveUp)
        {
            if (notice <= 0f) return true;
            return distance <= (wasChasing ? Mathf.Max(giveUp, notice) : notice);
        }
    }

    /// <summary>
    /// 拠点ごとの決まり（2026-10-13、「第 2 章の拠点が 1 章の焼き直し」への答え）。ふつうの拠点は「守備隊を倒す → 兵長 → 制圧」だけ。
    /// </summary>
    public enum BaseCampRule
    {
        None,        // ふつう
        TideGuarded, // 潮の拠点：楔が水に浸かっている間は守備隊が潜り兵ばかりで、倒しても数えない（潮を引かせると普通の拠点に）
        Crane,       // 起重機の拠点：拠点兵長が大盾の重装兵。起重機の吊り荷を落として崩す（技でも貫ける）
        Beacon,      // 狼煙の拠点：踏み込むと狼煙台に火が入り、時間内に壊さないと増援が来る（兵長までの数が増える）
        FogGuarded,  // 霧の拠点（第 3 章）：楔が霧に覆われている間は守備隊が霧影兵ばかりで、倒しても数えない（近くの灯籠を灯すと普通の拠点に）
        SealGuarded, // 封印の拠点（第 4 章）：楔が封印に守られている間は倒しても数えない（高い所にある封石の機構を解くと普通の拠点に）
        StormEmpowered, // 嵐の拠点（第 5 章）：嵐の目が近い間は守備隊が雷をまとって強い（速く・痛く・光る）。嵐が遠い時に戦うか、雷を守備隊に落とさせる
        // 廃止した避雷針の拠点の番号 7 は再利用しない。
        DockWater = 8,   // 水際の拠点（第 5 章）：船渠の縁の深い水に落ちた雑魚は即死する（吹き飛ばして海へ落とす）
    }

    /// <summary>
    /// 狼煙の拠点の時計（純粋 C#）。踏み込んだら燃え始め、Seconds 秒で狼煙が上がる。その前に狼煙台を壊せば止まる。
    /// </summary>
    public sealed class BeaconTimer
    {
        public enum Phase { Idle, Burning, Destroyed, Raised }

        public Phase State { get; private set; } = Phase.Idle;
        public float Seconds { get; }
        public float Elapsed { get; private set; }

        /// <summary>燃えている割合（0..1）。狼煙の柱の高さに使う。</summary>
        public float Progress => Seconds > 0f ? Mathf.Clamp01(Elapsed / Seconds) : 1f;
        public float Remaining => Mathf.Max(0f, Seconds - Elapsed);

        public BeaconTimer(float seconds) => Seconds = Mathf.Max(0.1f, seconds);

        /// <summary>毎フレーム。engaged＝プレイヤーが拠点に踏み込んでいる。狼煙が上がった瞬間だけ true。</summary>
        public bool Tick(float dt, bool engaged)
        {
            if (State == Phase.Idle && engaged) State = Phase.Burning;
            if (State != Phase.Burning) return false;
            Elapsed += dt;
            if (Elapsed < Seconds) return false;
            State = Phase.Raised;
            return true;
        }

        /// <summary>狼煙台を壊した（燃える前でも壊せる＝先回りのご褒美）。壊れた瞬間だけ true。</summary>
        public bool Destroy()
        {
            if (State == Phase.Destroyed || State == Phase.Raised) return false;
            State = Phase.Destroyed;
            return true;
        }
    }

    /// <summary>拠点の状態。</summary>
    public enum BaseCampState
    {
        Hostile,      // 敵の拠点（守備隊が補充され続ける）
        CommanderOut, // 拠点兵長が現れている（倒せば制圧）
        Captured,     // 制圧済み（補充が止まる・楔が味方の色に）
    }

    /// <summary>
    /// 拠点 1 つのルール（純粋 C#）。無双シリーズの定番「拠点の中の兵を一定数倒す → 拠点兵長が現れる → 倒すと制圧」。
    ///
    /// 【なぜ撃破数を拠点ごとに数えるか】平原全体の撃破数（旧：50 体で門が開く）だけだと、どこで何をすればいいかが曖昧で
    ///  ただ斬り続けるだけになった。拠点ごとに「あと何体で兵長が出るか」が見えると、目的と道のりがはっきりする。
    ///
    /// Presenter（GruntHordePresenter）が、この拠点の守備隊が倒れたら <see cref="OnGarrisonKilled"/>、
    /// 兵長が倒れたら <see cref="OnCommanderKilled"/> を呼び、兵長を出すべきかを <see cref="ConsumeCommanderRequest"/> で受け取る。
    /// </summary>
    public sealed class BaseCampModel
    {
        public BaseCampState State { get; private set; } = BaseCampState.Hostile;

        /// <summary>兵長が現れるまでに倒す守備隊の数。</summary>
        public int RequiredKills { get; private set; }

        /// <summary>
        /// 倒しても数えない間（潮の拠点で楔が水に浸かっている時）。true の間は守備隊を倒しても兵長に近づかない。
        /// </summary>
        public bool KillsPaused { get; set; }

        /// <summary>この拠点の守備隊を倒した数（兵長が現れるまで。現れた後は数えない）。</summary>
        public int Kills { get; private set; }

        /// <summary>兵長が現れるまであと何体か（0 なら現れている／制圧済み）。HUD の「あと k 体」に使う。</summary>
        public int KillsRemaining => State == BaseCampState.Hostile ? Math.Max(0, RequiredKills - Kills) : 0;

        public bool IsCaptured => State == BaseCampState.Captured;

        bool _commanderRequested;

        public BaseCampModel(int requiredKills)
        {
            RequiredKills = Math.Max(0, requiredKills);
            // 0 体でよい拠点は、最初から兵長が出てくる（兵長だけの拠点）。
            if (RequiredKills == 0) _commanderRequested = true;
        }

        /// <summary>この拠点の守備隊が 1 体倒れた。規定数に届いたら兵長を呼ぶ（1 回だけ）。</summary>
        public void OnGarrisonKilled()
        {
            if (State != BaseCampState.Hostile || KillsPaused) return;
            Kills++;
            if (Kills >= RequiredKills) _commanderRequested = true;
        }

        /// <summary>兵長までの数を増やす（狼煙が上がって増援が来た）。敵の拠点の時だけ。</summary>
        public void AddRequiredKills(int extra)
        {
            if (State != BaseCampState.Hostile || extra <= 0) return;
            RequiredKills += extra;
        }

        /// <summary>兵長を出すべきか（読んだら消える）。Presenter が出せたら <see cref="OnCommanderSpawned"/> を呼ぶ。</summary>
        public bool ConsumeCommanderRequest()
        {
            if (!_commanderRequested || State != BaseCampState.Hostile) return false;
            _commanderRequested = false;
            return true;
        }

        /// <summary>
        /// 残りの守備隊を待たずに兵長を呼ぶ（平原の武将を討ち取った時：拠点の守りが崩れて兵長が出てくる）。
        /// 敵の拠点の時だけ。兵長が出ている・制圧済みなら何もしない。
        /// </summary>
        public void ForceCommander()
        {
            if (State != BaseCampState.Hostile) return;
            Kills = RequiredKills;
            _commanderRequested = true;
        }

        /// <summary>兵長を出せなかった（プールが空など）：次のフレームにもう一度頼む。</summary>
        public void RetryCommander()
        {
            if (State == BaseCampState.Hostile) _commanderRequested = true;
        }

        /// <summary>兵長が現れた。</summary>
        public void OnCommanderSpawned()
        {
            if (State == BaseCampState.Hostile) State = BaseCampState.CommanderOut;
        }

        /// <summary>兵長が倒れた：制圧。制圧になったら true（1 回だけ）。</summary>
        public bool OnCommanderKilled()
        {
            if (State != BaseCampState.CommanderOut) return false;
            State = BaseCampState.Captured;
            return true;
        }
    }
}

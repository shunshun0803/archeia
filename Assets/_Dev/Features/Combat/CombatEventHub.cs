using System;
using R3;
using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>
    /// 戦闘イベントの配信窓口（純粋 C#・VContainer Scoped）。
    ///
    /// 【なぜ必要か】これまで画面 FX / VFX は PlayerModel.AttackStep（段送り）を購読して
    /// 「振った＝当たった」とみなしていた。本物のヒット判定では「いつ・どこに当たったか」は
    /// Presenter が物理判定の結果として知る情報で、Model の状態ではない。
    /// そこで当たった事実をこのハブへ流し、演出側はここだけを購読する形にする。
    /// 攻撃側（Presenter）と演出側（Director 群）が互いを知らずに済む（疎結合）。
    ///
    /// 【流れるイベント】
    ///  ・PlayerHitLanded : プレイヤーの攻撃が敵に当たった
    ///  ・PlayerDamaged   : プレイヤーが攻撃を食らった（被弾リアクションあり）
    ///  ・PlayerBlocked   : プレイヤーが盾で受けた（ダメージ軽減・のけぞり無し）
    ///  ・PlayerDodged    : 回避の無敵時間で攻撃をすり抜けた（将来「ジャスト回避」演出のフック）
    ///  ・BossCues        : ボス戦の節目（登場・着地・咆哮・形態変化・ダウン・撃破）
    ///
    /// 将来の拡張（TODO）：パリィ成立、敵撃破、ボスの形態変化なども同じハブに生やす。
    /// </summary>
    public sealed class CombatEventHub : IDisposable
    {
        readonly Subject<HitInfo> _playerHitLanded = new();
        readonly Subject<HitInfo> _playerDamaged = new();
        readonly Subject<HitInfo> _playerBlocked = new();
        readonly Subject<HitInfo> _playerDodged = new();
        readonly Subject<BossCue> _bossCues = new();
        readonly Subject<SkillCue> _skillCues = new();
        readonly Subject<HitInfo> _playerParried = new();
        readonly Subject<Vector3> _enemyDefeated = new();
        readonly Subject<int> _musouDefeated = new();
        readonly Subject<(int amount, Vector3 position)> _embers = new();
        readonly Subject<EnemyCue> _enemyCues = new();
        readonly Subject<SwingArc> _swingArcs = new();
        readonly Subject<BossSpotlight> _bossSpotlights = new();
        readonly Subject<Vector3> _deathblowStarted = new();
        readonly Subject<ExecutionShot> _executionStarted = new();
        readonly Subject<FinisherCut> _finisherCut = new();
        readonly Subject<ShowcaseShot> _showcase = new();
        readonly Subject<Transform> _playerGrabbed = new();
        readonly Subject<Transform> _playerGrabReleased = new();

        /// <summary>プレイヤーが捕まった（拘束攻撃）。値は掴んだ部位（ボスの顎など）。ボスは自分の部位なら締め上げのモーションへ、演出・音も受ける。</summary>
        public Observable<Transform> PlayerGrabbed => _playerGrabbed;
        public void PublishPlayerGrabbed(Transform anchor) => _playerGrabbed.OnNext(anchor);

        /// <summary>プレイヤーが離された（投げ捨てられた・振りほどいた）。値は掴んでいた部位。</summary>
        public Observable<Transform> PlayerGrabReleased => _playerGrabReleased;
        public void PublishPlayerGrabReleased(Transform anchor) => _playerGrabReleased.OnNext(anchor);

        /// <summary>致命の一撃の構え（剣を掲げた瞬間）。画面を暗く絞り、刺す瞬間への溜めを作る（CombatFxDirector・音）。</summary>
        public Observable<Vector3> DeathblowStarted => _deathblowStarted;
        public void PublishDeathblowStarted(Vector3 position) => _deathblowStarted.OnNext(position);

        /// <summary>とどめの組みが始まった（斬る側・斬られる側の足元と長さ）。ロックオンのカメラが二人を横から撮る。</summary>
        public Observable<ExecutionShot> ExecutionStarted => _executionStarted;
        public void PublishExecutionStarted(in ExecutionShot shot) => _executionStarted.OnNext(shot);

        /// <summary>決めの一撃（拠点兵長・隊長・部隊の最後の 1 体を倒した）。一瞬のスローと別角度のカット。</summary>
        public Observable<FinisherCut> FinisherCuts => _finisherCut;
        public void PublishFinisherCut(in FinisherCut cut) => _finisherCut.OnNext(cut);

        /// <summary>仕掛けが動いた（跳ね橋・扉・赤い霧の壁）。動いた所を一瞬見せるカット。</summary>
        public Observable<ShowcaseShot> Showcases => _showcase;
        public void PublishShowcase(in ShowcaseShot shot) => _showcase.OnNext(shot);

        /// <summary>ボスの見せ場（登場・名乗り・撃破）。ロックオンのカメラと名前の表示が受ける。</summary>
        public Observable<BossSpotlight> BossSpotlights => _bossSpotlights;

        public void PublishBossSpotlight(in BossSpotlight spotlight) => _bossSpotlights.OnNext(spotlight);

        /// <summary>プレイヤーの 1 振りの薙ぎ払いの弧（見た目だけの合図）。</summary>
        public Observable<SwingArc> SwingArcs => _swingArcs;

        public void PublishSwingArc(in SwingArc arc) => _swingArcs.OnNext(arc);

        /// <summary>雑魚の節目（盾で弾いた・盾を崩した・光弾の溜め/発射/着弾・隊長の出現）。音・火花・知らせのきっかけ。</summary>
        public Observable<EnemyCue> EnemyCues => _enemyCues;

        public void PublishEnemyCue(EnemyCueKind kind, Vector3 position) => _enemyCues.OnNext(new EnemyCue(kind, position));
        readonly Subject<Unit> _playerRespawned = new();
        readonly Subject<GameCue> _gameCues = new();
        readonly Subject<Footstep> _footsteps = new();
        readonly Subject<PlayerLanding> _playerLanded = new();
        readonly Subject<AutoWalkRequest> _autoWalks = new();

        /// <summary>プレイヤーを決まった方向へ自動で歩かせてほしい（ボス部屋の霧の門をくぐる演出）。GameFlow が受ける。</summary>
        public Observable<AutoWalkRequest> PlayerAutoWalks => _autoWalks;

        public void PublishPlayerAutoWalk(in AutoWalkRequest request) => _autoWalks.OnNext(request);

        /// <summary>プレイヤーの足が着地した（足音のきっかけ）。</summary>
        public Observable<Footstep> Footsteps => _footsteps;

        public void PublishFootstep(in Footstep step) => _footsteps.OnNext(step);

        /// <summary>プレイヤーが高い所から重く着地した（Medium 以上）。揺れ・振動・砂煙・音のきっかけ。</summary>
        public Observable<PlayerLanding> PlayerLanded => _playerLanded;

        public void PublishPlayerLanded(in PlayerLanding landing) => _playerLanded.OnNext(landing);

        /// <summary>ゲームの流れの節目（灯火台・灯火の雫・クリアなど）。音などが受け取る。</summary>
        public Observable<GameCue> GameCues => _gameCues;

        public void PublishGameCue(GameCue cue) => _gameCues.OnNext(cue);

        /// <summary>プレイヤーが灯火台で復活した（倒れた後）。ボス戦の途中ならボスを登場前へ戻すきっかけ。</summary>
        public Observable<Unit> PlayerRespawned => _playerRespawned;

        public void PublishPlayerRespawned() => _playerRespawned.OnNext(Unit.Default);

        readonly Subject<Unit> _playerDashed = new();
        /// <summary>
        /// 自動ブリンクなどで一気に移動した時に、回避と同じ残像を出す合図。
        /// </summary>
        public Observable<Unit> PlayerDashed => _playerDashed;
        public void PublishPlayerDashed() => _playerDashed.OnNext(Unit.Default);

        readonly Subject<Unit> _playerBlinked = new();
        /// <summary>攻撃の自動ブリンク（敵へ一気に詰めた）の合図。残像は PlayerDashed、こちらは「シュッ」という音用（AudioDirector）。</summary>
        public Observable<Unit> PlayerBlinked => _playerBlinked;
        public void PublishPlayerBlinked() => _playerBlinked.OnNext(Unit.Default);

        readonly Subject<AfterglowCue> _afterglowCues = new();
        /// <summary>残光ビルドの見た目の合図（残像・分身・時間停止・加速）。BuildVisualsPresenter が受ける。</summary>
        public Observable<AfterglowCue> AfterglowCues => _afterglowCues;
        public void PublishAfterglowCue(in AfterglowCue cue) => _afterglowCues.OnNext(cue);

        readonly Subject<FrostCue> _frostCues = new();
        /// <summary>氷ビルドの見た目の合図（凍結・砕け・冷気）。BuildVisualsPresenter が受ける。</summary>
        public Observable<FrostCue> FrostCues => _frostCues;
        public void PublishFrostCue(in FrostCue cue) => _frostCues.OnNext(cue);

        readonly Subject<WispCue> _wispCues = new();
        /// <summary>灯の精ビルドの見た目の合図（当たり・爆ぜ・肩代わり・ショット）。BuildVisualsPresenter が受ける。</summary>
        public Observable<WispCue> WispCues => _wispCues;
        public void PublishWispCue(in WispCue cue) => _wispCues.OnNext(cue);

        readonly Subject<ThunderCue> _thunderCues = new();
        /// <summary>雷ビルドの見た目の合図（帯電・落雷・連鎖・大落雷）。BuildVisualsPresenter が受ける。</summary>
        public Observable<ThunderCue> ThunderCues => _thunderCues;
        public void PublishThunderCue(in ThunderCue cue) => _thunderCues.OnNext(cue);

        readonly Subject<PurifyCue> _purifyCues = new();
        /// <summary>祓いビルドの見た目の合図（印・弾け・浄化の波）。BuildVisualsPresenter が受ける。</summary>
        public Observable<PurifyCue> PurifyCues => _purifyCues;
        public void PublishPurifyCue(in PurifyCue cue) => _purifyCues.OnNext(cue);

        readonly Subject<SteelCue> _steelCues = new();
        /// <summary>鋼ビルドの見た目の合図（ガードの火花・衝撃波・不動の構え・シールドチャージ）。BuildVisualsPresenter が受ける。</summary>
        public Observable<SteelCue> SteelCues => _steelCues;
        public void PublishSteelCue(in SteelCue cue) => _steelCues.OnNext(cue);

        readonly Subject<FireCue> _fireCues = new();
        /// <summary>炎ビルドの見た目の合図（炎上・爆発・炎の線・火柱）。BuildVisualsPresenter が受ける。</summary>
        public Observable<FireCue> FireCues => _fireCues;
        public void PublishFireCue(in FireCue cue) => _fireCues.OnNext(cue);

        readonly Subject<PerkTriggerCue> _perkTriggers = new();
        /// <summary>祝福由来の効果・攻撃が発動した合図。PerkPresenter（左下通知）と LifeFlamePresenter（大発動中央バナー）が受ける。</summary>
        public Observable<PerkTriggerCue> PerkTriggers => _perkTriggers;
        public void PublishPerkTrigger(in PerkTriggerCue cue) => _perkTriggers.OnNext(cue);

        readonly Subject<System.Collections.Generic.IReadOnlyList<PerkBadgeState>> _perkBadges = new();
        /// <summary>現在アクティブな祝福バフ・スタック一覧（変化した時だけ送る）。PerkPresenter → PerkHudView が表示する。</summary>
        public Observable<System.Collections.Generic.IReadOnlyList<PerkBadgeState>> PerkBadges => _perkBadges;
        public void PublishPerkBadges(System.Collections.Generic.IReadOnlyList<PerkBadgeState> badges) => _perkBadges.OnNext(badges);

        /// <summary>雑魚が撃破された（倒れた位置）。演出（光の柱）のきっかけ。</summary>
        public Observable<Vector3> EnemyDefeated => _enemyDefeated;

        /// <summary>第1章の試作中、群れが同じフレームに倒れた数。</summary>
        public Observable<int> MusouDefeated => _musouDefeated;
        public void PublishMusouDefeated(int count) => _musouDefeated.OnNext(count);

        public void PublishEnemyDefeated(Vector3 position) => _enemyDefeated.OnNext(position);

        /// <summary>経験値が入った（倒した敵の場所と量。名前は旧称の欠片のまま）。PerkPresenter が PerkModel.AddXp へ回す。</summary>
        public Observable<(int amount, Vector3 position)> EmbersGained => _embers;
        public void PublishEmbers(int amount, Vector3 position) => _embers.OnNext((amount, position));


        /// <summary>プレイヤーがパリィに成功した（弾いた攻撃）。演出（スロー・閃光）のきっかけ。</summary>
        public Observable<HitInfo> PlayerParried => _playerParried;

        public void PublishPlayerParried(in HitInfo hit) => _playerParried.OnNext(hit);

        /// <summary>プレイヤーの攻撃が敵に当たり、受理された瞬間に 1 回流れる。</summary>
        public Observable<HitInfo> PlayerHitLanded => _playerHitLanded;

        /// <summary>プレイヤーが攻撃を食らった瞬間に 1 回流れる（Damage は実際に減った量）。</summary>
        public Observable<HitInfo> PlayerDamaged => _playerDamaged;

        /// <summary>プレイヤーが盾で攻撃を受けた瞬間に 1 回流れる（Damage は軽減後に実際に減った量）。</summary>
        public Observable<HitInfo> PlayerBlocked => _playerBlocked;

        /// <summary>回避の無敵時間で攻撃をすり抜けた瞬間に 1 回流れる。</summary>
        public Observable<HitInfo> PlayerDodged => _playerDodged;

        /// <summary>ボス戦の節目が起きるたびに 1 回流れる。</summary>
        public Observable<BossCue> BossCues => _bossCues;

        /// <summary>ボス戦の節目を通知する（BossPresenter が呼ぶ）。</summary>
        public void PublishBossCue(in BossCue cue) => _bossCues.OnNext(cue);

        /// <summary>プレイヤーのスキルの一撃（衝撃波・飛ぶ斬撃・光の柱などの見た目と揺れの合図）。</summary>
        public Observable<SkillCue> SkillCues => _skillCues;

        public void PublishSkillCue(in SkillCue cue) => _skillCues.OnNext(cue);

        /// <summary>プレイヤーの攻撃が当たったことを通知する（PlayerPresenter が呼ぶ）。</summary>
        public void PublishPlayerHit(in HitInfo hit) => _playerHitLanded.OnNext(hit);

        /// <summary>プレイヤーが食らったことを通知する（PlayerPresenter が呼ぶ）。</summary>
        public void PublishPlayerDamaged(in HitInfo hit) => _playerDamaged.OnNext(hit);

        /// <summary>プレイヤーが盾で受けたことを通知する（PlayerPresenter が呼ぶ）。</summary>
        public void PublishPlayerBlocked(in HitInfo hit) => _playerBlocked.OnNext(hit);

        /// <summary>プレイヤーが無敵時間ですり抜けたことを通知する（PlayerPresenter が呼ぶ）。</summary>
        public void PublishPlayerDodged(in HitInfo hit) => _playerDodged.OnNext(hit);

        public void Dispose()
        {
            _afterglowCues.Dispose();
            _playerHitLanded.Dispose();
            _executionStarted.Dispose();
            _finisherCut.Dispose();
            _showcase.Dispose();
            _playerDamaged.Dispose();
            _playerBlocked.Dispose();
            _playerDodged.Dispose();
            _bossCues.Dispose();
            _skillCues.Dispose();
            _playerParried.Dispose();
            _enemyDefeated.Dispose();
            _musouDefeated.Dispose();
            _embers.Dispose();
            _enemyCues.Dispose();
            _swingArcs.Dispose();
            _bossSpotlights.Dispose();
            _playerRespawned.Dispose();
            _gameCues.Dispose();
            _footsteps.Dispose();
            _autoWalks.Dispose();
            _perkTriggers.Dispose();
            _perkBadges.Dispose();
        }
    }
}

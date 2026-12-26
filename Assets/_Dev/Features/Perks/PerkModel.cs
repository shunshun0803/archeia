using System;
using System.Collections.Generic;
using R3;
using UnityEngine;

namespace TinkerTinker.Perks
{
    /// <summary>強化のセーブの置き場（テストで差し替えられるように）。実体は ProgressModel（PerkStore）。</summary>
    public interface IPerkStore
    {
        /// <summary>保存されている強化の持ち主の章（RegionId）。空なら何も保存されていない。</summary>
        string Region { get; }
        string Json { get; }
        /// <param name="immediate">true なら今すぐ書く（強化を選んだ時）。false なら印だけ付けて後でまとめて書く（経験値は倒すたびに増えるため）。</param>
        void Write(string region, string json, bool immediate);
    }

    /// <summary>選ぶ画面に出す 1 枚（定義と、選んだ時になる段階）。</summary>
    public readonly struct PerkCard
    {
        public readonly PerkDefinition Definition;
        /// <summary>選ぶと何段階になるか（持っていなければ 1、持っていれば 2）。</summary>
        public readonly int NewLevel;
        public PerkCard(PerkDefinition definition, int newLevel) { Definition = definition; NewLevel = newLevel; }
        public bool IsUpgrade => NewLevel >= 2;
    }

    /// <summary>
    /// 章ごとの強化（純粋 C#）：持っている強化と段階・経験値とレベル・選べる回数（ためておける）・選び直しの権利・抽選。
    ///
    /// 【経験値の流れ】敵を倒すと欠片と同じ値の経験値が入る（PerkPresenter が CombatEventHub から橋渡し）。
    /// レベルが上がるたびに「選べる回数」と「選び直しの権利」が 1 つずつ増える。戦いの最中には選ばせないので、回数はためておく。
    /// 【章をまたがない】持ち主の章（RegionId）が違えば Begin で全部捨てる。同じ章の「つづきから」では残る。
    /// 【死んだ時】何も失わない（このモデルは死亡に触れない）。
    /// 【しぶとさ】倒れる一撃を 1 度だけ耐える権利をここで持つ（灯火台で休むと戻る。シーンを読み直すと戻る＝保存しない）。
    /// </summary>
    public sealed class PerkModel : IDisposable
    {
        [Serializable]
        sealed class Save
        {
            public int Xp;
            public List<int> OwnedIds = new();
            public List<int> OwnedLevels = new();
            public int Rerolls;
            public List<int> Pending = new();
            public int MusouBlessings; // 保存済みの撃破報酬。再入場で重複して渡さない。
            public bool MusouRareNext;
            public int Picks;           // 選んだ回数（最初の 1 回の判定に使う）
            public bool TutorialGiven;  // チュートリアルの終わりの 1 レベルを与えたか（章を読み直して二重に与えない）
            // 宝箱の欠片（その章だけの小さな強化。Save ごと章が変わると捨てられる）。古いセーブには無い＝0 で読まれる。
            public int ChestHp;
            public int ChestEstus;
            public int ChestSpirit;
            public List<int> PickLog = new(); // 選んだカードの番号を選んだ順に（段階を上げた選択も 1 回。同数の系統の決着と、最後に選んだ特殊攻撃の判定に使う）
            // 金の祝福（12-06）。古いセーブには無い＝0／false で読まれる。
            public int GoldenFamilyPlus1;   // 黄金の系統を取った時の系統（+1。0＝取っていない。JsonUtility は null を持てないので 1 ずらす）
            public bool RebirthUsed;        // フェニックスを使ったか（1 走りに 1 度）
        }

        readonly IReadOnlyList<PerkDefinition> _all;
        readonly IPerkStore _store;
        readonly System.Random _rng;
        Save _save = new();
        string _region = "";

        readonly ReactiveProperty<int> _level = new(1);
        readonly ReactiveProperty<int> _xp = new(0);
        readonly ReactiveProperty<int> _pendingCount = new(0);
        readonly ReactiveProperty<int> _rerolls = new(0);
        readonly Subject<int> _levelUps = new();
        readonly Subject<int> _perkChanged = new();
        readonly ReactiveProperty<BuildState> _build = new(BuildState.Empty);
        readonly Subject<string> _specialSetChanged = new();

        List<PerkCard> _offer;                // 今出している 3 枚（選ぶまで同じ。閉じて開き直しても変わらない）
        PickKind _offerKind;
        PerkDefinition _offerGold;            // この機会で引いた金（無ければ null）。選び直しでも残す＝選び直しで金を釣れない
        int _offerExtraPicks;                 // ダブルピック：この機会であと何枚おまけに選べるか
        readonly Subject<Unit> _rebirths = new();

        public PerkModel(IReadOnlyList<PerkDefinition> all, IPerkStore store, System.Random rng = null)
        {
            _all = all ?? Array.Empty<PerkDefinition>();
            _store = store;
            _rng = rng ?? new System.Random(Environment.TickCount);
        }

        /// <summary>この章で強化を使うか（章のシーン以外＝祠・試作では false）。false の間は何も起きない。</summary>
        public bool Enabled { get; private set; }

        public string Region => _region;
        public ReadOnlyReactiveProperty<int> Level => _level;
        /// <summary>この章で貯めた経験値の合計。</summary>
        public ReadOnlyReactiveProperty<int> Xp => _xp;
        /// <summary>選べる回数（ためた分）。</summary>
        public ReadOnlyReactiveProperty<int> PendingCount => _pendingCount;
        /// <summary>選び直しの権利の残り。</summary>
        public ReadOnlyReactiveProperty<int> Rerolls => _rerolls;
        /// <summary>レベルが上がった（値は新しいレベル。1 度に複数上がれば複数回流れる）。</summary>
        public Observable<int> LevelUps => _levelUps;
        /// <summary>強化を選んだ（値は強化の番号）。回復薬の本数など、すぐ反映したい物が受ける。</summary>
        public Observable<int> PerkChanged => _perkChanged;
        /// <summary>系統ごとの枚数・一番多い系統・共鳴／極みの段階（見た目・HUD が購読する）。</summary>
        public ReadOnlyReactiveProperty<BuildState> Build => _build;
        /// <summary>天空の極みの竜巻（着地のたびに出る）。PlayerPresenter が当たりを、BuildVisualsPresenter が見た目を受け持つため、両方へ注入済みの PerkModel に持たせる。</summary>
        public SkyTornado Tornado { get; } = new SkyTornado();
        /// <summary>灯の精の群れ（位置と局面）。PlayerPresenter が動かし、BuildVisualsPresenter→WispOrbs が描くため、Tornado と同じく両方へ注入済みの PerkModel に持たせる。</summary>
        public WispSwarm Wisps { get; } = new WispSwarm();
        /// <summary>特殊攻撃のカードを選んだ（値は組の番号。PerkPresenter が PlayerModel.SpecialSet を差し替える）。</summary>
        public Observable<string> SpecialSetChanged => _specialSetChanged;

        /// <summary>金の祝福を引くか（無双の第 1 章だけ true。PerkPresenter が入れる）。</summary>
        public bool GoldEnabled { get; set; }

        /// <summary>【デバッグ・テスト用】金の出る率を上書きする（1 なら毎回出る。null＝ふつう）。</summary>
        public float? GoldChanceOverride { get; set; }

        /// <summary>フェニックスで立ち上がった瞬間（PlayerPresenter が周りを焼き、LifeFlamePresenter が命火を満たす）。</summary>
        public Observable<Unit> Rebirths => _rebirths;

        /// <summary>ダブルピック：今の機会であと何枚おまけに選べるか（画面の「この後あと n 回」に足す）。</summary>
        public int ExtraPicksInOffer => _save.Pending.Count > 0 ? _offerExtraPicks : 0;

        /// <summary>今の特殊攻撃の組の番号（最後に選んだ特殊攻撃のカード。無ければ空）。</summary>
        public string CurrentSpecialSetId
        {
            get
            {
                for (int i = _save.PickLog.Count - 1; i >= 0; i--)
                {
                    var d = Find(_save.PickLog[i]);
                    if (d != null && d.IsSpecialSet) return d.SpecialSetId;
                }
                // 古いセーブ（履歴なし）は持っているカードの中から。
                foreach (int id in _save.OwnedIds)
                {
                    var d = Find(id);
                    if (d != null && d.IsSpecialSet) return d.SpecialSetId;
                }
                return "";
            }
        }

        public int XpIntoLevel => PerkRules.XpIntoLevel(_xp.Value);
        public int XpForNext => PerkRules.XpToNext(_level.Value);
        public float XpRatio => _level.Value >= PerkRules.MaxLevel ? 1f : Mathf.Clamp01(XpIntoLevel / (float)Mathf.Max(1, XpForNext));
        public int Picks => _save.Picks;

        // ---------------------------------------------------------------- 章の始まり

        /// <summary>
        /// 章（地方）に入った。保存の持ち主が同じ章なら読み込み、違えば全部捨てて新しく始める。
        /// regionId が空・祠（hub）なら強化を使わない（保存にも触れない）。
        /// </summary>
        public void Begin(string regionId)
        {
            _region = regionId ?? "";
            Enabled = !string.IsNullOrEmpty(_region) && _region != "hub";
            _offer = null;
            _offerGold = null;
            _offerExtraPicks = 0;
            if (!Enabled) { _save = new Save(); Refresh(); return; }

            if (_store != null && _store.Region == _region && !string.IsNullOrEmpty(_store.Json))
            {
                try { _save = JsonUtility.FromJson<Save>(_store.Json) ?? new Save(); }
                catch (ArgumentException) { _save = new Save(); }
            }
            else
            {
                _save = new Save();
                Persist(immediate: true); // 持ち主の章を書き換える（前の章の強化をここで捨てる）
            }
            _endureUsed = false;
            Refresh();
        }

        void Refresh()
        {
            _xp.Value = _save.Xp;
            _level.Value = PerkRules.LevelFor(_save.Xp);
            _pendingCount.Value = _save.Pending.Count;
            _rerolls.Value = _save.Rerolls;
            RecomputeBuild();
        }

        /// <summary>持っているカードの系統を数え直す。変わった時だけ通知される（BuildState が値で比べる）。</summary>
        void RecomputeBuild()
        {
            var owned = new List<PerkFamily>();
            foreach (int id in _save.OwnedIds) { var d = Find(id); if (d != null) owned.Add(d.Family); }
            var history = new List<PerkFamily>();
            var log = _save.PickLog.Count > 0 ? _save.PickLog : _save.OwnedIds;
            foreach (int id in log) { var d = Find(id); if (d != null) history.Add(d.Family); }
            string setId = CurrentSpecialSetId;
            var selectedSet = TinkerTinker.PlayerController.SpecialSets.Find(setId);
            // 未選択・旧番号の初期セットも、プレイヤーの初期状態と同じく祓いとして数える。
            bool usesPurify = Enabled && (selectedSet == null || selectedSet.Id == TinkerTinker.PlayerController.SpecialSets.PurifyId);
            var next = BuildStates.Compute(owned, history, usesPurify);
            if (!next.Equals(_build.Value)) _build.Value = next;
        }

        // ---------------------------------------------------------------- 経験値とレベル

        /// <summary>経験値を足す。上がったレベルの数だけ「選べる回数」と「選び直しの権利」が増える。上がったら true。</summary>
        public bool AddXp(int amount)
        {
            if (!Enabled || amount <= 0) return false;
            int before = PerkRules.LevelFor(_save.Xp);
            _save.Xp += amount;
            int after = PerkRules.LevelFor(_save.Xp);
            _xp.Value = _save.Xp;
            _level.Value = after;
            for (int l = before + 1; l <= after; l++)
            {
                _save.Pending.Add((int)PickKind.Level);
                _save.Rerolls++;
                _levelUps.OnNext(l);
            }
            _pendingCount.Value = _save.Pending.Count;
            _rerolls.Value = _save.Rerolls;
            Persist(immediate: after > before);
            return after > before;
        }

        /// <summary>
        /// チュートリアルの終わり：次のレベルまでに足りない分の経験値を与える（最初の 1 回を必ず来させる）。
        /// 一度だけ（章を読み直しても与えない）。与えたら true。
        /// </summary>
        public bool GrantTutorialLevel()
        {
            if (!Enabled || _save.TutorialGiven || _save.Picks > 0 || _level.Value > 1) return false;
            _save.TutorialGiven = true;
            return AddXp(PerkRules.FirstLevelXp - PerkRules.XpIntoLevel(_save.Xp));
        }

        /// <summary>機騎士・ボスを倒した／宝箱を開けた：選べる回数を 1 つ足す（選び直しの権利は増えない）。</summary>
        public void EnqueuePick(PickKind kind)
        {
            if (!Enabled) return;
            _save.Pending.Add((int)kind);
            _pendingCount.Value = _save.Pending.Count;
            Persist(immediate: true);
        }

        public void UpgradeNextMusouBlessing()
        {
            if (!Enabled || _save.MusouRareNext) return;
            _save.MusouRareNext = true;
            Persist(immediate: true);
        }

        /// <summary>
        /// 章の開始時に 1 回分の初期祝福を付与する（まだ 1 枚も選んでおらず、保留も無い新規開始時だけ）。
        /// 【なぜ】試遊「各章の最初に祝福を選ばせてもいいかも」：最初からビルドの方向性を持って戦えるようにする。
        /// </summary>
        public void GrantInitialMusouBlessing()
        {
            if (!Enabled) return;
            if (_save.MusouBlessings > 0 || _save.Pending.Count > 0 || _save.Picks > 0) return;
            _save.Pending.Add((int)PickKind.Level);
            _pendingCount.Value = _save.Pending.Count;
            Persist(immediate: true);
        }

        /// <summary>
        /// 祠の再出撃ブリーフィングで選んだ特定の祝福を直接 1 段階付与する（対象が見つかり付与できたらその定義を返す）。
        /// </summary>
        public PerkDefinition GrantSpecificPerk(int perkId)
        {
            if (!Enabled || perkId <= 0) return null;
            var def = Find(perkId);
            if (def == null || !def.Implemented) return null;
            int idx = _save.OwnedIds.IndexOf(perkId);
            if (idx >= 0)
            {
                if (_save.OwnedLevels[idx] >= def.MaxLevel) return def;
                _save.OwnedLevels[idx]++;
            }
            else
            {
                _save.OwnedIds.Add(perkId);
                _save.OwnedLevels.Add(1);
            }
            _save.Picks++;
            _save.PickLog.Add(perkId);
            RecomputeBuild();
            Persist(immediate: true);
            _perkChanged.OnNext(perkId);
            return def;
        }

        public void GrantMusouBlessings(int kills)
        {
            if (!Enabled) return;
            int reached = TinkerTinker.Grunt.MusouRunRules.ReachedBlessings(kills);
            if (reached <= _save.MusouBlessings) return;
            // 到達番号と選択権を同じ保存に含める。
            while (_save.MusouBlessings < reached)
            {
                _save.Pending.Add((int)(_save.MusouRareNext ? PickKind.MusouCaptain : PickKind.Level));
                _save.MusouRareNext = false;
                _save.MusouBlessings++;
                _save.Rerolls++;
            }
            _rerolls.Value = _save.Rerolls;
            _pendingCount.Value = _save.Pending.Count;
            Persist(immediate: true);
        }

        // ---------------------------------------------------------------- 灯火台で休む・宝箱（その章だけの小さな強化）

        /// <summary>
        /// 灯火台で休んだ：選び直しの権利を 1 つ足す（ためておける。レベルアップでも増える）。強化を使わない場面（祠・試作）では何もしない。
        /// 休むたびに増えるので、強化のカードを選ぶ前でも足される（開いた時にまとめて使える）。
        /// </summary>
        public bool AddReroll(int amount = 1)
        {
            if (!Enabled || amount <= 0) return false;
            _save.Rerolls += amount;
            _rerolls.Value = _save.Rerolls;
            Persist(immediate: true);
            return true;
        }

        /// <summary>
        /// 宝箱の欠片を 1 つ足す（体力・回復薬・気力）。この章のセーブに入り、別の章へ入ると消える。
        /// 強化を使わない場面では何もしない（false）。
        /// </summary>
        public bool AddChestBoost(TinkerTinker.GameFlow.TreasureKind kind)
        {
            if (!Enabled) return false;
            switch (kind)
            {
                case TinkerTinker.GameFlow.TreasureKind.Vitality: _save.ChestHp++; break;
                case TinkerTinker.GameFlow.TreasureKind.Estus: _save.ChestEstus++; break;
                case TinkerTinker.GameFlow.TreasureKind.Spirit: _save.ChestSpirit++; break;
            }
            Persist(immediate: true);
            return true;
        }

        public int ChestHpShards => _save.ChestHp;
        public int ChestEstusShards => _save.ChestEstus;
        public int ChestSpiritShards => _save.ChestSpirit;

        /// <summary>この章の宝箱による最大 HP の上乗せ（基本の最大 HP に対する割合）。</summary>
        public float ChestHpBonus(float baseMaxHp) => TinkerTinker.GameFlow.TreasureRewards.HpBonus(baseMaxHp, _save.ChestHp);
        /// <summary>この章の宝箱による最大気力の上乗せ。</summary>
        public float ChestSpiritBonus => TinkerTinker.GameFlow.TreasureRewards.SpiritBonus(_save.ChestSpirit);
        /// <summary>この章の宝箱による回復薬の増加本数。</summary>
        public int ChestEstusBonus => TinkerTinker.GameFlow.TreasureRewards.EstusBonus(_save.ChestEstus);

        // ---------------------------------------------------------------- 持っている強化

        /// <summary>強化の段階（持っていなければ 0）。</summary>
        public int LevelOf(int perkId)
        {
            int i = _save.OwnedIds.IndexOf(perkId);
            return i >= 0 ? _save.OwnedLevels[i] : 0;
        }

        /// <summary>手に入れた順の（強化の定義, 段階）。</summary>
        public IEnumerable<(PerkDefinition def, int level)> Owned()
        {
            foreach (int id in _save.OwnedIds)
            {
                var def = Find(id);
                if (def != null) yield return (def, LevelOf(id));
            }
        }

        public int MusouBlessingLevel => _save.MusouBlessings + 1;

        public int OwnedCount => _save.OwnedIds.Count;

        /// <summary>番号から定義を引く（一覧に無ければ null）。</summary>
        public PerkDefinition Find(int id)
        {
            foreach (var p in _all) if (p != null && p.Id == id) return p;
            return null;
        }

        // ---------------------------------------------------------------- 選ぶ

        /// <summary>次に選ぶ機会の種類（待っていなければ null）。</summary>
        public PickKind? NextPick => _save.Pending.Count > 0 ? (PickKind)_save.Pending[0] : null;

        /// <summary>
        /// 今出すカード（待っていなければ空）。選ぶまで同じ 3 枚（閉じて開き直しても変わらない）。
        /// 最初の 1 回（まだ 1 つも選んでいない）は 回避・通常攻撃・生存 から 1 枚ずつ。
        /// </summary>
        public IReadOnlyList<PerkCard> CurrentOffer()
        {
            if (!Enabled || _save.Pending.Count == 0) return Array.Empty<PerkCard>();
            var kind = (PickKind)_save.Pending[0];
            if (_offer == null || _offerKind != kind)
            {
                _offerKind = kind;
                _offerGold = RollGold(kind);
                _offerExtraPicks = kind != PickKind.Chest && LevelOf(PerkIds.GoldTwin) > 0 ? GoldBlessingRules.TwinPicks - 1 : 0;
                _offer = DrawCards(kind, null);
            }
            return _offer;
        }

        readonly HashSet<int> _excluded = new();

        /// <summary>
        /// この遊び方では出さない強化（無双の第 1 章の命火では回復薬が無いので「予備の回復薬」を出さない）。
        /// 引き直し・足りない時の埋め直しでも出ないよう、引く前の一覧から外す。
        /// </summary>
        public void Exclude(int perkId)
        {
            if (_excluded.Add(perkId)) _offer = null;
        }

        /// <summary>
        /// この章で出す系統を絞る（共通はいつも出る）。2026-12-06 ユーザー：9 系統が毎回全部出ると、どの章でも同じビルドを
        /// 試しがちになる → 章ごとに 4 系統＋共通に絞り、章が変わると手に入る技が変わるようにする。
        /// 今出ているカード（選びかけ）は引き直さない＝既に持っている他の系統のカードはそのまま残る。
        /// </summary>
        public void RestrictFamilies(IReadOnlyCollection<PerkFamily> allowed)
        {
            if (allowed == null || allowed.Count == 0) return;
            foreach (var p in _all)
            {
                if (p == null || p.Family == PerkFamily.Common) continue;
                bool ok = false;
                foreach (var f in allowed) if (f == p.Family) { ok = true; break; }
                if (!ok) Exclude(p.Id);
            }
        }

        IReadOnlyList<PerkDefinition> Drawable()
        {
            if (_excluded.Count == 0) return _all;
            var list = new List<PerkDefinition>(_all.Count);
            foreach (var p in _all) if (p != null && !_excluded.Contains(p.Id)) list.Add(p);
            return list;
        }

        List<PerkCard> DrawCards(PickKind kind, ICollection<int> avoid)
        {
            bool first = _save.Picks == 0 && kind == PickKind.Level;
            var defs = PerkDraw.Draw(Drawable(), LevelOf, kind, first, _rng, kind == PickKind.Chest ? 2 : 3, avoid,
                                     _build.Value, CurrentSpecialSetId.Length > 0);
            var cards = new List<PerkCard>(defs.Count + 1);
            foreach (var d in defs) cards.Add(MakeCard(d));
            // 金：3 枚のうち最後の 1 枚と置き換える（カードが足りない時は足す）。
            if (_offerGold != null)
            {
                var gold = new PerkCard(_offerGold, 1);
                if (cards.Count >= 3) cards[cards.Count - 1] = gold;
                else cards.Add(gold);
            }
            return cards;
        }

        /// <summary>選ぶと何段階になるかを決めてカードにする（黄金の系統の系統は、いきなり段階 2）。</summary>
        PerkCard MakeCard(PerkDefinition d)
        {
            int level = LevelOf(d.Id) + 1;
            if (_save.GoldenFamilyPlus1 > 0 && d.Kind == PerkKind.Perk && (int)d.Family == _save.GoldenFamilyPlus1 - 1) level = d.MaxLevel;
            return new PerkCard(d, level);
        }

        /// <summary>
        /// この機会で金を引くか（【金の出る率】で 1 回だけ）。当たれば、まだ持っていない・この章で出せる金から 1 枚。
        /// 黄金の系統は「一番多い系統」がある時だけ（まだ何も無い時に取っても何も起きないため）。
        /// </summary>
        PerkDefinition RollGold(PickKind kind)
        {
            if (!GoldEnabled || !Enabled) return null;
            float chance = kind == PickKind.Chest ? 0f : GoldChanceOverride ?? GoldBlessingRules.ChanceFor(kind);
            if (!GoldBlessingRules.Rolled(_rng.NextDouble(), chance)) return null;
            var pool = new List<PerkDefinition>();
            foreach (var p in _all)
            {
                if (p == null || !p.IsGold || !p.Implemented || _excluded.Contains(p.Id) || LevelOf(p.Id) > 0) continue;
                if (p.Id == PerkIds.GoldenFamily && !GoldenFamilyUseful()) continue;
                pool.Add(p);
            }
            return pool.Count == 0 ? null : pool[_rng.Next(pool.Count)];
        }

        /// <summary>選び直す（権利が 1 つ減る）。今出ている強化を避けて引き直す。権利が無ければ false。</summary>
        public bool Reroll()
        {
            if (!Enabled || _save.Pending.Count == 0 || _save.Rerolls <= 0) return false;
            var current = CurrentOffer();
            var avoid = new List<int>();
            foreach (var c in current) avoid.Add(c.Definition.Id);
            _save.Rerolls--;
            _rerolls.Value = _save.Rerolls;
            _offer = DrawCards((PickKind)_save.Pending[0], avoid); // 金（_offerGold）は引き直さずに残る
            Persist(immediate: true);
            return true;
        }

        /// <summary>出せる強化が 1 つも無い（全部最大など）時に、待っている機会を捨てる（画面が開けないまま溜まり続けないように）。</summary>
        public void DiscardPending()
        {
            if (_save.Pending.Count == 0) return;
            _save.Pending.RemoveAt(0);
            _offer = null;
            _offerGold = null;
            _offerExtraPicks = 0;
            _pendingCount.Value = _save.Pending.Count;
            Persist(immediate: true);
        }

        /// <summary>今のカードの index 番目を選ぶ。段階が 1 つ上がり、選べる回数が 1 つ減る。選べたら true。</summary>
        public bool Choose(int index)
        {
            var offer = CurrentOffer();
            if (index < 0 || index >= offer.Count) return false;
            var card = offer[index];
            int id = card.Definition.Id;
            int i = _save.OwnedIds.IndexOf(id);
            if (i >= 0) _save.OwnedLevels[i] = card.NewLevel;
            else { _save.OwnedIds.Add(id); _save.OwnedLevels.Add(card.NewLevel); }
            if (id == PerkIds.GoldenFamily) ApplyGoldenFamily();
            _save.Picks++;
            _save.PickLog.Add(id);
            if (card.Definition.IsGold) _offerGold = null;
            if (_offerExtraPicks > 0 && offer.Count > 1)
            {
                // ダブルピック：同じ機会の残りのカードから、もう 1 枚選べる（選んだ物だけ抜く。段階は今の持ち物で作り直す）。
                _offerExtraPicks--;
                var rest = new List<PerkCard>(offer.Count - 1);
                for (int k = 0; k < offer.Count; k++)
                    if (k != index) rest.Add(offer[k].Definition.IsGold ? offer[k] : MakeCard(offer[k].Definition));
                _offer = rest;
            }
            else
            {
                _save.Pending.RemoveAt(0);
                _offer = null;
                _offerGold = null;
                _offerExtraPicks = 0;
            }
            _pendingCount.Value = _save.Pending.Count;
            RecomputeBuild();
            Persist(immediate: true);
            _perkChanged.OnNext(id);
            if (card.Definition.IsSpecialSet) _specialSetChanged.OnNext(card.Definition.SpecialSetId);
            return true;
        }

        /// <summary>
        /// 【デバッグ・テスト用】選ぶ機会を使わずに強化を直接持たせる（段階は level まで。未実装のカードも可）。
        /// 系統の数え方・見た目の確認に使う。保存もする。
        /// </summary>
        public void DebugGrant(int id, int level = 1)
        {
            if (!Enabled || Find(id) == null) return;
            level = Mathf.Clamp(level, 1, Find(id).MaxLevel);
            int i = _save.OwnedIds.IndexOf(id);
            if (i >= 0) _save.OwnedLevels[i] = level;
            else { _save.OwnedIds.Add(id); _save.OwnedLevels.Add(level); }
            _save.PickLog.Add(id);
            _offer = null;
            RecomputeBuild();
            Persist(immediate: true);
            _perkChanged.OnNext(id);
            var def = Find(id);
            if (def.IsSpecialSet) _specialSetChanged.OnNext(def.SpecialSetId);
        }

        /// <summary>
        /// 黄金の系統：今一番多い系統の祝福を全部段階 2 にし、この先その系統のカードも段階 2 で出す（MakeCard）。
        /// 一番多い系統は、この金を取る前の数え方（金は共通なので系統の数を変えない）。
        /// </summary>
        void ApplyGoldenFamily()
        {
            var build = _build.Value;
            if (!build.HasDominant) return;
            _save.GoldenFamilyPlus1 = (int)build.Dominant + 1;
            for (int k = 0; k < _save.OwnedIds.Count; k++)
            {
                var d = Find(_save.OwnedIds[k]);
                if (d != null && d.Kind == PerkKind.Perk && d.Family == build.Dominant) _save.OwnedLevels[k] = d.MaxLevel;
            }
        }

        /// <summary>
        /// 黄金の系統を出してよいか：一番多い系統のふつうの祝福を 1 枚以上持っている時だけ。
        /// （何も持っていない最初は、特殊攻撃の初期の組が「祓い」と数えられて一番多い系統になるが、第 1 章では祓いは出ない＝取っても何も起きない。12-06 テストで発覚）
        /// </summary>
        bool GoldenFamilyUseful()
        {
            var build = _build.Value;
            if (!build.HasDominant) return false;
            foreach (var (def, level) in Owned())
                if (def.Kind == PerkKind.Perk && def.Family == build.Dominant) return true;
            return false;
        }

        /// <summary>黄金の系統で段階 2 になった系統（無ければ null）。</summary>
        public PerkFamily? GoldenFamily => _save.GoldenFamilyPlus1 > 0 ? (PerkFamily)(_save.GoldenFamilyPlus1 - 1) : null;

        // ---------------------------------------------------------------- フェニックス（命火が尽きた時に 1 度だけ立ち上がる）

        /// <summary>立ち上がれるか調べ、立ち上がるなら権利を使って知らせる（命火を満たすのは呼び出し側）。</summary>
        public bool TryConsumeRebirth()
        {
            if (!Enabled || _save.RebirthUsed || LevelOf(PerkIds.GoldRebirth) <= 0) return false;
            _save.RebirthUsed = true;
            Persist(immediate: true);
            _rebirths.OnNext(Unit.Default);
            return true;
        }

        public bool RebirthReady => Enabled && !_save.RebirthUsed && LevelOf(PerkIds.GoldRebirth) > 0;

        // ---------------------------------------------------------------- しぶとさ（倒れる一撃を 1 度だけ耐える）

        bool _endureUsed;

        /// <summary>倒れる一撃を耐えられるか調べ、耐えるなら権利を使う（HP を 1 にするのは呼び出し側）。</summary>
        public bool TryConsumeEndure()
        {
            if (!Enabled || _endureUsed || LevelOf(PerkIds.Tenacity) <= 0) return false;
            _endureUsed = true;
            return true;
        }

        /// <summary>灯火台で休んだ：耐える権利が戻る。</summary>
        public void RestoreEndure() => _endureUsed = false;

        public bool EndureReady => Enabled && !_endureUsed && LevelOf(PerkIds.Tenacity) > 0;

        // ---------------------------------------------------------------- 保存

        void Persist(bool immediate)
        {
            if (!Enabled || _store == null) return;
            _store.Write(_region, JsonUtility.ToJson(_save), immediate);
        }

        public void Dispose()
        {
            _level.Dispose();
            _xp.Dispose();
            _pendingCount.Dispose();
            _rerolls.Dispose();
            _levelUps.Dispose();
            _perkChanged.Dispose();
            _build.Dispose();
            _specialSetChanged.Dispose();
            _rebirths.Dispose();
        }
    }
}

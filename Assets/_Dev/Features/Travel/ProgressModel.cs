using System;
using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Travel
{
    /// <summary>進み具合の保存先（テストで差し替えられるように）。</summary>
    public interface IProgressStorage
    {
        string Load();
        void Save(string json);
    }

    /// <summary>PlayerPrefs に JSON で保存する（シーンをまたいでも、ゲームを閉じても残る＝ソウルライクのセーブ）。</summary>
    public sealed class PlayerPrefsProgressStorage : IProgressStorage
    {
        const string Key = "TinkerTinker.Progress";

        public string Load() => PlayerPrefs.GetString(Key, "");

        public void Save(string json)
        {
            PlayerPrefs.SetString(Key, json);
            PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// 旅の進み具合（どの地方の赤い光を祓ったか・どの章のあらすじを見たか）。
    ///
    /// 【なぜ保存するか】地方ごとにシーンが分かれ、シーンを読み込むと VContainer のスコープも作り直される
    /// （static な状態は使わない方針）。そこで変わるたびに保存先へ書き、各シーンの始めに読み直す。
    /// 地方の名前（RegionId）は StageDefinition.RegionId と TravelGate の解錠条件で共通に使う文字列。
    /// </summary>
    public sealed class ProgressModel
    {
        /// <summary>章ごとのクリア記録（前回のプレイログ＋ベスト記録）。JsonUtility で保存する。</summary>
        [Serializable]
        public sealed class ChapterRunRecord
        {
            public string RegionId = "";
            public int ClearCount;
            public float LastSeconds;
            public float BestSeconds;
            public int LastDeaths;
            public int LastMaxCombo;
            public int BestMaxCombo;
            public string LastRank = "";
            public string LastRankTitle = "";
            public int LastMinFlamePercent;
        }

        [Serializable]
        sealed class Data
        {
            public List<string> Cleared = new();
            public List<string> SeenOpening = new();
            public List<string> OpenedDoors = new();
            public List<string> OpenedChests = new();
            public string LastScene = ""; // 最後にいたシーン（タイトルの「つづきから」の行き先）
            public List<string> MapReveals = new(); // 地図の見えた所（「地方:a番号 / s番号 / m x,z」）
            public List<string> SwitchesOn = new(); // 入っている仕掛け（水門など。「地方:sluice:east」）
            // 2026-11-17：欠片・能力値の段・剣と防具の鍛錬・強化石・残り火・宝箱の灯片の数は撤去した。
            // 古いセーブにこれらの項目が残っていても JsonUtility は未知の項目を読み飛ばすので壊れない（書き直すと消える）。
            // 章ごとの強化（Perks/PerkModel）。持ち主の章と、強化・経験値の JSON。別の章に入ると PerkModel が書き換える。
            public string PerkRegion = "";
            public string PerkJson = "";
            // クリア済み章のプレイログと、祠から再出撃する時に選んだ最初の祝福 ID。
            public List<ChapterRunRecord> Records = new();
            public string PendingPerkRegion = "";
            public int PendingPerkId;
        }

        readonly IProgressStorage _storage;
        Data _data;

        public ProgressModel(IProgressStorage storage)
        {
            _storage = storage;
            _data = Parse(storage.Load());
        }

        static Data Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return new Data();
            try { return JsonUtility.FromJson<Data>(json) ?? new Data(); }
            catch (ArgumentException) { return new Data(); } // 壊れた保存は最初からに（遊べなくなるよりよい）
        }

        public bool IsCleared(string regionId) => !string.IsNullOrEmpty(regionId) && _data.Cleared.Contains(regionId);

        public int ClearedCount => _data.Cleared.Count;

        public void MarkCleared(string regionId)
        {
            if (string.IsNullOrEmpty(regionId) || _data.Cleared.Contains(regionId)) return;
            _data.Cleared.Add(regionId);
            Save();
        }

        /// <summary>章クリア時のプレイログを保存する（最新結果＋ベストタイム・最高連撃・クリア回数）。</summary>
        public void RecordChapterClear(string regionId, float elapsedSeconds, int deaths, int maxCombo, string rank, string rankTitle, int minFlamePercent)
        {
            if (string.IsNullOrEmpty(regionId)) return;
            _data.Records ??= new List<ChapterRunRecord>();
            ChapterRunRecord rec = null;
            foreach (var r in _data.Records)
                if (r != null && r.RegionId == regionId) { rec = r; break; }
            if (rec == null)
            {
                rec = new ChapterRunRecord { RegionId = regionId };
                _data.Records.Add(rec);
            }
            rec.ClearCount++;
            rec.LastSeconds = Mathf.Max(0f, elapsedSeconds);
            rec.BestSeconds = rec.BestSeconds <= 0f ? rec.LastSeconds : Mathf.Min(rec.BestSeconds, rec.LastSeconds);
            rec.LastDeaths = Mathf.Max(0, deaths);
            rec.LastMaxCombo = Mathf.Max(0, maxCombo);
            rec.BestMaxCombo = Mathf.Max(rec.BestMaxCombo, rec.LastMaxCombo);
            rec.LastRank = rank ?? "";
            rec.LastRankTitle = rankTitle ?? "";
            rec.LastMinFlamePercent = Mathf.Clamp(minFlamePercent, 0, 100);
            Save();
        }

        /// <summary>指定した章のプレイ記録を返す（未記録なら null）。</summary>
        public ChapterRunRecord GetChapterRecord(string regionId)
        {
            if (string.IsNullOrEmpty(regionId) || _data.Records == null) return null;
            foreach (var r in _data.Records)
                if (r != null && r.RegionId == regionId) return r;
            return null;
        }

        /// <summary>祠の再出撃ブリーフィングで選んだ「最初の祝福」を次の章へ引き継ぐ。</summary>
        public void SetPendingStartingPerk(string regionId, int perkId)
        {
            _data.PendingPerkRegion = perkId > 0 ? (regionId ?? "") : "";
            _data.PendingPerkId = perkId > 0 ? perkId : 0;
            Save();
        }

        /// <summary>引き継がれた「最初の祝福」を 1 回だけ取り出して消費する（該当しない章なら 0）。</summary>
        public int ConsumePendingStartingPerk(string regionId)
        {
            if (_data.PendingPerkId <= 0 || string.IsNullOrEmpty(regionId) || _data.PendingPerkRegion != regionId) return 0;
            int id = _data.PendingPerkId;
            _data.PendingPerkId = 0;
            _data.PendingPerkRegion = "";
            Save();
            return id;
        }

        /// <summary>その章のあらすじを見たか（2 回目からは地方へ入っても語りを出さない）。</summary>
        public bool HasSeenOpening(string regionId) => !string.IsNullOrEmpty(regionId) && _data.SeenOpening.Contains(regionId);

        public void MarkOpeningSeen(string regionId)
        {
            if (string.IsNullOrEmpty(regionId) || _data.SeenOpening.Contains(regionId)) return;
            _data.SeenOpening.Add(regionId);
            Save();
        }

        /// <summary>近道の扉を開けたか（鍵は「地方:扉の id」）。</summary>
        public bool IsDoorOpen(string key) => !string.IsNullOrEmpty(key) && _data.OpenedDoors.Contains(key);

        public void MarkDoorOpen(string key)
        {
            if (string.IsNullOrEmpty(key) || _data.OpenedDoors.Contains(key)) return;
            _data.OpenedDoors.Add(key);
            Save();
        }

        /// <summary>宝箱を開けたか（鍵は「地方:宝箱の id」）。</summary>
        public bool IsChestOpened(string key) => !string.IsNullOrEmpty(key) && _data.OpenedChests.Contains(key);

        /// <summary>
        /// 宝箱を開けたと記録する。同じ宝箱は 1 回だけ（2 回目は false＝何も増えない）。
        /// 中身の効果（体力・回復薬・気力の欠片）は章ごとの強化のセーブ（PerkModel.AddChestBoost）が持つ＝別の章へ入ると消える。
        /// </summary>
        public bool OpenChest(string key)
        {
            if (string.IsNullOrEmpty(key) || _data.OpenedChests.Contains(key)) return false;
            _data.OpenedChests.Add(key);
            Save();
            return true;
        }

        /// <summary>その地方の地図で見えた所の鍵（「a3」「s12」「m-62,2」など、地方の名前を除いた部分）。</summary>
        public IEnumerable<string> MapRevealsOf(string regionId)
        {
            string prefix = (regionId ?? "") + ":";
            foreach (var k in _data.MapReveals)
                if (k.StartsWith(prefix)) yield return k.Substring(prefix.Length);
        }

        /// <summary>地図で新しく見えた所をまとめて保存する（増えた時だけ書く）。</summary>
        public void AddMapReveals(string regionId, IEnumerable<string> keys)
        {
            string prefix = (regionId ?? "") + ":";
            bool changed = false;
            foreach (var k in keys)
            {
                string full = prefix + k;
                if (_data.MapReveals.Contains(full)) continue;
                _data.MapReveals.Add(full);
                changed = true;
            }
            if (changed) Save();
        }

        /// <summary>仕掛け（水門など）が入っているか（鍵は「地方:種類:id」）。</summary>
        public bool IsSwitchOn(string key) => !string.IsNullOrEmpty(key) && _data.SwitchesOn.Contains(key);

        /// <summary>仕掛けを入れる／切る（変わった時だけ保存）。開け閉めし直せる仕掛け用（扉の MarkDoorOpen と違い戻せる）。</summary>
        public void SetSwitch(string key, bool on)
        {
            if (string.IsNullOrEmpty(key) || _data.SwitchesOn.Contains(key) == on) return;
            if (on) _data.SwitchesOn.Add(key); else _data.SwitchesOn.Remove(key);
            Save();
        }

        /// <summary>最後にいたシーン（地方か祠）。空ならまだ遊んでいない。</summary>
        public string LastScene => _data.LastScene ?? "";

        /// <summary>何か進み具合があるか（タイトルの「つづきから」を押せるか）。</summary>
        public bool HasAnyProgress => !string.IsNullOrEmpty(_data.LastScene) || _data.Cleared.Count > 0 || _data.SeenOpening.Count > 0;

        /// <summary>今いるシーンを覚える（各シーンの始めに GameFlowPresenter が呼ぶ）。変わった時だけ保存する。</summary>
        public void SetLastScene(string path)
        {
            if (string.IsNullOrEmpty(path) || _data.LastScene == path) return;
            _data.LastScene = path;
            Save();
        }

        /// <summary>全部消して最初から（タイトルの「はじめから」用）。</summary>
        public void ResetAll()
        {
            _data = new Data();
            Save();
        }

        // ---------------------------------------------------------------- まとめて保存

        /// <summary>まとめて保存していない変更があれば保存する（経験値は倒すたびに増えるので、数秒おき・休んだ時・シーンを離れる時に書く）。</summary>
        public void Flush()
        {
            if (_dirty) Save();
        }

        bool _dirty;

        // ---------------------------------------------------------------- 章ごとの強化（保存の窓口。中身は Perks/PerkModel が決める）

        public string PerkRegion => _data.PerkRegion ?? "";
        public string PerkJson => _data.PerkJson ?? "";

        /// <summary>強化の保存。immediate=false は印だけ付けて、あとで Flush がまとめて書く（経験値は倒すたびに増えるため）。</summary>
        public void SetPerkState(string region, string json, bool immediate)
        {
            _data.PerkRegion = region ?? "";
            _data.PerkJson = json ?? "";
            if (immediate) Save(); else _dirty = true;
        }

        void Save()
        {
            _dirty = false;
            _storage.Save(JsonUtility.ToJson(_data));
        }
    }
}

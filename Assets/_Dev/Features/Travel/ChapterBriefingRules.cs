using System;

namespace TinkerTinker.Travel
{
    /// <summary>
    /// クリア済み章へ灯守の祠から再出撃する際に出す「出撃前ブリーフィング」の章データ（純粋 C#）。
    /// ステージ情報・攻略のコツ・開始時に選べる祝福 ID 一覧を章ごとに定義する。
    /// </summary>
    public readonly struct ChapterBriefingInfo
    {
        public readonly string Title;
        public readonly string StageInfo;
        public readonly string StrategyTip;
        /// <summary>最初の祝福の候補 ID（先頭 0 は「指定なし」）。</summary>
        public readonly int[] StartingPerkIds;

        public ChapterBriefingInfo(string title, string stageInfo, string strategyTip, int[] startingPerkIds)
        {
            Title = title;
            StageInfo = stageInfo;
            StrategyTip = strategyTip;
            StartingPerkIds = startingPerkIds ?? Array.Empty<int>();
        }
    }

    /// <summary>全 6 章のブリーフィング情報テーブル。</summary>
    public static class ChapterBriefingRules
    {
        public static ChapterBriefingInfo For(string regionId) => regionId switch
        {
            "ch1" => new ChapterBriefingInfo(
                "第一章　灯の草原",
                "エリア数：4（岩場 → 平原 → 森 → 塔跡）\n使徒：大剣の使徒ヴァルガ　／　聖骸：空墜ちの古竜ウラノス",
                "・精鋭を倒すと強化枠の祝福＋大きな種火が手に入る。\n・ウラノスの尾を斬り続けると部位破壊でき、尾の技を封じられる。",
                new[] { 0, 101, 171, 131, 111, 157, 158, 159 }),
            "ch2" => new ChapterBriefingInfo(
                "第二章　水没した港",
                "エリア数：3（埠頭 → 造船所 → 倉庫街）　戦場ギミック：火薬樽\n使徒：大槍の使徒グラウコス　／　聖骸：満潮の聖骸カルキノス",
                "・広場中央の光る火薬樽を斬ると大爆発で周囲を一掃できる。\n・カルキノスの大爪は部位破壊可能。第 2 形態の電撃リングはジャンプで回避。",
                new[] { 0, 121, 191, 161, 111, 157, 158, 159 }),
            "ch3" => new ChapterBriefingInfo(
                "第三章　霧の湿地",
                "エリア数：2（腐れ沼 → 水車場）　戦場ギミック：火種灯籠\n使徒：霧の使徒ネブラ　／　聖骸：澱み呑みの聖骸バトラクス",
                "・光る火種灯籠を斬ると霧を払い周囲を焼き払える。導きの灯りを辿ろう。\n・バトラクスの背中の発射台を壊すとロケット斉射を封じられる。",
                new[] { 0, 111, 131, 121, 157, 158, 159, 160 }),
            "ch4" => new ChapterBriefingInfo(
                "第四章　密林の寺院",
                "エリア数：2（南の密林 → 外回廊中庭）　戦場ギミック：共振鐘\n使徒：森の剣士シラヌイ　／　聖骸：古樹の聖骸ナーガラジャ",
                "・光る共振鐘を斬ると衝撃波で周囲の敵の体勢を一気に崩せる。\n・ナーガラジャの尾を部位破壊でき、地中潜りからの飛び出しは予告円を見て回避。",
                new[] { 0, 191, 101, 141, 157, 158, 159, 166 }),
            "ch5" => new ChapterBriefingInfo(
                "第五章　嵐の海上要塞",
                "エリア数：3（外郭 → 西郭 → 東郭）　戦場ギミック：誘雷針\n使徒：双剣の使徒テンペスタ　／　聖骸：嵐牙の聖骸テュポーン",
                "・光る誘雷針を斬ると落雷で周囲の群れを一掃できる。\n・テュポーンの嵐形態は避雷針の近くへ誘導すると落雷で大きく怯ませられる。",
                new[] { 0, 161, 101, 141, 121, 157, 158, 159 }),
            "ch6" => new ChapterBriefingInfo(
                "第六章　溶岩の火山炉",
                "エリア数：3（溶岩門 → 鋳造橋 → 炉心回廊）　戦場ギミック：マグマ間欠泉\n使徒：大斧の使徒ヴルカン　／　聖骸：炉獣オルトロス＆古王アルケウス",
                "・間欠泉の噴出に敵を巻き込むと延焼爆発が広がる。\n・オルトロス＆アルケウスの 2 連戦。パリィで命火回復と覚醒ゲージを稼ごう。",
                new[] { 0, 171, 141, 161, 191, 157, 159, 160 }),
            _ => new ChapterBriefingInfo(
                "再出撃",
                "クリア済みの章へ再び挑戦します。",
                "・パリィ成功で命火回復＆覚醒ゲージが大きく溜まります。",
                new[] { 0, 157, 158, 159 }),
        };

        /// <summary>前回のプレイ記録を読みやすい複数行テキストに整形する。</summary>
        public static string FormatRecord(ProgressModel.ChapterRunRecord rec)
        {
            if (rec == null || rec.ClearCount <= 0)
                return "まだクリア記録がありません。\nクリアするとタイムや評価がここに残ります。";
            string lastTime = FormatTime(rec.LastSeconds);
            string bestTime = FormatTime(rec.BestSeconds);
            string rankLine = string.IsNullOrEmpty(rec.LastRank)
                ? ""
                : $"\n前回評価：ランク {rec.LastRank}「{rec.LastRankTitle}」（最低命火 {rec.LastMinFlamePercent}%）";
            return $"クリア回数：{rec.ClearCount} 回\n" +
                   $"前回タイム：{lastTime}　／　最速：{bestTime}\n" +
                   $"前回 命火尽き：{rec.LastDeaths} 回　／　最高連撃：{rec.BestMaxCombo} Hit" +
                   rankLine;
        }

        static string FormatTime(float seconds)
        {
            int total = Math.Max(0, (int)Math.Floor(seconds));
            return $"{total / 60}:{total % 60:00}";
        }
    }
}

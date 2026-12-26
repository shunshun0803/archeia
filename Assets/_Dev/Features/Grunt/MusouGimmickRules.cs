using System;

namespace TinkerTinker.Grunt
{
    /// <summary>第 2〜6 章それぞれの無双・戦場ギミックの種類（Docs/Notes/MusouChapters.md）。</summary>
    public enum MusouGimmickKind
    {
        None = 0,
        /// <summary>第 2 章：係留爆薬樽。斬ると即起爆し周囲の雑魚をまとめて吹き飛ばす。</summary>
        HarborBarrel = 1,
        /// <summary>第 3 章：斬って灯す火種灯籠。斬ると周囲 16m の霧を払い霧影兵を実体化＋浄化爆発。</summary>
        MarshLantern = 2,
        /// <summary>第 4 章：古代の共振鐘。斬ると音波リングが広がり範囲内の重装兵・盾兵の体勢を一斉粉砕。</summary>
        TempleBell = 3,
        /// <summary>第 5 章：誘雷針。斬ると 0.8 秒の予告の後に確定大落雷。雷槍兵ごと連鎖一掃（自分も 4.5m 外へ離れるスリル）。</summary>
        FortressRod = 4,
        /// <summary>第 6 章：マグマ間欠泉。周期噴出＋斬って誘発。敵を巻き込むと半径 8.5m の延焼爆発が連鎖。</summary>
        VolcanoGeyser = 5,
    }

    /// <summary>第 6 章マグマ間欠泉の周期位相。</summary>
    public enum GeyserPhase
    {
        Idle = 0,
        Warning = 1,
        Erupting = 2,
    }

    /// <summary>
    /// 第 2〜6 章の戦闘ギミックの数値と純粋ルール（純粋 C#・EditMode テスト対象）。
    ///
    /// 【設計方針】ボタンを押して止まる作業を無くし、剣で斬る／敵を吹き飛ばすだけで
    /// 戦場の群れを一気に崩せる「危険とご褒美」に統一する。
    /// </summary>
    public static class MusouGimmickRules
    {
        // 【効果半径】m
        public const float BarrelRadius = 9.5f;
        public const float LanternRadius = 16.0f;
        public const float BellRadius = 20.0f;
        public const float RodRadius = 10.5f;
        public const float RodPlayerHazardRadius = 4.5f;
        public const float GeyserRadius = 5.5f;
        public const float GeyserChainRadius = 8.5f;

        // 【与ダメージ】雑魚（HP 20〜30）を一掃しつつ、重装兵・隊長も大きく削る値。
        public const float BarrelDamage = 85f;
        public const float LanternDamage = 45f;
        public const float BellDamage = 30f;
        public const float BellPoiseScale = 4.0f; // 大盾・重装兵の体勢を一撃で粉砕する倍率
        public const float RodDamage = 95f;
        public const float RodPlayerDamage = 12f;
        public const float GeyserDamage = 45f;
        public const float GeyserChainDamage = 85f;
        public const float GeyserPlayerDamage = 10f;

        // 【予告・持続・クールダウン】秒
        public const float RodDelaySeconds = 0.8f;       // 斬ってから落雷までの猶予（自分が離れるスリル）
        public const float LanternClearSeconds = 18.0f;  // 霧を払い続ける長さ
        public const float BarrelCooldown = 22.0f;
        public const float LanternCooldown = 20.0f;
        public const float BellCooldown = 22.0f;
        public const float RodCooldown = 18.0f;
        public const float GeyserCooldown = 12.0f;

        // 【第 6 章マグマ間欠泉の周期】秒（14 秒周期：休止 9.5 秒 → 予告 2.5 秒 → 噴出 2.0 秒）
        public const float GeyserPeriod = 14.0f;
        public const float GeyserWarningDuration = 2.5f;
        public const float GeyserEruptDuration = 2.0f;

        public static float RadiusOf(MusouGimmickKind kind) => kind switch
        {
            MusouGimmickKind.HarborBarrel => BarrelRadius,
            MusouGimmickKind.MarshLantern => LanternRadius,
            MusouGimmickKind.TempleBell => BellRadius,
            MusouGimmickKind.FortressRod => RodRadius,
            MusouGimmickKind.VolcanoGeyser => GeyserRadius,
            _ => 0f,
        };

        public static float DamageOf(MusouGimmickKind kind) => kind switch
        {
            MusouGimmickKind.HarborBarrel => BarrelDamage,
            MusouGimmickKind.MarshLantern => LanternDamage,
            MusouGimmickKind.TempleBell => BellDamage,
            MusouGimmickKind.FortressRod => RodDamage,
            MusouGimmickKind.VolcanoGeyser => GeyserDamage,
            _ => 0f,
        };

        public static float CooldownOf(MusouGimmickKind kind) => kind switch
        {
            MusouGimmickKind.HarborBarrel => BarrelCooldown,
            MusouGimmickKind.MarshLantern => LanternCooldown,
            MusouGimmickKind.TempleBell => BellCooldown,
            MusouGimmickKind.FortressRod => RodCooldown,
            MusouGimmickKind.VolcanoGeyser => GeyserCooldown,
            _ => 15f,
        };

        public static float DelayOf(MusouGimmickKind kind) =>
            kind == MusouGimmickKind.FortressRod ? RodDelaySeconds : 0f;

        public static string NoticeOf(MusouGimmickKind kind) => kind switch
        {
            MusouGimmickKind.HarborBarrel => "爆薬樽が炸裂！",
            MusouGimmickKind.MarshLantern => "火種灯籠が霧を払った！",
            MusouGimmickKind.TempleBell => "共振鐘が響き渡る ─ 敵の体勢が崩れた！",
            MusouGimmickKind.FortressRod => "誘雷針に大落雷！",
            MusouGimmickKind.VolcanoGeyser => "マグマが噴き上がった！",
            _ => "",
        };

        /// <summary>時刻 t（＋個体位相オフセット）における第 6 章間欠泉の位相を返す。</summary>
        public static GeyserPhase GeyserPhaseAt(float time, float phaseOffset = 0f)
        {
            float mod = (time + phaseOffset) % GeyserPeriod;
            if (mod < 0f) mod += GeyserPeriod;
            float idleEnd = GeyserPeriod - GeyserWarningDuration - GeyserEruptDuration;
            if (mod < idleEnd) return GeyserPhase.Idle;
            if (mod < idleEnd + GeyserWarningDuration) return GeyserPhase.Warning;
            return GeyserPhase.Erupting;
        }
    }
}

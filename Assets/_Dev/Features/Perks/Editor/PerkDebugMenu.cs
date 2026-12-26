using TinkerTinker.PlayerController;
using UnityEditor;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace TinkerTinker.Perks.Editor
{
    /// <summary>
    /// 【デバッグ】Play 中に強化をまとめて持たせるメニュー（Tinker/Perks/Debug/...）。
    ///
    /// 【なぜ】ビルドのカードは普通に遊ぶと集まるまで時間がかかり、共鳴（2 枚）・極み（4 枚）や段階 2 の効果を
    /// すぐ試せない。PerkModel.DebugGrant（選ぶ機会を使わず直接持たせる・保存もする）を呼ぶだけの薄い窓口。
    /// 【探し方】エディタ専用なので、シーンの PlayerControllerScope を探して Container から PerkModel を取る
    /// （ゲームのコードでは Find 系は使わない決まりだが、ここはデバッグ用のエディタ拡張なので例外）。
    /// 【注意】保存（PlayerPrefs）にも残る。消すには Reset Save On Play を ON にして Play し直すか Tinker/Progress/Reset Save。
    /// TODO: 残光・氷・灯の精・狂戦士のビルドを作ったら、同じ形で 1 行ずつ足す。
    /// </summary>
    public static class PerkDebugMenu
    {
        const string Root = "Tinker/Perks/Debug/";

        // 天空の 6 枚（特殊攻撃のカード＋強化 5 枚）。
        static readonly int[] SkyCards =
        {
            PerkIds.SkySet, PerkIds.LongHang, PerkIds.StormLanding,
            PerkIds.AirDodge, PerkIds.WindBlade, PerkIds.JumpImpact,
        };

        [MenuItem(Root + "Grant Sky Build (Lv1)")]
        static void GrantSkyLv1() => Grant(SkyCards, 1);

        [MenuItem(Root + "Grant Sky Build (Lv2)")]
        static void GrantSkyLv2() => Grant(SkyCards, 2);

        // 残光の 6 枚（特殊攻撃のカード＋強化 5 枚。4 枚以上で極み＝時間停止の連斬）。
        static readonly int[] AfterglowCards =
        {
            PerkIds.AfterglowSet, PerkIds.AfterimageBlast, PerkIds.Foresight,
            PerkIds.DoubleWarp, PerkIds.AfterimageBlade, PerkIds.Acceleration,
        };

        [MenuItem(Root + "Grant Afterglow Build (Lv1)")]
        static void GrantAfterglowLv1() => Grant(AfterglowCards, 1);

        [MenuItem(Root + "Grant Afterglow Build (Lv2)")]
        static void GrantAfterglowLv2() => Grant(AfterglowCards, 2);

        // 氷の 6 枚（特殊攻撃のカード＋強化 5 枚。4 枚以上で極み＝砕けの連鎖）。
        static readonly int[] FrostCards =
        {
            PerkIds.FrostSet, PerkIds.FrostBlade, PerkIds.Shatterice,
            PerkIds.Permafrost, PerkIds.ColdEvade, PerkIds.IceArmor,
        };

        [MenuItem(Root + "Grant Frost Build (Lv1)")]
        static void GrantFrostLv1() => Grant(FrostCards, 1);

        [MenuItem(Root + "Grant Frost Build (Lv2)")]
        static void GrantFrostLv2() => Grant(FrostCards, 2);

        // 灯の精の 6 枚（特殊攻撃のカード＋強化 5 枚。4 枚以上で極み＝精が 2 倍・爆ぜ・光の輪）。
        static readonly int[] WispCards =
        {
            PerkIds.WispSet, PerkIds.CallSpirit, PerkIds.SpiritRage,
            PerkIds.GuardSpirit, PerkIds.SpiritFeast, PerkIds.LampGuide,
        };

        [MenuItem(Root + "Grant Wisp Build (Lv1)")]
        static void GrantWispLv1() => Grant(WispCards, 1);

        [MenuItem(Root + "Grant Wisp Build (Lv2)")]
        static void GrantWispLv2() => Grant(WispCards, 2);

        // 狂戦士の 6 枚（特殊攻撃のカード＋強化 5 枚。しぶとさ 19 を含む。4 枚以上で極み＝HP 25% 以下で世界が遅くなる）。
        static readonly int[] BerserkCards =
        {
            PerkIds.BerserkSet, PerkIds.BloodThirst, PerkIds.Tenacity,
            PerkIds.Rage, PerkIds.PainPower, PerkIds.LastStand,
        };

        [MenuItem(Root + "Grant Berserk Build (Lv1)")]
        static void GrantBerserkLv1() => Grant(BerserkCards, 1);

        [MenuItem(Root + "Grant Berserk Build (Lv2)")]
        static void GrantBerserkLv2() => Grant(BerserkCards, 2);

        // 雷の 6 枚（特殊攻撃のカード＋強化 5 枚。雷の連なり 6 を含む。4 枚以上で極み＝□ の 4 段目で大落雷）。
        static readonly int[] ThunderCards =
        {
            PerkIds.ThunderSet, PerkIds.ChainLightning, PerkIds.Chargeable,
            PerkIds.ChainSpread, PerkIds.ThunderMomentum, PerkIds.ForesightBolt,
        };

        [MenuItem(Root + "Grant Thunder Build (Lv1)")]
        static void GrantThunderLv1() => Grant(ThunderCards, 1);

        [MenuItem(Root + "Grant Thunder Build (Lv2)")]
        static void GrantThunderLv2() => Grant(ThunderCards, 2);

        // 炎の 6 枚（特殊攻撃のカード＋強化 5 枚。4 枚以上で極み＝スキルの着弾点に火柱）。
        static readonly int[] FireCards =
        {
            PerkIds.FireSet, PerkIds.LongBurn, PerkIds.BurstSpread,
            PerkIds.BurningSpirit, PerkIds.EmberDance, PerkIds.FireMomentum,
        };

        [MenuItem(Root + "Grant Fire Build (Lv1)")]
        static void GrantFireLv1() => Grant(FireCards, 1);

        [MenuItem(Root + "Grant Fire Build (Lv2)")]
        static void GrantFireLv2() => Grant(FireCards, 2);

        // 祓いの 5 枚（初期の組が 1 枚分に数えられるので、3 枚以上で極み＝浄化の波）。
        static readonly int[] PurifyCards =
        {
            PerkIds.PurifyInscription, PerkIds.PurifyChain, PerkIds.PurifyGrace, PerkIds.PurifyJudgment, PerkIds.PurifyFinisher,
        };

        [MenuItem(Root + "Grant Purify Build (Lv1)")]
        static void GrantPurifyLv1() => Grant(PurifyCards, 1);

        [MenuItem(Root + "Grant Purify Build (Lv2)")]
        static void GrantPurifyLv2() => Grant(PurifyCards, 2);

        // 鋼の 6 枚（特殊攻撃のカード＋強化 5 枚。4 枚以上で極み＝パリィの衝撃波・反射）。
        static readonly int[] SteelCards =
        {
            PerkIds.SteelSet, PerkIds.SteelWall, PerkIds.SteelTiming,
            PerkIds.SteelRiposte, PerkIds.SteelMemory, PerkIds.SteelResolve,
        };

        [MenuItem(Root + "Grant Steel Build (Lv1)")]
        static void GrantSteelLv1() => Grant(SteelCards, 1);

        [MenuItem(Root + "Grant Steel Build (Lv2)")]
        static void GrantSteelLv2() => Grant(SteelCards, 2);

        /// <summary>HP を最大の 20% にする（背水・痛みの力・極みのスロー 25% を試す）。ダメージ扱いではなく直接 HP を減らす（しぶとさ・被弾の演出は走らない）。</summary>
        [MenuItem(Root + "Set HP 20% (Debug)")]
        static void SetHp20()
        {
            var c = Container();
            if (c == null) return;
            var view = c.Resolve<IPlayerView>();
            var health = c.Resolve<PlayerHealthModel>();
            float target = view.DamageSettings.MaxHp * 0.2f;
            float now = health.Hp.CurrentValue;
            if (now > target) health.Spend(now - target, 1f);
            Debug.Log($"[PerkDebug] HP を {health.Hp.CurrentValue:F0} / {view.DamageSettings.MaxHp:F0} にした");
        }

        [MenuItem(Root + "Fill Special Gauge")]
        static void FillSpecialGauge()
        {
            var c = Container();
            if (c == null) return;
            var view = c.Resolve<IPlayerView>();
            c.Resolve<PlayerResourceModel>().FillSpecial(view.ResourceSettings);
            Debug.Log("[PerkDebug] 特殊ゲージを満タンにした");
        }

        // Play 中でなければ押せない（灰色）。
        [MenuItem(Root + "Grant Sky Build (Lv1)", true)]
        [MenuItem(Root + "Grant Sky Build (Lv2)", true)]
        [MenuItem(Root + "Grant Afterglow Build (Lv1)", true)]
        [MenuItem(Root + "Grant Afterglow Build (Lv2)", true)]
        [MenuItem(Root + "Grant Frost Build (Lv1)", true)]
        [MenuItem(Root + "Grant Frost Build (Lv2)", true)]
        [MenuItem(Root + "Grant Wisp Build (Lv1)", true)]
        [MenuItem(Root + "Grant Wisp Build (Lv2)", true)]
        [MenuItem(Root + "Grant Berserk Build (Lv1)", true)]
        [MenuItem(Root + "Grant Berserk Build (Lv2)", true)]
        [MenuItem(Root + "Grant Thunder Build (Lv1)", true)]
        [MenuItem(Root + "Grant Thunder Build (Lv2)", true)]
        [MenuItem(Root + "Grant Fire Build (Lv1)", true)]
        [MenuItem(Root + "Grant Fire Build (Lv2)", true)]
        [MenuItem(Root + "Grant Purify Build (Lv1)", true)]
        [MenuItem(Root + "Grant Purify Build (Lv2)", true)]
        [MenuItem(Root + "Grant Steel Build (Lv1)", true)]
        [MenuItem(Root + "Grant Steel Build (Lv2)", true)]
        [MenuItem(Root + "Set HP 20% (Debug)", true)]
        [MenuItem(Root + "Fill Special Gauge", true)]
        static bool IsPlaying() => EditorApplication.isPlaying;

        static void Grant(int[] ids, int level)
        {
            var c = Container();
            if (c == null) return;
            var perks = c.Resolve<PerkModel>();
            if (!perks.Enabled)
            {
                Debug.LogWarning("[PerkDebug] このシーンでは強化が無効（祠・試作など）。章のシーンで実行してください。");
                return;
            }
            foreach (var id in ids) perks.DebugGrant(id, level);
            Debug.Log($"[PerkDebug] {ids.Length} 枚を段階 {level} で持たせた");
        }

        static IObjectResolver Container()
        {
            var scope = Object.FindFirstObjectByType<PlayerControllerScope>();
            if (scope == null || scope.Container == null)
            {
                Debug.LogWarning("[PerkDebug] PlayerControllerScope が見つからない（章のシーンを Play 中に実行してください）");
                return null;
            }
            return scope.Container;
        }
    }
}

using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>ボス戦の節目の種類。演出（画面 FX・カメラの揺れ・スロー）のきっかけになる。</summary>
    public enum BossCueKind
    {
        Arrive,         // 空から降りてくる（登場）
        LandingImpact,  // 着地して地面を叩いた（登場・急降下の着地）
        Roar,           // 咆哮（戦闘開始）
        PhaseShift,     // 第 2 形態への咆哮
        Knockdown,      // 体幹が崩れてダウン
        Defeated,       // 撃破
        TakeOff,        // 飛び立ちで地面を蹴った
        Stomp,          // 技で地面を叩いた（叩きつけ・飛びかかりの着地など）
        Telegraph,      // ディレイ攻撃の溜め（目が光る予告）
        Swing,          // 近接攻撃の当たり区間が開いた（爪・顎・尻尾を振った瞬間＝風切り音）
        Breath,         // ブレスが出始めた
        Shot,           // エネルギー弾を撃った（口）
        ShotImpact,     // エネルギー弾が着弾した
        BreathEnd,      // ブレスが止んだ（音を止める合図）
        ElectricRing,   // 水面を伝う電撃の輪が広がり始めた（カニの第 2 形態）
        Geyser,         // 潮柱が噴き上がった（港の武将。噴いた所）
        LeapAim,        // 大跳躍・地中へ潜って、着地点（プレイヤーの今の位置）を狙った（カエル・ヘビ。予告の円が出る）
        Glint,          // 技の当たる少し前に、当てる部位（爪・刃・尾）が一瞬光る（避けるタイミングの合図。当てる部位の位置）
    }

    /// <summary>
    /// ボスの「声」（音の鳴らし分け）。最後のボスでも章ごとに体が違う（機械のドラゴン・機械のカニ…）ので、
    /// 咆哮・振り・弾の音を受け手（AudioDirector）がこれで選ぶ。中ボス（Final=false）は機械兵の音。
    /// </summary>
    public enum BossVoice
    {
        Dragon = 0,
        Crab = 1,
        Frog = 2, // 霧喰らいのバトラクス（水の生き物のうなり・カエルの鳴き声）
        Snake = 3, // 蛇神ナーガラジャ（爬虫類の甲高い叫び・金属の鱗が擦れる音）
        Shark = 4, // 嵐牙の番人テュポーン（低い唸りの咆哮・水を切る牙。蛇の叫びを低く／カニの水の音を流用）
    }

    /// <summary>
    /// ボス戦の節目 1 回分。ボスの Presenter が <see cref="CombatEventHub.PublishBossCue"/> で流し、
    /// 演出側（CombatFxDirector）が種類に応じたレシピで画面 FX・揺れ・スローを出す。
    /// ボスは演出の中身を知らず、演出はボスの内部状態を知らない（HitInfo と同じ疎結合の形）。
    /// </summary>
    public readonly struct BossCue
    {
        public readonly BossCueKind Kind;

        /// <summary>節目が起きた場所（ワールド）。放射ブラーの中心などに使う。</summary>
        public readonly Vector3 Position;

        /// <summary>
        /// 最後のボス（ドラゴン）の合図か。false なら平原の武将などの中ボス：撃破でクリア画面を出さない、
        /// ドラゴンの咆哮・悲鳴の音を鳴らさない（受け手が見て分ける）。
        /// </summary>
        public readonly bool Final;

        /// <summary>音の鳴らし分け（どの体のボスか）。</summary>
        public readonly BossVoice Voice;

        /// <summary>見た目の色（潮柱・紅蓮の地走りなど、ボスごとに色が違う合図）。a が 0 なら受け手の既定の色。</summary>
        public readonly Color Tint;

        /// <summary>ボス自身が素材演出を担当し、共有側の旧エフェクトが重ならないようにする。</summary>
        public readonly bool UsesPackFx;

        public BossCue(BossCueKind kind, Vector3 position, bool final = true, BossVoice voice = BossVoice.Dragon, Color tint = default, bool usesPackFx = false)
        {
            Kind = kind;
            Position = position;
            Final = final;
            Voice = voice;
            Tint = tint;
            UsesPackFx = usesPackFx;
        }
    }
}

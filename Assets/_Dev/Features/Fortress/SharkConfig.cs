using TinkerTinker.CombatVfx;
using UnityEngine;

namespace TinkerTinker.Fortress
{
    /// <summary>
    /// 第 5 章④ 最後のボス「嵐牙の番人テュポーン」（サメ）の戦いの設定と参照の束。サメのルートに付け、BossScope の _shark に入れる。
    /// 組み立て（FortressBossBuilder）が祭壇・甲板・島・避雷針・技の番号を結び付ける。数値の調整は SharkLogic.cs の SharkRules と、
    /// 技の性格（SharkBuilder の技データ）。ここは「何がどれか」を持つだけ。
    /// </summary>
    public sealed class SharkConfig : MonoBehaviour
    {
        [Header("嵐の仕掛け（祭壇の避雷針・呼び針はここの Rods / Lures に足してある）")]
        public FortressConfig Fortress;

        [Header("祭壇")]
        [Tooltip("祭壇（ボス部屋）の中心。嵐の目はここへ寄って居座る")]
        public Vector3 AltarCenter;
        [Tooltip("沈む甲板（StormDeck）。HP 30% で 3 秒かけて沈む")]
        public Transform Deck;
        [Tooltip("水に沈んでも残る石の島（避雷針の台座）の中心。一辺は IslandHalfSize の 2 倍")]
        public Transform[] Islands;
        public float IslandHalfSize = 3.6f;

        [Header("サメ")]
        [Tooltip("突進の技の番号（嵐の形態では雷の道を残す）。突進・二連突進")]
        public int[] ChargeAttacks = new int[0];
        [Tooltip("嵐の形態で、始まった時に周りへ 3〜5 本の雷を呼ぶ技の番号（挑発・叩きつけ）")]
        public int[] CallStrikeAttacks = new int[0];
        [Tooltip("体の描画（嵐の形態で赤から紫白に光る）")]
        public Renderer[] BodyRenderers = new Renderer[0];
        [ColorUsage(false, true)] public Color BaseGlow = new Color(5.5f, 0.8f, 0.5f);
        [ColorUsage(false, true)] public Color StormGlow = new Color(3.2f, 2.4f, 5.2f);

        [Header("水中の形態")]
        public LightningBolts Bolts;
        [Tooltip("背びれの材質（暗い鋼＋紫白の発光）")]
        public Material FinMaterial;
    }
}

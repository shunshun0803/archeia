using UnityEngine;

namespace TinkerTinker.Fortress
{
    /// <summary>
    /// 第 5 章の仕掛け全体の設定と参照の束（シーンの FortressMechanisms に付け、PlayerControllerScope の _fortress に入れる）。
    /// 嵐・避雷針・電線・昇降機・雷を呼ぶ避雷針・壊せる物の参照を、組み立てツール（FortressMechanismBuilder）が登録する。
    /// 数値の調整は StormLogic.cs（嵐・充電・電線）と各部品側。
    /// </summary>
    public sealed class FortressConfig : MonoBehaviour
    {
        [Header("嵐")]
        public StormRain Rain;
        public StormLightning Lightning;
        public TinkerTinker.CombatVfx.LightningBolts Bolts;
        public Vector2 MapCenter = Vector2.zero;
        public Material EyeCloudMaterial;
        public Material SparkMaterial;
        public Material WarningMaterial;
        [Tooltip("雷が引き寄せられる金属・高い所（昇降機など）")]
        public Transform[] MetalPoints;

        [Header("仕掛け")]
        public FortressRodTower[] Rods;
        public FortressCable[] Cables;
        public FortressLift Lift;
        [Tooltip("雷を呼ぶ避雷針（仕掛けの横。呼ぶと雷が落ちて仕掛けが動く）")]
        public FortressCallRod[] CallRods;
        public FortressLureSpot[] Lures = System.Array.Empty<FortressLureSpot>();
        [Tooltip("桟橋の門（最初に覚える仕掛け）：堤道の鉄格子と、暗渠の入口の鉄格子。1 つの呼び針で両方開く")]
        public FortressBarrier[] PierGates;
        public FortressBarrier KeepGate;
        public FortressBarrier HiddenWall;
        public FortressBarrier VaultSeal;
        [Tooltip("灯台の頂の見晴らし")]
        public Transform Vista;
        [Tooltip("内郭の裏の近道の扉の鍵（ShortcutDoor の id）。扉の外の電線 2 本（内郭 → 中庭 → 桟橋）が使えるようになる")]
        public string PassageDoorId = "keep_pier";

        [Tooltip("雷にプレイヤーを狙わせない場所（灯火台・ボスの門の前。FortressExtrasBuilder が書く）")]
        public Transform[] SafeSpots;

        [Header("読み取り専用の計画")]
        public FortressCablePlan Plan;
    }
}

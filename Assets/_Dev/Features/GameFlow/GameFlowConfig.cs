using UnityEngine;

namespace TinkerTinker.GameFlow
{
    /// <summary>
    /// 1 周の流れの設定と灯火台の一覧（シーンの `GameFlow` に付ける。RegisterComponentInHierarchy で注入）。
    /// 灯火台は並び順が番号＝ 0 番が最初の復活地点（中庭）。組み立てツール（FieldAreasBuilder）が作って登録する。
    /// </summary>
    public sealed class GameFlowConfig : MonoBehaviour
    {
        [SerializeField] GameFlowSettings _settings = GameFlowSettings.Default;
        [Tooltip("灯火台（0 番が最初の復活地点）")]
        [SerializeField] Bonfire[] _bonfires;

        [Tooltip("渡りの門（祠の地方への門・地方の『祠へ戻る門』）")]
        [SerializeField] TinkerTinker.Travel.TravelGate[] _gates;

        public GameFlowSettings Settings => _settings;
        public Bonfire[] Bonfires => _bonfires ?? System.Array.Empty<Bonfire>();
        public TinkerTinker.Travel.TravelGate[] Gates => _gates ?? System.Array.Empty<TinkerTinker.Travel.TravelGate>();

        /// <summary>組み立てツールから灯火台を登録する。</summary>
        public void SetBonfires(Bonfire[] bonfires) => _bonfires = bonfires;

        /// <summary>組み立てツールから渡りの門を登録する。</summary>
        public void SetGates(TinkerTinker.Travel.TravelGate[] gates) => _gates = gates;

        [Tooltip("近道の扉（片側からだけ開き、開けると保存される）")]
        [SerializeField] TinkerTinker.Travel.ShortcutDoor[] _doors;

        public TinkerTinker.Travel.ShortcutDoor[] Doors => _doors ?? System.Array.Empty<TinkerTinker.Travel.ShortcutDoor>();

        /// <summary>組み立てツールから近道の扉を登録する。</summary>
        public void SetDoors(TinkerTinker.Travel.ShortcutDoor[] doors) => _doors = doors;

        [Tooltip("宝箱（開けると灯片が手に入り、保存される）")]
        [SerializeField] TreasureChest[] _chests;

        public TreasureChest[] Chests => _chests ?? System.Array.Empty<TreasureChest>();

        [Tooltip("光の導管の謎解き（鏡の台を回して封印の結晶へ光を届ける）")]
        [SerializeField] TinkerTinker.Puzzle.LightPuzzle[] _lightPuzzles;

        public TinkerTinker.Puzzle.LightPuzzle[] LightPuzzles => _lightPuzzles ?? System.Array.Empty<TinkerTinker.Puzzle.LightPuzzle>();

        [Tooltip("起重機の吊り荷（第 2 章の造船所の拠点。操作台で落とす）")]
        [SerializeField] CraneTrap[] _cranes;

        public CraneTrap[] Cranes => _cranes ?? System.Array.Empty<CraneTrap>();

        /// <summary>組み立てツールから起重機を登録する。</summary>
        public void SetCranes(CraneTrap[] cranes) => _cranes = cranes;

        [Tooltip("地面の言伝（ダークソウルのメッセージ。近くで読める）")]
        [SerializeField] HintMessage[] _messages;

        public HintMessage[] Messages => _messages ?? System.Array.Empty<HintMessage>();

        /// <summary>組み立てツールから言伝を登録する。</summary>
        public void SetMessages(HintMessage[] messages) => _messages = messages;

        [Tooltip("霧払いの灯籠（第 3 章。灯すと周りの霧が晴れる）")]
        [SerializeField] TinkerTinker.Lantern.FogLantern[] _lanterns;
        [Tooltip("赤い霧の壁（決められた灯籠が全部灯ると晴れる）")]
        [SerializeField] TinkerTinker.Lantern.LanternSeal[] _seals;

        public TinkerTinker.Lantern.FogLantern[] Lanterns => _lanterns ?? System.Array.Empty<TinkerTinker.Lantern.FogLantern>();
        public TinkerTinker.Lantern.LanternSeal[] Seals => _seals ?? System.Array.Empty<TinkerTinker.Lantern.LanternSeal>();

        [Tooltip("寺院の機構（第 4 章。大歯車・水車・鐘。動かすと跳ね橋が下りる・封印の扉が開く）")]
        [SerializeField] TinkerTinker.Temple.TempleMechanism[] _mechanisms;
        [Tooltip("封印の扉（決められた機構が全部動くと開く）")]
        [SerializeField] TinkerTinker.Temple.TempleGate[] _templeGates;

        public TinkerTinker.Temple.TempleMechanism[] Mechanisms => _mechanisms ?? System.Array.Empty<TinkerTinker.Temple.TempleMechanism>();
        public TinkerTinker.Temple.TempleGate[] TempleGates => _templeGates ?? System.Array.Empty<TinkerTinker.Temple.TempleGate>();

        /// <summary>組み立てツールから寺院の機構と封印の扉を登録する。</summary>
        public void SetTemple(TinkerTinker.Temple.TempleMechanism[] mechanisms, TinkerTinker.Temple.TempleGate[] gates)
        {
            _mechanisms = mechanisms;
            _templeGates = gates;
        }

        /// <summary>組み立てツールから灯籠と赤い霧の壁を登録する。</summary>
        public void SetLanterns(TinkerTinker.Lantern.FogLantern[] lanterns, TinkerTinker.Lantern.LanternSeal[] seals)
        {
            _lanterns = lanterns;
            _seals = seals;
        }
    }
}

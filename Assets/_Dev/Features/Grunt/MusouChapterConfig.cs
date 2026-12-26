using System;
using System.Collections.Generic;
using TinkerTinker.Perks;
using UnityEngine;

namespace TinkerTinker.Grunt
{
    /// <summary>
    /// 章ごとの無双モード設定（ScriptableObject。Assets/_Dev/Features/Grunt/Data/MusouChapter_*.asset）。
    ///
    /// 【設計意図】
    ///   第 1 章（Dev.unity）に固定されていたエリア数・目標撃破数・広場座標・大群の波の広場・
    ///   祝福の系統絞り・自動計測の通過点を章ごとのデータへ分離する。
    ///   GruntHordeConfig にこのアセットが設定されているか（かつ同時上限 >= 28）で無双モードの有効／無効を決め、
    ///   シーン名でのハードコードを廃止する。
    /// </summary>
    [CreateAssetMenu(menuName = "Tinker/Musou Chapter Config", fileName = "MusouChapter_Ch1")]
    public sealed class MusouChapterConfig : ScriptableObject
    {
        [Tooltip("章の識別子（例：ch1, ch2, ...）")]
        [SerializeField] string _chapterId = "ch1";

        [Header("エリアと広場")]
        [Tooltip("エリアごとの撃破目標数（体）。長さがエリア数になる")]
        [SerializeField] int[] _areaKills = { 140, 160, 180, 200 };

        [Tooltip("各広場の中心座標 (X, Z)。長さは エリア数 + 2（末尾の 2 つは 使徒の広場・聖骸）")]
        [SerializeField] Vector2[] _plazas =
        {
            new Vector2(60f, -22f), new Vector2(-2f, -18f), new Vector2(-59f, 2f),
            new Vector2(-61f, 46f), new Vector2(-42f, 55f), new Vector2(0f, 62f),
        };

        [Tooltip("大群の波の広場番号（0 始まり）。BGM を MusouWave に切り替え、戦場の段階を最大にする")]
        [SerializeField] int _wavePlaza = 3;

        [Header("祝福の系統絞り")]
        [Tooltip("この章で抽選に出す祝福の系統（共通は常に含む）。空なら制限なし")]
        [SerializeField] PerkFamily[] _allowedFamilies =
        {
            PerkFamily.Sky, PerkFamily.Fire, PerkFamily.Wisp, PerkFamily.Afterglow,
        };

        [Header("自動計測（MusouPaceProbe）")]
        [Tooltip("15 分通し計測用の通過点。x, z＝ワールド座標(m)、y＝入場に必要な広場の番号（MusouAreaProgress.CanEnter）")]
        [SerializeField] Vector3[] _probeWaypoints = Array.Empty<Vector3>();

        public string ChapterId => _chapterId;
        public IReadOnlyList<PerkFamily> AllowedFamilies => _allowedFamilies ?? Array.Empty<PerkFamily>();
        public Vector3[] ProbeWaypoints => _probeWaypoints ?? Array.Empty<Vector3>();

        /// <summary>純粋 C# の章レイアウトへ変換する。配列が不正な場合は第 1 章の既定レイアウトへフォールバックする。</summary>
        public MusouChapterLayout ToLayout()
        {
            if (_areaKills == null || _areaKills.Length == 0 || _plazas == null || _plazas.Length < _areaKills.Length + 2)
                return MusouChapterLayout.Chapter1;
            var plazas = new (float X, float Z)[_plazas.Length];
            for (int i = 0; i < _plazas.Length; i++)
                plazas[i] = (_plazas[i].x, _plazas[i].y);
            return new MusouChapterLayout(_areaKills, plazas, _wavePlaza);
        }
    }
}

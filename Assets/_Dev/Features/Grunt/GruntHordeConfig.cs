using System;
using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Grunt
{
    /// <summary>
    /// 雑魚の種類 1 つ分（剣兵・盾兵・射手・隊長）。プレハブ・調整値・出る数・出やすさ。
    /// EveryKills が 0 より大きい種類（隊長）は、重み付きの補充ではなく「撃破数がその倍数に届くたびに 1 体」出る＝群れの山場。
    /// </summary>
    [Serializable]
    public sealed class GruntVariant
    {
        public string Name = "剣兵";
        public GruntView Prefab;
        public GruntSettings Settings = GruntSettings.Default;
        [Tooltip("この種類のプール（同時に出せる最大数）")]
        public int PoolSize = 30;
        [Tooltip("この種類が同時に出ている数の上限")]
        public int MaxAlive = 24;
        [Tooltip("補充で選ばれやすさ（重み）")]
        public float Weight = 1f;
        [Tooltip("0 より大きいと、撃破数がこの倍数に届くたびに 1 体出る（隊長）。重み付きの補充では選ばれない")]
        public int EveryKills;
        [Tooltip("頭上に HP・体幹のバーを出す（隊長）")]
        public bool ShowHealthBar;
        [Tooltip("拠点兵長になる種類（隊長）。拠点があるシーンでは、守備隊を規定数倒した拠点の中央に現れる。重み付きの補充では選ばれない")]
        public bool Commander;
    }

    /// <summary>
    /// 雑魚の群れの設定（シーンに 1 つ置く MonoBehaviour。VContainer で GruntHordePresenter に注入）。
    /// 何体まで出すか・どこに湧くか・何体倒したらボスへの道が開くか、と雑魚の調整値。
    /// </summary>
    public sealed class GruntHordeConfig : MonoBehaviour
    {
        [Header("拠点")]
        [Tooltip("平原の拠点（BaseCamp）。1 つ以上あれば「全部制圧でボスの門が開く」。空なら撃破数の規定数で開く（旧来）")]
        [SerializeField] BaseCamp[] _bases;
        [Tooltip("無双モードの同時出現目標。0 なら通常の戦場を使う")]
        [SerializeField, Range(0, 60)] int _musouCrowd;
        [Tooltip("章ごとの無双設定アセット（MusouChapterConfig）。これが設定され、かつ _musouCrowd >= 28 の時だけ無双が動く")]
        [SerializeField] MusouChapterConfig _musouChapter;
        public MusouChapterConfig MusouChapter => _musouChapter;
        public bool MusouEnabled => _musouCrowd >= 28 && _musouChapter != null;

        /// <summary>
        /// 旧互換：第 1 章シーン名判定。現在は MusouChapterConfig の有無で無双を有効化する（シーン名固定を廃止）。
        /// </summary>
        public static bool IsChapterOneScene(string sceneName) => sceneName == "Dev";
        public int MusouCrowd => MusouEnabled ? _musouCrowd : 0;
        [Tooltip("旧試作の灯台と増援門を有効にする")]
        [SerializeField] bool _musouBattlefieldEvents;
        public bool MusouBattlefieldEvents => MusouEnabled && _musouBattlefieldEvents;
        [SerializeField] MusouRouteView _musouRoute;
        public MusouRouteView MusouRoute => MusouEnabled ? _musouRoute : null;
        [Tooltip("拠点があるシーンで、拠点に属さず平原を歩き回る雑魚の上限（拠点の守備隊とは別枠）")]
        [SerializeField] int _fieldMaxAlive = 6;
        [Tooltip("拠点の外の部隊（道の途中の待ち伏せ・見回り）。プールは拠点と共用")]
        [SerializeField] GruntSquad[] _squads;

        [Header("雑魚")]
        [Tooltip("雑魚の種類（剣兵・盾兵・射手・隊長）。空なら下のプレハブ・調整値の 1 種類だけ")]
        [SerializeField] GruntVariant[] _variants;
        [Tooltip("（種類が空の時の）雑魚のプレハブ（GruntView 付き）")]
        [SerializeField] GruntView _prefab;
        [SerializeField] GruntSettings _settings = GruntSettings.Default;

        [Tooltip("撃破・出現の光の粒（シーンに 1 つ）。未設定なら演出なし")]
        [SerializeField] GruntDissolveFx _dissolveFx;

        [Tooltip("射手の光弾（シーンに 1 つ）。未設定なら射手は撃てない")]
        [SerializeField] GruntProjectiles _projectiles;

        [Tooltip("戦いの始まりに一気に湧かせる数（この数までは短い間隔で湧く）")]
        [SerializeField] int _initialWave = 16;

        [Tooltip("始まりの一気に湧く間隔(秒)")]
        [SerializeField] float _initialWaveInterval = 0.12f;

        [Header("数と湧き方")]
        [Tooltip("最初に作っておく数（プール）。同時に出せる最大数でもある")]
        [SerializeField] int _poolSize = 40;
        [Tooltip("同時に出ている数の上限（倒すと補充される）")]
        [SerializeField] int _maxAlive = 24;
        [Tooltip("補充の間隔(秒)")]
        [SerializeField] float _spawnInterval = 0.8f;
        [Tooltip("湧く範囲の中心と半径（フィールドの中央）")]
        [SerializeField] Vector3 _spawnCenter = new Vector3(0f, 0f, 0f);
        [SerializeField] float _spawnRadius = 24f;
        [Tooltip("雑魚を湧かせない除外範囲（ボスアリーナなど）。半径 0 以下なら無効")]
        [SerializeField] Vector3 _excludeCenter;
        [SerializeField] float _excludeRadius;
        [Tooltip("プレイヤーが湧く範囲の中心からこの距離(m)に入ったら群れが動き出す（初期エリアにいる間は湧かない）")]
        [SerializeField] float _activationRadius = 30f;
        [Tooltip("プレイヤーが湧く範囲の中心からこの距離(m)より外へ出たら、群れは追うのをやめて平原の中央へ戻る。" +
                 "0 以下なら無制限。平原の見えない壁（中心 (0,0,-2)・半径 34m）の少し外に合わせる＝谷道・参道へ逃げたら追ってこない")]
        [SerializeField] float _leashRadius = 36f;
        [Tooltip("雑魚 1 体ずつ：追っていない時、プレイヤーがこれより近づいたら気づいて追う(m)。0 以下なら距離で絞らない")]
        [SerializeField] float _chaseNotice = 15f;
        [Tooltip("雑魚 1 体ずつ：追っている時、プレイヤーがこれより離れたら諦めて持ち場へ戻る(m)")]
        [SerializeField] float _chaseGiveUp = 20f;
        [Tooltip("プレイヤーからこれより近くには湧かない(m)")]
        [SerializeField] float _minSpawnDistance = 12f;

        [Header("進行")]
        [Tooltip("この数を倒すとボス部屋の門が開き、補充が止まる。0 なら雑魚を出さずに最初から開いている")]
        [SerializeField] int _killQuota = 50;

        [Header("群れの監督")]
        [Tooltip("同時に攻撃してくる数")]
        [SerializeField] int _maxAttackers = 2;
        [Tooltip("同時に光弾を撃ってくる射手の数")]
        [SerializeField] int _maxShooters = 1;
        [Tooltip("射手に撃つ番を配る間隔(秒)")]
        [SerializeField] float _shooterGrantInterval = 2f;
        [Tooltip("射手が並ぶ外側の輪の最小半径(m)")]
        [SerializeField] float _shooterRingRadius = 12f;
        [Tooltip("攻撃の番を配る間隔(秒)")]
        [SerializeField] float _grantInterval = 0.9f;

        [Tooltip("霧（第 3 章）。霧影兵が霧に溶けるか・霧の拠点の守りの判定に使う。霧の無い章では空")]
        [SerializeField] TinkerTinker.Field.MarshFogController _fog;

        public TinkerTinker.Field.MarshFogController Fog => _fog;

        public GruntView Prefab => _prefab;
        public IReadOnlyList<BaseCamp> Bases => _bases ?? Array.Empty<BaseCamp>();
        public int FieldMaxAlive => _fieldMaxAlive;

        /// <summary>組み立てツールから拠点を設定する。</summary>
        public void SetBases(BaseCamp[] bases) => _bases = bases;
        public IReadOnlyList<GruntSquad> Squads => _squads ?? Array.Empty<GruntSquad>();
        /// <summary>組み立てツールから部隊を設定する。</summary>
        public void SetSquads(GruntSquad[] squads) => _squads = squads;
        public int MaxShooters => _maxShooters;
        public float ShooterGrantInterval => _shooterGrantInterval;
        public float ShooterRingRadius => _shooterRingRadius;

        /// <summary>雑魚の種類。種類が設定されていなければ、下のプレハブ・調整値の 1 種類。</summary>
        public IReadOnlyList<GruntVariant> Variants
        {
            get
            {
                if (_variants != null && _variants.Length > 0) return _variants;
                if (_prefab == null) return Array.Empty<GruntVariant>();
                return new[] { new GruntVariant { Name = "剣兵", Prefab = _prefab, Settings = _settings, PoolSize = _poolSize, MaxAlive = _maxAlive } };
            }
        }

        /// <summary>組み立てツールから種類を設定する。</summary>
        public void SetVariants(GruntVariant[] variants) => _variants = variants;
        public GruntSettings Settings => _settings;
        public GruntDissolveFx DissolveFx => _dissolveFx;
        public GruntProjectiles Projectiles => _projectiles;
        public int InitialWave => _initialWave;
        public float InitialWaveInterval => _initialWaveInterval;
        public int PoolSize => _poolSize;
        public int MaxAlive => _maxAlive;

        public float SpawnInterval => _spawnInterval;
        public Vector3 SpawnCenter => _spawnCenter;
        public float SpawnRadius => _spawnRadius;
        public Vector3 ExcludeCenter => _excludeCenter;
        public float ExcludeRadius => _excludeRadius;
        public float ActivationRadius => _activationRadius;
        public float LeashRadius => _leashRadius;
        public float ChaseNotice => _chaseNotice;
        public float ChaseGiveUp => _chaseGiveUp;
        public float MinSpawnDistance => _minSpawnDistance;
        public int KillQuota => _killQuota;
        public int MaxAttackers => _maxAttackers;
        public float GrantInterval => _grantInterval;

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.8f);
            Gizmos.DrawWireSphere(_spawnCenter, _spawnRadius);
        }
    }
}

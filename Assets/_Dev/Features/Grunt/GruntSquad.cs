using System;
using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Grunt
{
    /// <summary>部隊の種類。</summary>
    public enum SquadKind
    {
        Ambush, // 待ち伏せ：近づくまで姿が無く、踏み込んだ瞬間に地面・浅瀬から這い出てくる
        Patrol, // 見回り：道を行き来していて、見つかると襲ってくる
    }

    /// <summary>部隊の顔ぶれ 1 行（種類の名前＝GruntVariant.Name と数）。</summary>
    [Serializable]
    public struct SquadMember
    {
        public string Variant;
        public int Count;

        public SquadMember(string variant, int count)
        {
            Variant = variant;
            Count = count;
        }
    }

    /// <summary>
    /// 拠点の外にいる小さな部隊 1 つ（シーンに置く目印。動かすのは GruntHordePresenter）。
    ///
    /// 【なぜ】拠点の周りにしか敵がいないと、拠点と拠点の間の道・脇道がただの移動になり、第 1 章の焼き直し感が強かった（2026-10-06）。
    ///  道の途中で待ち伏せ・見回りに出会うと、探索の途中にも緊張が生まれる。倒すと灯火の欠片のおまけ（BonusEmbers）。
    /// 【待ち伏せ】TriggerRadius に踏み込むと、周り SpawnRadius の輪から一斉に這い出る（浅瀬なら水しぶき）。
    /// 【見回り】プレイヤーが WakeRadius に入った時に道の上に現れ（遠くの部隊でプールを使わないため）、
    ///  Waypoints を行き来する。TriggerRadius で見つかると襲い、LeashRadius より離れると諦めて道へ戻る。
    /// 倒しきった部隊はそのシーンにいる間は戻らない（シーンを読み直す・灯火台から復活しても戻らない）。
    /// TODO: 灯火台で休んだら復活させる（ソウルライクの「休むと敵が戻る」）は、群れ全体で入れる時に一緒に。
    /// </summary>
    public sealed class GruntSquad : MonoBehaviour
    {
        /// <summary>
        /// エディタの「ボス戦の直前から始める」（BossDebugStart）が、門の前の部隊を眠らせておくための印。保存しない。
        /// 立ったまま門の前へ移されて、門前の部隊に囲まれて倒れ続けたため（ふつうの遊びでは常に false）。
        /// </summary>
        [System.NonSerialized] public bool DebugSuppressed;

        [SerializeField] string _displayName = "待ち伏せ";
        [SerializeField] SquadKind _kind = SquadKind.Ambush;
        [SerializeField] SquadMember[] _members = { new SquadMember("剣兵", 3) };
        [Tooltip("待ち伏せ：これより近づくと現れる／見回り：これより近づくと見つかる(m)")]
        [SerializeField] float _triggerRadius = 9f;
        [Tooltip("部隊の中心からこれより離れたら追うのをやめる(m)")]
        [SerializeField] float _leashRadius = 24f;
        [Tooltip("待ち伏せが這い出る輪の半径(m)")]
        [SerializeField] float _spawnRadius = 5f;
        [Tooltip("見回りが道の上に現れる距離(m)")]
        [SerializeField] float _wakeRadius = 45f;
        [Tooltip("見回りの道（ワールド座標。2 点以上で行き来する）")]
        [SerializeField] Vector3[] _waypoints = Array.Empty<Vector3>();
        [Tooltip("見回りの歩く速さ(m/s)")]
        [SerializeField] float _patrolSpeed = 1.5f;
        [Tooltip("待ち伏せが地面の下から這い出る深さ(m)と秒数")]
        [SerializeField] float _riseDepth = 1.8f;
        [SerializeField] float _riseSeconds = 0.9f;
        [Tooltip("倒しきった時のおまけの灯火の欠片")]
        [SerializeField] int _bonusEmbers = 8;
        [Tooltip("近づいても現れず、合図（EncounterModel.TriggerSquad）で現れる（水門の防衛など）")]
        [SerializeField] bool _manualTrigger;
        [Tooltip("波の数（1 波を倒しきると、間を置いて同じ顔ぶれがもう一度現れる）")]
        [SerializeField] int _waves = 1;
        [Tooltip("波と波の間(秒)")]
        [SerializeField] float _waveDelay = 2f;

        public string DisplayName => _displayName;
        public SquadKind Kind => _kind;
        public IReadOnlyList<SquadMember> Members => _members ?? Array.Empty<SquadMember>();
        public float TriggerRadius => _triggerRadius;
        public float LeashRadius => _leashRadius;
        public float SpawnRadius => _spawnRadius;
        public float WakeRadius => _wakeRadius;
        public IReadOnlyList<Vector3> Waypoints => _waypoints ?? Array.Empty<Vector3>();
        public float PatrolSpeed => _patrolSpeed;
        public float RiseDepth => _riseDepth;
        public float RiseSeconds => _riseSeconds;
        public int BonusEmbers => _bonusEmbers;
        public bool ManualTrigger => _manualTrigger;
        public int Waves => Mathf.Max(1, _waves);
        public float WaveDelay => _waveDelay;

        /// <summary>組み立てツールから設定する。</summary>
        public void Configure(string displayName, SquadKind kind, SquadMember[] members, float trigger, float leash,
                              Vector3[] waypoints, int bonusEmbers)
        {
            _displayName = displayName;
            _kind = kind;
            _members = members;
            _triggerRadius = trigger;
            _leashRadius = leash;
            _waypoints = waypoints ?? Array.Empty<Vector3>();
            _bonusEmbers = bonusEmbers;
        }

        /// <summary>組み立てツールから：合図で現れるか・波の数。</summary>
        public void ConfigureWaves(bool manualTrigger, int waves, float spawnRadius)
        {
            _manualTrigger = manualTrigger;
            _waves = Mathf.Max(1, waves);
            _spawnRadius = spawnRadius;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = _kind == SquadKind.Ambush ? new Color(1f, 0.3f, 0.2f) : new Color(1f, 0.8f, 0.2f);
            Gizmos.DrawWireSphere(transform.position, _triggerRadius);
            Gizmos.color = new Color(1f, 1f, 1f, 0.3f);
            Gizmos.DrawWireSphere(transform.position, _leashRadius);
            if (_waypoints == null) return;
            for (int i = 0; i + 1 < _waypoints.Length; i++) Gizmos.DrawLine(_waypoints[i], _waypoints[i + 1]);
        }
    }
}

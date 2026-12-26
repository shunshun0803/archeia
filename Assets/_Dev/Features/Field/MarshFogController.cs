using System;
using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Field
{
    /// <summary>
    /// 第 3 章「霧の湿地」の霧の設定と「霧が晴れる所（灯）」の一覧（シーンの `MarshFog` に付ける。編集中もプレビューする）。
    /// 霧そのものは MarshFogRendererFeature（全画面）が描く。この部品は毎フレーム、霧の数値と灯の球をシェーダーのグローバル値に書く。
    ///
    /// 【霧が晴れる所】
    ///   ・プレイヤー：灯守は自分の周り（_playerClearRadius、既定 7m）だけ霧を払う＝足元と近くの敵は見える。
    ///   ・灯籠：灯った灯籠の周り（半径 25m 前後）が晴れる。灯籠は <see cref="SetClearer"/> で登録・半径を変える
    ///     （灯す瞬間に半径を広げていく＝霧が押し退けられていく見え方は呼ぶ側が作る）。最大 15 個（プレイヤーで 1 つ使う）。
    /// 【有効の合図】有効な間 _MarshFogEnabled = 1。他の章のシーンにはこの部品が無い＝霧のパスは積まれない。
    /// </summary>
    [ExecuteAlways]
    public sealed class MarshFogController : MonoBehaviour
    {
        [Header("霧")]
        [SerializeField] Color _fogColor = new Color(0.17f, 0.20f, 0.19f);      // 乳白がかった灰緑（0.30 では白い板、0.10 では闇に溶けて「霧に隠れる」感じが出なかった）
        [SerializeField] Color _fogColorRed = new Color(0.24f, 0.05f, 0.04f);   // 北の赤い霧
        [ColorUsage(false, true)] [SerializeField] Color _clearEdgeGlow = new Color(1.2f, 0.65f, 0.25f);
        [Tooltip("地面の高さでの濃さ（1m あたり）。0.26 で 5m 先が 7 割・10m 先がほぼ霧に沈む")]
        [SerializeField] float _density = 0.26f;
        [Tooltip("この高さ(m)より下は一番濃い")]
        [SerializeField] float _baseHeight = 0.5f;
        [Tooltip("上へこの高さ(m)ごとに濃さが 1/e（丘の上・灯台の丘は霧の上に出る）")]
        [SerializeField] float _heightFalloff = 3.5f;
        [SerializeField] float _maxDistance = 120f;
        [Tooltip("霧の炉の中心（xz）。ここに近いほど霧が赤い。以前は「北ほど赤い」で、北西の墓所・北東の灯台まで赤く染まった")]
        [SerializeField] Vector2 _redCenter = new Vector2(0f, 140f);
        [Tooltip("炉からこの距離(m)までは真っ赤")]
        [SerializeField] float _redInner = 35f;
        [Tooltip("炉からこの距離(m)より外は灰緑")]
        [SerializeField] float _redOuter = 100f;
        [Range(0f, 1f)] [SerializeField] float _skyFog = 0.7f;

        [Header("雲海（霧の上面の板。高い所から見下ろした時だけ見える）")]
        [Tooltip("上の板の高さ・不透明度・覆う割合（大きいほど穴が多い）・模様の細かさ")]
        [SerializeField] Vector4 _seaHigh = new Vector4(9f, 0.55f, 0.45f, 0.011f);
        [Tooltip("下の板（同じ並び）")]
        [SerializeField] Vector4 _seaLow = new Vector4(6.5f, 0.9f, 0.3f, 0.018f);
        [Tooltip("霧の色に掛ける明るさ（霧と同じ色だと霧の地面に溶けて見えない）")]
        [SerializeField] float _seaBrightness = 1.7f;
        [Tooltip("物と交わる所を柔らかく消す幅(m)＝梢・塔が雲海から突き抜けて見える")]
        [SerializeField] float _seaSoftDepth = 6f;
        [Tooltip("カメラが板の上この高さ(m)から見え始め、さらに _seaFadeRange で濃くなる（丘を登る途中で急に現れない）")]
        [SerializeField] float _seaFadeStart = 1.5f;
        [SerializeField] float _seaFadeRange = 6f;
        [SerializeField] float _seaDistance = 320f;

        [Header("霧が晴れる所")]
        [SerializeField] Transform _player;
        [SerializeField] float _playerClearRadius = 4f;

        [Serializable]
        public struct Clearer
        {
            public Transform Target;
            public float Radius;
        }

        [Tooltip("初めから晴れている所（灯った灯籠など）。実行中は SetClearer で足す・変える")]
        [SerializeField] List<Clearer> _clearers = new();

        const int MaxClearers = 16;
        static readonly int EnabledId = Shader.PropertyToID("_MarshFogEnabled");
        static readonly int ColorId = Shader.PropertyToID("_MarshFogColor");
        static readonly int ColorRedId = Shader.PropertyToID("_MarshFogColorRed");
        static readonly int GlowId = Shader.PropertyToID("_MarshFogGlow");
        static readonly int DensityId = Shader.PropertyToID("_MarshFogDensity");
        static readonly int BaseId = Shader.PropertyToID("_MarshFogBase");
        static readonly int HeightId = Shader.PropertyToID("_MarshFogHeight");
        static readonly int MaxDistId = Shader.PropertyToID("_MarshFogMaxDistance");
        static readonly int RedCenterId = Shader.PropertyToID("_MarshFogRedCenter");
        static readonly int GlowFromId = Shader.PropertyToID("_MarshFogGlowFrom");
        static readonly int NearId = Shader.PropertyToID("_MarshFogNear");
        static readonly int BoostId = Shader.PropertyToID("_MarshFogBoost");
        static readonly int BoostAmountId = Shader.PropertyToID("_MarshFogBoostAmount");
        static readonly int Sea0Id = Shader.PropertyToID("_MarshFogSea0");
        static readonly int Sea1Id = Shader.PropertyToID("_MarshFogSea1");
        static readonly int SeaParamsId = Shader.PropertyToID("_MarshFogSeaParams");
        static readonly int SeaDistanceId = Shader.PropertyToID("_MarshFogSeaDistance");
        static readonly int SkyId = Shader.PropertyToID("_MarshFogSky");
        static readonly int ClearersId = Shader.PropertyToID("_MarshFogClearers");
        static readonly int ClearCountId = Shader.PropertyToID("_MarshFogClearCount");

        readonly Vector4[] _buffer = new Vector4[MaxClearers];
        readonly List<(float key, Vector4 v)> _sorted = new();

        /// <summary>組み立てツールから設定する。</summary>
        public void Configure(Transform player) => _player = player;

        /// <summary>晴れる所を足す・半径を変える（半径 0 以下で外す）。灯籠が灯る・消える時に呼ぶ。</summary>
        public void SetClearer(Transform target, float radius)
        {
            for (int i = 0; i < _clearers.Count; i++)
            {
                if (_clearers[i].Target != target) continue;
                if (radius <= 0f) _clearers.RemoveAt(i);
                else _clearers[i] = new Clearer { Target = target, Radius = radius };
                return;
            }
            if (radius > 0f) _clearers.Add(new Clearer { Target = target, Radius = radius });
        }

        // 編集中は Update がシーンの変更時にしか呼ばれないので、有効になった瞬間・値を変えた瞬間にも書く
        // （書かないと濃さ 0 のまま＝霧が出ない）。
        /// <summary>
        /// p が晴れている所か（霧影兵が実体化する・霧の拠点の守りが崩れる判定）。晴れの球の内側 inner 割（縁のぼかしの手前）で判定。
        /// includePlayer＝プレイヤーの周りの晴れも数える（霧影兵は数える、拠点の楔は数えない＝灯籠の光だけ）。
        /// </summary>
        public bool IsClear(Vector3 p, bool includePlayer = true, float inner = 0.85f)
        {
            if (includePlayer && _player != null && _playerClearRadius > 0f
                && (p - (_player.position + Vector3.up)).sqrMagnitude <= Sq(_playerClearRadius * inner)) return true;
            foreach (var c in _clearers)
                if (c.Target != null && c.Radius > 0f && (p - c.Target.position).sqrMagnitude <= Sq(c.Radius * inner)) return true;
            return false;
        }

        static float Sq(float v) => v * v;

        // ---------------------------------------------------------------- 濃くなる霧（ボス戦の第 2 形態）

        Vector3 _boostCenter;
        float _boostRadius;
        float _boostAmount, _boostTarget;

        /// <summary>
        /// 中心 center・半径 radius の中だけ霧を (1＋amount) 倍に濃くする（0 で戻す、負なら薄くする）。2 秒ほどでなめらかに。
        /// 霧の炉の祭殿でカエルが第 2 形態になると、祭殿に霧が満ちる（灯籠の光の中だけ晴れる＝晴れの球は濃い霧も消す）。
        /// </summary>
        public void SetBoost(Vector3 center, float radius, float amount)
        {
            _boostCenter = center;
            _boostRadius = radius;
            _boostTarget = Mathf.Max(-0.95f, amount); // 負＝薄くする（-1 で消えきると境目が見えるので少し残す）
        }

        void OnEnable() => Push();
        void OnValidate() { if (isActiveAndEnabled) Push(); }
        void OnDisable() => Shader.SetGlobalFloat(EnabledId, 0f);

        void Update() => Push();

        void Push()
        {
            Shader.SetGlobalFloat(EnabledId, 1f);
            Shader.SetGlobalColor(ColorId, _fogColor);
            Shader.SetGlobalColor(ColorRedId, _fogColorRed);
            Shader.SetGlobalColor(GlowId, _clearEdgeGlow);
            Shader.SetGlobalFloat(DensityId, _density);
            Shader.SetGlobalFloat(BaseId, _baseHeight);
            Shader.SetGlobalFloat(HeightId, _heightFalloff);
            Shader.SetGlobalFloat(MaxDistId, _maxDistance);
            Shader.SetGlobalVector(RedCenterId, new Vector4(_redCenter.x, _redCenter.y, _redInner, _redOuter));
            Shader.SetGlobalVector(Sea0Id, _seaHigh);
            Shader.SetGlobalVector(Sea1Id, _seaLow);
            Shader.SetGlobalVector(SeaParamsId, new Vector4(_seaBrightness, _seaSoftDepth, _seaFadeStart, _seaFadeRange));
            Shader.SetGlobalFloat(SeaDistanceId, _seaDistance);
            Shader.SetGlobalFloat(SkyId, _skyFog);

            int n = 0;
            if (_player != null && _playerClearRadius > 0f)
                _buffer[n++] = new Vector4(_player.position.x, _player.position.y + 1f, _player.position.z, _playerClearRadius);
            // 晴れる所がシェーダーの枠（16）より多い時は、カメラに近い順（球の縁までの距離）に選ぶ
            // （灯籠を全部灯すと 15 基＋灯火台＋プレイヤーで枠を超える。遠くの灯籠の晴れは霧に沈んで見えないので落としてよい）。
            var cam = Camera.main;
            Vector3 eye = cam != null ? cam.transform.position : (_player != null ? _player.position : Vector3.zero);
            _sorted.Clear();
            foreach (var c in _clearers)
                if (c.Target != null && c.Radius > 0f)
                    _sorted.Add((Vector3.Distance(eye, c.Target.position) - c.Radius, new Vector4(c.Target.position.x, c.Target.position.y, c.Target.position.z, c.Radius)));
            if (_sorted.Count > MaxClearers - n) _sorted.Sort((a, b) => a.key.CompareTo(b.key));
            foreach (var (_, v) in _sorted)
            {
                if (n >= MaxClearers) break;
                _buffer[n++] = v;
            }
            for (int i = n; i < MaxClearers; i++) _buffer[i] = Vector4.zero;
            Shader.SetGlobalVectorArray(ClearersId, _buffer);
            Shader.SetGlobalFloat(ClearCountId, n);
            // カメラから主人公までの距離（＋少し）を「霧を薄くする近さ」として渡す。
            float near = 0f;
            if (cam != null && _player != null) near = Vector3.Distance(cam.transform.position, _player.position + Vector3.up) + 0.5f;
            Shader.SetGlobalFloat(NearId, near);
            _boostAmount = Mathf.MoveTowards(_boostAmount, _boostTarget, Time.deltaTime * 1.5f); // 2 秒ほどで満ちる・引く
            Shader.SetGlobalVector(BoostId, new Vector4(_boostCenter.x, _boostCenter.y, _boostCenter.z, _boostRadius));
            Shader.SetGlobalFloat(BoostAmountId, _boostAmount);
            Shader.SetGlobalFloat(GlowFromId, _player != null && _playerClearRadius > 0f ? 1f : 0f); // プレイヤーの球（0 番）の縁は光らせない
        }
    }
}

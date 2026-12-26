using UnityEngine;

namespace TinkerTinker.Boss
{
    /// <summary>ボス部屋の抽象。ボスの Presenter は「プレイヤーが中に入ったか」を見て、戦闘中は入口を閉じる。</summary>
    public interface IBossArenaView
    {
        /// <summary>ボス部屋があるか（無いシーンでは近づくだけで戦闘開始する従来の動き）。</summary>
        bool Exists { get; }

        /// <summary>部屋の中心（ワールド）と、中に入ったとみなす半径(m)。</summary>
        Vector3 Center { get; }
        float Radius { get; }

        /// <summary>入口の霧で閉じる（戦闘中）/ 晴らす（撃破後）。</summary>
        void SetSealed(bool sealedIn);

        /// <summary>入口を施錠する（雑魚の撃破数が足りない間は通れない）/ 解錠する。</summary>
        void SetLocked(bool locked);

        /// <summary>戦闘前へ戻す（プレイヤーが倒れてボス戦をやり直す時）：霧は薄く通れる、遺跡の光は待機の明るさ。</summary>
        void ResetBattle();

        /// <summary>ボスが第 2 形態になった（第 3 章の祭殿は霧が満ちる）。</summary>
        void OnPhaseShift();
    }

    /// <summary>
    /// ボス部屋（フロムゲーの「霧の門の向こう」）。部屋のルートに付け、BossScope の Inspector で参照させる。
    ///
    /// 【流れ】
    ///  1. 入口の霧は最初から見えている（「この先にボスがいる」の合図）。この時は通り抜けられる。
    ///  2. プレイヤーが部屋の中（Center から Radius 以内）に入ると、ボスの Presenter が Summon ＋ SetSealed(true)。
    ///     霧が濃く光り、見えない壁（Collider）が有効になって出られなくなる。
    ///  3. ボスを倒すと SetSealed(false)：霧が晴れて（フェードアウト）壁が消える。
    ///
    /// 【なぜ距離で判定するか】トリガー Collider でも作れるが、判定に Physics のタイミングや Rigidbody の有無が絡む。
    /// ボスの Presenter は毎フレームプレイヤーの位置を知っているので、距離を比べるだけの方が単純で確実。
    /// </summary>
    public sealed class BossArena : MonoBehaviour, IBossArenaView
    {
        [Tooltip("中に入ったとみなす半径(m)。壁の内側より少し小さく（門をくぐって数歩入った所で閉じる）")]
        [SerializeField] float _radius = 14f;

        [Tooltip("拠点を全部制圧するまで門を施錠するか。OFF なら制圧に関係なく開いている（第 2 章：潮を引かせることがボスへの道の条件）")]
        [SerializeField] bool _lockUntilBasesCaptured = true;

        [Tooltip("入口の霧（複数可）")]
        [SerializeField] FogGate[] _gates;

        [Tooltip("遺跡の光（Tinker/AncientGlow の Renderer）。戦闘中は明るく脈打ち、撃破後は落ち着く＝遺跡がボスと連動して起動する")]
        [SerializeField] Renderer[] _glows;

        [SerializeField] float _idleGlow = 0.8f;
        [SerializeField] float _battleGlow = 2.2f;
        [SerializeField] float _clearedGlow = 0.35f;

        [Tooltip("赤い光に侵された遺跡の色（HDR）。ボスを倒すまではこの色＝物語の「青い光が赤く染まった」")]
        [ColorUsage(false, true)] [SerializeField] Color _corruptedColor = new Color(2.6f, 0.25f, 0.18f);
        [Tooltip("祓った後の本来の色（HDR）。撃破で赤からこの色へゆっくり戻る")]
        [ColorUsage(false, true)] [SerializeField] Color _purifiedColor = new Color(2.2f, 1.7f, 1.2f); // 12-12：シアン → 夜明けの暖かい白（WorldBible 1 節）
        [Tooltip("撃破から本来の色へ戻りきるまでの秒数")]
        [SerializeField] float _purifySeconds = 3f;

        [Header("第 2 形態で霧が満ちる（第 3 章の霧の炉の祭殿）")]
        [Tooltip("霧（無い章では空）。ボスが第 2 形態になると、部屋の霧を濃くする＝跳んだカエルが霧に消える")]
        [SerializeField] TinkerTinker.Field.MarshFogController _fog;
        [SerializeField] float _fogBoostRadius = 26f;
        [SerializeField] float _fogBoostAmount = 2.2f;
        [Tooltip("戦闘の始め（第 1 形態）の部屋の霧の倍率の差（-0.85＝15% の濃さ）。祭殿の赤い霧は 10m 先でほぼ見えないほど濃く、" +
                 "そのままではカエルが霧に沈んで戦えなかった。第 1 形態は晴らし、第 2 形態で一気に満ちる＝対比で霧の怖さが出る")]
        [SerializeField] float _fogBattleAmount = -0.85f;

        static readonly int PulseId = Shader.PropertyToID("_Pulse");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        float _purity = -1f;      // 今の色（0＝赤い光／1＝祓った青）。-1 は未初期化
        float _purityTarget;
        MaterialPropertyBlock _mpb;
        /// <summary>
        /// 戦闘中の床の光の上限（_Pulse）。待機（_idleGlow 0.8）の半分。0.9 で撮り直しても床の赤が画面を埋めていた（色が HDR 2.6 の赤）。
        /// 回路の線は見える＝起動したのは分かるが、予告の白金の光より暗い。
        /// </summary>
        const float BattleGlowCap = 0.4f;

        float _glow = -1f;
        float _glowTarget;

        public bool Exists => true;
        public Vector3 Center => transform.position;
        public float Radius => _radius;

        public void OnPhaseShift()
        {
            if (_fog != null) _fog.SetBoost(Center, _fogBoostRadius, _fogBoostAmount);
        }

        public void SetSealed(bool sealedIn)
        {
            // 戦闘開始で霧が晴れる（ボスが見える）／撃破で元の霧へ。
            if (_fog != null) _fog.SetBoost(Center, _fogBoostRadius, sealedIn ? _fogBattleAmount : 0f);
            // 戦闘中の床の光は上限を付ける（2026-12-06 試遊：第 1 章の古竜戦で、床の赤い回路が画面を赤く埋め、
            // ボスの予告の光・ブレスが埋もれて「いつ当たるか分からない」になった）。戦闘中に明るいのは攻撃の予告だけにする。
            _glowTarget = sealedIn ? Mathf.Min(_battleGlow, BattleGlowCap) : _clearedGlow;
            // 封印が解けた＝ボスを倒した（戦闘開始では sealedIn=true）→ 赤い光が祓われて本来の青へ戻る。
            if (!sealedIn) _purityTarget = 1f;
            if (_gates == null) return;
            foreach (var g in _gates) if (g != null) g.SetSealed(sealedIn);
        }

        public void SetLocked(bool locked)
        {
            if (!_lockUntilBasesCaptured) locked = false;
            // 施錠中は遺跡の光も暗め（まだ眠っている）→ 解錠で待機の明るさへ。
            if (_glowTarget <= _idleGlow) _glowTarget = locked ? _idleGlow * 0.4f : _idleGlow;
            if (_gates == null) return;
            foreach (var g in _gates) if (g != null) g.SetLocked(locked);
        }

        public void ResetBattle()
        {
            if (_fog != null) _fog.SetBoost(Center, _fogBoostRadius, 0f);
            _glowTarget = _idleGlow;
            _purityTarget = 0f; // 倒れてやり直し＝まだ赤い光のまま
            if (_gates == null) return;
            foreach (var g in _gates) if (g != null) g.ResetOpen();
        }

        /// <summary>
        /// オープニングムービー用：遺跡の光の色を決める（1＝本来の青、0＝赤く侵された）。instant でなければ _purifySeconds かけて変わる。
        /// ムービーは「青い光が赤く染まる」瞬間を見せ、終わったら赤（0）に戻してゲームを始める。
        /// </summary>
        public void SetMoviePurity(float purity, bool instant)
        {
            _purityTarget = Mathf.Clamp01(purity);
            if (instant) _purity = -1f; // 次の Update ですぐその色にする
            _glowTarget = Mathf.Max(_glowTarget, _idleGlow);
        }

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _glowTarget = _idleGlow;
        }

        void Update()
        {
            // 光の明るさを目標へなめらかに（戦闘開始で遺跡が「起動」していく感じ）。
            float next = _glow < 0f ? _glowTarget : Mathf.MoveTowards(_glow, _glowTarget, 1.5f * Time.deltaTime);
            // 色は赤（侵された）→ 青（祓った）。撃破のスロー演出中も進むよう実時間で。
            float purity = _purity < 0f ? _purityTarget
                         : Mathf.MoveTowards(_purity, _purityTarget, Time.unscaledDeltaTime / Mathf.Max(0.01f, _purifySeconds));
            if ((Mathf.Approximately(next, _glow) && Mathf.Approximately(purity, _purity)) || _glows == null) return;
            _glow = next;
            _purity = purity;
            Color color = Color.Lerp(_corruptedColor, _purifiedColor, Mathf.SmoothStep(0f, 1f, _purity));
            foreach (var r in _glows)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetFloat(PulseId, _glow);
                _mpb.SetColor(ColorId, color);
                r.SetPropertyBlock(_mpb);
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.8f);
            const int n = 48;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                Gizmos.DrawLine(Center + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * _radius,
                                Center + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * _radius);
            }
        }
    }

    /// <summary>ボス部屋が無いシーン用（何もしない）。</summary>
    public sealed class NoBossArena : IBossArenaView
    {
        public bool Exists => false;
        public Vector3 Center => Vector3.zero;
        public float Radius => 0f;
        public void SetSealed(bool sealedIn) { }
        public void SetLocked(bool locked) { }
        public void ResetBattle() { }
        public void OnPhaseShift() { }
    }
}

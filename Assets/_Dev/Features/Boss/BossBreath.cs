using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.Boss
{
    /// <summary>
    /// ボスのブレス（口から吐くエネルギーの光線）の見た目と、当たり判定の先端の位置合わせ。ボスのルートに付ける。
    ///
    /// 【当たり判定】専用の <see cref="AttackHitbox"/>（部位名 "Breath"、始点＝口、終点＝<see cref="_tip"/>）を使う。
    /// 技データで "Breath" の当たり区間を指定すれば、その間だけ判定が出る（爪や尻尾と同じ仕組み）。
    /// このコンポーネントは毎フレーム <see cref="_tip"/> を「光線の先端」に動かすだけ。
    ///
    /// 【向き】頭の向き（首の付け根→頭）に少し下向きを足した方向。薙ぎ払いブレスは頭が左右に振れるので光線も薙ぐ。
    /// 空中からは地面のプレイヤーを狙いたいので、Presenter が渡す狙い（SetAim）へ weight だけ寄せる。
    /// 先端は地面に当たったらそこで止め、当たった所に光芒（着弾の光）を出す。
    ///
    /// 【見た目】太さが一定の円柱 2 本（芯＋太いにじみ。Unlit/EnergyLaser）と口元の点光源。
    /// 以前は LineRenderer（カメラへ向く板で根元が細い）で、角度によって角ばった三角形に見えたので、
    /// どこから見てもまっすぐな太い光の柱になる円柱（ふた無しの筒。コードで生成）に変えた。
    /// 当たり区間の間だけ見せ、吐き始めでふくらみ・吐き終わりでしぼむ（_Alpha と太さをなめらかに）。
    /// </summary>
    public sealed class BossBreath : MonoBehaviour
    {
        [Header("骨")]
        [SerializeField] Transform _mouth;
        [SerializeField] Transform _head;
        [SerializeField] Transform _neck;

        [Header("当たり判定")]
        [Tooltip("ブレス用の AttackHitbox（部位名 Breath、始点＝口、終点＝下の Tip）")]
        [SerializeField] AttackHitbox _hitbox;
        [Tooltip("光線の先端（当たり判定の終点）。このコンポーネントが毎フレーム動かす")]
        [SerializeField] Transform _tip;

        [Header("見た目")]
        [Tooltip("芯の円柱（MeshFilter＋MeshRenderer。メッシュは起動時に筒を生成して入れる）")]
        [SerializeField] MeshRenderer _core;
        [Tooltip("外側のにじみの円柱")]
        [SerializeField] MeshRenderer _glow;
        [SerializeField] Light _light;
        [Tooltip("着弾点の光芒（Unlit/HitFlash の Quad）")]
        [SerializeField] Renderer _impact;

        [Header("形")]
        [SerializeField] float _length = 18f;
        [Tooltip("光線の下向きの角度(度)。頭の左右の向きだけを使い、上下はこの角度に固定する（ブレスの姿勢は頭が下を向くので、" +
                 "頭の上下をそのまま使うと足元の地面に刺さって短くなった）")]
        [SerializeField] float _pitchDown = 10f;
        [Tooltip("芯の直径(m)")]
        [SerializeField] float _coreWidth = 1.8f;
        [Tooltip("にじみの直径(m)")]
        [SerializeField] float _glowWidth = 4.2f;

        // ビームの太さをシャープで見栄えの良い範囲に収める（以前は空中倍率×吐き始め膨張で約 10m の極太になっていた）。
        const float MinCoreWidth = 0.5f, MaxCoreWidth = 0.9f;
        const float MinGlowWidth = 1.2f, MaxGlowWidth = 2.1f;
        float CoreWidth => Mathf.Clamp(_coreWidth, MinCoreWidth, MaxCoreWidth);
        float GlowWidth => Mathf.Clamp(_glowWidth, MinGlowWidth, MaxGlowWidth);

        [Header("空中のブレス")]
        [Tooltip("空中から吐く時の光線の長さ(m)。高さ 10m 前後から地面のプレイヤーまで 25〜30m あり、地上の長さでは途中で切れて薄く見えた")]
        [SerializeField] float _airLength = 45f;
        [Tooltip("空中から吐く時の太さの倍率（カメラから遠いので、地上と同じ太さだと細い線に見えた）")]
        [SerializeField] float _airWidthScale = 1.8f;

        [Header("AAA 演出（第 2 弾）")]
        [Tooltip("着弾の熾火・火花・焦げ跡の軌跡を出す共通部品。未設定なら出さない（Tinker/VFX/Wire AAA Effects で配線）")]
        [SerializeField] TinkerTinker.CombatVfx.ImpactLayersEmitter _fx;
        [Tooltip("光線に沿う陽炎（Tinker/ImpactDistort のマテリアル）。未設定なら出さない")]
        [SerializeField] Material _hazeMaterial;
        [Tooltip("陽炎の太さ（にじみの太さに対する倍率）")]
        [SerializeField] float _hazeWidthScale = 2.0f;

        MeshRenderer _haze;
        float _sprayTimer;
        float _scorchTimer;
        Vector3 _lastScorch;
        bool _hasScorch;

        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int ModeId = Shader.PropertyToID("_Mode");
        static readonly int StrengthId = Shader.PropertyToID("_Strength");
        static readonly int ShapeId = Shader.PropertyToID("_Shape");
        static readonly int LengthId = Shader.PropertyToID("_Length");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static Mesh s_tube;
        MaterialPropertyBlock _mpb;
        Vector3 _aimTarget;
        float _aimWeight;
        float _power; // 0..1 見た目の強さ
        float _air;   // 0=地上のブレス / 1=空中のブレス

        // 稲妻（光線に沿って這う・外へ放電する・着弾点で地面に散る）。ボスのルートの LightningBolts を使う。
        TinkerTinker.CombatVfx.LightningBolts _lightning;
        float _boltTimer;
        // 赤い光に侵された番人の色（2026-10-02 にシアンから変更。ドラゴンの Skin3・遺跡の赤い光とそろえる）。
        static readonly Color BoltColor = new Color(2.6f, 0.55f, 0.35f, 1f);
        [Tooltip("稲妻を出す間隔(秒)。1 回に光線沿い 2 本＋外への放電 1 本（着弾中は地面へも 1 本）")]
        [SerializeField] float _boltInterval = 0.05f;

        [Header("色と迫力（2026-12-06 アルケイオン「蒼白の業火」。A が 0 の色は上書きしない＝マテリアルの色のまま）")]
        [ColorUsage(true, true), Tooltip("芯の色")]
        [SerializeField] Color _coreColor = new Color(0f, 0f, 0f, 0f);
        [ColorUsage(true, true), Tooltip("にじみ（外側の炎の帯）の色")]
        [SerializeField] Color _glowColor = new Color(0f, 0f, 0f, 0f);
        [ColorUsage(true, true), Tooltip("稲妻・溜めの粒・着弾の火花の色")]
        [SerializeField] Color _boltColor = new Color(0f, 0f, 0f, 0f);
        [Tooltip("焦げ跡の種類。Skill＝青白くくすぶるふち / Boss＝赤橙の熾火")]
        [SerializeField] TinkerTinker.CombatVfx.GroundMarkStyle _scorchStyle = TinkerTinker.CombatVfx.GroundMarkStyle.Boss;
        [Tooltip("吐き始めに帯が一気に太くなる量（1＝倍）。0.3 秒で元の太さへ戻る")]
        [SerializeField] float _fireBurstWidth = 0.8f;
        [Tooltip("溜め（撃つ前）に口へ吸い込まれる粒の数（0.05 秒ごと）。0 で溜めの見た目なし")]
        [SerializeField] int _chargeParticles = 5;
        [Tooltip("溜めの粒が出てくる球の半径(m)")]
        [SerializeField] float _chargeRadius = 4f;

        float _fireAt = -10f;   // 当たり区間が始まった時刻（吐き始めの太さの山）
        bool _wasActive;
        bool _burstDone;        // このブレスで最初に地面へ当たった時の「爆ぜ」を出したか
        float _chargeUntil;     // 溜めの見た目を出す終わりの時刻（BossView が予告の残り秒を毎フレーム渡す）
        float _chargeTimer;

        Color Bolt => _boltColor.a > 0f ? _boltColor : BoltColor;
        bool PackBreath => _packFx != null && _packFx.Has(BossFxEvent.Breath);
        bool PackImpact => _packFx != null && _packFx.Has(BossFxEvent.BreathImpact);

        /// <summary>着弾の熾火・火花・焦げ跡を出す共通部品（BossView が台本の自作の手にも使う）。</summary>
        public TinkerTinker.CombatVfx.ImpactLayersEmitter Layers => _fx;

        /// <summary>撃つまでの残り秒。その間、口へ光の粒が吸い込まれる（予告の見た目。判定には関係しない）。</summary>
        public void Charge(float secondsUntilFire)
        {
            _chargeUntil = Time.time + Mathf.Min(secondsUntilFire, 2f);
        }

        BossPackFx _packFx;
        float _nextPackPulse;
        float _nextPackImpact;

        public void SetPackFx(BossPackFx packFx) => _packFx = packFx;

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _lightning = GetComponentInParent<TinkerTinker.CombatVfx.LightningBolts>();
            if (s_tube == null) s_tube = BuildTube(24);
            if (_core != null) _core.GetComponent<MeshFilter>().sharedMesh = s_tube;
            if (_glow != null) _glow.GetComponent<MeshFilter>().sharedMesh = s_tube;
            // 熱の陽炎の筒：にじみより太い筒に Tinker/ImpactDistort（_Mode 1）を貼る。ボスの子（光線の筒と同じ親）に実行時に作る。
            if (_hazeMaterial != null && _glow != null)
            {
                var go = new GameObject("BreathHaze");
                go.transform.SetParent(_glow.transform.parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = s_tube;
                _haze = go.AddComponent<MeshRenderer>();
                _haze.sharedMaterial = _hazeMaterial;
                _haze.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _haze.receiveShadows = false;
                _haze.enabled = false;
            }
            SetVisible(0f, Vector3.zero, Vector3.zero, false);
        }

        /// <summary>光線を target へどれだけ寄せるか（0=頭の向きのまま / 1=target へ）。</summary>
        public void SetAim(Vector3 target, float weight)
        {
            _aimTarget = target;
            _aimWeight = Mathf.Clamp01(weight);
        }

        void LateUpdate()
        {
            if (_mouth == null || _head == null || _neck == null) return;

            // 向き：首→頭の「左右」の向き（薙ぎ払いで頭が振れると光線も薙ぐ）＋決めた角度だけ下。
            // 狙いがあれば寄せる（足元より少し上＝胴体の高さを狙う）。
            Vector3 flat = _head.position - _neck.position;
            flat.y = 0f;
            if (flat.sqrMagnitude < 1e-4f) flat = transform.forward;
            Vector3 dir = Quaternion.AngleAxis(_pitchDown, Vector3.Cross(flat.normalized, Vector3.up) * -1f) * flat.normalized;
            dir.Normalize();
            if (_aimWeight > 0f)
            {
                Vector3 toTarget = (_aimTarget + Vector3.up * 0.8f - _mouth.position).normalized;
                dir = Vector3.Slerp(dir, toTarget, _aimWeight).normalized;
            }

            // 空中（狙いに強く寄せる＝SetAim の weight が 1 に近い）ほど長く太く。地上は 0.6、空中は 1.0（BossPresenter）。
            _air = Mathf.InverseLerp(0.6f, 1f, _aimWeight);
            float length = Mathf.Lerp(_length, _airLength, _air);
            Vector3 start = _mouth.position;
            Vector3 end = start + dir * length;
            bool grounded = TryHitTerrain(start, dir, length, out Vector3 hitPoint);
            if (grounded) end = hitPoint;
            if (_tip != null) _tip.position = end;

            // 当たり区間の間だけ見せる。ふくらみ・しぼみはなめらかに。
            bool active = _hitbox != null && _hitbox.IsActive;
            if (active && !_wasActive) { _fireAt = Time.time; _burstDone = false; _chargeUntil = 0f; }
            _wasActive = active;
            _power = Mathf.MoveTowards(_power, active ? 1f : 0f, Time.deltaTime * (active ? 8f : 4f));
            SetVisible(_power, start, end, grounded);
            if (_power > 0.3f) EmitBolts(start, end, grounded);
            if (!active) TickCharge();
            if (active && _packFx != null && _packFx.Ready)
            {
                // ビームの照準を示す芯に短い粒を重ねる。多段判定が続いても毎フレームは出さない。
                if (PackBreath && Time.time >= _nextPackPulse)
                {
                    _nextPackPulse = Time.time + .18f;
                    _packFx.Play(BossFxEvent.Breath, start, Quaternion.LookRotation(dir));
                    _packFx.Play(BossFxEvent.Breath, Vector3.Lerp(start, end, .5f), Quaternion.LookRotation(dir));
                }
                if (PackImpact && grounded && Time.time >= _nextPackImpact)
                {
                    _nextPackImpact = Time.time + .32f;
                    _packFx.Play(BossFxEvent.BreathImpact, end, Quaternion.identity, Mathf.Lerp(1f, 1.6f, _air));
                }
            }
            TickGroundFx(end, grounded);
        }

        /// <summary>
        /// 光線の周りに稲妻を出す。光線に沿って這う 2 本（光線の表面の少し外側の 2 点を結ぶ）、光線から外へ走る放電 1 本、
        /// 地面に当たっている間は着弾点から周りの地面へ 1 本。実時間で一定の間隔（ヒットストップ中も走る）。
        /// </summary>
        void EmitBolts(Vector3 start, Vector3 end, bool grounded)
        {
            if (_lightning == null) return;
            _boltTimer -= Time.unscaledDeltaTime;
            if (_boltTimer > 0f) return;
            _boltTimer = _boltInterval;

            Vector3 axis = end - start;
            float len = axis.magnitude;
            if (len < 0.5f) return;
            Vector3 fwd = axis / len;
            float radius = GlowWidth * 0.5f * Mathf.Lerp(1f, _airWidthScale, _air);

            // 光線に沿って這う（光線の長さの 15〜35% の区間、表面の少し外を回り込むように）。
            for (int i = 0; i < 2; i++)
            {
                float t0 = Random.Range(0.05f, 0.8f);
                float t1 = Mathf.Min(1f, t0 + Random.Range(0.15f, 0.35f));
                Vector3 a = start + axis * t0 + Radial(fwd) * radius * Random.Range(0.6f, 1.2f);
                Vector3 b = start + axis * t1 + Radial(fwd) * radius * Random.Range(0.6f, 1.2f);
                _lightning.Strike(a, b, radius * 0.35f, 0.22f, 0.12f, Bolt);
            }
            // 外へ走る放電（光線の途中から横へ 1.5〜3.5m）。
            Vector3 p = start + axis * Random.Range(0.1f, 0.95f);
            _lightning.Strike(p, p + Radial(fwd) * Random.Range(1.5f, 3.5f) + fwd * Random.Range(0f, 1.5f), 0.4f, 0.16f, 0.1f, Bolt);
            // 着弾点から地面へ散る稲妻。
            if (grounded)
            {
                Vector3 flat = Random.insideUnitCircle.normalized * Random.Range(1.5f, 4f);
                _lightning.Strike(end + Vector3.up * 0.3f, end + new Vector3(flat.x, 0.1f, flat.y), 0.45f, 0.24f, 0.15f, Bolt);
            }
        }

        /// <summary>
        /// 着弾点の演出：熾火と火花の噴き上げ（0.06 秒おき）＋地面を舐めた軌跡に焦げ跡（先端が 1.1m 以上動いたら 0.35 秒おきに 1 つ）。
        /// 焦げ跡のプール（GroundMarkEmitter）は古い順に使い回すので、軌跡で埋まっても数に上限がある。
        /// 光線が止むか地面から外れたら記録をリセット（次のブレスの 1 つ目は必ず置く）。
        /// </summary>
        void TickGroundFx(Vector3 end, bool grounded)
        {
            if (_fx == null) return;
            if (!grounded || _power < 0.6f) { _hasScorch = false; return; }
            bool custom = _boltColor.a > 0f;
            // 最初に地面へ当たった瞬間だけ「爆ぜる」：大きな焦げ跡＋砂煙・破片、地面を這う土煙の輪、空気のゆがみ、火花の噴き上げ（D2）。
            if (!_burstDone && !PackImpact)
            {
                _burstDone = true;
                _fx.Scorch(end, 2.8f, 2.2f, _scorchStyle);
                _fx.GroundRing(end, 3.2f, new Color(0.30f, 0.27f, 0.24f, 0.6f), 7f);
                _fx.Distortion(end + Vector3.up * 0.6f, 7f, 0.035f);
                _fx.Sparks(end + Vector3.up * 0.2f, Vector3.up, 24, custom ? _boltColor : TinkerTinker.CombatVfx.ImpactLayersEmitter.BossSpark, 11f);
                _scorchTimer = 0.35f; _lastScorch = end; _hasScorch = true; // 直後の軌跡の焦げ跡と重ねない
            }
            _sprayTimer -= Time.deltaTime;
            if (_sprayTimer <= 0f && !PackImpact)
            {
                _sprayTimer = 0.06f;
                _fx.Sparks(end + Vector3.up * 0.1f, Vector3.up, 4, custom ? _boltColor : TinkerTinker.CombatVfx.ImpactLayersEmitter.BossSpark, 7f);
                _fx.Embers(end + Vector3.up * 0.2f, 2, custom ? _boltColor : TinkerTinker.CombatVfx.ImpactLayersEmitter.BossEmber, 0.5f);
            }
            _scorchTimer -= Time.deltaTime;
            if (_scorchTimer <= 0f && (!_hasScorch || (end - _lastScorch).sqrMagnitude > 1.2f * 1.2f))
            {
                _scorchTimer = 0.35f;
                _lastScorch = end;
                _hasScorch = true;
                _fx.Scorch(end, 1.4f, 0f, _scorchStyle); // 砂煙は出さない（軌跡で量が増えすぎないように）
            }
        }

        /// <summary>
        /// 溜め：撃つ前の残り時間のあいだ、周りの球面から口へ光の粒を吸い込ませ、口元の灯りを強めていく（D2）。
        /// 粒は 0.05 秒ごとに少しずつ（一度に出すと予算を食い、吸い込む流れに見えない）。
        /// </summary>
        void TickCharge()
        {
            if (_fx == null || _mouth == null || _chargeParticles <= 0) return;
            float left = _chargeUntil - Time.time;
            if (left <= 0f) return;
            _chargeTimer -= Time.deltaTime;
            if (_chargeTimer > 0f) return;
            _chargeTimer = 0.05f;
            // 粒の寿命＝撃つまでの残り（最大 0.45 秒）。撃つ瞬間にちょうど口へ集まりきる。
            _fx.Converge(_mouth.position, _chargeParticles, _chargeRadius, Bolt, Mathf.Clamp(left, 0.12f, 0.45f));
            if (_light != null)
            {
                _light.enabled = true;
                _light.transform.position = _mouth.position;
                _light.intensity = Mathf.Lerp(4f, 0.5f, Mathf.Clamp01(left / 1.2f)); // 撃つ直前ほど明るい
            }
        }

        /// <summary>fwd に垂直なランダムな向き（正規化）。</summary>
        static Vector3 Radial(Vector3 fwd)
        {
            Vector3 side = Vector3.Cross(fwd, Mathf.Abs(fwd.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
            Vector3 up = Vector3.Cross(side, fwd);
            float a = Random.Range(0f, Mathf.PI * 2f);
            return side * Mathf.Cos(a) + up * Mathf.Sin(a);
        }

        /// <summary>
        /// 光線が地面（地形）に当たる点を探す。物理の Raycast だとプレイヤーや壁で止まって光線が短く切れたので、
        /// 地形の高さだけを見て、光線に沿って少しずつ進み、地面より下に入った所を当たりとする。
        /// </summary>
        static bool TryHitTerrain(Vector3 start, Vector3 dir, float length, out Vector3 point)
        {
            point = start + dir * length;
            var terrain = Terrain.activeTerrain;
            if (terrain == null) return false;
            const float step = 0.5f;
            Vector3 prev = start;
            for (float d = step; d <= length; d += step)
            {
                Vector3 p = start + dir * d;
                float ground = terrain.SampleHeight(p) + terrain.GetPosition().y;
                if (p.y <= ground)
                {
                    // 直前の点との間で地面の高さに合わせる（段差のようにカクつかないように）。
                    float groundPrev = terrain.SampleHeight(prev) + terrain.GetPosition().y;
                    float t = Mathf.InverseLerp(prev.y - groundPrev, p.y - ground, 0f);
                    point = Vector3.Lerp(prev, p, t);
                    return true;
                }
                prev = p;
            }
            return false;
        }

        void SetVisible(float power, Vector3 start, Vector3 end, bool grounded)
        {
            bool on = power > 0.001f;
            // 吐き始めの山：膨張しすぎないよう上限 0.35、空中太さ倍率も上限 1.3 に抑えてシャープな光線にする。
            float burst = 1f + Mathf.Min(_fireBurstWidth, 0.35f) * (1f - Mathf.SmoothStep(0f, 1f, (Time.time - _fireAt) / 0.3f));
            float widthScale = Mathf.Lerp(1f, Mathf.Min(_airWidthScale, 1.3f), _air) * burst;
            SetLine(_core, on, start, end, CoreWidth * widthScale * Mathf.Lerp(0.3f, 1f, power), power, _coreColor);
            SetLine(_glow, on && !PackBreath, start, end, GlowWidth * widthScale * Mathf.Lerp(0.3f, 1f, power), power, _glowColor);
            // 陽炎：にじみより太く、強さは 0.8 倍（_Mode 1＝ビーム用。光線の力に合わせてふくらむ）。
            if (_haze != null)
            {
                SetLine(_haze, on && !PackBreath, start, end, GlowWidth * _hazeWidthScale * widthScale * Mathf.Lerp(0.3f, 1f, power), power * 0.8f);
                if (_haze.enabled)
                {
                    _haze.GetPropertyBlock(_mpb);
                    _mpb.SetFloat(ModeId, 1f);
                    _mpb.SetFloat(StrengthId, 0.02f);
                    _haze.SetPropertyBlock(_mpb);
                }
            }
            if (_light != null && (on || Time.time >= _chargeUntil))
            {
                _light.enabled = on;
                _light.intensity = 6f * power;
                _light.transform.position = start;
            }
            if (_impact != null)
            {
                // 着弾演出は ImpactLayersEmitter（火花・焦げ・土煙・ゆがみ）＋PackImpact で表現するため、
                // 四角い板（Quad）がチープに見える _impact は無効化する。
                _impact.enabled = false;
            }
        }

        /// <summary>円柱を start→end に合わせる（筒は +Y 方向に長さ 1・直径 1 なので、Y を長さ・XZ を太さに拡大）。</summary>
        void SetLine(MeshRenderer beam, bool on, Vector3 start, Vector3 end, float width, float alpha, Color color = default)
        {
            if (beam == null) return;
            beam.enabled = on;
            if (!on) return;
            Vector3 d = end - start;
            float length = d.magnitude;
            if (length < 0.01f) { beam.enabled = false; return; }
            var t = beam.transform;
            t.SetPositionAndRotation(start, Quaternion.FromToRotation(Vector3.up, d / length));
            // 太さ・長さは m で指定したいので、親（ボスの拡大率）を打ち消して拡大する。
            Vector3 ps = t.parent != null ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(width / ps.x, length / ps.y, width / ps.z);
            beam.GetPropertyBlock(_mpb);
            _mpb.SetFloat(AlphaId, alpha);
            _mpb.SetFloat(LengthId, length);
            if (color.a > 0f) _mpb.SetColor(ColorId, color);
            beam.SetPropertyBlock(_mpb);
        }

        /// <summary>
        /// ふた無しの円柱（筒）を作る。底面の中心が原点、+Y へ長さ 1、直径 1。UV は x=周方向、y=長さ方向（0=口 / 1=先端）。
        /// ふたがあると先端に平たい円盤が見えて角ばるので、側面だけ。
        /// </summary>
        static Mesh BuildTube(int segments)
        {
            var mesh = new Mesh { name = "BreathTube" };
            var verts = new Vector3[(segments + 1) * 2];
            var normals = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segments * 6];
            for (int i = 0; i <= segments; i++)
            {
                float a = (float)i / segments * Mathf.PI * 2f;
                var n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts[i * 2] = n * 0.5f;
                verts[i * 2 + 1] = n * 0.5f + Vector3.up;
                normals[i * 2] = normals[i * 2 + 1] = n;
                uvs[i * 2] = new Vector2((float)i / segments, 0f);
                uvs[i * 2 + 1] = new Vector2((float)i / segments, 1f);
            }
            for (int i = 0; i < segments; i++)
            {
                int b = i * 2, t = i * 6;
                // 外向きの面（Cull Back で外側から見える巻き順）。
                tris[t] = b; tris[t + 1] = b + 1; tris[t + 2] = b + 2;
                tris[t + 3] = b + 2; tris[t + 4] = b + 1; tris[t + 5] = b + 3;
            }
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(1f, 1f, 1f));
            return mesh;
        }
    }
}

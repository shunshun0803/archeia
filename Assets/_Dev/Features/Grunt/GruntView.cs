using System.Collections.Generic;
using TinkerTinker.Combat;
using TinkerTinker.LockOn;
using UnityEngine;

namespace TinkerTinker.Grunt
{
    /// <summary>
    /// 雑魚 1 体の見た目と体（MonoBehaviour、雑魚のプレハブのルートに付ける）。頭脳（GruntModel）は持たない。
    /// 群れの Presenter（GruntHordePresenter）がまとめて動かす。
    ///
    /// 【アニメ】ボスと同じく、遷移を配線せずステート名を直接クロスフェードで再生する（Idle/Walk/Run/Attack/Hit_L/Hit_R/Launched/Down/Die）。
    /// 人型の骨格なので、主人公のアニメ（SS_*）をそのまま使える。
    /// 【移動】スクリプトで水平に動かし、高さは地形（Terrain.SampleHeight）に合わせる（何十体いても軽いよう、物理の Raycast は使わない）。
    /// 【判定】剣の AttackHitbox（部位名 Sword）で当て、子の Hurtbox で食らう。
    /// </summary>
    public sealed class GruntView : MonoBehaviour
    {
        [SerializeField] Animator _animator;
        [Tooltip("剣の攻撃判定")]
        [SerializeField] AttackHitbox _sword;
        [SerializeField] LockOnTarget _lockOnTarget;
        [Tooltip("攻撃判定で探すレイヤー。未設定なら \"Hurtbox\"")]
        [SerializeField] LayerMask _targetMask;
        [Tooltip("体の半径(m)（雑魚同士・プレイヤーとの押し合い）")]
        [SerializeField] float _bodyRadius = 0.45f;
        [Tooltip("頭上の HP・体幹のバーの高さ(m)（隊長）")]
        [SerializeField] float _barHeight = 3.2f;

        Transform _hand;          // 右手（射手が光弾を溜めて放つ位置）
        Transform _bar;           // 頭上のバー（使う種類だけ、最初に使う時に作る）
        RectTransform _hpFill, _poiseFill;

        Hurtbox[] _hurtboxes;
        Collider[] _hurtColliders;
        readonly Dictionary<string, int> _hashes = new();

        public Vector3 Position => transform.position;
        public Vector3 Forward => transform.forward;
        public Vector3 Right => transform.right;
        public float BodyRadius => _bodyRadius;

        /// <summary>右手の位置（射手が光弾を溜めて放つ所）。骨が無ければ胸の高さ。</summary>
        public Vector3 HandPosition => _hand != null ? _hand.position : transform.position + Vector3.up * 1.4f * transform.lossyScale.y;

        /// <summary>体の骨（撃破・出現の光の粒を出す位置）。人型の主な骨を Awake で集める。</summary>
        public Transform[] FxPoints { get; private set; } = System.Array.Empty<Transform>();

        static readonly HumanBodyBones[] FxBones =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot,
        };

        // 局所ヒットストップ（斬られた瞬間にこの 1 体のアニメだけ一瞬止める）。
        TinkerTinker.Combat.AnimatorFreeze _freeze;

        public void Freeze(float seconds) => _freeze?.Freeze(seconds);

        /// <summary>ヒットストップで止まっている間か（押し出し・のけぞりの滑りも止める＝止まった瞬間がぶれない）。</summary>
        public bool IsHitFrozen => _freeze != null && _freeze.IsFrozen;

        // ---- 氷で凍らされている間（氷ビルド。Docs/Perks.md §2）------------------------------------------------
        // 【方式】アニメは AnimatorFreeze.SetHold で完全に止め、見た目は AncientMachine の _GlowColor（淡い氷色の HDR）・_SelfGlow（面を氷色へ寄せる）・
        // _RimStrength（縁を白く光らせる）を MaterialPropertyBlock で書く。マテリアルは複製しない（燃え崩れ・組み上がりと同じ流儀＝凍っている個体だけ MPB）。
        // 撃破の燃え崩れ・組み上がりの最中は MPB がそちらのものなので、凍結の見た目は書かない（解く時も触らない）。
        static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        static readonly int SelfGlowId = Shader.PropertyToID("_SelfGlow");
        static readonly int RimStrengthId = Shader.PropertyToID("_RimStrength");
        static readonly Color IceGlow = new Color(0.7f, 1.5f, 2.3f, 1f);
        MaterialPropertyBlock _frostBlock;
        bool _frostLook;

        /// <summary>凍る（true）／解ける（false）。アニメを止め、氷の見た目にする。プールへ戻す時・倒された時は必ず false に戻す。</summary>
        public void SetFrostFrozen(bool frozen)
        {
            if (_frostLook == frozen) return;
            _frostLook = frozen;
            _freeze?.SetHold(frozen);
            if (_dissolving || _materializing) return; // 燃え崩れ・組み上がりの MPB を壊さない
            if (_bodyRenderers == null) _bodyRenderers = GetComponentsInChildren<Renderer>(true);
            if (frozen)
            {
                _frostBlock ??= new MaterialPropertyBlock();
                _frostBlock.SetColor(GlowColorId, IceGlow);
                _frostBlock.SetFloat(SelfGlowId, 0.42f);
                _frostBlock.SetFloat(RimStrengthId, 1.5f);
                foreach (var r in _bodyRenderers)
                {
                    if (r == null || r is ParticleSystemRenderer || r.transform == _bar) continue;
                    r.SetPropertyBlock(_frostBlock);
                }
            }
            else ClearDissolve(); // MPB を外すだけ（燃え崩れ中ではないので、元のマテリアルへ戻る）
        }


        // ---- 帯電している間（第 5 章の雷槍兵・嵐の拠点の守備隊）---------------------------------------------
        // 凍結と同じ MaterialPropertyBlock 方式で、光を紫がかった白に強め、縁を光らせる。凍結・炎上・燃え崩れの最中は触らない。
        static readonly Color ChargeGlow = new Color(0.9f, 0.6f, 1.7f, 1f);
        MaterialPropertyBlock _chargeBlock;
        bool _chargedLook;

        /// <summary>帯電の見た目を ON/OFF。OFF では MPB を外して元の材質へ戻す。</summary>
        public void SetCharged(bool on)
        {
            if (_chargedLook == on) return;
            _chargedLook = on;
            if (_dissolving || _materializing || _frostLook) return;
            if (_bodyRenderers == null) _bodyRenderers = GetComponentsInChildren<Renderer>(true);
            if (on)
            {
                _chargeBlock ??= new MaterialPropertyBlock();
                _chargeBlock.SetColor(GlowColorId, ChargeGlow);
                _chargeBlock.SetFloat(SelfGlowId, 0.06f);
                _chargeBlock.SetFloat(RimStrengthId, 1.6f);
                foreach (var r in _bodyRenderers)
                {
                    if (r == null || r is ParticleSystemRenderer || r.transform == _bar) continue;
                    r.SetPropertyBlock(_chargeBlock);
                }
            }
            else if (!_burnLook) ClearDissolve();
        }

        public bool IsChargedLook => _chargedLook;

        // ---- ラストラッシュ中（無双のエリアの残り LastRushRemaining 体。2026-12-06 L2「赤い殺気」→12-07 白金）-------------------------------------
        // 残った敵が白金に光り、縁も光る＝「これが最後の群れ」が遠くから見える。帯電と同じ MPB 方式。
        // 色：最初は赤だったが、2026-12-07 に雑魚の普段の光が赤（GruntArmor の _GlowColor 2.2,0.22,0.25）になって見分けがつかなくなり、
        // 撮影した 4 案からユーザーが「A：白金」を選んだ。凍結（水色）・帯電（青紫）・炎上（橙）・組み上がり（シアン）とも被らない。
        // 凍結・炎上・帯電・燃え崩れ・組み上がりの最中はそちらを優先して触らない（それらが終わった時は元の材質へ戻る）。
        static readonly Color RushGlow = new Color(2.6f, 2.1f, 1.2f, 1f); // 白金（HDR）
        MaterialPropertyBlock _rushBlock;
        bool _rushLook;     // 外から頼まれている状態
        bool _rushApplied;  // 実際に MPB へ書いてある状態

        /// <summary>ラストラッシュの赤い光を ON/OFF。毎フレーム呼んでよい（変わった時だけ書く）。</summary>
        // 【2026-12-07 不具合】以前は「頼まれた状態」だけを覚えていたので、組み上がり（湧いた直後）や凍結の最中に ON を頼まれると
        // 書くのを飛ばしたまま「もう ON」と覚えてしまい、組み上がりが終わっても光らなかった（＝最後の突撃で光らない敵がいる）。
        // 頼まれた状態と書いた状態を分け、他の見た目が終わった後のフレームで改めて書く。
        public void SetRushGlow(bool on)
        {
            _rushLook = on;
            if (_dissolving || _materializing || _frostLook || _chargedLook || _burnLook)
            {
                _rushApplied = false; // 他の見た目が MPB を持っている。終わった後にもう一度書かせる
                return;
            }
            if (_rushApplied == on) return;
            _rushApplied = on;
            if (_bodyRenderers == null) _bodyRenderers = GetComponentsInChildren<Renderer>(true);
            if (on)
            {
                _rushBlock ??= new MaterialPropertyBlock();
                _rushBlock.SetColor(GlowColorId, RushGlow);
                _rushBlock.SetFloat(SelfGlowId, 0.05f);
                _rushBlock.SetFloat(RimStrengthId, 1.8f);
                foreach (var r in _bodyRenderers)
                {
                    if (r == null || r is ParticleSystemRenderer || r.transform == _bar) continue;
                    r.SetPropertyBlock(_rushBlock);
                }
            }
            else ClearDissolve();
        }

        // ---- 炎上している間（炎ビルド。IBurnLook）---------------------------------------------------------
        // 【方式】凍結と同じく AncientMachine の _GlowColor・_SelfGlow・_RimStrength を MaterialPropertyBlock で橙に寄せ、
        // 約 0.07 秒ごとに値をずらして「ちらつき」にする（毎フレーム書くと 30 体×全レンダラーで重いので間引く）。
        // 燃え崩れ・組み上がり・凍結の最中は MPB がそちらのものなので触らない。炎の粒そのものは BuildVisuals が出す。
        static readonly Color BurnGlowA = new Color(1.5f, 0.45f, 0.06f, 1f);  // 濃い橙（強すぎると全身がのっぺり黄色になった）
        static readonly Color BurnGlowB = new Color(2.4f, 1.1f, 0.2f, 1f);    // 明るい橙〜黄
        MaterialPropertyBlock _burnBlock;
        bool _burnLook;
        float _burnFlickerAt;

        /// <summary>炎上の見た目を ON/OFF。OFF では MPB を外して元の材質へ戻す（燃え崩れ中は触らない）。</summary>
        public void SetBurning(bool on)
        {
            if (_burnLook == on) return;
            _burnLook = on;
            _burnFlickerAt = 0f;
            if (!on && !_dissolving && !_materializing && !_frostLook) ClearDissolve();
        }

        /// <summary>炎を出す体の位置（人型の主な骨の 1 つ、少しばらす）。骨が無ければ胸の高さ。</summary>
        public bool TryGetFirePoint(out Vector3 point)
        {
            if (FxPoints.Length == 0) { point = Position + Vector3.up; return true; }
            var t = FxPoints[Random.Range(0, FxPoints.Length)];
            if (t == null) { point = Position + Vector3.up; return true; }
            point = t.position + Random.insideUnitSphere * 0.08f;
            return true;
        }

        void TickBurnLook()
        {
            if (!_burnLook || _dissolving || _materializing || _frostLook) return;
            if (Time.unscaledTime < _burnFlickerAt) return;
            _burnFlickerAt = Time.unscaledTime + 0.07f;
            if (_bodyRenderers == null) _bodyRenderers = GetComponentsInChildren<Renderer>(true);
            _burnBlock ??= new MaterialPropertyBlock();
            // ちらつき：橙〜黄のあいだをランダムに、面の発光も 0.18〜0.36 でゆらす。
            float k = Random.value;
            _burnBlock.SetColor(GlowColorId, Color.Lerp(BurnGlowA, BurnGlowB, k));
            _burnBlock.SetFloat(SelfGlowId, Mathf.Lerp(0.05f, 0.14f, Random.value));
            _burnBlock.SetFloat(RimStrengthId, 1.1f);
            foreach (var r in _bodyRenderers)
            {
                if (r == null || r is ParticleSystemRenderer || r.transform == _bar) continue;
                r.SetPropertyBlock(_burnBlock);
            }
        }
        void Update()
        {
            _freeze?.Tick(Time.unscaledDeltaTime);
            TickDissolve();
            TickBurnLook();
        }

        // ---- 機械の燃え崩れ（撃破）／組み上がり（出現） ------------------------------------------------
        // 【方式】Tinker/AncientMachine の _Dissolve（0=無傷〜1=消滅）を MaterialPropertyBlock で全レンダラーに書く。
        // マテリアルは複製しない（40〜60 体いても増えない）。MPB を付けるのは燃えている／組み上がっている最中の個体だけで、
        // 終わったら SetPropertyBlock(null) で外す＝普段は SRP Batcher のまま。
        // 撃破：縁は赤橙の HDR（Bloom で燃える）、燃えながら骨の位置から火の粉（GruntDissolveFx.Embers）。終わったらプールへ。
        // 出現：同じ式を 1→0 の逆再生、縁はシアン（遺跡の光）。
        static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
        static readonly int DissolveColorId = Shader.PropertyToID("_DissolveColor");
        MaterialPropertyBlock _dissolveBlock;
        bool _dissolving;           // 燃え崩れの最中（この間は Model が Inactive でもプールに戻さない）
        bool _materializing;        // 組み上がりの最中
        float _dissolveT, _dissolveDuration;
        float _emberTimer;
        GruntDissolveFx _dissolveFx;
        static readonly Color BurnColor = new Color(3.6f, 1.9f, 0.55f, 1f); // 12-12：赤橙 → 琥珀（熾火で燃え尽きて灰になる。赤は緋の澱の色なので避ける）
        static readonly Color BuildColor = new Color(0.6f, 2.4f, 3.8f, 1f);

        /// <summary>燃え崩れの最中か（プールの再利用でこの個体を出さないための目印）。</summary>
        public bool IsDissolving => _dissolving;

        /// <summary>撃破：seconds 秒かけて燃え崩れ、終わったらプールへ戻す（Deactivate）。fx が null なら火の粉は出さない。</summary>
        public void BeginDissolve(float seconds, GruntDissolveFx fx)
        {
            if (!gameObject.activeSelf) return;
            if (_bodyRenderers == null) _bodyRenderers = GetComponentsInChildren<Renderer>(true);
            SetTargetable(false);
            SetFloatPartsActive(false);
            _dissolving = true; _materializing = false;
            _dissolveT = 0f; _dissolveDuration = Mathf.Max(0.1f, seconds);
            _dissolveFx = fx; _emberTimer = 0f;
            WriteDissolve(0f, BurnColor);
        }

        /// <summary>出現：seconds 秒かけて組み上がる（Activate の直後に呼ぶ）。</summary>
        public void BeginMaterialize(float seconds)
        {
            if (_bodyRenderers == null) _bodyRenderers = GetComponentsInChildren<Renderer>(true);
            _dissolving = false; _materializing = true;
            _dissolveT = 0f; _dissolveDuration = Mathf.Max(0.1f, seconds);
            WriteDissolve(1f, BuildColor);
        }

        void TickDissolve()
        {
            if (!_dissolving && !_materializing) return;
            _dissolveT += Time.deltaTime;
            float n = Mathf.Clamp01(_dissolveT / _dissolveDuration);
            if (_dissolving)
            {
                // 前半はゆっくり燃え広がり、後半で一気に崩れる（smoothstep）。
                WriteDissolve(n * n * (3f - 2f * n), BurnColor);
                _emberTimer -= Time.deltaTime;
                if (_emberTimer <= 0f && _dissolveFx != null)
                {
                    _emberTimer = 0.07f;
                    _dissolveFx.Embers(FxPoints, Position, Mathf.CeilToInt(5f * (1f - n * 0.6f)));
                }
                if (n >= 1f)
                {
                    _dissolving = false;
                    ClearDissolve();
                    Deactivate();
                }
            }
            else
            {
                WriteDissolve(1f - n, BuildColor);
                if (n >= 1f) { _materializing = false; ClearDissolve(); }
            }
        }

        void WriteDissolve(float amount, Color edge)
        {
            _dissolveBlock ??= new MaterialPropertyBlock();
            _dissolveBlock.SetFloat(DissolveId, amount);
            _dissolveBlock.SetColor(DissolveColorId, edge);
            foreach (var r in _bodyRenderers)
            {
                if (r == null || r is ParticleSystemRenderer || r.transform == _bar) continue;
                r.SetPropertyBlock(_dissolveBlock);
            }
        }

        void ClearDissolve()
        {
            if (_bodyRenderers == null) return;
            foreach (var r in _bodyRenderers)
            {
                if (r == null || r is ParticleSystemRenderer || r.transform == _bar) continue;
                r.SetPropertyBlock(null);
            }
        }

        void Awake()
        {
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            _freeze = new TinkerTinker.Combat.AnimatorFreeze(_animator);
            if (_animator != null) _animator.applyRootMotion = false; // 移動はスクリプト（アニメはその場で動く）
            if (_lockOnTarget == null) _lockOnTarget = GetComponentInChildren<LockOnTarget>();
            if (_targetMask.value == 0) _targetMask = LayerMask.GetMask("Hurtbox");
            _hurtboxes = GetComponentsInChildren<Hurtbox>(true);
            _hurtColliders = new Collider[_hurtboxes.Length];
            for (int i = 0; i < _hurtboxes.Length; i++) _hurtColliders[i] = _hurtboxes[i].GetComponent<Collider>();

            if (_animator != null && _animator.isHuman) _hand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (_animator != null && _animator.isHuman)
            {
                var list = new System.Collections.Generic.List<Transform>();
                foreach (var b in FxBones)
                {
                    var t = _animator.GetBoneTransform(b);
                    if (t != null) list.Add(t);
                }
                FxPoints = list.ToArray();
            }
        }

        /// <summary>出現させる（プールから出して、その場所・向きに置く）。</summary>

        internal void EnableMusouOptimizations()
        {
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                // 本体の影は残し、別メッシュの装甲だけを対象にする。
                if (renderer.gameObject.name.IndexOf("armor", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    renderer.gameObject.name.IndexOf("plate", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        public void Activate(Vector3 position, Quaternion rotation)
        {
            position.y = GroundHeight(position); // position.y は置きたい高さ（建物の上の部隊なら屋根の高さ）。そこから下の足場へ
            _riseOffset = 0f;
            _riseTarget = 0f;
            if (_dissolving || _materializing) { _dissolving = _materializing = false; ClearDissolve(); } // 前回の燃え残りを必ず消す
            transform.SetPositionAndRotation(position, rotation);
            gameObject.SetActive(true);
            SetTargetable(true);
            SetFloatPartsActive(true);
        }

        float _riseOffset;  // 地面の下に沈めている深さ（待ち伏せが這い出る間・潜り兵が潜っている間）
        float _riseTarget;  // 沈める深さの目標（0＝地上へ）
        float _riseSpeed;

        /// <summary>
        /// 地面（浅瀬の底）の下 depth(m) から seconds 秒で這い出る（待ち伏せ）。SnapToGround が毎フレーム沈める量を減らしていく。
        /// 吹き飛んだら打ち切る（空中は沈めない）。
        /// </summary>
        public void Rise(float depth, float seconds)
        {
            _riseOffset = Mathf.Max(0f, depth);
            _riseTarget = 0f;
            _riseSpeed = _riseOffset / Mathf.Max(0.05f, seconds);
            Vector3 p = transform.position;
            p.y = GroundHeight(p) - _riseOffset;
            transform.position = p;
        }

        /// <summary>潜る：seconds 秒で地面（浅瀬の底）の下 depth(m) まで沈み、Surface されるまで留まる（潜り兵）。</summary>
        public void Sink(float depth, float seconds)
        {
            _riseTarget = Mathf.Max(0f, depth);
            _riseSpeed = _riseTarget / Mathf.Max(0.05f, seconds);
        }

        /// <summary>潜ったまま、水平に動かす（地面に沿って。沈めた深さはそのまま）。</summary>
        public void MoveSubmerged(Vector3 target, float maxStep)
        {
            Vector3 p = transform.position;
            Vector3 to = target - p;
            to.y = 0f;
            if (to.magnitude > maxStep) to = to.normalized * maxStep;
            p += to;
            transform.position = p;
        }

        public bool IsRising => _riseOffset > 0f && _riseTarget <= 0f;

        /// <summary>立ち位置と向きをそろえる（とどめの組みで、プレイヤーの正面へ向かい合わせる）。</summary>
        public void Place(Vector3 position, Vector3 forward)
        {
            forward.y = 0f;
            transform.SetPositionAndRotation(position, forward.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(forward) : transform.rotation);
            SnapToGround(false);
        }

        public void Deactivate()
        {
            if (_dissolving || _materializing) { _dissolving = _materializing = false; ClearDissolve(); }
            SetVeiled(false);
            if (_bar != null) { _bar.gameObject.SetActive(false); _barDead = false; _lastHp = -1f; }
            gameObject.SetActive(false);
        }

        /// <summary>
        /// 頭上の HP・体幹のバーを出す（隊長）。hp01・poise01 は 0〜1。最初に呼ばれた時に作る（使わない種類には作らない）。
        /// 【作り】ワールド空間の小さな Canvas に、黒い背景・赤い HP・黄色い体幹の 3 本。カメラの方を向ける（LateUpdate）。
        /// </summary>
        public void SetHealthBar(float hp01, float poise01)
        {
            if (_bar == null) BuildBar();
            if (!_bar.gameObject.activeSelf) _bar.gameObject.SetActive(true);
            // 【最適化】値が変わった時だけ書く（RectTransform の書き換えは Canvas の再構築を起こすので、毎フレームは重い）。
            hp01 = Mathf.Clamp01(hp01);
            if (_barDead) return; // 撃破の表示中（MarkBarDead 後）は生きている時の値で上書きしない
            if (_lastHp < 0f) { _chipHp = hp01; _barFade.alpha = 1f; _chipFill.anchorMax = new Vector2(hp01, _chipFill.anchorMax.y); } // 出し直し（プールの再利用）は減りの帯を今の値から始める
            // 2026-11-16：poise01 が負なら体幹の無い種類（隊長・拠点兵長）＝体幹の帯と溝を隠して HP だけ出す。
            bool hasPoise = poise01 >= 0f;
            if (_poiseTrack != null && _poiseTrack.activeSelf != hasPoise) _poiseTrack.SetActive(hasPoise);
            else if (_poiseTrack == null && _poiseFill.gameObject.activeSelf != hasPoise) _poiseFill.gameObject.SetActive(hasPoise);
            poise01 = Mathf.Clamp01(poise01);
            if (hp01 != _lastHp)
            {
                if (hp01 < _lastHp) _chipDelay = 0.25f; // 減った：遅れて減る帯（チップ）が少し待ってから追いかける
                _lastHp = hp01;
                _hpFill.anchorMax = new Vector2(hp01, _hpFill.anchorMax.y);       // 縦の範囲はそのまま、横の長さだけ変える
            }
            if (poise01 != _lastPoise)
            {
                _lastPoise = poise01;
                _poiseFill.anchorMax = new Vector2(poise01, _poiseFill.anchorMax.y);
            }
        }

        float _lastHp = -1f, _lastPoise = -1f; // 直前に書いたバーの値（-1 = 未設定）
        RectTransform _chipFill;               // 遅れて減る白い帯（大きく削られた量が見える）
        GameObject _poiseTrack;                // 体勢バーの溝（体勢なしの種類では溝ごと隠す）
        CanvasGroup _barFade;
        float _chipHp, _chipDelay;
        bool _barDead;                         // 撃破後の表示中（0 を見せてから消す）
        float _barDeadTimer;
        const float BarDeadHold = 0.4f, BarDeadFade = 0.2f; // 0 になってから残す秒 → 消える秒（実時間）

        /// <summary>
        /// 倒された瞬間に呼ぶ：バーを即 0 にして減りの帯を流し、約 0.4 秒残してから薄く消す。
        /// 【なぜ】一撃で大きく減らされた相手は、倒れた瞬間にバーを隠していたので「減る所」が一度も見えなかった（2026-11-16 試遊 4）。
        /// </summary>
        public void MarkBarDead()
        {
            if (_bar == null || !_bar.gameObject.activeSelf || _barDead) return;
            _barDead = true;
            _barDeadTimer = 0f;
            _lastHp = 0f;
            _hpFill.anchorMax = new Vector2(0f, _hpFill.anchorMax.y);
            _chipDelay = 0.05f;
        }

        void BuildBar()
        {
            // F1「古代石碑・紋章」基準の案 A（2026-12-09 ユーザー採用）：
            // 暗い石枠＋細い金石の縁＋四隅の金の角飾り＋深紅の HP 帯＋下段の金の体勢帯。
            var go = new GameObject("HealthBar", typeof(RectTransform));
            _bar = go.transform;
            _bar.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)_bar;
            rt.sizeDelta = new Vector2(176f, 26f);
            // 高さと幅は体の大きさに合わせる：隊長（拡大率 1.6）で幅約 1.76m・高さ _barHeight、等倍の雑魚なら 1/1.6 倍。
            rt.localScale = Vector3.one * (0.01f / 1.6f);
            rt.localPosition = Vector3.up * (_barHeight / 1.6f);
            _barFade = go.AddComponent<CanvasGroup>();

            // 外枠（金石の縁）＋内側の暗い石板
            MakeRect(rt, "Border", new Color(0.43f, 0.39f, 0.31f, 0.95f), 0f, 0f, 1f, 1f, 0f, 0f, 0f, 0f);
            var inner = MakeRect(rt, "StoneBg", new Color(0.08f, 0.075f, 0.067f, 0.96f), 0f, 0f, 1f, 1f, 2f, 2f, -2f, -2f);

            // 四隅の金の角飾り（F1 石碑の段落ち装飾）
            var gold = new Color(0.79f, 0.65f, 0.42f, 1f);
            MakeCorner(rt, "CornerTL", gold, 0f, 1f, 0f, 1f, 7f, 2f, 2f, 7f, -1f, 1f);
            MakeCorner(rt, "CornerTR", gold, 1f, 1f, 1f, 1f, 7f, 2f, 2f, 7f, 1f, 1f);
            MakeCorner(rt, "CornerBL", gold, 0f, 0f, 0f, 0f, 7f, 2f, 2f, 7f, -1f, -1f);
            MakeCorner(rt, "CornerBR", gold, 1f, 0f, 1f, 0f, 7f, 2f, 2f, 7f, 1f, -1f);

            // HP 溝（上段）
            var hpTrack = MakeRect(inner, "HpTrack", new Color(0.14f, 0.125f, 0.11f, 1f), 0f, 0.34f, 1f, 1f, 3f, 1f, -3f, -3f);
            _chipFill = MakeBar(hpTrack, "Chip", new Color(0.97f, 0.89f, 0.72f, 0.95f), 0f, 1f);
            _hpFill = MakeBar(hpTrack, "Hp", new Color(0.82f, 0.21f, 0.16f, 1f), 0f, 1f);
            // HP 帯の上縁に細いハイライトを重ねて立体感を出す
            MakeBar(_hpFill, "HpSheen", new Color(1f, 0.55f, 0.42f, 0.35f), 0.68f, 1f);

            // 体勢溝（下段。体勢なしの種類では溝ごと隠す）
            var poiseTrack = MakeRect(inner, "PoiseTrack", new Color(0.11f, 0.10f, 0.09f, 1f), 0f, 0f, 1f, 0.30f, 3f, 2f, -3f, 0f);
            _poiseTrack = poiseTrack.gameObject;
            _poiseFill = MakeBar(poiseTrack, "Poise", new Color(0.88f, 0.72f, 0.36f, 1f), 0f, 1f);
        }

        static RectTransform MakeRect(RectTransform parent, string name, Color color,
            float ax0, float ay0, float ax1, float ay1, float ox0, float oy0, float ox1, float oy1)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.color = color;
            img.raycastTarget = false;
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(ax0, ay0);
            rt.anchorMax = new Vector2(ax1, ay1);
            rt.offsetMin = new Vector2(ox0, oy0);
            rt.offsetMax = new Vector2(ox1, oy1);
            return rt;
        }

        static void MakeCorner(RectTransform parent, string name, Color color,
            float ax, float ay, float px, float py, float hLen, float thick, float vThick, float vLen, float sx, float sy)
        {
            // 水平の辺と垂直の辺で L 字の金飾りを作る
            var h = MakeRect(parent, name + "_H", color, ax, ay, ax, ay, 0f, 0f, 0f, 0f);
            h.pivot = new Vector2(px, py);
            h.sizeDelta = new Vector2(hLen, thick);
            h.anchoredPosition = new Vector2(sx, sy);

            var v = MakeRect(parent, name + "_V", color, ax, ay, ax, ay, 0f, 0f, 0f, 0f);
            v.pivot = new Vector2(px, py);
            v.sizeDelta = new Vector2(vThick, vLen);
            v.anchoredPosition = new Vector2(sx, sy);
        }

        static RectTransform MakeBar(RectTransform parent, string name, Color color, float yMin, float yMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.color = color;
            img.raycastTarget = false;
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, yMin);
            rt.anchorMax = new Vector2(1f, yMax);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0f, 0.5f);
            return rt;
        }

        void LateUpdate()
        {
            // 頭上のバーはカメラの方を向ける（ビルボード）。
            if (_bar == null || !_bar.gameObject.activeSelf) return;
            var cam = Camera.main;
            if (cam != null) _bar.rotation = Quaternion.LookRotation(_bar.position - cam.transform.position);

            // 減りの帯（チップ）：遅れて HP へ追いつく。実時間で進めるのでヒットストップ中も流れる。
            float dt = Time.unscaledDeltaTime;
            float target = _barDead ? 0f : Mathf.Max(0f, _lastHp);
            if (_chipFill != null && _chipHp > target)
            {
                if (_chipDelay > 0f) _chipDelay -= dt;
                else
                {
                    _chipHp = Mathf.Max(target, _chipHp - 1.8f * dt); // 全部で約 0.55 秒かけて流れる
                    _chipFill.anchorMax = new Vector2(_chipHp, _chipFill.anchorMax.y);
                }
            }
            else if (_chipFill != null && _chipHp < target) { _chipHp = target; _chipFill.anchorMax = new Vector2(_chipHp, _chipFill.anchorMax.y); }

            if (_barDead)
            {
                _barDeadTimer += dt;
                // 0 になった後 0.4 秒は残し（チップが 0 まで流れきる間）、そのあと 0.2 秒で薄くして消す。
                float over = _barDeadTimer - BarDeadHold;
                if (over > 0f) _barFade.alpha = Mathf.Clamp01(1f - over / BarDeadFade);
                if (over >= BarDeadFade) _bar.gameObject.SetActive(false);
            }
        }

        public void BindHittable(IHittable owner)
        {
            foreach (var h in _hurtboxes) h.Bind(owner);
        }

        Renderer[] _bodyRenderers;
        bool _veiled;

        /// <summary>
        /// 霧影兵：霧に溶ける（true）／実体化する（false）。溶けている間は体の描画を切り（名前に "Eye" を含む部品＝赤い目だけ残す）、
        /// 食らい判定とロックオンも切る（刃が霧をすり抜ける）。撃破・プールへ戻す時は必ず false に戻す。
        /// </summary>
        public void SetVeiled(bool veiled)
        {
            if (_bodyRenderers == null) _bodyRenderers = GetComponentsInChildren<Renderer>(true);
            if (_veiled == veiled) return;
            _veiled = veiled;
            foreach (var r in _bodyRenderers)
            {
                if (r == null || r is ParticleSystemRenderer) continue;
                if (r.transform == _bar) continue;
                r.enabled = !veiled || r.gameObject.name.Contains("Eye");
            }
            SetTargetable(!veiled);
        }

        public bool IsVeiled => _veiled;

        /// <summary>食らい判定とロックオンの有効/無効（撃破されたら切る）。</summary>
        public void SetTargetable(bool on)
        {
            foreach (var c in _hurtColliders) if (c != null) c.enabled = on;
            if (_lockOnTarget != null) _lockOnTarget.IsTargetable = on;
        }

        /// <summary>ロックオン優先ボーナスを設定する（精鋭を群れの中でも優先して狙えるようにする）。</summary>
        public void SetLockOnPriority(float priority)
        {
            if (_lockOnTarget != null) _lockOnTarget.LockOnPriority = priority;
        }

        int Hash(string name)
        {
            if (!_hashes.TryGetValue(name, out int h)) { h = Animator.StringToHash(name); _hashes[name] = h; }
            return h;
        }

        public void PlayAnimation(string state, float fade)
        {
            if (_animator == null || !_animator.isActiveAndEnabled) return;
            _animator.CrossFadeInFixedTime(Hash(state), fade, 0, 0f);
        }

        public float GetNormalizedTime(string state)
        {
            if (_animator == null || !_animator.isActiveAndEnabled || _animator.IsInTransition(0)) return -1f;
            var info = _animator.GetCurrentAnimatorStateInfo(0);
            return info.shortNameHash == Hash(state) ? info.normalizedTime : -1f;
        }

        /// <summary>target へ水平に最大 distance 進む（近づきすぎない：stopDistance 手前で止まる）。</summary>
        public void MoveTowards(Vector3 target, float distance, float stopDistance)
        {
            Vector3 to = target - transform.position;
            to.y = 0f;
            float d = to.magnitude;
            if (d <= stopDistance || d < 1e-4f) return;
            Vector3 step = BlockByWalls(to / d * Mathf.Min(distance, d - stopDistance));
            if (!WouldDrop(step)) transform.position += step;
        }

        /// <summary>
        /// そのまま動かす（押し出し・吹き飛び）。水平の分は壁で止める。airborne（吹き飛び中）でなければ段差・屋根の縁から落ちない。
        /// </summary>
        public void Displace(Vector3 delta, bool airborne = false)
        {
            Vector3 step = BlockByWalls(delta);
            if (airborne || !WouldDrop(step)) transform.position += step;
        }

        /// <summary>
        /// 直前の動き（Displace・MoveTowards）が壁にほぼ正面からぶつかって止まったか。吹き飛び・大きなのけぞりの途中なら
        /// 「壁に叩きつけられた」反応にする（2026-10-23、敵の反応を増やす）。かすっただけ（沿って滑った）は数えない。
        /// </summary>
        public bool BumpedWall { get; private set; }

        /// <summary>
        /// 縁から落ちるか（2026-10-21：建物の上に立てるようにしたので）。動いた先の足場が今より 1.6m 以上低いなら落ちる＝動かない
        /// （ソウル系の敵と同じく、屋根・基壇・階段の上の敵は縁で止まって待つ。吹き飛ばされた時だけ落ちる）。
        /// </summary>
        bool WouldDrop(Vector3 step)
        {
            if (step.x * step.x + step.z * step.z < 1e-8f) return false;
            Vector3 p = transform.position;
            float foot = p.y + _riseOffset;
            return GroundHeight(new Vector3(p.x + step.x, foot, p.z + step.z)) < foot - 1.6f;
        }

        // ---- 壁で止める（2026-10-21「雑魚は壁をすり抜けないようにしたい」）----
        // 雑魚は何十体も動くので CharacterController は付けず、スクリプトで水平に動かして高さは地形に合わせている。
        // そのままだと建物（第 4 章の大広間の壁・柱・基壇）をすり抜けたので、動く前に建物の当たり判定（Environment レイヤー）へ
        // カプセルを飛ばし、当たったら壁の手前まで進んで、残りを壁に沿う向きへ滑らせる（2 回まで＝角でも引っかかりにくい）。
        // 足元 0.35m より下は調べない＝地形のうねりや低い段は越える。上向きの面（階段の板・坂）は壁と見なさない
        // （雑魚は地形の高さに立つので、階段の下をくぐる形になるが、それで道が塞がるよりよい）。
        const float WallRadius = 0.35f, WallSkin = 0.05f;
        static int _wallMask = -1;

        Vector3 BlockByWalls(Vector3 delta)
        {
            if (_wallMask == -1) _wallMask = LayerMask.GetMask("Environment");
            Vector3 h = new Vector3(delta.x, 0f, delta.z);
            BumpedWall = false;
            // 動く量が 1mm 未満なら壁のカプセルキャストは撃たない（結果は同じで、クエリだけ減る）。
            if (_wallMask == 0 || h.sqrMagnitude < 1e-6f) return delta;
            Vector3 origin = transform.position;
            Vector3 moved = Vector3.zero;
            for (int k = 0; k < 2 && h.sqrMagnitude > 1e-8f; k++)
            {
                Vector3 p = origin + moved;
                Vector3 a = p + Vector3.up * (0.35f + WallRadius), b = p + Vector3.up * 1.5f;
                float len = h.magnitude;
                Vector3 dir = h / len;
                if (!Physics.CapsuleCast(a, b, WallRadius, dir, out var hit, len + WallSkin, _wallMask, QueryTriggerInteraction.Ignore)
                    || hit.normal.y > 0.6f)
                {
                    moved += h;
                    break;
                }
                // 壁の手前まで進み、残りから壁へ向かう成分を除いて滑らせる。
                float allowed = Mathf.Max(0f, hit.distance - WallSkin);
                moved += dir * allowed;
                Vector3 n = new Vector3(hit.normal.x, 0f, hit.normal.z);
                if (n.sqrMagnitude < 1e-6f) break;
                n.Normalize();
                if (k == 0 && Vector3.Dot(dir, -n) > 0.6f) BumpedWall = true; // ほぼ正面から壁に当たった
                Vector3 rest = dir * (len - allowed);
                h = rest - n * Vector3.Dot(rest, n);
            }
            return new Vector3(moved.x, delta.y, moved.z);
        }

        /// <summary>
        /// 水平の向き dir へ、壁（Environment）まであと何 m 空いているか（max まで調べる。壁が無ければ max）。
        /// 撃破で飛ぶ向きの先が壁際なら、回転して飛ばず崩れ落ちるかの判断に使う。上向きの面（階段・坂）は壁と見なさない。
        /// </summary>
        public float WallClearanceAlong(Vector3 dir, float max)
        {
            if (_wallMask == -1) _wallMask = LayerMask.GetMask("Environment");
            dir.y = 0f;
            if (_wallMask == 0 || dir.sqrMagnitude < 1e-6f) return max;
            dir.Normalize();
            Vector3 p = transform.position;
            Vector3 a = p + Vector3.up * (0.35f + WallRadius), b = p + Vector3.up * 1.5f;
            if (Physics.CapsuleCast(a, b, WallRadius, dir, out var hit, max, _wallMask, QueryTriggerInteraction.Ignore) && hit.normal.y <= 0.6f)
                return Mathf.Max(0f, hit.distance);
            return max;
        }

        MachineFloat[] _floatParts;

        /// <summary>浮かぶ部品（光輪・結晶）の回転と上下を止める／再開する。亡骸・燃え崩れの間は止める（回り続けると不自然）。</summary>
        public void SetFloatPartsActive(bool active)
        {
            if (_floatParts == null) _floatParts = GetComponentsInChildren<MachineFloat>(true);
            for (int k = 0; k < _floatParts.Length; k++) if (_floatParts[k] != null) _floatParts[k].enabled = active;
        }

        public void FaceTowards(Vector3 target, float maxDegrees)
        {
            Vector3 dir = target - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), maxDegrees);
        }

        /// <summary>
        /// 高さを地面に合わせる。空中（吹き飛び中）なら合わせず、地面より下に来たら「着地した」として true を返す。
        /// </summary>
        public bool SnapToGround(bool airborne)
        {
            Vector3 p = transform.position;
            float ground = GroundHeight(new Vector3(p.x, p.y + _riseOffset, p.z));
            if (airborne)
            {
                _riseOffset = 0f;
                _riseTarget = 0f;
                if (p.y > ground) return false;
                p.y = ground;
                transform.position = p;
                return true;
            }
            if (_riseOffset != _riseTarget) _riseOffset = Mathf.MoveTowards(_riseOffset, _riseTarget, _riseSpeed * Time.deltaTime);
            p.y = ground - _riseOffset;
            transform.position = p;
            return false;
        }

        public void SweepSword(bool active, List<BladeHitCandidate> results)
        {
            results.Clear();
            if (_sword != null) _sword.Sweep(active, _targetMask, transform, results);
        }

        /// <summary>
        /// 足場の高さ：地形と、建物（Environment レイヤー）の上向きの面の高い方。p.y は今の足の高さ。
        /// 【2026-10-21 に建物の床を足した】「敵が拠点の周辺しか出ないので退屈、建物の上とかにも置きたい（ソウル系）」。
        ///   以前は地形の高さだけだった（何十体でも軽いよう）＝屋根・基壇・階段に立てなかった。
        ///   足の 1.2m 上から下へ 1 本だけ光線（何十体でも軽い）：段差 1.2m までは登り、屋根の下（天井は 1.2m より上）は拾わない。
        /// </summary>
        float GroundHeight(Vector3 p)
        {
            // 【最適化】同じ雑魚が 1 フレームに何度も（WouldDrop・SnapToGround・押し出しのたびに）ほぼ同じ場所で引くので、
            // 直前の結果を 1 件だけ覚えて使い回す（同じフレーム・水平 0.05m 以内・足の高さ 0.05m 以内）。
            // 結果は数 cm の差でしか変わらないので挙動は同じ。
            int frame = Time.frameCount;
            if (_ghFrame == frame
                && Mathf.Abs(p.x - _ghX) < 0.05f && Mathf.Abs(p.z - _ghZ) < 0.05f && Mathf.Abs(p.y - _ghY) < 0.05f)
                return _ghResult;

            // Terrain.activeTerrain は毎回引くと重いので、フレームに 1 回だけ全雑魚で共有して引く。
            if (_terrainFrame != frame) { _terrainCache = Terrain.activeTerrain; _terrainFrame = frame; }
            var t = _terrainCache;
            float terrain = t != null ? t.SampleHeight(p) + t.GetPosition().y : p.y;
            if (_wallMask == -1) _wallMask = LayerMask.GetMask("Environment");
            float result = terrain;
            if (_wallMask != 0
                && Physics.Raycast(new Vector3(p.x, p.y + 1.2f, p.z), Vector3.down, out var hit, 30f, _wallMask, QueryTriggerInteraction.Ignore)
                && hit.normal.y > 0.5f && hit.point.y > terrain)
                result = hit.point.y;

            _ghFrame = frame; _ghX = p.x; _ghY = p.y; _ghZ = p.z; _ghResult = result;
            return result;
        }

        // 地面の高さのキャッシュ（1 体ごと 1 件）と、全雑魚で共有する Terrain 参照（フレームに 1 回更新）。
        int _ghFrame = -1;
        float _ghX, _ghY, _ghZ, _ghResult;
        static Terrain _terrainCache;
        static int _terrainFrame = -1;
    }
}

using TinkerTinker.Combat;
using TinkerTinker.CombatVfx;
using TinkerTinker.PlayerController;
using UnityEngine;

namespace TinkerTinker.Perks
{
    /// <summary>系統ごとの見た目の設計（色と、極みの粒の出し方）。純粋なデータ＝見た目の調整はここだけ。</summary>
    public readonly struct AuraStyle
    {
        public readonly Color Tint;          // 共鳴・極みの代表色（剣閃・火花・残像・剣の光・粒の色味）
        public readonly Color ParticleA;     // 粒の色（寿命の前半）
        public readonly Color ParticleB;     // 粒の色（寿命の後半・混ぜる色）
        public readonly bool Additive;       // 加算（光）か通常の半透明（煙）か
        public readonly Vector2 Size;        // 粒の大きさ（最小・最大）
        public readonly Vector2 Life;        // 粒の寿命（秒）
        public readonly float Rate;          // 毎秒の粒の数（極みの時。粒の上限は MaxParticles）
        public readonly float RateOverDistance; // 動いた距離 1m あたりの粒（光の筋）
        public readonly float StartSpeed;    // 出た時の速さ
        public readonly float Gravity;       // 重力の倍率（負＝浮く）
        public readonly float Noise;         // ゆらぎの強さ
        public readonly bool Stretch;        // 進行方向へ細長くする（羽・筋）
        public readonly float Grow;          // 寿命の終わりの大きさの倍率（煙は膨らむ）

        public AuraStyle(Color tint, Color a, Color b, bool additive, Vector2 size, Vector2 life, float rate, float rateOverDistance,
                         float startSpeed, float gravity, float noise, bool stretch, float grow)
        {
            Tint = tint; ParticleA = a; ParticleB = b; Additive = additive; Size = size; Life = life; Rate = rate;
            RateOverDistance = rateOverDistance; StartSpeed = startSpeed; Gravity = gravity; Noise = noise; Stretch = stretch; Grow = grow;
        }

        /// <summary>粒の数の上限（安い見た目を保つ。5 系統共通）。</summary>
        public const int MaxParticles = 48;

        public static AuraStyle For(PerkFamily family)
        {
            switch (family)
            {
                // 天空：空色と白の羽のような光の粒。ゆっくり舞い上がる。
                case PerkFamily.Sky:
                    return new AuraStyle(new Color(0.45f, 0.78f, 1f), new Color(1f, 1f, 1f), new Color(0.5f, 0.82f, 1f), true,
                                         new Vector2(0.05f, 0.1f), new Vector2(1.2f, 2.0f), 14f, 0f, 0.35f, -0.06f, 0.6f, true, 0.5f);
                // 残光：シアンの光の筋。動いた分だけ後ろへ筋が残る。
                case PerkFamily.Afterglow:
                    return new AuraStyle(new Color(0.31f, 0.89f, 0.933f), new Color(0.7f, 1f, 1f), new Color(0.2f, 0.8f, 1f), true,
                                         new Vector2(0.035f, 0.06f), new Vector2(0.35f, 0.6f), 3f, 22f, 0f, 0f, 0.1f, true, 0.2f);
                // 氷：白に近い水色の雪のような粒がゆっくり落ちる。
                case PerkFamily.Frost:
                    return new AuraStyle(new Color(0.78f, 0.92f, 1f), new Color(1f, 1f, 1f), new Color(0.7f, 0.88f, 1f), true,
                                         new Vector2(0.04f, 0.08f), new Vector2(2.0f, 3.5f), 12f, 0f, 0.05f, 0.03f, 0.55f, false, 0.8f);
                // 灯の精：金色の熾火が立ちのぼる。
                case PerkFamily.Wisp:
                    return new AuraStyle(new Color(1f, 0.78f, 0.28f), new Color(1f, 0.9f, 0.5f), new Color(1f, 0.5f, 0.12f), true,
                                         new Vector2(0.04f, 0.085f), new Vector2(1.0f, 1.8f), 16f, 0f, 0.6f, -0.1f, 0.4f, false, 0.4f);
                // 狂戦士：赤黒い煙が体から立ちのぼる（光でなく煙＝通常の半透明）。
                case PerkFamily.Berserk:
                    return new AuraStyle(new Color(0.92f, 0.22f, 0.18f), new Color(0.55f, 0.04f, 0.04f), new Color(0.2f, 0.01f, 0.02f), false,
                                         new Vector2(0.35f, 0.6f), new Vector2(0.9f, 1.4f), 10f, 0f, 0.5f, -0.05f, 0.3f, false, 1.6f);
                // 雷：紫と白の細い火花がパチパチと体の周りを走る（短命・細長い・ゆらぎ大）。
                case PerkFamily.Thunder:
                    return new AuraStyle(new Color(0.72f, 0.52f, 1f), new Color(1f, 0.95f, 1f), new Color(0.6f, 0.35f, 1f), true,
                                         new Vector2(0.03f, 0.06f), new Vector2(0.1f, 0.25f), 38f, 0f, 1.2f, 0f, 1.8f, true, 0.3f);
                // 炎：明るい橙の火の粉が速く舞い上がる（熱でゆらぐ）。灯の精の金・狂戦士の赤黒い煙とは、橙の色味と「速い上昇＋短命」で見分ける。
                case PerkFamily.Fire:
                    return new AuraStyle(new Color(1f, 0.5f, 0.08f), new Color(1f, 0.62f, 0.12f), new Color(1f, 0.22f, 0.02f), true,
                                         new Vector2(0.04f, 0.09f), new Vector2(0.5f, 0.95f), 34f, 0f, 1.3f, -0.45f, 0.9f, true, 0.2f);
                // 祓い：灰白（#D8CFC0）の灰の粒がゆっくり舞い上がる。印の赤（#D44856）と対の色（赤い澱を灰へ還す）。
                // 12-12：蒼白から変更（蒼白は不滅の火の元の色。祓う＝終わらせる。WorldBible 1・5 節）。
                case PerkFamily.Purify:
                    return new AuraStyle(new Color32(0xD8, 0xCF, 0xC0, 0xFF), new Color(1f, 0.96f, 0.9f), new Color(0.78f, 0.7f, 0.6f), true,
                                         new Vector2(0.04f, 0.085f), new Vector2(1.3f, 2.2f), 15f, 0f, 0.45f, -0.08f, 0.5f, false, 0.5f);
                // 鋼：鈍い銀（#7B8896）の火花が体から落ち、ときどき小さな琥珀の火花が混ざる（短命・細長い・落ちる）。
                case PerkFamily.Steel:
                    return new AuraStyle(new Color32(0x7B, 0x88, 0x96, 0xFF), new Color(0.78f, 0.84f, 0.92f), new Color(1f, 0.62f, 0.2f), true,
                                         new Vector2(0.03f, 0.06f), new Vector2(0.5f, 0.95f), 22f, 0f, 0.9f, 0.35f, 0.7f, true, 0.3f);
                default:
                    return new AuraStyle(Color.white, Color.white, Color.white, true, new Vector2(0.05f, 0.1f), new Vector2(1f, 1.5f), 0f, 0f, 0f, 0f, 0f, false, 1f);
            }
        }
    }

    /// <summary>
    /// ビルド（系統）の「共鳴」「極み」を見た目にする部品（BuildVisualsPresenter が実行時に作って駆動する。シーンには置かない）。
    ///
    /// 【段階】
    ///  ・共鳴（2 枚）：剣閃（芯・外側の光）・打撃の閃光と火花・回避の残像・特殊ゲージの剣の光を系統色へ寄せる（CombatVfxConfig.SetBuildTint / SpecialBladeGlow.Tint）。
    ///    天空は加えて、ジャンプの踏み切りで足元に風の輪が広がる。
    ///  ・極み（4 枚）：体の周りに系統ごとの光の粒（羽・光の筋・雪・熾火・赤い煙）と、足元のやわらかい光。氷は吐く息の白いもやも出る。
    /// 【切り替え】どれも約 0.5 秒かけてなめらかに混ぜる（実時間＝ヒットストップ中も止まらない）。系統が変わる時は今の見た目を一度消してから新しい系統へ。
    /// 段階に届いた瞬間は、短い閃光と輪（フラッシュ）で知らせる。
    /// 【安さ】粒は 1 系統 48 個まで。粒・光は極みの間だけ出す（共鳴だけの間は色を書き換えるだけで、粒は出ない）。
    /// 【極みの決め技】天空＝着地の小さな竜巻は実装済み（<see cref="PlayTornado"/>。当たりは PlayerPresenter、状態は PerkModel.Tornado）。
    ///   残り（残光＝すり抜けの時間停止、氷＝砕氷の連鎖、灯の精＝精の倍化、狂戦士＝HP 25% 以下のスロー）は Docs/Perks.md §2。
    ///   ビルドを 1 つずつ作る時に、PerkModel.Build の Tier==Mastery を見て足す（ここは見た目だけ）。
    /// </summary>
    public sealed partial class BuildVisuals : MonoBehaviour
    {
        const float BlendSeconds = 0.5f;

        CombatVfxConfig _vfx;
        SpecialBladeGlow _glow;
        Transform _body;
        Transform _head;
        Color _glowDefault = new Color(1f, 0.82f, 0.45f, 1f);

        // 見た目の目標と、いま表示している状態。
        PerkFamily _shownFamily = PerkFamily.Common;   // いま見た目に反映している系統（Common＝無し）
        PerkFamily _targetFamily = PerkFamily.Common;
        ResonanceTier _targetTier;
        float _resonance;   // 共鳴の度合い 0..1（色の寄せ）
        float _aura;        // 極みの度合い 0..1（粒・足元の光）
        float _lastResonanceApplied = -1f;
        float _lastAuraApplied = -1f;

        ParticleSystem _motes;     // 体の周りの粒
        ParticleSystem _foot;      // 足元の光
        ParticleSystem _ring;      // 風の輪（天空・ジャンプ）／段階に届いた時の輪
        ParticleSystem _breath;    // 氷の吐く息
        ParticleSystem _eyes;      // 狂戦士の極み：赤く光る目（毎フレーム 2 粒を短命で出して光点に見せる）
        ParticleSystem _shards;    // 氷の破片（砕け・凍結）
        Material _addMat, _alphaMat;
        float _breathTimer;

        // 天空の竜巻（着地のたび。0.6 秒に 1 つまでなので同時に 2 つ出るのが最大＝3 つ回して使う）。
        const int TornadoSlots = 3;
        ParticleSystem[] _tornadoSystems;
        float[] _tornadoEnd;      // 各枠が粒を出し終える時刻（Time.time）
        int _tornadoNext;

        public PerkFamily ShownFamily => _shownFamily;
        public float Resonance => _resonance;
        public float Aura => _aura;
        /// <summary>体の周りの粒（確認用）。</summary>
        public ParticleSystem Motes => _motes;

        public void Initialize(CombatVfxConfig vfx, SpecialBladeGlow glow, Transform body, Transform head)
        {
            _vfx = vfx; _glow = glow; _body = body; _head = head;
            if (_glow != null) _glowDefault = _glow.Tint;
            transform.SetParent(body, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;

            _addMat = Resources.Load<Material>("BuildAura/BuildAuraAdd");
            _alphaMat = Resources.Load<Material>("BuildAura/BuildAuraAlpha");
            if (_alphaMat == null) _alphaMat = _addMat;
            _flameMat = Resources.Load<Material>("BuildAura/FlameSheet"); // 炎のコマ送り。無い・絵が欠けていれば炎の舌は出さず火の粉だけ
            BuildSystems();

            // 雷の稲妻（紫の Tinker/Lightning）。材質が無ければ稲妻は出さない（他の見た目は動く）。
            var thunderMat = Resources.Load<Material>("BuildAura/ThunderBolt");
            if (thunderMat != null)
            {
                _thunderBolts = new GameObject("ThunderBolts").AddComponent<ThunderBolts>();
                _thunderBolts.transform.SetParent(transform, false);
                _thunderBolts.Initialize(thunderMat);
            }
        }

        // ---------------------------------------------------------------- 外から

        /// <summary>今のビルド状態を反映する。animate=false は章の始まり・つづきから（フラッシュなしで即その見た目に）。</summary>
        public void SetBuild(BuildState state, bool animate)
        {
            var family = state != null && state.HasDominant ? state.Dominant : PerkFamily.Common;
            var tier = state != null && state.HasDominant ? state.Tier : ResonanceTier.None;
            bool tierUp = animate && family == _targetFamily && tier > _targetTier;
            bool newBuild = animate && family != _targetFamily && tier != ResonanceTier.None;
            _targetFamily = family;
            _targetTier = tier;
            if (!animate)
            {
                _shownFamily = tier == ResonanceTier.None ? PerkFamily.Common : family;
                _resonance = tier >= ResonanceTier.Resonance ? 1f : 0f;
                _aura = tier >= ResonanceTier.Mastery ? 1f : 0f;
                ApplyStyle();
            }
            if (tierUp || newBuild) TierFlash(family, tier);
        }

        /// <summary>ジャンプの踏み切り（天空の共鳴：足元に風の輪）。</summary>
        public void OnJump()
        {
            if (_shownFamily != PerkFamily.Sky || _resonance < 0.5f || _ring == null) return;
            var style = AuraStyle.For(PerkFamily.Sky);
            var skyHdr = new Color(1.0f, 2.2f, 2.6f, 1f);
            var main = _ring.main;
            main.startColor = new Color(style.ParticleA.r, style.ParticleA.g, style.ParticleA.b, 0.95f);
            _ring.transform.position = _body.position + Vector3.up * 0.1f;
            _ring.Emit(44);
            _vfx?.HitFlash?.PlayRing(_body.position + Vector3.up * 0.15f, skyHdr, 5.2f, 0.30f);
            _vfx?.SkillFx?.PlaySmallPillar(_body.position, 1.5f, 4.8f, 0.30f, skyHdr);
        }

        /// <summary>
        /// 天空の極み：着地点に小さな竜巻（水色の風の渦が約 1.2 秒）。足元の輪・短い光＝着地の合図、渦の粒＝上へ巻き上がりながら広がる。
        /// 当たり（雑魚を浮かせる）は PlayerPresenter が同じ 半径・秒数（PerkEffects）で行う＝見た目の大きさは当たりの範囲と一致する。
        /// </summary>
        public void PlayTornado(Vector3 position, float radius, float seconds)
        {
            if (_tornadoSystems == null) return;
            var style = AuraStyle.For(PerkFamily.Sky);
            int i = _tornadoNext; _tornadoNext = (_tornadoNext + 1) % TornadoSlots;
            var ps = _tornadoSystems[i];
            ps.Clear();
            ps.transform.position = position + Vector3.up * 0.05f;
            // 渦は広がりながら上る：半径 radius の円の縁まで、寿命の間に外へ（放射の速さ＝半径÷寿命）。
            var main = ps.main;
            float life = 0.9f;
            main.startLifetime = life;
            var shape = ps.shape; shape.radius = radius * 0.18f;
            var vel = ps.velocityOverLifetime;
            vel.radial = new ParticleSystem.MinMaxCurve(radius * 0.85f / life);
            vel.y = new ParticleSystem.MinMaxCurve(2.6f);
            _tornadoEnd[i] = Time.time + seconds;
            var em = ps.emission; em.enabled = true;
            ps.Play();
            var skyHdr = new Color(1.0f, 2.3f, 2.8f, 1f);
            _vfx?.HitFlash?.PlayRing(position + Vector3.up * 0.2f, skyHdr, radius * 1.5f, 0.42f);
            _vfx?.SkillFx?.PlaySmallPillar(position, radius * 0.45f, 8.5f, Mathf.Min(0.8f, seconds), skyHdr);
            // 着地の合図：足元の輪（風の輪と同じ粒）と短い光。
            if (_ring != null)
            {
                var m = _ring.main;
                m.startColor = new Color(style.ParticleA.r, style.ParticleA.g, style.ParticleA.b, 0.9f);
                _ring.transform.position = position + Vector3.up * 0.1f;
                _ring.Emit(36);
            }
            if (_vfx != null && _vfx.HitFlash != null) _vfx.HitFlash.FlashLight(position + Vector3.up * 0.8f, style.Tint, 5f, 0.4f);
        }

        // ---------------------------------------------------------------- 毎フレーム

        void Update()
        {
            if (_body == null) return;
            TickGroundFires(); // 炎の壁・火柱が続く間、炎の舌を出し続ける
            TickPurifySteel(Time.unscaledDeltaTime); // 鋼の不動の構えのオーラ
            if (_tornadoSystems != null)
            {
                // 竜巻の粒の出し終わり（出し終えた粒は寿命で消える）。
                for (int t = 0; t < _tornadoSystems.Length; t++)
                {
                    var em = _tornadoSystems[t].emission;
                    if (em.enabled && Time.time >= _tornadoEnd[t]) em.enabled = false;
                }
            }
            float dt = Time.unscaledDeltaTime;
            float step = dt / BlendSeconds;

            // 見た目の系統の切り替え：目標が今と違う間は、今の見た目を 0 へ落としてから新しい系統へ。
            bool wantResonance = _targetTier >= ResonanceTier.Resonance;
            bool wantAura = _targetTier >= ResonanceTier.Mastery;
            bool sameFamily = _targetFamily == _shownFamily;
            if (!sameFamily && _resonance <= 0.001f && _aura <= 0.001f)
            {
                _shownFamily = wantResonance ? _targetFamily : PerkFamily.Common;
                ApplyStyle();
                sameFamily = true;
            }
            float resTarget = sameFamily && wantResonance ? 1f : 0f;
            float auraTarget = sameFamily && wantAura ? 1f : 0f;
            _resonance = Mathf.MoveTowards(_resonance, resTarget, step);
            _aura = Mathf.MoveTowards(_aura, auraTarget, step);

            if (!Mathf.Approximately(_resonance, _lastResonanceApplied)) { ApplyResonance(); _lastResonanceApplied = _resonance; }
            if (!Mathf.Approximately(_aura, _lastAuraApplied)) { ApplyAura(); _lastAuraApplied = _aura; }

            // 狂戦士の極み：目が赤く光る。粒は寿命 0.06 秒の光点を毎フレーム左右に 1 つずつ（頭の動きに完全に追従し、尾を引かない）。
            if (_shownFamily == PerkFamily.Berserk && _aura > 0.3f && _eyes != null && _head != null)
            {
                float k = Mathf.Clamp01(_aura);
                Vector3 fwd = _body.forward, right = _body.right;
                Vector3 eyeMid = _head.position + Vector3.up * 0.045f + fwd * 0.09f;
                for (int side = -1; side <= 1; side += 2)
                {
                    var ep = new ParticleSystem.EmitParams { position = eyeMid + right * (0.038f * side), velocity = Vector3.zero, startLifetime = 0.06f, startSize = 0.045f * k + 0.01f,
                                                              startColor = new Color(2.4f, 0.12f, 0.08f, 1f) };
                    _eyes.Emit(ep, 1);
                }
            }

            // 氷の吐く息：極みの間、数秒おきに頭の前へ白いもやをふっと出す。
            if (_shownFamily == PerkFamily.Frost && _aura > 0.5f && _breath != null && _head != null)
            {
                _breathTimer -= Time.deltaTime;
                if (_breathTimer <= 0f)
                {
                    _breathTimer = Random.Range(2.4f, 3.6f);
                    Vector3 mouth = _head.position + _body.forward * 0.16f - Vector3.up * 0.04f;
                    var ep = new ParticleSystem.EmitParams { position = mouth, velocity = _body.forward * 0.6f + Vector3.up * 0.15f };
                    _breath.Emit(ep, 4);
                }
            }
        }

        // ---------------------------------------------------------------- 反映

        /// <summary>見た目の系統が変わった：粒の style を組み直す。</summary>
        void ApplyStyle()
        {
            _lastResonanceApplied = _lastAuraApplied = -1f;
            if (_motes == null) return;
            if (_shownFamily == PerkFamily.Common)
            {
                var e = _motes.emission; e.enabled = false;
                var fe = _foot.emission; fe.enabled = false;
                return;
            }
            var s = AuraStyle.For(_shownFamily);
            var main = _motes.main;
            main.startSize = new ParticleSystem.MinMaxCurve(s.Size.x, s.Size.y);
            main.startLifetime = new ParticleSystem.MinMaxCurve(s.Life.x, s.Life.y);
            main.startSpeed = s.StartSpeed;
            main.gravityModifier = s.Gravity;
            var col = _motes.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(s.ParticleA, 0f), new GradientColorKey(s.ParticleB, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sol = _motes.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, s.Grow)));
            var noise = _motes.noise;
            noise.enabled = s.Noise > 0f;
            noise.strength = s.Noise;
            noise.frequency = 0.8f;
            var inh = _motes.inheritVelocity;
            inh.enabled = s.RateOverDistance > 0f;
            inh.mode = ParticleSystemInheritVelocityMode.Initial;
            inh.curve = -0.6f; // 動いた向きと逆へ＝後ろへ流れる筋
            var rend = _motes.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = s.Additive ? _addMat : _alphaMat;
            rend.renderMode = s.Stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            rend.lengthScale = s.RateOverDistance > 0f ? 4f : 2.2f;
            rend.velocityScale = s.RateOverDistance > 0f ? 0.12f : 0.15f;

            // 足元の光・輪・息の色。
            var fm = _foot.main;
            fm.startColor = new Color(s.Tint.r, s.Tint.g, s.Tint.b, 0.3f);
            var rm = _ring.main;
            rm.startColor = new Color(s.ParticleA.r, s.ParticleA.g, s.ParticleA.b, 0.8f);
        }

        /// <summary>共鳴：剣閃・火花・残像・剣の光の色を系統色へ。</summary>
        void ApplyResonance()
        {
            if (_vfx == null) return;
            if (_shownFamily == PerkFamily.Common || _resonance <= 0.001f)
            {
                _vfx.SetBuildTint(Color.white, 0f);
                if (_glow != null) { _glow.Tint = _glowDefault; _glow.SetMotif(default, null, 0f); }
                return;
            }
            var tint = AuraStyle.For(_shownFamily).Tint;
            _vfx.SetBuildTint(tint, _resonance * 0.9f);
            if (_glow != null)
            {
                _glow.Tint = Color.Lerp(_glowDefault, tint, _resonance);
                // 溜まりの光の系統の飾り（刃の縁の粒）。粒の形は体の周りの粒（AuraStyle）と同じ＝系統が一目で分かる。
                var style = AuraStyle.For(_shownFamily);
                _glow.SetMotif(style, style.Additive ? _addMat : _alphaMat, _resonance);
            }
        }

        /// <summary>極み：粒と足元の光の量。</summary>
        void ApplyAura()
        {
            if (_motes == null) return;
            bool on = _aura > 0.01f && _shownFamily != PerkFamily.Common;
            var s = AuraStyle.For(_shownFamily);
            var e = _motes.emission;
            e.enabled = on;
            e.rateOverTime = s.Rate * _aura;
            e.rateOverDistance = s.RateOverDistance * _aura;
            var fe = _foot.emission;
            fe.enabled = on;
            fe.rateOverTime = on ? 1.2f : 0f;
            var fm = _foot.main;
            var c = fm.startColor.color;
            fm.startColor = new Color(c.r, c.g, c.b, 0.3f * _aura);
        }

        /// <summary>段階に届いた瞬間：足元から広がる輪と、体の前の短い閃光。</summary>
        void TierFlash(PerkFamily family, ResonanceTier tier)
        {
            if (_body == null || family == PerkFamily.Common || tier == ResonanceTier.None) return;
            var s = AuraStyle.For(family);
            bool mastery = tier >= ResonanceTier.Mastery;
            Vector3 chest = _body.position + Vector3.up * 1.1f;
            var flare = new Color(s.Tint.r * 2.2f, s.Tint.g * 2.2f, s.Tint.b * 2.2f, 1f);
            if (_vfx != null && _vfx.HitFlash != null)
            {
                _vfx.HitFlash.PlayFlare(chest, flare, mastery ? 4.2f : 2.6f, mastery ? 0.55f : 0.4f);
                _vfx.HitFlash.FlashLight(chest, s.Tint, mastery ? 8f : 5f, mastery ? 0.5f : 0.35f);
            }
            if (_ring != null)
            {
                var m = _ring.main;
                m.startColor = new Color(s.ParticleA.r, s.ParticleA.g, s.ParticleA.b, 0.9f);
                _ring.transform.position = _body.position + Vector3.up * 0.1f;
                _ring.Emit(mastery ? 40 : 24);
            }
        }


        // ---------------------------------------------------------------- 残光の合図（BuildVisualsPresenter が AfterglowCue から呼ぶ）

        ParticleSystem _accel;     // 加速中の光の筋

        /// <summary>残光「加速」の間だけ、動くと光の筋が出る（控えめ）。</summary>
        public void SetAccelerated(bool on)
        {
            if (_accel == null) return;
            var e = _accel.emission;
            e.enabled = on;
        }

        /// <summary>残像の刃が斬った所：半径 4.5m の円弧斬りに見合う大型シアン衝撃輪と閃光。</summary>
        public void PlayBladeSlash(Vector3 position)
        {
            var cyan = new Color(0.65f, 2.4f, 2.8f, 1f);
            if (_vfx != null && _vfx.HitFlash != null)
            {
                _vfx.HitFlash.PlayFlare(position + Vector3.up * 0.7f, cyan, 3.2f, 0.32f);
                _vfx.HitFlash.PlayRing(position + Vector3.up * 0.25f, cyan, 6.2f, 0.34f);
            }
            EmitRing(position, 28);
        }

        /// <summary>時間停止の連斬：始まり（特大シアン輪＆光柱）／斬った所（鋭い光柱＆リング）／終わり（元の位置に輪）。</summary>
        public void PlayTimeStop(AfterglowCueKind kind, Vector3 position)
        {
            if (_vfx == null) return;
            var cyan = new Color(0.55f, 2.2f, 2.8f, 1f);
            switch (kind)
            {
                case AfterglowCueKind.TimeStopBegin:
                    if (_vfx.HitFlash != null)
                    {
                        _vfx.HitFlash.PlayFlare(position + Vector3.up * 1.1f, cyan, 5.2f, 0.5f);
                        _vfx.HitFlash.PlayRing(position + Vector3.up * 0.25f, cyan, 8.5f, 0.45f);
                        _vfx.HitFlash.FlashLight(position + Vector3.up * 1.1f, new Color(0.31f, 0.89f, 0.93f), 10f, 0.5f);
                    }
                    _vfx.SkillFx?.PlaySmallPillar(position, 2.2f, 9.0f, 0.45f, cyan);
                    EmitRing(position, 48);
                    break;
                case AfterglowCueKind.TimeStopCut:
                    if (_vfx.HitFlash != null)
                    {
                        _vfx.HitFlash.PlayFlare(position + Vector3.up * 0.5f, cyan, 3.8f, 0.35f);
                        _vfx.HitFlash.PlayRing(position + Vector3.up * 0.2f, cyan, 4.8f, 0.30f);
                    }
                    _vfx.SkillFx?.PlaySmallPillar(position, 1.3f, 6.5f, 0.30f, cyan);
                    EmitRing(position, 24);
                    break;
                default:
                    _vfx.HitFlash?.PlayRing(position + Vector3.up * 0.2f, cyan, 5.0f, 0.32f);
                    EmitRing(position, 32);
                    break;
            }
        }

        // ---------------------------------------------------------------- 氷の合図（BuildVisualsPresenter が FrostCue から呼ぶ）

        float _nextFrostFlare;

        /// <summary>
        /// 氷の見た目：凍った瞬間（小さな氷片と白い光）／砕けた（四方へ飛ぶ氷片・青白い閃光・輪）／冷気の広がり（足元の輪）。
        /// 【数の抑え】極みの連鎖で 12 回／0.5 秒の砕けが続いても重くならないよう、閃光（光の板＋点光源）は 0.03 秒に 1 回まで・氷片は 1 回 14 個以下
        /// （粒の総数は 240 まで）。
        /// </summary>
        public void PlayFrost(FrostCue cue)
        {
            var ice = new Color(0.65f, 1.75f, 2.6f, 1f);
            bool flare = Time.unscaledTime >= _nextFrostFlare;
            switch (cue.Kind)
            {
                case FrostCueKind.Freeze:
                    EmitShards(cue.Position + Vector3.up * 0.9f, 10, 3.2f);
                    if (flare && _vfx != null && _vfx.HitFlash != null)
                    {
                        _nextFrostFlare = Time.unscaledTime + 0.03f;
                        _vfx.HitFlash.PlayFlare(cue.Position + Vector3.up * 1.0f, ice, 2.2f, 0.28f);
                        _vfx.HitFlash.PlayRing(cue.Position + Vector3.up * 0.2f, ice, 3.2f, 0.28f);
                    }
                    break;
                case FrostCueKind.Shatter:
                    // 砕氷・ボス氷爆：リング直径を当たり半径×2.0 に厳密一致させ、見た目と攻撃範囲を完全に揃える。
                    EmitShards(cue.Position + Vector3.up * 0.8f, 32, Mathf.Max(4.5f, cue.Radius * 1.85f));
                    EmitRing(cue.Position, 40);
                    if (flare && _vfx != null && _vfx.HitFlash != null)
                    {
                        _nextFrostFlare = Time.unscaledTime + 0.03f;
                        _vfx.HitFlash.PlayFlare(cue.Position + Vector3.up * 1.0f, ice, Mathf.Clamp(cue.Radius * 0.7f, 3.2f, 6.0f), 0.35f);
                        _vfx.HitFlash.PlayRing(cue.Position + Vector3.up * 0.25f, ice, Mathf.Max(3.0f, cue.Radius * 2.0f), 0.38f);
                        _vfx.HitFlash.FlashLight(cue.Position + Vector3.up * 1.2f, new Color(0.6f, 0.9f, 1f), 9f, 0.3f);
                    }
                    _vfx?.SkillFx?.PlaySmallPillar(cue.Position, Mathf.Clamp(cue.Radius * 0.45f, 1.8f, 3.8f), 6.5f, 0.42f, ice);
                    break;
                default: // 霜踏み・フロストブルーム砕き：リング直径を当たり半径×2.0 に厳密一致させる。
                    EmitRing(cue.Position, 48);
                    EmitShards(cue.Position + Vector3.up * 0.3f, 24, Mathf.Max(4.0f, cue.Radius * 1.75f));
                    if (_vfx != null && _vfx.HitFlash != null)
                    {
                        _vfx.HitFlash.PlayRing(cue.Position + Vector3.up * 0.2f, ice, Mathf.Max(3.0f, cue.Radius * 2.0f), 0.38f);
                        _vfx.HitFlash.PlayFlare(cue.Position + Vector3.up * 0.8f, ice, Mathf.Clamp(cue.Radius * 0.6f, 2.8f, 5.2f), 0.28f);
                    }
                    _vfx?.SkillFx?.PlaySmallPillar(cue.Position, Mathf.Clamp(cue.Radius * 0.35f, 1.5f, 3.2f), 5.2f, 0.35f, ice);
                    break;
            }
        }

        /// <summary>氷片を count 個、position から外向き・やや上へ飛ばす（speed は水平の勢い）。</summary>
        void EmitShards(Vector3 position, int count, float speed)
        {
            if (_shards == null) return;
            var p = new ParticleSystem.EmitParams { position = position };
            for (int i = 0; i < count; i++)
            {
                var dir = Random.insideUnitSphere; dir.y = Mathf.Abs(dir.y) * 0.8f + 0.25f;
                p.velocity = dir.normalized * speed * Random.Range(0.5f, 1f);
                _shards.Emit(p, 1);
            }
        }

        // ---------------------------------------------------------------- 雷（ThunderCue を見た目にする）

        ThunderBolts _thunderBolts;     // 稲妻の線（紫の Tinker/Lightning）
        static readonly Color ThunderBoltColor = new Color(1.5f, 1.0f, 2.2f, 1f);   // 稲妻の色（材質の紫に掛かる。白に寄せて芯を明るく）
        static readonly Color ThunderFlareColor = new Color(0.85f, 0.65f, 2.6f, 1f); // 閃光（紫がかった白）
        float _nextThunderFlare;

        /// <summary>
        /// 雷ビルドの合図を見た目にする。
        ///  帯電＝敵の体に短い紫の稲妻と小さな閃光（帯電が増えるほど明るく） / 落雷＝空から敵の足元へ太い稲妻 2 本＋閃光＋点光源 /
        ///  連鎖＝2 点をつなぐ稲妻 / 極み＝プレイヤーの周りの輪に稲妻を何本も落とし、輪を広げる / 雷突き＝足元の輪と閃光。
        /// 稲妻は ThunderBolts（実時間・パチパチ点滅）。閃光・点光源は 0.03 秒に 1 回まで（落雷の雨・連鎖で画面が白く飛ばない）。
        /// </summary>
        public void PlayThunder(ThunderCue cue)
        {
            if (_thunderBolts == null) return;
            bool flare = Time.unscaledTime >= _nextThunderFlare && _vfx != null && _vfx.HitFlash != null;
            switch (cue.Kind)
            {
                case ThunderCueKind.Charge:
                {
                    // 帯電：敵の胸の周りで短い稲妻が 2 本パチッと走る（帯電が増えると太く明るい）。
                    float k = Mathf.Clamp01(cue.Radius);
                    for (int i = 0; i < 2; i++)
                    {
                        Vector3 a = cue.Position + Random.onUnitSphere * 0.25f;
                        Vector3 b = a + Random.onUnitSphere * Mathf.Lerp(0.45f, 0.9f, k);
                        _thunderBolts.Strike(a, b, 0.12f, Mathf.Lerp(0.03f, 0.07f, k), 0.1f, ThunderBoltColor * Mathf.Lerp(0.8f, 1.4f, k));
                    }
                    if (flare) { _nextThunderFlare = Time.unscaledTime + 0.03f; _vfx.HitFlash.PlayFlare(cue.Position, ThunderFlareColor, Mathf.Lerp(0.5f, 1.1f, k), 0.1f); }
                    break;
                }
                case ThunderCueKind.Strike:
                {
                    Vector3 ground = ThunderGround(cue.Position);
                    Vector3 top = ground + Vector3.up * 15f + new Vector3(Random.Range(-1.5f, 1.5f), 0f, Random.Range(-1.5f, 1.5f));
                    // 紫電落雷：太い稲妻＋紫電の光柱＋着弾電撃リングで視認性と迫力を大幅強化！
                    _thunderBolts.Strike(top, ground, 1.0f, 0.38f, 0.36f, ThunderBoltColor * 1.8f);
                    _thunderBolts.Strike(top + Vector3.up * 2f, ground, 0.7f, 0.16f, 0.28f, ThunderBoltColor * 1.4f);
                    for (int i = 0; i < 4; i++) // 足元に散る電撃の枝
                        _thunderBolts.Strike(ground + Vector3.up * 0.15f, ground + new Vector3(Random.Range(-2.2f, 2.2f), 0.3f, Random.Range(-2.2f, 2.2f)), 0.35f, 0.10f, 0.22f, ThunderBoltColor * 1.3f);
                    if (flare)
                    {
                        _nextThunderFlare = Time.unscaledTime + 0.03f;
                        _vfx.HitFlash.PlayFlare(ground + Vector3.up * 1.0f, ThunderFlareColor, 3.8f, 0.28f);
                        _vfx.HitFlash.PlayRing(ground + Vector3.up * 0.2f, ThunderFlareColor, 4.8f, 0.32f);
                        _vfx.HitFlash.FlashLight(ground + Vector3.up * 1.2f, new Color(0.75f, 0.5f, 1f), 10f, 0.28f);
                    }
                    _vfx?.SkillFx?.PlaySmallPillar(ground, 1.35f, 9.5f, 0.32f, ThunderFlareColor);
                    EmitRingColored(ground, 24, new Color(0.85f, 0.65f, 1f, 0.95f));
                    break;
                }
                case ThunderCueKind.Chain:
                    _thunderBolts.Strike(cue.Position, cue.Target, 0.55f, 0.22f, 0.28f, ThunderBoltColor * 1.6f);
                    _thunderBolts.Strike(cue.Position, cue.Target, 0.35f, 0.10f, 0.22f, ThunderBoltColor * 1.2f);
                    if (flare) { _nextThunderFlare = Time.unscaledTime + 0.03f; _vfx.HitFlash.PlayFlare(cue.Target, ThunderFlareColor, 2.2f, 0.18f); }
                    break;
                case ThunderCueKind.Mastery:
                {
                    // 大共鳴の大落雷：周囲 8 本＋中心特大紫電柱＋大型電撃リング
                    float r = Mathf.Max(2f, cue.Radius);
                    for (int i = 0; i < 8; i++)
                    {
                        float ang = (i / 8f + Random.Range(-0.04f, 0.04f)) * Mathf.PI * 2f;
                        Vector3 g = ThunderGround(cue.Position + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * r * Random.Range(0.45f, 0.95f));
                        _thunderBolts.Strike(g + Vector3.up * 15f, g, 1.0f, 0.30f, 0.40f, ThunderBoltColor * 1.6f);
                    }
                    Vector3 c = ThunderGround(cue.Position);
                    _thunderBolts.Strike(c + Vector3.up * 17f, c, 1.2f, 0.52f, 0.45f, ThunderBoltColor * 2.0f);
                    EmitRingColored(c, 64, new Color(0.88f, 0.72f, 1f, 1f));
                    if (_vfx != null && _vfx.HitFlash != null)
                    {
                        _vfx.HitFlash.PlayFlare(c + Vector3.up * 1.0f, ThunderFlareColor, 5.2f, 0.38f);
                        _vfx.HitFlash.PlayRing(c + Vector3.up * 0.25f, ThunderFlareColor, r * 1.6f, 0.42f);
                        _vfx.HitFlash.FlashLight(c + Vector3.up * 1.5f, new Color(0.75f, 0.5f, 1f), 13f, 0.45f);
                    }
                    _vfx?.SkillFx?.PlaySmallPillar(c, 2.4f, 12f, 0.45f, ThunderFlareColor);
                    break;
                }
                case ThunderCueKind.Thrust:
                {
                    Vector3 g = ThunderGround(cue.Position);
                    EmitRingColored(g, 32, new Color(0.85f, 0.65f, 1f, 0.95f));
                    for (int i = 0; i < 6; i++)
                    {
                        float ang = i * (Mathf.PI * 2f / 6f);
                        _thunderBolts.Strike(g + Vector3.up * 0.8f, g + new Vector3(Mathf.Cos(ang), 0.1f, Mathf.Sin(ang)) * 3.8f, 0.4f, 0.14f, 0.24f, ThunderBoltColor * 1.5f);
                    }
                    if (_vfx != null && _vfx.HitFlash != null)
                    {
                        _vfx.HitFlash.PlayRing(g + Vector3.up * 0.2f, ThunderFlareColor, 6.2f, 0.32f);
                        _vfx.HitFlash.PlayFlare(g + Vector3.up * 1.1f, ThunderFlareColor, 3.0f, 0.24f);
                    }
                    break;
                }
            }
        }

        // ---------------------------------------------------------------- 炎（FireCue を見た目にする）

        ParticleSystem _flames;   // 火の粉（小さく明るい細長い粒。Emit で出す世界座標の加算）
        ParticleSystem _fireSheet; // 炎の舌（コマ送りの炎の絵。Emit で出す）
        ParticleSystem _fireSmoke; // 炎の煙
        ParticleSystem _fireGlow;  // 地面の熱の光（水平の板）
        Material _flameMat;
        static readonly Color FireFlareColor = new Color(2.4f, 1.15f, 0.25f, 1f);   // 閃光（明るい橙〜金）
        static readonly Color FireLightColor = new Color(1f, 0.55f, 0.12f);
        float _nextFireFlare;

        /// <summary>
        /// 炎ビルドの合図を見た目にする（橙と金。赤は狂戦士、紫は雷と見分ける）。
        ///  炎上＝敵の体に小さな炎と火花 / 継続＝火の粉が 2 粒 / 爆発＝炎の粒の放射＋輪＋閃光＋点光源 /
        ///  炎の線＝始点から終点へ炎の列が並んで昇る（立ち上がりの一度で見せる） / 火柱＝柱状に粒を昇らせ、輪を広げる /
        ///  残り火の舞＝足元の輪と周りの火の粉。閃光・点光源は 0.03 秒に 1 回まで（連鎖爆発で画面が白く飛ばない）。
        /// </summary>
        public void PlayFire(FireCue cue)
        {
            if (_flames == null) return;
            bool flare = Time.unscaledTime >= _nextFireFlare && _vfx != null && _vfx.HitFlash != null;
            switch (cue.Kind)
            {
                case FireCueKind.Ignite:
                    // 燃え移った瞬間：小さな炎の舌が 2 枚と火の粉（キレ良く短めに）。
                    EmitSheet(cue.Position, 0.42f, 0.72f, 0.30f, new Vector3(0f, 1.2f, 0f), 1.3f);
                    EmitSheet(cue.Position + Random.insideUnitSphere * 0.12f, 0.32f, 0.58f, 0.25f, new Vector3(0f, 1.5f, 0f), 1.1f);
                    EmitFlames(cue.Position, 0.25f, 4, 0.32f, 1.6f, 0.06f);
                    if (flare) { _nextFireFlare = Time.unscaledTime + 0.03f; _vfx.HitFlash.PlayFlare(cue.Position, FireFlareColor, 0.9f, 0.10f); }
                    break;
                case FireCueKind.Tick:
                    EmitFlames(cue.Position, 0.3f, 2, 0.42f, 1.4f, 0.05f);
                    break;
                case FireCueKind.Burning:
                {
                    // 燃えている体から上がる炎：寿命を短くして敵が動いたあとに長く残らないようにする。
                    float s = cue.Radius > 0f ? 2.2f : 1f;
                    Vector3 p = cue.Position + Random.insideUnitSphere * cue.Radius;
                    EmitSheet(p, 0.28f * s * Random.Range(0.8f, 1.2f), 0.62f * s * Random.Range(0.8f, 1.2f), Random.Range(0.20f, 0.32f),
                              new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(0.9f, 1.5f) * s, Random.Range(-0.15f, 0.15f)), 1.1f);
                    if (Random.value < 0.22f) EmitSmoke(p + Vector3.up * 0.22f * s, 0.28f * s, Random.Range(0.45f, 0.65f), new Vector3(0f, 0.8f, 0f));
                    if (Random.value < 0.18f) EmitFlame(p, new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(1.5f, 2.4f), Random.Range(-0.3f, 0.3f)), Random.Range(0.35f, 0.52f), 0.05f);
                    break;
                }
                case FireCueKind.Explosion:
                {
                    // 火の玉：大きな炎の舌が放射状に広がり、煙が昇り、火の粉が散る。
                    float r = Mathf.Max(1f, cue.Radius);
                    Vector3 c = cue.Position + Vector3.up * 0.5f;
                    for (int i = 0; i < 7; i++)
                    {
                        Vector3 dir = Random.onUnitSphere; dir.y = Mathf.Abs(dir.y) * 0.5f + 0.3f;
                        EmitSheet(c + dir * 0.3f, Random.Range(1.2f, 1.8f), Random.Range(1.6f, 2.4f), Random.Range(0.45f, 0.7f), dir.normalized * Random.Range(1.5f, 1.5f + r * 0.8f), 1.5f);
                    }
                    for (int i = 0; i < 5; i++) EmitSmoke(c + Random.insideUnitSphere * 0.6f, Random.Range(1.0f, 1.8f), Random.Range(1.2f, 1.8f), new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(1.2f, 2.2f), Random.Range(-0.4f, 0.4f)));
                    for (int i = 0; i < 18; i++)
                    {
                        Vector3 dir = Random.onUnitSphere; dir.y = Mathf.Abs(dir.y) * 0.7f + 0.2f;
                        EmitFlame(c, dir.normalized * Random.Range(2f, 2f + r * 1.4f), Random.Range(0.5f, 0.9f), Random.Range(0.05f, 0.1f));
                    }
                    EmitRingColored(cue.Position, 42, new Color(1f, 0.6f, 0.15f, 0.98f));
                    if (flare)
                    {
                        _nextFireFlare = Time.unscaledTime + 0.03f;
                        _vfx.HitFlash.PlayFlare(c, FireFlareColor, 3.2f + r * 0.55f, 0.28f);
                        _vfx.HitFlash.PlayRing(cue.Position + Vector3.up * 0.2f, FireFlareColor, Mathf.Clamp(r * 1.5f, 4.2f, 8.5f), 0.36f);
                        _vfx.HitFlash.FlashLight(c + Vector3.up * 0.5f, FireLightColor, 9f + r, 0.30f);
                    }
                    _vfx?.SkillFx?.PlaySmallPillar(cue.Position, Mathf.Clamp(r * 0.35f, 1.4f, 2.5f), 6.2f, 0.38f, FireFlareColor);
                    break;
                }
                case FireCueKind.Line:
                {
                    // 炎の壁：見た目の持続時間は約半分に抑えて画面に長く残りすぎないようにする。
                    Vector3 a = FireGround(cue.Position), b = FireGround(cue.Target);
                    float seconds = (cue.Radius > 0f ? cue.Radius : FireRules.LineSeconds) * 0.55f;
                    AddGroundFire(a, b, FireRules.LineHalfWidth, seconds, false, 0f);
                    float len = Mathf.Max(0.5f, Vector3.Distance(a, b));
                    int n = Mathf.CeilToInt(len / 0.55f);
                    for (int i = 0; i <= n; i++)
                    {
                        Vector3 p = FireGround(Vector3.Lerp(a, b, i / (float)n));
                        EmitSheet(p + Random.insideUnitSphere * 0.15f, Random.Range(0.95f, 1.3f), Random.Range(1.4f, 2.0f), Random.Range(0.45f, 0.68f), new Vector3(0f, Random.Range(0.5f, 1.1f), 0f), 1.6f);
                    }
                    if (flare)
                    {
                        _nextFireFlare = Time.unscaledTime + 0.03f;
                        _vfx.HitFlash.PlayFlare(a + Vector3.up * 0.6f, FireFlareColor, 2.6f, 0.22f);
                        _vfx.HitFlash.PlayRing(Vector3.Lerp(a, b, 0.5f) + Vector3.up * 0.2f, FireFlareColor, 4.2f, 0.30f);
                    }
                    break;
                }
                case FireCueKind.Pillar:
                {
                    // 火柱：中心に芯のある高い炎の柱＋特大炎衝撃輪！
                    bool skillPillar = Mathf.Abs(cue.Radius - FireRules.PillarRadius) < 0.01f;
                    float seconds = (skillPillar ? FireRules.PillarZoneSeconds : FireRules.MasterySeconds) * 0.55f;
                    float r = Mathf.Max(1f, Mathf.Min(cue.Radius, FireRules.PillarRadius)) * 0.5f;
                    Vector3 g = FireGround(cue.Position);
                    AddGroundFire(g, g, r, seconds, true, skillPillar ? 6.2f : 4.5f);
                    EmitRingColored(g, 48, new Color(1f, 0.62f, 0.15f, 1f));
                    if (flare)
                    {
                        _nextFireFlare = Time.unscaledTime + 0.03f;
                        _vfx.HitFlash.PlayFlare(g + Vector3.up * 1.4f, FireFlareColor, 4.4f, 0.32f);
                        _vfx.HitFlash.PlayRing(g + Vector3.up * 0.25f, FireFlareColor, Mathf.Clamp(cue.Radius * 1.6f, 5.5f, 9.5f), 0.42f);
                        _vfx.HitFlash.FlashLight(g + Vector3.up * 2f, FireLightColor, 11f, 0.36f);
                    }
                    _vfx?.SkillFx?.PlaySmallPillar(g, skillPillar ? 2.6f : 1.9f, skillPillar ? 10.5f : 7.5f, 0.50f, FireFlareColor);
                    break;
                }
                case FireCueKind.EmberDance:
                    EmitRingColored(cue.Position, 30, new Color(1f, 0.55f, 0.1f, 0.9f));
                    for (int i = 0; i < 12; i++)
                    {
                        float ang = i / 12f * Mathf.PI * 2f;
                        Vector3 pp = cue.Position + new Vector3(Mathf.Cos(ang), 0.1f, Mathf.Sin(ang)) * Mathf.Max(1f, cue.Radius) * 0.8f;
                        EmitSheet(pp, 0.4f, 0.8f, Random.Range(0.6f, 0.9f), new Vector3(0f, Random.Range(0.8f, 1.6f), 0f), 1.2f);
                        EmitFlame(pp, new Vector3(0f, Random.Range(1f, 2.2f), 0f), Random.Range(0.8f, 1.4f), 0.05f);
                    }
                    break;
            }
        }

        // ---------------------------------------------------------------- 炎の粒の出し方（炎の舌・煙・火の粉）

        /// <summary>
        /// 炎の舌を 1 枚出す。炎のコマ送りの絵（16×5）を縦長（幅 w × 高さ h）の板に貼り、根元（板の下端）を pos に置く。
        /// 色は橙〜黄の明るさ違い（HDR）だけ。赤黒にはしない（狂戦士と見分ける）。
        /// </summary>
        void EmitSheet(Vector3 pos, float w, float h, float life, Vector3 vel, float bright)
        {
            if (_fireSheet == null) return;
            var ep = new ParticleSystem.EmitParams
            {
                position = pos, velocity = vel, startLifetime = life, startSize3D = new Vector3(w, h, 1f), rotation = 0f,
                startColor = new Color(bright, bright * Random.Range(0.82f, 1f), bright * Random.Range(0.5f, 0.75f), 1f),
            };
            _fireSheet.Emit(ep, 1);
        }

        /// <summary>昇っていく煙（灰褐色の半透明。膨らみながら消える）。</summary>
        void EmitSmoke(Vector3 pos, float size, float life, Vector3 vel)
        {
            if (_fireSmoke == null) return;
            var ep = new ParticleSystem.EmitParams
            {
                position = pos, velocity = vel, startLifetime = life, startSize = size,
                startColor = new Color(0.22f, 0.19f, 0.17f, Random.Range(0.25f, 0.4f)),
            };
            _fireSmoke.Emit(ep, 1);
        }

        /// <summary>火の粉を 1 つ出す（小さく明るい橙〜黄の細長い粒。昇って消える）。</summary>
        void EmitFlame(Vector3 pos, Vector3 vel, float life, float size)
        {
            var ep = new ParticleSystem.EmitParams
            {
                position = pos, velocity = vel, startLifetime = life, startSize = size,
                startColor = Color.Lerp(new Color(2.4f, 1.8f, 0.5f, 1f), new Color(2.2f, 0.9f, 0.15f, 1f), Random.value),
            };
            _flames.Emit(ep, 1);
        }

        // ---------------------------------------------------------------- 地面の炎（炎の壁・火柱）を続く間だけ出し続ける

        struct GroundFire { public Vector3 A, B; public float Radius, End, Next, Height; public bool Pillar; }
        readonly System.Collections.Generic.List<GroundFire> _groundFires = new System.Collections.Generic.List<GroundFire>(8);
        const int MaxGroundFires = 8; // 同時に見た目を出す地面の炎の上限（粒の数を抑える）

        void AddGroundFire(Vector3 a, Vector3 b, float radius, float seconds, bool pillar, float height)
        {
            if (_groundFires.Count >= MaxGroundFires) _groundFires.RemoveAt(0);
            _groundFires.Add(new GroundFire { A = a, B = b, Radius = radius, End = Time.time + seconds, Next = 0f, Height = height, Pillar = pillar });
            // 足元の熱の光の板（寿命いっぱい。細長い炎の壁は 1.4m おきに並べる）。
            if (_fireGlow != null)
            {
                float len = Vector3.Distance(a, b);
                int n = pillar ? 1 : Mathf.Max(1, Mathf.CeilToInt(len / 1.4f));
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = n == 1 ? (a + b) * 0.5f : Vector3.Lerp(a, b, i / (float)(n - 1));
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = p + Vector3.up * 0.06f, velocity = Vector3.zero, startLifetime = seconds,
                        startSize = pillar ? radius * 3.2f : radius * 2.6f, startColor = new Color(1f, 0.5f, 0.1f, 0.55f), rotation = 0f,
                    };
                    _fireGlow.Emit(ep, 1);
                }
            }
        }

        void TickGroundFires()
        {
            if (_groundFires.Count == 0) return;
            float now = Time.time;
            for (int i = _groundFires.Count - 1; i >= 0; i--)
            {
                var g = _groundFires[i];
                if (now >= g.End) { _groundFires.RemoveAt(i); continue; }
                if (now < g.Next) continue;
                float left = Mathf.Clamp01((g.End - now) / 0.6f); // 終わり際 0.6 秒は小さくして消える
                if (g.Pillar)
                {
                    g.Next = now + 0.06f;
                    Vector3 c = g.A;
                    // 芯：高く明るい 1 枚（白に近い黄）。寿命を短くしてスッと消えるように。
                    EmitSheet(c, g.Radius * 1.2f * left, g.Height * 0.55f, 0.35f, new Vector3(0f, g.Height * 1.1f, 0f), 1.8f);
                    // 渦：中心の周りを回りながら昇る炎 3 枚（接線方向の速さで巻く）。
                    for (int k = 0; k < 3; k++)
                    {
                        float ang = now * 7f + k * 2.1f + Random.value * 0.5f;
                        Vector3 radial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                        Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
                        EmitSheet(c + radial * g.Radius * Random.Range(0.3f, 0.8f), g.Radius * 0.9f * left, g.Height * 0.45f, Random.Range(0.32f, 0.48f),
                                  new Vector3(0f, g.Height * Random.Range(0.8f, 1.1f), 0f) + tangent * 2.2f - radial * 0.8f, 1.3f);
                    }
                    if (Random.value < 0.45f) EmitSmoke(c + Vector3.up * g.Height * 0.8f, g.Radius * 1.1f, Random.Range(1.4f, 2f), new Vector3(Random.Range(-0.5f, 0.5f), 1.6f, Random.Range(-0.5f, 0.5f)));
                    EmitFlame(c + Random.insideUnitSphere * g.Radius * 0.5f, new Vector3(Random.Range(-1f, 1f), Random.Range(4f, 7f), Random.Range(-1f, 1f)), Random.Range(0.8f, 1.3f), 0.06f);
                    EmitFlame(c + Random.insideUnitSphere * g.Radius * 0.5f, new Vector3(Random.Range(-1f, 1f), Random.Range(3f, 6f), Random.Range(-1f, 1f)), Random.Range(0.8f, 1.3f), 0.05f);
                }
                else
                {
                    g.Next = now + 0.08f;
                    float len = Vector3.Distance(g.A, g.B);
                    int n = Mathf.Max(1, Mathf.CeilToInt(len / 1.2f));
                    for (int k = 0; k < n; k++)
                    {
                        Vector3 p = FireGround(Vector3.Lerp(g.A, g.B, Random.value)) + Random.insideUnitSphere * g.Radius * 0.4f;
                        p.y = Mathf.Max(p.y, g.A.y - 0.3f);
                        EmitSheet(p, Random.Range(0.7f, 1.0f) * left, Random.Range(1.1f, 1.7f) * left, Random.Range(0.6f, 0.9f), new Vector3(0f, Random.Range(0.3f, 0.8f), 0f), 1.4f);
                    }
                    if (Random.value < 0.5f) EmitFlame(FireGround(Vector3.Lerp(g.A, g.B, Random.value)) + Vector3.up * 0.3f, new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(1.5f, 3f), Random.Range(-0.5f, 0.5f)), Random.Range(0.7f, 1.2f), 0.05f);
                    if (Random.value < 0.25f) EmitSmoke(FireGround(Vector3.Lerp(g.A, g.B, Random.value)) + Vector3.up * 1.2f, 0.7f, Random.Range(1.0f, 1.5f), new Vector3(0f, 1.0f, 0f));
                }
                _groundFires[i] = g;
            }
        }

        /// <summary>中心の周りに粒をばらまく（炎上・継続ダメージ・小さな火の粉）。</summary>
        void EmitFlames(Vector3 center, float spread, int count, float lifeMin, float up, float size)
        {
            for (int i = 0; i < count; i++)
                EmitFlame(center + Random.insideUnitSphere * spread, new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(up * 0.6f, up * 1.5f), Random.Range(-0.4f, 0.4f)), Random.Range(lifeMin, lifeMin + 0.4f), size * Random.Range(0.8f, 1.5f));
        }

        /// <summary>炎が立つ地面の位置（上から地面へ光線。当たらなければそのまま）。</summary>
        static Vector3 FireGround(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore)) return hit.point;
            return p;
        }

        /// <summary>稲妻が落ちる地面の位置（上から地面へ光線を飛ばす。当たらなければ与えられた点のまま）。</summary>
        static Vector3 ThunderGround(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var hit, 9f, ~0, QueryTriggerInteraction.Ignore)) return hit.point;
            return p;
        }

        /// <summary>色を指定して足元の輪を出す（EmitRing は氷の水色）。</summary>
        void EmitRingColored(Vector3 position, int count, Color color)
        {
            if (_ring == null) return;
            var m = _ring.main;
            m.startColor = color;
            _ring.transform.position = position + Vector3.up * 0.1f;
            _ring.Emit(count);
        }

        void EmitRing(Vector3 position, int count)
        {
            if (_ring == null) return;
            var m = _ring.main;
            m.startColor = new Color(0.7f, 1f, 1f, 0.9f);
            _ring.transform.position = position + Vector3.up * 0.1f;
            _ring.Emit(count);
        }
        // ---------------------------------------------------------------- 粒の組み立て（実行時。シーンには置かない）

        void BuildSystems()
        {
            // 体の周りの粒：胴の周りの箱の中から出す（世界座標＝動くと後ろへ置いていく）。
            _motes = NewSystem("Motes", true, AuraStyle.MaxParticles);
            var shape = _motes.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.8f, 1.5f, 0.55f);
            shape.position = new Vector3(0f, 0.95f, 0f);
            _motes.GetComponent<ParticleSystemRenderer>().sharedMaterial = _addMat;
            var me = _motes.emission; me.enabled = false;

            // 足元のやわらかい光：1 粒がゆっくり脈打つ。
            _foot = NewSystem("FootGlow", false, 2);
            var fm = _foot.main;
            fm.startLifetime = 1.8f; fm.startSpeed = 0f; fm.startSize = 2.0f;
            fm.startColor = new Color(1f, 1f, 1f, 0.3f);
            var fshape = _foot.shape; fshape.enabled = false;
            var fsol = _foot.sizeOverLifetime; fsol.enabled = true;
            fsol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.85f), new Keyframe(0.5f, 1.05f), new Keyframe(1f, 0.85f)));
            var fcol = _foot.colorOverLifetime; fcol.enabled = true;
            var fg = new Gradient();
            fg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                       new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.35f), new GradientAlphaKey(0f, 1f) });
            fcol.color = fg;
            var fr = _foot.GetComponent<ParticleSystemRenderer>();
            fr.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            fr.sharedMaterial = _addMat;
            _foot.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            var fe = _foot.emission; fe.enabled = false; fe.rateOverTime = 1.2f;

            // 狂戦士の目：Emit で毎フレーム出す光点（出す側が位置・寿命・大きさを決める）。
            _eyes = NewSystem("Eyes", true, 16);
            var eyeShape = _eyes.shape; eyeShape.enabled = false;
            _eyes.GetComponent<ParticleSystemRenderer>().sharedMaterial = _addMat;
            var eyeEm = _eyes.emission; eyeEm.enabled = false;

            // 風の輪・段階に届いた輪：足元から外へ広がる細かい粒の環（Emit で一度に出す）。
            _ring = NewSystem("Ring", true, 48);
            var rm = _ring.main;
            rm.startLifetime = 0.5f; rm.startSpeed = 0f; rm.startSize = 0.09f;
            rm.startColor = new Color(1f, 1f, 1f, 0.9f);
            var rshape = _ring.shape;
            rshape.shapeType = ParticleSystemShapeType.Circle; rshape.radius = 0.55f; rshape.radiusThickness = 0f;
            rshape.arc = 360f;
            var rvel = _ring.velocityOverLifetime; rvel.enabled = true;
            rvel.space = ParticleSystemSimulationSpace.Local;
            rvel.radial = new ParticleSystem.MinMaxCurve(3.2f);
            var rcol = _ring.colorOverLifetime; rcol.enabled = true;
            var rg = new Gradient();
            rg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                       new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            rcol.color = rg;
            var rr = _ring.GetComponent<ParticleSystemRenderer>();
            rr.renderMode = ParticleSystemRenderMode.Stretch; rr.lengthScale = 2.5f; rr.velocityScale = 0.1f;
            rr.sharedMaterial = _addMat;
            var re = _ring.emission; re.enabled = false;

            // 炎の粒（炎ビルドの炎上・爆発・炎の線・火柱）：Emit で出す世界座標の加算。上へ昇り、縮みながら暗い橙へ消える。
            _flames = NewSystem("Flames", true, 600);
            var flm = _flames.main; flm.gravityModifier = -0.35f; flm.startSpeed = 0f;
            var flshape = _flames.shape; flshape.enabled = false;
            var flcol = _flames.colorOverLifetime; flcol.enabled = true;
            var flg = new Gradient();
            flg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.4f, 0.1f), 0.6f), new GradientColorKey(new Color(0.9f, 0.45f, 0.1f), 1f) }, // 終わりは暗い赤ではなく橙（狂戦士の赤黒と見分ける）
                        new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            flcol.color = flg;
            var flsol = _flames.sizeOverLifetime; flsol.enabled = true;
            flsol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.2f)));
            var flr = _flames.GetComponent<ParticleSystemRenderer>();
            flr.renderMode = ParticleSystemRenderMode.Stretch; flr.lengthScale = 2.4f; flr.velocityScale = 0.12f; // 火の粉：小さく明るい細長い粒
            flr.sharedMaterial = _addMat;
            var fle = _flames.emission; fle.enabled = false;

            // 炎の舌（本物の炎）：コマ送りの炎の絵 16×5 を縦長の板に貼る。粒ごとに開始コマをばらし、寿命の間に 1 周。
            // 板の下端を粒の位置に合わせる（pivot）＝根元が地面・体に付く。上へ昇りながら少し縮み、頭と根元でふわっと出入りする。
            // 絵が読み込めない環境（素材が git の外）では _flameMat の絵が null＝この系は作らず、火の粉だけで動く。
            if (_flameMat != null && _flameMat.mainTexture != null)
            {
                _fireSheet = NewSystem("FlameSheet", true, 260);
                var fsm = _fireSheet.main; fsm.startSize3D = true; fsm.startRotation = 0f; fsm.gravityModifier = 0f;
                var fsshape = _fireSheet.shape; fsshape.enabled = false;
                var fstsa = _fireSheet.textureSheetAnimation;
                fstsa.enabled = true; fstsa.mode = ParticleSystemAnimationMode.Grid; fstsa.numTilesX = 16; fstsa.numTilesY = 5;
                fstsa.animation = ParticleSystemAnimationType.WholeSheet;
                fstsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 1f)));
                fstsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 1f);
                fstsa.cycleCount = 1;
                var fscol = _fireSheet.colorOverLifetime; fscol.enabled = true;
                var fsg = new Gradient();
                fsg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) });
                fscol.color = fsg;
                var fssol = _fireSheet.sizeOverLifetime; fssol.enabled = true;
                fssol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.8f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.45f)));
                var fsr = _fireSheet.GetComponent<ParticleSystemRenderer>();
                fsr.renderMode = ParticleSystemRenderMode.Billboard;
                fsr.pivot = new Vector3(0f, 0.5f, 0f);
                fsr.sharedMaterial = _flameMat;
                var fse = _fireSheet.emission; fse.enabled = false;
            }

            // 炎の煙：灰褐色の半透明。ゆっくり昇りながら膨らんで消える。
            _fireSmoke = NewSystem("FireSmoke", true, 120);
            var smm = _fireSmoke.main; smm.gravityModifier = 0f;
            var smshape = _fireSmoke.shape; smshape.enabled = false;
            var smcol = _fireSmoke.colorOverLifetime; smcol.enabled = true;
            var smg = new Gradient();
            smg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                        new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            smcol.color = smg;
            var smsol = _fireSmoke.sizeOverLifetime; smsol.enabled = true;
            smsol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.9f)));
            _fireSmoke.GetComponent<ParticleSystemRenderer>().sharedMaterial = _alphaMat;
            var sme = _fireSmoke.emission; sme.enabled = false;

            // 地面の熱の光：水平に寝かせた大きなやわらかい橙の円（炎の壁・火柱の足元に寿命いっぱい敷く。デカールの代わり）。
            _fireGlow = NewSystem("FireGlow", true, 32);
            var glm = _fireGlow.main; glm.startRotation = 0f;
            var glshape = _fireGlow.shape; glshape.enabled = false;
            var glcol = _fireGlow.colorOverLifetime; glcol.enabled = true;
            var glg = new Gradient();
            glg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                        new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.8f, 0.7f), new GradientAlphaKey(0f, 1f) });
            glcol.color = glg;
            var glr = _fireGlow.GetComponent<ParticleSystemRenderer>();
            glr.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            glr.sharedMaterial = _addMat;
            var gle = _fireGlow.emission; gle.enabled = false;

            // 天空の竜巻：渦巻く水色の風の粒。円の縁から出て、上へ昇りながら広がり、軸のまわりを回る（orbitalY）。
            _tornadoSystems = new ParticleSystem[TornadoSlots];
            _tornadoEnd = new float[TornadoSlots];
            var sky = AuraStyle.For(PerkFamily.Sky);
            for (int t = 0; t < TornadoSlots; t++)
            {
                var ps = NewSystem("Tornado" + t, true, 110);
                var tm = ps.main;
                tm.startLifetime = 0.9f; tm.startSpeed = 0f;
                tm.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.2f);
                var tshape = ps.shape;
                tshape.shapeType = ParticleSystemShapeType.Circle; tshape.radius = 0.45f; tshape.radiusThickness = 0.3f; tshape.arc = 360f;
                var tvel = ps.velocityOverLifetime; tvel.enabled = true;
                tvel.space = ParticleSystemSimulationSpace.World;
                tvel.x = new ParticleSystem.MinMaxCurve(0f); tvel.z = new ParticleSystem.MinMaxCurve(0f);
                tvel.y = new ParticleSystem.MinMaxCurve(2.6f);
                tvel.orbitalY = new ParticleSystem.MinMaxCurve(9f); // 軸まわりの回転(rad/s)＝渦
                tvel.radial = new ParticleSystem.MinMaxCurve(1.5f);
                var tcol = ps.colorOverLifetime; tcol.enabled = true;
                var tg = new Gradient();
                tg.SetKeys(new[] { new GradientColorKey(sky.ParticleA, 0f), new GradientColorKey(sky.ParticleB, 1f) },
                           new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.15f), new GradientAlphaKey(0f, 1f) });
                tcol.color = tg;
                var tr = ps.GetComponent<ParticleSystemRenderer>();
                tr.renderMode = ParticleSystemRenderMode.Stretch; tr.lengthScale = 3.2f; tr.velocityScale = 0.12f;
                tr.sharedMaterial = _addMat;
                var te = ps.emission; te.enabled = false; te.rateOverTime = 90f;
                _tornadoSystems[t] = ps;
            }

            // 氷の吐く息：大きめのやわらかい白いもや（通常の半透明）。
            _breath = NewSystem("Breath", true, 16);
            var bm = _breath.main;
            bm.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.4f); bm.startSpeed = 0f; bm.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.2f);
            bm.startColor = new Color(0.85f, 0.95f, 1f, 0.28f);
            var bshape = _breath.shape; bshape.enabled = false;
            var bsol = _breath.sizeOverLifetime; bsol.enabled = true;
            bsol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 2.4f)));
            var bcol = _breath.colorOverLifetime; bcol.enabled = true;
            var bg = new Gradient();
            bg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                       new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            bcol.color = bg;
            _breath.GetComponent<ParticleSystemRenderer>().sharedMaterial = _alphaMat;
            var be = _breath.emission; be.enabled = false;

            // 氷の破片：凍った敵が砕けた時に四方へ飛び散る細長い氷片（世界座標・重力あり・Emit で 1 個ずつ向きを付けて出す）。
            _shards = NewSystem("IceShards", true, 240);
            var sm = _shards.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f); sm.startSpeed = 0f;
            sm.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.13f);
            sm.startColor = new Color(0.82f, 0.95f, 1f, 1f);
            sm.gravityModifier = 1.4f;
            var sshape = _shards.shape; sshape.enabled = false;
            var scol = _shards.colorOverLifetime; scol.enabled = true;
            var sg = new Gradient();
            sg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.55f, 0.8f, 1f), 1f) },
                       new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.6f), new GradientAlphaKey(0f, 1f) });
            scol.color = sg;
            var sr = _shards.GetComponent<ParticleSystemRenderer>();
            sr.renderMode = ParticleSystemRenderMode.Stretch; sr.lengthScale = 2.2f; sr.velocityScale = 0.09f;
            sr.sharedMaterial = _addMat;
            var se = _shards.emission; se.enabled = false;

            // 残光「加速」中の光の筋：動いた分だけ後ろへ細いシアンの筋が残る（世界座標・動いた距離で出す＝止まっていれば出ない）。ごく控えめ。
            _accel = NewSystem("AccelStreaks", true, 40);
            var am = _accel.main;
            am.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.4f); am.startSpeed = 0f;
            am.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.05f);
            am.startColor = new Color(0.55f, 1f, 1f, 0.55f);
            var ashape = _accel.shape;
            ashape.shapeType = ParticleSystemShapeType.Box; ashape.scale = new Vector3(0.7f, 1.4f, 0.4f); ashape.position = new Vector3(0f, 0.95f, 0f);
            var acol = _accel.colorOverLifetime; acol.enabled = true;
            var ag = new Gradient();
            ag.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                       new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            acol.color = ag;
            var ar = _accel.GetComponent<ParticleSystemRenderer>();
            ar.renderMode = ParticleSystemRenderMode.Stretch; ar.lengthScale = 5f; ar.velocityScale = 0.1f;
            ar.sharedMaterial = _addMat;
            var ae = _accel.emission; ae.enabled = false; ae.rateOverTime = 0f; ae.rateOverDistance = 18f;
        }

        ParticleSystem NewSystem(string name, bool worldSpace, int maxParticles)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // AddComponent 直後は再生が始まっているので止めてから設定する
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = maxParticles;
            main.simulationSpace = worldSpace ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.startSpeed = 0f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            ps.Play();
            return ps;
        }
    }
}

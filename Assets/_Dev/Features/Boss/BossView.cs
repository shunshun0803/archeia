using System.Collections.Generic;
using Shun0.Foundations;
using TinkerTinker.Combat;
using TinkerTinker.LockOn;
using UnityEngine;

namespace TinkerTinker.Boss
{
    /// <summary>
    /// ボスの View（MonoBehaviour）。ボスのルート（BossScope と同じ GameObject）に付ける。
    ///
    /// 【アニメの鳴らし方】パラメータと遷移を大量に配線する代わりに、コードから
    /// <see cref="Animator.CrossFadeInFixedTime(int, float, int, float)"/> でステート名を直接指定して切り替える。
    /// ボスは技の数が多く（12 種）、「どのステートへ行くか」は Model が決めるので、Animator 側は
    /// ステートを並べておくだけでよい（待機・歩きのループは自己遷移で作る）。
    ///
    /// 【移動】パックのアニメはその場で動く（ルートモーション無し）ので、前進・旋回は transform をスクリプトで動かし、
    /// 地面の高さへ Raycast で合わせる。
    ///
    /// 【判定】子孫の <see cref="AttackHitbox"/>（爪・頭・尻尾）を部位名で有効化し、子孫の <see cref="Hurtbox"/>（頭・胴・脚）で食らう。
    /// </summary>
    public sealed partial class BossView : ReactiveView, IBossView
    {
        [Header("References")]
        [SerializeField] Animator _animator;

        [Tooltip("技一覧（ScriptableObject）")]
        [SerializeField] BossMoveset _moveset;

        [Tooltip("ロックオンの印（撃破時にロック不可にする）")]
        [SerializeField] LockOnTarget _lockOnTarget;

        [Tooltip("エネルギー弾・爆発の見た目")]
        [SerializeField] BossProjectileLauncher _launcher;

        [Tooltip("弾の出どころ（口・顎のボーン）。未設定ならルートの 3m 上")]
        [SerializeField] Transform _muzzle;

        [Header("Tuning")]
        [SerializeField] string _displayName = "Sci-Fi Dragon";
        [Tooltip("名乗りで名前の上に小さく出す肩書き（空なら出さない）")]
        [SerializeField] string _epithet = "";
        [Tooltip("名乗りの台詞（名前の下に出す。空なら出さない）")]
        [SerializeField] string _introLine = "";

        // 動きの大きさの表（BossMobility）を当てる前の横歩きの速さ（何度当てても膨らまないよう、初回に覚える）。
        [SerializeField, HideInInspector] float _baseStrafeSpeed;
        [Tooltip("最後のボスか。OFF なら中ボス（平原の武将）：撃破でクリア画面を出さず、拠点の制圧で呼ばれる")]
        [SerializeField] bool _finalBoss = true;
        [Tooltip("音の鳴らし分け（ドラゴン・カニ…）")]
        [SerializeField] BossVoice _voice = BossVoice.Dragon;
        [SerializeField] BossSettings _settings = BossSettings.Default;

        [Tooltip("クロスフェードの時間(秒)")]
        [SerializeField] float _crossFade = 0.15f;

        [Tooltip("地面として扱うレイヤー（高さ合わせの Raycast 用）")]
        [SerializeField] LayerMask _groundMask = ~0;

        [Tooltip("攻撃判定で探すレイヤー。未設定なら \"Hurtbox\"")]
        [SerializeField] LayerMask _targetMask;

        [Header("押し合い（胴体カプセル・ローカル座標）")]
        [Tooltip("胴体カプセルの後ろ端（ボスのローカル座標）。ドラゴンは腰の少し後ろ")]
        [SerializeField] Vector3 _bodyStart = new Vector3(0f, 0f, -1.5f);

        [Tooltip("胴体カプセルの前端（ボスのローカル座標）。ドラゴンは胸〜首の付け根")]
        [SerializeField] Vector3 _bodyEnd = new Vector3(0f, 0f, 2.0f);

        [Tooltip("胴体カプセルの半径(m)。プレイヤーはこれより内側に入れない")]
        [SerializeField] float _bodyRadius = 1.6f;

        AttackHitbox[] _hitboxes;
        [Header("自作の演出の部品（2026-12-06）")]
        [Tooltip("煙・火花・熾火・空気のゆがみ・地面を這う輪。シーンの CombatSystems のもの。台本（BossFx/*.asset）の自作の手が使う")]
        [SerializeField] TinkerTinker.CombatVfx.ImpactLayersEmitter _impactLayers;
        [Tooltip("地面のひび割れ・焦げ跡。シーンの CombatSystems のもの")]
        [SerializeField] TinkerTinker.CombatVfx.GroundMarkEmitter _groundMarks;

        BossPackFx _packFx;
        BossBreath[] _breaths;
        BossTelegraphFx _telegraph; // 攻撃の予告（扇・閃き・光の玉）。ヴァルガ・アルケイオンだけ（2026-12-06）
        Hurtbox[] _hurtboxes;
        Renderer[] _renderers;
        bool _visible = true;
        readonly Dictionary<string, int> _stateHashes = new();

        BossSettings? _settingsOverride; // 戦闘の途中で差し替えた調整値（サメの水中の形態）。null ならシーンの値

        public BossSettings Settings
        {
            get
            {
                // 難度調整：最大 HP に DifficultyTuning.BossHpScale を掛けた複製を返す（シーンの元の値は書き換えない）。
                // 2026-11-18 からは HP だけでなく攻撃力・様子見・隙・連携・踏み込みも BossDifficulty.Apply が一括で重ねる。
                return BossDifficulty.Apply(_settingsOverride ?? _settings);
            }
        }

        /// <summary>元の調整値（難度調整・差し替えの前）。差し替えの土台に使う。</summary>
        public BossSettings BaseSettings => _settings;

        public void OverrideSettings(BossSettings? settings) => _settingsOverride = settings;

        public System.Func<Vector3, Vector3> LeapTargetFilter { get; set; }
        public IReadOnlyList<BossAttackDefinition> Attacks => _moveset != null ? _moveset.Attacks : new List<BossAttackDefinition>();
        public string DisplayName => _displayName;
        public bool IsFinalBoss => _finalBoss;
        public BossVoice Voice => _voice;
        public string Epithet => _epithet;
        public string IntroLine => _introLine;
        public Transform SpotlightFocus => _lockOnTarget != null ? _lockOnTarget.transform : null;
        public Vector3 HomePosition => _homePosition;
        public Vector3 Position => transform.position;

        /// <summary>攻撃の予告：最初の当たりまでの残り秒（予告しない時は -1）・技の番号・部位名を、予告の見た目へ渡す。</summary>
        public void SetAttackTelegraph(float firstHitIn, int attackIndex, string part)
        {
            if (_telegraph != null) _telegraph.Tick(firstHitIn, attackIndex, part);
            // ブレスの溜め：当たりまでの残りの間、口へ光の粒を吸い込ませる（いつ撃つかが見える。2026-12-06 D2）。
            if (part == "Breath" && firstHitIn > 0f && _breaths != null)
                foreach (var b in _breaths) b.Charge(firstHitIn);
        }

        /// <summary>部位（当たり判定の名前）の先端の位置。剣なら切っ先。無ければ false。</summary>
        public bool TryGetPartTip(string part, out Vector3 tip)
        {
            tip = default;
            if (_hitboxes == null || string.IsNullOrEmpty(part)) return false;
            foreach (var h in _hitboxes)
            {
                if (h == null || h.PartName != part) continue;
                tip = h.TipPosition;
                return true;
            }
            return false;
        }
        public Vector3 Forward => transform.forward;

        Vector3 _homePosition;
        Quaternion _homeRotation;

        public void ResetToHome()
        {
            transform.SetPositionAndRotation(_homePosition, _homeRotation);
            SetAnimationSpeed(1f);
        }

        // 局所ヒットストップ（斬られた瞬間にボスのアニメだけ一瞬止める）。速さは Presenter が毎フレーム SetAnimationSpeed で書くので、
        // 本来の速さを AnimatorFreeze に渡し、止まっている間はその数％で回す。
        TinkerTinker.Combat.AnimatorFreeze _freeze;

        public void Freeze(float seconds) => _freeze?.Freeze(seconds);

        void Update()
        {
            _freeze?.Tick(Time.unscaledDeltaTime);
            TickAshen(Time.unscaledDeltaTime);
        }

        // ---------------------------------------------------------------- 部位の破壊（2026-10-29）
        // 壊れた部位は骨を縮めて消す（スキンメッシュのその骨から先が 1 点に潰れる＝千切れたように見える）。
        // アニメが毎フレーム骨を書くので、LateUpdate で縮め直す。その骨の下の食らい判定は切る（無い所を斬れない）。

        readonly List<(Transform bone, Vector3 scale)> _brokenBones = new();
        readonly HashSet<Hurtbox> _brokenHurtboxes = new();

        public Vector3 BreakPart(string key)
        {
            if (_hurtboxes == null) return transform.position;
            // その鍵の食らい判定を、根元から先の順（骨の深さ）に並べ、尾なら先から 3 つ目（ヘビの長い尾は先の半分）、
            // それ以外（竜の尾・発射台・大爪）は根元の 1 つで切る。
            var list = new List<Hurtbox>();
            foreach (var h in _hurtboxes) if (h != null && h.BreakKey == key) list.Add(h);
            if (list.Count == 0) return transform.position;
            list.Sort((a, b) => Depth(a.transform).CompareTo(Depth(b.transform)));
            var cut = list[key == BossPartBreak.Tail ? Mathf.Max(0, list.Count - 3) : 0];
            Transform bone = cut.transform.parent != null ? cut.transform.parent : cut.transform;
            _brokenBones.Add((bone, bone.localScale));
            foreach (var h in _hurtboxes)
            {
                if (h == null || !h.transform.IsChildOf(bone)) continue;
                _brokenHurtboxes.Add(h);
                if (h.TryGetComponent(out Collider col)) col.enabled = false;
            }
            return bone.position;
        }

        public void RestoreParts()
        {
            foreach (var (bone, scale) in _brokenBones) if (bone != null) bone.localScale = scale;
            _brokenBones.Clear();
            foreach (var h in _brokenHurtboxes)
                if (h != null && h.TryGetComponent(out Collider col)) col.enabled = _visible;
            _brokenHurtboxes.Clear();
        }

        void LateUpdate()
        {
            for (int i = 0; i < _brokenBones.Count; i++)
                if (_brokenBones[i].bone != null) _brokenBones[i].bone.localScale = Vector3.one * 0.001f;
        }

        static int Depth(Transform t)
        {
            int d = 0;
            for (; t != null; t = t.parent) d++;
            return d;
        }

        void Awake()
        {
            // やり直しで戻る位置（シーンに置いた場所）。
            _homePosition = transform.position;
            _homeRotation = transform.rotation;
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            _freeze = new TinkerTinker.Combat.AnimatorFreeze(_animator);
            if (_lockOnTarget == null) _lockOnTarget = GetComponentInChildren<LockOnTarget>();
            if (_launcher == null) _launcher = GetComponent<BossProjectileLauncher>();
            if (_targetMask.value == 0) _targetMask = LayerMask.GetMask("Hurtbox");
            // 地面判定から自分の Hurtbox レイヤーを外す（自分の体に乗り上げないように）。
            _groundMask &= ~LayerMask.GetMask("Hurtbox");
            // ルートモーションは使わない（移動はスクリプト。アニメはその場で動く）。
            if (_animator != null) _animator.applyRootMotion = false;

            _packFx = gameObject.AddComponent<BossPackFx>();
            // 部品が未配線ならブレスの部品を借りる（ブレスは前から CombatSystems に配線済み）。
            if (_impactLayers == null)
                foreach (var b in GetComponentsInChildren<BossBreath>(true)) { if (b.Layers != null) { _impactLayers = b.Layers; break; } }
            if (_groundMarks == null && _impactLayers != null) _groundMarks = _impactLayers.Marks;
            _packFx.Configure(_displayName, _impactLayers, _groundMarks);
            if (_launcher != null) _launcher.SetPackFx(_packFx);
            _telegraph = BossTelegraphFx.AttachFor(this, _displayName);
            _breaths = GetComponentsInChildren<BossBreath>(true);
            foreach (var breath in _breaths) breath.SetPackFx(_packFx);
            _hitboxes = GetComponentsInChildren<AttackHitbox>(true);
            _hurtboxes = GetComponentsInChildren<Hurtbox>(true);
            _renderers = GetComponentsInChildren<Renderer>(true);
        }

        int Hash(string stateName)
        {
            if (!_stateHashes.TryGetValue(stateName, out int h))
            {
                h = Animator.StringToHash(stateName);
                _stateHashes[stateName] = h;
            }
            return h;
        }

        public void PlayAnimation(string stateName, float fade)
        {
            if (_animator == null || string.IsNullOrEmpty(stateName)) return;
            // 同じステートへのクロスフェードでも最初(0)から再生し直す（同じ技を続けて出す場合）。
            // fade は動作ごとに Model が決める（旋回の終わりは 0＝同じ姿勢のまま即切り替え）。負なら Inspector の既定値。
            float f = fade >= 0f ? fade : _crossFade;
            // 倒れている間のステートは「倒れ込みの最後の姿勢で止める」作り（カニ・ヘビ：同じクリップを速度 0・cycleOffset 0.99）。
            // 開始位置を 0 で渡すと cycleOffset が上書きされて最初のコマ＝立った姿勢で止まり、「ダウンしてすぐ直立して固まる」になった（2026-11-05）。
            // → 倒れている間だけ、開始位置を最後の姿勢（0.99）で明示して始める。ループするクリップ（竜・機騎士）でも、終わり際から回り始めるだけで見た目は同じ。
            if (stateName == BossModel.AnimKnockLoop)
            {
                _animator.CrossFade(Hash(stateName), 0.15f, 0, 0.99f); // 移る長さは今のステートに対する割合（倒れ込み 1.2 秒の 15%≒0.18 秒）
                return;
            }
            _animator.CrossFadeInFixedTime(Hash(stateName), f, 0, 0f);
        }

        [Header("ブレス")]
        [Tooltip("ブレスの見た目と当たり判定の先端を動かす部品（無ければブレスは出ない）")]
        [SerializeField] BossBreath _breath;

        public float BodyScale => transform.lossyScale.x;

        public void SetBreathAim(Vector3 target, float weight)
        {
            if (_breath != null) _breath.SetAim(target, weight);
        }

        public Vector3 GetPartPosition(string part)
        {
            if (_hitboxes != null)
            {
                foreach (var h in _hitboxes) if (h != null && h.PartName == part) return h.TipPosition;
            }
            return transform.position;
        }

        public Transform GetPartTransform(string part)
        {
            if (_hitboxes != null)
            {
                foreach (var h in _hitboxes) if (h != null && h.PartName == part) return h.transform;
            }
            return transform;
        }

        public void RotateBy(float degrees)
        {
            transform.rotation = Quaternion.Euler(0f, degrees, 0f) * transform.rotation;
        }

        [Header("崖・海（第 5 章の機騎士）")]
        [Tooltip("ON なら、進む先の地面がいまの地面より 2.5m 以上低い（崖・海）時はそちらへ進まない。群島の要塞で機騎士が海へ落ちて追いかけないように")]
        [SerializeField] bool _avoidCliffs;

        /// <summary>
        /// 水平に delta だけ進んだ先（足 1.2m 先まで見る）の地面が、いまの地面より 2.5m 以上低ければ true（崖・海）。
        /// _avoidCliffs が OFF（ほかのボス）なら常に false。地面が無い（光線が当たらない）先も崖と見なす。
        /// </summary>
        bool CliffAhead(Vector3 delta)
        {
            if (!_avoidCliffs) return false;
            Vector3 p = transform.position;
            Vector3 flat = new Vector3(delta.x, 0f, delta.z);
            if (flat.sqrMagnitude < 1e-8f) return false;
            Vector3 next = p + delta + flat.normalized * 1.2f;
            if (!Physics.Raycast(new Vector3(p.x, p.y + 30f, p.z), Vector3.down, out RaycastHit here, 80f, _groundMask, QueryTriggerInteraction.Ignore)) return false;
            if (!Physics.Raycast(new Vector3(next.x, p.y + 30f, next.z), Vector3.down, out RaycastHit ahead, 80f, _groundMask, QueryTriggerInteraction.Ignore)) return true;
            return ahead.point.y < here.point.y - 2.5f;
        }

        public void MoveRight(float distance)
        {
            if (Mathf.Abs(distance) < 1e-5f) return;
            Vector3 delta = transform.right * distance;
            if (CliffAhead(delta)) return;
            transform.position += delta;
        }

        public float GetNormalizedTime(string stateName)
        {
            if (_animator == null) return -1f;
            if (_animator.IsInTransition(0)) return -1f;
            var info = _animator.GetCurrentAnimatorStateInfo(0);
            return info.shortNameHash == Hash(stateName) ? info.normalizedTime : -1f;
        }

        public void SetAnimationSpeed(float speed)
        {
            if (_freeze != null) _freeze.SetBaseSpeed(speed);
            else if (_animator != null) _animator.speed = speed;
        }

        public void MoveForward(float distance)
        {
            if (Mathf.Abs(distance) < 1e-5f) return;
            // 水平に進むだけ。高さは毎フレームの ApplyAltitude が地面＋飛行高度に合わせる。
            Vector3 delta = transform.forward * distance;
            if (CliffAhead(delta)) return; // 崖・海へは進まない（機騎士テンペスタ。ほかのボスは _avoidCliffs OFF）
            transform.position += delta;
        }

        public void ApplyAltitude(float altitude)
        {
            Vector3 pos = transform.position;
            // 地面の高さに合わせる：十分上から下へ Raycast（丘の上り下りに追従。飛行中は自分が高い所にいるので 30m 上から）。
            if (Physics.Raycast(new Vector3(pos.x, pos.y + 30f, pos.z), Vector3.down, out RaycastHit hit, 80f, _groundMask, QueryTriggerInteraction.Ignore))
            {
                pos.y = hit.point.y + altitude;
                transform.position = pos;
            }
        }

        [Header("電撃の輪（カニ）")]
        [Tooltip("電撃の輪の見た目（無ければ判定だけ）")]
        [SerializeField] ElectricRingFx _electricRingFx;

        public void PlayElectricRing(Vector3 center, float speed, float maxRadius, float width)
        {
            if (_electricRingFx != null) _electricRingFx.Play(center, speed, maxRadius, width);
        }

        public Vector3 MuzzlePosition => _muzzle != null ? _muzzle.position : transform.position + Vector3.up * 3f;

        public Vector3 SnapToGround(Vector3 point) => _launcher != null ? _launcher.SnapToGround(point) : point;

        public void FireProjectile(Vector3 from, Vector3 to, float speed, float radius, System.Action<Vector3> onImpact)
        {
            if (_launcher != null) _launcher.Fire(from, to, speed, radius, onImpact);
            else onImpact?.Invoke(to); // 見た目の部品が無くても判定だけは行う
        }

        public void PlayBlast(Vector3 center, float radius, bool flat)
        {
            if (!_packFx.Play(BossFxEvent.GroundImpact, center, transform.rotation, radius))
                _launcher?.PlayBlast(center, radius, flat);
        }

        /// <summary>潮柱の予告（地面の水色の円が seconds 秒で塗られる）と、噴き上がった水の柱の広がり。</summary>
        public void ShowGeyserWarning(Vector3 center, float radius, float seconds)
        {
            if (_launcher != null) _launcher.ShowWarning(center, radius, seconds, GeyserWarningColor);
        }

        public void PlayGeyser(Vector3 center, float radius)
        {
            if (!_packFx.Play(BossFxEvent.Geyser, center, Quaternion.identity, radius))
                _launcher?.PlayBlast(center, radius, false, GeyserColor);
        }

        /// <summary>節目の空間演出だけを担当する。音・揺れ・スローは従来どおりイベント側で再生する。</summary>
        public bool PlayPackCue(BossCueKind kind, Vector3 position)
        {
            if (_packFx == null || !_packFx.Ready) return false;
            switch (kind)
            {
                case BossCueKind.Roar: return _packFx.Play(BossFxEvent.Roar, position, transform.rotation, BodyScale);
                case BossCueKind.PhaseShift: return _packFx.Play(BossFxEvent.PhaseShift, Position, transform.rotation, BodyScale);
                case BossCueKind.Knockdown: return _packFx.Play(BossFxEvent.Knockdown, position, transform.rotation, BodyScale);
                case BossCueKind.Defeated: return _packFx.Play(BossFxEvent.Defeated, position, transform.rotation, BodyScale);
                case BossCueKind.Telegraph: return _packFx.Play(BossFxEvent.Telegraph, position, transform.rotation);
                case BossCueKind.Glint: return _packFx.Play(BossFxEvent.Glint, position, transform.rotation);
                // Stomp / LandingImpact は PlayBlast に加えて CombatVfxDirector の二重衝撃波リングも必ず同時発火させ、「ドカン！」の迫力を出す。
                case BossCueKind.Stomp:
                case BossCueKind.LandingImpact:
                    return false;
                // Geyser（潮柱・地走り）は PlayGeyser の地面火花・煙に加えて、CombatVfxDirector の水柱（PlaySmallPillar）も必ず出す。
                case BossCueKind.Geyser: return false;
                default: return false;
            }
        }

        [Header("地面から噴く柱（港の武将＝潮柱・平原の武将＝紅蓮の地走り）")]
        [ColorUsage(true, true)]
        [Tooltip("柱が噴いた時の広がりと光の色")]
        [SerializeField] Color _geyserColor = new Color(0.8f, 2.2f, 3.0f, 1f);
        [ColorUsage(true, true)]
        [Tooltip("予告の円の色。明るすぎると Bloom で白くぼやけ、円に見えなかった（2026-10-06）")]
        [SerializeField] Color _geyserWarningColor = new Color(0.25f, 0.7f, 1.1f, 1f);
        public Color GeyserColor => _geyserColor;
        Color GeyserWarningColor => _geyserWarningColor;

        [Header("親衛隊（港の武将）")]
        [Tooltip("第 2 形態の咆哮で呼ぶ部隊（合図で出る GruntSquad）。空なら呼ばない")]
        [SerializeField] TinkerTinker.Grunt.GruntSquad _phaseSquad;
        public TinkerTinker.Grunt.GruntSquad PhaseSquad => _phaseSquad;
        public void SetPhaseSquad(TinkerTinker.Grunt.GruntSquad squad) => _phaseSquad = squad;

        public void QueryBlast(Vector3 center, float radius, List<BladeHitCandidate> results)
        {
            results.Clear();
            AreaBlast.Query(center, radius, _targetMask, transform, results);
        }

        public void TurnTowards(Vector3 target, float maxDegrees)
        {
            Vector3 dir = target - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f || maxDegrees <= 0f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), maxDegrees);
        }

        public void SweepAttack(IReadOnlyList<BossHitWindow> activeHits, List<BladeHitCandidate> results)
        {
            results.Clear();
            if (_hitboxes == null) return;
            // 全部位を毎フレーム Sweep する（無効な部位も位置を記録し続ける＝区間の開き始めに古い位置と補間しない）。
            foreach (var hitbox in _hitboxes)
            {
                bool active = false;
                for (int i = 0; i < activeHits.Count; i++)
                {
                    if (activeHits[i].Part == hitbox.PartName) { active = true; break; }
                }
                // 部位ごとの区間の立ち上がりで一度だけ出す。ブレスは専用の口元演出を使う。
                bool replace = _packFx.Ready && hitbox.PartName != "Breath";
                if (replace && active && !hitbox.IsActive)
                    _packFx.Play(BossFxEvent.Slash, hitbox.TipPosition, transform.rotation, BodyScale);
                hitbox.Sweep(active, _targetMask, transform, results, replace);
            }
        }

        public void GetBody(out Vector3 a, out Vector3 b, out float radius)
        {
            a = transform.TransformPoint(_bodyStart);
            b = transform.TransformPoint(_bodyEnd);
            radius = _bodyRadius;
        }

        void OnDrawGizmosSelected()
        {
            // 押し合いの胴体カプセルを表示（選択中のみ）。調整の目安に。
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.8f);
            Vector3 a = transform.TransformPoint(_bodyStart);
            Vector3 b = transform.TransformPoint(_bodyEnd);
            Gizmos.DrawWireSphere(a, _bodyRadius);
            Gizmos.DrawWireSphere(b, _bodyRadius);
            Gizmos.DrawLine(a, b);
        }

        public void BindHittable(IHittable owner)
        {
            if (_hurtboxes == null) return;
            foreach (var hurtbox in _hurtboxes) hurtbox.Bind(owner);
        }

        public void ClampInside(Vector3 center, float radius)
        {
            Vector3 pos = transform.position;
            Vector3 offset = pos - center;
            offset.y = 0f;
            if (offset.sqrMagnitude <= radius * radius) return;
            Vector3 clamped = center + offset.normalized * radius;
            transform.position = new Vector3(clamped.x, pos.y, clamped.z);
        }

        public void SetVisible(bool visible)
        {
            if (_visible == visible) return;
            _visible = visible;
            // 描画だけ切る（GameObject は生かす＝Animator・スコープ・Presenter は動き続ける）。
            foreach (var r in _renderers) if (r != null) r.enabled = visible;
            // 食らい判定も切る（見えないボスに剣やロックオンが当たらないように）。
            foreach (var h in _hurtboxes)
            {
                // 壊した部位の食らい判定は切ったまま。
                if (h != null && !_brokenHurtboxes.Contains(h) && h.TryGetComponent(out Collider col)) col.enabled = visible;
            }
        }

        public void Warp(Vector3 position, Vector3 lookAt)
        {
            position = SnapToGround(position);
            Vector3 d = lookAt - position;
            d.y = 0f;
            transform.SetPositionAndRotation(position, d.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(d) : transform.rotation);
        }

        public void SetTargetable(bool targetable)
        {
            if (_lockOnTarget != null) _lockOnTarget.IsTargetable = targetable;
        }
    }
}

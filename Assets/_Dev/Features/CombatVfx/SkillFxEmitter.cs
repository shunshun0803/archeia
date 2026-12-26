using System.Collections.Generic;
using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.CombatVfx
{
    /// <summary>
    /// プレイヤーのスキルの見た目（衝撃波の輪・三日月の斬撃・飛ぶ斬撃・光の柱）を出す部品。
    /// シーンの CombatSystems に付け、CombatVfxConfig から参照させる。CombatVfxDirector が SkillCue を受けて Play を呼ぶ。
    ///
    /// 【作り】Quad にシェーダー Tinker/SkillFx（UV から数式で形を作る加算）を貼り、_Mode で形を切り替える。
    /// 大きさ・位置・透明度は毎フレームここで動かす（パーティクルや VFX Graph を使わない＝数値だけで調整でき、軽い）。
    /// Quad は使い回す（プール）。実時間で進める＝ヒットストップ中も光だけは広がる（インパクトの瞬間が止まって見えない）。
    /// </summary>
    public sealed class SkillFxEmitter : MonoBehaviour
    {
        [Tooltip("Tinker/SkillFx のマテリアル")]
        [SerializeField] Material _material;

        [ColorUsage(true, true)]
        [SerializeField] Color _color = new Color(0.5f, 2.0f, 3.2f, 1f);   // シアン（遺跡の光と同じ系統）

        [ColorUsage(true, true)]
        [SerializeField] Color _coreColor = new Color(2.5f, 3f, 3.2f, 1f);  // 芯は白っぽく

        [Tooltip("無双乱舞の芯の色（無双ゲージの金色）")]
        [ColorUsage(true, true)]
        [SerializeField] Color _ultimateCoreColor = new Color(4f, 2.8f, 1.1f, 1f);

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int ProgressId = Shader.PropertyToID("_Progress");
        static readonly int ModeId = Shader.PropertyToID("_Mode");

        const float ModeRing = 0f;
        const float ModeCrescent = 1f;
        const float ModePillar = 2f;
        const float ModeRune = 3f;

        enum Motion { Ring, Crescent, Wave, Pillar, Rune }

        sealed class Item
        {
            public GameObject Go;
            public MeshRenderer Renderer;
            public Motion Motion;
            public Vector3 Origin;
            public Vector3 Direction;
            public Quaternion Rotation;
            public Vector3 Scale;
            public float Speed;
            public float Elapsed;
            public float Lifetime;
            public bool Ultimate;
            public bool Active;
        }

        readonly List<Item> _items = new();
        MaterialPropertyBlock _mpb;
        Transform _poolRoot;

        /// <summary>スキル・撃破の光を画面から隠す・戻す（ムービー用。理由は HitFlashEmitter.SetHidden と同じ）。</summary>
        public void SetHidden(bool hidden)
        {
            if (_poolRoot != null) _poolRoot.gameObject.SetActive(!hidden);
        }

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            // シーン直下に置く（プレイヤーに付いて動かないように）。
            _poolRoot = new GameObject("SkillFxPool").transform;
        }

        void OnDestroy()
        {
            if (_poolRoot != null) Destroy(_poolRoot.gameObject);
        }

        /// <summary>スキルの一撃の見た目を出す。</summary>
        public void Play(in SkillCue cue)
        {
            _nextTint = cue.Tint;
            Vector3 dir = cue.Direction;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            Vector3 ground = Ground(cue.Position);
            float size = cue.Ultimate ? 1.25f : 1f;

            switch (cue.Kind)
            {
                case SkillFxKind.Shockwave:
                    // 地面の輪を 2 重に（速い細い輪＋遅れて広がる太い輪）。
                    // 草（高さ 0.3m 前後）に埋もれないよう、少し浮かせる。
                    SpawnRing(ground + Vector3.up * 0.35f, cue.Radius * 1.1f, 0.45f, cue.Ultimate);
                    SpawnRing(ground + Vector3.up * 0.3f, cue.Radius * 0.8f, 0.7f, cue.Ultimate);
                    break;

                case SkillFxKind.Spin:
                    // 回転斬り：腰の高さに水平の輪がさっと広がる。
                    SpawnRing(ground + Vector3.up * 1.0f, cue.Radius, 0.25f, cue.Ultimate);
                    break;

                case SkillFxKind.SlashFan:
                    // 前方の大きな弧（その場で光って消える）。斜めに傾けて袈裟斬りらしく。
                    SpawnCrescent(ground + Vector3.up * 1.1f + dir * cue.Radius * 0.3f, dir, -55f,
                                  new Vector3(cue.Radius * 2.2f, cue.Radius * 1.3f, 1f) * size, 0f, 0.28f, cue.Ultimate);
                    break;

                case SkillFxKind.SlashWave:
                {
                    // 飛ぶ斬撃：三日月を 2 枚（逆向きに傾けて X 字に）重ね、当たり判定と同じ速さで飛ばす。
                    float life = cue.Speed > 0.1f ? cue.Distance / cue.Speed : 0.5f;
                    var scale = new Vector3(cue.Radius * 2.8f, cue.Radius * 1.6f, 1f) * size;
                    SpawnCrescent(ground + Vector3.up * 1.3f, dir, 25f, scale, cue.Speed, life, cue.Ultimate);
                    SpawnCrescent(ground + Vector3.up * 1.3f, dir, -25f, scale * 0.8f, cue.Speed, life, cue.Ultimate);
                    break;
                }

                case SkillFxKind.Pillar:
                    SpawnPillar(ground, 2.8f * size, 16f, 1.1f, cue.Ultimate);
                    SpawnRing(ground + Vector3.up * 0.35f, cue.Radius * 1.2f, 0.6f, cue.Ultimate);
                    break;

                case SkillFxKind.Finale:
                    SpawnPillar(ground, 4.5f * size, 22f, 1.3f, cue.Ultimate);
                    SpawnRing(ground + Vector3.up * 0.35f, cue.Radius * 1.1f, 0.55f, cue.Ultimate);
                    SpawnRing(ground + Vector3.up * 0.3f, cue.Radius * 0.9f, 0.9f, cue.Ultimate);
                    SpawnRing(ground + Vector3.up * 1.2f, cue.Radius * 0.7f, 0.35f, cue.Ultimate);
                    break;
            }
            _nextTint = null;
        }

        /// <summary>
        /// 1 振りの薙ぎ払いの弧：当たる範囲いっぱいの三日月の光を、振りの傾きで一瞬出す（無双の大きな斬撃）。
        /// 大きさは範囲の半径から決める（範囲を広げれば光も大きくなる）。
        /// </summary>
        public void PlaySwingArc(in SwingArc arc)
        {
            Vector3 dir = arc.Direction;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            float k = arc.Heavy ? 1.15f : 1f;
            // 三日月の中心を範囲の少し前に置き、幅は直径いっぱい＝光の端が範囲の端に届く。
            Vector3 center = arc.Position + Vector3.up * arc.Height + dir * (arc.Radius * 0.35f);
            var scale = new Vector3(arc.Radius * 2.1f, arc.Radius * 1.05f, 1f) * k;
            SpawnCrescent(center, dir, arc.Roll, scale, 0f, arc.Heavy ? 0.26f : 0.18f, false, overlay: true);
        }

        /// <summary>足元の紋様（スキル・無双乱舞の間、地面でゆっくり回る光の魔法陣）。</summary>
        public void PlayRune(Vector3 center, float radius, float lifetime, bool ultimate)
        {
            var it = Get();
            it.Motion = Motion.Rune;
            it.Origin = Ground(center) + Vector3.up * 0.32f; // 草に埋もれないよう少し浮かせる
            it.Rotation = Quaternion.Euler(90f, 0f, 0f);
            it.Scale = Vector3.one * (radius * 2f / 0.95f);
            Begin(it, lifetime, ultimate, ModeRune);
        }

        /// <summary>細い光の柱（雑魚の撃破など）。</summary>
        public void PlaySmallPillar(Vector3 ground, float width, float height, float lifetime)
        {
            SpawnPillar(Ground(ground), width, height, lifetime, false);
        }

        /// <summary>色を指定した細い光の柱（ボスの潮柱・紅蓮の地走り）。</summary>
        public void PlaySmallPillar(Vector3 ground, float width, float height, float lifetime, Color tint)
        {
            _nextTint = tint;
            SpawnPillar(Ground(ground), width, height, lifetime, false);
            _nextTint = null;
        }

        Color? _nextTint; // 次に始める物の色（null なら既定の色）

        /// <summary>
        /// 重い一撃（締め・ダッシュ攻撃・致命の反撃）の当たり：足元に衝撃波の輪、当たった方向へ三日月の光。
        /// </summary>
        public void PlayHeavyImpact(Vector3 point, Vector3 dir, float size)
        {
            dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            Vector3 g = Ground(point);
            SpawnRing(g + Vector3.up * 0.35f, 2.8f * size, 0.4f, false);
            SpawnCrescent(point, dir, Random.Range(-60f, 60f), new Vector3(3.2f, 1.9f, 1f) * size, 0f, 0.22f, false);
        }

        void SpawnRing(Vector3 center, float radius, float lifetime, bool ultimate)
        {
            var it = Get();
            it.Motion = Motion.Ring;
            it.Origin = center;
            it.Rotation = Quaternion.Euler(90f, 0f, 0f); // Quad を寝かせて上向きに
            // シェーダーの輪は _Progress=1 で UV 半径 0.95 まで広がる → Quad の一辺 = 半径 × 2 / 0.95。
            it.Scale = Vector3.one * (radius * 2f / 0.95f);
            Begin(it, lifetime, ultimate, ModeRing);
        }

        /// <param name="overlay">地面や体に隠れずに手前へ描く（振りの光。傾けると下半分が地面に埋まって切れて見えた）。</param>
        void SpawnCrescent(Vector3 center, Vector3 dir, float rollDegrees, Vector3 scale, float speed, float lifetime, bool ultimate,
                           bool overlay = false)
        {
            var it = Get();
            it.Renderer.sharedMaterial = overlay ? OverlayMaterial : _material;
            it.Motion = speed > 0f ? Motion.Wave : Motion.Crescent;
            it.Origin = center;
            it.Direction = dir;
            it.Speed = speed;
            // 面を進行方向へ向けて立てる（弧は上へ膨らむ ∩ 形）。そこから進行方向まわりに傾ける。
            // 【なぜ立てるか】寝かせた（面が水平の）三日月は、後ろ上から見る三人称カメラだと面の真横になり、細い線にしか見えなかった。
            it.Rotation = Quaternion.AngleAxis(rollDegrees, dir) * Quaternion.LookRotation(dir, Vector3.up);
            it.Scale = scale;
            Begin(it, lifetime, ultimate, ModeCrescent);
        }

        void SpawnPillar(Vector3 ground, float width, float height, float lifetime, bool ultimate)
        {
            // 十字に 2 枚立てる（どの角度から見ても柱に見える）。
            for (int i = 0; i < 2; i++)
            {
                var it = Get();
                it.Motion = Motion.Pillar;
                it.Origin = ground + Vector3.up * (height * 0.5f);
                it.Rotation = Quaternion.Euler(0f, i * 90f, 0f);
                it.Scale = new Vector3(width, height, 1f);
                Begin(it, lifetime, ultimate, ModePillar);
            }
        }

        void Begin(Item it, float lifetime, bool ultimate, float mode)
        {
            it.Elapsed = 0f;
            it.Lifetime = Mathf.Max(0.05f, lifetime);
            it.Ultimate = ultimate;
            it.Active = true;
            it.Go.transform.SetPositionAndRotation(it.Origin, it.Rotation);
            it.Go.transform.localScale = it.Scale;
            it.Go.SetActive(true);
            it.Renderer.GetPropertyBlock(_mpb);
            _mpb.SetFloat(ModeId, mode);
            _mpb.SetColor(ColorId, _nextTint ?? _color);
            _mpb.SetColor(CoreColorId, ultimate ? _ultimateCoreColor : _coreColor);
            it.Renderer.SetPropertyBlock(_mpb);
            Apply(it, 0f);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            foreach (var it in _items)
            {
                if (!it.Active) continue;
                it.Elapsed += dt;
                float n = Mathf.Clamp01(it.Elapsed / it.Lifetime);
                Apply(it, n);
                if (n >= 1f)
                {
                    it.Active = false;
                    it.Go.SetActive(false);
                }
            }
        }

        void Apply(Item it, float n)
        {
            float alpha;
            float progress;
            switch (it.Motion)
            {
                case Motion.Ring:
                    // 素早く広がって止まる（ease-out）、薄れながら消える。
                    progress = 1f - Mathf.Pow(1f - n, 3f);
                    alpha = (1f - n) * (1f - n);
                    break;
                case Motion.Wave:
                    // 飛ぶ斬撃：一定速度で進み、最後の 3 割で消える。出だしは一瞬で現れる。
                    it.Go.transform.position = it.Origin + it.Direction * (it.Speed * it.Elapsed);
                    progress = n;
                    alpha = Mathf.Clamp01(n * 12f) * Mathf.Clamp01((1f - n) / 0.3f);
                    break;
                case Motion.Rune:
                    // 紋様：すっと現れて（最初の 1 割）、回りながら残り、最後の 2 割で消える。少しずつ広がる。
                    progress = n;
                    alpha = Mathf.Clamp01(n * 10f) * Mathf.Clamp01((1f - n) / 0.2f);
                    it.Go.transform.localScale = it.Scale * (0.9f + 0.1f * Mathf.Clamp01(n * 4f));
                    break;
                case Motion.Pillar:
                    // 柱：一瞬で立ち上がり（縦に伸びる）、細りながら消える。
                    progress = n;
                    float grow = Mathf.Clamp01(n * 6f);
                    it.Go.transform.localScale = new Vector3(it.Scale.x * (1f - 0.6f * n), it.Scale.y * grow, 1f);
                    it.Go.transform.position = it.Origin + Vector3.down * (it.Scale.y * 0.5f * (1f - grow));
                    alpha = 1f - n * n;
                    break;
                default:
                    // その場の斬撃：少し膨らみながら消える。
                    progress = n;
                    it.Go.transform.localScale = it.Scale * (1f + 0.25f * n);
                    alpha = (1f - n) * (1f - n);
                    break;
            }
            it.Renderer.GetPropertyBlock(_mpb);
            _mpb.SetFloat(AlphaId, alpha);
            _mpb.SetFloat(ProgressId, progress);
            it.Renderer.SetPropertyBlock(_mpb);
        }

        Material _overlayMaterial;

        /// <summary>奥行きを無視して手前に描く複製マテリアル（ZTest Always）。最初に使う時に作る。</summary>
        Material OverlayMaterial
        {
            get
            {
                if (_overlayMaterial == null && _material != null)
                {
                    _overlayMaterial = new Material(_material) { name = _material.name + " (Overlay)" };
                    _overlayMaterial.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
                }
                return _overlayMaterial != null ? _overlayMaterial : _material;
            }
        }

        Item Get()
        {
            foreach (var it in _items)
            {
                if (it.Active) continue;
                it.Renderer.sharedMaterial = _material; // 前に振りの光（手前に描くマテリアル）で使っていても、既定に戻す
                return it;
            }
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "SkillFx";
            // 見た目だけなので Collider は要らない（Raycast に引っかからないよう先に無効化してから消す）。
            var col = go.GetComponent<Collider>();
            col.enabled = false;
            Destroy(col);
            go.transform.SetParent(_poolRoot, false);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = _material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.SetActive(false);
            var item = new Item { Go = go, Renderer = r };
            _items.Add(item);
            return item;
        }

        static Vector3 Ground(Vector3 p)
        {
            var t = Terrain.activeTerrain;
            if (t != null) p.y = t.SampleHeight(p) + t.GetPosition().y;
            return p;
        }
    }
}

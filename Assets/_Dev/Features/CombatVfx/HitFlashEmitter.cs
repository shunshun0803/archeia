using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.CombatVfx
{
    /// <summary>
    /// 攻撃が当たった点に「閃光」を出す部品（VFX Graph のヒットスパークに重ねる、コード駆動の派手な光）。
    ///
    /// 【1 ヒットで 3 枚】カメラ正対の Quad を 3 枚重ねる（シェーダー Unlit/HitFlash の形を切り替える）。
    ///  ・斬撃の筋: 横長の光。段ごとに傾きを変え（袈裟・逆袈裟・横・縦）、刃が走った向きっぽく見せる
    ///  ・光芒   : 中心の「ピカッ」。一瞬で最大になって消える
    ///  ・輪     : 衝撃波。広がりながら薄くなる
    /// 大きさは「一瞬で最大近くまで膨らみ、あとは少しだけ広がる」ease-out、透明度は (1-t)^2 で消す。
    ///
    /// 【実時間で動かす】ヒットストップ（timeScale を落とす）中も閃光は進める。止まった世界で光だけが走ると
    /// 「当たった瞬間」が強調される（格闘ゲームやゼンゼロのインパクトフレームと同じ考え方）。
    ///
    /// 【使い回し】Quad はプールして再利用（毎ヒット Instantiate しない）。色・透明度・形は MaterialPropertyBlock。
    /// </summary>
    public sealed class HitFlashEmitter : MonoBehaviour
    {
        [Tooltip("Unlit/HitFlash のマテリアル")]
        [SerializeField] Material _material;

        [ColorUsage(true, true)]
        [SerializeField] Color _color = new Color(3.2f, 2.2f, 1.1f, 1f);

        [Header("大きさ(m)・寿命(秒)")]
        [SerializeField] float _streakLength = 3.2f;
        [SerializeField] float _streakWidth = 0.9f;
        [SerializeField] float _streakLifetime = 0.2f;
        [SerializeField] float _flareSize = 2.2f;
        [SerializeField] float _flareLifetime = 0.14f;
        [SerializeField] float _ringSize = 3.0f;
        [SerializeField] float _ringLifetime = 0.3f;

        [Tooltip("1 振りで 2 体目以降に当たった時の大きさの倍率（群れを斬ったときに画面が光で埋まらないように）")]
        [SerializeField] float _followUpScale = 0.6f;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int ShapeId = Shader.PropertyToID("_Shape");

        // 段ごとの斬撃の筋の傾き(度)。1=袈裟 / 2=逆袈裟 / 3=横 / 4=縦。0 番はスキル等の既定。
        static readonly float[] StepAngles = { 20f, -35f, 35f, 5f, 80f };

        enum Shape { Streak = 0, Flare = 1, Ring = 2 }

        sealed class Quad
        {
            public GameObject Go;
            public MeshRenderer Renderer;
            public Shape Shape;
            public Vector3 Position;
            public float Roll;        // 画面内の回転（度）
            public Vector2 Size;      // 最大の大きさ（幅, 高さ）
            public float Age;
            public float Lifetime;
            public bool Active;
            public Color Color;
        }

        readonly List<Quad> _quads = new();
        MaterialPropertyBlock _mpb;
        Transform _poolRoot;
        Camera _camera;

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _poolRoot = new GameObject("HitFlashPool").transform;
            // 大きな光芒に合わせて一瞬灯す点光源（影なし・上限 4）。見た目の閃光が周りを照らす。
            _flashLights = _poolRoot.gameObject.AddComponent<FlashLightPool>();
        }

        FlashLightPool _flashLights;

        /// <summary>閃光を画面から隠す・戻す（ムービー用）。閃光は地形を透けて見えるので、遠くの戦いの光がムービーに映り込んだ。</summary>
        public void SetHidden(bool hidden)
        {
            if (_poolRoot != null) _poolRoot.gameObject.SetActive(!hidden);
        }

        /// <summary>点光源だけを灯す（スキル演出用。形の閃光は出さない）。</summary>
        public void FlashLight(Vector3 point, Color color, float size, float seconds) => _flashLights?.Flash(point, color, size, seconds);
        /// <summary>この大きさ以上の光芒だけ光を灯す（小さな火花ごとにライトを出さない）。</summary>
        const float LightMinSize = 2.4f;

        void OnDestroy()
        {
            if (_poolRoot != null) Destroy(_poolRoot.gameObject);
        }

        /// <summary>
        /// 当たった点に閃光を出す。step = 攻撃の段（筋の傾き）、firstInSwing = その振りで最初の当たりか（2 体目以降は小さく）。
        /// </summary>
        public void Play(Vector3 point, int step, bool firstInSwing) => Play(point, step, firstInSwing, BuildTint.Apply(_color, _buildTint, _buildTintAmount), 1f);

        // ビルドの共鳴の色（BuildVisuals が書く）。主人公の通常の打撃の閃光だけに効く（ボス・特別な合図の色はそのまま）。
        Color _buildTint = Color.white;
        float _buildTintAmount;

        /// <summary>ビルドの共鳴の色と寄せる割合を設定する（0 で元の色）。</summary>
        public void SetBuildTint(Color tint, float amount) { _buildTint = tint; _buildTintAmount = Mathf.Clamp01(amount); }


        /// <summary>色と大きさの倍率を指定して閃光を出す（ボスの攻撃がプレイヤーに当たった時は赤く大きく、など）。</summary>
        public void Play(Vector3 point, int step, bool firstInSwing, Color color, float sizeScale)
        {
            if (_material == null) return;
            _spawnColor = color;
            // ボスの攻撃が当たった時など、大きく強調した閃光にも一瞬の光を添える。
            if (sizeScale >= 1.25f && firstInSwing && _flashLights != null) _flashLights.Flash(point, color, 3f * sizeScale, 0.25f);
            float scale = (firstInSwing ? 1f : _followUpScale) * sizeScale;
            float roll = StepAngles[Mathf.Clamp(step, 0, StepAngles.Length - 1)] + Random.Range(-10f, 10f);

            Spawn(Shape.Streak, point, roll, new Vector2(_streakLength, _streakWidth) * scale, _streakLifetime);
            // 2 本目の筋を斜めに交差させる（十字の斬り痕＝一撃の重さ）。群れの 2 体目以降は 1 本だけ。
            if (firstInSwing)
            {
                Spawn(Shape.Streak, point, roll + Random.Range(55f, 80f), new Vector2(_streakLength * 0.75f, _streakWidth * 0.7f) * scale, _streakLifetime * 0.85f);
            }
            Spawn(Shape.Flare, point, Random.Range(0f, 45f), Vector2.one * _flareSize * scale, _flareLifetime);
            if (firstInSwing) Spawn(Shape.Ring, point, 0f, Vector2.one * _ringSize * sizeScale, _ringLifetime);
        }

        /// <summary>光芒だけを出す（ボスの目が光る予告など）。</summary>
        public void PlayFlare(Vector3 point, Color color, float size, float lifetime)
        {
            if (_material == null) return;
            _spawnColor = color;
            Spawn(Shape.Flare, point, Random.Range(0f, 45f), Vector2.one * size, lifetime);
            if (size >= LightMinSize && _flashLights != null) _flashLights.Flash(point, color, size, lifetime);
        }


        /// <summary>輪（衝撃波）だけを出す。盾での打撃のような鈍い衝撃に使う（斬撃の筋は出さない）。</summary>
        public void PlayRing(Vector3 point, Color color, float size, float lifetime)
        {
            if (_material == null) return;
            _spawnColor = color;
            Spawn(Shape.Ring, point, 0f, Vector2.one * size, lifetime);
        }
        Color _spawnColor;

        void Spawn(Shape shape, Vector3 position, float roll, Vector2 size, float lifetime)
        {
            Quad q = null;
            foreach (var x in _quads) if (!x.Active) { q = x; break; }
            if (q == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = "HitFlash";
                var col = go.GetComponent<Collider>();
                col.enabled = false;
                Destroy(col);
                go.transform.SetParent(_poolRoot, false);
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = _material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                q = new Quad { Go = go, Renderer = r };
                _quads.Add(q);
            }
            q.Shape = shape;
            q.Position = position;
            q.Roll = roll;
            q.Size = size;
            q.Age = 0f;
            q.Lifetime = Mathf.Max(0.01f, lifetime);
            q.Color = _spawnColor;
            q.Active = true;
            q.Go.SetActive(true);
            UpdateQuad(q);
        }

        // カメラの向きが確定した後で正対させる。
        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            foreach (var q in _quads)
            {
                if (!q.Active) continue;
                q.Age += dt;
                if (q.Age >= q.Lifetime)
                {
                    q.Active = false;
                    q.Go.SetActive(false);
                    continue;
                }
                UpdateQuad(q);
            }
        }

        void UpdateQuad(Quad q)
        {
            if (_camera == null) _camera = Camera.main;
            float t = q.Age / q.Lifetime;

            // 大きさ：筋・光芒は最初の 25% で一気に伸び、輪は最後まで広がり続ける。
            float grow = q.Shape == Shape.Ring
                ? 1f - (1f - t) * (1f - t)
                : Mathf.Min(1f, t / 0.25f) * (1f - 0.2f * t);
            float alpha = (1f - t) * (1f - t);

            var tr = q.Go.transform;
            tr.position = q.Position;
            if (_camera != null)
            {
                // カメラ正対（Quad の表 = -Z がカメラを向く）＋画面内で q.Roll だけ回す。
                Quaternion face = Quaternion.LookRotation(q.Position - _camera.transform.position, _camera.transform.up);
                tr.rotation = face * Quaternion.Euler(0f, 0f, q.Roll);
            }
            tr.localScale = new Vector3(q.Size.x * Mathf.Max(0.01f, grow), q.Size.y * Mathf.Max(0.01f, grow), 1f);

            q.Renderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(ColorId, q.Color);
            _mpb.SetFloat(AlphaId, alpha);
            _mpb.SetFloat(ShapeId, (float)q.Shape);
            q.Renderer.SetPropertyBlock(_mpb);
        }
    }
}

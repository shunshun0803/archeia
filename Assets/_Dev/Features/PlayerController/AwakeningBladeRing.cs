using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// 覚醒「灯の刃」の見た目：プレイヤーの周りに浮かぶ刃の輪（PlayerView が覚醒の始まりに作る）。
    ///
    /// 【なぜ自分の剣の複製か】新しいモデルを作らず、手に持つ剣のメッシュを光の材質（Unlit/Afterimage＝回避の残像と同じ）で
    ///   複製すると、「自分の剣の分身が舞う」絵になり、世界観（灯の刃）にも合う。
    /// 【動き】
    ///   輪：体の周りの胸の高さを、刃先を上にしてゆっくり回る。
    ///   飛ぶ：Presenter の合図（Launch）で、目標へ刃先を向けて飛ぶ → 目標で薄くなって留まる → 輪の自分の場所へ戻る。
    ///   当たりは Presenter が別に出す（ここは見た目だけ）。カメラは一切動かさない。
    /// </summary>
    public sealed class AwakeningBladeRing : MonoBehaviour
    {
        const int Count = TinkerTinker.Grunt.MusouRunRules.AwakeningBladeCount;
        const float Radius = 1.60f;      // 【輪の半径】m（体から少し離し、覚醒中にプレイヤー本体と被らないように +0.35m 広げる）
        const float Height = 1.35f;      // 【輪の高さ】m（胸の高さ。地面基準＝体の浮きとは別に置く）
        const float SpinDegrees = 50f;   // 【輪の回る速さ】度/秒
        const float ReturnSeconds = 0.3f;// 【戻りの最後の飛び】秒
        // 手の剣の 1.6 倍。1.15 倍ではカメラから細く小さく見え、一斉が分かりにくかった（2026-12-05 撮影）。
        const float BladeScale = 1.6f;

        enum Phase { Orbit, Out, Hold, Back }

        sealed class Blade
        {
            public Transform T;
            public MeshRenderer R;
            public Phase Phase;
            public float Start, OutSec, Total;
            public Vector3 From, Target;
            public bool Straight;
        }

        readonly Blade[] _blades = new Blade[Count];
        MaterialPropertyBlock _block;
        Vector3 _longAxis = Vector3.up;   // 剣のメッシュの刃の向き（ローカル）
        Color _color = Color.white;
        Color[] _colors;                  // 刃ごとの色（無ければ _color）
        float _alpha;                     // 輪全体の見え方（出し入れのフェード）
        bool _visible;
        float _spin;
        float _stormCharge;               // 0..1：覚醒 △ チャージ中（回転加速＋半径拡大）
        Transform _owner;

        /// <summary>覚醒 △ のチャージ率（0..1）。溜めるほど周囲の剣が高速旋回して広がる。</summary>
        public void SetStormCharge(float charge01) => _stormCharge = Mathf.Clamp01(charge01);

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int FillId = Shader.PropertyToID("_Fill");
        static readonly int RimStrengthId = Shader.PropertyToID("_RimStrength");
        static readonly int RimPowerId = Shader.PropertyToID("_RimPower");

        /// <summary>作る。sword は手の剣（メッシュと大きさを写す）。作れなければ false。</summary>
        public bool Build(Transform owner, Transform sword)
        {
            _owner = owner;
            var filter = sword != null ? sword.GetComponent<MeshFilter>() : null;
            var shader = Shader.Find("Unlit/Afterimage");
            if (filter == null || filter.sharedMesh == null || shader == null) return false;
            var mesh = filter.sharedMesh;
            // 刃の向き＝メッシュの一番長い軸。刃のある側（中心がずれている側）を刃先にする。
            Vector3 e = mesh.bounds.extents, c = mesh.bounds.center;
            if (e.x >= e.y && e.x >= e.z) _longAxis = Vector3.right * Mathf.Sign(c.x == 0f ? 1f : c.x);
            else if (e.y >= e.z) _longAxis = Vector3.up * Mathf.Sign(c.y == 0f ? 1f : c.y);
            else _longAxis = Vector3.forward * Mathf.Sign(c.z == 0f ? 1f : c.z);
            var mat = new Material(shader) { name = "AwakeningBlade (runtime)" };
            Vector3 scale = sword.lossyScale * BladeScale;
            _block = new MaterialPropertyBlock();
            for (int i = 0; i < Count; i++)
            {
                var go = new GameObject("AwakeningBlade" + i);
                go.transform.SetParent(transform, false);
                go.transform.localScale = scale;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.enabled = false;
                _blades[i] = new Blade { T = go.transform, R = r, Phase = Phase.Orbit };
            }
            // 輪はワールドに置く（親の回転・浮きに引っぱられて刃が揺れないよう、位置は毎フレーム owner から計算する）。
            transform.SetParent(null, true);
            return true;
        }

        /// <summary>刃ごとの色（共鳴前は 9 系統の色、共鳴後は全部同じ色）。</summary>
        public void SetColors(Color[] colors)
        {
            if (colors == null) { _colors = null; return; }
            if (_colors == null || _colors.Length != colors.Length) _colors = new Color[colors.Length];
            System.Array.Copy(colors, _colors, colors.Length);
        }

        public void Show(bool show, Color color)
        {
            _visible = show;
            if (show)
            {
                _color = color;
                foreach (var b in _blades) if (b != null) b.Phase = Phase.Orbit;
            }
        }

        /// <summary>刃 slot を target へ飛ばす。outSec で届き、total 秒後に輪へ戻り終える。straight＝一斉（まっすぐ遠くへ）。</summary>
        public void Launch(int slot, Vector3 target, float outSec, float total, bool straight)
        {
            if (slot < 0 || slot >= Count || _blades[slot] == null) return;
            var b = _blades[slot];
            b.From = b.T.position;
            b.Target = target;
            b.Start = Time.time;
            b.OutSec = Mathf.Max(0.05f, outSec);
            b.Total = Mathf.Max(b.OutSec + ReturnSeconds, total);
            b.Straight = straight;
            b.Phase = Phase.Out;
        }

        void LateUpdate()
        {
            if (_owner == null) { Destroy(gameObject); return; }
            float dt = Time.deltaTime;
            _alpha = Mathf.MoveTowards(_alpha, _visible ? 1f : 0f, dt * (_visible ? 4f : 3f));
            _spin += Mathf.Lerp(SpinDegrees, 540f, _stormCharge) * dt;
            float now = Time.time;
            for (int i = 0; i < Count; i++)
            {
                var b = _blades[i];
                if (b == null) continue;
                b.R.enabled = _alpha > 0.01f;
                if (!b.R.enabled) continue;

                Vector3 home = OrbitPosition(i, now);
                Vector3 tangent = Vector3.Cross(Vector3.up, (home - OwnerCenter()).normalized);
                Vector3 pos = home, dir = Vector3.Lerp(Vector3.up + (home - OwnerCenter()).normalized * 0.25f, tangent, _stormCharge);
                float a = 1f;
                float t = now - b.Start;
                switch (b.Phase)
                {
                    case Phase.Out:
                        if (t >= b.OutSec) { b.Phase = Phase.Hold; goto case Phase.Hold; }
                        float k = 1f - (1f - t / b.OutSec) * (1f - t / b.OutSec); // 速く出て、届く手前で緩む
                        pos = Vector3.Lerp(b.From, b.Target, k);
                        dir = b.Target - b.From;
                        break;
                    case Phase.Hold:
                        if (t >= b.Total - ReturnSeconds) { b.Phase = Phase.Back; goto case Phase.Back; }
                        pos = b.Target;
                        dir = b.Target - b.From;
                        a = 0.35f; // 刺さった後は薄く（戻るまでの間、画面をうるさくしない）
                        break;
                    case Phase.Back:
                        if (t >= b.Total) { b.Phase = Phase.Orbit; break; }
                        float r = Mathf.Clamp01((t - (b.Total - ReturnSeconds)) / ReturnSeconds);
                        pos = Vector3.Lerp(b.Target, home, r * r * (3f - 2f * r));
                        dir = Vector3.Lerp(b.Target - b.From, Vector3.up, r);
                        a = Mathf.Lerp(0.35f, 1f, r);
                        break;
                }
                b.T.position = pos;
                if (dir.sqrMagnitude > 1e-4f) b.T.rotation = Quaternion.FromToRotation(_longAxis, dir.normalized);
                Paint(b.R, a * _alpha, b.Phase == Phase.Out, _colors != null && i < _colors.Length ? _colors[i] : _color);
            }
            if (!_visible && _alpha <= 0f) foreach (var b in _blades) if (b != null) b.R.enabled = false;
        }

        Vector3 OwnerCenter() => _owner.position + Vector3.up * Height;

        Vector3 OrbitPosition(int i, float now)
        {
            float deg = _spin + i * 360f / Count;
            float rad = deg * Mathf.Deg2Rad;
            float bob = Mathf.Sin(now * 2.1f + i * 0.9f) * 0.07f; // ゆっくり上下（全部そろうと機械的に見えるので位相をずらす）
            float radius = Mathf.Lerp(Radius, 2.85f, _stormCharge);
            return _owner.position + new Vector3(Mathf.Cos(rad) * radius, Height + bob, Mathf.Sin(rad) * radius);
        }

        void Paint(Renderer r, float alpha, bool flying, Color color)
        {
            // 待機・飛行とも HDR 輝度を抑え、覚醒中の Bloom 白飛びでプレイヤーが見えなくなるのを防ぐ。
            float hdr = flying ? 3.6f : 1.7f;
            _block.SetColor(ColorId, new Color(color.r * hdr, color.g * hdr, color.b * hdr, 1f));
            _block.SetFloat(AlphaId, Mathf.Clamp01(alpha * 0.72f));
            _block.SetFloat(FillId, 0.55f);
            _block.SetFloat(RimStrengthId, 2.2f);
            _block.SetFloat(RimPowerId, 2.2f);
            r.SetPropertyBlock(_block);
        }
    }
}

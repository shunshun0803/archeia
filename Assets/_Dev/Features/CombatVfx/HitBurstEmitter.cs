using UnityEngine;

namespace TinkerTinker.CombatVfx
{
    /// <summary>
    /// ヒットの火花の噴出（CombatSystems の子の ParticleSystem を 1 つ共有）。当たった点から、攻撃の向きへ円錐状に
    /// 細長い火花（Stretched Billboard）を飛ばし、ゆっくり漂う火の粉を少し残す。
    ///
    /// VFX Graph の HitSpark・閃光（HitFlashEmitter）に重ねる 3 枚目の層。ParticleSystem.Emit で数を決めて出すだけ
    /// （パーティクルの設定は ParticleSystem 側：World シミュレーション・重力・寿命で細くなる）。
    /// 実時間ではなくゲーム時間で動く＝ヒットストップ中は火花が空中で止まって見える（インパクトの瞬間の「止め絵」）。
    /// </summary>
    public sealed class HitBurstEmitter : MonoBehaviour
    {
        [SerializeField] ParticleSystem _particles;

        [ColorUsage(true, true)]
        [SerializeField] Color _sparkColor = new Color(2.6f, 2.1f, 1.2f, 1f);

        [ColorUsage(true, true)]
        [SerializeField] Color _emberColor = new Color(0.6f, 1.8f, 2.6f, 1f);

        [Tooltip("1 回のヒットで出す火花の数（振りの最初の当たり）。2 体目以降は 0.4 倍")]
        [SerializeField] int _sparks = 26;

        [Tooltip("ゆっくり漂う火の粉の数")]
        [SerializeField] int _embers = 8;

        /// <summary>火花を噴き出す。dir＝攻撃の向き、strength＝倍率（重い一撃は大きく）。</summary>
        // ビルドの共鳴の色（BuildVisuals が書く）。火花と火の粉を系統色へ寄せる（氷なら氷の破片のような白青）。
        Color _buildTint = Color.white;
        float _buildTintAmount;

        /// <summary>ビルドの共鳴の色と寄せる割合を設定する（0 で元の色）。</summary>
        public void SetBuildTint(Color tint, float amount) { _buildTint = tint; _buildTintAmount = Mathf.Clamp01(amount); }

        public void Play(Vector3 point, Vector3 dir, float strength, bool firstInSwing)
        {
            if (_particles == null) return;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            float k = (firstInSwing ? 1f : 0.4f) * strength;
            var ep = new ParticleSystem.EmitParams();

            int sparks = Mathf.RoundToInt(_sparks * k);
            for (int i = 0; i < sparks; i++)
            {
                // 攻撃の向きを中心に 55° くらいの円錐＋少し上向き。
                Vector3 v = (dir + Random.insideUnitSphere * 0.9f + Vector3.up * 0.35f).normalized * Random.Range(6f, 16f) * Mathf.Sqrt(strength);
                ep.position = point;
                ep.velocity = v;
                ep.startSize = Random.Range(0.04f, 0.09f);
                ep.startLifetime = Random.Range(0.18f, 0.45f);
                ep.startColor = BuildTint.Apply(_sparkColor, _buildTint, _buildTintAmount);
                _particles.Emit(ep, 1);
            }

            int embers = Mathf.RoundToInt(_embers * k);
            for (int i = 0; i < embers; i++)
            {
                ep.position = point + Random.insideUnitSphere * 0.25f;
                ep.velocity = Random.insideUnitSphere * 1.5f + Vector3.up * 1.2f;
                ep.startSize = Random.Range(0.08f, 0.16f);
                ep.startLifetime = Random.Range(0.5f, 1.0f);
                ep.startColor = BuildTint.Apply(_emberColor, _buildTint, _buildTintAmount);
                _particles.Emit(ep, 1);
            }
        }
    }
}

using UnityEngine;

namespace TinkerTinker.Grunt
{
    /// <summary>
    /// 雑魚（遺跡の機械兵）が光の粒になって散る／光の粒から現れる演出。シーンに 1 つ置き、GruntHordeConfig から参照させる。
    ///
    /// 【作り】ワールド空間の ParticleSystem を 1 つだけ持ち、雑魚ごとに「体の骨の位置」を中心に粒を Emit する。
    /// 何十体いても ParticleSystem は 1 つ＝軽い。粒はワールド空間なので、雑魚をプールへ戻して（非表示にして）も残って漂う。
    /// 【なぜ骨の位置か】メッシュの表面から出す（Shape の SkinnedMeshRenderer）にはメッシュの Read/Write が必要で、
    /// ThirdParty の FBX の読み込み設定を変えることになる。骨（腰・胸・頭・手足など 15 本前後）の周りに散らせば、
    /// 人の形に光が広がって見えるので十分。
    /// </summary>
    public sealed class GruntDissolveFx : MonoBehaviour
    {
        [SerializeField] ParticleSystem _particles;

        [Tooltip("灰になって舞う演出（シーンに 1 つ）。あれば撃破の粒を灰にする（2026-12-12：格言「灰のみが清い」を遊びで見せる）")]
        [SerializeField] TinkerTinker.CombatVfx.AshFx _ash;

        public void SetAsh(TinkerTinker.CombatVfx.AshFx ash) => _ash = ash;

        [Tooltip("撃破で散る粒の数（1 体あたり）")]
        [SerializeField] int _burstCount = 40;

        [Tooltip("出現で集まる粒の数（1 体あたり）")]
        [SerializeField] int _spawnCount = 24;

        [Tooltip("粒の色（HDR・遺跡の光と同じシアン）")]
        [ColorUsage(true, true)]
        [SerializeField] Color _color = new Color(0.4f, 1.8f, 2.8f, 1f);

        [Tooltip("撃破の粒のうち、白く光る芯の割合")]
        [Range(0f, 1f)]
        [SerializeField] float _whiteRatio = 0.25f;

        /// <summary>撃破：体の骨の周りから光の粒が舞い上がって散る。</summary>
        public void Dissolve(Transform[] points, Vector3 fallback)
        {
            // 【最適化】同じフレームに撃破が重なる（ドミノでまとめて砕けた時）ほど 1 体あたりの粒を 1/√撃破数 に減らす。
            // 総数は √撃破数 倍にしか増えず、スパイクを抑えつつ見た目の派手さは残る。下限は元の 1/4（最低 3 粒）。
            int frame = Time.frameCount;
            if (_deathFrame != frame) { _deathFrame = frame; _deathsThisFrame = 0; }
            _deathsThisFrame++;
            float scale = Mathf.Max(0.25f, 1f / Mathf.Sqrt(_deathsThisFrame));
            if (_ash != null)
            {
                // 灰が主役：体の骨の周りから灰白の灰がゆっくり昇る。光の粒はひと握りの琥珀の閃きだけ（シアンの光はやめた）。
                _ash.Burst(points, fallback, Mathf.Max(4, Mathf.RoundToInt(_burstCount * 0.7f * scale)), rise: 1.2f);
                Emit(points, fallback, Mathf.Max(2, Mathf.RoundToInt(_burstCount * 0.2f * scale)), 1.2f, 0.2f, Amber);
                return;
            }
            Emit(points, fallback, Mathf.Max(3, Mathf.RoundToInt(_burstCount * scale)), 1.6f, 0.25f);
        }

        /// <summary>出現：少なめの粒がぱっと光る（どこからともなく現れたのではなく、光から形になった見た目）。</summary>
        public void Materialize(Transform[] points, Vector3 fallback)
        {
            Emit(points, fallback, _spawnCount, 0.6f, 0.12f);
        }

        /// <summary>
        /// 燃え崩れの最中の火の粉：骨の位置から小さな橙の粒を少しだけ（燃え崩れは AncientMachine の _Dissolve が主役で、これは添え）。
        /// 同じフレームの総数に上限（40〜60 体が一斉に燃えても粒が爆発しない）。
        /// </summary>
        public void Embers(Transform[] points, Vector3 fallback, int count)
        {
            if (_particles == null || count <= 0) return;
            int frame = Time.frameCount;
            if (_emberFrame != frame) { _emberFrame = frame; _embersThisFrame = 0; }
            if (_embersThisFrame >= 24) return;
            count = Mathf.Min(count, 24 - _embersThisFrame);
            _embersThisFrame += count;
            var ep = new ParticleSystem.EmitParams();
            int n = points != null ? points.Length : 0;
            for (int i = 0; i < count; i++)
            {
                Transform bone = n > 0 ? points[Random.Range(0, n)] : null;
                Vector3 c = bone != null ? bone.position : fallback + Vector3.up * 0.5f;
                ep.position = c + Random.insideUnitSphere * 0.12f;
                ep.velocity = new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0.8f, 2.0f), Random.Range(-0.4f, 0.4f));
                ep.startSize = Random.Range(0.03f, 0.09f);
                ep.startLifetime = Random.Range(0.5f, 1.1f);
                ep.startColor = Random.value < 0.3f ? new Color(4f, 2.4f, 0.8f, 1f) : new Color(3.2f, 1.5f, 0.35f, 1f); // 12-12：琥珀〜橙の HDR（赤は緋の澱の色なので外した）
                _particles.Emit(ep, 1);
            }
        }
        int _emberFrame = -1, _embersThisFrame;

        int _deathFrame = -1;      // 撃破の数を数えているフレーム
        int _deathsThisFrame;      // そのフレームの撃破の数

        static readonly Color Amber = new Color(3.4f, 1.8f, 0.45f, 1f); // 熾火の琥珀（HDR）

        void Emit(Transform[] points, Vector3 fallback, int count, float speed, float spread, Color? tint = null)
        {
            if (_particles == null || count <= 0) return;
            var ep = new ParticleSystem.EmitParams();
            int n = points != null && points.Length > 0 ? points.Length : 0;
            for (int i = 0; i < count; i++)
            {
                Vector3 center = n > 0 && points[i % n] != null ? points[i % n].position : fallback + Vector3.up * Random.Range(0.2f, 1.6f);
                ep.position = center + Random.insideUnitSphere * spread;
                // 外へ散りつつ上へ舞い上がる（ParticleSystem 側の重力はマイナス＝浮く）。
                Vector3 v = Random.insideUnitSphere * speed;
                v.y = Mathf.Abs(v.y) * 0.6f + speed * 0.5f;
                ep.velocity = v;
                ep.startSize = Random.Range(0.06f, 0.18f);
                ep.startLifetime = Random.Range(0.6f, 1.3f);
                ep.startColor = tint ?? (Random.value < _whiteRatio ? new Color(3f, 3.2f, 3.4f, 1f) : _color);
                _particles.Emit(ep, 1);
            }
        }
    }
}

using UnityEngine;

namespace TinkerTinker.Audio
{
    /// <summary>足元の地面の種類（足音の鳴らし分け）。</summary>
    public enum GroundSurface { Grass, Dirt, Stone, Wood, Water }

    /// <summary>
    /// 足元の地面を調べる。真下へ Raycast して、当たったのが地形なら塗り（alphamap）の一番濃いレイヤー
    /// （0=草・1=土・2=岩＝FieldTerrainBuilder の並び）、地形以外（石畳・遺跡の床など Environment の物）なら石。
    /// 【なぜ塗りを見るか】地形は 1 つの Collider なので、当たった物だけでは草か土か分からない。足元の塗りの重みで決める。
    /// </summary>
    public static class FootstepSurface
    {
        static readonly int GroundMask = ~LayerMask.GetMask("Hurtbox", "Bounds", "Ignore Raycast");

        public static GroundSurface Resolve(Vector3 footPosition)
        {
            if (!Physics.Raycast(footPosition + Vector3.up * 0.5f, Vector3.down, out var hit, 1.5f, GroundMask, QueryTriggerInteraction.Ignore))
                return GroundSurface.Grass;
            var terrain = hit.collider.GetComponent<Terrain>();
            if (terrain == null) return IsWoodName(hit.collider.name) || IsWoodName(hit.collider.transform.parent != null ? hit.collider.transform.parent.name : null)
                                        || IsWoodName(MaterialName(hit.collider)) ? GroundSurface.Wood : GroundSurface.Stone;
            return FromWeights(SampleWeights(terrain, hit.point));
        }

        /// <summary>
        /// 床の名前（コライダー・親・マテリアル）が木の床らしいか（純粋関数・テスト）。桟橋・板・橋・足場・TempleWood など。
        /// 【なぜ名前か】建物の床は Collider だけで素材の情報が無い。組み立てコードが付けた名前と、見た目のマテリアル名が唯一の手がかり。
        /// </summary>
        public static bool IsWoodName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.ToLowerInvariant();
            return n.Contains("wood") || n.Contains("plank") || n.Contains("pier")  || n.Contains("deck")
                || n.Contains("boardwalk") || n.Contains("jetty")
                || name.Contains("桟橋") || name.Contains("床板") || name.Contains("木造");
        }

        static string MaterialName(Collider c)
        {
            var r = c.GetComponent<Renderer>();
            if (r == null) r = c.GetComponentInParent<Renderer>();
            return r != null && r.sharedMaterial != null ? r.sharedMaterial.name : null;
        }

        /// <summary>足元が水に浸かっているか（水深 depth m が閾値以上）。足音を水しぶきにする判定（テスト用に分けてある）。</summary>
        public static bool IsWading(float depth) => depth > WadeDepth;
        public const float WadeDepth = 0.1f;

        /// <summary>塗りの重み（レイヤーごと）から地面の種類を決める（テスト用に分けてある）。</summary>
        public static GroundSurface FromWeights(float[] weights)
        {
            if (weights == null || weights.Length == 0) return GroundSurface.Grass;
            int best = 0;
            for (int i = 1; i < weights.Length; i++) if (weights[i] > weights[best]) best = i;
            return best switch { 1 => GroundSurface.Dirt, 2 => GroundSurface.Stone, _ => GroundSurface.Grass };
        }

        static float[] SampleWeights(Terrain terrain, Vector3 world)
        {
            var data = terrain.terrainData;
            Vector3 local = world - terrain.GetPosition();
            int x = Mathf.Clamp(Mathf.RoundToInt(local.x / data.size.x * (data.alphamapWidth - 1)), 0, data.alphamapWidth - 1);
            int z = Mathf.Clamp(Mathf.RoundToInt(local.z / data.size.z * (data.alphamapHeight - 1)), 0, data.alphamapHeight - 1);
            var a = data.GetAlphamaps(x, z, 1, 1);
            var w = new float[a.GetLength(2)];
            for (int i = 0; i < w.Length; i++) w[i] = a[0, 0, i];
            return w;
        }
    }
}

using UnityEngine;

namespace TinkerTinker.Fortress
{
    /// <summary>
    /// 水中の形態（甲板が沈んだ後）の背びれ。サメが水へ潜って足元へ向かう間だけ水面に出て滑る（予告：背びれが近づいてくる）。
    /// 形はコードで作る三角の鰭（自作の細い楔。アセット不要）。位置と向きは SharkPresenter が毎フレーム決める（FinPath）。
    /// </summary>
    public sealed class SharkFin : MonoBehaviour
    {
        GameObject _fin;

        /// <summary>鰭を作る（material は暗い鋼＋紫白の発光）。size＝高さの倍率。</summary>
        public void Init(Material material, float size)
        {
            _fin = new GameObject("Fin");
            _fin.transform.SetParent(transform, false);
            var mf = _fin.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildMesh();
            var mr = _fin.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _fin.transform.localScale = Vector3.one * size;
            _fin.SetActive(false);
        }

        public bool Visible => _fin != null && _fin.activeSelf;

        public void SetVisible(bool visible)
        {
            if (_fin != null && _fin.activeSelf != visible) _fin.SetActive(visible);
        }

        /// <summary>水面の位置と進む向き（水平）に置く。</summary>
        public void SetPose(Vector3 position, Vector3 forward)
        {
            transform.position = position;
            forward.y = 0f;
            if (forward.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
        }

        /// <summary>前（+Z）へ寝た三角の鰭：根元の前後 1.8m・高さ 1.7m・厚さ 0.14m。先が後ろへ流れる。</summary>
        static Mesh BuildMesh()
        {
            const float t = 0.07f;
            var v = new[]
            {
                new Vector3(-t, 0f, 0.9f), new Vector3(t, 0f, 0.9f),      // 0,1 前の根元
                new Vector3(-t, 0f, -0.9f), new Vector3(t, 0f, -0.9f),    // 2,3 後ろの根元
                new Vector3(0f, 1.7f, -0.55f),                            // 4 先
            };
            var tris = new[]
            {
                0, 4, 2,  1, 3, 4,          // 左・右の面（外向き）
                0, 1, 4,  2, 4, 3,          // 前縁・後縁
                0, 2, 3,  0, 3, 1,          // 底
            };
            var m = new Mesh { name = "SharkFin" };
            m.vertices = v;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}

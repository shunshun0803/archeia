using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Grunt
{
    /// <summary>
    /// 雑魚の種類ごとの「初めて画面に出た時だけ重い」を、戦いが始まる前に済ませておく下ごしらえ。
    ///
    /// 【なぜ要るか】2026-12-08 の自動の通しで、エリアに入って新しい種類（盾兵・射手・重装兵）が解禁される瞬間に
    /// 1 フレーム 20〜40ms の山が出ていた。Play 中に種類ごと 8 体ずつ湧かせて測ると、
    ///   ・湧かせる処理（SpawnAt）そのものは 1 体 0.3ms ほどで軽い
    ///   ・その種類が「初めて描かれた」次のフレームだけ 30〜40ms（2 回目以降・同じ種類の別の個体は 7〜10ms のまま）
    /// だった。原因は描画側の初回の準備（シェーダーの組み立て・メッシュやテクスチャを GPU に送る）で、
    /// 種類（＝見た目のアセット）ごとに 1 回だけ起きる。
    ///
    /// 【やり方】プールを作った直後に、種類ごとに 1 体だけを地下の離れた所に出し、小さな一時カメラで 1 回描いてから隠す。
    /// 燃え崩れ・組み上がりの見た目（MaterialPropertyBlock を載せた描き方）も初回が別なので、載せた版でももう 1 回描く。
    /// 画面には出ない（一時カメラの描き先は 64×64 の使い捨てテクスチャ）。開始時に 1 回だけ・数 ms〜数十 ms で、
    /// 目覚めの演出の前なので遊びの途中の山が開始前に移るだけ。
    ///
    /// 【static について】状態は持たない（呼ばれた時に作って、その場で片付ける）ので、プロジェクトの「static な状態保持の禁止」には当たらない。
    /// </summary>
    public static class GruntPrewarm
    {
        /// <summary>下ごしらえで出す場所（地形・建物のずっと下。一時カメラだけが見る）。</summary>
        static readonly Vector3 HiddenSpot = new Vector3(0f, -2000f, 0f);

        /// <summary>
        /// views と variantOf（番号 → 種類）から種類ごとに最初の 1 体を選び、描いておく。
        /// 呼ぶ前提：全員まだ非アクティブ（プールを作った直後）。終わったら元どおり非アクティブに戻す。
        /// </summary>
        public static void Warm(IReadOnlyList<GruntView> views, IReadOnlyList<int> variantOf, int variantCount)
        {
            if (views.Count == 0 || variantCount <= 0) return;
            var picked = new List<GruntView>();
            var seen = new bool[variantCount];
            for (int i = 0; i < views.Count; i++)
            {
                int v = variantOf[i];
                if (v < 0 || v >= variantCount || seen[v] || views[i] == null) continue;
                seen[v] = true;
                picked.Add(views[i]);
            }
            if (picked.Count == 0) return;

            var rt = new RenderTexture(64, 64, 24);
            var camGo = new GameObject("GruntPrewarmCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;             // 自動では描かない（Render() を呼んだ時だけ）
            cam.targetTexture = rt;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 30f;          // 地下の下ごしらえの場所の周りだけ
            cam.fieldOfView = 60f;

            // 横に並べて全員を 1 枚に収める（1 体 1.5m 間隔、カメラは少し引いて正面から）。
            float width = picked.Count * 1.5f;
            var saved = new Vector3[picked.Count];
            for (int k = 0; k < picked.Count; k++)
            {
                var t = picked[k].transform;
                saved[k] = t.position;
                t.SetPositionAndRotation(HiddenSpot + Vector3.right * (k * 1.5f - width * 0.5f), Quaternion.Euler(0f, 180f, 0f));
                picked[k].gameObject.SetActive(true);
            }
            cam.transform.SetPositionAndRotation(HiddenSpot + new Vector3(0f, 1f, -Mathf.Max(4f, width)), Quaternion.identity);

            try
            {
                cam.Render();                                     // 普段の見た目
                foreach (var view in picked) view.BeginMaterialize(0.5f);
                cam.Render();                                     // 組み上がり（MaterialPropertyBlock 付き）の見た目
            }
            finally
            {
                for (int k = 0; k < picked.Count; k++)
                {
                    picked[k].Deactivate();                       // 組み上がりの途中の状態も消して非アクティブへ
                    picked[k].transform.position = saved[k];
                }
                cam.targetTexture = null;
                Object.Destroy(camGo);
                rt.Release();
                Object.Destroy(rt);
            }
        }
    }
}

using UnityEngine;

namespace TinkerTinker.CombatVfx
{
    /// <summary>
    /// 大きな演出の瞬間だけ周りの地面・壁・キャラを照らす「一瞬の点光源」のプール（光と色の仕上げ 2026-11-15）。
    ///
    /// 【責務・設計意図】
    /// 閃光の板（HitFlashEmitter）は見た目だけで、周りの物を照らさない。大技の光芒に合わせて
    /// 本当にライトを一瞬灯すと、斬撃・衝撃波・ボスの着地などが「世界に光を落とす」ように見えて迫力が出る。
    ///  ・影なし（Shadows None）・範囲 6〜12m・0.15〜0.4 秒・強さは山なりのカーブ（急に立ち上がって (1-n)^2 で消える）。
    ///  ・同時に灯せる数を制限（MaxActive）。足りなければ最も古い光を再利用する＝ライト数の暴走を防ぐ（URP の追加ライト上限対策）。
    ///  ・実時間（unscaledDeltaTime）で動かす＝ヒットストップ中でも光だけは走る（HitFlashEmitter と同じ考え方）。
    ///
    /// 【使い方】HitFlashEmitter の PlayFlare から size に応じて自動で呼ばれる（個別の配線は不要）。
    /// TODO: 点光源を Light Layer で絞る・遠いものは間引く（今は数の上限だけ）。
    /// </summary>
    public sealed class FlashLightPool : MonoBehaviour
    {
        /// <summary>同時に灯せる最大数（URP の「オブジェクトあたりの追加ライト」上限に余裕を残す）。</summary>
        const int MaxActive = 4;

        sealed class Slot
        {
            public Light Light;
            public float Age;
            public float Life;
            public float Peak;
            public bool Active;
        }

        readonly Slot[] _slots = new Slot[MaxActive];
        // Play 中にスクリプトを再読み込みしても、生成済みの Light を再利用する。
        [SerializeField, HideInInspector] Light[] _lights = new Light[MaxActive];

        void OnEnable()
        {
            for (int i = 0; i < MaxActive; i++)
            {
                var l = _lights[i];
                if (l == null)
                {
                    var go = new GameObject("FlashLight");
                    go.transform.SetParent(transform, false);
                    l = go.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.shadows = LightShadows.None; // 影を出すと重いので無し
                    _lights[i] = l;
                }
                l.enabled = false;
                _slots[i] = new Slot { Light = l };
            }
        }

        void OnDisable()
        {
            foreach (var light in _lights)
                if (light != null) light.enabled = false;
        }

        /// <summary>
        /// 光を灯す。color は HDR でもよい（最大成分で正規化し、強さへ回す）。
        /// size は閃光の大きさ（m 相当）で、光の届く範囲と強さの目安にする。
        /// </summary>
        public void Flash(Vector3 position, Color color, float size, float seconds)
        {
            if (!isActiveAndEnabled) return;

            // 範囲は 6〜12m（閃光が大きいほど広く）。
            float range = Mathf.Clamp(size * 2.2f, 6f, 12f);
            // 寿命は 0.15〜0.4 秒。
            float life = Mathf.Clamp(seconds, 0.15f, 0.4f);

            float max = Mathf.Max(color.r, color.g, color.b, 0.001f);
            var c = new Color(color.r / max, color.g / max, color.b / max, 1f);

            // 空きを探す。無ければ最も古い光を奪う（上限を超えない）。
            Slot slot = null;
            float oldest = -1f;
            foreach (var s in _slots)
            {
                if (!s.Active) { slot = s; break; }
                if (s.Age > oldest) { oldest = s.Age; slot = s; }
            }

            slot.Active = true;
            slot.Age = 0f;
            slot.Life = life;
            // ピーク強さ：夜の暗い場面で「照らされた」と分かる程度（大きな閃光ほど強い）。
            slot.Peak = Mathf.Clamp(size * 1.6f, 3f, 14f);
            slot.Light.color = c;
            slot.Light.range = range;
            slot.Light.transform.position = position;
            slot.Light.intensity = 0f;
            slot.Light.enabled = true;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            foreach (var s in _slots)
            {
                if (!s.Active) continue;
                s.Age += dt;
                float n = s.Age / s.Life;
                if (n >= 1f)
                {
                    s.Active = false;
                    s.Light.enabled = false;
                    continue;
                }
                // 立ち上がり 15% で一気に最大へ、その後は (1-n)^2 で減衰。
                float env = n < 0.15f ? n / 0.15f : Mathf.Pow(1f - (n - 0.15f) / 0.85f, 2f);
                s.Light.intensity = s.Peak * env;
            }
        }
    }
}

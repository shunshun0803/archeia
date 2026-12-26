using System.Collections.Generic;
using TinkerTinker.CombatVfx;
using UnityEngine;

namespace TinkerTinker.Boss
{
    /// <summary>
    /// 使徒・聖骸が葬られて灰になる（2026-12-12）。倒れるモーションの後、体の骨の周りから灰白の灰と琥珀の火の粉が昇り、
    /// 灰が一番濃い瞬間に体を消す。最期のひとこと（字幕）と同時に「やっと終われた」を見せる＝格言「灰のみが清い」を遊びで伝える。
    /// 雑魚・灯守と同じ <see cref="AshFx"/> を使う（シーンに 1 つ。配線は Tinker/Story/Wire Ash And Dawn）。
    /// 時間は実時間（撃破のスロー中も同じ長さ）。
    /// </summary>
    public sealed partial class BossView
    {
        [Tooltip("灰になって舞う演出（シーンに 1 つ）。葬られたら倒れた体が灰になって昇る")]
        [SerializeField] AshFx _ash;

        public void SetAsh(AshFx ash) => _ash = ash;

        // 倒れるモーション（Death1）を見せてから灰に。大きい体ほど長く、粒も多く。
        const float AshDelay = 2.4f, AshDuration = 1.6f, AshHideAt = 0.55f;
        bool _ashing, _ashHidden;
        float _ashT, _ashEmit;
        Transform[] _ashBones;

        public void BeginAshen()
        {
            if (_ash == null || _ashing) return;
            _ashBones ??= CollectAshBones();
            _ashing = true;
            _ashT = 0f;
            _ashEmit = 0f;
            _ashHidden = false;
        }

        /// <summary>灰を出す点：スキンメッシュの骨（重複なし、多すぎたら等間隔に 48 本まで）。骨が無い体はレンダラーの位置。</summary>
        Transform[] CollectAshBones()
        {
            var set = new HashSet<Transform>();
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>())
                if (smr.bones != null) foreach (var b in smr.bones) if (b != null) set.Add(b);
            if (set.Count == 0)
                foreach (var r in GetComponentsInChildren<MeshRenderer>()) set.Add(r.transform);
            var all = new List<Transform>(set);
            if (all.Count <= 48) return all.ToArray();
            var picked = new Transform[48];
            for (int i = 0; i < 48; i++) picked[i] = all[i * all.Count / 48];
            return picked;
        }

        void TickAshen(float dt)
        {
            if (!_ashing) return;
            _ashT += dt;
            float t = _ashT - AshDelay;
            if (t < 0f) return;
            if (t <= AshDuration)
            {
                _ashEmit -= dt;
                if (_ashEmit <= 0f)
                {
                    _ashEmit = 0.05f;
                    float scale = Mathf.Max(1f, BodyScale);
                    // 始めが一番濃く、崩れ切ったら名残だけ。体が大きいほど多く・広く。
                    int n = Mathf.RoundToInt(Mathf.Lerp(60f, 12f, t / AshDuration) * Mathf.Min(2f, scale));
                    _ash.Burst(_ashBones, Position, n, rise: 1.3f, spread: 0.35f * scale);
                }
            }
            if (!_ashHidden && t >= AshHideAt)
            {
                _ashHidden = true;
                SetVisible(false);
            }
            if (t > AshDuration) _ashing = false;
        }
    }
}

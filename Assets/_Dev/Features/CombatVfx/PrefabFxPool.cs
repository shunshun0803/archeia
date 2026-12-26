using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.CombatVfx
{
    /// <summary>PrefabFxPool が持つ「素材パックのエフェクト」の種類。</summary>
    public enum PackFxKind
    {
        HitSlash,        // 使っていない（以前は Cartoon FX の当たり。2026-12-07 に外した。シーンが番号で持つので値は残す）。SpawnCustom の仮の種類にも使う
        HitCross,        // 使っていない（以前は Cartoon FX の十字の当たり）
        SlashCrescent,   // Hovl Sword Slash 1＝青い三日月の大きな斬撃（強攻撃・スキルの締め）
        SlashWave,       // Hovl Slash wave＝飛ぶ斬撃に添える波
        Shockwave,       // 使っていない（以前は Cartoon FX の青い衝撃波）
        Stab,            // Hovl Prick 1＝ラストライツの突き刺し
        StabSlash,       // Hovl Sword Slash 10＝ラストライツで突き刺しに添える大きな斬撃（2026-11-15 3 回目の試遊で追加）
    }

    /// <summary>
    /// 素材パック（JMO Cartoon FX Remaster / Hovl Sword slash VFX）のエフェクトを使い回す小さなプール。
    ///
    /// 【なぜ自作する】パックのプレハブは「出したら Destroy」前提で、戦闘のたびに Instantiate すると GC とヒッチが出る。
    /// 種類ごとに 1 度だけ生成して、使い終わったら非アクティブにして積み直す（群れを斬っても負荷が増えない）。
    ///
    /// 【時間】パーティクルはゲームの時間（timeScale）で動く＝ヒットストップ中は光も止まって「食い込む」見た目になる。
    /// 戻す時刻も同じ時間で数えるので、スローでも途中で切れない。
    ///
    /// 【ループ設定の扱い】Hovl のプレハブは Looping＝ON（置いたら出し続ける）。そこで 1 発だけ出して放出を止め、
    /// 残りの粒が消える頃に回収する。CFXR は非ループなのでそのまま。点光源は負荷になるので切る（見た目は粒だけで足りる）。
    /// TODO: 数が増えて重くなったら同種の同時再生数に上限を付ける。
    /// </summary>
    public sealed class PrefabFxPool : MonoBehaviour
    {
        [System.Serializable]
        public struct Entry
        {
            public PackFxKind Kind;
            public GameObject Prefab;
            [Tooltip("置く時の向きの補正（Euler）。プレハブごとに「斬撃の面がどちらを向くか」が違うので合わせる")]
            public Vector3 RotationOffset;
            [Tooltip("プレハブそのままの大きさを 1 とした基準の倍率")]
            public float BaseScale;
            [Tooltip("色の明るさの倍率（HDR）。夜・Bloom 下で粒が控えめに見える時に上げる。0 以下は 1 扱い（後付けフィールドの 0 初期化対策）。" +
                     "プレハブのマテリアルは複製して書き換えるので、素材パックのアセットは汚さない")]
            public float ColorBoost;
        }

        [SerializeField] Entry[] _entries;

        sealed class Item
        {
            public GameObject Go;
            public ParticleSystem[] Systems;
            public TrailRenderer[] Trails;
            public float StopEmitAt;   // ループ系の放出を止める時刻（0＝止めない）
            public float ReturnAt;
            public bool Stopped;
            public PackFxKind Kind;
            public int CustomKey;      // SpawnCustom で作った個体のキー（0＝PackFxKind 系）
        }

        readonly Dictionary<int, Stack<Item>> _freeCustom = new();
        readonly Dictionary<PackFxKind, Stack<Item>> _free = new();
        readonly Dictionary<PackFxKind, Entry> _entryOf = new();
        readonly List<Item> _active = new();
        Transform _root;

        public int ActiveCount => _active.Count;

        void OnDestroy()
        {
            if (_root != null) Destroy(_root.gameObject);
        }

        /// <summary>プレハブが割り当て済みか（未配線のシーンでは何もしない）。</summary>
        public bool Has(PackFxKind kind)
        {
            Build();
            return _entryOf.TryGetValue(kind, out var e) && e.Prefab != null;
        }

        void Build()
        {
            if (_entryOf.Count > 0 || _entries == null) return;
            foreach (var e in _entries) if (e.Prefab != null) _entryOf[e.Kind] = e;
        }

        /// <summary>設定（エディタの配線用）。</summary>
        public void SetEntries(Entry[] entries) { _entries = entries; _entryOf.Clear(); }

        /// <summary>
        /// 1 発出す。<paramref name="forward"/> は「斬撃・突きが向かう方向」、<paramref name="scale"/> は基準に掛ける倍率。
        /// </summary>
        public void Spawn(PackFxKind kind, Vector3 position, Vector3 forward, float scale = 1f)
        {
            Build();
            if (!_entryOf.TryGetValue(kind, out var e) || e.Prefab == null) return;
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;

            Item it = null;
            var stack = Pool(kind);
            while (stack.Count > 0 && it == null)
            {
                var c = stack.Pop();
                if (c.Go != null) it = c; // CFXR が自分で破棄した個体は捨てる
            }
            if (it == null) it = Create(e);

            if (_root == null)
            {
                _root = new GameObject("PackFxPool").transform;
            }
            var t = it.Go.transform;
            t.SetParent(_root, false);
            t.SetPositionAndRotation(position, Quaternion.LookRotation(forward.normalized, Vector3.up) * Quaternion.Euler(e.RotationOffset));
            t.localScale = Vector3.one * (e.BaseScale > 0f ? e.BaseScale : 1f) * scale;
            it.Go.SetActive(true);
            foreach (var tr in it.Trails) tr.Clear();
            foreach (var ps in it.Systems)
            {
                ps.Clear(false);
                ps.Play(false);
            }
            it.Stopped = false;
            it.ReturnAt = Time.time + Lifetime(it.Systems, it.StopEmitAt);
            it.StopEmitAt = it.StopEmitAt > 0f ? Time.time + 0.12f : 0f;
            it.ReturnAt = Mathf.Max(it.ReturnAt, Time.time + 0.2f);
            _active.Add(it);
        }

        /// <summary>
        /// PackFxKind の素材プレハブ（Hovl Sword Slash 等）をビルド固有色で染めて 1 発出す。
        /// tint が白（または未指定）なら通常の Spawn を使い、色付きなら SpawnCustom でプレハブ×色ごとにプール使い回しする。
        /// </summary>
        public void SpawnTinted(PackFxKind kind, Color tint, Vector3 position, Vector3 forward, float scale = 1f, float rollDeg = 0f)
        {
            Build();
            if (!_entryOf.TryGetValue(kind, out var e) || e.Prefab == null) return;
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            var rot = Quaternion.LookRotation(forward.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, rollDeg) * Quaternion.Euler(e.RotationOffset);
            float s = (e.BaseScale > 0f ? e.BaseScale : 1f) * scale;
            SpawnCustom(e.Prefab, tint, position, rot, s);
        }

        /// <summary>
        /// 任意のプレハブを「色の倍率つき」で 1 発出す（SkillFxSequence 用）。PackFxKind の表に無い素材を、
        /// プレハブ×色の組ごとに 1 回だけマテリアルを複製して使い回す＝素材パックのアセットは汚さない。
        /// tint は RGB の乗算（1 未満で暗く＝白飛び防止、青寄りに振ればパックの色を青方向へ寄せられる）。
        /// </summary>
        public void SpawnCustom(GameObject prefab, Color tint, Vector3 position, Quaternion rotation, float scale)
        {
            if (prefab == null) return;
            int key = prefab.GetInstanceID() * 397 ^ ((Color32)tint).GetHashCode();
            if (key == 0) key = 1;
            if (!_freeCustom.TryGetValue(key, out var stack)) _freeCustom[key] = stack = new Stack<Item>();
            Item it = null;
            while (stack.Count > 0 && it == null)
            {
                var c = stack.Pop();
                if (c.Go != null) it = c;
            }
            if (it == null)
            {
                it = Create(new Entry { Kind = PackFxKind.HitSlash, Prefab = prefab, BaseScale = 1f, ColorBoost = 1f }, tint);
                it.CustomKey = key;
            }
            Place(it, position, rotation, scale);
        }

        void Place(Item it, Vector3 position, Quaternion rotation, float scale)
        {
            if (_root == null) _root = new GameObject("PackFxPool").transform;
            var t = it.Go.transform;
            t.SetParent(_root, false);
            t.SetPositionAndRotation(position, rotation);
            t.localScale = Vector3.one * scale;
            it.Go.SetActive(true);
            foreach (var tr in it.Trails) tr.Clear();
            foreach (var ps in it.Systems) { ps.Clear(false); ps.Play(false); }
            it.Stopped = false;
            float life = Lifetime(it.Systems, it.StopEmitAt);
            it.ReturnAt = Mathf.Max(Time.time + life, Time.time + 0.2f);
            it.StopEmitAt = it.StopEmitAt > 0f ? Time.time + 0.12f : 0f;
            _active.Add(it);
        }

        Stack<Item> Pool(PackFxKind k)
        {
            if (!_free.TryGetValue(k, out var s)) _free[k] = s = new Stack<Item>();
            return s;
        }

        Item Create(Entry e) => Create(e, Color.white);

        Item Create(Entry e, Color tint)
        {
            if (_root == null) _root = new GameObject("PackFxPool").transform;
            var go = Instantiate(e.Prefab, _root);
            go.name = e.Prefab.name;
            // 点光源は切る（粒だけで十分・群れで光源が増えると URP の追加ライトが重くなる）。
            foreach (var l in go.GetComponentsInChildren<Light>(true)) l.enabled = false;
            var systems = go.GetComponentsInChildren<ParticleSystem>(true);
            bool loops = false;
            foreach (var ps in systems)
            {
                var m = ps.main;
                if (m.loop) loops = true;
                m.playOnAwake = false;
                m.stopAction = ParticleSystemStopAction.None; // 勝手に Destroy/Disable させない（回収は自分でやる）
            }
            ApplyBoost(go, e.ColorBoost);
            if (tint != Color.white) ApplyTint(go, tint);
            // CFXR_Effect は終了時に自分を破棄するので、プールでは無効化しておく。
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
            go.SetActive(false);
            return new Item
            {
                Go = go, Systems = systems, Trails = go.GetComponentsInChildren<TrailRenderer>(true),
                StopEmitAt = loops ? 1f : 0f, Kind = e.Kind,
            };
        }

        static readonly string[] ColorProps = { "_Color", "_BaseColor", "_TintColor", "_MainColor", "_EmissionColor" };

        /// <summary>
        /// 色プロパティを倍率で明るくした「マテリアルの複製」へ差し替える（共有アセットは変えない）。
        /// 素材ごとにプロパティ名が違う（CFXR＝_BaseColor、Hovl＝_MainColor/_TintColor 等）ので、あるものだけ掛ける。
        /// 加算系は色に掛ければ明るくなる＝Bloom が拾って「ちゃんと光って見える」。
        /// </summary>
        static void ApplyBoost(GameObject go, float boost)
        {
            if (boost <= 0f || Mathf.Approximately(boost, 1f)) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    var m = new Material(mats[i]);
                    foreach (var p in ColorProps)
                    {
                        if (!m.HasProperty(p)) continue;
                        var c = m.GetColor(p);
                        m.SetColor(p, new Color(c.r * boost, c.g * boost, c.b * boost, c.a));
                    }
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }

        /// <summary>色プロパティへ RGB の乗算（複製したマテリアルに対して。ApplyBoost で複製済みでも未複製でも安全に複製し直す）。</summary>
        static void ApplyTint(GameObject go, Color tint)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    var m = new Material(mats[i]);
                    foreach (var p in ColorProps)
                    {
                        if (!m.HasProperty(p)) continue;
                        var c = m.GetColor(p);
                        m.SetColor(p, new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, c.a * tint.a));
                    }
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
            // 粒の開始色も乗算（Hovl は startColor に青を持つ物と、マテリアル側に色を持つ物が混在）。単色・2 色ランダムだけ対応。
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                var m = ps.main;
                var sc = m.startColor;
                if (sc.mode == ParticleSystemGradientMode.Color) { var c = sc.color; sc.color = new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, c.a); m.startColor = sc; }
                else if (sc.mode == ParticleSystemGradientMode.TwoColors)
                {
                    var a = sc.colorMin; var b = sc.colorMax;
                    sc.colorMin = new Color(a.r * tint.r, a.g * tint.g, a.b * tint.b, a.a);
                    sc.colorMax = new Color(b.r * tint.r, b.g * tint.g, b.b * tint.b, b.a);
                    m.startColor = sc;
                }
            }
        }

        // 回収までの時間：ループ系＝放出 0.12 秒＋最長の粒の寿命、非ループ＝長さ＋最長の寿命。
        static float Lifetime(ParticleSystem[] systems, float loopFlag)
        {
            float max = 0.3f;
            foreach (var ps in systems)
            {
                var m = ps.main;
                float life = m.startLifetime.constantMax;
                float t = (m.loop ? 0.12f : m.duration + m.startDelay.constantMax) + life;
                if (t > max) max = t;
            }
            return Mathf.Min(max + 0.1f, 3.5f);
        }

        void Update()
        {
            float now = Time.time;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var it = _active[i];
                if (it.Go == null) { _active.RemoveAt(i); continue; }
                if (!it.Stopped && it.StopEmitAt > 0f && now >= it.StopEmitAt)
                {
                    foreach (var ps in it.Systems) ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                    it.Stopped = true;
                }
                if (now >= it.ReturnAt)
                {
                    foreach (var ps in it.Systems) ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    it.Go.SetActive(false);
                    if (it.CustomKey != 0) _freeCustom[it.CustomKey].Push(it); else Pool(it.Kind).Push(it);
                    _active.RemoveAt(i);
                }
            }
        }
    }
}

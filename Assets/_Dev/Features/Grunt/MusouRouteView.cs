using TinkerTinker.Boss;
using UnityEngine;

namespace TinkerTinker.Grunt
{
    /// <summary>
    /// 第1章の広場と霧の門を表示する。通過条件は MusouRunRules から読む。
    ///
    /// 【中庭の出口（2026-12-06 エリア 4 つ化）】最初のエリアが東の岩場になったので、中庭から出る所を北の門から東の裏口へ替えた。
    ///  ・東の裏口の近道の扉（本来は外からしか開かない）は、無双では始めから開けておく（保存はしない）。
    ///    チュートリアルが終わるまで通さないのは、裏口の内側の霧（TutorialArea の出口）が受け持つ。
    ///  ・北の門（谷道 → 平原）は無双の間ずっと閉じる。岩場を飛ばして平原へ近道できないように。
    /// </summary>
    public sealed class MusouRouteView : MonoBehaviour
    {
        [SerializeField] FogGate[] _gates;
        [SerializeField] Light[] _guides;
        [Tooltip("無双の間ずっと閉じる霧（中庭の北の門など）")]
        [SerializeField] FogGate[] _alwaysLocked;
        [Tooltip("無双では始めから開けておく近道の扉（中庭の東の裏口）")]
        [SerializeField] TinkerTinker.Travel.ShortcutDoor[] _openAtStart;
        int _plaza;
        int _opened;
        int _guide = -1;
        MusouChapterLayout _layout = MusouChapterLayout.Chapter1;
        public int CurrentPlaza => _plaza;

        // ---- バトルエリア結界（全 6 章共通・地形追従リング）----
        bool _arenaLocked;
        int _arenaLockedArea = -1;
        Vector3 _arenaCenter;
        float _arenaRadius = MusouRunRules.ArenaLockRadius;
        GameObject _barrierRoot;
        LineRenderer _barrierLow;
        LineRenderer _barrierHigh;
        LineRenderer[] _barrierPosts;
        const int BarrierSegments = 64;
        const int BarrierPostCount = 12;

        /// <summary>今このエリアがバトル結界で封鎖中か。</summary>
        public bool ArenaLocked => _arenaLocked;
        /// <summary>封鎖中のバトル結界の中心（XZ）。</summary>
        public Vector3 ArenaCenter => _arenaCenter;
        /// <summary>封鎖中のバトル結界の半径(m)。</summary>
        public float ArenaRadius => _arenaRadius;

        bool _extraSealsOpened;

        /// <summary>章のレイアウトを差し替える（GruntHordePresenter.Start から MusouChapterConfig 経由で呼ぶ）。</summary>
        public void SetLayout(MusouChapterLayout layout) => _layout = layout ?? MusouChapterLayout.Chapter1;

        void Start()
        {
            foreach (var gate in _gates)
                if (gate != null) gate.SetLocked(true);
            if (_alwaysLocked != null)
                foreach (var gate in _alwaysLocked)
                    if (gate != null) gate.SetLocked(true);
            if (_openAtStart != null)
                foreach (var door in _openAtStart)
                    if (door != null) door.Open(immediate: true);
        }

        Vector3 Center(int index)
        {
            var plaza = _layout.PlazaAt(index);
            return new Vector3(plaza.X, 0f, plaza.Z);
        }

        static float DistanceSq(Vector3 a, Vector3 b)
        {
            Vector3 d = a - b;
            return d.x * d.x + d.z * d.z;
        }

        /// <summary>
        /// 門の開閉と、次の広場（エリア）へ入ったかを進める。入った瞬間だけ true（CurrentPlaza が 1 つ進む）。
        /// 【入ったとみなす所】門が開いていて、今の広場より次の広場の中心の方が近くなった所（道の中ほど）。
        /// 「エリアは広場とその手前の道をまとめて 1 つ」（仕様 2 節）なので、広場の円に入る前の道からエリアの撃破に数える。
        /// </summary>
        public bool DrawProgress(Vector3 player, MusouAreaProgress area, bool apostleDefeated)
        {
            while (_opened < _gates.Length && area.CanEnter(_opened + 1, apostleDefeated))
            {
                var gate = _gates[_opened++];
                if (gate == null) continue;
                gate.SetLocked(false);
                gate.SetSealed(false);
                // エリア制圧で開いた霧の門は見た目・コライダーごと確実に消去し、通り抜け不能を防ぐ。
                gate.gameObject.SetActive(false);
            }
            // 全エリア制圧後（ボスへ向かう段階）は、シーンに残る旧ギミックの封印壁（第 3 章の RedFogSeal 等）も確実に開放して進行不能を防ぐ。
            if (!_extraSealsOpened && area.Cleared >= area.AreaCount)
            {
                _extraSealsOpened = true;
                var allGates = FindObjectsByType<FogGate>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                for (int i = 0; i < allGates.Length; i++)
                {
                    var g = allGates[i];
                    if (g == null || !g.transform.parent || !g.transform.parent.name.Contains("Seal")) continue;
                    g.SetLocked(false);
                    g.SetSealed(false);
                    g.gameObject.SetActive(false);
                }
            }
            bool entered = false;
            if (_plaza + 1 < _layout.PlazaCount && area.CanEnter(_plaza + 1, apostleDefeated))
            {
                // 次の広場の中心から 24m 以内（広場へしっかり到着した時）に初めて次のエリアへ切り替える。
                // 以前の「中間地点で切替」だと、前の広場の近くにいるのに次のエリアが始まってしまうため。
                float enterR = MusouRunRules.ArenaLockRadius + 2f;
                if (DistanceSq(player, Center(_plaza + 1)) <= enterR * enterR)
                {
                    _plaza++;
                    entered = true;
                }
            }
            int next = Mathf.Min(_opened, _guides.Length - 1);
            if (next != _guide)
            {
                _guide = next;
                for (int i = 0; i < _guides.Length; i++)
                    if (_guides[i] != null) _guides[i].enabled = i == _guide;
            }
            return entered;
        }

        /// <summary>広場の中心（復活先の向き・開始判定に使う）。</summary>
        public Vector3 CenterOf(int index) => Center(Mathf.Clamp(index, 0, _layout.PlazaCount - 1));

        /// <summary>広場の中心（旧互換：第 1 章の既定レイアウト）。</summary>
        public static Vector3 PlazaCenter(int index)
        {
            var p = MusouChapterLayout.Chapter1.PlazaAt(index);
            return new Vector3(p.X, 0f, p.Z);
        }

        public bool AllowsSpawn(Vector3 player, Vector3 point)
        {
            // 戦うエリアと敵の湧き場所を完全一致させる：
            // プレイヤーが未制圧の広場へ入ってバトル結界が立ち上がっている間だけ、リングの内側（陸地）に湧かせる。
            // 移動中の道や前の広場で次のエリアの敵が勝手に湧いてしまうのを完全に防ぐ。
            if (!_arenaLocked) return false;
            float r = Mathf.Max(4f, _arenaRadius - MusouRunRules.ArenaSpawnMargin);
            return DistanceSq(point, _arenaCenter) <= r * r;
        }

        /// <summary>エリア間移動中の少数湧きを許す地点か（使徒・聖骸の広場付近には湧かせない）。</summary>
        public bool AllowsTransitSpawn(Vector3 point)
        {
            if (_arenaLocked || _layout == null) return false;
            for (int i = _layout.BossArea; i < _layout.PlazaCount; i++)
            {
                if (DistanceSq(point, Center(i)) <= 32f * 32f) return false;
            }
            return true;
        }

        /// <summary>
        /// 現在のエリアが未制圧でプレイヤーが広場内へ入ったら、地形に沿うバトル結界リングを立ち上げて封鎖する。
        /// 制圧された瞬間に結界を解除する。新しく封鎖した瞬間だけ true を返す。
        /// </summary>
        public bool UpdateArenaBarrier(Vector3 player, MusouAreaProgress area)
        {
            int idx = area.Area;
            bool cleared = area.Cleared > idx || area.SpawnPaused;
            bool sameAreaLocked = _arenaLocked && _arenaLockedArea == idx;
            Vector3 center = Center(Mathf.Clamp(idx, 0, _layout.PlazaCount - 1));
            bool shouldLock = MusouArenaBarrierRules.ShouldLock(
                idx, area.AreaCount, cleared, sameAreaLocked,
                player.x, player.z, center.x, center.z, MusouRunRules.ArenaTriggerRadius);

            bool newlyLocked = shouldLock && !sameAreaLocked;
            _arenaLocked = shouldLock;
            _arenaLockedArea = shouldLock ? idx : -1;
            _arenaCenter = center;
            _arenaRadius = MusouRunRules.ArenaLockRadius;

            if (shouldLock)
            {
                if (newlyLocked || _barrierRoot == null) RebuildBarrierVisual(center, _arenaRadius);
                if (_barrierRoot != null && !_barrierRoot.activeSelf) _barrierRoot.SetActive(true);
                PulseBarrierVisual();
            }
            else if (_barrierRoot != null && _barrierRoot.activeSelf)
            {
                _barrierRoot.SetActive(false);
            }
            return newlyLocked;
        }

        void RebuildBarrierVisual(Vector3 center, float radius)
        {
            if (_barrierRoot == null)
            {
                _barrierRoot = new GameObject("MusouArenaBarrier");
                _barrierRoot.transform.SetParent(transform, false);
                var shader = Shader.Find("Sprites/Default");
                var mat = shader != null ? new Material(shader) { name = "MusouArenaBarrierMat (runtime)" } : null;
                _barrierLow = CreateBarrierLine("RingLow", mat, 0.20f, loop: true);
                _barrierHigh = CreateBarrierLine("RingHigh", mat, 0.10f, loop: true);
                _barrierPosts = new LineRenderer[BarrierPostCount];
                for (int i = 0; i < BarrierPostCount; i++)
                    _barrierPosts[i] = CreateBarrierLine($"Post_{i}", mat, 0.09f, loop: false);
            }

            _barrierLow.positionCount = BarrierSegments;
            _barrierHigh.positionCount = BarrierSegments;
            int groundMask = LayerMask.GetMask("Default", "Environment");
            var terrain = Terrain.activeTerrain;

            for (int i = 0; i < BarrierSegments; i++)
            {
                float rad = i * (Mathf.PI * 2f / BarrierSegments);
                float x = center.x + Mathf.Cos(rad) * radius;
                float z = center.z + Mathf.Sin(rad) * radius;
                float y = SampleBarrierGroundY(x, z, center.y, groundMask, terrain);
                _barrierLow.SetPosition(i, new Vector3(x, y + 0.18f, z));
                _barrierHigh.SetPosition(i, new Vector3(x, y + 1.45f, z));
            }
            for (int i = 0; i < BarrierPostCount; i++)
            {
                float rad = i * (Mathf.PI * 2f / BarrierPostCount);
                float x = center.x + Mathf.Cos(rad) * radius;
                float z = center.z + Mathf.Sin(rad) * radius;
                float y = SampleBarrierGroundY(x, z, center.y, groundMask, terrain);
                var post = _barrierPosts[i];
                post.positionCount = 2;
                post.SetPosition(0, new Vector3(x, y + 0.10f, z));
                post.SetPosition(1, new Vector3(x, y + 2.20f, z));
            }
        }

        void PulseBarrierVisual()
        {
            if (_barrierLow == null) return;
            float pulse = 0.65f + 0.25f * Mathf.Sin(Time.time * 3.5f);
            var lowCol = new Color(1.0f, 0.36f, 0.18f, 0.78f * pulse);
            var highCol = new Color(1.0f, 0.52f, 0.22f, 0.36f * pulse);
            var postCol = new Color(1.0f, 0.44f, 0.18f, 0.45f * pulse);
            _barrierLow.startColor = _barrierLow.endColor = lowCol;
            _barrierHigh.startColor = _barrierHigh.endColor = highCol;
            if (_barrierPosts != null)
            {
                for (int i = 0; i < _barrierPosts.Length; i++)
                    if (_barrierPosts[i] != null) _barrierPosts[i].startColor = _barrierPosts[i].endColor = postCol;
            }
        }

        LineRenderer CreateBarrierLine(string name, Material mat, float width, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_barrierRoot.transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = loop;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            if (mat != null) lr.sharedMaterial = mat;
            return lr;
        }

        static float SampleBarrierGroundY(float x, float z, float fallbackY, int groundMask, Terrain terrain)
        {
            if (Physics.Raycast(new Vector3(x, fallbackY + 35f, z), Vector3.down, out var hit, 80f, groundMask, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            if (terrain != null)
                return terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;
            return fallbackY;
        }
    }
}

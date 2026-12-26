using System.Collections.Generic;
using TinkerTinker.Field.Editor.Jungle;
using TinkerTinker.Fortress;
using TinkerTinker.GameFlow;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Fortress
{
    /// <summary>
    /// 第 5 章の主ルートと戦場の「飾り」（スカスカ対策。試遊：「マップ広いがスカスカ」）。
    /// メニュー <c>Tinker/Chapter5/Build Fortress Dressing</c>。シーンの <c>FortressDressing</c> を作り直す。何度実行しても同じ結果（種固定）。
    /// 組み立ての最後（Mechanisms → Encounters → Boss → Extras → Dressing）に実行する＝既存の物・仕掛け・電線を避けて空いた所だけに置く。
    ///
    /// 【主ルートが一目で分かる】桟橋 → 外海壁 → 中庭 → 内郭 → 祭壇の門前を結ぶ「背骨」の線に沿って、
    ///   ①淡い石の敷石板を 4m おきに（道の真ん中＝石畳の本道）②両脇に琥珀色の灯籠を 12m ごとに（3 本に 1 本は実際の点光源）。
    ///   琥珀＝「行ける道」の色（シアンは古代の機構、赤は侵された光と色で意味を分ける）。砲台・船渠・灯台への道は灯籠だけ（光は控えめ）。
    /// 【戦場の遮蔽物と廃墟】中庭・内郭・船渠・砲台・桟橋・祭壇の門前の島に、崩れた壁・折れた柱・石の塊・樽を置く。
    ///   背骨の中心線から 4m は空ける（本道を塞がない）、灯火台・宝箱・言伝・扉・避雷針・電線の足場の 3.5m は空ける、
    ///   床の高さが島の床と合う平らな所だけ、既存の当たり判定と重ならない所だけ（置く前に <see cref="Free"/> で確かめる）。
    /// 【当たり判定】柱・壁・石の塊・樽は Environment レイヤーの当たり判定を持つ（雑魚は壁で止まる、遮蔽物になる）。灯籠の点光源・敷石板は当たり判定なし。
    /// </summary>
    public static class FortressDressing
    {
        const string RootName = "FortressDressing";
        const string MeshFolder = "Assets/_Dev/Environment/Chapter5/Dressing";
        const string MatDir = "Assets/_Dev/ShaderLab/Materials/";

        /// <summary>背骨の 1 区間：a→b（水平）、灯籠を置く横のずれ、灯籠の光を灯すか。</summary>
        struct Leg
        {
            public Vector2 A, B;
            public float Offset;
            public bool Lit;
            public Leg(Vector2 a, Vector2 b, float offset, bool lit) { A = a; B = b; Offset = offset; Lit = lit; }
        }

        static Terrain _terrain;
        static int _layer;
        static System.Random _rng;
        static readonly List<Vector3> _pois = new List<Vector3>();
        static readonly List<(Vector2 a, Vector2 b)> _spine = new List<(Vector2, Vector2)>();
        static readonly List<Vector3> _cableSamples = new List<Vector3>();
        static Material _iron, _amber, _paving;
        static int _lamps, _lights, _slabs, _cover;

        [MenuItem("Tinker/Chapter5/Build Fortress Dressing")]
        public static void BuildMenu()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != FortressBuilder.ScenePath) { Debug.LogWarning("[FortressDressing] 第 5 章のシーンを開いてから実行してください。"); return; }
            Build(Terrain.activeTerrain, BossArenaBuilder.EnsureLayer(BossArenaBuilder.EnvironmentLayer));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static Vector2 P(float x, float z) => new Vector2(x, z);

        /// <summary>
        /// 背骨の鎖（名前・灯籠を置く横のずれ・点光源を灯すか・通る点）。島の中は広い＝灯籠を外へ、堤道は道の幅に合わせる。
        /// 歩行確認（FortressWalkCheck）も同じ鎖を歩く＝「背骨の線は必ず歩ける」ことが確かめられる。
        /// 内郭は本丸の館（x ±9・z 9〜25）を避けて西側を回る。
        /// </summary>
        internal static readonly (string name, float offset, bool lit, Vector2[] pts)[] Chains =
        {
            ("桟橋", 3.3f, true, new[] { P(0f, -178f), P(0f, -172f) }),
            ("外海壁", 3.6f, true, new[] { P(0f, -172f), P(5f, -150f), P(-4f, -132f), P(0f, -118f) }),
            ("中庭", 5.0f, true, new[] { P(0f, -118f), P(0f, -49f) }),
            ("大坂", 2.6f, true, new[] { P(0f, -49f), P(-14f, -36f), P(-12f, -24f), P(-6f, -14f) }),
            ("内郭の北へ", 3.0f, true, new[] { P(-6f, -14f), P(-4.5f, -8f), P(-4.5f, 3f), P(-15f, 5f), P(-15f, 26f), P(-4f, 40f), P(0f, 43f) }),
            ("長い堤道", 2.6f, true, new[] { P(0f, 43f), P(8f, 80f), P(-6f, 112f), P(0f, 130f) }),
            ("祭壇の門前", 2.6f, true, new[] { P(0f, 130f), P(0f, 146f), P(0f, 157f) }),
            // ---- 脇道（灯籠だけ。光は主ルートより控えめ）
            ("砲台への門", 4.0f, false, new[] { P(0f, -92f), P(-18f, -90f), P(-33.3f, -71.3f) }),
            ("砲台への堤道", 2.6f, false, new[] { P(-33.3f, -71.3f), P(-47f, -66f), P(-60.6f, -60f) }),
            ("砲台の中", 3.5f, false, new[] { P(-60.6f, -60f), P(-70f, -52f), P(-84f, -56f), P(-90f, -70f) }),
            ("船渠への門", 4.0f, false, new[] { P(0f, -92f), P(18f, -90f), P(35.5f, -78.9f) }),
            ("船渠への堤道", 2.6f, false, new[] { P(35.5f, -78.9f), P(51f, -76f), P(67.3f, -73.5f) }),
            ("船渠の中", 3.5f, false, new[] { P(67.3f, -73.5f), P(88f, -70f), P(108f, -68f) }),
            ("宝物庫への道", 2.6f, false, new[] { P(-15f, 26f), P(-27f, 32f), P(-38f, 37.5f), P(-45f, 38.5f) }),
            ("宝物庫の入口", 2.6f, false, new[] { P(-45f, 38.5f), P(-48f, 32.5f), P(-52f, 32.5f) }),
            ("暗渠の桟橋側の出口", 3.0f, false, new[] { P(-20f, -179f), P(-12f, -180f), P(0f, -180f) }),
            ("歩廊の降り口", 3.0f, false, new[] { P(-68f, -63f), P(-80f, -52f) }),
            ("灯台への門", 3.5f, false, new[] { P(-4.5f, -8f), P(14f, -4f), P(29f, 14f) }),
            ("灯台への堤道", 2.6f, false, new[] { P(29f, 14f), P(58f, 13f), P(87f, 12f) }),
        };

        static List<Leg> Spine()
        {
            var legs = new List<Leg>();
            foreach (var (_, offset, lit, pts) in Chains)
                for (int i = 0; i + 1 < pts.Length; i++) legs.Add(new Leg(pts[i], pts[i + 1], offset, lit));
            return legs;
        }

        public static void Build(Terrain terrain, int envLayer)
        {
            if (terrain == null) { Debug.LogWarning("[FortressDressing] 地形が見つかりません。"); return; }
            _terrain = terrain;
            _layer = envLayer < 0 ? 0 : envLayer;
            _rng = new System.Random(5588);
            _lamps = _lights = _slabs = _cover = 0;
            Physics.SyncTransforms();
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            if (AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.DeleteAsset(MeshFolder);
            AssetDatabase.CreateFolder("Assets/_Dev/Environment/Chapter5", "Dressing");
            Physics.SyncTransforms();

            _iron = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "FortressIron.mat");
            _amber = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "AncientGlowAmber.mat");
            _paving = PavingMaterial();
            var stone = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "MarshProp.mat");
            var kit = new TempleKit(stone, _layer, 5588) { MeshFolder = MeshFolder, Tint = new Color(0.82f, 0.95f, 1.18f) };

            CollectPois();
            var root = new GameObject(RootName).transform;
            var legs = Spine();
            _spine.Clear();
            foreach (var l in legs) _spine.Add((l.A, l.B));

            BuildSpine(Group(root, "Route"), legs);
            BuildCover(kit, Group(root, "Cover"));

            foreach (var c in root.GetComponentsInChildren<Collider>(true)) c.gameObject.layer = _layer;
            Physics.SyncTransforms();
            Debug.Log($"[FortressDressing] 灯籠 {_lamps}（点光源 {_lights}）・敷石板 {_slabs}・遮蔽物と廃墟 {_cover} を置きました。");
        }

        static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static Material PavingMaterial()
        {
            const string path = MatDir + "FortressPaving.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "FortressPaving" };
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", new Color(0.34f, 0.38f, 0.44f));
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", 0.35f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>空けておく点（灯火台・宝箱・言伝・扉・避雷針・電線の足場・仕掛けの予約地）と、電線の通り道。</summary>
        static void CollectPois()
        {
            _pois.Clear();
            _cableSamples.Clear();
            foreach (var b in Object.FindObjectsByType<Bonfire>(FindObjectsSortMode.None)) _pois.Add(b.transform.position);
            foreach (var c in Object.FindObjectsByType<TreasureChest>(FindObjectsSortMode.None)) _pois.Add(c.transform.position);
            foreach (var h in Object.FindObjectsByType<HintMessage>(FindObjectsSortMode.None)) _pois.Add(h.transform.position);
            foreach (var d in Object.FindObjectsByType<TinkerTinker.Travel.ShortcutDoor>(FindObjectsSortMode.None)) _pois.Add(d.transform.position);
            foreach (var r in Object.FindObjectsByType<FortressRodTower>(FindObjectsSortMode.None)) _pois.Add(r.transform.position);
            foreach (var r in Object.FindObjectsByType<FortressCallRod>(FindObjectsSortMode.None)) _pois.Add(r.transform.position);
            foreach (var h in FortressLayout.Hooks) _pois.Add(h.pos);
            // 階段の上下の端（人が通る＝灯籠・遮蔽物を近づけない）。
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!t.name.Contains("Stairs")) continue;
                var ramp = t.Find("Ramp");
                var box = ramp != null ? ramp.GetComponent<BoxCollider>() : null;
                if (box == null) continue;
                Vector3 along = ramp.rotation * Vector3.forward;
                Vector3 mid = ramp.TransformPoint(box.center);
                Vector3 a = mid - along * (box.size.z * 0.5f), b = mid + along * (box.size.z * 0.5f);
                Vector3 flat = new Vector3(along.x, 0f, along.z).normalized;
                _pois.Add(a - flat * 2f); _pois.Add(a); _pois.Add(mid); _pois.Add(b); _pois.Add(b + flat * 2f);
            }
            foreach (var c in Object.FindObjectsByType<FortressCable>(FindObjectsSortMode.None))
            {
                _pois.Add(c.StandPosition);
                _pois.Add(c.End);
                for (int i = 0; i <= 40; i++) _cableSamples.Add(c.PointAt(i / 40f));
            }
        }

        // ================================================================ 背骨（敷石板と灯籠）

        static void BuildSpine(Transform root, List<Leg> legs)
        {
            var slabRoot = Group(root, "Paving");
            var lampRoot = Group(root, "Lamps");
            int legIndex = 0;
            foreach (var leg in legs)
            {
                legIndex++;
                Vector2 d = leg.B - leg.A;
                float len = d.magnitude;
                if (len < 1f) continue;
                Vector2 dir = d / len;
                Vector2 side = new Vector2(-dir.y, dir.x);
                // 敷石板：4m おき（道の真ん中）。
                for (float t = 1f; t < len - 0.5f; t += 4f)
                {
                    Vector2 p = leg.A + dir * t + side * ((float)_rng.NextDouble() - 0.5f) * 0.5f;
                    PlaceSlab(slabRoot, p, dir);
                }
                // 灯籠：12m おき、道の両脇（左右で半歩ずらす）。
                int n = 0;
                for (float t = 4f; t < len - 1f; t += 12f, n++)
                    foreach (int s in new[] { -1, 1 })
                    {
                        Vector2 p = leg.A + dir * (t + (s > 0 ? 3f : 0f)) + side * (leg.Offset * s);
                        bool lit = leg.Lit && (n % 3 == 0) && s > 0;
                        PlaceLamp(lampRoot, p, lit);
                    }
            }
        }

        /// <summary>歩く床の高さ（網の床の高さ）と、真上からの当たり判定の面が合う所の高さ。合わなければ false（屋根・梁・海の上は置かない）。</summary>
        static bool FloorAt(Vector2 p, out float y, out Vector3 normal)
        {
            y = 0f; normal = Vector3.up;
            float cur = _terrain.SampleHeight(new Vector3(p.x, 0f, p.y)) + _terrain.GetPosition().y;
            FortressLayout.Network.Walkability(new Vector3(p.x, 0f, p.y), cur, out float w, out float floorY);
            if (w < 0.99f) return false;
            if (!Physics.Raycast(new Vector3(p.x, floorY + 6f, p.y), Vector3.down, out var hit, 12f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (Mathf.Abs(hit.point.y - floorY) > 0.6f) return false;
            if (hit.normal.y < 0.85f) return false;
            y = hit.point.y;
            normal = hit.normal;
            return true;
        }

        static bool NearPoi(Vector2 p, float radius)
        {
            foreach (var q in _pois)
                if (new Vector2(q.x - p.x, q.z - p.y).sqrMagnitude < radius * radius) return true;
            return false;
        }

        static bool NearCable(Vector2 p, float groundY, float radius)
        {
            foreach (var q in _cableSamples)
                if (q.y < groundY + 6f && new Vector2(q.x - p.x, q.z - p.y).sqrMagnitude < radius * radius) return true;
            return false;
        }

        static float DistToSpine(Vector2 p)
        {
            float best = float.MaxValue;
            foreach (var (a, b) in _spine)
            {
                Vector2 ab = b - a;
                float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                best = Mathf.Min(best, (a + ab * t - p).magnitude);
            }
            return best;
        }

        /// <summary>置く箱（中心・半分の大きさ・向き）が既存の当たり判定（地形を除く床の上 0.4m 以上）と重ならないか。</summary>
        static bool Free(Vector3 center, Vector3 half, Quaternion rot)
            => !Physics.CheckBox(center, half, rot, ~0, QueryTriggerInteraction.Ignore);

        static void PlaceSlab(Transform root, Vector2 p, Vector2 dir)
        {
            if (!FloorAt(p, out float y, out Vector3 n)) return;
            if (NearPoi(p, 1.5f)) return;
            // 置いた後ろの当たり判定（階段・壁）の上には置かない：床の面と合う所だけ（FloorAt が確認済み）。
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "PavingSlab";
            go.transform.SetParent(root, false);
            go.transform.localScale = new Vector3(1.7f + (float)_rng.NextDouble() * 0.5f, 0.07f, 2.3f + (float)_rng.NextDouble() * 0.5f);
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y), Vector3.up);
            go.transform.position = new Vector3(p.x, y + 0.025f, p.y);
            go.GetComponent<MeshRenderer>().sharedMaterial = _paving;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            _slabs++;
        }

        /// <summary>灯籠：石の柱（鉄の柱＋台座）＋琥珀の火皿。lit なら小さな点光源（影なし）。</summary>
        static void PlaceLamp(Transform root, Vector2 p, bool lit)
        {
            if (!FloorAt(p, out float y, out _)) return;
            if (NearPoi(p, 3.5f) || NearCable(p, y, 1.8f)) return;
            if (!Free(new Vector3(p.x, y + 1.4f, p.y), new Vector3(0.45f, 1.2f, 0.45f), Quaternion.identity)) return;
            var g = new GameObject("Lamp").transform;
            g.SetParent(root, false);
            g.position = new Vector3(p.x, y, p.y);
            var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            post.name = "Post";
            post.transform.SetParent(g, false);
            post.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            post.transform.localScale = new Vector3(0.32f, 0.9f, 0.32f);
            post.GetComponent<MeshRenderer>().sharedMaterial = _iron;
            var bowl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bowl.name = "Bowl";
            bowl.transform.SetParent(g, false);
            bowl.transform.localPosition = new Vector3(0f, 1.85f, 0f);
            bowl.transform.localScale = new Vector3(0.7f, 0.1f, 0.7f);
            bowl.GetComponent<MeshRenderer>().sharedMaterial = _iron;
            Object.DestroyImmediate(bowl.GetComponent<Collider>());
            var flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flame.name = "Flame";
            flame.transform.SetParent(g, false);
            flame.transform.localPosition = new Vector3(0f, 2.1f, 0f);
            flame.transform.localScale = new Vector3(0.42f, 0.55f, 0.42f);
            flame.GetComponent<MeshRenderer>().sharedMaterial = _amber;
            flame.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.DestroyImmediate(flame.GetComponent<Collider>());
            if (lit)
            {
                var light = new GameObject("Light").AddComponent<Light>();
                light.transform.SetParent(g, false);
                light.transform.localPosition = new Vector3(0f, 2.2f, 0f);
                light.type = LightType.Point;
                light.color = new Color(1f, 0.62f, 0.28f);
                light.range = 11f;
                light.intensity = 2.2f;
                light.shadows = LightShadows.None;
                _lights++;
            }
            _lamps++;
        }

        // ================================================================ 戦場の遮蔽物と廃墟

        /// <summary>島ごとの置き方：中心・半径・床の高さ・置く数・置く範囲（半径の割合）。</summary>
        static void BuildCover(TempleKit kit, Transform root)
        {
            Cover(kit, Group(root, "Pier"), FortressLayout.PierCenter, 10f, FortressLayout.PierY, 5, 0.9f);
            Cover(kit, Group(root, "Courtyard"), FortressLayout.CourtyardCenter, 33f, FortressLayout.CourtyardY, 22, 0.95f);
            Cover(kit, Group(root, "Keep"), FortressLayout.KeepCenter, 26f, FortressLayout.KeepY, 16, 0.9f);
            Cover(kit, Group(root, "Dock"), FortressLayout.DockCenter, 19f, FortressLayout.DockY, 12, 0.9f);
            Cover(kit, Group(root, "Battery"), FortressLayout.BatteryCenter, 18f, FortressLayout.BatteryY, 10, 0.9f);
            Cover(kit, Group(root, "AltarGate"), FortressLayout.AltarGateCenter, 8f, FortressLayout.AltarGateY, 4, 0.9f);
        }

        static void Cover(TempleKit kit, Transform root, Vector3 center, float radius, float floor, int count, float spread)
        {
            int placed = 0, tries = 0;
            while (placed < count && tries < count * 40)
            {
                tries++;
                float ang = (float)_rng.NextDouble() * Mathf.PI * 2f;
                float r = Mathf.Sqrt((float)_rng.NextDouble()) * radius * spread;
                Vector2 p = new Vector2(center.x + Mathf.Cos(ang) * r, center.z + Mathf.Sin(ang) * r);
                if (DistToSpine(p) < 4.5f) continue;             // 本道は空ける
                if (!FloorAt(p, out float y, out _) || Mathf.Abs(y - floor) > 0.5f) continue;
                if (NearPoi(p, 4f) || NearCable(p, y, 3f)) continue;
                // 床が島の円の内側であること（縁の崖に近すぎない）。
                if (!FortressLayout.Network.IsWalkable(new Vector3(p.x, 0f, p.y), -3f)) continue;
                int kind = placed % 5;
                if (!PlaceCover(kit, root, kind, p, y)) continue;
                placed++;
                _cover++;
            }
        }

        static bool PlaceCover(TempleKit kit, Transform root, int kind, Vector2 p, float y)
        {
            float yaw = (float)_rng.NextDouble() * 360f;
            var rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 pos = new Vector3(p.x, y, p.y);
            switch (kind)
            {
                case 0: // 崩れた低い壁（長さ 3.5〜5m）：身を隠せる高さ。
                {
                    float len = 3.5f + (float)_rng.NextDouble() * 1.5f;
                    var fwd = rot * Vector3.forward;
                    if (!FlatEnough(p, fwd, len * 0.5f + 0.5f, y)) return false;
                    if (!Free(pos + Vector3.up * 1.3f, new Vector3(0.7f, 0.8f, len * 0.5f + 0.5f), rot)) return false;
                    kit.Wall(root, "CoverWall", pos - fwd * len * 0.5f, pos + fwd * len * 0.5f, y - 0.1f, 1.7f, 0.9f, 0.55f, 0);
                    return true;
                }
                case 1: // 折れた柱
                {
                    if (!Free(pos + Vector3.up * 1.3f, new Vector3(0.9f, 0.8f, 0.9f), Quaternion.identity)) return false;
                    kit.Pillar(root, "RuinPillar", pos, y - 0.1f, 3.4f, 1.1f, true);
                    return true;
                }
                case 2: // 石の塊（2 つ寄せ）。
                {
                    if (!Free(pos + Vector3.up * 1.2f, new Vector3(1.6f, 0.8f, 1.6f), rot)) return false;
                    kit.Platform(root, "RuinBlock", pos, new Vector2(1.7f + (float)_rng.NextDouble() * 0.6f, 1.4f), y - 0.4f, y + 1.1f + (float)_rng.NextDouble() * 0.5f, yaw, 0.25f);
                    kit.Platform(root, "RuinBlock", pos + rot * new Vector3(1.5f, 0f, 0.6f), new Vector2(1.1f, 1.1f), y - 0.4f, y + 0.7f, yaw + 25f, 0.25f);
                    return true;
                }
                case 3: // 樽の寄せ（3 本）。
                {
                    if (!Free(pos + Vector3.up * 1.1f, new Vector3(1.5f, 0.7f, 1.5f), Quaternion.identity)) return false;
                    for (int i = 0; i < 3; i++)
                    {
                        var b = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        b.name = "Barrel";
                        b.transform.SetParent(root, false);
                        Vector2 o = new Vector2((i - 1) * 0.95f, (i % 2) * 0.55f);
                        b.transform.position = pos + rot * new Vector3(o.x, 0.5f, o.y);
                        b.transform.localScale = new Vector3(0.85f, 0.5f, 0.85f);
                        b.GetComponent<MeshRenderer>().sharedMaterial = _iron;
                    }
                    return true;
                }
                default: // 崩れた L 字の壁（2 枚）。
                {
                    var fwd = rot * Vector3.forward;
                    var right = rot * Vector3.right;
                    if (!FlatEnough(p, fwd, 3f, y) || !FlatEnough(p, right, 3f, y)) return false;
                    if (!Free(pos + Vector3.up * 1.3f, new Vector3(3.2f, 0.8f, 3.2f), rot)) return false;
                    kit.Wall(root, "CoverWallL", pos - fwd * 2.2f, pos + fwd * 1.0f, y - 0.1f, 2.1f, 0.9f, 0.5f, 0);
                    kit.Wall(root, "CoverWallL", pos + fwd * 1.0f, pos + fwd * 1.0f + right * 2.8f, y - 0.1f, 1.5f, 0.9f, 0.6f, 0);
                    return true;
                }
            }
        }

        /// <summary>置く向きの両端の床が同じ高さか（坂や縁にまたがない）。</summary>
        static bool FlatEnough(Vector2 p, Vector3 dir, float half, float y)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                Vector2 q = p + new Vector2(dir.x, dir.z) * (half * s);
                if (!FloorAt(q, out float gy, out _) || Mathf.Abs(gy - y) > 0.4f) return false;
            }
            return true;
        }
    }
}

using System.Collections.Generic;
using TinkerTinker.Combat;
using TinkerTinker.GameFlow;
using TinkerTinker.Grunt;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Harbor
{
    /// <summary>
    /// 第 2 章の拠点ごとの決まり（BaseCampRule）を付け、決まりに使う仕掛けを組み立てる（HarborBuilder.BuildEncounters から呼ぶ。
    /// シーンの <c>CampRules</c> を作り直す）。
    ///
    ///  ・市場の拠点＝<b>潮の拠点</b>：楔が水に浸かっている間は守備隊が潜り兵ばかりで、倒しても数えない（水門を両方開けて潮を引かせる）。
    ///  ・造船所の拠点＝<b>起重機の拠点</b>：拠点兵長は大盾の重装兵（HP 3 倍）。拠点の北に起重機を立て、吊り荷を落とす所を地面の輪で示す。
    ///  ・倉庫街の拠点＝<b>狼煙の拠点</b>：拠点の南西に狼煙台。踏み込むと火が入り、35 秒以内に壊さないと増援。
    /// 【なぜこの 3 つか】「第 2 章は 1 章の焼き直し」（2026-10-06）への答え。港ならではの物（潮・造船所の起重機・倉庫街の狼煙）を使い、
    ///   拠点ごとに攻め方を変える：市場は謎解き（潮）が戦いを楽にし、造船所は地形を使い、倉庫街は急いで中へ踏み込む。
    /// </summary>
    internal static class CampRuleBuilder
    {
        const string RootName = "CampRules";
        const string Wood = "Assets/ToonScapes/Spring Isles/Prefabs/Props/Wood Props/";
        const string WoodPillar = Wood + "TSI_Wood_Pillar_01A";
        const string Crate = Wood + "TSI_Wood_Crate_02A";
        const string Mat = "Assets/_Dev/ShaderLab/Materials/";
        const string AmberGlowPath = Mat + "AncientGlowAmber.mat";

        /// <summary>起重機の吊り荷が落ちる所（造船所の拠点の中心からのずれ。楔の台座の北）。</summary>
        static readonly Vector3 DropOffset = new Vector3(0f, 0f, 5f);
        /// <summary>狼煙台（倉庫街の拠点の中心からのずれ。市場から来る道＝東の反対の南西＝守備隊の向こう側）。</summary>
        static readonly Vector3 BeaconOffset = new Vector3(-5f, 0f, -3f);
        const float CraneRadius = 4.5f;
        const float HangHeight = 7f;

        public static void Build(BaseCamp[] camps, Terrain terrain, int envLayer)
        {
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(RootName).transform;
            var ctx = new BossArenaBuilder.Ctx(terrain, new System.Random(91));
            var cranes = new List<CraneTrap>();

            foreach (var camp in camps)
            {
                if (camp == null) continue;
                string name = camp.DisplayName;
                if (name.Contains("市場"))
                    SetRule(camp, BaseCampRule.TideGuarded, "", 1f, null);
                else if (name.Contains("造船所"))
                {
                    cranes.Add(BuildCrane(ctx, root, camp.Center, envLayer));
                    SetRule(camp, BaseCampRule.Crane, "重装兵", 3f, null);
                }
                else if (name.Contains("倉庫街"))
                    SetRule(camp, BaseCampRule.Beacon, "", 1f, BuildBeacon(ctx, root, camp.Center, envLayer));
            }

            var flow = Object.FindFirstObjectByType<GameFlowConfig>();
            if (flow != null)
            {
                flow.SetCranes(cranes.ToArray());
                EditorUtility.SetDirty(flow);
            }
            Debug.Log($"[CampRuleBuilder] 拠点の決まりを付けました（起重機 {cranes.Count}）。");
        }

        static void SetRule(BaseCamp camp, BaseCampRule rule, string commander, float hpScale, SignalBeacon beacon)
        {
            var so = new SerializedObject(camp);
            so.FindProperty("_rule").enumValueIndex = (int)rule;
            so.FindProperty("_commanderVariant").stringValue = commander;
            so.FindProperty("_commanderHpScale").floatValue = hpScale;
            so.FindProperty("_beacon").objectReferenceValue = beacon;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------------------------------------------------------- 起重機

        /// <summary>
        /// 起重機：太い柱＋腕木＋鎖で吊った木箱、落ちる所の輪、操作台（石の台＋倒れる取っ手＋琥珀の光の溝）。
        /// 柱は落ちる所の西 6.5m（東の船渠の岸には足場が並んでいるので、市場から来る道の側）、操作台は柱の脇＝落ちる所から 8m 離す
        /// （自分は巻き込まれない距離）。
        /// </summary>
        static CraneTrap BuildCrane(BossArenaBuilder.Ctx ctx, Transform root, Vector3 campCenter, int envLayer)
        {
            var go = new GameObject("Crane_Shipyard");
            go.transform.SetParent(root, false);
            Vector3 drop = ctx.Ground(campCenter + DropOffset);
            Vector3 pillar = ctx.Ground(drop + new Vector3(-6.5f, 0f, 0f));
            go.transform.position = drop;

            const float armY = 10.4f;
            SetLayer(ctx.SpawnFit(WoodPillar, pillar, new Vector3(0.8f, armY + 0.6f, 0.8f), go.transform), envLayer);
            SetLayer(ctx.SpawnFit(WoodPillar, new Vector3(pillar.x + 3.25f, pillar.y + armY, pillar.z), new Vector3(7.5f, 0.45f, 0.45f), go.transform), envLayer);
            // 斜めの支え（柱と腕の付け根の三角）。
            var brace = ctx.SpawnFit(WoodPillar, pillar + new Vector3(1.1f, armY - 2f, 0f), new Vector3(0.25f, 2.6f, 0.25f), go.transform);
            if (brace != null) { brace.transform.RotateAround(pillar + Vector3.up * (armY - 0.7f), Vector3.forward, 35f); SetLayer(brace, envLayer); }

            var chainTop = new GameObject("ChainTop").transform;
            chainTop.SetParent(go.transform, false);
            chainTop.position = new Vector3(drop.x, pillar.y + armY - 0.2f, drop.z);

            // 吊り荷：木箱（当たり判定は消す＝落ちている箱にプレイヤーが乗ったり押されたりしない。当たりは CraneTrap が輪で取る）。
            var load = new GameObject("Load").transform;
            load.SetParent(go.transform, false);
            load.position = drop + Vector3.up * 0.9f;
            var crate = ctx.SpawnByHeight(Crate, drop, 1.8f, load);
            load.position = drop + Vector3.up * (0.9f + HangHeight); // 吊った高さに置いておく（編集中の見た目。実行時は CraneTrap が置く）
            if (crate != null) foreach (var c in crate.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);

            var chain = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            chain.name = "Chain";
            Object.DestroyImmediate(chain.GetComponent<Collider>());
            chain.transform.SetParent(go.transform, false);
            var frame = AssetDatabase.LoadAssetAtPath<Material>(Mat + "GruntFrame.mat");
            if (frame != null) chain.GetComponent<MeshRenderer>().sharedMaterial = frame;

            // 落ちる所の輪（着弾予告と同じ GroundMarker）。いつも見えている＝「ここへ誘え」。
            var marker = GameObject.CreatePrimitive(PrimitiveType.Quad);
            marker.name = "DropMarker";
            Object.DestroyImmediate(marker.GetComponent<Collider>());
            marker.transform.SetParent(go.transform, false);
            marker.transform.position = drop + Vector3.up * 0.06f;
            marker.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            marker.transform.localScale = Vector3.one * CraneRadius * 2f;
            var markerR = marker.GetComponent<MeshRenderer>();
            markerR.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Mat + "GroundMarker.mat");
            markerR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 操作台：石の台＋取っ手（根元を軸に倒れる）＋琥珀の光の溝＋小さな灯り。
            Vector3 leverPos = ctx.Ground(pillar + new Vector3(-1.2f, 0f, 3.5f));
            var lever = new GameObject("Lever").transform;
            lever.SetParent(go.transform, false);
            lever.position = leverPos;
            SetLayer(ctx.SpawnFit(BossArenaBuilder.PillarBlock, leverPos, new Vector3(0.7f, 1.0f, 0.7f), lever), envLayer);
            var handle = new GameObject("Handle").transform;
            handle.SetParent(lever, false);
            handle.position = leverPos + Vector3.up * 1.0f;
            handle.localRotation = Quaternion.Euler(40f, 0f, 0f);
            var stick = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stick.name = "Stick";
            Object.DestroyImmediate(stick.GetComponent<Collider>());
            stick.transform.SetParent(handle, false);
            stick.transform.localPosition = Vector3.up * 0.45f;
            stick.transform.localScale = new Vector3(0.1f, 0.9f, 0.1f);
            if (frame != null) stick.GetComponent<MeshRenderer>().sharedMaterial = frame;
            var glow = BossArenaBuilder.AddGlowStrip(lever, leverPos + new Vector3(0f, 0.55f, -0.37f), new Vector3(0.12f, 0.6f, 0.04f));
            glow.sharedMaterial = AmberGlow();
            AddLight(lever, leverPos + Vector3.up * 1.2f, 3f, 0.9f);

            var trap = go.AddComponent<CraneTrap>();
            trap.Configure(lever, handle, load, go.transform, markerR, chain.transform, chainTop, HangHeight, CraneRadius);
            return trap;
        }

        // ---------------------------------------------------------------- 狼煙台

        /// <summary>
        /// 狼煙台：石の台座＋火皿＋琥珀の火（AncientGlow）＋立ち上る狼煙（拠点の光の柱と同じ筒・赤橙）＋斬れる当たり判定（Hurtbox）。
        /// </summary>
        static SignalBeacon BuildBeacon(BossArenaBuilder.Ctx ctx, Transform root, Vector3 campCenter, int envLayer)
        {
            var go = new GameObject("Beacon_Warehouse");
            go.transform.SetParent(root, false);
            Vector3 p = ctx.Ground(campCenter + BeaconOffset);
            go.transform.position = p;

            var body = new GameObject("Body").transform;
            body.SetParent(go.transform, false);
            body.position = p;
            // 拠点の楔（2m 強）と並んでも目立つ大きさ（高さ 2.2m の台座＋火皿＋大きな火）。
            SetLayer(ctx.SpawnFit(BossArenaBuilder.PillarBlock, p, new Vector3(1.8f, 1.9f, 1.8f), body), envLayer);
            SetLayer(ctx.SpawnFit(BossArenaBuilder.PillarBlock, p + Vector3.up * 1.9f, new Vector3(1.5f, 0.3f, 1.5f), body), envLayer);
            var flame = BossArenaBuilder.AddGlowStrip(body, p + Vector3.up * 2.6f, new Vector3(1.0f, 0.9f, 1.0f));
            flame.name = "Flame";
            flame.sharedMaterial = AmberGlow();

            // 狼煙：拠点の光の柱の筒（根元が原点・高さ 40m）。SignalBeacon が燃えた割合で縦に伸ばす。
            var smoke = new GameObject("Smoke");
            smoke.transform.SetParent(go.transform, false);
            smoke.transform.position = p + Vector3.up * 2.4f;
            smoke.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Dev/Features/Grunt/Meshes/Camp_Beam.asset");
            var smokeR = smoke.AddComponent<MeshRenderer>();
            smokeR.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Mat + "BaseCampBeam.mat");
            smokeR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            smokeR.receiveShadows = false;
            smoke.SetActive(false);

            // 斬れる当たり判定（雑魚と同じ Hurtbox レイヤー＝刃・技が当たる）。
            var hbGo = new GameObject("Hurtbox");
            hbGo.transform.SetParent(go.transform, false);
            hbGo.transform.position = p;
            hbGo.layer = LayerMask.NameToLayer("Hurtbox");
            var cap = hbGo.AddComponent<CapsuleCollider>();
            cap.isTrigger = true;
            cap.radius = 1.1f;
            cap.height = 3f;
            cap.center = Vector3.up * 1.5f;
            hbGo.AddComponent<Hurtbox>();

            var light = AddLight(go.transform, p + Vector3.up * 2f, 6f, 1.4f);

            var beacon = go.AddComponent<SignalBeacon>();
            var so = new SerializedObject(beacon);
            var flames = so.FindProperty("_flames");
            flames.arraySize = 1;
            flames.GetArrayElementAtIndex(0).objectReferenceValue = flame;
            so.FindProperty("_smoke").objectReferenceValue = smoke.transform;
            so.FindProperty("_body").objectReferenceValue = body;
            so.FindProperty("_light").objectReferenceValue = light;
            so.ApplyModifiedPropertiesWithoutUndo();
            return beacon;
        }

        // ---------------------------------------------------------------- 道具

        static Light AddLight(Transform parent, Vector3 at, float range, float intensity)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.6f, 0.28f);
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        /// <summary>琥珀色の光の溝（AncientGlow の複製。仕掛け＝「触れる物」の色。遺跡の道しるべのシアン・敵の赤と見分ける）。</summary>
        static Material AmberGlow()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AmberGlowPath);
            if (m != null) return m;
            m = new Material(Shader.Find("Tinker/AncientGlow")) { name = "AncientGlowAmber" };
            m.SetColor("_Color", new Color(2.8f, 1.1f, 0.3f, 1f));
            m.SetFloat("_Mode", 0f);
            AssetDatabase.CreateAsset(m, AmberGlowPath);
            return m;
        }

        static void SetLayer(GameObject go, int layer)
        {
            if (go == null || layer < 0) return;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }
    }
}

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Harbor
{
    /// <summary>
    /// 第 2 章のボス部屋「沖の祭殿」を組み立てる（HarborBuilder から呼ぶ。シーンの <c>ShrineArena</c> を作り直す）。
    ///
    /// 【作り】第 1 章のボス部屋（BossArenaBuilder）の道具をそのまま使う：丸い石畳・光る回路の円盤・門（柱 2 本＋梁）と
    ///  エネルギー障壁（霧の門）・石の壁の輪（崩れた区画は瓦礫）・光の溝の入ったオベリスク・灯り。
    ///  門は南（防波堤が着く側）。壁は床（半径 26m の陸）の内側の半径 21m。
    /// 【光】遺跡の光は赤（侵された番人）で始まり、撃破で水色へ戻る（BossArena の _corruptedColor → _purifiedColor）。
    /// 【潮】第 2 形態で祭殿に潮が満ちる水面（円盤、ToonWater）。高さは TideConfig が水位に合わせ、満ちていない時は隠す。
    /// 【門の施錠】第 2 章は拠点の制圧を条件にしない（潮を引かせて防波堤を渡ることが条件）。
    /// </summary>
    internal static class ShrineArenaBuilder
    {
        const string RootName = "ShrineArena";
        public const float WallRadius = 21f;
        public const float TriggerRadius = 16f;   // 門をくぐって数歩で戦闘開始
        const float GateDeg = 270f;               // 南（防波堤の側）
        const float GateWidth = 6f;
        const float ArchHeight = 6.5f;
        const float WallHeight = 3.8f;
        const float FloorDiameter = 26f;
        public const float FloodLevel = 1.55f;    // 床（1m）の上 0.55m＝膝下の浅瀬（足が重い・電撃が伝う）

        static Vector3 Center => HarborLayout.ShrineCenter;
        static Vector3 GateDir => new Vector3(Mathf.Cos(GateDeg * Mathf.Deg2Rad), 0f, Mathf.Sin(GateDeg * Mathf.Deg2Rad));

        /// <summary>ボスが待つ所（部屋の奥＝門の反対側）と、門の方を向く向き。</summary>
        public static Vector3 BossSpot => Center - GateDir * 7f;
        public static Quaternion BossFacing => Quaternion.LookRotation(GateDir);

        /// <summary>祭殿を組む。BossArena と、潮が満ちる水面（円盤）を返す。</summary>
        public static TinkerTinker.Boss.BossArena Build(Terrain terrain, int envLayer, out Transform floodWater)
        {
            floodWater = null;
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            if (!BossArenaBuilder.KitAvailable())
            {
                Debug.LogWarning("[ShrineArenaBuilder] ToonScapes の Stone Kit がありません（THIRDPARTY_ASSETS.md 参照）。祭殿の壁と門は作りません。");
                return null;
            }

            var ctx = new BossArenaBuilder.Ctx(terrain, new System.Random(17));
            var root = new GameObject(RootName);
            Vector3 center = ctx.Ground(Center);
            root.transform.position = center;
            var glows = new List<Renderer>();

            // --- 床：丸い石畳と光る回路の円盤 ---
            var floor = ctx.SpawnByWidth(BossArenaBuilder.Kit + "TSI_Round_Stone_Floor_01A", center + Vector3.up * 0.03f, FloorDiameter, root.transform);
            if (floor != null) floor.name = "Floor";
            var circuit = GameObject.CreatePrimitive(PrimitiveType.Quad);
            circuit.name = "FloorCircuit";
            Object.DestroyImmediate(circuit.GetComponent<MeshCollider>());
            circuit.transform.SetParent(root.transform, true);
            circuit.transform.SetPositionAndRotation(center + Vector3.up * 0.06f, Quaternion.Euler(90f, 0f, 0f));
            circuit.transform.localScale = new Vector3(FloorDiameter * 0.95f, FloorDiameter * 0.95f, 1f);
            BossArenaBuilder.SetupGlowRenderer(circuit.GetComponent<MeshRenderer>(), BossArenaBuilder.GlowMaterial(BossArenaBuilder.CircuitMaterialPath, 1f));
            glows.Add(circuit.GetComponent<MeshRenderer>());

            // --- 門と障壁（南）。BuildGate は南北に通る向きで組むので、原点で組んでから門の位置へ移して回す ---
            Vector3 gatePos = ctx.Ground(Center + GateDir * WallRadius);
            var gateRoot = new GameObject("GateRoot").transform;
            gateRoot.SetParent(root.transform, true);
            var fog = BossArenaBuilder.BuildGate(ctx, gateRoot, Vector3.zero, GateWidth, ArchHeight, glows);
            gateRoot.SetPositionAndRotation(gatePos, Quaternion.LookRotation(GateDir));

            // --- 壁の輪（門の所は空ける。4 区画は崩れて瓦礫）---
            BossArenaBuilder.BuildWalls(ctx, root.transform, Center, WallRadius, WallHeight, GateDeg, GateWidth + 3.2f, 4);

            // --- オベリスク：壁沿いに 6 基＋防波堤の着く所に左右 1 基ずつ ---
            var lights = new List<Vector3>();
            for (int i = 0; i < 6; i++)
            {
                float a = Mathf.Deg2Rad * (GateDeg + 35f + i * 58f);
                Vector3 p = ctx.Ground(Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (WallRadius - 2.2f));
                glows.Add(BossArenaBuilder.BuildObelisk(ctx, root.transform, p, 3.6f));
                if (i % 2 == 0) lights.Add(p + Vector3.up * 3f);
            }
            Vector3 side = Vector3.Cross(Vector3.up, GateDir);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 p = ctx.Ground(gatePos + GateDir * 4f + side * s * 4.2f);
                glows.Add(BossArenaBuilder.BuildObelisk(ctx, root.transform, p, 3f));
            }
            foreach (var lp in lights) BossArenaBuilder.AddLanternLight(root.transform, lp);

            // --- 第 2 形態で満ちる潮の水面（円盤＝平たくした円柱。当たり判定なし）---
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "FloodWater";
            Object.DestroyImmediate(disc.GetComponent<Collider>());
            disc.transform.SetParent(root.transform, true);
            disc.transform.position = new Vector3(Center.x, FloodLevel, Center.z);
            disc.transform.localScale = new Vector3(WallRadius * 2f, 0.002f, WallRadius * 2f);
            var dr = disc.GetComponent<MeshRenderer>();
            dr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Dev/ShaderLab/Materials/ToonWater.mat");
            dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dr.receiveShadows = false;
            disc.SetActive(false);
            floodWater = disc.transform;

            // --- 判定（BossArena）：拠点の制圧を条件にしない ---
            var arena = root.AddComponent<TinkerTinker.Boss.BossArena>();
            var so = new SerializedObject(arena);
            so.FindProperty("_radius").floatValue = TriggerRadius;
            so.FindProperty("_lockUntilBasesCaptured").boolValue = false;
            var gates = so.FindProperty("_gates");
            gates.arraySize = 1;
            gates.GetArrayElementAtIndex(0).objectReferenceValue = fog;
            var glowProp = so.FindProperty("_glows");
            glowProp.arraySize = glows.Count;
            for (int i = 0; i < glows.Count; i++) glowProp.GetArrayElementAtIndex(i).objectReferenceValue = glows[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            if (envLayer >= 0)
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t != disc.transform) t.gameObject.layer = envLayer;
            return arena;
        }

        /// <summary>潮の設定に、祭殿の満ちる円を足す。</summary>
        public static void AddFlood(ref TinkerTinker.Tide.TideSettings s)
        {
            s.FloodCenter = new Vector2(Center.x, Center.z);
            s.FloodRadius = WallRadius;
            s.FloodLevel = FloodLevel;
        }
    }
}

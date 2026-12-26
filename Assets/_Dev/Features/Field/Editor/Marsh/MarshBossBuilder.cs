using TinkerTinker.Boss;
using TinkerTinker.Lantern;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Field.Editor.Marsh
{
    /// <summary>
    /// 第 3 章④：霧の炉の祭殿（ボス部屋）と、ボス「霧喰らいのバトラクス」（カエル、Boss/Editor/FrogBuilder）を置く。
    /// 沼の組み立て（MarshBuilder）の中で、灯籠・群れの後に呼ばれる（赤い霧の壁と祭殿の残り火の灯籠を使うため）。
    ///
    /// 【部屋】中心＝祭殿の中心、半径 19m（柱の輪 23m の内側）。祭殿に入るとカエルが霧の上から落ちてきて、入口が閉じる。
    ///  入口の戦いの霧の門は、赤い霧の壁（LanternSeal、大灯籠 3 つで晴れる）の 1.5m 内側に別に置く
    ///  （赤い霧の壁は灯籠の決まりで開け閉めするので、ボス部屋の封印と同じ門を使うと、拠点の施錠の処理で開いてしまう）。
    ///  戦闘前は薄い赤い霧で通り抜けられる＝「この先にボスがいる」の合図（フロムゲーの霧の門）。
    /// 【第 2 形態】BossArena._fog に霧を渡す＝カエルが第 2 形態になると祭殿の霧が 3 倍に濃くなる（MarshFogController.SetBoost）。
    /// </summary>
    internal static class MarshBossBuilder
    {
        const string RootName = "FurnaceArena";
        const float ArenaRadius = 19f;

        public static void Build(Terrain terrain, MarshFogController fog)
        {
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            if (terrain == null) return;
            var ctx = new BossArenaBuilder.Ctx(terrain, new System.Random(5505));
            var root = new GameObject(RootName).transform;
            root.position = ctx.Ground(MarshLayout.FurnaceCenter);

            // 戦いの霧の門：赤い霧の壁の 1.5m 内側（祭殿の側）。
            var gates = new System.Collections.Generic.List<FogGate>();
            foreach (var (pos, dir, width) in LanternBuilder.SealGates)
            {
                Vector3 p = ctx.Ground(pos + dir.normalized * 1.5f);
                var gate = BossArenaBuilder.BuildFogGate(root, p + Vector3.down * 1.5f, width, 11.5f);
                gate.transform.rotation = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z));
                var r = gate.GetComponent<Renderer>();
                r.sharedMaterial = LanternBuilder.RedFogMaterial(r.sharedMaterial);
                gates.Add(gate);
            }

            var arena = root.gameObject.AddComponent<BossArena>();
            var so = new SerializedObject(arena);
            so.FindProperty("_radius").floatValue = ArenaRadius;
            so.FindProperty("_lockUntilBasesCaptured").boolValue = false; // ボスへの道の条件は大灯籠 3 つ（赤い霧の壁）
            var g = so.FindProperty("_gates");
            g.arraySize = gates.Count;
            for (int i = 0; i < gates.Count; i++) g.GetArrayElementAtIndex(i).objectReferenceValue = gates[i];
            so.FindProperty("_fog").objectReferenceValue = fog;
            so.FindProperty("_fogBoostRadius").floatValue = 26f;
            so.FindProperty("_fogBoostAmount").floatValue = 2.2f;
            so.ApplyModifiedPropertiesWithoutUndo();

            // カエル：祭殿の奥（煙突の手前）から南の入口を向いて待つ。
            Vector3 spot = ctx.Ground(MarshLayout.FurnaceCenter + new Vector3(0f, 0f, 5f));
            TinkerTinker.Boss.EditorTools.FrogBuilder.Build(spot, Quaternion.LookRotation(Vector3.back), arena);
        }
    }
}

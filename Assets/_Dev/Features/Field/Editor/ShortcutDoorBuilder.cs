using TinkerTinker.Travel;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Field.Editor
{
    /// <summary>
    /// 近道の扉（ShortcutDoor）を組む：石の柱 2 本＋梁、間に光の封印が刻まれた石の板（当たり判定付き。開くと地面へ沈む）。
    /// 原点で組んでから位置へ移し、+Z（開けられる側）を openSide へ向ける。
    /// </summary>
    internal static class ShortcutDoorBuilder
    {
        const float Height = 4f;

        internal static ShortcutDoor Build(BossArenaBuilder.Ctx ctx, Transform parent, Vector3 position, Vector3 openSide, float width,
                                           string id, int envLayer)
        {
            var root = new GameObject("ShortcutDoor_" + id).transform;
            root.SetParent(parent, true);

            // 柱と梁。
            for (int side = -1; side <= 1; side += 2)
            {
                ctx.SpawnFit(BossArenaBuilder.PillarBlock, new Vector3(side * (width * 0.5f + 0.7f), 0f, 0f), new Vector3(1.4f, Height + 0.6f, 1.4f), root);
            }
            ctx.SpawnFit(BossArenaBuilder.Kit + "TSI_Stone_Wall_Straight_01A", new Vector3(0f, Height + 0.6f, 0f), new Vector3(width + 3f, 0.9f, 1.6f), root);

            // 石の板（開くと沈む）。外側の面に封印の光（縦 1 本＋横 1 本の十字）。
            var slab = new GameObject("Slab").transform;
            slab.SetParent(root, false);
            ctx.SpawnFit(BossArenaBuilder.Kit + "TSI_Stone_Wall_Straight_01A", Vector3.zero, new Vector3(width + 0.3f, Height, 0.7f), slab);
            BossArenaBuilder.AddGlowStrip(slab, new Vector3(0f, Height * 0.5f, 0.37f), new Vector3(0.14f, Height * 0.7f, 0.04f));
            BossArenaBuilder.AddGlowStrip(slab, new Vector3(0f, Height * 0.62f, 0.37f), new Vector3(width * 0.6f, 0.14f, 0.04f));
            var blockerGo = new GameObject("Blocker");
            blockerGo.transform.SetParent(slab, false);
            var box = blockerGo.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, Height * 0.5f, 0f);
            box.size = new Vector3(width + 0.4f, Height + 2f, 1f); // 少し高く＝跳び越えられない

            root.SetPositionAndRotation(position, Quaternion.LookRotation(openSide.normalized, Vector3.up));
            if (envLayer >= 0)
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = envLayer;

            var door = root.gameObject.AddComponent<ShortcutDoor>();
            door.Configure(id, slab, box, Height + 0.5f);
            EditorUtility.SetDirty(door);
            return door;
        }
    }
}

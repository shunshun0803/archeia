using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Grunt.EditorTools
{
    /// <summary>
    /// 雷槍兵（第 5 章）のプレハブ <c>GruntStormSpear</c> を組み立てる。メニュー <c>Tinker/Grunt/Build Storm Spear</c>（Build Variants とは別に何度でも実行できる）。
    ///
    /// 【作り】剣兵のプレハブから派生。剣のメッシュは隠し（剣の GameObject は当たり判定 SwordHitbox の基準なので残す）、
    ///  手の武器の骨（Weapon_Sword。刃は -Y 方向へ伸びる）の子に、コードで作った長い槍を付ける。
    ///  プロジェクトに槍のメッシュ（Frank の槍）はあるが、スキンメッシュの武将用で雑魚の手へは付けにくいので、
    ///  箱を組んだ十字の穂先＋柄＋石突き＋穂の根元の光る結晶にした（ほかの装甲部品と同じ作り・同じ AncientMachine の材質）。
    ///  当たり判定の線（BladeBase→BladeTip）は槍の長さに合わせて伸ばす。
    /// 【見分け】頭の上の避雷針の冠＋紫がかった白の光＋長い槍。帯電中は View が光を強める（GruntView.SetCharged）。
    /// 【アニメ】剣兵のものをそのまま使う（突きは剣の振りの再生。槍は長いので間合い AttackRange を 2.9m にしてある）。
    /// </summary>
    public static partial class GruntVariantBuilder
    {
        // 槍の寸法（Weapon_Sword のローカル。-Y が槍先）。握りは手の位置（原点）。
        const float SpearButt = 0.7f;       // 石突きまでの長さ（手の後ろ）
        const float SpearShaft = 2.3f;      // 柄の長さ（石突きから穂の根元）
        const float SpearHead = 0.42f;      // 穂先の長さ
        const float SpearTipY = -(SpearShaft + SpearHead - SpearButt); // 槍先の位置（≒ -2.02）

        [MenuItem("Tinker/Grunt/Build Storm Spear")]
        public static void BuildStormSpearMenu()
        {
            var soldier = AssetDatabase.LoadAssetAtPath<GameObject>(SoldierPath);
            if (soldier == null) { Debug.LogWarning("[GruntVariantBuilder] 剣兵のプレハブが見つかりません。"); return; }
            GruntArmorBuilder.ResetMeshCache();
            var mats = GruntArmorBuilder.PrepareMaterials();
            BuildStormSpear(soldier, mats);
            AssetDatabase.SaveAssets();
            Debug.Log("[GruntVariantBuilder] 雷槍兵（GruntStormSpear）を組み立てました。");
        }

        /// <summary>雷槍兵の派生プレハブを作る（Build Variants の中からも呼ぶ）。</summary>
        static void BuildStormSpear(GameObject soldier, System.Collections.Generic.Dictionary<GruntArmorBuilder.Kind, GruntArmorBuilder.MatSet> mats)
        {
            MakeVariant(soldier, "GruntStormSpear", go =>
            {
                SetWeapons(go, sword: false, kite: false, round: false, axe: false);
                Dress(go, GruntArmorBuilder.Kind.StormSpear, mats);
                AttachSpear(go, mats[GruntArmorBuilder.Kind.StormSpear]);
                var view = go.GetComponent<GruntView>();
                var so = new SerializedObject(view);
                so.FindProperty("_bodyRadius").floatValue = 0.4f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        static void AttachSpear(GameObject go, GruntArmorBuilder.MatSet m)
        {
            var hand = Find(go.transform, "Weapon_Sword");
            if (hand == null) { Debug.LogWarning("[GruntVariantBuilder] Weapon_Sword が見つかりません（槍を付けられません）。"); return; }
            // 前回の槍は消す（何度実行しても同じ結果）。
            for (int i = hand.childCount - 1; i >= 0; i--)
                if (hand.GetChild(i).name == "MP_StormSpear") Object.DestroyImmediate(hand.GetChild(i).gameObject);

            // 槍の根。ローカル +Y を手の骨の -Y（刃の向き）へ向ける（X 軸まわりに 180°）。位置は石突きの位置。
            var root = new GameObject("MP_StormSpear").transform;
            root.SetParent(hand, false);
            root.localPosition = new Vector3(0f, SpearButt, 0f);
            root.localRotation = Quaternion.Euler(180f, 0f, 0f);
            root.gameObject.layer = go.layer;

            Part(root, "Shaft", Mesh("SpearShaft", () => MachineMeshFactory.TaperedBox("SpearShaft", new Vector3(0.05f, SpearShaft, 0.05f), new Vector2(0.9f, 0.9f))), Vector3.zero, Vector3.zero, m.Armor);
            Part(root, "Butt", Mesh("SpearButt", () => MachineMeshFactory.TaperedBox("SpearButt", new Vector3(0.075f, 0.14f, 0.075f), new Vector2(0.6f, 0.6f))), new Vector3(0f, -0.06f, 0f), Vector3.zero, m.Plate);
            // 穂先：箱を十字に 2 枚（どの向きから見ても刃に見える）。根元が広く先が尖る。
            var head = Mesh("SpearHead", () => MachineMeshFactory.TaperedBox("SpearHead", new Vector3(0.13f, SpearHead, 0.02f), new Vector2(0.05f, 1f)));
            Part(root, "HeadA", head, new Vector3(0f, SpearShaft, 0f), Vector3.zero, m.Blade);
            Part(root, "HeadB", head, new Vector3(0f, SpearShaft, 0f), new Vector3(0f, 90f, 0f), m.Blade);
            // 穂の根元の鍔と、そこに浮かぶ雷の結晶（光る＝避雷針の穂）。
            Part(root, "Guard", Mesh("SpearGuard", () => MachineMeshFactory.TaperedBox("SpearGuard", new Vector3(0.11f, 0.05f, 0.11f), new Vector2(0.7f, 0.7f))), new Vector3(0f, SpearShaft - 0.03f, 0f), Vector3.zero, m.Plate);
            Part(root, "Gem", Mesh("SpearGem", () => MachineMeshFactory.Crystal("SpearGem", 0.032f, 0.1f)), new Vector3(0f, SpearShaft - 0.12f, 0.05f), Vector3.zero, m.Core);

            // 当たり判定の線を槍の長さに伸ばす（SwordHitbox の _start/_end が指す BladeBase/BladeTip）。
            var baseT = Find(hand, "BladeBase");
            var tipT = Find(hand, "BladeTip");
            if (baseT != null) baseT.localPosition = new Vector3(0f, -0.5f, 0f);
            if (tipT != null) tipT.localPosition = new Vector3(0f, SpearTipY, 0f);
        }

        static void Part(Transform parent, string name, Mesh mesh, Vector3 pos, Vector3 euler, Material mat)
        {
            var go = new GameObject("MP_Spear" + name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.layer = parent.gameObject.layer;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 細い部品の影は数十体で重いだけ
        }

        static Mesh Mesh(string name, System.Func<Mesh> make)
        {
            var mesh = make();
            mesh.name = "Machine_" + name;
            return MachineMeshFactory.Save(mesh);
        }
    }
}

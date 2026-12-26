using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Grunt.EditorTools
{
    /// <summary>
    /// 雑魚を「遺跡の機械兵」に見せるための、マテリアル（AncientMachine シェーダー）と装甲部品の組み立て。
    /// GruntVariantBuilder（メニュー <c>Tinker/Grunt/Build Variants</c>）から呼ばれる。何度実行しても同じ結果になる。
    ///
    /// 【見た目の方針】元のモデルは細身のマネキン。そこに石と青銅の装甲を骨ごとに付けて、体の輪郭（シルエット）を変える。
    ///  ・全種類共通：前腕の籠手・すね当て・腰の草摺・胸当て＋浮かぶ核の結晶・背中の動力箱。
    ///  ・種類ごとの特徴（遠目でも見分けられるよう、頭と肩の形を変える）：
    ///      剣兵＝頭の後ろへ流れるヒレ、小さな肩当て
    ///      盾兵＝兜と眉庇、二段の大きな肩当て、腿の側板（がっしり）
    ///      射手＝頭の後ろに回る二重の光輪、側頭のアンテナ、肩の上に浮かぶ結晶（細身）
    ///      隊長＝二本角と冠、棘付きの大肩当て、背中の大きな二重光輪、腿の側板
    ///  ・光の色（回路の溝・核・顔）は種類ごと：剣兵＝シアン、盾兵＝青、射手＝赤橙、隊長＝金。
    ///
    /// 【部品の付け方】部品は骨の子に置く（手足と一緒に動く＝走っても体にめり込まない硬い装甲）。
    ///  位置は「立ち姿勢（A ポーズ）の体の座標」で書き、骨に付け替える（worldPositionStays）。
    ///  手足の部品は骨から次の骨への向きに沿わせる（Limb）。寸法は元のモデルの実測値に合わせてある：
    ///  身長 1.68m・頭の天辺 1.675m・頭の前面 z=0.114・胸の前面 z=0.123・腕の太さ 半径 0.04m。
    ///
    /// 【プレハブの親子関係】剣兵のプレハブに付けた部品は派生プレハブ（盾兵など）にも引き継がれる。
    ///  共通部品（名前が MP_Common_）は引き継いだままマテリアルだけ種類の色に差し替え、
    ///  剣兵専用の部品（MP_Soldier_）は派生プレハブで非表示にして、種類ごとの部品を足す。
    /// </summary>
    public static class GruntArmorBuilder
    {
        public enum Kind { Soldier, Shield, Archer, Captain, Heavy, Diver, Shade, StormSpear }

        /// <summary>
        /// 既存の雑魚プレハブの装甲部品（名前が MP_ で始まる MeshRenderer）の影を切る。Build Variants をやり直さずに反映するため。
        /// 体の SkinnedMeshRenderer は触らない（影を残す）。何回呼んでも同じ結果。
        /// </summary>
        [UnityEditor.MenuItem("Tinker/Grunt/Disable Armor Part Shadows")]
        public static void DisableArmorPartShadows()
        {
            string[] names = { "GruntSoldier", "GruntShield", "GruntArcher", "GruntCaptain", "GruntHeavy", "GruntDiver", "GruntShade" };
            foreach (var n in names)
            {
                string path = "Assets/_Dev/Features/Grunt/" + n + ".prefab";
                var root = UnityEditor.PrefabUtility.LoadPrefabContents(path);
                int changed = 0;
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!r.gameObject.name.StartsWith("MP_")) continue;
                    if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off) continue;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    changed++;
                }
                if (changed > 0) UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, path);
                UnityEditor.PrefabUtility.UnloadPrefabContents(root);
                Debug.Log("[GruntArmorBuilder] " + n + ": 影を切った部品 " + changed + " 個");
            }
        }

        const string PartPrefix = "MP_";
        const string CommonPrefix = "MP_Common_";
        const string Mat = "Assets/_Dev/ShaderLab/Materials/";
        const string ShaderName = "Tinker/AncientMachine";
        const string BodyNormalPath = "Assets/ThirdParty/CombatGirlsCharacterPack/Humanoid_Bot/Texture/Humanoid_Body_Normal.png";

        /// <summary>種類ごとのマテリアル一式。</summary>
        public sealed class MatSet
        {
            public Material Armor;  // 体の装甲（体のメッシュの 1 枠目・盾）
            public Material Face;   // 顔の発光面
            public Material Plate;  // 骨に付けた装甲部品
            public Material Core;   // 核の結晶（全面発光）
            public Material Blade;  // 剣・斧の刃
        }

        /// <summary>体の骨組み（関節の黒い部分）。全種類共通。</summary>
        public static Material Frame { get; private set; }

        // ---------------------------------------------------------------- マテリアル

        /// <summary>全種類のマテリアルを作る（既存のマテリアルはシェーダーを差し替えて値を書き直す＝GUID を保つ）。</summary>
        public static Dictionary<Kind, MatSet> PrepareMaterials()
        {
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(BodyNormalPath);
            Frame = Make("GruntFrame", new Color(0.2f, 0.21f, 0.23f), new Color(0.2f, 1.6f, 2.2f), MatRole.Frame, normal);

            var sets = new Dictionary<Kind, MatSet>();
            sets[Kind.Soldier] = MakeSet("", new Color(0.55f, 0.47f, 0.34f), new Color(0.62f, 0.6f, 0.54f), new Color(0.2f, 1.6f, 2.2f), normal);
            sets[Kind.Shield] = MakeSet("Shield", new Color(0.36f, 0.4f, 0.48f), new Color(0.52f, 0.55f, 0.6f), new Color(0.35f, 0.75f, 2.8f), normal);
            sets[Kind.Archer] = MakeSet("Archer", new Color(0.32f, 0.26f, 0.22f), new Color(0.44f, 0.38f, 0.34f), new Color(2.6f, 0.7f, 0.2f), normal);
            sets[Kind.Captain] = MakeSet("Captain", new Color(0.58f, 0.45f, 0.24f), new Color(0.3f, 0.28f, 0.27f), new Color(2.8f, 1.7f, 0.35f), normal);
            // 重装兵：黒ずんだ鉄と濃い石、紫の光（剣兵シアン・盾兵青・射手赤橙・隊長金と見分ける）。
            sets[Kind.Heavy] = MakeSet("Heavy", new Color(0.3f, 0.3f, 0.34f), new Color(0.38f, 0.36f, 0.4f), new Color(1.7f, 0.45f, 2.8f), normal);
            // 潜り兵（第 2 章）：濡れた暗い青緑の鉄と苔むした石、海緑の光。
            sets[Kind.Diver] = MakeSet("Diver", new Color(0.18f, 0.3f, 0.3f), new Color(0.3f, 0.38f, 0.36f), new Color(0.2f, 2.6f, 1.5f), normal);
            // 霧影兵（第 3 章）：煤けた黒い鉄と黒い石、赤い光（侵された赤い霧の色。霧の中では赤い目だけが浮かぶ）。
            sets[Kind.Shade] = MakeSet("Shade", new Color(0.12f, 0.11f, 0.12f), new Color(0.17f, 0.16f, 0.17f), new Color(2.8f, 0.3f, 0.22f), normal);
            // 雷槍兵（第 5 章）：濡れた青灰色の鉄と冷たい石、紫がかった白の光（嵐の雷の色。重装兵の紫より白く明るい）。
            sets[Kind.StormSpear] = MakeSet("StormSpear", new Color(0.24f, 0.27f, 0.36f), new Color(0.34f, 0.37f, 0.46f), new Color(2.1f, 1.8f, 3.3f), normal);
            return sets;
        }

        static MatSet MakeSet(string suffix, Color armor, Color plate, Color glow, Texture2D normal)
        {
            return new MatSet
            {
                Armor = Make("GruntArmor" + suffix, armor, glow, MatRole.Armor, normal),
                Face = Make("GruntFace" + suffix, Color.black, glow, MatRole.Face, null),
                Plate = Make("GruntPlate" + suffix, plate, glow, MatRole.Plate, null),
                Core = Make("GruntCore" + suffix, Color.black, glow * 1.3f, MatRole.Core, null),
                Blade = Make("GruntBlade" + suffix, new Color(0.35f, 0.33f, 0.3f), glow, MatRole.Blade, null),
            };
        }

        enum MatRole { Armor, Frame, Face, Plate, Core, Blade }

        static Material Make(string name, Color baseColor, Color glow, MatRole role, Texture2D normal)
        {
            var shader = Shader.Find(ShaderName);
            string path = Mat + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else m.shader = shader;

            m.SetColor("_BaseColor", baseColor);
            m.SetColor("_GlowColor", glow);
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", normal != null ? 1f : 0f);
            m.SetFloat("_SelfGlow", 0f);
            m.SetFloat("_OutlineUseTangent", 0f);
            m.SetFloat("_OutlineWidth", 0.0025f);
            // 役割ごとの模様。装甲＝青銅（緑青・回路は控えめ）、部品＝古い石（目地が大きく回路がはっきり光る）。
            switch (role)
            {
                case MatRole.Armor:
                    Set(m, patina: 0.75f, grime: 0.4f, block: 0f, circuitScale: 26f, density: 0.32f, circuitGlow: 1.0f, spec: 0.45f);
                    break;
                case MatRole.Frame:
                    Set(m, patina: 0.15f, grime: 0.4f, block: 0f, circuitScale: 30f, density: 0.12f, circuitGlow: 0.8f, spec: 0.2f);
                    break;
                case MatRole.Plate:
                    Set(m, patina: 0.6f, grime: 0.5f, block: 4f, circuitScale: 20f, density: 0.5f, circuitGlow: 1.4f, spec: 0.1f);
                    m.SetColor("_PatinaColor", new Color(0.36f, 0.44f, 0.34f)); // 石に生えた苔
                    m.SetFloat("_OutlineUseTangent", 1f); // 角の立った部品は滑らかな法線（tangent）で輪郭を押し出す
                    break;
                case MatRole.Blade:
                    Set(m, patina: 0.1f, grime: 0.2f, block: 0f, circuitScale: 40f, density: 0.65f, circuitGlow: 2.2f, spec: 0.8f);
                    break;
                case MatRole.Face:
                case MatRole.Core:
                    Set(m, patina: 0f, grime: 0f, block: 0f, circuitScale: 22f, density: 0f, circuitGlow: 0f, spec: 0f);
                    m.SetFloat("_SelfGlow", 1f);
                    m.SetFloat("_OutlineWidth", role == MatRole.Core ? 0f : 0.0025f); // 光る結晶に黒い線は付けない
                    break;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Set(Material m, float patina, float grime, float block, float circuitScale, float density, float circuitGlow, float spec)
        {
            m.SetColor("_PatinaColor", new Color(0.3f, 0.46f, 0.4f)); // 青銅の緑青
            m.SetFloat("_PatinaAmount", patina);
            m.SetFloat("_GrimeAmount", grime);
            m.SetFloat("_BlockScale", block);
            m.SetFloat("_CircuitScale", circuitScale);
            m.SetFloat("_CircuitDensity", density);
            m.SetFloat("_CircuitGlow", circuitGlow);
            m.SetFloat("_SpecStrength", spec);
            m.SetFloat("_PulseStrength", 1.6f);
        }

        // ---------------------------------------------------------------- 体のマテリアル

        /// <summary>体のメッシュ（装甲・骨組み・顔の 3 枠）と武器のマテリアルを差し替える。</summary>
        public static void ApplyBody(GameObject root, MatSet m)
        {
            var body = Find(root.transform, "Humanoid_Female");
            var r = body != null ? body.GetComponent<Renderer>() : null;
            if (r != null)
            {
                var mats = r.sharedMaterials;
                if (mats.Length >= 3)
                {
                    mats[0] = m.Armor;
                    mats[1] = Frame;
                    mats[2] = m.Face;
                }
                r.sharedMaterials = mats;
            }
            SetMaterial(root, "Weapon_Sword", m.Blade);
            SetMaterial(root, "Weapon_Axe", m.Blade);
            SetMaterial(root, "Weapon_Shiled", m.Armor);
            SetMaterial(root, "Weapon_Round_Shield", m.Armor);
        }

        static void SetMaterial(GameObject root, string name, Material mat)
        {
            var t = Find(root.transform, name);
            var r = t != null ? t.GetComponent<Renderer>() : null;
            if (r == null) return;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            r.sharedMaterials = mats;
        }

        // ---------------------------------------------------------------- 部品

        /// <summary>
        /// 剣兵のプレハブに部品を付け直す（前回の部品は全部消す）。共通部品＋剣兵専用の部品。
        /// </summary>
        public static void BuildSoldierParts(GameObject root, MatSet m)
        {
            var old = new List<GameObject>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith(PartPrefix)) old.Add(t.gameObject);
            foreach (var go in old) if (go != null) Object.DestroyImmediate(go);

            var ctx = new Ctx(root, m, "MP_Common_");
            AddCommon(ctx);
            ctx = new Ctx(root, m, "MP_Soldier_");
            AddSoldier(ctx);
        }

        /// <summary>
        /// 派生プレハブ（剣兵のプレハブのインスタンス）に種類の部品を足す：剣兵専用の部品は隠し、共通部品は色だけ差し替える。
        /// </summary>
        public static void BuildVariantParts(GameObject root, Kind kind, MatSet m)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith(PartPrefix)) continue;
                if (t.name.StartsWith(CommonPrefix))
                {
                    var r = t.GetComponent<Renderer>();
                    if (r != null) r.sharedMaterial = t.name.Contains("Core") ? m.Core : m.Plate;
                }
                else t.gameObject.SetActive(false); // 剣兵専用
            }
            var ctx = new Ctx(root, m, "MP_" + kind + "_");
            switch (kind)
            {
                case Kind.Shield: AddShield(ctx); break;
                case Kind.Archer: AddArcher(ctx); break;
                case Kind.Captain: AddCaptain(ctx); break;
                case Kind.Heavy: AddHeavy(ctx); break;
                case Kind.Diver: AddDiver(ctx); break;
                case Kind.Shade: AddShade(ctx); break;
                case Kind.StormSpear: AddStormSpear(ctx); break;
            }
        }

        // --- 形（メッシュ）は一度作ってアセットに保存し、使い回す ---
        static readonly Dictionary<string, Mesh> Meshes = new();

        static Mesh Box(string name, Vector3 size, Vector2 top, float shiftZ = 0f) =>
            Cache(name, () => MachineMeshFactory.TaperedBox(name, size, top, shiftZ));
        static Mesh Fin(string name, Vector2[] polyYZ, float thickness) =>
            Cache(name, () => MachineMeshFactory.Extrude(name, polyYZ, thickness));
        static Mesh Ring(string name, float radius, float tube) =>
            Cache(name, () => MachineMeshFactory.Torus(name, radius, tube));
        static Mesh Gem(string name, float radius, float height) =>
            Cache(name, () => MachineMeshFactory.Crystal(name, radius, height));

        static Mesh Cache(string name, System.Func<Mesh> make)
        {
            string key = "Machine_" + name;
            if (Meshes.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            var created = make();
            created.name = key;
            mesh = MachineMeshFactory.Save(created);
            Meshes[key] = mesh;
            return mesh;
        }

        /// <summary>組み立て中に作ったメッシュの覚えを捨てる（毎回作り直して寸法の変更を反映する）。</summary>
        public static void ResetMeshCache() => Meshes.Clear();

        // ---------------------------------------------------------------- 部品の配置
        // 座標は「立ち姿勢の体（原点に立って +Z を向く・拡大率 1）」の値(m)。

        static void AddCommon(Ctx c)
        {
            // 前腕の籠手：肘から手首へ向かって少し細くなる箱。腕（半径 0.04）をぎりぎり包む太さ。
            var bracer = Box("Bracer", new Vector3(0.088f, 0.14f, 0.088f), new Vector2(0.8f, 0.8f));
            c.Limb("BracerL", HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 0.28f, bracer);
            c.Limb("BracerR", HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 0.28f, bracer);

            // すね当て：脛の前に付けた板（足首から膝へ向かって広がる）。脚を丸ごと包む箱にするとバケツを履いたように見えた。
            var shin = Box("Shin", new Vector3(0.085f, 0.26f, 0.04f), new Vector2(1.18f, 1f));
            c.Limb("ShinL", HumanBodyBones.LeftFoot, HumanBodyBones.LeftLowerLeg, 0.2f, shin, new Vector3(0, 0, 0.05f), HumanBodyBones.LeftLowerLeg);
            c.Limb("ShinR", HumanBodyBones.RightFoot, HumanBodyBones.RightLowerLeg, 0.2f, shin, new Vector3(0, 0, 0.05f), HumanBodyBones.RightLowerLeg);

            // 腰の草摺：腿の前に垂れる板。腿の骨に付けるので、脚を上げても体にめり込まない。
            var tasset = Box("Tasset", new Vector3(0.1f, 0.17f, 0.025f), new Vector2(1.25f, 1f));
            c.Limb("TassetL", HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 0.02f, tasset, new Vector3(-0.01f, 0, 0.075f));
            c.Limb("TassetR", HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 0.02f, tasset, new Vector3(0.01f, 0, 0.075f));

            // 胸当て（上ほど広い）と背中の動力箱：細い胴を厚く見せる。
            c.Fixed("ChestPlate", HumanBodyBones.UpperChest, Box("ChestPlate", new Vector3(0.22f, 0.2f, 0.07f), new Vector2(1.2f, 0.85f), -0.01f),
                new Vector3(0, 1.12f, 0.095f), new Vector3(-6f, 0, 0));
            c.Fixed("BackUnit", HumanBodyBones.UpperChest, Box("BackUnit", new Vector3(0.2f, 0.24f, 0.07f), new Vector2(1.1f, 0.8f), -0.01f),
                new Vector3(0, 1.12f, -0.11f), Vector3.zero);

            // 胸の核：胸当ての前に浮かんで回る結晶（機械兵の“心臓”。光の色で種類がわかる）。
            var core = c.Fixed("Core", HumanBodyBones.UpperChest, Gem("Core", 0.028f, 0.075f), new Vector3(0, 1.24f, 0.155f), Vector3.zero, c.M.Core);
            Float(core, Vector3.up, 70f, 0.004f, 0.8f);
        }

        static void AddSoldier(Ctx c)
        {
            // 頭の後ろへ流れるヒレ（兜飾り）。
            c.Fixed("Crest", HumanBodyBones.Head, Fin("Crest", new[]
            {
                new Vector2(0f, 0.08f), new Vector2(0.04f, 0.1f), new Vector2(0.13f, -0.06f), new Vector2(0.17f, -0.22f), new Vector2(0f, -0.08f),
            }, 0.024f), new Vector3(0, 1.645f, 0f), Vector3.zero);
            Pauldrons(c, "Pauldron", new Vector3(0.13f, 0.07f, 0.15f), 0.16f, 28f);
        }

        static void AddShield(Ctx c)
        {
            // 二段の大きな肩当て（がっしりした輪郭）。
            Pauldrons(c, "PauldronBig", new Vector3(0.18f, 0.1f, 0.2f), 0.17f, 32f);
            var rim = Box("PauldronRim", new Vector3(0.21f, 0.035f, 0.22f), new Vector2(0.95f, 0.95f));
            c.Fixed("PauldronRimL", HumanBodyBones.LeftUpperArm, rim, new Vector3(-0.17f, 1.335f, -0.015f), new Vector3(0, 0, 32f));
            c.Fixed("PauldronRimR", HumanBodyBones.RightUpperArm, rim, new Vector3(0.17f, 1.335f, -0.015f), new Vector3(0, 0, -32f));
            // 兜（頭に被せた平たい石）と眉庇。
            c.Fixed("Helm", HumanBodyBones.Head, Box("Helm", new Vector3(0.19f, 0.07f, 0.21f), new Vector2(0.65f, 0.7f)), new Vector3(0, 1.625f, 0.005f), Vector3.zero);
            c.Fixed("Visor", HumanBodyBones.Head, Box("Visor", new Vector3(0.18f, 0.03f, 0.045f), Vector2.one), new Vector3(0, 1.6f, 0.1f), new Vector3(-10f, 0, 0));
            ThighPlates(c);
        }

        static void AddArcher(Ctx c)
        {
            // 頭の後ろに回る二重の光輪（遠くから撃つ“術者”の目印）。胸の骨に付ける＝頭の揺れで光輪がぶれない。
            var halo = c.Fixed("Halo", HumanBodyBones.UpperChest, Ring("Halo", 0.15f, 0.011f), new Vector3(0, 1.58f, -0.16f), Vector3.zero);
            Float(halo, Vector3.forward, 25f, 0.01f, 0.5f);
            var inner = c.Fixed("HaloInner", HumanBodyBones.UpperChest, Ring("HaloInner", 0.1f, 0.006f), new Vector3(0, 1.58f, -0.15f), Vector3.zero, c.M.Core);
            Float(inner, Vector3.forward, -45f, 0.01f, 0.5f);
            // 側頭のアンテナ。
            var antenna = Fin("Antenna", new[] { new Vector2(0f, 0.03f), new Vector2(0.02f, 0.03f), new Vector2(0.1f, -0.08f), new Vector2(0f, -0.03f) }, 0.012f);
            c.Fixed("AntennaL", HumanBodyBones.Head, antenna, new Vector3(-0.075f, 1.6f, -0.01f), new Vector3(0, 0, 20f));
            c.Fixed("AntennaR", HumanBodyBones.Head, antenna, new Vector3(0.075f, 1.6f, -0.01f), new Vector3(0, 0, -20f));
            // 肩の上に浮かぶ結晶のかけら。
            var shard = Gem("Shard", 0.018f, 0.06f);
            Float(c.Fixed("ShardL", HumanBodyBones.UpperChest, shard, new Vector3(-0.21f, 1.5f, -0.08f), Vector3.zero, c.M.Core), Vector3.up, 90f, 0.02f, 0.7f);
            Float(c.Fixed("ShardR", HumanBodyBones.UpperChest, shard, new Vector3(0.21f, 1.5f, -0.08f), Vector3.zero, c.M.Core), Vector3.up, -90f, 0.02f, 0.7f);
        }

        static void AddCaptain(Ctx c)
        {
            // 二本角と冠。
            var horn = Fin("Horn", new[] { new Vector2(0f, 0.035f), new Vector2(0f, -0.03f), new Vector2(0.16f, -0.11f), new Vector2(0.21f, -0.09f) }, 0.03f);
            c.Fixed("HornL", HumanBodyBones.Head, horn, new Vector3(-0.06f, 1.635f, 0.02f), new Vector3(0, 0, 28f));
            c.Fixed("HornR", HumanBodyBones.Head, horn, new Vector3(0.06f, 1.635f, 0.02f), new Vector3(0, 0, -28f));
            c.Fixed("Crown", HumanBodyBones.Head, Box("Crown", new Vector3(0.17f, 0.04f, 0.13f), new Vector2(0.8f, 0.8f)), new Vector3(0, 1.64f, 0.03f), Vector3.zero);
            // 棘付きの大肩当て。
            Pauldrons(c, "PauldronCaptain", new Vector3(0.2f, 0.11f, 0.22f), 0.18f, 30f);
            var spike = Fin("Spike", new[] { new Vector2(0f, 0.045f), new Vector2(0f, -0.045f), new Vector2(0.13f, -0.015f) }, 0.03f);
            c.Fixed("SpikeL", HumanBodyBones.LeftUpperArm, spike, new Vector3(-0.2f, 1.42f, -0.02f), new Vector3(0, 0, 40f));
            c.Fixed("SpikeR", HumanBodyBones.RightUpperArm, spike, new Vector3(0.2f, 1.42f, -0.02f), new Vector3(0, 0, -40f));
            // 背中の大きな二重光輪（群れの中でも一目で隊長とわかる）。
            var halo = c.Fixed("Halo", HumanBodyBones.UpperChest, Ring("HaloBig", 0.28f, 0.018f), new Vector3(0, 1.35f, -0.22f), Vector3.zero);
            Float(halo, Vector3.forward, 15f, 0.012f, 0.4f);
            var inner = c.Fixed("HaloInner", HumanBodyBones.UpperChest, Ring("HaloBigInner", 0.2f, 0.009f), new Vector3(0, 1.35f, -0.21f), Vector3.zero, c.M.Core);
            Float(inner, Vector3.forward, -25f, 0.012f, 0.4f);
            ThighPlates(c);
        }

        /// <summary>
        /// 潜り兵：背中の大きな背びれ（水面を切って進む影＝潜っている場所の目印にもなる）、頭のとさか状のひれ、
        /// 胸の左右に光るえらの溝。細身のまま（足の速い不意打ち役）。
        /// </summary>
        static void AddDiver(Ctx c)
        {
            var dorsal = Fin("DorsalFin", new[] { new Vector2(0f, 0.07f), new Vector2(0f, -0.1f), new Vector2(0.26f, -0.24f), new Vector2(0.2f, -0.12f), new Vector2(0.06f, 0.02f) }, 0.022f);
            c.Fixed("DorsalFin", HumanBodyBones.UpperChest, dorsal, new Vector3(0, 1.3f, -0.12f), Vector3.zero);
            var crest = Fin("HeadCrest", new[] { new Vector2(0f, 0.06f), new Vector2(0f, -0.06f), new Vector2(0.1f, -0.13f), new Vector2(0.05f, -0.02f) }, 0.014f);
            c.Fixed("HeadCrest", HumanBodyBones.Head, crest, new Vector3(0, 1.66f, 0.01f), Vector3.zero);
            var gill = Box("Gill", new Vector3(0.012f, 0.07f, 0.01f), Vector2.one);
            for (int k = 0; k < 3; k++)
            {
                float y = 1.22f - k * 0.035f;
                c.Fixed("GillL" + k, HumanBodyBones.UpperChest, gill, new Vector3(-0.1f, y, 0.12f), new Vector3(0, 0, 18f), c.M.Core);
                c.Fixed("GillR" + k, HumanBodyBones.UpperChest, gill, new Vector3(0.1f, y, 0.12f), new Vector3(0, 0, -18f), c.M.Core);
            }
        }

        /// <summary>
        /// 霧影兵：頭を覆う尖った頭巾（後ろへ流れる）、その下の 2 つの赤い目（部品名に "Eye"＝霧に溶けている間も消えない）、
        /// 肩と背から膝まで垂れるぼろぼろの帯（霧の中で揺れる影）。細身のまま。
        /// </summary>
        static void AddShade(Ctx c)
        {
            c.Fixed("Hood", HumanBodyBones.Head, Box("ShadeHood", new Vector3(0.21f, 0.2f, 0.25f), new Vector2(0.35f, 0.4f), -0.07f),
                new Vector3(0, 1.62f, -0.02f), new Vector3(-14f, 0, 0));
            var eye = Box("ShadeEye", new Vector3(0.035f, 0.016f, 0.012f), Vector2.one);
            c.Fixed("EyeL", HumanBodyBones.Head, eye, new Vector3(-0.034f, 1.585f, 0.112f), new Vector3(0, 0, -12f), c.M.Core);
            c.Fixed("EyeR", HumanBodyBones.Head, eye, new Vector3(0.034f, 1.585f, 0.112f), new Vector3(0, 0, 12f), c.M.Core);
            // 垂れ帯：背中に 4 本・両肩に 1 本ずつ。長さと傾きをばらつかせる（ぼろ布）。
            for (int k = 0; k < 4; k++)
            {
                float len = 0.55f + (k % 2) * 0.18f;
                var strip = Box("ShadeStrip" + k, new Vector3(0.07f, len, 0.012f), new Vector2(0.55f, 1f));
                c.Fixed("Strip" + k, HumanBodyBones.UpperChest, strip, new Vector3(-0.1f + k * 0.066f, 1.28f - len * 0.5f, -0.13f - k % 2 * 0.01f), new Vector3(8f + k * 3f, 0, (k - 1.5f) * 4f));
            }
            var shoulder = Box("ShadeShoulderStrip", new Vector3(0.08f, 0.42f, 0.012f), new Vector2(0.5f, 1f));
            c.Fixed("StripL", HumanBodyBones.LeftUpperArm, shoulder, new Vector3(-0.2f, 1.18f, -0.02f), new Vector3(0, 0, 8f));
            c.Fixed("StripR", HumanBodyBones.RightUpperArm, shoulder, new Vector3(0.2f, 1.18f, -0.02f), new Vector3(0, 0, -8f));
        }

        /// <summary>
        /// 雷槍兵：頭の上に伸びる避雷針の冠（細い芯＋両脇の短い枝＋先端に浮かぶ光る結晶）と、肩当て。遠目にも「雷を呼びそうな槍兵」と分かる。
        /// 槍そのものは GruntVariantBuilder.AttachSpear が手の武器の骨へ付ける（骨ではなく武器の座標で長さを測るため）。
        /// </summary>
        static void AddStormSpear(Ctx c)
        {
            var rod = c.Fixed("RodCrest", HumanBodyBones.Head, Box("StormRod", new Vector3(0.016f, 0.3f, 0.016f), new Vector2(0.25f, 0.25f)), new Vector3(0, 1.66f, -0.01f), Vector3.zero);
            var prong = Box("StormProng", new Vector3(0.012f, 0.13f, 0.012f), new Vector2(0.3f, 0.3f));
            c.Fixed("RodProngL", HumanBodyBones.Head, prong, new Vector3(-0.012f, 1.77f, -0.01f), new Vector3(0, 0, 38f));
            c.Fixed("RodProngR", HumanBodyBones.Head, prong, new Vector3(0.012f, 1.77f, -0.01f), new Vector3(0, 0, -38f));
            var tip = c.Fixed("RodTip", HumanBodyBones.Head, Gem("StormTip", 0.02f, 0.06f), new Vector3(0, 2.0f, -0.01f), Vector3.zero, c.M.Core);
            Float(tip, Vector3.up, 90f, 0.01f, 0.7f);
            Pauldrons(c, "PauldronStorm", new Vector3(0.14f, 0.075f, 0.16f), 0.165f, 30f);
            c.Fixed("Visor", HumanBodyBones.Head, Box("StormVisor", new Vector3(0.17f, 0.03f, 0.05f), Vector2.one), new Vector3(0, 1.6f, 0.1f), new Vector3(-10f, 0, 0));
        }

        static void AddHeavy(Ctx c)
        {
            // 顔を覆う大兜（前に張り出した箱）＋目のスリット（光る細い板）＋頭頂の光る結晶＝遠目にも重装とわかる。
            // 縦長の箱はシルクハットに見えたので、低く幅広にして上をすぼめる（鉢形の兜）。
            c.Fixed("GreatHelm", HumanBodyBones.Head, Box("GreatHelm2", new Vector3(0.22f, 0.15f, 0.24f), new Vector2(0.7f, 0.75f), 0.01f),
                new Vector3(0, 1.58f, 0.01f), Vector3.zero);
            c.Fixed("EyeSlit", HumanBodyBones.Head, Box("EyeSlit", new Vector3(0.15f, 0.018f, 0.02f), Vector2.one), new Vector3(0, 1.585f, 0.128f), Vector3.zero, c.M.Core);
            var gem = c.Fixed("HelmGem", HumanBodyBones.Head, Gem("HelmGem", 0.022f, 0.07f), new Vector3(0, 1.69f, 0.01f), Vector3.zero, c.M.Core);
            Float(gem, Vector3.up, 60f, 0.006f, 0.6f);
            // 三段重ねの大きな肩当て（盾兵より一回り厚い）。
            Pauldrons(c, "PauldronHeavy", new Vector3(0.22f, 0.12f, 0.24f), 0.18f, 26f);
            var rim = Box("PauldronHeavyRim", new Vector3(0.24f, 0.04f, 0.25f), new Vector2(0.95f, 0.95f));
            c.Fixed("PauldronHeavyRimL", HumanBodyBones.LeftUpperArm, rim, new Vector3(-0.18f, 1.32f, -0.015f), new Vector3(0, 0, 26f));
            c.Fixed("PauldronHeavyRimR", HumanBodyBones.RightUpperArm, rim, new Vector3(0.18f, 1.32f, -0.015f), new Vector3(0, 0, -26f));
            // 胸当ての上に重ねた厚い胸甲と、腹の前の垂れ板。
            c.Fixed("Breastplate", HumanBodyBones.UpperChest, Box("Breastplate", new Vector3(0.26f, 0.16f, 0.06f), new Vector2(1.15f, 0.9f), -0.01f),
                new Vector3(0, 1.17f, 0.13f), new Vector3(-8f, 0, 0));
            c.Fixed("Faulds", HumanBodyBones.Hips, Box("Faulds", new Vector3(0.22f, 0.12f, 0.04f), new Vector2(1.15f, 1f)),
                new Vector3(0, 0.9f, 0.1f), new Vector3(6f, 0, 0));
            ThighPlates(c);
        }

        /// <summary>左右の肩当て（上腕の骨に付ける＝腕を上げると一緒に持ち上がる）。roll で外側へ傾ける。</summary>
        static void Pauldrons(Ctx c, string name, Vector3 size, float x, float roll)
        {
            var mesh = Box(name, size, new Vector2(0.55f, 0.7f));
            c.Fixed(name + "L", HumanBodyBones.LeftUpperArm, mesh, new Vector3(-x, 1.36f, -0.015f), new Vector3(0, 0, roll));
            c.Fixed(name + "R", HumanBodyBones.RightUpperArm, mesh, new Vector3(x, 1.36f, -0.015f), new Vector3(0, 0, -roll));
        }

        /// <summary>腿の外側の板（重装の種類）。</summary>
        static void ThighPlates(Ctx c)
        {
            var plate = Box("ThighPlate", new Vector3(0.035f, 0.22f, 0.12f), new Vector2(1f, 1.1f));
            c.Limb("ThighPlateL", HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 0.1f, plate, new Vector3(-0.075f, 0, 0));
            c.Limb("ThighPlateR", HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 0.1f, plate, new Vector3(0.075f, 0, 0));
        }

        static void Float(GameObject go, Vector3 axis, float spin, float bob, float freq)
        {
            if (go == null) return;
            var f = go.GetComponent<MachineFloat>();
            if (f == null) f = go.AddComponent<MachineFloat>();
            f.Configure(axis, spin, bob, freq);
        }

        /// <summary>部品を置く道具（プレハブの根元・骨・マテリアル・名前の接頭辞をまとめて持つ）。</summary>
        sealed class Ctx
        {
            readonly GameObject _root;
            readonly Animator _animator;
            readonly string _prefix;
            public readonly MatSet M;

            public Ctx(GameObject root, MatSet m, string prefix)
            {
                _root = root;
                _animator = root.GetComponentInChildren<Animator>(true);
                _prefix = prefix;
                M = m;
            }

            Transform Bone(HumanBodyBones b) => _animator != null ? _animator.GetBoneTransform(b) : null;

            /// <summary>体の座標 pos・回転 euler に部品を置き、骨 bone の子にする。</summary>
            public GameObject Fixed(string name, HumanBodyBones bone, Mesh mesh, Vector3 pos, Vector3 euler, Material mat = null)
            {
                return Place(name, bone, mesh, pos, Quaternion.Euler(euler), mat);
            }

            /// <summary>
            /// 手足の部品：骨 from から骨 to への向きに部品の +Y を合わせ、途中の割合 t の位置に置く（offset は体の座標で足す）。
            /// 部品の正面（+Z）は体の正面にできるだけ合わせる。parent を指定しなければ from の骨の子にする。
            /// </summary>
            public GameObject Limb(string name, HumanBodyBones from, HumanBodyBones to, float t, Mesh mesh, Vector3 offset = default, HumanBodyBones? parent = null)
            {
                var a = Bone(from);
                var b = Bone(to);
                if (a == null || b == null) return null;
                Vector3 p0 = _root.transform.InverseTransformPoint(a.position);
                Vector3 p1 = _root.transform.InverseTransformPoint(b.position);
                Vector3 dir = (p1 - p0).normalized;
                Vector3 fwd = Vector3.ProjectOnPlane(Vector3.forward, dir);
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(Vector3.up, dir);
                var rot = Quaternion.LookRotation(fwd.normalized, dir);
                return Place(name, parent ?? from, mesh, Vector3.Lerp(p0, p1, t) + offset, rot, null);
            }

            GameObject Place(string name, HumanBodyBones bone, Mesh mesh, Vector3 pos, Quaternion rot, Material mat)
            {
                var parent = Bone(bone);
                if (parent == null) { Debug.LogWarning($"[GruntArmorBuilder] 骨 {bone} が見つかりません（{name}）。"); return null; }
                var go = new GameObject(_prefix + name, typeof(MeshFilter), typeof(MeshRenderer));
                // まず根元の子として体の座標で置き、骨へ付け替える（位置・回転・拡大率を見た目どおりに保つ）。
                go.transform.SetParent(_root.transform, false);
                go.transform.localPosition = pos;
                go.transform.localRotation = rot;
                go.transform.localScale = Vector3.one;
                go.transform.SetParent(parent, true);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat != null ? mat : M.Plate;
                // 【最適化】装甲部品は小さく、影の有無は見た目にほぼ効かない。数十体いると影のドローコールが支配的になるので落とさない
                // （体の SkinnedMeshRenderer だけが影を落とす）。
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.layer = _root.layer;
                return go;
            }
        }

        static Transform Find(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform c in root)
            {
                var f = Find(c, name);
                if (f != null) return f;
            }
            return null;
        }
    }
}

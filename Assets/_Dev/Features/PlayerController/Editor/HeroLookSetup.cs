using System.Collections.Generic;
using MagicaCloth2;
using TinkerTinker.PlayerController;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TinkerTinker.PlayerController.EditorTools
{
    /// <summary>
    /// 主人公（CombatGirls 剣と盾）の「見た目の仕上げ」を 5 つの章シーンへ決定的に書き込むエディタツール。
    ///   Tinker/Player/Setup Hero Cloth … 布（髪・スカート）の調整・コライダー追加・時間同期コンポーネント
    ///   Tinker/Player/Setup Hero Look  … UTS マテリアルの複製と夜向けの調整・縁取りライト
    /// どちらも何度実行しても同じ結果（再実行可能）。ベンダーのファイル（ThirdParty）は一切変更しない。
    ///
    /// 【前提】Player は CombatGirls_Sword_Shield プレハブのインスタンスで、MagicaCloth（Skirt / Hair）と
    /// 基本のコライダーはプレハブ側に最初から入っている。ここではそれを「速い無双アクション向け」に調整するだけ。
    /// </summary>
    public static class HeroLookSetup
    {
        static readonly string[] Scenes =
        {
            "Assets/_Dev/Scenes/Dev.unity",
            "Assets/_Dev/Scenes/Hub.unity",
            "Assets/_Dev/Scenes/Chapter2_Harbor.unity",
            "Assets/_Dev/Scenes/Chapter3_Marsh.unity",
            "Assets/_Dev/Scenes/Chapter4_Jungle.unity",
        };

        const string MatFolder = "Assets/_Dev/Characters/Hero/Materials";

        // ───────────── メニュー ─────────────
        [MenuItem("Tinker/Player/Setup Hero Cloth")]
        public static void SetupClothAllScenes() => ForEachScene("Hero Cloth", SetupCloth);

        [MenuItem("Tinker/Player/Setup Hero Look")]
        public static void SetupLookAllScenes() => ForEachScene("Hero Look", SetupLook);

        static void ForEachScene(string label, System.Action<GameObject> action)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[HeroLook] Play 中は実行できません"); return; }
            EditorSceneManager.SaveOpenScenes();
            string original = SceneManager.GetActiveScene().path;
            foreach (var path in Scenes)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var view = Object.FindFirstObjectByType<PlayerView>();
                if (view == null) { Debug.LogWarning($"[HeroLook] {path}: PlayerView が無いので飛ばします"); continue; }
                action(view.gameObject);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[HeroLook] {label}: {path} 完了");
            }
            if (!string.IsNullOrEmpty(original)) EditorSceneManager.OpenScene(original, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
        }

        // ───────────── 布 ─────────────
        /// <summary>1 つの Player に布の調整を適用する（再実行可）。</summary>
        public static void SetupCloth(GameObject player)
        {
            var animator = player.GetComponentInChildren<Animator>();
            var cloths = player.GetComponentsInChildren<MagicaCloth>(true);
            if (cloths.Length == 0) { Debug.LogWarning("[HeroLook] MagicaCloth が見つかりません"); return; }

            // ① スカートに足りないコライダーを足す：ふくらはぎ（スカートが脚を突き抜けないように）
            var skirt = System.Array.Find(cloths, c => c.name.Contains("Skirt"));
            var ground = player.GetComponentInChildren<MagicaPlaneCollider>(true);
            var extra = new List<ColliderComponent>();
            foreach (var n in new[] { "calf_l", "calf_r" })
            {
                var bone = FindDeep(player.transform, n);
                var child = bone != null ? FindChildByPrefix(bone, "foot_") : null;
                if (bone == null || child == null) continue;
                extra.Add(EnsureCapsule(bone, child, 0.065f));
            }

            foreach (var cloth in cloths)
            {
                var sd = cloth.SerializeData;
                bool isSkirt = cloth == skirt;

                // ② 高速移動（回避ブリンク約 4m・ダッシュ・ジャンプ）で爆発しないための慣性設定
                var ic = sd.inertiaConstraint;
                // 1 フレームの移動が 1.2m を超えるか、回転が 150° を超えたらワープ扱い。
                // Keep＝直前の姿勢を保ったまま継続（髪が真っ直ぐに戻る Reset より自然）。
                ic.teleportMode = InertiaConstraint.TeleportMode.Keep;
                ic.teleportDistance = 1.2f;
                ic.teleportRotation = 150f;
                // 世界の移動が布へ伝わる速さの上限（m/s）。ブリンクの瞬間速度をそのまま伝えると布が暴れる。
                ic.movementSpeedLimit.SetValue(true, isSkirt ? 6f : 5f);
                ic.rotationSpeedLimit.SetValue(true, 720f);
                ic.particleSpeedLimit.SetValue(true, isSkirt ? 3.5f : 2.5f);
                // スカートは裾が大きく広がらないよう慣性を少し絞る（髪は元の 0.5 を尊重）
                if (isSkirt) { ic.worldInertia = 0.8f; sd.damping.value = 0.12f; }
                // リセット後の安定化時間：ワープ直後に布が落ち着くまで衝突を弱める
                sd.stablizationTimeAfterReset = 0.25f;

                // ③ スカートのコライダーにふくらはぎ・地面を追加（重複しない）
                if (isSkirt)
                {
                    var list = sd.colliderCollisionConstraint.colliderList;
                    foreach (var c in extra) if (c != null && !list.Contains(c)) list.Add(c);
                    if (ground != null && !list.Contains(ground)) list.Add(ground);
                }
                sd.DataValidate();
                EditorUtility.SetDirty(cloth);
                PrefabUtility.RecordPrefabInstancePropertyModifications(cloth);
            }

            // ④ 時間同期コンポーネント（局所ヒットストップで布も止める・ワープでリセット）
            var driver = player.GetComponent<HeroClothDriver>();
            if (driver == null) driver = Undo.AddComponent<HeroClothDriver>(player);
            driver.Configure(animator, cloths);
            EditorUtility.SetDirty(driver);
        }

        static ColliderComponent EnsureCapsule(Transform bone, Transform child, float radius)
        {
            string goName = $"Magica Capsule Collider ({bone.name})";
            var existing = bone.Find(goName);
            GameObject go;
            if (existing != null) go = existing.gameObject;
            else
            {
                go = new GameObject(goName);
                go.transform.SetParent(bone, false);
            }
            var col = go.GetComponent<MagicaCapsuleCollider>();
            if (col == null) col = go.AddComponent<MagicaCapsuleCollider>();

            // 骨の子（foot）への向きから軸と長さ・中心を求める。カプセルの軸は「最も長い成分」の軸。
            Vector3 v = bone.InverseTransformPoint(child.position);
            float ax = Mathf.Abs(v.x), ay = Mathf.Abs(v.y), az = Mathf.Abs(v.z);
            MagicaCapsuleCollider.Direction dir; float comp;
            if (ax >= ay && ax >= az) { dir = MagicaCapsuleCollider.Direction.X; comp = v.x; }
            else if (ay >= az) { dir = MagicaCapsuleCollider.Direction.Y; comp = v.y; }
            else { dir = MagicaCapsuleCollider.Direction.Z; comp = v.z; }
            col.direction = dir;
            col.reverseDirection = comp < 0f;
            col.alignedOnCenter = true;
            col.SetSize(radius, radius, v.magnitude);
            col.center = v * 0.5f; // 骨と子の真ん中
            EditorUtility.SetDirty(col);
            return col;
        }

        // ───────────── 見た目（UTS マテリアル・リムライト） ─────────────
        // 夜の世界（月明かり・シアンの遺跡）に合わせた色
        static readonly Color RimCyan = new Color(0.30f, 0.80f, 1.00f, 1f);
        static readonly Color OutlineNavy = new Color(0.035f, 0.05f, 0.12f, 1f);
        static readonly Vector3 ShadeTint = new Vector3(0.80f, 0.80f, 1.00f); // 影を青紫へ
        static readonly Color ShadeViolet = new Color(0.55f, 0.55f, 0.85f, 1f);

        public static void SetupLook(GameObject player)
        {
            EnsureFolder("Assets/_Dev/Characters");
            EnsureFolder("Assets/_Dev/Characters/Hero");
            EnsureFolder(MatFolder);

            var map = new Dictionary<Material, Material>();
            foreach (var r in player.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    string path = AssetDatabase.GetAssetPath(m);
                    // すでに複製済み（Hero 側）なら元のベンダー材質を探して再調整する、ベンダー材質なら複製
                    Material source = m;
                    if (path.StartsWith(MatFolder)) { source = FindVendorSource(m.name); if (source == null) continue; }
                    else if (!path.Contains("CombatGirl_Shield/Materials")) continue; // 剣閃など別系統の材質は触らない
                    if (!map.TryGetValue(source, out var copy))
                    {
                        copy = MakeCopy(source);
                        map[source] = copy;
                    }
                    if (mats[i] != copy) { mats[i] = copy; changed = true; }
                }
                if (changed)
                {
                    r.sharedMaterials = mats;
                    EditorUtility.SetDirty(r);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
            }
            AssetDatabase.SaveAssets();
            SetupRimLight(player);
        }

        static Material FindVendorSource(string heroName)
        {
            string n = heroName.StartsWith("Hero_") ? heroName.Substring(5) : heroName;
            foreach (var g in AssetDatabase.FindAssets(n + " t:Material", new[] { "Assets/ThirdParty/CombatGirlsCharacterPack/CombatGirl_Shield/Materials" }))
            {
                var mm = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                if (mm != null && mm.name == n) return mm;
            }
            return null;
        }

        static Material MakeCopy(Material source)
        {
            string dest = $"{MatFolder}/Hero_{source.name}.mat";
            var copy = AssetDatabase.LoadAssetAtPath<Material>(dest);
            if (copy == null)
            {
                AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source), dest);
                copy = AssetDatabase.LoadAssetAtPath<Material>(dest);
            }
            else
            {
                // 再実行時は元の値へ戻してから調整する（二重に暗くならない＝決定的）。GUID は保たれる。
                EditorUtility.CopySerialized(source, copy);
            }
            Tune(copy, source.name);
            EditorUtility.SetDirty(copy);
            return copy;
        }

        /// <summary>材質名で種類を判定して調整する。</summary>
        static void Tune(Material m, string name)
        {
            string n = name.ToLowerInvariant();
            bool eye = n == "eye";
            bool face = n == "face";
            bool skin = n == "body";
            bool hair = n.Contains("hair");
            bool weapon = n.StartsWith("weapon");
            bool cloth = !eye && !face && !skin && !hair && !weapon; // 衣服・鎧

            // 影色：灰色ではなく青紫寄りに（夜の環境光と同じ色相）
            TintShade(m, "_1st_ShadeColor");
            TintShade(m, "_2nd_ShadeColor");

            // 縁取り（リム）：冷たいシアン。光源色には依存させない（夜は月が暗く、依存させると消えるため）
            if (!eye)
            {
                float k = face ? 0.20f : skin ? 0.32f : hair ? 0.20f : weapon ? 0.35f : 0.45f; // 面積の大きい鎧ほど強め。淡い金髪は白飛び・青被りしやすいので弱く
                m.SetFloat("_RimLight", 1f);
                m.SetColor("_RimLightColor", RimCyan * k);
                m.SetFloat("_Is_LightColor_RimLight", 0f);
                m.SetFloat("_RimLight_Power", face ? 0.12f : skin ? 0.16f : hair ? 0.22f : 0.28f); // 大きいほど太い縁
                m.SetFloat("_RimLight_InsideMask", 0.28f);
                m.SetFloat("_Tweak_RimLightMaskLevel", 0f);
            }

            // 輪郭線：細い濃紺（カメラ距離 3〜6m の三人称で太すぎない値）
            if (!eye && !weapon)
            {
                m.SetFloat("_Outline_Width", face ? 0.8f : hair ? 0.9f : 1.0f);
                m.SetColor("_Outline_Color", OutlineNavy);
                m.SetFloat("_Is_BlendBaseColor", 0f);
            }

            // ハイライト：控えめ・冷色（髪の天使の輪／布・鎧のスペキュラ）
            if (hair) m.SetColor("_HighColor", new Color(0.12f, 0.14f, 0.19f, 1f));
            if (cloth) m.SetColor("_HighColor", new Color(0.30f, 0.33f, 0.42f, 1f));

            // 顔は夜でも読めるように：光源色に依存しない明るさ＋影を明るく
            if (face)
            {
                m.SetFloat("_Is_LightColor_Base", 0f);
                m.SetColor("_1st_ShadeColor", new Color(0.86f, 0.77f, 0.88f, 1f));
            }
        }

        static void TintShade(Material m, string prop)
        {
            if (!m.HasProperty(prop)) return;
            Color c = m.GetColor(prop);
            Color t = new Color(c.r * ShadeTint.x, c.g * ShadeTint.y, c.b * ShadeTint.z, 1f);
            Color v = new Color(c.r * ShadeViolet.r, c.g * ShadeViolet.g, c.b * ShadeViolet.b, 1f);
            m.SetColor(prop, Color.Lerp(t, v, 0.25f));
        }

        static void SetupRimLight(GameObject player)
        {
            var existing = player.transform.Find("HeroRimLight");
            GameObject go = existing != null ? existing.gameObject : new GameObject("HeroRimLight");
            if (existing == null) go.transform.SetParent(player.transform, false);
            var l = go.GetComponent<Light>();
            if (l == null) l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.45f, 0.82f, 1f);
            l.intensity = 0.8f;
            l.range = 3.2f;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            var rim = go.GetComponent<HeroRimLight>();
            if (rim == null) rim = go.AddComponent<HeroRimLight>();
            EditorUtility.SetDirty(l);
            EditorUtility.SetDirty(rim);
        }

        // ───────────── 補助 ─────────────
        static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        static Transform FindChildByPrefix(Transform parent, string prefix)
        {
            foreach (Transform c in parent) if (c.name.StartsWith(prefix)) return c;
            return null;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'), System.IO.Path.GetFileName(path));
        }
    }
}

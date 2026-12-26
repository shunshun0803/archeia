using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace TinkerTinker.Grunt.EditorTools
{
    /// <summary>
    /// 敵の被弾・倒れ・起き上がりのモーションを Frank Slash Pack のダメージ集（79 本）から取り出し、雑魚と機騎士の Animator に
    /// ステートとして足すツール（メニュー <c>Tinker/Grunt/Build Reaction Clips</c>）。
    /// 2026-10-23 の研究室の指摘「ずっと同じ絵が続くとつまらない（敵のリアクションを変える）」への対応の土台。
    ///
    /// 【なぜ FBX ごと複製するか】雑魚・機騎士はルートモーションを使わない（位置はスクリプトが動かす）。人型のクリップの根元の
    ///  上下・回転が「抜き出された」ままだと、倒れても腰が宙に残る・起き上がると沈む（機騎士で実測済み、CLAUDE.md の「平原の機騎士」）。
    ///  上下と回転をポーズに焼き込む設定（lockRootHeightY / lockRootRotation）は FBX の読み込み時にしか効かないので、
    ///  パックの FBX を <c>_Dev/Animation/Reactions/</c> へ複製して読み込み設定を付ける。前後左右は抜き出す（押し戻しはスクリプト）。
    /// 【git】複製した .FBX は素材そのもの（再配布にあたる）なので git 対象外、.meta だけコミットする（別の環境ではパックを入れて
    ///  このメニューを実行すれば同じ GUID で作り直され、Animator の参照が戻る）。
    /// 【ステート名】<c>R_</c> + パックのクリップ名（例 R_Mid_L、R_Bound03）。遷移は張らず、GruntView/BossView が CrossFadeInFixedTime で直接呼ぶ。
    /// </summary>
    public static class ReactionClipBuilder
    {
        const string PackFolder = "Assets/Frank_Slash_Pack/Assets/Animations/Frank_SlashPack_Damages/Damages_InPlace/";
        const string PackPrefix = "Frank_Damage@Damage_";
        const string PackSuffix = "_iP";
        public const string OutFolder = "Assets/_Dev/Animation/Reactions";
        const string AvatarModel = "Assets/Frank_Slash_Pack/Assets/Meshes/Frank_Sword2_Damage_Man_Skin.FBX";
        public const string StatePrefix = "R_";

        /// <summary>雑魚の Animator（盾兵・射手・隊長などの Override Controller はこれを元にしているので、ここに足せば全員に入る）。</summary>
        const string GruntController = "Assets/_Dev/Animation/GruntSoldier.controller";

        /// <summary>取り出すクリップ（パックの名前の Damage_ と _iP の間）と、ループするか。</summary>
        public static readonly (string name, bool loop)[] Clips =
        {
            // のけぞり：上段・中段 × 当たった向き（F=前から B=後ろから L/R=左右から）、下段は左右だけ 2 種ずつ。
            ("High_F", false), ("High_B", false), ("High_L", false), ("High_R", false),
            ("Mid_F", false), ("Mid_B", false), ("Mid_L", false), ("Mid_R", false),
            ("Low_L1", false), ("Low_L2", false), ("Low_R1", false), ("Low_R2", false),
            // 強い被弾：前後に大きく／左右は頭・胸・足のどこを打たれたか。
            ("Strong_F1", false), ("Strong_F2", false), ("Strong_B1", false), ("Strong_B2", false),
            ("Strong_L", false), ("Strong_L_Head", false), ("Strong_L_Chest", false), ("Strong_L_Foot", false),
            ("Strong_R", false), ("Strong_R_Head", false), ("Strong_R_Chest", false), ("Strong_R_Foot", false),
            // 突き刺された。
            ("Sting_F", false), ("Sting_B", false), ("Sting_L", false), ("Sting_R", false),
            // 空中（打ち上げ・回転・錐もみ）→ 地面で跳ねる。
            ("Air", false), ("Air_Spin", false), ("Air_Screw", false),
            ("Bound01", false), ("Bound02", false), ("Bound03", false), ("Bound04", false), ("Bound05", false), ("Bound06", false),
            // 立ったまま倒れ込む → 起き上がり（P＝うつ伏せ、L＝仰向け）。
            ("KnockDown_01", false), ("KnockDown_02", false), ("KnockDown_03", false), ("KnockDown_04", false), ("KnockDown_05", false),
            ("Getup01_P", false), ("Getup02_L", false), ("Getup03_L", false), ("Getup04_L", false),
            // よろめき（始め → ふらつき（ループ）→ 立て直し）と、そのまま崩れ落ちる。
            ("Stun01_start", false), ("Stun01_loop", true), ("Stun01_end", false),
            ("Stun02_start", false), ("Stun02_loop", true), ("Stun02_end", false),
            ("Stun03_start", false), ("Stun03_loop", true), ("Stun03_end", false),
            ("High_StunDown", false), ("Mid_StunDown", false), ("Low_StunDown", false),
            // 壁に叩きつけられる・感電。
            ("WallBound", false), ("Wall_B", false), ("Wall_L", false), ("Wall_R", false),
            ("E-Shock_01", false), ("E-Shock_02", false),
            // 死に方（上段・中段・下段）。
            ("KO_High_1", false), ("KO_High_2", false), ("KO_Mid_1", false), ("KO_Mid_2", false), ("KO_Low_1", false), ("KO_Low_2", false),
            // とどめの組みの斬られる側（主人公の Execution と組。クリティカル技のセットの Hit フォルダ）。
            ("Critical_Warrior_Hit", false),
        };

        /// <summary>とどめの組みの斬られる側の元の FBX（被弾パックとは別のフォルダ）。</summary>
        const string CriticalHitSource = "Assets/Frank_Slash_Pack/Assets/Animations/Frank_SlashPack_Critical_Skills/Damages_Critical_Set/Hit/Frank_Damage@Damage_Critical_Warrior_Hit.FBX";
        /// <summary>斬られる側の再生倍率（主人公の Execution と同じ 2 倍速＝進捗がそろう）。</summary>
        public const float CriticalHitSpeed = 2f;

        static string SourceOf(string name) =>
            name == "Critical_Warrior_Hit" ? CriticalHitSource : PackFolder + PackPrefix + name + PackSuffix + ".FBX";

        [MenuItem("Tinker/Grunt/Build Reaction Clips")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Frank_Slash_Pack"))
            {
                Debug.LogWarning("[ReactionClipBuilder] Frank_Slash_Pack が見つかりません（THIRDPARTY_ASSETS.md 参照）。");
                return;
            }
            var clips = PrepareClips();
            int added = AddStates(GruntController, clips);
            SetStateSpeed(GruntController, StatePrefix + "Critical_Warrior_Hit", CriticalHitSpeed);
            AssetDatabase.SaveAssets();
            Debug.Log($"[ReactionClipBuilder] {clips.Count}/{Clips.Length} 本を取り出し、雑魚の Animator にステートを {added} 個足しました。");
        }

        /// <summary>FBX を複製して読み込み設定（人型・上下と回転を焼き込み・前後左右は抜き出す）を付ける。名前 → クリップ。</summary>
        public static Dictionary<string, AnimationClip> PrepareClips()
        {
            if (!AssetDatabase.IsValidFolder(OutFolder)) AssetDatabase.CreateFolder("Assets/_Dev/Animation", "Reactions");
            Avatar avatar = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(AvatarModel)) if (o is Avatar a) avatar = a;
            string root = System.IO.Path.GetDirectoryName(Application.dataPath);
            var result = new Dictionary<string, AnimationClip>();
            AssetDatabase.StartAssetEditing();
            var toImport = new List<string>();
            try
            {
                foreach (var (name, loop) in Clips)
                {
                    string src = SourceOf(name);
                    string dst = $"{OutFolder}/{name}.FBX";
                    if (!System.IO.File.Exists(System.IO.Path.Combine(root, src))) { Debug.LogWarning("[ReactionClipBuilder] 見つからない: " + src); continue; }
                    string dstFull = System.IO.Path.Combine(root, dst);
                    if (!System.IO.File.Exists(dstFull)) System.IO.File.Copy(System.IO.Path.Combine(root, src), dstFull);
                    toImport.Add(dst);
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            foreach (var dst in toImport) AssetDatabase.ImportAsset(dst);

            for (int i = 0; i < Clips.Length; i++)
            {
                var (name, loop) = Clips[i];
                string dst = $"{OutFolder}/{name}.FBX";
                var mi = AssetImporter.GetAtPath(dst) as ModelImporter;
                if (mi == null) continue;
                // とどめの組みの斬られる側は、押される前後左右もポーズに焼き込む（体ごと後ろへ押されて見える。
                // 抜き出すと捨てられて、斬る側だけが前へ出て相手を突き抜けた）。倒れてそのまま消えるので位置が戻る問題は無い。
                bool bakeXZ = name == "Critical_Warrior_Hit";
                if (!IsConfigured(mi, loop, bakeXZ))
                {
                    mi.materialImportMode = ModelImporterMaterialImportMode.None;
                    mi.animationType = ModelImporterAnimationType.Human;
                    mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                    mi.sourceAvatar = avatar;
                    mi.importAnimation = true;
                    var settings = mi.defaultClipAnimations;
                    foreach (var c in settings)
                    {
                        c.name = name;
                        c.loopTime = loop;
                        c.lockRootRotation = true;        // 回転はポーズに焼き込む（倒れて向きが変わる・錐もみの回転を見せる）
                        c.lockRootHeightY = true;         // 上下もポーズに焼き込む（倒れる・跳ねる・起き上がる）
                        c.lockRootPositionXZ = bakeXZ;    // 前後左右は抜き出す（押し戻し・吹き飛びはスクリプト）。組みの斬られる側だけ焼き込む
                        c.keepOriginalPositionXZ = true;
                        c.keepOriginalOrientation = true; // 元の向き・高さを基準に（足が地面に着いた高さのまま）
                        c.keepOriginalPositionY = true;
                    }
                    mi.clipAnimations = settings;
                    mi.SaveAndReimport();
                }
                foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(dst))
                    if (o is AnimationClip clip && !clip.name.StartsWith("__preview")) result[name] = clip;
            }
            return result;
        }

        static bool IsConfigured(ModelImporter mi, bool loop, bool bakeXZ)
        {
            if (mi.animationType != ModelImporterAnimationType.Human) return false;
            var clips = mi.clipAnimations;
            if (clips == null || clips.Length == 0) return false;
            foreach (var c in clips)
                if (!c.lockRootHeightY || !c.lockRootRotation || c.lockRootPositionXZ != bakeXZ || c.loopTime != loop) return false;
            return true;
        }

        /// <summary>取り出し済みのクリップを読む（FBX の複製が無いものは飛ばす）。名前 → クリップ。機騎士の Animator に足す時に使う。</summary>
        public static Dictionary<string, AnimationClip> LoadClips()
        {
            var result = new Dictionary<string, AnimationClip>();
            foreach (var (name, _) in Clips)
                foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath($"{OutFolder}/{name}.FBX"))
                    if (o is AnimationClip clip && !clip.name.StartsWith("__preview")) result[name] = clip;
            return result;
        }

        /// <summary>ステート 1 つの再生倍率だけ変える（無ければ何もしない）。</summary>
        public static void SetStateSpeed(string controllerPath, string stateName, float speed)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null) return;
            foreach (var cs in controller.layers[0].stateMachine.states)
                if (cs.state.name == stateName) cs.state.speed = speed;
            EditorUtility.SetDirty(controller);
        }

        /// <summary>Animator の最初のレイヤーに R_* のステートを足す（あれば中身だけ差し替える）。足した数。</summary>
        public static int AddStates(string controllerPath, Dictionary<string, AnimationClip> clips, float speed = 1f)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null) { Debug.LogWarning("[ReactionClipBuilder] Animator が見つからない: " + controllerPath); return 0; }
            var sm = controller.layers[0].stateMachine;
            var byName = new Dictionary<string, AnimatorState>();
            foreach (var cs in sm.states) byName[cs.state.name] = cs.state;
            int added = 0, i = 0;
            foreach (var (name, _) in Clips)
            {
                if (!clips.TryGetValue(name, out var clip)) continue;
                string stateName = StatePrefix + name;
                if (!byName.TryGetValue(stateName, out var st))
                {
                    st = sm.AddState(stateName, new Vector3(1300 + (i % 6) * 210, (i / 6) * 55, 0));
                    added++;
                }
                st.motion = clip;
                st.speed = speed;
                st.writeDefaultValues = true;
                i++;
            }
            EditorUtility.SetDirty(controller);
            return added;
        }

        /// <summary>
        /// 取り出したクリップを測る（長さ・終わりの姿勢が仰向けかうつ伏せか・腰の高さ）。Console と Captures/reaction_clips.md に出す。
        /// 跳ねる・倒れ込むの後にどの起き上がりをつなぐか（うつ伏せ＝Getup01_P、仰向け＝Getup02〜04_L）を決めるのに使う。
        /// </summary>
        [MenuItem("Tinker/Grunt/Measure Reaction Clips")]
        public static void Measure()
        {
            var clips = PrepareClips();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Dev/Features/Grunt/GruntSoldier.prefab");
            if (prefab == null) { Debug.LogWarning("[ReactionClipBuilder] 雑魚のプレハブが見つからない"); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var sb = new StringBuilder("| clip | 秒 | 始めの腰の高さ | 終わりの腰の高さ | 終わりの胸の向き |\n|---|---|---|---|---|\n");
            try
            {
                var animator = go.GetComponentInChildren<Animator>();
                var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                var chest = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
                foreach (var (name, _) in Clips)
                {
                    if (!clips.TryGetValue(name, out var clip)) continue;
                    clip.SampleAnimation(animator.gameObject, 0f);
                    float h0 = hips.position.y - go.transform.position.y;
                    clip.SampleAnimation(animator.gameObject, clip.length);
                    float h1 = hips.position.y - go.transform.position.y;
                    // 胸の前（キャラの前＝ボーンの前方向は骨格で違うので、腰→胸と左右の外積から求める）。
                    Vector3 up = (chest.position - hips.position).normalized;
                    Vector3 right = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg).position - animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position;
                    Vector3 front = Vector3.Cross(right.normalized, up).normalized;
                    string pose = h1 > 0.6f ? "立っている" : front.y > 0.4f ? "仰向け" : front.y < -0.4f ? "うつ伏せ" : "横向き";
                    sb.AppendLine($"| {name} | {clip.length:F2} | {h0:F2} | {h1:F2} | {pose} ({front.y:F2}) |");
                }
            }
            finally { Object.DestroyImmediate(go); }
            string path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath), "Captures", "reaction_clips.md");
            System.IO.File.WriteAllText(path, sb.ToString());
            Debug.Log("[ReactionClipBuilder] 測った結果: " + path + "\n" + sb);
        }
    }
}

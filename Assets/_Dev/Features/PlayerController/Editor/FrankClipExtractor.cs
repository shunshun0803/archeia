using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.PlayerController.EditorTools
{
    /// <summary>
    /// Frank Slash Pack（git 対象外の Asset Store パック）から、主人公で使うクリップを <c>Assets/_Dev/Animation/Frank/</c> へ
    /// .anim としてコピーするエディタツール。メニュー <c>Tinker/Animation/Extract Frank Clips</c>。
    ///
    /// 【なぜコピーするか】パックの移動クリップはループ設定がオフで、ブレンドツリーに入れると 1 周で止まる。
    /// パック（ThirdParty）の読み込み設定は触らない方針なので、使う分だけ複製してこちらで設定（ループ等）を付ける。
    /// 【git】複製した .anim は素材そのもの（再配布にあたる）なので git 対象外、.meta だけコミットする。
    /// 別の環境ではパックを入れてからこのメニューを実行すれば、同じ .meta（GUID）で作り直され、Animator の参照が戻る。
    /// 既にある .anim は中身だけ上書きする（GUID を変えない）。
    /// </summary>
    public static class FrankClipExtractor
    {
        const string PackRoot = "Assets/Frank_Slash_Pack/Assets/Animations/";
        public const string OutFolder = "Assets/_Dev/Animation/Frank";
        public const string SoulsFolder = "Assets/_Dev/Animation/Souls";

        /// <summary>複製するクリップ：(パックのフォルダ内の FBX 名の一部, クリップ名, 出力名, ループするか)。</summary>
        static readonly (string fbx, string clip, string outName, bool loop)[] Clips = BuildList();

        static (string, string, string, bool)[] BuildList()
        {
            var list = new List<(string, string, string, bool)>();
            const string loco = "Frank_SlashPack_Sword2/FBX_Animation_Pack/Frank_Sword2_03_Locomotion_InPlace";
            string[] dirs = { "F", "FR", "R", "BR", "B", "BL", "L", "FL" };
            foreach (var d in dirs)
            {
                list.Add((loco, "Frank_Sword2@8Way_Walk_" + d, "Walk_" + d, true));
                list.Add((loco, "Frank_Sword2@8Way_Run_" + d, "Run_" + d, true));
                list.Add((loco, "Frank_Sword2@8Way_Walk_Guard_" + d, "GuardWalk_" + d, true));
            }
            list.Add(("Frank_SlashPack_Sword2/FBX_Animation_Pack/Frank_Sword2_01_Equip", "Frank_Sword2@Equip_Idle", "Idle", true));
            list.Add(("Frank_SlashPack_Sword2/FBX_Animation_Pack/Frank_Sword2_06_Guard_n_Parry", "Frank_Sword2@Guard", "GuardIdle", true));

            // 通常コンボ（Attack1〜4）とダッシュ攻撃（Attack5）。ルートモーションで踏み込む。
            const string split = "Frank_SlashPack_Sword2/FBX_Animation_Pack/Frank_Sword2_20_Combo_Split";
            list.Add((split, "Frank_Sword2@Combo08_1", "Attack1", false));
            list.Add((split, "Frank_Sword2@Combo08_2", "Attack2", false));
            list.Add((split, "Frank_Sword2@Combo08_3", "Attack3", false));
            list.Add((split, "Frank_Sword2@Combo07_3", "Attack4", false));
            list.Add(("Frank_SlashPack_Sword2/FBX_Animation_Pack/Frank_Sword2_22_Moving_RootMotion", "Frank_Sword2@Running_Attack01_RootMotion", "DashAttack", false));

            // パリィ（弾くモーション）・ガードで受け止める・致命の反撃（Attack6）。
            const string parry = "Frank_SlashPack_Sword2/FBX_Animation_Pack/Frank_Sword2_06_Guard_n_Parry";
            list.Add((parry, "Frank_Sword2@Parry1", "Parry", false));
            list.Add((parry, "Frank_Sword2@Blocked", "Blocked", false));
            list.Add((parry, "Frank_Sword2@Parry_Attack1", "Riposte", false));
            // 致命の一撃（ダウンしたボス・武将へのとどめ）：剣を高く掲げて溜め、しゃがみ込みながら足元へ突き下ろす（Grab02。
            // 剣先の速さの実測で突き下ろしは進捗 0.5〜0.58）。Parry_Attack2/3・Grab01 と見比べて、倒れた相手に刺す形が一番合った。
            list.Add(("Frank_SlashPack_Sword2/FBX_Animation_Pack/Frank_Sword2_19_Grab", "Frank_Sword2@Grab02", "Deathblow", false));

            // スキル（Skill1〜3）と無双乱舞（Skill4）。跳ぶ技の縦の動きはルートモーション側にあるので、
            // PlayerModel がスキル中だけ縦のルートモーションもキャラの移動に使う（Bake Into Pose Y は複製した .anim では効かなかった）。
            const string skill = "Frank_SlashPack_Sword2/FBX_Animation_Pack/Frank_Sword2_13_Skill";
            list.Add((skill, "Frank_Sword2@Skill04", "Skill1", false));
            list.Add((skill, "Frank_Sword2@Skill02_cine", "Skill2", false));
            list.Add((skill, "Frank_Sword2@Skill07", "Skill3", false));
            list.Add((skill, "Frank_Sword2@Skill01_cine", "Ultimate", false));

            // 派生攻撃（□…□△）。C2（昇竜斬）は強攻撃の 2 段目と同じ Combo08_2（Attack2.anim）を使うので取り出し不要。
            list.Add((skill, "Frank_Sword2@Skill06", "Charge3", false));       // C3 乱れ斬り
            list.Add((skill, "Frank_Sword2@Skill08", "Charge4", false));       // C4 旋風陣
            list.Add((skill, "Frank_Sword2@Skill03_cine", "Charge5", false));  // C5 突進連撃

            // ジャンプと空中攻撃（無双のジャンプ攻撃・空中コンボ）。Jump_01 は踏み切り(0.15s)→空中(0.57s, ループ)→着地(0.28s)。
            // 空中攻撃 3 段は剣先の速さを実測：01＝斬り上げ(0.30〜0.45)、02＝大きな斬り下ろし(0.30〜0.45、急降下斬りにも使う)、
            // 03＝前へ 1.2m 突っ込む締め(0.20〜0.30)。
            const string jump = "Frank_SlashPack_Sword2/FBX_Animation_Pack/Frank_Sword2_05_Jump";
            list.Add((jump, "Frank_Sword2@Jump_01_Start", "JumpStart", false));
            list.Add((jump, "Frank_Sword2@Jump_01_Air", "JumpAir", true));
            list.Add((jump, "Frank_Sword2@Jump_01_End", "JumpLand", false));
            const string air = "Frank_SlashPack_Sword2/FBX_Animation_Pack/Frank_Sword2_12_Air_Attack";
            list.Add((air, "Frank_Sword2@Air_Attack01", "AirAttack1", false));
            list.Add((air, "Frank_Sword2@Air_Attack02", "AirAttack2", false));
            list.Add((air, "Frank_Sword2@Air_Attack03", "AirAttack3", false));

            // 足運び（2026-10-28、TASKS.md C）：走り・ダッシュから止まる時の滑り（その場版）と、走りからの切り返しの 180° ターン。
            const string slide = "Frank_SlashPack_Sword2/FBX_Animation_Pack/Frank_Sword2_16_Sliding";
            list.Add((slide, "Frank_Sword2@Sliding_equip_Run_In_Place", "BrakeRun", false));
            list.Add((slide, "Frank_Sword2@Sliding_equip_Sprint_In_Place", "BrakeSprint", false));
            const string turn = "Frank_SlashPack_Sword2/FBX_Animation_Pack/Frank_Sword2_17_Turn_45_90_180";
            list.Add((turn, "Frank_Sword2@Turn_Left_180", "PivotL", false));
            list.Add((turn, "Frank_Sword2@Turn_Right_180", "PivotR", false));

            // ロックオン中の転がり（8 方向、約 2.9m）。（左後ろはパックのクリップ名の末尾に空白があるが、取り出しは名前を Trim して比べる）
            const string evade = "Frank_SlashPack_Sword2/FBX_Animation_Pack/Frank_Sword2_02_Evade";
            list.Add((evade, "Frank_Sword2@Evade_F", "Roll_F", false));
            list.Add((evade, "Frank_Sword2@Evade_FR", "Roll_FR", false));
            list.Add((evade, "Frank_Sword2@Evade_R", "Roll_R", false));
            list.Add((evade, "Frank_Sword2@Evade_BR", "Roll_BR", false));
            list.Add((evade, "Frank_Sword2@Evade_B", "Roll_B", false));
            list.Add((evade, "Frank_Sword2@Evade_BL", "Roll_BL", false));
            list.Add((evade, "Frank_Sword2@Evade_L", "Roll_L", false));
            list.Add((evade, "Frank_Sword2@Evade_FL", "Roll_FL", false));

            // 被弾の向きごとの反応（2026-10-28、TASKS.md C）：前後左右×上段・中段、強い一撃でよろける、吹き飛ばされて倒れる。
            const string hit = "Frank_SlashPack_Sword2/FBX_Animation_Pack/Frank_Sword2_07_Hit";
            list.Add((hit, "Frank_Sword2@Hit01", "HitF_High", false));
            list.Add((hit, "Frank_Sword2@Hit02", "HitF_High2", false));
            list.Add((hit, "Frank_Sword2@Hit08", "HitF_Mid", false));
            list.Add((hit, "Frank_Sword2@Hit_B_High", "HitB_High", false));
            list.Add((hit, "Frank_Sword2@Hit_B_Mid", "HitB_Mid", false));
            list.Add((hit, "Frank_Sword2@Hit_L_High", "HitL_High", false));
            list.Add((hit, "Frank_Sword2@Hit_L_Mid", "HitL_Mid", false));
            list.Add((hit, "Frank_Sword2@Hit_R_High", "HitR_High", false));
            list.Add((hit, "Frank_Sword2@Hit_R_Mid", "HitR_Mid", false));
            list.Add((hit, "Frank_Sword2@Hit03", "HitF_Heavy", false));
            list.Add((hit, "Frank_Sword2@Hit07", "HitKnockdown", false));

            // 目覚め（章の始まりの演出）のクリップはここでは取り出さない：上下の動きをポーズに焼き込む必要があり、
            // 焼き込みは FBX の読み込み時にしか効かないので、Setup Air States（PlayerAirAnimatorSetup.PrepareWakeUpClip）が FBX ごと複製する。

            // 平原の武将（大剣）のクリップはここでは取り出さない：倒れる・起き上がる・跳ぶの上下の動きをポーズに焼き込む必要があり、
            // 焼き込みは FBX の読み込み時にしか効かない（複製した .anim では効かない）ため、GeneralBuilder が FBX ごと複製して読み込み設定を付ける。

            // 灯火台で休む・灯火の雫（Souls-like Essentials、git 対象外）。"Assets/" から始まる FBX はパスそのまま、
            // 出力名に "Souls/" を付けると Assets/_Dev/Animation/Souls/ へ書き出す。
            const string souls = "Assets/animations/Souls-like Essentials/";
            list.Add((souls + "Potion_Drink", "Potion_Drink", "Souls/Drink", false));
            list.Add((souls + "Bonfire_Start", "Bonfire_Start", "Souls/RestStart", false));
            list.Add((souls + "Bonfire_Idle", "Bonfire_Idle", "Souls/RestIdle", true));
            list.Add((souls + "Bonfire_End", "Bonfire_End", "Souls/RestEnd", false));
            return list.ToArray();
        }

        [MenuItem("Tinker/Animation/Extract Frank Clips")]
        public static void Extract()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Frank_Slash_Pack"))
            {
                Debug.LogWarning("[FrankClipExtractor] Frank_Slash_Pack が見つかりません（THIRDPARTY_ASSETS.md 参照）。");
                return;
            }
            if (!AssetDatabase.IsValidFolder(OutFolder)) AssetDatabase.CreateFolder("Assets/_Dev/Animation", "Frank");
            if (!AssetDatabase.IsValidFolder(SoulsFolder)) AssetDatabase.CreateFolder("Assets/_Dev/Animation", "Souls");

            int ok = 0;
            var cache = new Dictionary<string, Object[]>();
            foreach (var (fbx, clipName, outPath, loop) in Clips)
            {
                var src = FindClip(fbx, clipName, cache);
                if (src == null) { Debug.LogWarning($"[FrankClipExtractor] 見つからない: {fbx} / {clipName}"); continue; }

                var copy = Object.Instantiate(src);
                // "Souls/Drink" のようにフォルダ付きの出力名は Assets/_Dev/Animation/ からの相対パス。
                string path = outPath.Contains("/") ? $"Assets/_Dev/Animation/{outPath}.anim" : $"{OutFolder}/{outPath}.anim";
                string outName = System.IO.Path.GetFileName(outPath);
                copy.name = outName;
                var settings = AnimationUtility.GetAnimationClipSettings(copy);
                settings.loopTime = loop;
                AnimationUtility.SetAnimationClipSettings(copy, settings);

                var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (existing != null)
                {
                    EditorUtility.CopySerialized(copy, existing); // GUID を保ったまま中身を差し替える
                    existing.name = outName;
                    EditorUtility.SetDirty(existing);
                    Object.DestroyImmediate(copy);
                }
                else
                {
                    AssetDatabase.CreateAsset(copy, path);
                }
                ok++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[FrankClipExtractor] {ok}/{Clips.Length} 本のクリップを {OutFolder} に書き出しました。");
        }

        static AnimationClip FindClip(string fbx, string clipName, Dictionary<string, Object[]> cache)
        {
            if (!cache.TryGetValue(fbx, out var assets))
            {
                string path = null;
                string root = fbx.StartsWith("Assets/") ? "" : PackRoot;
                foreach (var ext in new[] { ".FBX", ".fbx" })
                {
                    if (AssetDatabase.LoadMainAssetAtPath(root + fbx + ext) != null) { path = root + fbx + ext; break; }
                }
                assets = path != null ? AssetDatabase.LoadAllAssetsAtPath(path) : new Object[0];
                cache[fbx] = assets;
            }
            // パックのクリップ名は末尾に空白が付いている物がある（"8Way_Run_F " など）ので前後の空白を無視して比べる。
            foreach (var o in assets)
            {
                if (o is AnimationClip c && !c.name.StartsWith("__preview") && c.name.Trim() == clipName) return c;
            }
            return null;
        }
    }
}

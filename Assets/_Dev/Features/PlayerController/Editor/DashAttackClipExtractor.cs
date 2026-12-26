using UnityEditor;
using UnityEngine;

namespace TinkerTinker.PlayerController.EditorTools
{
    /// <summary>
    /// ダッシュ攻撃（Attack5）の候補 3 本（2026-11-15 試遊で B2 / B3 / B8 に絞られた）を
    /// <c>Assets/_Dev/Animation/Player/DashAttack/</c> へ .anim として複製するツール。
    /// メニュー <c>Tinker/Animation/Extract Dash Attack Clips</c>。
    ///
    /// 【なぜ複製か】パック（ARPGPack・Shinabro。どちらも git 対象外の Asset Store 素材）の読み込み設定は触らない方針なので、
    /// 使う分だけ複製してこちらで設定（ループ無し）を付ける（Frank の FrankClipExtractor と同じ流儀）。
    /// 【git】.anim は素材そのもの＝git 対象外、.meta だけコミット（GUID を保ち、Animator の参照が戻る）。
    /// 既にある .anim は中身だけ上書き（GUID を変えない）。
    /// </summary>
    public static class DashAttackClipExtractor
    {
        public const string OutFolder = "Assets/_Dev/Animation/Player/DashAttack";

        /// <summary>(出力名, 元のアセットのパス, FBX の中のクリップ名。.anim 単体なら null)。</summary>
        static readonly (string outName, string path, string clip)[] Sources =
        {
            ("B2", "Assets/ARPGPack/ARPGWarrior/Animations/Humanoid/ARPG_Warrior_Attack_Sprint.anim", null),
            ("B3", "Assets/ARPGPack/ARPGWarrior/Animations/Humanoid/ARPG_Warrior_Attack_Dodge_to_Combo1.anim", null),
            ("B8", "Assets/Shinabro/Platform_Animation/Animation/01_Sword&Shield/Stander@Sword&Shield_Skill6_Move.FBX", "Sword&Shield_Skill6_Move"),
        };

        [MenuItem("Tinker/Animation/Extract Dash Attack Clips")]
        public static void Extract()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Dev/Animation/Player")) AssetDatabase.CreateFolder("Assets/_Dev/Animation", "Player");
            if (!AssetDatabase.IsValidFolder(OutFolder)) AssetDatabase.CreateFolder("Assets/_Dev/Animation/Player", "DashAttack");
            int ok = 0;
            foreach (var (outName, path, clipName) in Sources)
            {
                AnimationClip src = null;
                if (clipName == null) src = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                else
                {
                    foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                        if (o is AnimationClip c && !c.name.StartsWith("__preview") && c.name == clipName) { src = c; break; }
                }
                if (src == null) { Debug.LogWarning($"[DashAttackClipExtractor] 見つからない: {path} {clipName}"); continue; }

                var copy = Object.Instantiate(src);
                copy.name = outName;
                var st = AnimationUtility.GetAnimationClipSettings(copy);
                st.loopTime = false; // 一回きりの技
                AnimationUtility.SetAnimationClipSettings(copy, st);

                string dst = $"{OutFolder}/{outName}.anim";
                var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(dst);
                if (existing != null)
                {
                    EditorUtility.CopySerialized(copy, existing); // GUID を保ったまま中身を差し替える
                    existing.name = outName;
                    EditorUtility.SetDirty(existing);
                    Object.DestroyImmediate(copy);
                }
                else AssetDatabase.CreateAsset(copy, dst);
                ok++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[DashAttackClipExtractor] {ok}/{Sources.Length} 本を {OutFolder} へ書き出しました。");
        }
    }
}

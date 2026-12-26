using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.PlayerController.EditorTools
{
    /// <summary>
    /// 鋼の強化特殊攻撃「不動の構え」（Charge19）のクリップを、2 本のクリップをつないで作る（WarriorMovesetApplier から呼ばれる。何度実行しても同じ結果）。
    ///
    /// 【なぜつなぐか】技は Animator の 1 ステート＝1 クリップで、進捗（normalizedTime）で当たり・終わりを決める。
    /// 「構えて待つ（1.5 秒）→ 大反撃」を 1 本の進捗で扱えるよう、Frank 剣盾の Guard（盾を構える姿勢）を繰り返して <see cref="HoldClipSeconds"/> 秒、
    /// 続けて ShieldAttack02（盾で叩きつける大振り。手の最速 25.6m/s が進捗 0.40、前へ 2.23m 踏み込む）を、短いブレンド（<see cref="BlendSeconds"/>）でつなぐ。
    /// 【秒数】構えのクリップ時間は 1.8 秒＝Animator の SkillSpeed（1.2）が掛かって実時間 1.5 秒（PerkEffects.SteadfastSeconds）。ステートの速度は 1.0 のまま。
    /// 【ルートモーション】構えの間は動かない（反撃の始まりの値で平らに保つ）、反撃は ShieldAttack02 のルートモーション（前へ 2.2m）をそのまま使う。
    /// </summary>
    public static class SteelClipBuilder
    {
        public const string OutPath = WarriorMovesetApplier.OutFolder + "/W_Charge19.anim";
        const string Root = "Assets/Frank_Slash_Pack/Assets/Animations/Frank_SlashPack_Warrior/FBX Animation/";
        const string GuardFbx = Root + "In_Place/Frank_RPG_Warrior_Guard.FBX";
        const string CounterFbx = Root + "Root_Motion/Frank_RPG_Warrior_ShieldAttack02.FBX";

        /// <summary>構えを保つクリップ内の時間（秒）。SkillSpeed 1.2 で実時間 1.5 秒。</summary>
        public const float HoldClipSeconds = 1.8f;
        /// <summary>構えから反撃へつなぐブレンド（秒、クリップ内の時間）。</summary>
        public const float BlendSeconds = 0.15f;
        const float Step = 1f / 30f;

        static AnimationClip LoadFbxClip(string fbx)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbx))
                if (o is AnimationClip c && !c.name.StartsWith("__preview__")) return c;
            return null;
        }

        /// <summary>つないだクリップを作る（または GUID を保って中身を差し替える）。戻り値は全体の長さ（秒）。</summary>
        public static float Build()
        {
            var guard = LoadFbxClip(GuardFbx);
            var counter = LoadFbxClip(CounterFbx);
            if (guard == null || counter == null) { Debug.LogWarning("[SteelClip] Guard / ShieldAttack02 が見つかりません"); return 0f; }

            float total = HoldClipSeconds + counter.length;
            var clip = new AnimationClip { name = "W_Charge19", frameRate = 30f };
            var guardCurves = new Dictionary<EditorCurveBinding, AnimationCurve>();
            foreach (var b in AnimationUtility.GetCurveBindings(guard)) guardCurves[b] = AnimationUtility.GetEditorCurve(guard, b);

            foreach (var b in AnimationUtility.GetCurveBindings(counter))
            {
                var cc = AnimationUtility.GetEditorCurve(counter, b);
                bool root = b.propertyName.StartsWith("RootT") || b.propertyName.StartsWith("RootQ");
                float start = cc.Evaluate(0f);
                guardCurves.TryGetValue(b, out var gc);

                var keys = new List<Keyframe>();
                float hold = HoldClipSeconds;
                for (float t = 0f; t < hold - 1e-4f; t += Step)
                {
                    float v;
                    if (root || gc == null) v = start; // 構えの間は動かない（反撃の始まりの値で平ら）
                    else
                    {
                        float gt = guard.length > 0f ? Mathf.Repeat(t, guard.length) : 0f;
                        v = gc.Evaluate(gt);
                        float blendStart = hold - BlendSeconds;
                        if (t > blendStart) v = Mathf.Lerp(v, start, Mathf.Clamp01((t - blendStart) / BlendSeconds));
                    }
                    keys.Add(new Keyframe(t, v));
                }
                // 反撃：元のキー（接線ごと）を構えの長さだけずらして足す。
                foreach (var k in cc.keys)
                {
                    var nk = k; nk.time = k.time + hold;
                    keys.Add(nk);
                }
                var curve = new AnimationCurve(keys.ToArray());
                for (int i = 0; i < curve.length; i++) if (i < keys.Count && keys[i].time < hold - 1e-4f) { AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear); AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear); }
                AnimationUtility.SetEditorCurve(clip, b, curve);
            }

            var settings = AnimationUtility.GetAnimationClipSettings(counter);
            settings.loopTime = false;
            settings.startTime = 0f;
            settings.stopTime = total;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(OutPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(clip, existing);
                existing.name = "W_Charge19";
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(clip);
            }
            else AssetDatabase.CreateAsset(clip, OutPath);
            AssetDatabase.SaveAssets();
            return total;
        }
    }
}

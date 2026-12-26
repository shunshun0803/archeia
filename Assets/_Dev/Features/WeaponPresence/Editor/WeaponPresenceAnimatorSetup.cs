using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace TinkerTinker.WeaponPresence.EditorTools
{
    /// <summary>
    /// Animator（PlayerLocomotion.controller）の Locomotion に「武器なしの移動」を足す、再実行できるツール
    /// （メニュー：Tinker/Animation/Add Unarmed Locomotion）。
    ///
    /// 設計の意図：
    /// - ステート名 Locomotion はそのまま、中身を「Armed（0＝武器なし、1＝武器あり）で混ぜる BlendTree」に包む。
    ///   コード側の状態の判定（"Locomotion" のハッシュ）や遷移は一切変わらない。
    /// - Armed の既定値は 1＝武器あり。武器の出し入れの部品が無いシーン（今の主人公・本編の章）は誰も Armed を書かないので、
    ///   今まで通り武器ありの移動だけが流れる。
    /// - 武器なし側は Shinabro の Stander（Idle・Walk_F・Jog・Run。2026-12-08 ユーザーが見比べて決定）。
    ///   しきい値は武器ありと同じ（WarriorMovesetApplier の定数）。再生速度は「しきい値 ÷ クリップの素の速さ」で足を合わせるが、
    ///   MaxUnarmedTimeScale で頭打ちにする（Run を 11.2 m/s に合わせると 2.5 倍になり慌ただしい）。
    /// - 武器ありの BlendTree は WarriorMovesetApplier が中身を差し替えるので、そちらは ArmedTree() で包みの内側を探す。
    /// </summary>
    public static class WeaponPresenceAnimatorSetup
    {
        const string ControllerPath = "Assets/_Dev/Animation/PlayerLocomotion.controller";
        const string StanderFolder = "Assets/Shinabro/Platform_Animation/Animation/00_Base/";
        public const string ArmedParam = "Armed";

        /// <summary>【武器なしの再生速度の上限】倍。歩き 1.47 倍はそのまま、小走り・走りは 1.5 倍で止める（足は少し滑る）。</summary>
        public const float MaxUnarmedTimeScale = 1.5f;

        /// <summary>
        /// 【武器なしの小走り・走りの再生速度の上限】倍。
        /// 2026-12-09 ユーザー「走るモーションは足がバタバタしてる感が強い」→ Stander の走りは歩幅が短く（素の速さ 4.46m/s、
        /// 武器ありの W_Sprint は 11.19m/s）、1.5 倍で回すと 1 秒に 4.5 歩＝足だけ速く回って見えた。
        /// 1.2 倍で小走り 3.0 歩/秒・走り 3.6 歩/秒（武器ありの W_Run 3.2 歩/秒と同じくらい）。代わりに足は少し滑る。
        /// </summary>
        public const float MaxUnarmedRunTimeScale = 1.2f;

        /// <summary>【武器なしの目覚めの再生速度】倍。Stander@LyingFront_WakeUp（0.67 秒）を約 1.1 秒にする。</summary>
        public const float UnarmedWakeUpTimeScale = 0.6f;

        /// <summary>
        /// 【武器なしの上下の揺れ】小走り・走りの体（腰）の上下の動きを何倍にするか。
        /// 2026-12-09 ユーザー「走っている時に跳ねる感じがする」→ 実測：Stander の小走りは腰が 16.1cm・走りは 10.0cm 上下
        /// （武器ありの W_Run 7.9cm・W_Sprint 2.9cm の 2〜3 倍）で、1.5 倍速なので 1 秒に 4 回前後跳ねて見えた。
        /// 0.5 倍で小走り 8cm・走り 5cm＝武器ありと同じくらいにする。脚の曲げ伸ばし（筋肉の曲線）はそのまま。
        /// </summary>
        public const float UnarmedBobScale = 0.5f;

        /// <summary>揺れを抑えた複製のクリップの置き場所（Shinabro の素材そのものの複製なので .anim は git に入れない。このメニューで作り直す）。</summary>
        const string UnarmedFolder = "Assets/_Dev/Animation/Player/Unarmed";

        [MenuItem("Tinker/Animation/Add Unarmed Locomotion")]
        public static void Apply()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) { Debug.LogError("[WeaponPresence] Animator がありません: " + ControllerPath); return; }

            // 1) パラメータ Armed（既定 1＝武器あり）。
            if (!controller.parameters.Any(p => p.name == ArmedParam))
                controller.AddParameter(new AnimatorControllerParameter { name = ArmedParam, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

            var sm = controller.layers[0].stateMachine;
            var loco = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Locomotion");
            if (loco == null || !(loco.motion is BlendTree current)) { Debug.LogError("[WeaponPresence] Locomotion の BlendTree がありません"); return; }

            // 2) まだ包んでいなければ、今の BlendTree（武器あり）を Armed の BlendTree で包む。
            BlendTree wrapper, armed, unarmed;
            if (current.blendParameter == ArmedParam && current.children.Length == 2)
            {
                wrapper = current;
                unarmed = (BlendTree)wrapper.children[0].motion;
                armed = (BlendTree)wrapper.children[1].motion;
            }
            else
            {
                armed = current;
                unarmed = new BlendTree { name = "Locomotion_Unarmed", blendType = BlendTreeType.Simple1D, blendParameter = armed.blendParameter, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
                wrapper = new BlendTree { name = "Locomotion_ArmedBlend", blendType = BlendTreeType.Simple1D, blendParameter = ArmedParam, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(unarmed, controller);
                AssetDatabase.AddObjectToAsset(wrapper, controller);
                wrapper.AddChild(unarmed, 0f);
                wrapper.AddChild(armed, 1f);
                loco.motion = wrapper;
            }

            // 3) 武器なし側の中身（何度実行しても同じ結果）。しきい値は武器ありの BlendTree から読む（数値の二重管理を避ける）。
            var armedChildren = armed.children;
            float[] thresholds = armedChildren.Length >= 4
                ? new[] { armedChildren[0].threshold, armedChildren[1].threshold, armedChildren[2].threshold, armedChildren[3].threshold }
                : new[] { 0f, 2.4f, 5.8f, 11.2f };
            string[] clips = { "Idle", "Walk_F", "Jog", "Run" };
            var children = new ChildMotion[clips.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                var source = LoadClip(StanderFolder + "Stander@" + clips[i] + ".FBX");
                if (source == null) { Debug.LogError("[WeaponPresence] クリップがありません: Stander@" + clips[i]); return; }
                float natural = source.averageSpeed.magnitude; // 足の運びの素の速さ (m/s)。待機は 0
                // 小走り・走りは上下の揺れを抑えた複製を使う（待機・歩きは揺れが小さい＝2.3cm なので元のまま）。
                var clip = clips[i] == "Jog" || clips[i] == "Run" ? CalmCopy(source, "Stander_" + clips[i] + "_Calm", UnarmedBobScale) : source;
                bool isRun = clips[i] == "Jog" || clips[i] == "Run";
                float cap = isRun ? MaxUnarmedRunTimeScale : MaxUnarmedTimeScale;
                float scale = natural > 0.01f ? Mathf.Min(thresholds[i] / natural, cap) : 1f;
                children[i] = new ChildMotion { motion = clip, threshold = thresholds[i], timeScale = scale, directBlendParameter = ArmedParam };
            }
            unarmed.children = children;

            // 4) 止まる（ブレーキ）の武器なし版：Stander@RunEnd（走りから止まる 0.43 秒。武器ありの W_Brake 0.42 秒とほぼ同じ長さ
            //    なので、ステートの再生速度と抜ける時刻 exit time はそのまま使える）。
            //    走り出し・その場の旋回・切り返しは、Stander の旋回クリップが「体の向きの回転」をモーションの中に持っていて
            //    （RunTurn は 0.57 秒で約 180°回る）、コードが向きを即座に変える今の作りだと二重に回る。なので武器なしの時は
            //    そのステートを出さない（PlayerView.PlayLocomotionAction が Armed を見て飛ばす）＝Stander の移動のまま回る。
            var runEnd = LoadClip(StanderFolder + "Stander@RunEnd.FBX");
            WrapWithUnarmed(controller, sm, "BrakeRun", runEnd);
            WrapWithUnarmed(controller, sm, "BrakeSprint", runEnd);

            // 5) 目覚め（オープニングで倒れた所から起き上がる）の武器なし版：Stander@LyingFront_WakeUp。
            //    2026-12-09 ユーザー「オープニングで起き上がった時に前の Idle になっている」→ 今の WakeUp（Frank の Getup）は
            //    最後が Frank の剣士の直立で終わり、そこから素手の待機（Stander）へ移っていた。
            //    LyingFront は Frank と同じうつ伏せから起き上がり、最後は Stander の待機の構えで終わる＝つなぎ目が自然。
            //    素の長さ 0.67 秒は目覚めの演出には速いので、【UnarmedWakeUpTimeScale】0.6 倍（約 1.1 秒＝Frank の 1.13 秒と同じくらい）。
            //    元のクリップは前へ約 0.8m 進むので、その場で起き上がる複製（体の位置と向きをポーズに焼き込む）を使う。
            var wake = LoadClip("Assets/Shinabro/Platform_Animation/Animation/98_Damage/Stander@LyingFront_WakeUp.FBX");
            if (wake != null) WrapWithUnarmed(controller, sm, "WakeUp", InPlaceCopy(wake, "Stander_LyingFront_WakeUp_InPlace"), UnarmedWakeUpTimeScale);

            EditorUtility.SetDirty(controller);
            EditorUtility.SetDirty(unarmed);
            EditorUtility.SetDirty(wrapper);
            AssetDatabase.SaveAssets();
            Debug.Log("[WeaponPresence] Locomotion に武器なしの移動を足しました（Armed 既定 1）: "
                      + string.Join(", ", children.Select(c => c.motion.name + "@" + c.threshold + "×" + c.timeScale.ToString("F2"))));
        }

        /// <summary>
        /// 1 つのクリップのステートを「Armed で混ぜる BlendTree（0＝武器なしのクリップ、1＝今のクリップ）」に包む。何度実行しても同じ。
        /// 注意：WarriorMovesetApplier・PlayerAirAnimatorSetup を実行し直すとステートのクリップが直接入り直して包みが外れるので、
        /// その後にこのメニューも実行し直す（外れても武器ありのクリップに戻るだけで壊れはしない）。
        /// </summary>
        static void WrapWithUnarmed(AnimatorController controller, AnimatorStateMachine sm, string stateName, AnimationClip unarmedClip, float unarmedTimeScale = 1f)
        {
            var state = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == stateName);
            if (state == null || unarmedClip == null) { Debug.LogWarning("[WeaponPresence] 包めません: " + stateName); return; }
            Motion armedMotion;
            BlendTree wrap;
            if (state.motion is BlendTree bt && bt.blendParameter == ArmedParam && bt.children.Length == 2)
            {
                wrap = bt;
                armedMotion = bt.children[1].motion;
            }
            else
            {
                armedMotion = state.motion;
                wrap = new BlendTree { name = stateName + "_ArmedBlend", blendType = BlendTreeType.Simple1D, blendParameter = ArmedParam, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(wrap, controller);
                state.motion = wrap;
            }
            wrap.children = new[]
            {
                new ChildMotion { motion = unarmedClip, threshold = 0f, timeScale = unarmedTimeScale, directBlendParameter = ArmedParam },
                new ChildMotion { motion = armedMotion, threshold = 1f, timeScale = 1f, directBlendParameter = ArmedParam },
            };
            EditorUtility.SetDirty(wrap);
        }

        /// <summary>
        /// Locomotion の「武器ありの移動」の BlendTree（包んでいればその内側）。WarriorMovesetApplier が中身を差し替える時に使う。
        /// </summary>
        public static BlendTree ArmedTree(AnimatorState locomotion)
        {
            if (!(locomotion.motion is BlendTree bt)) return null;
            if (bt.blendParameter == ArmedParam && bt.children.Length == 2) return bt.children[1].motion as BlendTree;
            return bt;
        }

        /// <summary>
        /// Humanoid のクリップを .anim へ複製し、体の高さの曲線（RootT.y＝重心の上下）だけを平均の周りで bobScale 倍に縮める。
        /// 何度実行しても元のクリップから作り直す（縮めた物をさらに縮めない）。
        /// </summary>
        /// <summary>
        /// Humanoid のクリップを .anim へ複製し、体の位置（XZ）と向きをポーズに焼き込む＝その場で動く（ルートモーションを出さない）。
        /// 高さ（Y）もポーズのまま（起き上がりで体が持ち上がるのはルートではなく姿勢で表す）。
        /// </summary>
        static AnimationClip InPlaceCopy(AnimationClip source, string name)
        {
            if (!AssetDatabase.IsValidFolder(UnarmedFolder)) AssetDatabase.CreateFolder("Assets/_Dev/Animation/Player", "Unarmed");
            var copy = Object.Instantiate(source);
            copy.name = name;
            var settings = AnimationUtility.GetAnimationClipSettings(source);
            settings.loopTime = false;
            settings.loopBlendOrientation = true;   // 向きを焼き込む
            settings.keepOriginalOrientation = true;
            settings.loopBlendPositionXZ = true;    // 前後左右の移動を焼き込む
            settings.keepOriginalPositionXZ = true;
            settings.loopBlendPositionY = true;     // 高さを焼き込む
            settings.keepOriginalPositionY = true;
            AnimationUtility.SetAnimationClipSettings(copy, settings);
            return SaveCopy(copy, name);
        }

        static AnimationClip SaveCopy(AnimationClip copy, string name)
        {
            string path = UnarmedFolder + "/" + name + ".anim";
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing == null) { AssetDatabase.CreateAsset(copy, path); return copy; }
            EditorUtility.CopySerialized(copy, existing);
            existing.name = name;
            Object.DestroyImmediate(copy);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        static AnimationClip CalmCopy(AnimationClip source, string name, float bobScale)
        {
            if (!AssetDatabase.IsValidFolder(UnarmedFolder)) AssetDatabase.CreateFolder("Assets/_Dev/Animation/Player", "Unarmed");
            var copy = Object.Instantiate(source);
            copy.name = name;
            foreach (var binding in AnimationUtility.GetCurveBindings(copy))
            {
                if (binding.propertyName != "RootT.y") continue;
                var curve = AnimationUtility.GetEditorCurve(copy, binding);
                // 平均は等間隔に 60 点取って求める（キーの間隔が不揃いでも偏らない）。
                float mean = 0f;
                const int Samples = 60;
                for (int k = 0; k < Samples; k++) mean += curve.Evaluate(copy.length * k / Samples);
                mean /= Samples;
                var keys = curve.keys;
                for (int k = 0; k < keys.Length; k++)
                {
                    keys[k].value = mean + (keys[k].value - mean) * bobScale;
                    keys[k].inTangent *= bobScale;  // 傾きも同じ倍率（曲線の形を保ったまま振幅だけ縮める）
                    keys[k].outTangent *= bobScale;
                }
                curve.keys = keys;
                AnimationUtility.SetEditorCurve(copy, binding, curve);
            }
            AnimationUtility.SetAnimationClipSettings(copy, AnimationUtility.GetAnimationClipSettings(source));

            string path = UnarmedFolder + "/" + name + ".anim";
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(copy, path);
                return copy;
            }
            // 既にあれば中身だけ入れ替える（GUID を保つ＝Animator の参照が切れない）。
            EditorUtility.CopySerialized(copy, existing);
            existing.name = name;
            Object.DestroyImmediate(copy);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        static AnimationClip LoadClip(string path)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                if (o is AnimationClip c && !c.name.StartsWith("__preview")) return c;
            return null;
        }
    }
}

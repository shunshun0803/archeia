using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace TinkerTinker.PlayerController.EditorTools
{
    /// <summary>
    /// 主人公の Animator（PlayerLocomotion.controller）にジャンプ・空中攻撃・目覚め・致命の一撃のステートを足すエディタツール。
    /// メニュー <c>Tinker/Animation/Setup Air States</c>。何度実行しても同じ結果になる（無ければ足し、あればクリップと設定を合わせる）。
    /// 先に <c>Tinker/Animation/Extract Frank Clips</c> で Frank のクリップ（JumpStart/JumpAir/JumpLand/AirAttack1〜3）を取り出しておく。
    ///
    /// 【遷移】パリィ・派生攻撃と同じく、基本はコード（PlayerView.PlayAir）が CrossFadeInFixedTime で直接切り替える
    /// （AnyState のトリガーは遷移中に残って遅れて発動することがあったため）。自動で次へ進むものだけ終了時間の遷移を張る：
    ///   JumpStart → JumpAir（踏み切りの後は空中のループ）
    ///   JumpLand / PlungeLand → Locomotion（着地のモーションの後は地上へ）
    /// 空中攻撃の再生倍率は Float パラメータ AirAttackSpeed（PlayerAirSettings.AttackSpeed）。
    /// </summary>
    public static class PlayerAirAnimatorSetup
    {
        const string ControllerPath = "Assets/_Dev/Animation/PlayerLocomotion.controller";
        const string ClipFolder = FrankClipExtractor.OutFolder;

        [MenuItem("Tinker/Animation/Setup Air States")]
        public static void Setup()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) { Debug.LogWarning("[PlayerAirAnimatorSetup] PlayerLocomotion.controller が見つかりません。"); return; }

            EnsureParameter(controller, "AirAttackSpeed", AnimatorControllerParameterType.Float, 1f);
            var sm = controller.layers[0].stateMachine;
            var locomotion = Find(sm, "Locomotion");

            var jumpStart = Ensure(sm, "JumpStart", "JumpStart", new Vector3(900, 0, 0), 1f, null);
            var jumpAir = Ensure(sm, "JumpAir", "JumpAir", new Vector3(1100, 0, 0), 1f, null);
            var jumpLand = Ensure(sm, "JumpLand", "JumpLand", new Vector3(1300, 0, 0), 1f, null);
            Ensure(sm, "AirAttack1", "AirAttack1", new Vector3(900, 80, 0), 1f, "AirAttackSpeed");
            Ensure(sm, "AirAttack2", "AirAttack2", new Vector3(1100, 80, 0), 1f, "AirAttackSpeed");
            Ensure(sm, "AirAttack3", "AirAttack3", new Vector3(1300, 80, 0), 1f, "AirAttackSpeed");
            // 急降下：空中攻撃 2 段目（大きな斬り下ろし）を少し速めに。着地：着地のクリップをゆっくり＝重い着地の硬直。
            Ensure(sm, "Plunge", "AirAttack2", new Vector3(900, 160, 0), 1.3f, null);
            var plungeLand = Ensure(sm, "PlungeLand", "JumpLand", new Vector3(1100, 160, 0), 0.6f, null);

            // 目覚め（章の始まりの演出）：倒れた姿勢から起き上がる。再生倍率は WakeUpSpeed（0 で倒れたまま止める＝暗転明けを待つ）。
            EnsureParameter(controller, "WakeUpSpeed", AnimatorControllerParameterType.Float, 1f);
            var wakeUp = Ensure(sm, "WakeUp", "WakeUp", new Vector3(900, 240, 0), 0.45f, "WakeUpSpeed"); // 2026-11-15 試遊：新しいクリップは 1.13 秒。旧（1.42 秒×0.55≒2.6 秒）と同じ間になるよう 0.45（≒2.5 秒）
            var wakeClip = PrepareWakeUpClip();
            if (wakeClip != null) wakeUp.motion = wakeClip;

            // 致命の一撃（ダウンしたボスへのとどめ）。始まりは PlayerView.PlayScripted が直接切り替え、終わりは終了時間で Locomotion へ。
            // 再生倍率は DeathblowSpeed（ボス・機騎士は 1、倒れた雑魚へのとどめは速く）。
            EnsureParameter(controller, "DeathblowSpeed", AnimatorControllerParameterType.Float, 1f);
            var deathblow = Ensure(sm, "Deathblow", "Deathblow", new Vector3(1100, 240, 0), 1f, "DeathblowSpeed");

            // とどめの組み（体幹を崩した隊長・兵長・重装兵）：Frank の Critical_Warrior の斬る側を 2 倍速（5.8 秒→2.9 秒）。
            // 雑魚の斬られる側（R_Critical_Warrior_Hit）も同じ 2 倍速＝進捗がそろう。
            var execution = Ensure(sm, "Execution", "Execution", new Vector3(1300, 240, 0), 2f, null);
            var execClip = PrepareBakedClip(ExecutionSource, ExecutionCopy, "Execution", bakeXZ: false);
            if (execClip != null) execution.motion = execClip;

            // 足運び：止まる時の滑り（走り・ダッシュ）と切り返しの 180° ターン。始まりは PlayerView.PlayLocomotionAction、終わりは Locomotion へ。
            var brakeRun = Ensure(sm, "BrakeRun", "BrakeRun", new Vector3(900, 320, 0), 1.1f, null);
            var brakeSprint = Ensure(sm, "BrakeSprint", "BrakeSprint", new Vector3(1100, 320, 0), 1f, null);
            var pivotL = Ensure(sm, "PivotL", "PivotL", new Vector3(1300, 320, 0), 1.6f, null);
            var pivotR = Ensure(sm, "PivotR", "PivotR", new Vector3(1500, 320, 0), 1.6f, null);

            // 重い着地（段差・高い所から）：いつもの着地のクリップを LandSpeed で 沈む→溜める→ゆっくり立ち上がる（PlayerView が毎フレーム書く）。
            EnsureParameter(controller, "LandSpeed", AnimatorControllerParameterType.Float, 1f);
            var landHeavy = Ensure(sm, "LandHeavy", "JumpLand", new Vector3(1500, 0, 0), 1f, "LandSpeed");

            // 被弾の向きごとの反応（PlayerHitReactions の名前と同じ）。始まりは PlayerView.SetHitReaction が直接切り替え、
            // 終わりは Model が HitDir を 0 にした瞬間（HitDir==0 の遷移）。ダウンは 1.3 倍速（2.0 秒は長すぎる）。
            // ロックオン中の転がり 8 方向。再生倍率は回避と同じ EvadeSpeed。始まりは PlayerView.SetEvadeDir が直接、終わりは EvadeDir==0。
            var rollStates = new System.Collections.Generic.List<AnimatorState>();
            string[] rollNames = { "Roll_F", "Roll_FR", "Roll_R", "Roll_BR", "Roll_B", "Roll_BL", "Roll_L", "Roll_FL" };
            for (int i = 0; i < rollNames.Length; i++)
                rollStates.Add(Ensure(sm, rollNames[i], rollNames[i], new Vector3(2100, -80 + i * 50, 0), 1f, "EvadeSpeed"));

            var hitStates = new System.Collections.Generic.List<AnimatorState>();
            for (int id = 1; id < TinkerTinker.PlayerController.PlayerHitReactions.Count; id++)
            {
                string name = TinkerTinker.PlayerController.PlayerHitReactions.StateName(id);
                if (name == null) continue;
                float speed = id == TinkerTinker.PlayerController.PlayerHitReactions.Knockdown ? 1.3f : 1f;
                hitStates.Add(Ensure(sm, name, name, new Vector3(1700 + (id % 2) * 200, -80 + id * 50, 0), speed, null));
            }

            ExitTo(jumpStart, jumpAir, 0.9f, 0.05f);
            if (locomotion != null)
            {
                ExitTo(deathblow, locomotion, 0.92f, 0.25f);
                ExitTo(execution, locomotion, 0.95f, 0.25f);
                ExitTo(brakeRun, locomotion, 0.8f, 0.2f);
                ExitTo(brakeSprint, locomotion, 0.8f, 0.2f);
                ExitTo(pivotL, locomotion, 0.7f, 0.15f);
                ExitTo(pivotR, locomotion, 0.7f, 0.15f);
                ExitTo(jumpLand, locomotion, 0.75f, 0.15f);
                ExitTo(landHeavy, locomotion, 0.9f, 0.2f);
                foreach (var hs in hitStates) ExitOnParamZero(hs, locomotion, "HitDir");
                foreach (var rs in rollStates) ExitOnParamZero(rs, locomotion, "EvadeDir");
                ExitTo(plungeLand, locomotion, 0.9f, 0.15f);
                ExitTo(wakeUp, locomotion, 0.95f, 0.3f);
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log("[PlayerAirAnimatorSetup] ジャンプ・空中攻撃のステートを設定しました。");
        }

        static AnimatorState Find(AnimatorStateMachine sm, string name)
        {
            foreach (var cs in sm.states) if (cs.state.name == name) return cs.state;
            return null;
        }

        // 目覚めのクリップ：Frank Warrior パックの「戦士の起き上がり」（その場版、1.13 秒。2026-11-15 試遊で A5 を採用）。
        // 以前は被弾パックの Damage_Getup01_P（うつ伏せから手をついて起きる、1.42 秒）だった。
        const string WakeUpSource = "Assets/Frank_Slash_Pack/Assets/Animations/Frank_SlashPack_Warrior/FBX Animation/In_Place/Frank_RPG_Warrior_Getup.FBX";
        const string WakeUpAvatarModel = "Assets/Frank_Slash_Pack/Assets/Meshes/Frank_Sword2_Damage_Man_Skin.FBX";
        const string WakeUpCopy = "Assets/_Dev/Animation/Player/WakeUp.FBX";

        /// <summary>
        /// 目覚めのクリップを用意する：パックの FBX を複製して、上下の動きをポーズに焼き込む読み込み設定を付ける。
        ///
        /// 【なぜ FBX ごと複製するか】主人公はルートモーションを切っているので、起き上がる時に体の重心が上がる分
        /// （根元の上下の動き）が捨てられ、倒れている間は頭が半分地面に埋まり、起き上がる途中は足が 0.7m 地面に沈んだ（実測）。
        /// 上下の動きをポーズに焼き込めば（Bake Into Pose Y＋元の高さ基準）、体の高さはクリップのとおりになる。
        /// 焼き込みは FBX の読み込み時にしか効かない（複製した .anim では効かない＝平原の武将と同じ）ので、FBX を複製する。
        /// パック本体の読み込み設定は触らない方針。複製した FBX は素材なので git 対象外、.meta（読み込み設定と GUID）はコミット。
        /// </summary>
        static AnimationClip PrepareWakeUpClip() => PrepareBakedClip(WakeUpSource, WakeUpCopy, "WakeUp", bakeXZ: true);

        // とどめの組みの斬る側（Frank のクリティカル技のセット）。上下と回転はポーズに焼き込み、前への踏み込み（約 2m）はルートモーションで
        // 実際に体を進める（ポーズに焼き込むと、終わった瞬間に元の位置へ 1.7m 戻って見えた）。
        const string ExecutionSource = "Assets/Frank_Slash_Pack/Assets/Animations/Frank_SlashPack_Critical_Skills/Damages_Critical_Set/Skill/Frank_Damage@Damage_Critical_Warrior.FBX";
        const string ExecutionCopy = "Assets/_Dev/Animation/Player/Execution.FBX";

        /// <summary>パックの FBX を複製して、上下・回転（bakeXZ なら前後左右も）をポーズに焼き込む。目覚め・とどめの組みで使う。</summary>
        static AnimationClip PrepareBakedClip(string source, string copy, string clipName, bool bakeXZ)
        {
            if (AssetDatabase.LoadMainAssetAtPath(source) == null) { Debug.LogWarning("[PlayerAirAnimatorSetup] Frank のパックが見つかりません: " + source); return null; }
            if (!AssetDatabase.IsValidFolder("Assets/_Dev/Animation/Player")) AssetDatabase.CreateFolder("Assets/_Dev/Animation", "Player");
            string projectRoot = System.IO.Path.GetDirectoryName(Application.dataPath);
            string dstFull = System.IO.Path.Combine(projectRoot, copy);
            // 複製が無い、または元のクリップが差し替わった（ファイルの大きさが違う）時は複製し直す。
            // 上書きなので .meta（GUID）は保たれる。差し替えた時は前のクリップの区間設定が合わないので、読み込み直しの既定から作る。
            string srcFull = System.IO.Path.Combine(projectRoot, source);
            bool replaced = false;
            if (!System.IO.File.Exists(dstFull) || new System.IO.FileInfo(dstFull).Length != new System.IO.FileInfo(srcFull).Length)
            {
                System.IO.File.Copy(srcFull, dstFull, true);
                AssetDatabase.ImportAsset(copy, ImportAssetOptions.ForceUpdate);
                replaced = true;
            }
            var mi = (ModelImporter)AssetImporter.GetAtPath(copy);
            if (mi == null) return null;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.animationType = ModelImporterAnimationType.Human;
            // 人型の骨の対応は、被弾パックのキャラのアバターを借りる（無ければこのモデルから作る）。
            Avatar avatar = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(WakeUpAvatarModel)) if (o is Avatar a) avatar = a;
            if (avatar != null) { mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther; mi.sourceAvatar = avatar; }
            else mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            var clips = !replaced && mi.clipAnimations.Length > 0 ? mi.clipAnimations : mi.defaultClipAnimations;
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i].name = clipName;
                clips[i].loopTime = false;
                clips[i].lockRootRotation = true;      // 向きはポーズに（体が回って滑らないように）
                clips[i].keepOriginalOrientation = true;
                clips[i].lockRootHeightY = true;       // 上下の動きをポーズに（＝体の高さはクリップのとおり）
                clips[i].keepOriginalPositionY = true; // 高さの基準は元の根元（重心基準だと倒れた姿勢で体が沈む）
                clips[i].lockRootPositionXZ = bakeXZ;  // 目覚め：その場で起き上がる／とどめの組み：踏み込みはルートモーションで
                clips[i].keepOriginalPositionXZ = true;
            }
            mi.clipAnimations = clips;
            mi.SaveAndReimport();
            foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(copy))
                if (o is AnimationClip c && !c.name.StartsWith("__preview")) return c;
            return null;
        }

        static AnimatorState Ensure(AnimatorStateMachine sm, string name, string clipName, Vector3 pos, float speed, string speedParam)
        {
            var state = Find(sm, name) ?? sm.AddState(name, pos);
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{ClipFolder}/{clipName}.anim");
            if (clip == null && name != "WakeUp" && name != "Execution") Debug.LogWarning($"[PlayerAirAnimatorSetup] クリップが見つかりません: {clipName}（Extract Frank Clips を先に実行）");
            state.motion = clip;
            state.speed = speed;
            state.speedParameterActive = !string.IsNullOrEmpty(speedParam);
            state.speedParameter = speedParam ?? "";
            state.writeDefaultValues = true;
            return state;
        }

        /// <summary>from の終わり（exitTime）で to へ進む遷移を 1 本だけにそろえる。</summary>
        static void ExitTo(AnimatorState from, AnimatorState to, float exitTime, float duration)
        {
            foreach (var t in from.transitions) from.RemoveTransition(t);
            var tr = from.AddTransition(to);
            tr.hasExitTime = true;
            tr.exitTime = exitTime;
            tr.hasFixedDuration = true;
            tr.duration = duration;
        }

        /// <summary>被弾の反応・転がりから Locomotion へ：その番号（HitDir / EvadeDir）が 0 になったら（操作が戻ったら）すぐ。念のため最後まで再生したら戻る遷移も。</summary>
        static void ExitOnParamZero(AnimatorState from, AnimatorState to, string param)
        {
            foreach (var t in from.transitions) from.RemoveTransition(t);
            var end = from.AddTransition(to);
            end.hasExitTime = false;
            end.hasFixedDuration = true;
            end.duration = 0.15f;
            end.AddCondition(AnimatorConditionMode.Equals, 0, param);
            var tail = from.AddTransition(to);
            tail.hasExitTime = true;
            tail.exitTime = 0.98f;
            tail.hasFixedDuration = true;
            tail.duration = 0.15f;
        }

        static void EnsureParameter(AnimatorController c, string name, AnimatorControllerParameterType type, float defaultFloat)
        {
            foreach (var p in c.parameters) if (p.name == name) return;
            c.AddParameter(new AnimatorControllerParameter { name = name, type = type, defaultFloat = defaultFloat });
        }
    }
}

using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace TinkerTinker.PlayerController.EditorTools
{
    /// <summary>
    /// 主人公のモーションを ARPG Warrior（片手剣と盾）へ統一する第 1 段（移動・通常コンボ・強攻撃・回避）を
    /// Animator（PlayerLocomotion.controller）へ当てる再実行可能なツール。メニュー <c>Tinker/Animation/Apply Warrior Moveset</c>。
    ///
    /// 【やること】①ARPGPack のクリップを <c>Assets/_Dev/Animation/Player/Warrior/*.anim</c> へ複製（ループ設定を付ける。
    /// パックの読み込み設定は触らない方針＝DashAttackClipExtractor と同じ流儀）②ステートのクリップを差し替え、
    /// 足運びの新しいステート（StartL/StartR/TurnL90/TurnR90）を足す。
    /// 【git】.anim は素材そのもの＝対象外、.meta だけコミット（GUID が保たれ Animator の参照が戻る）。
    /// 【動かないもの】スキル・派生攻撃・無双乱舞・ラストライツ・組み・ガード・空中は Frank のまま（ARPG に対応する動きが無い）。
    /// ダッシュ攻撃（Attack5）は既に ARPG の B2（Attack_Sprint）なので触らない。
    /// </summary>
    public static class WarriorMovesetApplier
    {
        public const string OutFolder = "Assets/_Dev/Animation/Player/Warrior";
        const string Pack = "Assets/ARPGPack/ARPGWarrior/";
        const string Anim = Pack + "Animations/Humanoid/ARPG_Warrior_";
        const string Add = Pack + "Additional_Animations/Humanoid/ARPG_Warrior_";
        const string Controller = "Assets/_Dev/Animation/PlayerLocomotion.controller";

        /// <summary>(出力名, 元の .anim, ループするか)。</summary>
        static readonly (string name, string path, bool loop)[] Clips =
        {
            ("W_Idle", Anim + "Idle1.anim", true),
            // 2026-11-16 試遊 4「歩きが見づらくて遅い」：Walk_Forward_IPC → Walk2_IPC。移動速度（実測 2.31 m/s）は同じだが、
            // 全筋肉カーブの振れ幅が 17.6 → 22.7（脚は 10.9 → 11.9）と大きく、腰の上下動が小さい＝のっそり見えない。
            ("W_Walk", Anim + "Walk2_IPC.anim", true),
            // W_Run / W_Sprint は 2026-11-16 試遊 5 で Frank の剣盾 Run02・Sword2 の Turbo2 へ差し替え（FbxClips 参照）。
            // 元の ARPG の Run_Forward_IPC / Sprint_IPC はもう使わない（歩幅が小さく「小走り」に見えた）。
            ("W_StartL", Anim + "Sprint_Start_L_IPC.anim", false),
            ("W_StartR", Anim + "Sprint_Start_R_IPC.anim", false),
            ("W_Brake", Anim + "Brake.anim", false),
            ("W_Brake2", Anim + "Brake2.anim", false),
            ("W_Turn90L", Anim + "Turn_90L.anim", false),
            ("W_Turn90R", Anim + "Turn_90R.anim", false),
            ("W_Pivot180", Anim + "Sprint_Turn180_IPC.anim", false),
            ("W_Combo1", Anim + "Attack_Combo1.anim", false),
            ("W_Combo2", Anim + "Attack_Combo2.anim", false),
            ("W_Combo3", Anim + "Attack_Combo3.anim", false),
            ("W_Combo4", Anim + "Attack_Combo4.anim", false),
            ("W_Heavy", Pack + "Animations/Humanoid/Warrior_Attack_Heavy1.anim", false),
            // 回避の ARPG クリップ（W_Evade*）は 2026-11-16 試遊 4 で廃止（元の SS_Quickshift へ戻した）。
            // --- 第 2 段（ガード・パリィ・被弾・空中）---
            ("W_GuardIdle", Anim + "Guard.anim", true),
            ("W_GuardRun", Anim + "Guard_Run_Forward_IPC.anim", true),
            ("W_GW_F", Anim + "Guard_Walk_Forward_IPC.anim", true),
            ("W_GW_FR", Anim + "Guard_Walk_Forward_Right_IPC.anim", true),
            ("W_GW_R", Anim + "Guard_Walk_Rightward_IPC.anim", true),
            ("W_GW_BR", Anim + "Guard_Walk_Backward_Right_IPC.anim", true),
            ("W_GW_B", Anim + "Guard_Walk_Backward_IPC.anim", true),
            ("W_GW_BL", Anim + "Guard_Walk_Backward_Left_IPC.anim", true),
            ("W_GW_L", Anim + "Guard_Walk_Leftward_IPC.anim", true),
            ("W_GW_FL", Anim + "Guard_Walk_Forward_Left_IPC.anim", true),
            ("W_GuardTurnL", Anim + "Guard_Turn90L.anim", false),
            ("W_GuardTurnR", Anim + "Guard_Turn90R.anim", false),
            ("W_Parry", Anim + "Parry.anim", false),
            ("W_GuardHit", Anim + "Guard_Hit2.anim", false),
            ("W_Riposte", Anim + "Attack_Heavy2.anim", false),
            ("W_Hit1", Anim + "Hit1.anim", false), ("W_Hit2", Anim + "Hit2.anim", false), ("W_Hit4", Anim + "Hit4.anim", false),
            ("W_Hit5", Anim + "Hit5.anim", false), ("W_Hit7", Add + "Hit7.anim", false), ("W_Hit9", Add + "Hit9.anim", false),
            ("W_Hit10", Add + "Hit10.anim", false), ("W_Hit11", Add + "Hit11.anim", false), ("W_Hit12", Add + "Hit12.anim", false),
            ("W_Hit13", Add + "Hit13.anim", false),
            ("W_Death", Anim + "Death.anim", false),
            // 狂戦士の特殊攻撃ブラッドラッシュ（Charge12 の枠）＝ARPG Samurai の Attack_Heavy2（1.13 秒：踏み込んで約 1.5 回転、手の最速 35m/s が 0.36〜0.40）。
            ("W_Charge12", "Assets/ARPGPack/ARPGSamurai/Animations/Humanoid/ARPG_Samurai_Attack_Heavy2.anim", false),
            ("W_JumpStart", Add + "Jump.anim", false),
            ("W_Airborne", Anim + "Airborne.anim", true),
            ("W_Landing", Anim + "Landing.anim", false),
            ("W_Landing2", Anim + "Landing2.anim", false),
            // 空中攻撃 3 段・急降下・急降下の着地は 2026-11-16 試遊 4 で Frank（Air_Attack01〜03）へ戻した。
        };

        const string FrankWarriorRm = "Assets/Frank_Slash_Pack/Assets/Animations/Frank_SlashPack_Warrior/FBX Animation/Root_Motion/";
        const string KatanaRm = "Assets/Frank_Slash_Pack/Assets/Animations/Frank_SlashPack_Katana/FBX_Animation/Root_Motion/";
        const string FrankCombo = "Assets/Frank_Slash_Pack/Assets/Animations/Frank_SlashPack_Sword2/FBX_Animation_Pack/Frank_Sword2_11_Combo_Full_Set.FBX";
        const string FrankAttackPack = "Assets/Frank_Slash_Pack/Assets/Animations/Frank_SlashPack_Sword2/FBX_Animation_Pack/Frank_Sword2_09_Attack.FBX";
        const string FrankSkillPack = "Assets/Frank_Slash_Pack/Assets/Animations/Frank_SlashPack_Sword2/FBX_Animation_Pack/Frank_Sword2_13_Skill.FBX";
        const string FrankMoving = "Assets/Frank_Slash_Pack/Assets/Animations/Frank_SlashPack_Sword2/FBX_Animation_Pack/Frank_Sword2_22_Moving_RootMotion.FBX";

        /// <summary>
        /// Frank の FBX から取り出すクリップ（出力名, FBX, FBX 内のクリップ名（null なら最初の本物）, ループするか）。
        /// 走り＝剣盾の Run02（歩幅 1.83m・前傾 52°）、スプリント＝Sword2 の equip_Run_Turbo2（11.2m/s・歩幅 2.62m・前傾 68°）、
        /// 派生攻撃 C3〜C5＝剣盾の Attack04 / Skill02 / Skill03（Sword2 系のスキルと動きが被らないように）。
        /// パックの読み込み設定は触らず、複製した .anim にこちらでループ等を付ける（ExtractClips の流儀）。
        /// </summary>
        static readonly (string name, string fbx, string clip, bool loop)[] FbxClips =
        {
            ("W_Run", FrankWarriorRm + "Frank_RPG_Warrior_Run02_Velocity.FBX", null, true),
            ("W_Sprint", FrankMoving, "Frank_Sword2@equip_Run_Turbo2_RootMotion", true),
            // 天空の強化特殊攻撃スカイフォール（Charge1 の枠）＝Sword2 の Combo08_All（2.33 秒：打ち上げ → 空中の連撃 → 叩き落とし）。
            ("W_Charge1", FrankCombo, "Frank_Sword2@Combo08_All", false),
            ("W_Charge3", FrankWarriorRm + "Frank_RPG_Warrior_Attack04.FBX", null, false),
            ("W_Charge4", FrankWarriorRm + "Frank_RPG_Warrior_Skill02.FBX", null, false),
            ("W_Charge5", FrankWarriorRm + "Frank_RPG_Warrior_Skill03.FBX", null, false),
            // 残光の強化特殊攻撃ミラージュ（Charge7 の枠）＝刀の S3_Skill01（2.08 秒：居合の構え → 踏み込みの一閃 → 薙ぎ）。
            ("W_Charge7", KatanaRm + "Frank_RPG_Katana_S3_Skill01.FBX", null, false),
            // 灯の精の特殊攻撃ウィスプショット（Charge10）＝Sword2 の Attack09（1.42 秒：剣を頭上へ掲げ → 0.47 に振り下ろす）。
            ("W_Charge10", FrankAttackPack, "Frank_Sword2@Attack09", false),
            // 灯の精の強化特殊攻撃ウィスプレギオン（Charge11）＝剣盾の Combo06_All（2.95 秒：剣先の山 0.16/0.39/0.67 の 3 連）。
            ("W_Charge11", FrankWarriorRm + "Frank_RPG_Warrior_Combo06_All.FBX", null, false),
            // 狂戦士の強化特殊攻撃ラストフューリー（Charge13）＝Frank 刀の S1_Skill02（2.58 秒：離陸の回転 0.38 → 滞空 → 0.58 に着地の回転斬り）。
            ("W_Charge13", KatanaRm + "Frank_RPG_Katana_S1_Skill02.FBX", null, false),
            // 雷の特殊攻撃サンダースラスト（Charge14）＝Sword2 の Skill05（2.22 秒：0.4 まで構え → 0.475〜0.50 に手が z 0.2→2.9m へ一直線に突き出る＝最速 32m/s の踏み込みの突き → 0.675 に引く）。
            // 【Combo04_2 をやめた理由】最初は剣盾 Combo04_2 を選んだが、クリップの根元の向きが体と約 100° ずれていて、ルートモーションが横・後ろへ進んだ（Play 実測：前 -0.77m・横 1.55m）。Skill05 は前へ 1.06m・横 0。
            ("W_Charge14", FrankSkillPack, "Frank_Sword2@Skill05", false),
            // 雷の強化特殊攻撃サンダーサークル（Charge15）＝Sword2 Attack11（1.33 秒：0.22〜0.34 に剣を頭上へ掲げ、0.38〜0.41 に振り下ろす。ほぼその場）。
            ("W_Charge15", FrankAttackPack, "Frank_Sword2@Attack11", false),
            // 業火の通常特殊 紅蓮三連波（Charge16）＝剣盾の Attack04（正面へ踏み込んで大きく薙ぎ払う＝向きズレ無し）。
            ("W_Charge16", FrankWarriorRm + "Frank_RPG_Warrior_Attack04.FBX", null, false),
            // 業火の強化特殊 業火連爆（Charge17）＝剣盾の Skill03（跳び上がり→0.585 に地面叩きつけ）。
            ("W_Charge17", FrankWarriorRm + "Frank_RPG_Warrior_Skill03.FBX", null, false),
            // 金剛の通常特殊 金剛地割れ（Charge18）＝剣盾の ShieldAttack02（盾を大きく振りかぶって叩きつけ）。
            ("W_Charge18", FrankWarriorRm + "Frank_RPG_Warrior_ShieldAttack02.FBX", null, false),
            // 金剛の強化特殊 金剛領域（Charge19）＝剣盾の ShieldSkill02（盾を掲げて波動解放）。
            ("W_Charge19", FrankWarriorRm + "Frank_RPG_Warrior_ShieldSkill02.FBX", null, false),
        };

        /// <summary>
        /// ブレンドツリーの速さと再生倍率。クリップ本来の速さ（Idle 以外は 1 周の移動量÷長さ：歩き 2.35・走り 3.3・ダッシュ 4.15 m/s）に
        /// 実際の移動速度（歩き 1.6・走り 4・ダッシュ 6.5）を合わせるため、子ごとに timeScale＝速さ÷本来の速さを掛けて足滑りを抑える。
        /// </summary>
        // 本来の速さは 1 周の RootT.z の移動量÷長さの実測（Walk2 2.31・Run 3.43・Sprint 4.22）。
        // しきい値は PlayerMoveSettings の速さ：歩き 2.4（スティック約 5 割。以前は 1.6＝遅く足が遅回しだった）・走り 5.8・ダッシュ 11.2。
        public const float WalkThreshold = 2.4f, WalkNatural = 2.31f;
        // 走り＝Frank 剣盾 Run02（実測 5.0 m/s → 5.8 m/s で 1.16 倍）、ダッシュ＝Sword2 Turbo2（実測 11.2 m/s を等速で再生）。
        public const float RunThreshold = 5.8f, RunNatural = 5.0f;
        public const float SprintThreshold = 11.2f, SprintNatural = 11.2f;
        // ブレンドツリーの子の位相合わせ：歩き（ARPG）は左足が最も上がる位相が 0.72、Frank の走り 0.45・ダッシュ 0.47（足の高さ差の実測）。
        // 子ごとの cycleOffset で歩き基準にそろえ、歩き↔走り↔ダッシュのブレンド中に左右の足が逆位相で混ざらないようにする。
        public const float RunCycleOffset = 0.73f, SprintCycleOffset = 0.75f;
        /// <summary>派生攻撃 C3〜C5 の再生倍率（ステート自身の Speed。Animator の SkillSpeed が更に掛かる）。全体を速くしたい要望。</summary>
        public static readonly float[] ChargeStateSpeed = { 1.0f, 1.4f, 1.5f }; // C3, C4, C5
        /// <summary>スカイフォール（Charge1）のステート速度。</summary>
        public const float SkyFallStateSpeed = 1.0f;
        /// <summary>残光の特殊攻撃シャドウスラスト（Charge6、ダッシュ攻撃のクリップ）・ミラージュ（Charge7）のステート速度。Animator の SkillSpeed が更に掛かる。</summary>
        public const float ShadowThrustStateSpeed = 1.5f, MirageStateSpeed = 1.25f;
        /// <summary>灯の精：ウィスプショット（1.42 秒のクリップ。Animator の SkillSpeed 1.2 が更に掛かる）・ウィスプレギオン（2.95 秒の 3 連。長いので速めに）。</summary>
        public const float WispShotStateSpeed = 1.0f, WispLegionStateSpeed = 1.5f;
        /// <summary>狂戦士：ブラッドラッシュ（1.13 秒の素早い回転）・ラストフューリー（2.58 秒の跳躍。長いので速めに）。Animator の SkillSpeed が更に掛かる。</summary>
        public const float BloodRushStateSpeed = 1.0f, LastFuryStateSpeed = 1.4f;
        /// <summary>雷：サンダースラスト（2.22 秒の長い構えを 1.6 倍にして約 1.2 秒＝突きは約 0.56 秒後）・サンダーサークル（1.33 秒を 0.75 倍＝落雷の雨が降り終わる約 1.2 秒に合わせて遅くする）。</summary>
        public const float ThunderThrustStateSpeed = 1.6f, ThunderCircleStateSpeed = 0.75f;
        /// <summary>炎：ブレイズスラッシュ（1.55 秒をそのまま）・火柱（2.5 秒の長い構えを 1.4 倍にして約 1.8 秒）。Animator の SkillSpeed が更に掛かる。</summary>
        public const float FireSlashStateSpeed = 1.35f, FirePillarStateSpeed = 1.4f;
        /// <summary>鋼：シールドチャージ（2.92 秒の長い溜めを 1.6 倍にして約 1.5 秒＝突進は約 0.55 秒後）・不動の構え（構え 1.8 秒＋反撃。SkillSpeed 1.2 で構えが実時間 1.5 秒になるよう 1.0）。</summary>
        public const float ShieldChargeStateSpeed = 1.6f, SteadfastStateSpeed = 1.0f;

        const string QuickShiftFolder = "Assets/ThirdParty/CombatGirlsCharacterPack/CombatGirl_Shield/Animations/Special/";
        const string FrankFolder = "Assets/_Dev/Animation/Frank/";

        /// <summary>FBX の中の AnimationClip（プレビュー用の __preview__ は除く）。</summary>
        static AnimationClip LoadFbxClip(string fbxPath)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
                if (o is AnimationClip c && !c.name.StartsWith("__preview__")) return c;
            return null;
        }

        static AnimationClip LoadFrank(string name) => AssetDatabase.LoadAssetAtPath<AnimationClip>($"{FrankFolder}{name}.anim");

        static AnimationClip Load(string name) => AssetDatabase.LoadAssetAtPath<AnimationClip>($"{OutFolder}/{name}.anim");

        [MenuItem("Tinker/Animation/Apply Warrior Moveset")]
        public static void Apply()
        {
            ExtractClips();
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (c == null) { Debug.LogError("[WarriorMoveset] コントローラーが見つかりません"); return; }
            var sm = c.layers[0].stateMachine;
            var states = new Dictionary<string, AnimatorState>();
            foreach (var s in sm.states) states[s.state.name] = s.state;

            int swapped = 0;
            void Set(string state, string clip, float speed = -1f, bool mirror = false)
            {
                if (!states.TryGetValue(state, out var st)) { Debug.LogWarning($"[WarriorMoveset] ステート無し: {state}"); return; }
                var ac = Load(clip);
                if (ac == null) { Debug.LogWarning($"[WarriorMoveset] クリップ無し: {clip}"); return; }
                st.motion = ac;
                st.mirror = mirror;
                if (speed > 0f) st.speed = speed;
                swapped++;
            }

            // 通常コンボ（□）：CombatGirls の SS_Attack1〜4 → ARPG の Attack_Combo1〜4。
            Set("Attack1", "W_Combo1"); Set("Attack2", "W_Combo2"); Set("Attack3", "W_Combo3"); Set("Attack4", "W_Combo4");
            // 強攻撃（△）：単発（Frank の Combo08_1 → ARPG の Heavy1）。HAttack2〜4 は強攻撃コンボを廃止済みなので触らない。
            Set("HAttack1", "W_Heavy");
            // 回避：元の QuickShift（ブリンク）へ戻す（2026-11-16 試遊 4「もっさり・転がりで短い」）。ARPG の Evade はここでは当てない
            // ＝このメニューを何度実行しても ARPG の回避が戻らない。再生速度は Animator の EvadeSpeed パラメータ（ステートの速度は 1）。
            foreach (var (state, suffix) in new[] { ("Evade_F", "F"), ("Evade_B", "B"), ("Evade_L", "L"), ("Evade_R", "R") })
            {
                if (!states.TryGetValue(state, out var es)) { Debug.LogWarning($"[WarriorMoveset] ステート無し: {state}"); continue; }
                var qc = LoadFbxClip($"{QuickShiftFolder}SS_Quickshift_{suffix}.fbx");
                if (qc == null) { Debug.LogWarning($"[WarriorMoveset] SS_Quickshift_{suffix} が見つかりません"); continue; }
                es.motion = qc; es.mirror = false; es.speed = 1f;
                swapped++;
            }
            // 空中攻撃 3 段・急降下・急降下の着地：Frank Sword2（Air_Attack01〜03）へ戻す（2026-11-16 試遊 4「ジャンプ攻撃がまだ変」）。
            // 1〜3 段は Animator の AirAttackSpeed で再生倍率が掛かる（ステート速度 1）。急降下＝AirAttack2 の 1.3 倍、着地＝Frank の着地の 0.6 倍。
            void PutFrank(string state, string clip, float speed)
            {
                if (!states.TryGetValue(state, out var fs)) { Debug.LogWarning($"[WarriorMoveset] ステート無し: {state}"); return; }
                var fc = LoadFrank(clip);
                if (fc == null) { Debug.LogWarning($"[WarriorMoveset] Frank クリップ無し: {clip}（Tinker/Animation/Extract Frank Clips を先に）"); return; }
                fs.motion = fc; fs.mirror = false; fs.speed = speed;
                swapped++;
            }
            PutFrank("AirAttack1", "AirAttack1", 1f); PutFrank("AirAttack2", "AirAttack2", 1f); PutFrank("AirAttack3", "AirAttack3", 1f);
            PutFrank("Plunge", "AirAttack2", 1.3f); PutFrank("PlungeLand", "JumpLand", 0.6f);
            // 休む・飲むの遷移を速く（試遊 4「全体的に速く」）：休む 1.4 → 1.7、回復薬を飲む 1.0 → 1.25。操作を返す進捗は normalizedTime 同期なので他の調整は不要。
            foreach (var n in new[] { "RestStart", "RestIdle", "RestEnd" }) if (states.TryGetValue(n, out var rs)) rs.speed = 1.7f;
            if (states.TryGetValue("Drink", out var ds)) ds.speed = 4f; // 回復は約 0.3 秒の短い上半身ジェスチャ（2026-11-28）。2.67 秒のクリップの飲む所（進捗 0.45）まで 0.3 秒で届く速さ
            // 止まる・切り返し：Frank → ARPG。切り返しは 180° の 1 本を左右でミラーして使う。
            Set("BrakeRun", "W_Brake", 1.1f); Set("BrakeSprint", "W_Brake2", 1f);
            Set("PivotL", "W_Pivot180", 1.6f, mirror: true); Set("PivotR", "W_Pivot180", 1.6f);

            swapped += ApplyPhase2(states);

            // 派生攻撃 C3〜C5：Frank 剣盾のスキル（Charge3/4/5 ステート。名前はコードのハッシュと一致必須）。
            for (int i = 0; i < 3; i++)
            {
                string sn = "Charge" + (i + 3);
                if (!states.TryGetValue(sn, out var cs)) { Debug.LogWarning($"[WarriorMoveset] ステート無し: {sn}"); continue; }
                var cc = Load("W_Charge" + (i + 3));
                if (cc == null) { Debug.LogWarning($"[WarriorMoveset] クリップ無し: W_Charge{i + 3}"); continue; }
                cs.motion = cc; cs.mirror = false; cs.speed = ChargeStateSpeed[i];
                swapped++;
            }

            // 天空の強化特殊攻撃 スカイフォール（Charge1 の枠）。ステートが無ければ作る（名前はコードのハッシュと一致必須）。
            // 遷移は他の Charge と同じ：始まりは CrossFade で直接、終わりは SkillIndex==0 で Locomotion へ。何度実行しても 1 つだけ。
            {
                if (!states.TryGetValue("Charge1", out var c1))
                {
                    c1 = sm.AddState("Charge1", new Vector3(-40f, -380f, 0f));
                    states["Charge1"] = c1;
                    if (states.TryGetValue("Locomotion", out var locoState))
                    {
                        var t = c1.AddTransition(locoState);
                        t.hasExitTime = false; t.duration = 0.15f;
                        t.AddCondition(AnimatorConditionMode.Equals, 0f, "SkillIndex");
                    }
                }
                var sf = Load("W_Charge1");
                if (sf == null) Debug.LogWarning("[WarriorMoveset] クリップ無し: W_Charge1");
                else
                {
                    c1.motion = sf; c1.mirror = false; c1.speed = SkyFallStateSpeed;
                    c1.speedParameterActive = true; c1.speedParameter = "SkillSpeed";
                    swapped++;
                }
            }

            // 残光の特殊攻撃 シャドウスラスト（Charge6＝ダッシュ攻撃のクリップ Frank/DashAttack）と強化特殊攻撃 ミラージュ（Charge7）。
            // スカイフォールと同じ：ステートが無ければ作り（名前はコードのハッシュと一致必須）、終わりは SkillIndex==0 で Locomotion へ。
            swapped += EnsureChargeState(sm, states, "Charge6", LoadFrank("DashAttack"), ShadowThrustStateSpeed, new Vector3(-40f, -430f, 0f));
            swapped += EnsureChargeState(sm, states, "Charge7", Load("W_Charge7"), MirageStateSpeed, new Vector3(-40f, -480f, 0f));
            // 氷の特殊攻撃 フロストエッジ（Charge8）・フロストブルーム（Charge9）＝C3 スピンエッジ・C4 ワールウィンドのクリップを別の番号の枠で再利用（速さも同じ）。
            swapped += EnsureChargeState(sm, states, "Charge8", Load("W_Charge3"), ChargeStateSpeed[0], new Vector3(-40f, -530f, 0f));
            swapped += EnsureChargeState(sm, states, "Charge9", Load("W_Charge4"), ChargeStateSpeed[1], new Vector3(-40f, -580f, 0f));
            // 灯の精の特殊攻撃 ウィスプショット（Charge10＝Attack09）・ウィスプレギオン（Charge11＝Combo06_All）。
            swapped += EnsureChargeState(sm, states, "Charge10", Load("W_Charge10"), WispShotStateSpeed, new Vector3(-40f, -630f, 0f));
            swapped += EnsureChargeState(sm, states, "Charge11", Load("W_Charge11"), WispLegionStateSpeed, new Vector3(-40f, -680f, 0f));
            // 狂戦士の特殊攻撃 ブラッドラッシュ（Charge12＝Samurai Heavy2）・ラストフューリー（Charge13＝Katana S1_Skill02）。
            swapped += EnsureChargeState(sm, states, "Charge12", Load("W_Charge12"), BloodRushStateSpeed, new Vector3(-40f, -730f, 0f));
            swapped += EnsureChargeState(sm, states, "Charge13", Load("W_Charge13"), LastFuryStateSpeed, new Vector3(-40f, -780f, 0f));
            // 雷の特殊攻撃 サンダースラスト（Charge14＝Sword2 Skill05）・サンダーサークル（Charge15＝Sword2 Attack11）。
            swapped += EnsureChargeState(sm, states, "Charge14", Load("W_Charge14"), ThunderThrustStateSpeed, new Vector3(-40f, -830f, 0f));
            swapped += EnsureChargeState(sm, states, "Charge15", Load("W_Charge15"), ThunderCircleStateSpeed, new Vector3(-40f, -880f, 0f));
            // 炎の特殊攻撃 ブレイズスラッシュ（Charge16＝剣盾 Attack06）・火柱（Charge17＝剣盾 Skill05）。
            swapped += EnsureChargeState(sm, states, "Charge16", Load("W_Charge16"), FireSlashStateSpeed, new Vector3(-40f, -930f, 0f));
            swapped += EnsureChargeState(sm, states, "Charge17", Load("W_Charge17"), FirePillarStateSpeed, new Vector3(-40f, -980f, 0f));
            // 鋼の特殊攻撃 シールドチャージ（Charge18＝Frank 剣盾 ShieldSkill01）・不動の構え（Charge19＝構え＋ShieldAttack02 をつないだクリップ）。
            swapped += EnsureChargeState(sm, states, "Charge18", Load("W_Charge18"), ShieldChargeStateSpeed, new Vector3(-40f, -1030f, 0f));
            swapped += EnsureChargeState(sm, states, "Charge19", Load("W_Charge19"), SteadfastStateSpeed, new Vector3(-40f, -1080f, 0f));

            // 走り出し・その場の旋回の新しいステート（遷移は終わりの exit time で Locomotion へ。始まりは CrossFade で直接）。
            EnsureOneShot(sm, states, "StartL", "W_StartL", 1.8f, 0.55f);
            EnsureOneShot(sm, states, "StartR", "W_StartR", 1.8f, 0.55f);
            EnsureOneShot(sm, states, "TurnL90", "W_Turn90L", 2.2f, 0.7f);
            EnsureOneShot(sm, states, "TurnR90", "W_Turn90R", 2.2f, 0.7f);

            // 通常移動のブレンドツリー：Idle・歩き・走り・ダッシュ。
            // 武器の出し入れ（WeaponPresence）で Locomotion を Armed の BlendTree に包んでいれば、その内側（武器あり）を差し替える。
            if (states.TryGetValue("Locomotion", out var loco)
                && TinkerTinker.WeaponPresence.EditorTools.WeaponPresenceAnimatorSetup.ArmedTree(loco) is BlendTree bt)
            {
                var ch = bt.children;
                if (ch.Length >= 4)
                {
                    ch[0].motion = Load("W_Idle"); ch[0].threshold = 0f; ch[0].timeScale = 1f;
                    ch[1].motion = Load("W_Walk"); ch[1].threshold = WalkThreshold; ch[1].timeScale = WalkThreshold / WalkNatural;
                    ch[2].motion = Load("W_Run"); ch[2].threshold = RunThreshold; ch[2].timeScale = RunThreshold / RunNatural; ch[2].cycleOffset = RunCycleOffset;
                    ch[3].motion = Load("W_Sprint"); ch[3].threshold = SprintThreshold; ch[3].timeScale = SprintThreshold / SprintNatural; ch[3].cycleOffset = SprintCycleOffset;
                    bt.children = ch;
                    swapped += 4;
                }
            }

            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
            Debug.Log($"[WarriorMoveset] {swapped} 箇所のモーションを ARPG Warrior へ差し替えました。");
        }



        /// <summary>特殊攻撃用の Charge ステートを（無ければ作って）クリップと速度を当てる。何度実行しても 1 つだけ。</summary>
        static int EnsureChargeState(AnimatorStateMachine sm, Dictionary<string, AnimatorState> states, string name, AnimationClip clip, float speed, Vector3 pos)
        {
            if (clip == null) { Debug.LogWarning($"[WarriorMoveset] クリップ無し: {name}"); return 0; }
            if (!states.TryGetValue(name, out var st))
            {
                st = sm.AddState(name, pos);
                states[name] = st;
                if (states.TryGetValue("Locomotion", out var loco))
                {
                    var t = st.AddTransition(loco);
                    t.hasExitTime = false; t.duration = 0.15f;
                    t.AddCondition(AnimatorConditionMode.Equals, 0f, "SkillIndex");
                }
            }
            st.motion = clip; st.mirror = false; st.speed = speed;
            st.speedParameterActive = true; st.speedParameter = "SkillSpeed";
            return 1;
        }
        // ------------------------------------------------------------------ 第 2 段：ガード・パリィ・被弾・空中

        /// <summary>ガード歩きの本来の速さ（Guard_Walk_*_IPC の 1 周の移動量÷長さ＝2.34 m/s、実測）。</summary>
        const float GuardWalkNatural = 2.34f, GuardRunNatural = 3.45f;
        /// <summary>ガード歩きの移動速度の上限（PlayerGuardSettings.GuardSpeed）。走りのクリップは上限の速さに合わせて遅く再生する。</summary>
        const float GuardWalkSpeed = 1.6f, GuardRunSpeed = 2.5f;

        /// <summary>ストレイフ（ロックオン中のガード）の 8 方向。位置は既存の輪（半径 1.64）のまま、クリップだけ ARPG のガード歩き。</summary>
        static readonly (Vector2 pos, string clip)[] GuardStrafeDirs =
        {
            (new Vector2(0f, 1.64f), "W_GW_F"), (new Vector2(1.16f, 1.16f), "W_GW_FR"), (new Vector2(1.64f, 0f), "W_GW_R"),
            (new Vector2(1.16f, -1.16f), "W_GW_BR"), (new Vector2(0f, -1.64f), "W_GW_B"), (new Vector2(-1.16f, -1.16f), "W_GW_BL"),
            (new Vector2(-1.64f, 0f), "W_GW_L"), (new Vector2(-1.16f, 1.16f), "W_GW_FL"),
        };

        /// <summary>
        /// 被弾（向きごと）のクリップ割り当て。頭の動きを実測して選んだ：Hit9/12＝頭が +x（左から食らって右へ流れる）、Hit10/13＝-x、
        /// Hit1/2＝正面上段で後ろへ、Hit4＝腹を打たれて前かがみ、Hit5/11＝後ろから（頭が前へ）、Hit7＝強い一撃でよろけて 0.9m 下がる。
        /// HitKnockdown（倒れて起き上がる）はパックの転倒に起き上がりが付いていないので Frank のまま。
        /// </summary>
        static readonly (string state, string clip)[] HitMap =
        {
            ("Hit_L", "W_Hit9"), ("Hit_R", "W_Hit10"),
            ("HitL_Mid", "W_Hit9"), ("HitR_Mid", "W_Hit10"), ("HitL_High", "W_Hit12"), ("HitR_High", "W_Hit13"),
            ("HitF_Mid", "W_Hit4"), ("HitF_High", "W_Hit1"), ("HitF_High2", "W_Hit2"),
            ("HitB_Mid", "W_Hit5"), ("HitB_High", "W_Hit11"), ("HitF_Heavy", "W_Hit7"),
        };

        static int ApplyPhase2(Dictionary<string, AnimatorState> states)
        {
            int n = 0;
            void Put(string state, string clip, float speed = -1f)
            {
                if (!states.TryGetValue(state, out var st)) { Debug.LogWarning($"[WarriorMoveset] ステート無し: {state}"); return; }
                var ac = Load(clip);
                if (ac == null) { Debug.LogWarning($"[WarriorMoveset] クリップ無し: {clip}"); return; }
                st.motion = ac; st.mirror = false;
                if (speed > 0f) st.speed = speed;
                n++;
            }

            // ガードの停止中の回頭（ステート名はコントローラーの綴りのまま）。
            Put("Gurad_TurnL", "W_GuardTurnL", 1.8f); Put("Guard_R", "W_GuardTurnR", 1.8f);
            // パリィ・盾で受けた衝撃・致命の反撃。
            Put("Parry", "W_Parry", 1f); Put("Blocked", "W_GuardHit", 1f); Put("Attack6", "W_Riposte", 1f);
            foreach (var (state, clip) in HitMap) Put(state, clip, 1f);
            Put("Die", "W_Death", 1f);
            // 空中（ジャンプ・滞空・着地は ARPG のまま。空中攻撃・急降下は Apply() が Frank へ戻す）。
            Put("JumpStart", "W_JumpStart", 1f); Put("JumpAir", "W_Airborne", 1f); Put("JumpLand", "W_Landing", 1f); Put("LandHeavy", "W_Landing2", 1f);

            // ガードの歩き（Speed の BlendTree）：停止・歩き（1.6m/s）・上限の走り（2.5m/s）。子ごとに「速さ÷本来の速さ」で再生して足滑りを抑える。
            if (states.TryGetValue("Guard_Locomotion", out var gl) && gl.motion is BlendTree gbt && gbt.children.Length >= 3)
            {
                var ch = gbt.children;
                ch[0].motion = Load("W_GuardIdle"); ch[0].threshold = 0f; ch[0].timeScale = 1f;
                ch[1].motion = Load("W_GW_F"); ch[1].threshold = GuardWalkSpeed; ch[1].timeScale = GuardWalkSpeed / GuardWalkNatural;
                ch[2].motion = Load("W_GuardRun"); ch[2].threshold = GuardRunSpeed; ch[2].timeScale = GuardRunSpeed / GuardRunNatural;
                gbt.children = ch;
                n += 3;
            }
            // ロックオン中のガード（2D ブレンド）：停止＋ガード歩き 8 方向。
            if (states.TryGetValue("Guard_Strafe", out var gs) && gs.motion is BlendTree sbt)
            {
                var ch = sbt.children;
                for (int i = 0; i < ch.Length; i++)
                {
                    if (ch[i].position.sqrMagnitude < 0.01f) { ch[i].motion = Load("W_GuardIdle"); ch[i].timeScale = 1f; n++; continue; }
                    foreach (var (pos, clip) in GuardStrafeDirs)
                        if ((ch[i].position - pos).sqrMagnitude < 0.01f)
                        {
                            ch[i].motion = Load(clip);
                            ch[i].timeScale = 1.64f / GuardWalkNatural; // 輪の半径 1.64 m/s に対してクリップは 2.34 m/s
                            n++;
                        }
                }
                sbt.children = ch;
            }
            return n;
        }

        // ------------------------------------------------------------------ シーンの PlayerView の値

        static readonly string[] Scenes =
        {
            "Assets/_Dev/Scenes/Dev.unity", "Assets/_Dev/Scenes/Hub.unity", "Assets/_Dev/Scenes/Chapter2_Harbor.unity",
            "Assets/_Dev/Scenes/Chapter3_Marsh.unity", "Assets/_Dev/Scenes/Chapter4_Jungle.unity",
        };

        /// <summary>通常コンボの当たり・剣閃・つなぎ・終わりの点（ARPG の実測値）だけを Default から写すフィールド名。ダメージ・再生速度などシーンの調整値は残す。</summary>
        static readonly string[] LightFields =
        {
            "ChainPoint1to2", "ChainPoint2to3", "ChainPoint3to4", "EndPointNormalized",
            "HitWindow1", "HitWindow2", "HitWindow3", "HitWindow4", "KickWindow4",
            "TrailWindow1", "TrailWindow2", "TrailWindow3", "TrailWindow4",
            "HitWindow6", "TrailWindow6", // 致命の反撃（ARPG Heavy2）
            "AttackSpeed", // 試遊 4：再生を速く（1.3 → 1.55）
        };
        static readonly string[] HeavyFields = { "HitWindow1", "TrailWindow1", "HitWindow6", "TrailWindow6", "AttackSpeed", "EndPointNormalized" };
        /// <summary>空中攻撃（Frank Air_Attack01〜03 に戻した 2026-11-16 試遊 4）の当たり区間・つなぎ・終わり・再生倍率。急降下の値は変えていないので写さない。</summary>
        static readonly string[] AirFields = { "HitWindow1", "HitWindow2", "HitWindow3", "ChainPoint", "EndPoint", "AttackSpeed" };

        /// <summary>
        /// 5 章のシーンの PlayerView に、ARPG の値（通常コンボの区間・強攻撃の区間・回避の距離倍率）を書いて保存する。
        /// シーンに保存された設定は struct の既定値より優先されるため、コードの Default を変えただけでは反映されない。
        /// </summary>
        [MenuItem("Tinker/Animation/Apply Warrior Moveset To Scenes")]
        public static void ApplyToScenes()
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            foreach (var path in Scenes)
            {
                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                var view = Object.FindFirstObjectByType<PlayerView>();
                if (view == null) { Debug.LogWarning($"[WarriorMoveset] PlayerView 無し: {path}"); continue; }
                var vt = typeof(PlayerView);
                object light = vt.GetField("_attackSettings", flags).GetValue(view);
                object heavy = vt.GetField("_heavyAttackSettings", flags).GetValue(view);
                object evade = vt.GetField("_evadeSettings", flags).GetValue(view);
                object lightDef = PlayerAttackSettings.Default, heavyDef = PlayerAttackSettings.HeavyDefault;
                var st = typeof(PlayerAttackSettings);
                foreach (var f in LightFields) st.GetField(f).SetValue(light, st.GetField(f).GetValue(lightDef));
                foreach (var f in HeavyFields) st.GetField(f).SetValue(heavy, st.GetField(f).GetValue(heavyDef));
                // 回避：QuickShift のブリンクへ戻した値（距離 2.5 倍＝約 3.9m、再生 1.3 倍、終了 0.6）。
                foreach (var f in new[] { "DistanceScale", "EvadeSpeed", "EndPointNormalized" })
                    typeof(PlayerEvadeSettings).GetField(f).SetValue(evade, typeof(PlayerEvadeSettings).GetField(f).GetValue(PlayerEvadeSettings.Default));
                // 移動：走り・ダッシュ・振り向きを速く（試遊 4）。アニメの速さは Animator のブレンドツリーの timeScale で合わせてある。
                object move = vt.GetField("_moveSettings", flags).GetValue(view);
                foreach (var f in new[] { "RunSpeed", "SprintSpeed", "RotationSpeedDeg" })
                    typeof(PlayerMoveSettings).GetField(f).SetValue(move, typeof(PlayerMoveSettings).GetField(f).GetValue(PlayerMoveSettings.Default));
                vt.GetField("_moveSettings", flags).SetValue(view, move);
                // 回避の無敵はブリンク全体（0, 0.6）。
                object dmg = vt.GetField("_damageSettings", flags).GetValue(view);
                typeof(PlayerDamageSettings).GetField("EvadeInvulnerableWindow").SetValue(dmg, new Vector2(0f, 0.6f));
                vt.GetField("_damageSettings", flags).SetValue(view, dmg);
                object guard = vt.GetField("_guardSettings", flags).GetValue(view);
                object air = vt.GetField("_airSettings", flags).GetValue(view);
                typeof(PlayerGuardSettings).GetField("ParryEndPoint").SetValue(guard, PlayerGuardSettings.Default.ParryEndPoint);
                object airDef = PlayerAirSettings.Default;
                foreach (var f in AirFields) typeof(PlayerAirSettings).GetField(f).SetValue(air, typeof(PlayerAirSettings).GetField(f).GetValue(airDef));
                vt.GetField("_guardSettings", flags).SetValue(view, guard);
                vt.GetField("_airSettings", flags).SetValue(view, air);
                vt.GetField("_attackSettings", flags).SetValue(view, light);
                vt.GetField("_heavyAttackSettings", flags).SetValue(view, heavy);
                vt.GetField("_evadeSettings", flags).SetValue(view, evade);
                EditorUtility.SetDirty(view);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                Debug.Log($"[WarriorMoveset] {path} の PlayerView を更新しました。");
            }
        }

        /// <summary>
        /// 2026-11-16 試遊 4 の一括適用（何度実行しても同じ結果＝冪等）：
        ///  ①Animator（回避を QuickShift へ・空中攻撃を Frank へ・歩き/走りのしきい値と再生・休む/飲むの速さ）
        ///  ②5 章のシーンの PlayerView の値（移動・攻撃・回避・空中）③ボス・機騎士の体勢の溜まりにくさ（BossMobility）
        ///  ④第 2 章の言伝の文言（潮の拠点の説明）。
        /// </summary>
        [MenuItem("Tinker/Animation/Apply Playtest 4 (Animator + Scenes + Bosses)")]
        public static void ApplyPlaytest4()
        {
            Apply();
            ApplyToScenes();
            TinkerTinker.Boss.EditorTools.BossMobility.ApplyAll();
            PatchHarborHints();
            Debug.Log("[Playtest4] Animator・5 章のシーン・ボスの体勢・言伝を更新しました。");
        }

        /// <summary>第 2 章の言伝のうち潮の拠点・防波堤の文言を、分かりやすい言い方に書き換える（言伝の組み立てを再実行せずに済ませる）。</summary>
        static void PatchHarborHints()
        {
            const string path = "Assets/_Dev/Scenes/Chapter2_Harbor.unity";
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
            int n = 0;
            foreach (var h in Object.FindObjectsByType<TinkerTinker.GameFlow.HintMessage>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var so = new SerializedObject(h);
                var p = so.FindProperty("_text");
                string t = p.stringValue;
                string r = t.Replace("市場の拠点は水がある間は制圧できない\n水門を開けて潮を引かせよう", "市場の楔は水に沈んでいる\n水門を開いて潮を引かせると制圧できる")
                            .Replace("沖への道は水の下\n東と西の水門を両方開けると現れる", "沖への道は水の下にある\n東と西の水門を両方開くと現れる");
                if (r != t) { p.stringValue = r; so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(h); n++; }
            }
            if (n > 0) { UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene); UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene); }
            Debug.Log($"[Playtest4] 第 2 章の言伝を {n} 件書き換えました。");
        }

        static void EnsureOneShot(AnimatorStateMachine sm, Dictionary<string, AnimatorState> states, string name, string clip, float speed, float exitTime)
        {
            if (!states.TryGetValue(name, out var st))
            {
                st = sm.AddState(name);
                states[name] = st;
                var loco = states["Locomotion"];
                var t = st.AddTransition(loco);
                t.hasExitTime = true;
                t.exitTime = exitTime;
                t.hasFixedDuration = true;
                t.duration = 0.1f;
            }
            st.motion = Load(clip);
            st.speed = speed;
        }

        static void ExtractClips()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Dev/Animation/Player")) AssetDatabase.CreateFolder("Assets/_Dev/Animation", "Player");
            if (!AssetDatabase.IsValidFolder(OutFolder)) AssetDatabase.CreateFolder("Assets/_Dev/Animation/Player", "Warrior");
            foreach (var (name, rawPath, loop) in Clips)
            {
                string path = rawPath;
                var src = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (src == null) { Debug.LogWarning($"[WarriorMoveset] 見つからない: {path}"); continue; }
                var copy = Object.Instantiate(src);
                copy.name = name;
                var st = AnimationUtility.GetAnimationClipSettings(copy);
                st.loopTime = loop;
                AnimationUtility.SetAnimationClipSettings(copy, st);
                string dst = $"{OutFolder}/{name}.anim";
                var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(dst);
                if (existing != null)
                {
                    EditorUtility.CopySerialized(copy, existing); // GUID を保ったまま中身を差し替える
                    existing.name = name;
                    EditorUtility.SetDirty(existing);
                    Object.DestroyImmediate(copy);
                }
                else AssetDatabase.CreateAsset(copy, dst);
            }
            // Frank の FBX から取り出すクリップ（走り・スプリント・派生攻撃）。
            foreach (var (name, fbx, clipName, loop) in FbxClips)
            {
                AnimationClip src = null;
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbx))
                    if (o is AnimationClip c && !c.name.StartsWith("__preview__") && (clipName == null || c.name == clipName)) { src = c; break; }
                if (src == null) { Debug.LogWarning($"[WarriorMoveset] FBX 内に見つからない: {fbx} / {clipName}"); continue; }
                var copy = Object.Instantiate(src);
                copy.name = name;
                var st = AnimationUtility.GetAnimationClipSettings(copy);
                st.loopTime = loop;
                AnimationUtility.SetAnimationClipSettings(copy, st);
                string dst = $"{OutFolder}/{name}.anim";
                var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(dst);
                if (existing != null)
                {
                    EditorUtility.CopySerialized(copy, existing);
                    existing.name = name;
                    EditorUtility.SetDirty(existing);
                    Object.DestroyImmediate(copy);
                }
                else AssetDatabase.CreateAsset(copy, dst);
            }
            AssetDatabase.SaveAssets();
            // 鋼の強化特殊攻撃 不動の構え（Charge19）のクリップ：構え（Frank Guard）＋反撃（ShieldAttack02）をつないで作る。
            SteelClipBuilder.Build();
        }
    }
}

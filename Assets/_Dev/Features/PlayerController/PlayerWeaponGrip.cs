using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// 剣と盾を手に持たせ続ける部品（主人公に付ける）。
    ///
    /// 【なぜ要るか】主人公（CombatGirls）の剣と盾は、手の子ではなく体の根元（root）の子の専用の骨
    /// （add_weapon_r / add_weapon_l）に付いていて、元のモーションはこの骨も動かしている。
    /// ところが Frank Slash Pack など他のパックのモーションは人型の共通骨格（Humanoid）しか動かさないので、
    /// 再生すると手だけ振られて剣と盾がその場に取り残される。
    /// そこで毎フレーム、アニメを当てた後（LateUpdate）に武器の骨を手の位置・向きへ合わせ直す。
    /// 【握りの位置】元のモーションを実測すると、手に対する武器の骨の位置・回転はどのモーションでもほぼ一定だった
    /// （右手：位置 (-0.063, 0.019, 0)・回転なし／左手：位置 (0.044, -0.030, -0.033)・回転 (13, 1, -2)）。
    /// なので全部のモーションで上書きしても元のモーションの見た目は変わらない。
    /// 【実行順】剣閃（WeaponTrail）や剣の当たり判定より先に合わせる（DefaultExecutionOrder を早く）。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class PlayerWeaponGrip : MonoBehaviour
    {
        [SerializeField] Animator _animator;

        [Tooltip("剣の骨（add_weapon_r）")]
        [SerializeField] Transform _rightWeapon;

        [Tooltip("盾の骨（add_weapon_l）")]
        [SerializeField] Transform _leftWeapon;

        [SerializeField] Vector3 _rightPosition = new Vector3(-0.063f, 0.019f, 0f);
        [SerializeField] Vector3 _rightEuler = Vector3.zero;
        [SerializeField] Vector3 _leftPosition = new Vector3(0.044f, -0.030f, -0.033f);
        [SerializeField] Vector3 _leftEuler = new Vector3(13f, 1f, -2f);

        [Header("手の骨の軸の補正（CombatGirls 以外のモデル用）")]
        // 同じ Humanoid のポーズを両方の骨に当てた時の「このモデルの手の骨 → CombatGirls の手の骨」の回転（Inverse(this) * CombatGirls）。
        // 下の握りの値はすべて CombatGirls の手の骨の軸で測ってあるので、これを掛ければ同じ持ち方になる。
        // 灯守（Tomoshibi）の値は TomoshibiPlayTestBuilder が HumanPoseHandler で測って入れる。CombatGirls は 0（補正なし）。
        [SerializeField] Vector3 _rightHandAxisFix = Vector3.zero;
        [SerializeField] Vector3 _leftHandAxisFix = Vector3.zero;

        [Header("ARPG Warrior のモーション用の握り")]
        // 【実測】ARPG の Idle1 で刃が「前・やや上」(キャラ基準 (0.15,0.35,0.92))を向く回転を、手の向きから逆算した値
        // （FromToRotation で刃の軸 +Z をその向きへ。ロールは最小の回転）。CombatGirls 用の握り（刃が +Z＝手の向き）のままだと
        // ARPG の待機では刃が真横（右・上・やや後ろ）を向いて見えた。盾は元の握りのままで前腕に収まる（Play・描画で確認）。
        [Tooltip("ARPG のモーション再生中の剣・盾の回転（手に対して）")]
        [SerializeField] Vector3 _arpgRightEuler = new Vector3(305.6f, 90.9f, 304.8f);
        [SerializeField] Vector3 _arpgLeftEuler = new Vector3(13f, 1f, -2f);

        [Header("Frank のモーション用の握り")]
        [Tooltip("Frank のモーション再生中の剣の回転（手に対して）。Frank 本来のキャラと同じ瞬間の剣の向きに合わせて実測した平均")]
        [SerializeField] Vector3 _frankRightEuler = new Vector3(337.4f, 328.7f, 183.3f);
        [SerializeField] Vector3 _frankLeftEuler = new Vector3(21.2f, 338.8f, 164.8f);

        // Frank Slash Pack のモーションを再生する Animator のステート（握りを Frank 用に切り替える）。
        static readonly int[] FrankStates = BuildFrankStates();

        static int[] BuildFrankStates()
        {
            string[] names =
            {
                "Strafe", "HAttack2", "HAttack3", "HAttack4",
                "Skill1", "Skill2", "Skill3", "Skill4",
                "Charge1", "Charge2", "Charge3", "Charge4", "Charge5", "Charge6", "Charge7", "Charge8", "Charge9", "Charge10", "Charge11", "Charge13", "Charge14", "Charge15", "Charge16", "Charge17", "Charge18", "Charge19",
                // 空中攻撃 3 段と急降下・着地は 2026-11-16 試遊 4 で Frank の Air_Attack01〜03 へ戻した（Frank の握り）。
                "AirAttack1", "AirAttack2", "AirAttack3", "Plunge", "PlungeLand",
                // ジャンプ・被弾の一部は 2026-11-16 に ARPG へ移した（下の ArpgStates）。
                // 目覚め（Frank の Damage_Getup01_P）・致命の一撃（Grab02）
                "WakeUp", "Deathblow", "Execution",
                "HitKnockdown",
                "Roll_F", "Roll_FR", "Roll_R", "Roll_BR", "Roll_B", "Roll_BL", "Roll_L", "Roll_FL",
            };
            var hashes = new int[names.Length];
            for (int i = 0; i < names.Length; i++) hashes[i] = Animator.StringToHash(names[i]);
            return hashes;
        }

        // ARPG Warrior（片手剣と盾）のモーションを再生する Animator のステート（握りを ARPG 用に切り替える）。
        // 2026-11-16 に移動・通常コンボ・強攻撃・ダッシュ攻撃・回避を ARPG へ統一した（スキル等は Frank のまま）。
        // 待機・歩き・走り（Locomotion の BlendTree）も ARPG。基準の握り（_rightEuler＝CombatGirls 用）のままだと刃が真横を向くので一覧に入れる。
        static readonly int[] ArpgStates = BuildArpgStates();

        static int[] BuildArpgStates()
        {
            string[] names =
            {
                "Locomotion", "Attack1", "Attack2", "Attack3", "Attack4", "Attack5", "HAttack1",
                // 回避（Evade_F/B/L/R）は 2026-11-16 試遊 4 で元の QuickShift へ戻したので、握りも元（基準）に戻す＝ここには入れない。
                "BrakeRun", "BrakeSprint", "PivotL", "PivotR", "StartL", "StartR", "TurnL90", "TurnR90",
                // 第 2 段（2026-11-16）：ガード・パリィ・受け止め・致命の反撃・被弾（向きごと）・死亡・ジャンプ・空中攻撃・急降下
                "Guard_Locomotion", "Guard_Strafe", "Gurad_TurnL", "Guard_R", "Parry", "Blocked", "Attack6",
                "Hit_L", "Hit_R", "HitF_High", "HitF_High2", "HitF_Mid", "HitB_High", "HitB_Mid", "HitL_High", "HitL_Mid", "HitR_High", "HitR_Mid", "HitF_Heavy",
                "Die", "JumpStart", "JumpAir", "JumpLand", "LandHeavy",
                // 狂戦士の特殊攻撃ブラッドラッシュ（ARPG Samurai Heavy2）。ARPG の握り（Charge13 のラストフューリーは Frank 刀＝Frank の握り）。
                "Charge12",
            };
            var hashes = new int[names.Length];
            for (int i = 0; i < names.Length; i++) hashes[i] = Animator.StringToHash(names[i]);
            return hashes;
        }

        // 毎フレームのデリゲート生成（GC）を避けるためキャッシュ。
        static readonly System.Func<int, bool> IsFrankFn = IsFrank, IsArpgFn = IsArpg;

        static bool IsArpg(int shortNameHash)
        {
            foreach (var h in ArpgStates) if (h == shortNameHash) return true;
            return false;
        }

        static bool IsFrank(int shortNameHash)
        {
            foreach (var h in FrankStates) if (h == shortNameHash) return true;
            return false;
        }

        Transform _rightHand;
        Transform _leftHand;

        void Awake()
        {
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            if (_animator != null && _animator.isHuman)
            {
                _rightHand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
                _leftHand = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
            }
            if (_rightWeapon == null) _rightWeapon = FindDeep(transform, "add_weapon_r");
            if (_leftWeapon == null) _leftWeapon = FindDeep(transform, "add_weapon_l");
        }

        void LateUpdate()
        {
            StateWeights(out float frank, out float arpg);
            // 基準 → ARPG → Frank の順に混ぜる（ARPG と Frank は同時に重みを持たない前提）。
            var r = Quaternion.Slerp(Quaternion.Euler(_rightEuler), Quaternion.Euler(_arpgRightEuler), arpg);
            var l = Quaternion.Slerp(Quaternion.Euler(_leftEuler), Quaternion.Euler(_arpgLeftEuler), arpg);
            r = Quaternion.Slerp(r, Quaternion.Euler(_frankRightEuler), frank);
            l = Quaternion.Slerp(l, Quaternion.Euler(_frankLeftEuler), frank);
            // 握りの値は CombatGirls の手の骨の軸で測ったもの。別のモデルでは手の骨の軸の向きが違うので、
            // 「その骨の軸 → CombatGirls の手の骨の軸」の補正を先に掛けてから握りの位置・回転を当てる（既定 0＝補正なし）。
            var rFix = Quaternion.Euler(_rightHandAxisFix);
            var lFix = Quaternion.Euler(_leftHandAxisFix);
            Snap(_rightWeapon, _rightHand, rFix * _rightPosition, rFix * r);
            Snap(_leftWeapon, _leftHand, lFix * _leftPosition, lFix * l);
        }

        static readonly int LocomotionHash = Animator.StringToHash("Locomotion");
        static readonly int SpeedHash = Animator.StringToHash("Speed");
        // Locomotion の BlendTree は、歩き（ARPG）より上の走り・ダッシュが Frank のクリップ（2026-11-16 試遊 5：走り＝剣盾 Run02、
        // ダッシュ＝Sword2 Turbo2。どちらも手に対する剣の向きは Frank 本来のキャラで同じ＝R_Hand_Weapon の回転が 2 つのスキンで一致を実測）。
        // 同じステートの中で握りを切り替えるため、Speed が歩き(2.4)→走り(4.6)へ上がる間に ARPG の握りから Frank の握りへ混ぜる。
        const float WalkSpeed = 2.4f, RunSpeed = 4.6f;

        /// <summary>1 つのステートの (Frank, ARPG) の握りの重み。Locomotion だけ Speed で ARPG↔Frank を混ぜる。</summary>
        void Classify(int hash, out float frank, out float arpg)
        {
            if (hash == LocomotionHash)
            {
                float run = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WalkSpeed, RunSpeed, _animator.GetFloat(SpeedHash)));
                frank = run; arpg = 1f - run;
                return;
            }
            frank = IsFrank(hash) ? 1f : 0f;
            arpg = IsArpg(hash) ? 1f : 0f;
        }

        void StateWeights(out float frank, out float arpg)
        {
            frank = arpg = 0f;
            if (_animator == null) return;
            Classify(_animator.GetCurrentAnimatorStateInfo(0).shortNameHash, out float cf, out float ca);
            if (!_animator.IsInTransition(0)) { frank = cf; arpg = ca; return; }
            Classify(_animator.GetNextAnimatorStateInfo(0).shortNameHash, out float nf, out float na);
            float t = Mathf.Clamp01(_animator.GetAnimatorTransitionInfo(0).normalizedTime);
            frank = Mathf.Lerp(cf, nf, t); arpg = Mathf.Lerp(ca, na, t);
        }

        /// <summary>
        /// 今 Frank のモーションをどれだけ再生しているか（0＝元のモーション、1＝Frank）。遷移の途中は進み具合で混ぜる。
        /// 【なぜ握りを切り替えるか】キャラごとに「手に対する剣の向き」が違う（主人公は剣を立てて持ち、Frank は刃を前へ寝かせて持つ）。
        /// Frank の振りは Frank の握りを前提に作られているので、主人公の握りのままだと剣があらぬ方向を向いて振りが不自然に見えた。
        /// </summary>
        float StateWeight(System.Func<int, bool> isState)
        {
            if (_animator == null) return 0f;
            float cur = isState(_animator.GetCurrentAnimatorStateInfo(0).shortNameHash) ? 1f : 0f;
            if (!_animator.IsInTransition(0)) return cur;
            float next = isState(_animator.GetNextAnimatorStateInfo(0).shortNameHash) ? 1f : 0f;
            float t = Mathf.Clamp01(_animator.GetAnimatorTransitionInfo(0).normalizedTime);
            return Mathf.Lerp(cur, next, t);
        }

        static void Snap(Transform weapon, Transform hand, Vector3 localPos, Quaternion localRot)
        {
            if (weapon == null || hand == null) return;
            // 握りの位置はメートルで持つので、手の骨の大きさ（lossyScale）を掛けない。
            // TransformPoint だと骨の大きさが掛かり、Blender から単位 100 倍のまま来た骨（灯守の FBX）では剣が手から 6m 離れた。
            // CombatGirls の骨は大きさ 1 なので結果は変わらない。
            weapon.SetPositionAndRotation(hand.position + hand.rotation * localPos, hand.rotation * localRot);
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }
    }
}

using UnityEngine;

namespace TinkerTinker.Grunt
{
    /// <summary>
    /// 雑魚の剣・盾を、CombatGirls 以外のモーション再生中も手に持たせ続ける部品（雑魚のプレハブのルートに付ける）。
    /// 主人公の <c>PlayerWeaponGrip</c> と同じ考え方を、何十体も出る雑魚向けに軽くしたもの。
    ///
    /// 【なぜ要るか】雑魚（Humanoid_Bot）の剣・盾は手の子ではなく root の子の専用の骨（add_weapon_r / add_weapon_l）に付いていて、
    /// この骨を動かすカーブを持つのは CombatGirls のクリップ（SS_*）だけ。
    /// Mixamo（横歩き・吹き飛び・起き上がり・死亡）や Frank 系（ダッシュ攻撃・空中斬り・被弾リアクション R_*・とどめの組み）は
    /// 人型の共通骨格しか動かさないので、再生すると手だけ動いて武器がその場に取り残されていた
    /// （2026-11-15 試遊「敵の攻撃モーションに武器がついてこないことがある」）。
    /// 【握りの値】Humanoid_Bot の SS_Attack1 / SS_Idle を実測した結果、主人公と同じ値（右 (-0.063, 0.019, 0)・回転なし、
    /// 左 (0.044, -0.030, -0.033)・回転 (13, 1, -2)）で、どの CombatGirls モーションでもほぼ一定だった。
    /// Frank のモーション用の向き（刃を前へ寝かせる握り）も主人公と同じ値を使う。
    /// 【3 種類に分ける】ステートの短い名前のハッシュで判定する（毎フレーム文字列比較はしない）。
    ///  - 元のモーションが武器の骨を動かす（Idle/Walk/Run/Attack/Hit/Cast/Stun/Dodge）→ 何もしない（アニメ任せ）
    ///  - Mixamo（Strafe/Launched/Down/Die）→ 元の握りに合わせ直す
    ///  - それ以外（Frank 系：Lunge/Drop/R_* など）→ Frank の握りに合わせ直す
    /// 遷移の途中は現在・次のステートの割合で混ぜる（アニメの武器の姿勢と合わせた姿勢を補間）。
    /// 【負荷】LateUpdate は無効なオブジェクト（プールで休んでいる View）では呼ばれない。
    /// アニメ任せの間は即 return、それ以外も TransformPoint 2 回＋SetPositionAndRotation だけで、割り当てなし。
    /// 【実行順】剣の当たり判定や見た目の部品より先に合わせたいので DefaultExecutionOrder を早くする。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GruntWeaponGrip : MonoBehaviour
    {
        [SerializeField] Animator _animator;

        [Tooltip("剣の骨（add_weapon_r）。空なら起動時に探す")]
        [SerializeField] Transform _rightWeapon;

        [Tooltip("盾の骨（add_weapon_l）。空なら起動時に探す")]
        [SerializeField] Transform _leftWeapon;

        [Header("元の（CombatGirls の）握り：手に対する武器の骨の位置と回転")]
        [SerializeField] Vector3 _rightPosition = new Vector3(-0.063f, 0.019f, 0f);
        [SerializeField] Vector3 _rightEuler = Vector3.zero;
        [SerializeField] Vector3 _leftPosition = new Vector3(0.044f, -0.030f, -0.033f);
        [SerializeField] Vector3 _leftEuler = new Vector3(13f, 1f, -2f);

        [Header("Frank のモーション用の握り（手に対する回転。主人公の PlayerWeaponGrip と同じ実測値）")]
        [SerializeField] Vector3 _frankRightEuler = new Vector3(337.4f, 328.7f, 183.3f);
        [SerializeField] Vector3 _frankLeftEuler = new Vector3(21.2f, 338.8f, 164.8f);

        // ステートの分類。0＝アニメ任せ / 1＝元の握りで合わせる / 2＝Frank の握りで合わせる。
        const byte KindAnimated = 0;
        const byte KindOriginal = 1;
        const byte KindFrank = 2;

        // 元のモーションが武器の骨を動かすステート（GruntSoldier.controller のうち SS_* を使う物）。
        static readonly int[] AnimatedStates = Hashes(
            "Idle", "Walk", "Run", "Attack", "Hit_L", "Hit_R", "Cast", "Stun", "Dodge_B", "Dodge_L", "Dodge_R");

        // Mixamo のステート。手の向きは素直なので元の握りのまま合わせる。
        static readonly int[] MixamoStates = Hashes("Strafe_L", "Strafe_R", "Launched", "Down", "Die");

        static int[] Hashes(params string[] names)
        {
            var h = new int[names.Length];
            for (int i = 0; i < names.Length; i++) h[i] = Animator.StringToHash(names[i]);
            return h;
        }

        static byte Classify(int hash)
        {
            for (int i = 0; i < AnimatedStates.Length; i++) if (AnimatedStates[i] == hash) return KindAnimated;
            for (int i = 0; i < MixamoStates.Length; i++) if (MixamoStates[i] == hash) return KindOriginal;
            return KindFrank; // 残り（Lunge/Drop/DropLand/R_*/とどめの組みなど）は Frank 系
        }

        Transform _rightHand;
        Transform _leftHand;
        Quaternion _rightOriginal, _rightFrank, _leftOriginal, _leftFrank;

        // 同じステートにいる間は分類をやり直さない（毎フレームの線形探索を避ける）。
        int _lastHash;
        byte _lastKind;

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

            // 回転は毎フレーム Euler から作らず、起動時に Quaternion にしておく。
            _rightOriginal = Quaternion.Euler(_rightEuler);
            _rightFrank = Quaternion.Euler(_frankRightEuler);
            _leftOriginal = Quaternion.Euler(_leftEuler);
            _leftFrank = Quaternion.Euler(_frankLeftEuler);
        }

        void LateUpdate()
        {
            if (_animator == null || _rightHand == null) return;

            // 現在（と遷移中なら次）のステートを分類して、「合わせる度合い」と「Frank の度合い」を求める。
            GetWeights(out float snap, out float frank);
            if (snap <= 0f) return; // 元のモーション任せ（アニメが武器の骨も動かしている）

            Apply(_rightWeapon, _rightHand, _rightPosition, _rightOriginal, _rightFrank, snap, frank);
            Apply(_leftWeapon, _leftHand, _leftPosition, _leftOriginal, _leftFrank, snap, frank);
        }

        void GetWeights(out float snap, out float frank)
        {
            byte curKind = KindOf(_animator.GetCurrentAnimatorStateInfo(0).shortNameHash);
            if (!_animator.IsInTransition(0))
            {
                snap = curKind == KindAnimated ? 0f : 1f;
                frank = curKind == KindFrank ? 1f : 0f;
                return;
            }

            // 遷移の途中：現在と次を進み具合 t で混ぜる。
            byte nextKind = KindOfNext(_animator.GetNextAnimatorStateInfo(0).shortNameHash);
            float t = Mathf.Clamp01(_animator.GetAnimatorTransitionInfo(0).normalizedTime);
            float s0 = curKind == KindAnimated ? 0f : 1f, s1 = nextKind == KindAnimated ? 0f : 1f;
            float f0 = curKind == KindFrank ? 1f : 0f, f1 = nextKind == KindFrank ? 1f : 0f;
            snap = Mathf.Lerp(s0, s1, t);
            // Frank 度は「合わせている側」の中での割合にする（アニメ任せ側は握りを持たないので、もう片方の握りを使う）。
            if (curKind == KindAnimated) frank = f1;
            else if (nextKind == KindAnimated) frank = f0;
            else frank = Mathf.Lerp(f0, f1, t);
        }

        byte KindOf(int hash)
        {
            if (hash != _lastHash) { _lastHash = hash; _lastKind = Classify(hash); }
            return _lastKind;
        }

        // 次のステートは遷移中だけ見る（遷移は短いので、キャッシュ無しで探索しても十分軽い）。
        static byte KindOfNext(int hash) => Classify(hash);

        /// <summary>
        /// 武器の骨を手に合わせる。snap が 1 未満の時は、アニメが置いた今の姿勢と合わせた姿勢を混ぜる
        /// （CombatGirls のモーションへ戻る遷移の途中で武器が飛ばないように）。
        /// </summary>
        static void Apply(Transform weapon, Transform hand, Vector3 localPos, Quaternion originalRot, Quaternion frankRot, float snap, float frank)
        {
            if (weapon == null || hand == null) return;
            Vector3 pos = hand.TransformPoint(localPos);
            Quaternion rot = hand.rotation * (frank <= 0f ? originalRot : frank >= 1f ? frankRot : Quaternion.Slerp(originalRot, frankRot, frank));
            if (snap < 1f)
            {
                pos = Vector3.Lerp(weapon.position, pos, snap);
                rot = Quaternion.Slerp(weapon.rotation, rot, snap);
            }
            weapon.SetPositionAndRotation(pos, rot);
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

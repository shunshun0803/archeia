using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>
    /// 食らい判定の部位（2026-10-29、TASKS.md C「ボスの被弾の反応を部位と強さで変える」）。
    /// 頭への重い一撃でよろける・脚を斬り続けると転ぶ、をボスの頭脳（BossModel.ApplyPartHit）が決めるのに使う。
    /// </summary>
    public enum HurtboxPart
    {
        Body,
        Head,
        Leg,
        Tail,
        Arm,
    }

    /// <summary>
    /// 「ここに当たったら被弾」という食らい判定。Collider と同じ GameObject に付ける。
    ///
    /// 【役割】物理（Collider）とゲームロジック（<see cref="IHittable"/>）の橋渡しだけをする薄い部品。
    /// 攻撃側の剣判定（Physics.OverlapCapsule）が Collider を拾ったら、GetComponent で Hurtbox を取り、
    /// <see cref="Owner"/> に被弾を渡す。<c>FindObjectOfType</c> 等の全体検索は使わない。
    ///
    /// 【Owner の結び付け】Owner は Inspector ではなく、敵の View が起動時に <see cref="Bind"/> で設定する。
    /// Owner の実体は純粋 C# の Presenter なので Inspector からは参照できないため。
    /// 1 体の敵に複数の Hurtbox（胴・頭など）を付けても、全部が同じ Owner を指すので
    /// 「同じ一振りで同じ敵に二重ヒット」は攻撃側で Owner 単位に弾ける。
    ///
    /// 【レイヤー】攻撃側は LayerMask で Hurtbox レイヤーだけを検索する（床・壁などを無駄に拾わない）。
    /// Collider は Is Trigger=ON を推奨（CharacterController と押し合わないように）。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Hurtbox : MonoBehaviour
    {
        [Tooltip("この部位に当たったときのダメージ倍率。弱点（頭など）は 1 より大きく、硬い部位は小さく")]
        [SerializeField] float _damageMultiplier = 1f;

        [Tooltip("部位。Auto なら GameObject の名前から決める（Hurt_Head・Hurtbox_LegL・Hurt_tail_main3 など）")]
        [SerializeField] HurtboxPartSetting _part = HurtboxPartSetting.Auto;

        public enum HurtboxPartSetting { Auto, Body, Head, Leg, Tail, Arm }

        HurtboxPart? _resolvedPart;

        /// <summary>この食らい判定の部位（Auto なら名前から一度だけ決める）。</summary>
        public HurtboxPart Part
        {
            get
            {
                if (_resolvedPart == null)
                    _resolvedPart = _part == HurtboxPartSetting.Auto ? PartFromName(name) : (HurtboxPart)((int)_part - 1);
                return _resolvedPart.Value;
            }
        }

        /// <summary>壊せる部位の鍵（tail / launcher / bigclaw、壊せなければ null）。Boss/BossPartBreak が使う。</summary>
        public string BreakKey => BreakKeyFromName(name, Part);

        /// <summary>
        /// 名前と部位から「壊せる部位」の鍵を決める（純粋関数）：尾＝tail、カエルの背中の発射台（Hurt_Launcher）＝launcher、
        /// カニの大きな爪（Hurt_ClawR、BigClaw の骨）＝bigclaw。それ以外は壊れない（null）。
        /// </summary>
        public static string BreakKeyFromName(string objectName, HurtboxPart part)
        {
            string n = (objectName ?? "").ToLowerInvariant();
            if (part == HurtboxPart.Tail) return "tail";
            if (n.Contains("launcher")) return "launcher";
            if (n == "hurt_clawr") return "bigclaw";
            return null;
        }

        /// <summary>
        /// 名前から部位を決める（純粋関数・テスト有り）。今あるボスの食らい判定の名前（4 章分）を見て決めた：
        /// 頭＝head/neck/jaw、尾＝tail、脚＝leg/thigh/calf/foot と竜の前脚（Hurtbox_ArmL/R）・カニの脚の付け根（Hurt_Claws_l1 など）、
        /// 腕＝カニの大きな爪（Hurt_ClawL/R）・カエルの手（Hurt_HandL/R）、それ以外は胴。
        /// </summary>
        public static HurtboxPart PartFromName(string objectName)
        {
            string n = (objectName ?? "").ToLowerInvariant();
            if (n.Contains("head") || n.Contains("neck") || n.Contains("jaw")) return HurtboxPart.Head;
            if (n.Contains("tail")) return HurtboxPart.Tail;
            if (n.Contains("claws_") || n.Contains("leg") || n.Contains("thigh") || n.Contains("calf") || n.Contains("foot")) return HurtboxPart.Leg;
            if (n.StartsWith("hurtbox_arm")) return HurtboxPart.Leg; // 竜の前脚（四つ足なので脚）
            if (n.Contains("claw") || n.Contains("hand") || n.Contains("arm")) return HurtboxPart.Arm;
            return HurtboxPart.Body;
        }

        /// <summary>被弾を受け取る相手。未設定（配線前・破棄済み）なら null。</summary>
        public IHittable Owner { get; private set; }

        /// <summary>この部位のダメージ倍率（攻撃側が HitInfo.Damage に掛ける）。</summary>
        public float DamageMultiplier => _damageMultiplier;

        /// <summary>被弾の受け取り先を設定する。敵 View が起動時に呼ぶ。</summary>
        public void Bind(IHittable owner) => Owner = owner;
    }
}

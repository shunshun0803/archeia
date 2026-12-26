using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>
    /// プレイヤーの被弾の反応の表（2026-10-28、TASKS.md C「被弾の向きごとの反応」）。
    ///
    /// 【なぜ】以前は左右 2 つ（SS_Hit_L/R）だけで、正面から斬られても後ろから殴られても同じ「横にのけぞる」絵だった
    ///   （研究室の指摘「同じ絵が続く」）。Frank Sword2 の被弾パックには前後左右×上段・中段・強い一撃・ダウンがあるので、
    ///   攻撃者の向き・当たった高さ・威力で選び分ける。敵の反応（Combat/EnemyReactions）と同じ考え方の、プレイヤー版の小さな表。
    ///
    /// 【番号】Model の HitReactDir に入れる値（0＝被弾していない）。Model は「0 か否か」と終わりの進捗しか使わない。
    /// 【モーションの実測】（頭の動き＝のけぞる向き、ルートの移動）
    ///   Hit01/02＝正面・上段（頭が 0.4m 後ろへ）／Hit08＝正面・中段（腹を打たれて前かがみ）／Hit_B_High/Mid＝後ろから（頭が前へ）／
    ///   Hit_L_*＝左から（体が右へ流れる）／Hit_R_*＝右から／Hit03＝強い一撃でよろけて 1.6m 下がる／
    ///   Hit07＝吹き飛ばされて倒れ、起き上がる（2.0 秒・3.6m 下がる）。
    /// </summary>
    public static class PlayerHitReactions
    {
        public const int None = 0;
        public const int LeftMid = 1, RightMid = 2, LeftHigh = 3, RightHigh = 4;
        public const int FrontMid = 5, FrontHigh = 6, FrontHigh2 = 7, BackMid = 8, BackHigh = 9;
        public const int FrontHeavy = 10, Knockdown = 11;
        public const int Count = 12;

        /// <summary>強い一撃（よろけて下がる）とダウン（吹き飛ばされて倒れる）の威力のしきい値。ひるむのは 8 以上（PlayerDamageSettings）。</summary>
        public const float HeavyDamage = 18f, KnockdownDamage = 34f;
        /// <summary>当たった高さが足元からこれより上なら上段（頭・肩）、下なら中段（胴）。身長 1.6m 前後。</summary>
        public const float HighHitHeight = 1.3f;

        /// <summary>Animator のステート名（PlayerAirAnimatorSetup が同じ名前で作る）。</summary>
        public static string StateName(int id) => id switch
        {
            LeftMid => "HitL_Mid",
            RightMid => "HitR_Mid",
            LeftHigh => "HitL_High",
            RightHigh => "HitR_High",
            FrontMid => "HitF_Mid",
            FrontHigh => "HitF_High",
            FrontHigh2 => "HitF_High2",
            BackMid => "HitB_Mid",
            BackHigh => "HitB_High",
            FrontHeavy => "HitF_Heavy",
            Knockdown => "HitKnockdown",
            _ => null,
        };

        /// <summary>
        /// 操作を返す進捗（normalizedTime）。軽いのけぞり（0.67 秒のクリップ）は 0.65＝約 0.45 秒、
        /// 強い一撃（1.0 秒）は 0.72、ダウン（2.0 秒を 1.3 倍速）は起き上がりきる手前の 0.86＝約 1.3 秒。
        /// </summary>
        public static float EndPoint(int id) => id switch
        {
            // ARPG Warrior の被弾（0.82 秒／1.15 秒）。クリップが長いので進捗は小さく（秒にすると以前と同じ 0.45 秒前後）。
            FrontHeavy => 0.65f,          // Hit7（1.15 秒）≒ 0.75 秒
            Knockdown => 0.86f,           // Frank のまま（起き上がりまで）
            FrontHigh or FrontHigh2 => 0.5f,
            LeftHigh or RightHigh or BackHigh => 0.42f, // Hit11/12/13（1.15 秒）≒ 0.48 秒
            _ => 0.55f,                   // 0.82 秒のクリップ ≒ 0.45 秒
        };

        /// <summary>倒れている（ダウン中）か。倒れている間はほかの攻撃を受けない（起き攻めで倒され続けないように）。</summary>
        public static bool IsKnockdown(int id) => id == Knockdown;

        /// <summary>
        /// 攻撃者の向き・当たった高さ・威力から反応を選ぶ（純粋関数）。
        /// 向きはキャラの前方からの攻撃者の角度で 4 つに分ける（前 ±45°・後ろ 135° 超・その間が左右）。
        /// ダウンは前からの一撃だけ（倒れるモーションが後ろへ倒れるため。後ろからの重い一撃は後ろからののけぞり）。
        /// variant は同じ種類の中の出し分け（被弾の回数を渡す＝続けて食らうと絵が変わる）。
        /// </summary>
        public static int Resolve(Vector3 receiverPosition, Vector3 receiverForward, Vector3 attackerPosition,
                                  float hitHeightAboveFeet, float damage, bool launch, int variant)
        {
            Vector3 fwd = new Vector3(receiverForward.x, 0f, receiverForward.z);
            Vector3 to = attackerPosition - receiverPosition;
            to.y = 0f;
            if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
            // 攻撃者が真上・同じ位置（衝撃波の中心が足元など）は正面扱い。
            float angle = to.sqrMagnitude < 1e-4f ? 0f : Vector3.SignedAngle(fwd.normalized, to.normalized, Vector3.up);
            float abs = Mathf.Abs(angle);
            bool high = hitHeightAboveFeet >= HighHitHeight;
            bool heavy = damage >= HeavyDamage || launch;

            if (abs <= 45f)
            {
                if (damage >= KnockdownDamage) return Knockdown;
                if (heavy) return FrontHeavy;
                if (!high) return FrontMid;
                return (variant & 1) == 0 ? FrontHigh : FrontHigh2;
            }
            if (abs >= 135f) return high || heavy ? BackHigh : BackMid;
            // 左右：SignedAngle は上から見て時計回りが正＝正なら右から。強い一撃は上段の大きなのけぞり。
            bool right = angle > 0f;
            bool big = high || heavy;
            return right ? (big ? RightHigh : RightMid) : (big ? LeftHigh : LeftMid);
        }
    }
}

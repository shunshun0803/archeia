using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>攻撃がどちら側から来たか（受けた側から見て。前＝正面から殴られた）。</summary>
    public enum HitSide { Front, Back, Left, Right }

    /// <summary>被弾の反応の種類（敵の状態の決め方が変わる）。</summary>
    public enum ReactionKind
    {
        Flinch,  // 立ったままのけぞる（押し戻される）
        Fall,    // その場で倒れ込む（倒れ込む・叩きつけられて跳ねる・壁に叩きつけられる）→ 寝て → 起き上がる
        Launch,  // 宙へ飛ぶ（打ち上げ・回転・錐もみ）→ 落ちて寝て → 起き上がる
        Shock,   // 感電（その場で震える）
        Death,   // 倒れて動かなくなる（その場で崩れる。宙へ飛ぶ死に方は Launch と同じ動き）
    }

    /// <summary>選んだ反応 1 つ分。アニメのステート名・続く秒数・押される距離・倒れた時の向き。</summary>
    public readonly struct EnemyReaction
    {
        public readonly ReactionKind Kind;
        /// <summary>Animator のステート名（R_ + Frank のダメージ集のクリップ名）。</summary>
        public readonly string Anim;
        /// <summary>のけぞり・感電なら続く秒数、倒れ込みなら倒れきるまでの秒数（クリップの長さ）。</summary>
        public readonly float Seconds;
        /// <summary>押し戻される距離(m)（水平、攻撃の向きへ）。</summary>
        public readonly float Push;
        /// <summary>倒れた時うつ伏せか（起き上がりのクリップを選ぶ：うつ伏せ＝Getup01_P、仰向け＝Getup02〜04_L）。</summary>
        public readonly bool FaceDown;

        public EnemyReaction(ReactionKind kind, string anim, float seconds, float push, bool faceDown)
        {
            Kind = kind;
            Anim = anim;
            Seconds = seconds;
            Push = push;
            FaceDown = faceDown;
        }
    }

    /// <summary>反応を選ぶための入力（1 回の被弾）。</summary>
    public readonly struct ReactionInput
    {
        public readonly HitShape Shape;
        /// <summary>強攻撃（△）・強い一撃（威力が高い）。大きくのけぞる・倒れ込む。</summary>
        public readonly bool Heavy;
        /// <summary>技（スキル・派生・無双乱舞）。吹き飛ぶ時に錐もみ・回転を混ぜる。</summary>
        public readonly bool Technique;
        /// <summary>吹き飛ばす一撃（締め・技の爆発）。</summary>
        public readonly bool Launch;
        /// <summary>お手玉・打ち上げ（真上へ）。</summary>
        public readonly bool Juggle;
        public readonly HitSide Side;
        /// <summary>この一撃で倒れる（HP が尽きた）。</summary>
        public readonly bool Dying;
        /// <summary>今、宙にいる（落ちる途中で倒れたら宙の死に方）。</summary>
        public readonly bool Airborne;
        /// <summary>同じ種類のモーションの中からどれを選ぶか（呼ぶ側が被弾ごとに 1 ずつ増やす＝続けて同じにならない）。</summary>
        public readonly int Roll;

        public ReactionInput(HitShape shape, bool heavy, bool technique, bool launch, bool juggle, HitSide side, bool dying, bool airborne, int roll)
        {
            Shape = shape;
            Heavy = heavy;
            Technique = technique;
            Launch = launch;
            Juggle = juggle;
            Side = side;
            Dying = dying;
            Airborne = airborne;
            Roll = roll;
        }
    }

    /// <summary>
    /// 人型の敵（雑魚の機械兵・機騎士）の被弾の反応を選ぶ（純粋関数）。2026-10-23 の研究室の指摘「ずっと同じ絵が続くとつまらない
    /// （敵のリアクションを変える）」への対応。今までは「左右ののけぞり」と「吹き飛ぶ」の 2 種類だけで、何を当てても同じ絵だった。
    ///
    /// 【何で選ぶか】一撃の形（<see cref="HitShape"/>：上段・横薙ぎ・突き・足払い・回転・衝撃波・電撃）× 強さ（通常／強攻撃・技／吹き飛ばし）
    ///  × 当たった向き（前後左右）。同じ種類の中では Roll で順に違うモーションを選ぶ（跳ね方 6 種・倒れ込み 5 種・死に方 2 種ずつ）。
    /// 【モーション】Frank Slash Pack のダメージ集（ReactionClipBuilder が上下と回転をポーズに焼き込んで取り出す）。
    ///  秒数と倒れた後の向き（仰向け／うつ伏せ）は実測（Tinker/Grunt/Measure Reaction Clips → Captures/reaction_clips.md）。
    /// 【使い方】受けた側の Model が Choose で選び、Kind に従って状態を変え、Anim を再生する。倒れたら GetUp で起き上がりを選ぶ。
    /// </summary>
    public static class EnemyReactions
    {
        public const string Prefix = "R_";

        /// <summary>クリップの長さ(秒)の実測。</summary>
        static readonly Dictionary<string, float> Lengths = new()
        {
            ["High_F"] = 0.5f, ["High_B"] = 0.5f, ["High_L"] = 0.5f, ["High_R"] = 0.5f,
            ["Mid_F"] = 0.67f, ["Mid_B"] = 0.67f, ["Mid_L"] = 0.67f, ["Mid_R"] = 0.67f,
            ["Low_L1"] = 0.43f, ["Low_L2"] = 0.83f, ["Low_R1"] = 0.43f, ["Low_R2"] = 0.83f,
            ["Strong_F1"] = 0.92f, ["Strong_F2"] = 1.1f, ["Strong_B1"] = 0.83f, ["Strong_B2"] = 1.0f,
            ["Strong_L_Head"] = 1f, ["Strong_L_Chest"] = 1f, ["Strong_L_Foot"] = 1f,
            ["Strong_R_Head"] = 1f, ["Strong_R_Chest"] = 1f, ["Strong_R_Foot"] = 1f,
            ["Sting_F"] = 1f, ["Sting_B"] = 1f, ["Sting_L"] = 1f, ["Sting_R"] = 1f,
            ["Air"] = 0.87f, ["Air_Spin"] = 1f, ["Air_Screw"] = 1.28f,
            ["Bound01"] = 1.4f, ["Bound02"] = 1.17f, ["Bound03"] = 1.17f, ["Bound04"] = 0.92f, ["Bound05"] = 0.92f, ["Bound06"] = 1.22f,
            ["KnockDown_01"] = 1.02f, ["KnockDown_02"] = 1.02f, ["KnockDown_03"] = 1.08f, ["KnockDown_04"] = 0.83f, ["KnockDown_05"] = 0.83f,
            ["Getup01_P"] = 1.42f, ["Getup02_L"] = 1.33f, ["Getup03_L"] = 1.25f, ["Getup04_L"] = 1f,
            ["High_StunDown"] = 1.83f, ["Mid_StunDown"] = 1.83f, ["Low_StunDown"] = 0.67f,
            ["WallBound"] = 0.7f, ["Wall_B"] = 1.17f, ["Wall_L"] = 1.17f, ["Wall_R"] = 1.38f,
            ["E-Shock_01"] = 4f, ["E-Shock_02"] = 3.1f,
            ["KO_High_1"] = 0.93f, ["KO_High_2"] = 0.97f, ["KO_Mid_1"] = 1f, ["KO_Mid_2"] = 1.45f, ["KO_Low_1"] = 2.08f, ["KO_Low_2"] = 1.17f,
            ["Stun01_start"] = 1.17f, ["Stun01_end"] = 0.83f, ["Stun02_start"] = 1.17f, ["Stun02_end"] = 1.25f, ["Stun03_start"] = 1.08f, ["Stun03_end"] = 0.83f,
        };

        /// <summary>倒れきった時うつ伏せになるクリップ（実測。ここに無い倒れ方は仰向け）。</summary>
        static readonly HashSet<string> EndsFaceDown = new()
        {
            "Air_Spin", "Bound02", "Bound03", "Bound04", "Bound05", "KnockDown_02", "KnockDown_04",
            "High_StunDown", "Mid_StunDown", "Low_StunDown", "WallBound", "KO_High_2", "KO_Mid_1", "KO_Mid_2", "KO_Low_2",
        };

        static readonly string[] Bounds = { "Bound01", "Bound02", "Bound03", "Bound04", "Bound05", "Bound06" };
        static readonly string[] KnockDowns = { "KnockDown_01", "KnockDown_02", "KnockDown_03", "KnockDown_04", "KnockDown_05" };
        static readonly string[] BackGetups = { "Getup02_L", "Getup03_L", "Getup04_L" };

        /// <summary>のけぞり・押し戻しの距離(m)。</summary>
        public const float LightPush = 1.2f, ThrustPush = 1.5f, HeavyPush = 2.2f, DeathPush = 0.9f;
        /// <summary>のけぞりはクリップの終わりまで待たず、この割合で動けるようにする（戻りの硬直を切ってテンポを保つ）。</summary>
        public const float FlinchCut = 0.75f;

        public static float Length(string clip) => Lengths.TryGetValue(clip, out float s) ? s : 1f;
        public static bool IsFaceDown(string clip) => EndsFaceDown.Contains(clip);

        static string Pick(string[] list, int roll) => list[Mod(roll, list.Length)];
        static int Mod(int a, int n) => ((a % n) + n) % n;

        /// <summary>
        /// 攻撃が来た側（受けた側から見て）。facing＝自分の向き、push＝押される向き（攻撃の向き）、fromLeft＝左から殴られたか。
        /// 押される向きが自分の後ろ向き（攻撃が正面から来た）なら前、前向きなら後ろ、それ以外は左右。
        /// </summary>
        public static HitSide ResolveSide(Vector3 facing, Vector3 push, bool fromLeft)
        {
            facing.y = 0f;
            push.y = 0f;
            if (facing.sqrMagnitude < 1e-4f || push.sqrMagnitude < 1e-4f) return fromLeft ? HitSide.Left : HitSide.Right;
            float d = Vector3.Dot(facing.normalized, push.normalized);
            if (d < -0.5f) return HitSide.Front;
            if (d > 0.5f) return HitSide.Back;
            return fromLeft ? HitSide.Left : HitSide.Right;
        }

        static string SideLetter(HitSide s) => s switch { HitSide.Front => "F", HitSide.Back => "B", HitSide.Left => "L", _ => "R" };

        public static EnemyReaction Choose(in ReactionInput x)
        {
            if (x.Dying) return Death(x);
            if (x.Shape == HitShape.Shock) return Shock(x.Roll);
            if (x.Launch) return LaunchOf(x);
            if (x.Heavy || x.Shape == HitShape.Kick || x.Shape == HitShape.ShieldBash) return Heavy(x); // 盾の一撃は蹴りと同じ大きなのけぞり（吹き飛ばさない）
            if (x.Shape == HitShape.Thrust) return Flinch("Sting_" + SideLetter(x.Side), ThrustPush);
            return Light(x);
        }

        static EnemyReaction Flinch(string clip, float push) =>
            new(ReactionKind.Flinch, Prefix + clip, Length(clip) * FlinchCut, push, false);

        static EnemyReaction Fall(string clip, float push) =>
            new(ReactionKind.Fall, Prefix + clip, Length(clip), push, IsFaceDown(clip));

        /// <summary>通常の一撃：上段・中段・下段 × 当たった向き。</summary>
        static EnemyReaction Light(in ReactionInput x)
        {
            if (x.Shape == HitShape.Low)
            {
                // 下段は左右のモーションしかない：前後から来たら Roll で左右を振り分ける。
                bool left = x.Side == HitSide.Left || (x.Side != HitSide.Right && Mod(x.Roll, 2) == 0);
                string clip = (left ? "Low_L" : "Low_R") + (Mod(x.Roll / 2, 2) + 1);
                return Flinch(clip, LightPush * 0.6f);
            }
            string band = x.Shape == HitShape.Overhead ? "High_" : "Mid_";
            return Flinch(band + SideLetter(x.Side), LightPush);
        }

        /// <summary>強い一撃（強攻撃・蹴り）：足元なら倒れ込む、上から叩きつけたら跳ねる、それ以外は大きくのけぞる。</summary>
        static EnemyReaction Heavy(in ReactionInput x)
        {
            if (x.Shape == HitShape.Low) return Fall(Pick(KnockDowns, x.Roll), HeavyPush * 0.5f);
            if (x.Shape == HitShape.Overhead && x.Technique) return Fall(Pick(Bounds, x.Roll), HeavyPush * 0.3f);
            if (x.Shape == HitShape.Thrust) return Flinch("Sting_" + SideLetter(x.Side), HeavyPush);
            switch (x.Side)
            {
                case HitSide.Front: return Flinch(Mod(x.Roll, 2) == 0 ? "Strong_F1" : "Strong_F2", HeavyPush);
                case HitSide.Back: return Flinch(Mod(x.Roll, 2) == 0 ? "Strong_B1" : "Strong_B2", HeavyPush);
            }
            string part = x.Shape == HitShape.Overhead ? "Head" : x.Shape == HitShape.Rising ? "Foot" : "Chest";
            return Flinch((x.Side == HitSide.Left ? "Strong_L_" : "Strong_R_") + part, HeavyPush);
        }

        /// <summary>吹き飛ばす一撃：打ち上げは真っすぐ、技の衝撃・回転斬りは回転か錐もみ。</summary>
        static EnemyReaction LaunchOf(in ReactionInput x)
        {
            string clip;
            if (x.Juggle || x.Shape == HitShape.Rising) clip = "Air";
            else if (x.Shape == HitShape.Spin) clip = "Air_Spin";
            else if (x.Shape == HitShape.Blast || x.Technique) clip = Mod(x.Roll, 2) == 0 ? "Air_Screw" : "Air_Spin";
            else clip = "Air";
            return new EnemyReaction(ReactionKind.Launch, Prefix + clip, Length(clip), 0f, IsFaceDown(clip));
        }

        static EnemyReaction Shock(int roll)
        {
            string clip = Mod(roll, 2) == 0 ? "E-Shock_01" : "E-Shock_02";
            return new EnemyReaction(ReactionKind.Shock, Prefix + clip, 1.1f, 0.3f, false);
        }

        /// <summary>倒れる：宙にいる・吹き飛ばす一撃・衝撃波・回転斬りなら宙の死に方、それ以外は上段・中段・下段で崩れ方を変える。</summary>
        static EnemyReaction Death(in ReactionInput x)
        {
            if (x.Airborne || x.Launch || x.Shape == HitShape.Blast || x.Shape == HitShape.Spin)
            {
                var air = LaunchOf(x);
                return new EnemyReaction(ReactionKind.Death, air.Anim, air.Seconds, 0f, air.FaceDown);
            }
            string band = x.Shape switch
            {
                HitShape.Low => "KO_Low_",
                HitShape.Overhead => "KO_High_",
                _ => "KO_Mid_",
            };
            string clip = band + (Mod(x.Roll, 2) + 1);
            return new EnemyReaction(ReactionKind.Death, Prefix + clip, Length(clip), DeathPush, IsFaceDown(clip));
        }

        /// <summary>
        /// 壁・柱に叩きつけられた（吹き飛ぶ途中・大きくのけぞる途中で壁にぶつかった）。宙にいれば壁に当たって前へ崩れ落ちる、
        /// 立っていれば背中・横を壁に打ちつけて崩れる（壁のある側＝押されていた向き）。
        /// </summary>
        public static EnemyReaction Wall(bool airborne, Vector3 facing, Vector3 push)
        {
            if (airborne) return Fall("WallBound", 0f);
            facing.y = 0f;
            push.y = 0f;
            string clip = "Wall_B";
            if (facing.sqrMagnitude > 1e-4f && push.sqrMagnitude > 1e-4f)
            {
                Vector3 f = facing.normalized;
                Vector3 p = push.normalized;
                float side = Vector3.Dot(Vector3.Cross(Vector3.up, f), p); // 右へ押されているか
                if (Vector3.Dot(f, p) > -0.5f && Mathf.Abs(side) > 0.5f) clip = side > 0f ? "Wall_R" : "Wall_L";
            }
            return Fall(clip, 0f);
        }

        /// <summary>崩れ落ちる（体幹を崩された・大盾ごと崩された重い相手）：うつ伏せに倒れる。</summary>
        public static EnemyReaction StunDown(HitShape shape)
        {
            string clip = shape == HitShape.Low ? "Low_StunDown" : shape == HitShape.Overhead ? "High_StunDown" : "Mid_StunDown";
            return Fall(clip, HeavyPush * 0.3f);
        }

        /// <summary>よろめき（盾を崩された）：始め → ふらつき（ループ）→ 立て直し の 3 本を Roll で選んだ 1 組。</summary>
        public static (string start, string loop, string end) Stagger(int roll)
        {
            string n = "Stun0" + (Mod(roll, 3) + 1);
            return (Prefix + n + "_start", Prefix + n + "_loop", Prefix + n + "_end");
        }

        /// <summary>起き上がり：うつ伏せは手をついて、仰向けは 3 種から。秒数も返す。</summary>
        public static (string anim, float seconds) GetUp(bool faceDown, int roll)
        {
            string clip = faceDown ? "Getup01_P" : Pick(BackGetups, roll);
            return (Prefix + clip, Length(clip));
        }

        /// <summary>立て直しのクリップの秒数（よろめきの終わり）。</summary>
        public static float StaggerEndSeconds(string endAnim) =>
            Length(endAnim.StartsWith(Prefix) ? endAnim.Substring(Prefix.Length) : endAnim);
    }
    /// <summary>
    /// 撃破で宙へ飛ぶ死に方（Air_Spin / Air_Screw は回転がポーズに焼き込み済み）の「飛ぶ量」と「回転か崩れ落ちかの選択」。純粋関数（テスト用）。
    /// 回転の死に方は実際に飛んで初めて成り立つ：水平に進まないとその場で回るだけに見える（壁際・向きが空のまま・壁で水平が削られた時）。
    /// 飛べない時は普通の崩れ落ち（KO_*）にする。
    /// </summary>
    public static class DeathFlight
    {
        /// <summary>回転の死に方の水平の速さの下限(m/s)。滞空 0.6 秒前後で 4m 以上進む。</summary>
        public const float MinHorizontalSpeed = 7f;
        /// <summary>回転の死に方の上向きの速さの下限(m/s)。</summary>
        public const float MinUpSpeed = 5f;
        /// <summary>飛ぶ向きの先に、これだけ（m）の空きが無ければ回転せず崩れ落ちる（壁際）。</summary>
        public const float MinClearance = 3f;
        /// <summary>壁で削られた後の水平の速さがこれ未満なら回転せず崩れ落ちる(m/s)。</summary>
        public const float MinClippedSpeed = 3.5f;

        /// <summary>水平の速さを下限で持ち上げる。</summary>
        public static float HorizontalSpeed(float configured) => Mathf.Max(configured, MinHorizontalSpeed);

        /// <summary>上向きの速さを下限で持ち上げる。</summary>
        public static float UpSpeed(float configured) => Mathf.Max(configured, MinUpSpeed);

        /// <summary>
        /// 回転して飛ぶか。horizontalSpeed＝壁で削られた後に残る水平の速さ、clearance＝飛ぶ向きの壁までの空き(m、無限大＝壁なし)。
        /// </summary>
        public static bool ShouldSpin(float horizontalSpeed, float clearance) =>
            horizontalSpeed >= MinClippedSpeed && clearance >= MinClearance;

        /// <summary>
        /// 飛ぶ向き：一撃の向きが空なら、フォールバック（攻撃者→自分の水平）、それも空なら自分の向きの後ろ。水平に正規化して返す（空にはならない）。
        /// </summary>
        public static Vector3 ResolveDirection(Vector3 direction, Vector3 fallbackAway, Vector3 facing)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude > 1e-4f) return direction.normalized;
            fallbackAway.y = 0f;
            if (fallbackAway.sqrMagnitude > 1e-4f) return fallbackAway.normalized;
            facing.y = 0f;
            return facing.sqrMagnitude > 1e-4f ? -facing.normalized : Vector3.back;
        }
    }
}

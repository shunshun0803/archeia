using System;
using TinkerTinker.Combat;
using TinkerTinker.Perks;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>スキルの一撃の当たる形。</summary>
    public enum SkillShape
    {
        Circle, // キャラの前方 Offset(m) を中心にした円（全周）
        Fan,    // キャラから前方への扇形
        Wave,   // 飛ぶ斬撃（前へ飛びながら通り道の相手を斬る）
    }

    /// <summary>
    /// スキルの一撃 1 回分の定義。クリップ進捗 Time を越えたフレームに 1 回だけ出る。
    /// 【なぜ進捗で決めるか】攻撃の当たり区間と同じく、ThirdParty の FBX に Animation Event を足さずに済み、
    /// 再生速度（SkillSpeed）を変えても当たるタイミングがモーションとずれないため。
    /// Time の値はモーションを実測して「剣先が最も速い／地面に届く」進捗に合わせてある。
    /// </summary>
    [Serializable]
    public struct SkillStrike
    {
        [Tooltip("この進捗(0..1)を越えたフレームに出る")]
        public float Time;
        public SkillShape Shape;
        [Tooltip("Circle の中心をキャラの前方へずらす距離(m)")]
        public float Offset;
        [Tooltip("半径(m)。Wave では斬撃の幅の半分")]
        public float Radius;
        [Tooltip("Fan の左右の角度(度)")]
        public float HalfAngle;
        public float Damage;
        [Tooltip("雑魚を吹き飛ばすか")]
        public bool Launch;
        [Tooltip("お手玉：空中の雑魚を浮かせ直す。Launch と一緒なら真上へ打ち上げる（昇竜斬→空中コンボ）")]
        public bool Juggle;
        [Tooltip("Wave の速さ(m/s)と飛距離(m)")]
        public float WaveSpeed;
        public float WaveDistance;
        [Header("演出")]
        public SkillFxKind Fx;
        [Tooltip("カメラの揺れ（おおよそ揺れ幅 m）")]
        public float Shake;

        public static SkillStrike Circle(float time, float offset, float radius, float damage, bool launch, SkillFxKind fx, float shake) =>
            new SkillStrike { Time = time, Shape = SkillShape.Circle, Offset = offset, Radius = radius, HalfAngle = 180f, Damage = damage, Launch = launch, Fx = fx, Shake = shake };

        public static SkillStrike Fan(float time, float radius, float halfAngle, float damage, bool launch, SkillFxKind fx, float shake) =>
            new SkillStrike { Time = time, Shape = SkillShape.Fan, Radius = radius, HalfAngle = halfAngle, Damage = damage, Launch = launch, Fx = fx, Shake = shake };

        public static SkillStrike Wave(float time, float halfWidth, float speed, float distance, float damage, SkillFxKind fx, float shake) =>
            new SkillStrike { Time = time, Shape = SkillShape.Wave, Radius = halfWidth, WaveSpeed = speed, WaveDistance = distance, Damage = damage, Launch = true, Fx = fx, Shake = shake };

        /// <summary>お手玉の一撃にしたコピー（真上へ打ち上げる／空中の相手を浮かせ直す）。</summary>
        public readonly SkillStrike Juggling()
        {
            var s = this;
            s.Juggle = true;
            return s;
        }

        /// <summary>前フレームの進捗 prev から今の進捗 now の間に Time を越えたか（越えたフレームに 1 回だけ true）。</summary>
        public readonly bool CrossedBetween(float prev, float now) => prev < Time && now >= Time;
    }

    /// <summary>
    /// スキル 3 つと無双乱舞の技データ（Inspector で調整）。
    ///
    /// 【技の性格（Frank Sword2 のスキルを実測して決めた。モーションは Animator の Skill1〜4）】
    ///  ・Skill1「地裂斬」   ：Skill04。回り込みながら踏み込み、0.52 で低く大振り → 前方の地面から衝撃波。
    ///  ・Skill2「天翔斬」   ：Skill02_cine。跳び上がって 0.45 で地面まで斬り下ろす → 前へ飛ぶ斬撃（通り道の全員を斬る）。
    ///  ・Skill3「飛燕剣舞」 ：Skill07。跳びながらの回転斬りを連続で当て、0.48 の叩きつけで吹き飛ばす。
    ///  ・無双乱舞（Skill4） ：Skill01_cine。光の柱から周囲を連続で斬り、締めに特大の衝撃波。
    /// </summary>
    [Serializable]
    public sealed class PlayerSkillMoveset
    {
        public SkillStrike[] Skill1;
        public SkillStrike[] Skill2;
        public SkillStrike[] Skill3;
        [Tooltip("無双乱舞")]
        public SkillStrike[] Ultimate;

        [Header("特殊攻撃の枠（旧・派生攻撃。C5＝初期の強化特殊攻撃ランドクラッシュ、C2＝天空の特殊攻撃ライジングエッジ、C1＝天空の強化特殊攻撃スカイフォール）。空なら既定の技")]
        public SkillStrike[] Charge1;
        public SkillStrike[] Charge2;
        public SkillStrike[] Charge3;
        public SkillStrike[] Charge4;
        public SkillStrike[] Charge5;
        [Tooltip("C6＝残光の特殊攻撃シャドウスラスト（通り道の連続判定は PlayerPresenter.Afterglow が別に持つ。ここは締めの一閃）")]
        public SkillStrike[] Charge6;
        [Tooltip("C7＝残光の強化特殊攻撃ミラージュ（刀 S3_Skill01）")]
        public SkillStrike[] Charge7;
        [Tooltip("C8＝氷の特殊攻撃フロストエッジ（C3 スピンエッジと同じクリップ。当たりに冷え 50）")]
        public SkillStrike[] Charge8;
        [Tooltip("C9＝氷の強化特殊攻撃フロストブルーム（C4 ワールウィンドと同じクリップ。当たった全員に冷え 100、最後の一撃で凍った敵を砕く）")]
        public SkillStrike[] Charge9;
        [Tooltip("C10＝灯の精の特殊攻撃ウィスプショット（Sword2 Attack09。剣先の最速 0.47 の小さな斬り。精の扇は PlayerPresenter.Wisp が同じ進捗で放つ）")]
        public SkillStrike[] Charge10;
        [Tooltip("C11＝灯の精の強化特殊攻撃ウィスプレギオン（剣盾 Combo06_All。剣先の山 0.16/0.39/0.67。精の突撃は同じ進捗で PlayerPresenter.Wisp が出す）")]
        public SkillStrike[] Charge11;
        [Tooltip("C12＝狂戦士の特殊攻撃ブラッドラッシュ（ARPG Samurai Attack_Heavy2。手の最速 35m/s の約 1.5 回転。ダメージはここの値の 2 倍が実際に入る＝PerkEffects/BerserkCost）")]
        public SkillStrike[] Charge12;
        [Tooltip("C13＝狂戦士の強化特殊攻撃ラストフューリー（Frank 刀 S1_Skill02。離陸の回転 0.38・着地の回転斬り 0.58。当たった敵 1 体ごとに最大 HP の 3% 回復）")]
        public SkillStrike[] Charge13;
        [Tooltip("C14＝雷の特殊攻撃サンダースラスト（Sword2 Skill05。踏み込む突き 0.48。当たった敵に帯電 +60 は PlayerPresenter.Thunder）")]
        public SkillStrike[] Charge14;
        [Tooltip("C15＝雷の強化特殊攻撃サンダーサークル（Sword2 Attack11。剣を掲げて 0.34〜0.41 に振り下ろす。落雷の雨 6 本は PlayerPresenter.Thunder が約 1.2 秒かけて降らせる）")]
        public SkillStrike[] Charge15;
        [Tooltip("C16＝炎の特殊攻撃 ブレイズスラッシュ（Frank 剣盾 Attack06。頭上から 0.39 に斬り下ろす。前の地面に炎の線を残すのは PlayerPresenter.Fire）")]
        public SkillStrike[] Charge16;
        [Tooltip("C17＝炎の強化特殊攻撃 火柱（Frank 剣盾 Skill05。0.54 に地面すれすれを突き 0.58 に斬り上げ。突いた所に火柱＝PlayerPresenter.Fire）")]
        public SkillStrike[] Charge17;
        public SkillStrike[] Charge18;
        public SkillStrike[] Charge19;

        public SkillStrike[] Get(int index)
        {
            switch (index)
            {
                case 1: return Skill1;
                case 2: return Skill2;
                case 3: return Skill3;
                case PlayerModel.UltimateSkillIndex: return Ultimate;
                case PlayerModel.ChargeIndexBase + 1: return OrDefault(Charge1, 1);
                case PlayerModel.ChargeIndexBase + 2: return OrDefault(Charge2, 2);
                case PlayerModel.ChargeIndexBase + 3: return OrDefault(Charge3, 3);
                case PlayerModel.ChargeIndexBase + 4: return OrDefault(Charge4, 4);
                case PlayerModel.ChargeIndexBase + 5: return OrDefault(Charge5, 5);
                case PlayerModel.ChargeIndexBase + 6: return OrDefault(Charge6, 6);
                case PlayerModel.ChargeIndexBase + 7: return OrDefault(Charge7, 7);
                case PlayerModel.ChargeIndexBase + 8: return OrDefault(Charge8, 8);
                case PlayerModel.ChargeIndexBase + 9: return OrDefault(Charge9, 9);
                case PlayerModel.ChargeIndexBase + 10: return OrDefault(Charge10, 10);
                case PlayerModel.ChargeIndexBase + 11: return OrDefault(Charge11, 11);
                case PlayerModel.ChargeIndexBase + 12: return OrDefault(Charge12, 12);
                case PlayerModel.ChargeIndexBase + 13: return OrDefault(Charge13, 13);
                case PlayerModel.ChargeIndexBase + 14: return OrDefault(Charge14, 14);
                case PlayerModel.ChargeIndexBase + 15: return OrDefault(Charge15, 15);
                case PlayerModel.ChargeIndexBase + 16: return OrDefault(Charge16, 16);
                case PlayerModel.ChargeIndexBase + 17: return OrDefault(Charge17, 17);
                case SpecialSets.ShieldChargeSkillIndex: return OrDefault(Charge18, 18);
                case SpecialSets.SteadfastSkillIndex: return OrDefault(Charge19, 19);
                default: return Array.Empty<SkillStrike>();
            }
        }

        /// <summary>シーンに保存済みの技データに後から足した欄は空で読み込まれるので、空なら既定の技を使う。</summary>
        static SkillStrike[] OrDefault(SkillStrike[] strikes, int charge)
        {
            if (strikes != null && strikes.Length > 0) return strikes;
            return DefaultCharges[charge - 1];
        }

        /// <summary>
        /// 派生攻撃の既定の一撃（Frank Sword2 のクリップを手の速さの山・体の移動・回転で実測して決めた）。
        ///  C1「スカイフォール」：天空の強化特殊攻撃（Combo08_All。打ち上げ → 空中の連撃 → 叩き落とし）。
        ///  C2「昇竜斬」   ：Combo08_2。2.2m 跳び上がりながら 0.25・0.40 で斬り上げ（真上へ打ち上げ＝お手玉。□ で空中コンボへ）。
        ///  C3「スピンエッジ」   ：Frank 剣盾 Attack04（2026-11-16 試遊 5 で差し替え）。回りながら跳び、0.43〜0.47 に大きく斬り下ろし＋吹き飛ばし。
        ///  C4「ワールウィンド」 ：Frank 剣盾 Skill02。回転 → 溜め → 0.51 に前方の大きな薙ぎ（吹き飛ばし）→ 戻しの薙ぎ。
        ///  C5「ランドクラッシュ」：Frank 剣盾 Skill03。跳び上がって 0.585 に叩きつけ、前方の大衝撃波＋吹き飛ばし。
        /// </summary>
        public static readonly SkillStrike[][] DefaultCharges =
        {
            // C1「スカイフォール」＝天空の強化特殊攻撃（Frank Sword2 Combo08_All、2.33 秒）。手の速さの実測（手を上げて 0.87m が基準）：
            // 0.10 に低い横薙ぎ（23m/s）→ 0.26 に斬り上げ（27m/s、ここから体が跳び上がり、頂点で腰が +2.6m）→ 0.34・0.37 に空中の斬り上げ 2 発（23m/s、手が高さ 2.5〜3.3m）→
            // 0.40 頂点で剣を掲げる → 0.53〜0.54 に地面まで叩き落とす（最大 76m/s、手が高さ 2.4m → 0.4m）。
            // 打ち上げ（0.26）から空中の 2 発は浮かせ直し（お手玉）、締めの叩き落としは前方 2.4m を中心に半径 6m の衝撃波＋吹き飛ばし。合計 79。
            new[]
            {
                SkillStrike.Fan(0.10f, 3.5f, 90f, 6f, false, SkillFxKind.None, 0f),
                SkillStrike.Fan(0.26f, 4f, 100f, 10f, false, SkillFxKind.SlashFan, 0.2f).Juggling(),
                SkillStrike.Fan(0.34f, 4.2f, 110f, 9f, false, SkillFxKind.SlashFan, 0.15f).Juggling(),
                SkillStrike.Fan(0.37f, 4.2f, 110f, 8f, false, SkillFxKind.None, 0f).Juggling(),
                SkillStrike.Circle(0.54f, 2.4f, 6f, 40f, true, SkillFxKind.Shockwave, 0.5f),
                SkillStrike.Fan(0.58f, 4.5f, 120f, 6f, false, SkillFxKind.None, 0f),
            },
            new[]
            {
                // 飛翔の通常特殊「ライジングエッジ」：周囲 5.2m の敵をごっそり真上へ打ち上げて空中コンボへつなげる。
                SkillStrike.Circle(0.25f, 0.8f, 5.2f, 14f, true, SkillFxKind.SlashFan, 0.2f).Juggling(),
                SkillStrike.Circle(0.40f, 1.0f, 5.2f, 12f, true, SkillFxKind.Spin, 0.2f).Juggling(),
            },
            // C3「スピンエッジ」＝Frank 剣盾 Attack04（1.5 秒、約 600° 回りながら 0.9m 跳ぶ）。剣先の速さ：0.02〜0.07 に素早い一閃（27m/s）、
            // 0.12〜0.22 は回りながら上昇（13m/s、高さ 0.8→1.9m）、0.40〜0.50 に大きく斬り下ろす（最大 108m/s、先端が高さ 2.4→1.0m）。
            // 前半 2 つはお手玉（空中の雑魚を浮かせ直す）、締めは吹き飛ばし。合計 40。
            new[]
            {
                SkillStrike.Fan(0.03f, 3.5f, 100f, 7f, false, SkillFxKind.None, 0f).Juggling(),
                SkillStrike.Circle(0.17f, 0f, 3.8f, 7f, false, SkillFxKind.Spin, 0f).Juggling(),
                SkillStrike.Fan(0.43f, 4.2f, 110f, 8f, false, SkillFxKind.SlashFan, 0.1f),
                SkillStrike.Circle(0.47f, 0.5f, 4.5f, 18f, true, SkillFxKind.Spin, 0.25f),
            },
            // C4「ワールウィンド」＝Frank 剣盾 Skill02（2.67 秒、約 470° の回転）。0.00〜0.17 に剣を体に引きつけて回る（10〜12m/s、先端は体から 0.8m）→
            // 0.20〜0.48 は溜め → 0.50〜0.54 に前へ大きく薙ぐ（最大 112m/s、先端が体から 2.0→4.0m）→ 0.65〜0.75 に戻しの薙ぎ（15m/s）。合計 42。
            new[]
            {
                SkillStrike.Circle(0.07f, 0f, 3.8f, 6f, false, SkillFxKind.Spin, 0f),
                SkillStrike.Circle(0.14f, 0f, 3.8f, 6f, false, SkillFxKind.None, 0f),
                SkillStrike.Fan(0.51f, 5.5f, 100f, 22f, true, SkillFxKind.SlashFan, 0.3f),
                SkillStrike.Circle(0.69f, 0.5f, 4.5f, 8f, false, SkillFxKind.Spin, 0.1f),
            },
            // C5「ランドクラッシュ」＝Frank 剣盾 Skill03（2.75 秒、1.3m 跳ぶ）。0.04〜0.15 に構え直しの斬り（12m/s）→ 0.35〜0.45 に跳び上がり（剣先が高さ 3.1m へ）→
            // 0.575〜0.62 に叩きつけ（119〜150m/s、先端が体から 3.9m・高さ 0.2m）。叩きつけに前方の大衝撃波、合計 66。
            new[]
            {
                SkillStrike.Fan(0.10f, 3.5f, 70f, 8f, false, SkillFxKind.None, 0f),
                SkillStrike.Fan(0.41f, 3.8f, 90f, 8f, false, SkillFxKind.SlashFan, 0f),
                SkillStrike.Circle(0.585f, 3.0f, 6.5f, 44f, true, SkillFxKind.Shockwave, 0.5f),
                SkillStrike.Fan(0.62f, 5f, 120f, 6f, false, SkillFxKind.None, 0f),
            },
            // C6「シャドウスラスト」＝残光の特殊攻撃（Frank Sword2 の Running_Attack01_RootMotion、ダッシュ攻撃と同じクリップ。約 7m 駆け抜ける）。
            // 通り道の相手は PlayerPresenter.Afterglow の連続判定（1 回ずつ）が斬るので、ここは駆け抜けた先の締めの一閃（進捗 0.62 の 2 振り目、手 14.7m/s）だけ。
            new[]
            {
                SkillStrike.Fan(PerkEffects.ShadowThrustFinishAt, PerkEffects.ShadowThrustFinishRadius, 120f, PerkEffects.ShadowThrustFinishDamage, false, SkillFxKind.SlashFan, 0.2f),
            },
            // C7「ミラージュ」＝残光の強化特殊攻撃（Frank 刀 S3_Skill01、2.08 秒）。実測（右手・腰）：0.00〜0.60 は腰を落とした居合の構え（手は 0.5m/s 未満）→
            // 0.62 に踏み込み（手 41m/s・腰が 0.7m→1.6m 前へ）の一閃 → 0.74〜0.84 に横へ薙ぐ 2 振り目（手 9〜11m/s）→ 腰は合計 1.9m 前へ出て 0.9 で止まる。
            // 一閃（広い扇）→ 薙ぎ → 締め（前方の円・吹き飛ばし）。合計 約 60。分身は同じ一撃を 0.15 秒・0.3 秒遅れで 40% の威力でなぞる（PlayerPresenter.Afterglow）。
            new[]
            {
                SkillStrike.Fan(0.62f, 4.2f, 120f, 20f, false, SkillFxKind.SlashFan, 0.2f),
                SkillStrike.Fan(0.77f, 4.5f, 140f, 14f, false, SkillFxKind.SlashFan, 0.15f),
                SkillStrike.Circle(0.81f, 1.0f, 4.5f, 26f, true, SkillFxKind.Spin, 0.3f),
            },
            // C8「フロストエッジ」＝氷の特殊攻撃。クリップ・タイミングは C3 スピンエッジと同じ（0.03 一閃・0.17 回り斬り・0.43/0.47 斬り下ろし）。
            // 当たりごとに冷え 50（2 回当たれば凍る。冷えは PlayerPresenter.Frost が付ける）。凍った相手は動かないので締めの吹き飛ばしは付けない
            // （吹き飛ばすと凍った体が宙で固まる）。ダメージは C3 より少し軽い（凍結の 1.3 倍・砕けの破片で伸びる分）。合計 33。
            new[]
            {
                SkillStrike.Fan(0.03f, 3.5f, 100f, 6f, false, SkillFxKind.None, 0f),
                SkillStrike.Circle(0.17f, 0f, 3.8f, 6f, false, SkillFxKind.Spin, 0f),
                SkillStrike.Fan(0.43f, 4.2f, 110f, 8f, false, SkillFxKind.SlashFan, 0.1f),
                SkillStrike.Circle(0.47f, 0.5f, 4.5f, 13f, false, SkillFxKind.Spin, 0.25f),
            },
            // C9「フロストブルーム」＝氷の強化特殊攻撃。クリップ・タイミングは C4 ワールウィンドと同じ（0.07/0.14 回転 → 0.51 前方の薙ぎ → 0.69 戻しの薙ぎ）。
            // どの当たりにも冷え 100＝当たった全員が即凍る（凍結中は 1.3 倍）。0.69 の最後の一撃は「砕く」＝範囲内の凍った敵を全部砕く
            // （PlayerPresenter.Frost の FrostBloomShatter。この一撃自体のダメージは小さい）。吹き飛ばしは無し（凍った体が宙で固まらないように）。
            new[]
            {
                SkillStrike.Circle(0.07f, 0f, 3.8f, 6f, false, SkillFxKind.Spin, 0f),
                SkillStrike.Circle(0.14f, 0f, 3.8f, 6f, false, SkillFxKind.None, 0f),
                SkillStrike.Fan(0.51f, 5.5f, 100f, 18f, false, SkillFxKind.SlashFan, 0.3f),
                SkillStrike.Circle(0.69f, 0.5f, 4.5f, 8f, false, SkillFxKind.Spin, 0.35f),
            },
            // C10「ウィスプショット」＝灯の精の特殊攻撃（Sword2 Attack09 1.42 秒）。剣先は 0.34〜0.40 で頭上へ掲げ（頂点 2.7m）、0.46〜0.50 に最速 87m/s で振り下ろす。
            // 剣そのものの一撃は小さな扇（精の扇が主役）。精が全員 前へ飛ぶのは PlayerPresenter.Wisp が進捗 0.47 に出す。
            new[]
            {
                SkillStrike.Fan(0.47f, 3.5f, 90f, 7f, false, SkillFxKind.SlashFan, 0.15f),
            },
            // C11「ウィスプレギオン」＝灯の精の強化特殊攻撃（剣盾 Combo06_All 2.95 秒）。剣先の山を実測：0.16（95m/s）・0.39（88m/s）・0.67（81m/s）の 3 連。
            // 一撃ごとに精が全員 突撃する（PlayerPresenter.Wisp が ExecuteStrike と同じ瞬間に WispLegionVolley）。最後の一撃は吹き飛ばし。
            new[]
            {
                SkillStrike.Fan(0.16f, 3.8f, 110f, 9f, false, SkillFxKind.SlashFan, 0.1f),
                SkillStrike.Fan(0.39f, 3.8f, 110f, 9f, false, SkillFxKind.SlashFan, 0.1f),
                SkillStrike.Circle(0.67f, 0.5f, 4.5f, 14f, true, SkillFxKind.Spin, 0.3f),
            },
            // C12「ブラッドラッシュ」＝狂戦士の特殊攻撃（ARPG Samurai Attack_Heavy2 1.13 秒、約 547° 回りながら 2.1m 踏み込む）。手の速さの実測：
            // 0.00〜0.34 は構え（5〜8m/s、腰が前へ進む）→ 0.36〜0.40 に最速 35m/s で回転斬り（手の高さが 0.7→1.6m）→ 0.42 以降は 11m/s 以下の戻り。
            // 回転の走り出し（0.37）と振り抜き（0.41＝吹き飛ばし）の 2 撃。ここの合計 32 を、PlayerPresenter.Berserk が 2 倍（BloodRushDamageScale）にして当てる。
            new[]
            {
                SkillStrike.Circle(0.37f, 0.6f, 4.0f, 14f, false, SkillFxKind.Spin, 0.2f),
                SkillStrike.Circle(0.41f, 0.8f, 4.5f, 18f, true, SkillFxKind.Spin, 0.35f),
            },
            // C13「ラストフューリー」＝狂戦士の強化特殊攻撃（Frank 刀 S1_Skill02 2.58 秒、腰が 0.9m→2.3m まで跳び上がり 0.58 に着地して回転斬り）。手の速さの実測：
            // 0.34〜0.40 に離陸の回転（最大 23m/s、腰の回転 -2300°/秒）→ 0.42〜0.54 は滞空（手 2〜4m/s）→ 0.57〜0.59 に着地の回転斬り（最大 45m/s、回転 -2300°/秒）。
            // 離陸の小さな回転・着地の前方の斬り・着地の大きな回転斬り（吹き飛ばし）。当たった敵 1 体ごとに最大 HP の 3% 回復（1 回 30% まで）、技の最中は無敵。合計 約 34。
            new[]
            {
                SkillStrike.Circle(0.38f, 0f, 3.8f, 8f, false, SkillFxKind.Spin, 0.15f),
                SkillStrike.Fan(0.57f, 4.5f, 140f, 8f, false, SkillFxKind.SlashFan, 0.15f),
                SkillStrike.Circle(0.585f, 1.0f, 5.0f, 18f, true, SkillFxKind.Shockwave, 0.4f),
            },
            // C14「サンダースラスト」＝雷の特殊攻撃（Sword2 Skill05 2.22 秒）。手の速さの実測（キャラ前方 z・速さ）：0.00〜0.40 は構え（手 z -0.4〜0.2・速さ 7m/s 以下）→
            // 0.475 に手が z 1.9 まで飛び出し（最速 32m/s、腰も 1.7m 前へ）→ 0.50 に z 2.9m（先端が最も遠い）→ 0.675〜0.70 に引く（19m/s）。ルートモーションは前へ約 1m・横ゆれなし。
            // 突きは 1 回なので細い前方の扇 1 つ。吹き飛ばさない＝敵が留まって帯電（+60）が落雷・連鎖につながる。ダメージは小さく主役は帯電（22）。
            new[]
            {
                SkillStrike.Fan(0.48f, 4.2f, 40f, 22f, false, SkillFxKind.SlashFan, 0.25f),
            },
            // C15「サンダーサークル」＝雷の強化特殊攻撃（Sword2 Attack11 1.33 秒）。手の速さの実測：0.22〜0.34 に頭上へ掲げ（高さ 1.2→2.4m）、
            // 0.38〜0.41 に前へ振り下ろす（z 0.8→1.4・最速 20m/s）、0.44 以降は保持→戻り。剣そのものの一撃は小さな扇と足元の衝撃（合計 約 20）。
            // 主役は落雷の雨（周り 6m に 6 本・約 1.2 秒。PlayerPresenter.Thunder が技の始まりから時刻表で降らせる）。技の最中は無敵。
            new[]
            {
                SkillStrike.Fan(0.38f, 4.0f, 90f, 8f, false, SkillFxKind.SlashFan, 0.15f),
                SkillStrike.Circle(0.42f, 1.4f, 3.2f, 12f, true, SkillFxKind.Shockwave, 0.35f),
            },
            // C16「紅蓮三連波」＝業火の通常特殊（Frank 剣盾 Attack04 正面踏み込み大薙ぎ）。0.43 の大振りで正面 3 方向へ貫通火炎波を一斉発射。
            new[]
            {
                SkillStrike.Fan(0.43f, 5.5f, 110f, 22f, false, SkillFxKind.SlashFan, 0.3f),
            },
            // C17「業火連爆」＝業火の強化特殊（Frank 剣盾 Skill03 跳び上がり→地面叩きつけ）。0.585 の叩きつけで周囲 5 連火柱＋7.5m 大炎爆。
            new[]
            {
                SkillStrike.Fan(0.41f, 4.0f, 90f, 12f, false, SkillFxKind.SlashFan, 0.1f),
                SkillStrike.Circle(0.585f, 2.5f, 6.5f, 36f, true, SkillFxKind.Shockwave, 0.5f),
            },
            // 鋼：シールドチャージ（Frank 剣盾 ShieldSkill01。盾の位置は進捗 0.40→1.0m・0.45→1.9m・0.50→2.7m・0.55→3.6m・0.60→4.2m・0.70→5.3m と前へ進む実測）。
            // 突進の間 0.44/0.52/0.60 に前方の相手へ盾の一撃（体勢を 3 倍削る＝ApplyHit の PoiseScale）、0.71 の打ち当てで吹き飛ばす。ルートモーションは等倍で約 4m（実測）。
            new[]
            {
                SkillStrike.Fan(PerkEffects.ShieldChargeStrikeAt, PerkEffects.ShieldChargeHitRadius, 70f, 6f, false, SkillFxKind.None, 0f),
                SkillStrike.Fan(0.52f, PerkEffects.ShieldChargeHitRadius, 70f, 6f, false, SkillFxKind.None, 0f),
                SkillStrike.Fan(0.60f, PerkEffects.ShieldChargeHitRadius, 70f, 6f, false, SkillFxKind.None, 0f),
                SkillStrike.Fan(0.71f, PerkEffects.ShieldChargeHitRadius + 0.5f, 80f, 12f, true, SkillFxKind.Shockwave, 0.4f),
            },
            // 鋼：不動の構え（構え 1.8 秒＋ShieldAttack02。反撃の盾の最速は進捗 0.74）。威力は PlayerPresenter.Steel が「受けた数 × 20」に差し替える（ここは 0）。
            new[]
            {
                SkillStrike.Circle(PerkEffects.SteadfastStrikeAt, 0f, PerkEffects.SteadfastCounterRadius, 0f, true, SkillFxKind.Shockwave, 0.6f),
            },
        };

        public static PlayerSkillMoveset CreateDefault() => new PlayerSkillMoveset
        {
            // 【Frank Sword2 のスキルを実測したタイミング】剣を手に持たせた状態で剣先の速さの山と高さを測った。
            Skill1 = new[]
            {
                // Skill04：回り込みながら踏み込み（0.3 前後）、0.48〜0.57 で低く大振り → 前方の地面に衝撃波。
                SkillStrike.Fan(0.30f, 3f, 180f, 8f, false, SkillFxKind.Spin, 0f),
                SkillStrike.Circle(0.52f, 2.2f, 4.5f, 25f, true, SkillFxKind.Shockwave, 0.45f),
            },
            Skill2 = new[]
            {
                // Skill02_cine：跳び上がりながら斬り上げ（0.10）、2.7m の高さから 0.42〜0.47 で地面まで斬り下ろす → 飛ぶ斬撃。
                SkillStrike.Fan(0.12f, 3f, 80f, 10f, false, SkillFxKind.None, 0f),
                SkillStrike.Circle(0.45f, 1.2f, 3f, 15f, true, SkillFxKind.Shockwave, 0.3f),
                SkillStrike.Wave(0.46f, 2.2f, 30f, 16f, 30f, SkillFxKind.SlashWave, 0.35f),
            },
            Skill3 = new[]
            {
                // Skill07：跳びながら 4 回転以上（0.23〜0.43 に連続の振り）→ 0.43〜0.53 で叩きつけ → 0.60〜0.65 で払い。
                SkillStrike.Circle(0.25f, 0f, 4f, 10f, false, SkillFxKind.Spin, 0.1f),
                SkillStrike.Circle(0.36f, 0f, 4f, 10f, false, SkillFxKind.Spin, 0.1f),
                SkillStrike.Circle(0.48f, 1f, 5.5f, 22f, true, SkillFxKind.Shockwave, 0.4f),
                SkillStrike.Fan(0.62f, 4f, 90f, 12f, false, SkillFxKind.SlashFan, 0.15f),
            },
            Ultimate = new[]
            {
                // Skill01_cine（5.7 秒の大技、回転 1100° 超）：光の柱 → 0.20〜0.28 / 0.37〜0.40 / 0.48〜0.53（低い叩きつけ）
                // / 0.77〜0.80 の振りに合わせて周囲を斬り、締めに特大の衝撃波。
                SkillStrike.Circle(0.04f, 0f, 6f, 8f, false, SkillFxKind.Pillar, 0.5f),
                SkillStrike.Circle(0.24f, 0.5f, 6f, 10f, false, SkillFxKind.Spin, 0.15f),
                SkillStrike.Circle(0.38f, 0.5f, 6f, 10f, false, SkillFxKind.Spin, 0.15f),
                SkillStrike.Circle(0.50f, 1f, 7f, 15f, false, SkillFxKind.Shockwave, 0.4f),
                SkillStrike.Circle(0.64f, 0.5f, 6.5f, 12f, false, SkillFxKind.Spin, 0.2f),
                SkillStrike.Circle(0.78f, 1f, 9f, 40f, true, SkillFxKind.Finale, 0.8f),
            },
        };
    }
}

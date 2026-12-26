using System.Collections.Generic;
using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.Boss
{
    /// <summary>ボス View の抽象。Animator・移動・当たり判定・食らい判定といった Unity 依存をまとめて隠す。</summary>
    public interface IBossView : TinkerTinker.Combat.IHitFreezable
    {
        BossSettings Settings { get; }
        IReadOnlyList<BossAttackDefinition> Attacks { get; }
        string DisplayName { get; }

        /// <summary>名乗りで名前の上に出す肩書き（空なら出さない）。</summary>
        string Epithet { get; }

        /// <summary>名乗りの台詞（名前の下に出す。空なら出さない）。</summary>
        string IntroLine { get; }

        /// <summary>カメラを向ける先（ロックオンの注視点）。無ければ null。</summary>
        Transform SpotlightFocus { get; }

        /// <summary>最後のボスか（false＝平原の武将などの中ボス。撃破でクリア画面を出さない）。</summary>
        bool IsFinalBoss { get; }

        /// <summary>
        /// 戦闘の途中で調整値を差し替える（第 5 章のサメ：水中の形態）。null で元の値へ。差し替えた値にも難度調整（BossDifficulty）は掛かる。
        /// 既定は何もしない（テスト用の偽 View を壊さない）。
        /// </summary>
        void OverrideSettings(BossSettings? settings) { }

        /// <summary>差し替えの土台になる元の調整値（難度調整の前）。既定は今の値。</summary>
        BossSettings BaseSettings => Settings;

        /// <summary>
        /// 大跳躍（潜って足元から飛び出す）の狙いを、プレイヤーの足元から別の点へずらす関数（null＝ずらさない）。
        /// 島の上のプレイヤーには、島のすぐ外の水面から飛び出す（第 5 章のサメ）。
        /// </summary>
        System.Func<Vector3, Vector3> LeapTargetFilter { get => null; set { } }

        /// <summary>潮柱の予告の円と、噴き上がった水の柱（港の武将）。</summary>
        void ShowGeyserWarning(Vector3 center, float radius, float seconds);
        void PlayGeyser(Vector3 center, float radius);
        bool PlayPackCue(TinkerTinker.Combat.BossCueKind kind, Vector3 position) => false;
        /// <summary>柱の色（合図の色として演出へ渡す）。</summary>
        Color GeyserColor { get; }

        /// <summary>第 2 形態の咆哮で呼ぶ部隊（無ければ null）。</summary>
        TinkerTinker.Grunt.GruntSquad PhaseSquad { get; }

        /// <summary>音の鳴らし分け（ドラゴン・カニ…）。</summary>
        TinkerTinker.Combat.BossVoice Voice { get; }

        /// <summary>最初に置かれた位置（中ボスを呼ぶ距離の基準）。</summary>
        Vector3 HomePosition { get; }

        Vector3 Position { get; }
        Vector3 Forward { get; }

        /// <summary>指定ステートへ fade 秒でクロスフェードして最初から再生する（0 なら即切り替え）。</summary>
        void PlayAnimation(string stateName, float fade);

        /// <summary>指定ステートの進捗(0..1)。そのステートを再生中でなければ（遷移中も）-1。</summary>
        float GetNormalizedTime(string stateName);

        /// <summary>アニメ全体の再生速度（第 2 形態で上げる）。</summary>
        void SetAnimationSpeed(float speed);
        void SetSlowed(bool slowed) { }

        /// <summary>前方へ distance(m) 進み、地面の高さに合わせる。</summary>
        void MoveForward(float distance);

        /// <summary>ボスの体の大きさの倍率（ルートの拡大率）。衝撃波など見た目の大きさを体に合わせるのに使う。</summary>
        float BodyScale { get; }

        /// <summary>ブレスの狙い（target へ weight だけ寄せる。0 なら頭の向きのまま）。</summary>
        void SetBreathAim(Vector3 target, float weight);

        /// <summary>部位（AttackHitbox の PartName）の先端のワールド位置。見つからなければ本体の位置。</summary>
        Vector3 GetPartPosition(string part);

        /// <summary>部位（AttackHitbox の PartName）の Transform。捕まえた時にプレイヤーを吊る所。無ければ本体。</summary>
        Transform GetPartTransform(string part);

        /// <summary>水平面で degrees だけ回す（＋が右回り）。旋回アニメの終わりに向きを確定するのに使う。</summary>
        void RotateBy(float degrees);

        /// <summary>右へ distance(m) 横移動する（負で左）。横歩き用。</summary>
        void MoveRight(float distance);

        /// <summary>水平面で target の方へ最大 maxDegrees だけ向き直る。</summary>
        void TurnTowards(Vector3 target, float maxDegrees);

        /// <summary>有効な部位の当たり判定を行い、当たりかもしれない相手を results に詰める（先頭でクリア）。毎フレーム呼ぶ。</summary>
        void SweepAttack(IReadOnlyList<BossHitWindow> activeHits, List<BladeHitCandidate> results);

        /// <summary>押し合いに使う胴体のカプセル（水平。端点 a・b はワールド座標、半径 radius）。</summary>
        void GetBody(out Vector3 a, out Vector3 b, out float radius);

        /// <summary>地面から altitude(m) 持ち上げた高さに置く（毎フレーム呼ぶ。0 なら地面に立つ）。</summary>
        void ApplyAltitude(float altitude);

        /// <summary>弾の出どころ（口）のワールド位置。</summary>
        Vector3 MuzzlePosition { get; }
        /// <summary>攻撃の予告（扇・閃き・光の玉）。firstHitIn＝最初の当たりまでの残り秒（予告しない時は -1）。</summary>
        void SetAttackTelegraph(float firstHitIn, int attackIndex, string part);

        /// <summary>地面の高さに合わせた点を返す。</summary>
        Vector3 SnapToGround(Vector3 point);

        /// <summary>from から to へエネルギー弾を飛ばし、着弾予告を出す。着弾したら onImpact(着弾点) を呼ぶ。</summary>
        void FireProjectile(Vector3 from, Vector3 to, float speed, float radius, System.Action<Vector3> onImpact);

        /// <summary>爆発・衝撃波の見た目を出す（flat=true で地面を這う衝撃波）。</summary>
        void PlayBlast(Vector3 center, float radius, bool flat);

        /// <summary>球状の範囲攻撃の判定。自分以外の Hurtbox の持ち主を results に詰める（先頭でクリア）。</summary>
        void QueryBlast(Vector3 center, float radius, List<BladeHitCandidate> results);

        /// <summary>自分の Hurtbox 群の受け取り先を設定する。</summary>
        void BindHittable(IHittable owner);

        /// <summary>水平面で center から radius 以内に押し戻す（ボス部屋の壁を突き抜けないように）。</summary>
        void ClampInside(Vector3 center, float radius);

        /// <summary>姿を見せる／隠す（登場前は描画も食らい判定も無し）。</summary>
        void SetVisible(bool visible);

        /// <summary>その場所（地面の高さ）へ移し、target の方を向かせる（霧隠れから現れる時）。</summary>
        void Warp(Vector3 position, Vector3 lookAt);

        /// <summary>ロックオン可能か（撃破したら false）。</summary>
        void SetTargetable(bool targetable);

        /// <summary>シーンに置かれた最初の位置・向きへ戻す（ボス戦のやり直し）。</summary>
        void ResetToHome();

        /// <summary>部位を壊す：その部位の骨を縮めて消し、そこから先の食らい判定を切る。壊れた所の位置を返す（無ければ体の中心）。</summary>
        Vector3 BreakPart(string key);

        /// <summary>壊した部位を全部元に戻す（ボス戦のやり直し）。</summary>
        void RestoreParts();

        /// <summary>電撃の輪の見た目（地面の center から speed で maxRadius まで広がる、幅 width）。部品が無ければ何もしない。</summary>
        void PlayElectricRing(Vector3 center, float speed, float maxRadius, float width);
        /// <summary>葬られて灰になる（倒れるモーションの後に灰が昇り、体が消える）。</summary>
        void BeginAshen();
    }
}

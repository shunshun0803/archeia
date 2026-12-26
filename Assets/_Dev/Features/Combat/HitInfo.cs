using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>
    /// 「攻撃が当たった」1 回分の情報。攻撃側（プレイヤー）が組み立て、被弾側（敵）と演出側（FX/VFX）へ配る。
    ///
    /// 【なぜ struct か】1 フレームに数件しか生まれない小さな値の束で、配った先で書き換えられても
    /// 困らないよう値コピーにしたい。class にすると参照共有＋GC アロケーションが発生する。
    ///
    /// 将来の拡張（TODO）：属性(斬/打/魔)・体幹ダメージ(Poise)・ノックバック量・攻撃者の参照などをここへ足す。
    /// </summary>
    public struct HitInfo
    {
        /// <summary>与える HP ダメージ量。</summary>
        public float Damage;

        /// <summary>当たった位置（ワールド座標）。ヒットスパークや画面ブラーの中心に使う。</summary>
        public Vector3 Point;

        /// <summary>
        /// 攻撃の向き（ワールド・水平・正規化）。攻撃者の前方を入れる。
        /// ヒットスパークの噴き出し方向や、将来のノックバック方向に使う。
        /// </summary>
        public Vector3 Direction;

        /// <summary>
        /// 攻撃者の位置（ワールド）。被弾側が「どちら側から殴られたか（左/右）」を判定するのに使う。
        /// Direction ではなく位置で判定するのは、回り込んで背中側から殴った時も正しく左右を出すため。
        /// </summary>
        public Vector3 AttackerPosition;

        /// <summary>何段目の攻撃か（1..4）。演出の強弱を段で変えたい時用。</summary>
        public int AttackStep;

        /// <summary>
        /// どの「一振り」の当たりか（攻撃側の振りごとの通し番号）。
        /// 1 振りで何体もまとめて斬ったとき、演出側が「この振りの最初の 1 回だけヒットストップ」と判断するのに使う
        /// （無双のように 1 振りで 10 体当たるたびに止めると、ゲームが止まって見えるため）。
        /// </summary>
        public int SwingId;

        /// <summary>
        /// 吹き飛ばす一撃か（コンボの締め・スキル）。雑魚はこれで宙へ飛ぶ（無双の爽快感）。
        /// ボスなど重い相手は無視してよい。
        /// </summary>
        public bool Launch;

        /// <summary>第1章の試作で使う、のけぞり・押し戻し・浮かせ・吹き飛ばしの段階。</summary>
        public int MusouImpact;

        /// <summary>
        /// お手玉（空中コンボ）の一撃か。空中にいる雑魚はこれで浮き直す（落ちてこない＝空中で斬り続けられる）。
        /// 打ち上げ（Launch と一緒）なら、遠くへ飛ばさずに真上へ打ち上げる（昇竜斬）。
        /// </summary>
        public bool Juggle;

        /// <summary>
        /// 技（スキル・派生攻撃・無双乱舞・急降下斬り・飛ぶ斬撃）の一撃か。刃の通常攻撃・強攻撃・蹴りは false。
        /// 重装兵の大盾は、技か吹き飛ばす一撃でないと正面から貫けない（第 2 章）。
        /// </summary>
        public bool Technique;

        /// <summary>
        /// 強攻撃（△ のコンボ）の一撃か。技ではない（大盾は貫かない）が、通常攻撃より重い手応え（ヒットストップ・揺れ）を出す。
        /// </summary>
        public bool Heavy;

        /// <summary>
        /// 反応なしの当たり（継続ダメージの 1 回分：炎上の 0.5 秒ごとの tick。炎の線・床・極みの火柱も燃やすだけで、ダメージは tick が入れる）。
        /// HP ダメージだけ入れて、のけぞり・押し・反応アニメ・ヒットストップ・攻撃の中断を起こさない
        /// （0.5 秒ごとにのけぞると燃えている雑魚が動けず、棒立ちで焼かれ続けるため）。倒れる時の反応（死亡・爆発・砕け）は通常どおり。
        /// ボスは体勢の削りだけ受け、のけぞり・部位の反応・弾き音は出さない。
        /// </summary>
        public bool NoReaction;

        /// <summary>
        /// 捕まえる一撃（拘束攻撃、2026-10-21「ボスなんか地味だな。拘束攻撃とかあってもいいかも」）。
        /// 当たると（ガード・パリィでは防げない＝回避の無敵か距離で避ける）プレイヤーは捕まり、GrabAnchor（ボスの顎など）に吊られて
        /// GrabSeconds の間 GrabTickDamage ずつ締め上げられ、最後に GrabThrowDamage で投げ捨てられる（□ / ○ の連打で早く抜けられる）。
        /// </summary>
        public bool Grab;
        public UnityEngine.Transform GrabAnchor;
        public float GrabSeconds;
        public float GrabTickDamage;
        public float GrabThrowDamage;

        /// <summary>
        /// ガード不能（ガード・パリィで受けられない＝避けるしかない）。ボスの頭脳が「ガードを固めた相手」に出す重い一撃（カエル）。
        /// 頭の赤い光芒（BossCueKind.Telegraph）で予告する。
        /// </summary>
        public bool Unblockable;

        /// <summary>
        /// 致命の一撃（ダウンしたボス・武将へのとどめ。<see cref="IDeathblowTarget"/>）。受けた側は殻などの軽減を無視し、
        /// 1 回のダウンに 1 回だけ受ける・当たった後は起き上がりへ進む。
        /// </summary>
        public bool Deathblow;

        /// <summary>
        /// とどめの組み（体幹を崩した隊長・兵長・重装兵。<see cref="IExecutionTarget"/>）の一撃。仕留める一撃は <see cref="Deathblow"/> も立つ。
        /// 演出はボスの灯葬より控えめ（閃光で崩れ落ちる所が隠れないように、2026-10-25）。
        /// </summary>
        public bool Execution;

        /// <summary>
        /// 体幹の削りの倍率（プレイヤーの能力値「技量」。GrowthRules.PoiseMultiplier）。0 は 1 として扱う（敵の攻撃・旧来の呼び出し）。
        /// ボスは体幹ダメージ＝Damage × これ。
        /// </summary>
        public float PoiseScale;

        /// <summary>一撃の形（上段・突き・足払い・回転・衝撃波…）。敵の被弾の反応を選ぶ（<see cref="HitShape"/>、既定は横薙ぎ）。</summary>
        public HitShape Shape;

        /// <summary>当たった部位（プレイヤーの刃・技が当てた食らい判定。ボスの「頭でよろける・脚で転ぶ」に使う）。</summary>
        public HurtboxPart Part;

        /// <summary>壊せる部位の鍵（尾・発射台・大爪。壊せなければ null）。ボスの部位の破壊に使う。</summary>
        public string BreakKey;


        /// <summary>
        /// 攻撃した相手（弾かれたら崩れる）。近接攻撃だけ入れる。null の攻撃（弾・ブレス・衝撃波）はパリィできない。
        /// </summary>
        public IParryable Attacker;
    }
}

using UnityEngine;

namespace TinkerTinker.Fortress
{
    /// <summary>
    /// 第 5 章の操作（雷を呼ぶ避雷針・電線・昇降機）の受け口。GameFlowPresenter の案内の優先順（門 → 扉 → … → 機構 → ここ → 言伝 → 灯火台）に
    /// 差し込まれる。第 5 章のシーンだけ FortressPresenter が Interactor に自分を入れる（ほかの章では null＝何もしない）。
    ///
    /// 【なぜハブか】GameFlowPresenter は全章で動く。第 5 章の部品（FortressConfig）をそのまま注入すると、ほかの章のシーンで解決できなくなる。
    ///   全章で Singleton のこの小さな入れ物だけを常に登録し、第 5 章だけ中身を入れる（試作 Proto と同じ考え方）。
    /// 【地図への橋】嵐の目の位置・灯台の見晴らしで地図が開く合図も、ここ経由で NavigationPresenter へ渡す。
    /// </summary>
    public sealed class FortressInteractions
    {
        /// <summary>近くの仕掛けの案内と操作。第 5 章以外は null。</summary>
        public IFortressInteractor Interactor;

        /// <summary>嵐の目が地図に出ているか・その位置（地面の高さ）。</summary>
        public bool StormActive;
        public Vector3 StormPosition;

        /// <summary>
        /// 嵐の目が point の周り radius(m) 以内（水平）にあるか。嵐が無い章では常に false。
        /// 雷槍兵の帯電・嵐の拠点の守備隊の強化が使う（群れの Presenter は第 5 章の部品を知らず、この入れ物だけを見る）。
        /// </summary>
        public bool StormNear(Vector3 point, float radius)
        {
            if (!StormActive) return false;
            var d = new Vector3(point.x - StormPosition.x, 0f, point.z - StormPosition.z);
            return d.sqrMagnitude <= radius * radius;
        }

        /// <summary>
        /// 落雷が起きた（地面の位置）。避雷針・呼び針・金属・プレイヤー・地面のどれへ落ちても流れる。
        /// 群れの Presenter が購読して、近くの帯電した雷槍兵を連鎖で倒す。
        /// </summary>
        public System.Action<Vector3> StrikeLanded;

        /// <summary>今やることの目印（雷を呼ぶ避雷針）。ある時だけ道しるべの矢印を出す。</summary>
        public bool HasObjectivePoint;
        public Vector3 ObjectivePoint;
        public string ObjectiveLabel;

        /// <summary>灯台の見晴らしに着いた（地図の全域を見えるようにする）。</summary>
        public bool RevealWholeMap;

        // ---- 第 5 章④ 最後のボス「テュポーン」（サメ）の戦い。サメの Presenter（ボスの子スコープ）と FortressPresenter（親スコープ）をつなぐ。----

        /// <summary>嵐の目を寄せる先（祭壇の中心、水平）と寄せ具合 0..1（StormLockModel）。サメが嵐の形態に入ると 1 まで寄って居座る。</summary>
        public Vector2 StormLockCenter;
        public float StormLockWeight;

        /// <summary>ボスを倒して嵐が晴れた（落雷を止め、雨を弱め、嵐の目の雲を消す）。</summary>
        public bool StormClear;

        /// <summary>避雷針に雷が落ちた（避雷針の id と先端の位置）。サメが近くにいれば痺れる。</summary>
        public System.Action<string, Vector3> RodStruck;

        /// <summary>呼び針に雷が落ちた（呼び針の足元の位置）。サメの近くに立てた呼び針でも痺れさせられる。</summary>
        public System.Action<Vector3> LureStruck;

        /// <summary>技が雷を呼ぶ：center の周り radius に count 本、1 秒の予告つきで落とす。FortressPresenter が入れる。</summary>
        public System.Action<Vector3, float, int> CallStrikes;

        /// <summary>島の上のプレイヤーへ、雷が余分に落ちる確率（0＝ふつう）。水中の形態で高い所ほど狙われる。</summary>
        public float ElevatedPlayerStrike;
    }

    /// <summary>近くの仕掛けを調べて案内の文を返し、押されたら動かす。</summary>
    public interface IFortressInteractor
    {
        /// <summary>
        /// 近くに操作できる物（または案内したい物）があれば true と案内の文（prompt）を返す。
        /// busy＝別の決まった動作中（案内を出さない・動かさない）。pressed＝↑ / G が今フレーム押された。
        /// 押されて動かした時の知らせ・音・保存はここで行う。
        /// </summary>
        bool Interact(Vector3 playerPosition, bool busy, bool pressed, out string prompt);
    }
}

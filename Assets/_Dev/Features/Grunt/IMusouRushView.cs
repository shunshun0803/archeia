namespace TinkerTinker.Grunt
{
    /// <summary>
    /// ラストラッシュとエリア制圧の画面演出（2026-12-06 L1〜L3）の View の抽象。EditMode テストで偽物に差し替えられるように分ける。
    /// </summary>
    public interface IMusouRushView
    {
        /// <summary>L1：0.4 秒の暗転と、中央の大きな「最後の突撃　残り N」。</summary>
        void PlayRushStart(int remaining);

        /// <summary>L2：画面の縁を赤く脈打たせるか（毎フレーム渡す。変化はなめらかに）。</summary>
        void SetRushPulse(bool on);

        /// <summary>L3：中央の大きな「エリア制圧」（白い一閃のあとに出す）。</summary>
        void PlayAreaSecured(string title);
    }
}

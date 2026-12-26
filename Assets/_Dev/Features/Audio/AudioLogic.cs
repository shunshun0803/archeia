using System.Collections.Generic;

namespace TinkerTinker.Audio
{
    /// <summary>
    /// 同じ音の鳴らしすぎを防ぐ（純粋 C#・テスト `AudioTests`）。
    /// 無双ゲーでは 1 振りで雑魚 10 体に当たる＝同じフレームに同じ音が 10 個。全部鳴らすと音が割れて逆に迫力が落ちるので、
    /// 種類ごとに「前に鳴らしてから MinInterval 秒経つまで鳴らさない」。時刻は実時間（ヒットストップ中も進む）で渡す。
    /// </summary>
    public sealed class SoundThrottle
    {
        readonly Dictionary<SoundId, float> _last = new();

        /// <summary>今鳴らしてよければ true（鳴らしたことを記録する）。</summary>
        public bool TryPlay(SoundId id, float now, float minInterval)
        {
            if (_last.TryGetValue(id, out float t) && now - t < minInterval) return false;
            _last[id] = now;
            return true;
        }
    }

    /// <summary>
    /// 今流す BGM を決める（純粋 C#・テスト `AudioTests`）。優先順：スタッフロール ＞ クリア ＞ プロローグ ＞ ボス戦 ＞ 平原の戦い ＞ 道中。
    /// 平原の戦いは「群れが動き出した」から「門が開いた（規定数を倒した）」まで。開いた後は道中の曲に戻して、
    /// 参道を登る静けさ → 霧の門をくぐってボス戦、の落差を作る。
    /// </summary>
    public static class BgmSelector
    {
        public static BgmTrack Resolve(bool cleared, bool bossBattle, bool hordeEngaged, bool bossUnlocked, bool prologue = false, bool staffRoll = false,
                                       TinkerTinker.Story.StoryMovie movie = TinkerTinker.Story.StoryMovie.None,
                                       bool bossFallen = false, bool finale = false)
        {
            // ムービーの最中はその専用曲（エンディングはクリアの後、オープニングはプロローグの中で流れるので、どちらよりも先に見る）。
            if (movie == TinkerTinker.Story.StoryMovie.Ending) return BgmTrack.MovieEnding;
            if (movie == TinkerTinker.Story.StoryMovie.Opening) return BgmTrack.MovieOpening;
            // スタッフロールはクリアの後に来るので、クリアより先に見る（クリアの短い曲から専用曲へ替える）。
            if (staffRoll) return BgmTrack.StaffRoll;
            // 最後の章（finale）は、撃破からエンディングムービーの曲まで無音でつなぐ（結果が数秒で自動に進むので、クリアの曲は途中で切れてしまう）。
            // スタッフロールの後、タイトルへ戻る暗転の間もここへ来て無音になる。
            if (cleared) return finale ? BgmTrack.None : BgmTrack.Victory;
            // 章のボスを倒した後は、結果が出るまで無音で余韻を残す（前は道中の曲に戻っていた。2026-12-12）。
            if (bossFallen) return BgmTrack.None;
            if (prologue) return BgmTrack.Prologue;
            if (bossBattle) return BgmTrack.Boss;
            if (hordeEngaged && !bossUnlocked) return BgmTrack.Battle;
            return BgmTrack.Explore;
        }
    }
}

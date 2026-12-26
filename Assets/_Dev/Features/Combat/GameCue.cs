namespace TinkerTinker.Combat
{
    /// <summary>
    /// ゲームの流れの節目（灯火台・灯火の雫・復活・クリアなど）。GameFlowPresenter が <see cref="CombatEventHub.PublishGameCue"/> で流し、
    /// 音（AudioDirector）などが受け取る。BossCue と同じく、流す側は受け取る側（音の中身）を知らない。
    /// </summary>
    public enum GameCue
    {
        BonfireLit,  // 灯火台が灯った
        Rest,        // 灯火台で休んだ
        Drink,       // 灯火の雫を飲み始めた
        Heal,        // 灯火の雫の回復が入った
        EstusEmpty,  // 灯火の雫が空で飲めなかった
        Respawn,     // 灯火台から復活した（明転の始まり）
        Cleared,     // クリア画面を出した
        Treasure,    // 宝箱を開けた（灯片を手に入れた）
        Sluice,      // 水門を開けた・閉じた
        Mirror,      // 鏡の台を回した（光の導管の謎解き）
        MusouAwakening, // 第1章で覚醒を始めた。
        MusouMilestone, // 第1章の試作で撃破数の節目に達した合図。
        LevelUp,     // 強化のレベルが上がった（黄金フラッシュ＋祝福チャイム）
        LastRush,    // 無双のエリアの残りが LastRushRemaining（25）体になった（最後の突撃の合図：暗転・太鼓・大きな文字。2026-12-06）
        AreaSecured, // 無双のエリアを片付けた（締めの一撃：スロー・爆ぜ・「エリア制圧」。2026-12-06）
    }
}

namespace TinkerTinker.Audio
{
    /// <summary>
    /// 鳴らす音の種類（効果音）。素材（AudioClip）は <see cref="SoundLibrary"/> で種類ごとに割り当てる。
    /// 【並びの注意】SoundLibrary はこの名前（文字列）で素材を引くので、途中に足しても割り当ては崩れない。
    /// </summary>
    public enum SoundId
    {
        // --- プレイヤーの攻撃 ---
        SwingLight,      // 通常攻撃の振り（風切り）
        SwingHeavy,      // 強攻撃の振り（重い風切り）
        Kick,            // 通常コンボ 4 段目の蹴り
        DashAttack,      // ダッシュ攻撃
        Riposte,         // 致命の反撃
        Hit,             // 攻撃が当たった（金属の機械兵・ボスの装甲を斬る）
        HitHeavy,        // 吹き飛ばす一撃が当たった
        // --- プレイヤーの守り ---
        Evade,           // 回避（ブリンク）
        PerfectDodge,    // 攻撃をすり抜けた（回避成功のスロー）
        GuardBlock,      // 盾で受けた
        Parry,           // パリィ成功
        PlayerHurt,      // 被弾
        PlayerDeath,     // 力尽きた
        // --- スキル・無双乱舞 ---
        SkillShockwave,  // 地面を叩く衝撃波
        SkillSlash,      // 前方への大きな斬撃
        SkillWave,       // 飛ぶ斬撃
        SkillSpin,       // 回転斬り
        UltimatePillar,  // 無双乱舞の発動（光の柱）
        UltimateFinale,  // 無双乱舞の締め
        // --- 雑魚 ---
        GruntDeath,      // 雑魚が光になって散る
        // --- ボス ---
        BossArrive,      // 空から降りてくる（羽ばたき）
        BossLanding,     // 着地
        BossRoar,        // 咆哮
        BossPhaseShift,  // 第 2 形態の咆哮
        BossKnockdown,   // 体幹が崩れてダウン
        BossDefeated,    // 撃破
        BossTakeOff,     // 飛び立ち
        BossStomp,       // 地面を叩く
        BossTelegraph,   // ディレイ攻撃の溜め（予告）
        BossSwing,       // 爪・顎・尻尾を振る
        BossBreath,      // ブレス
        BossShot,        // エネルギー弾を撃つ
        BossShotImpact,  // エネルギー弾の着弾
        // --- ゲームの流れ・UI ---
        BonfireLit,      // 灯火台が灯った
        Rest,            // 灯火台で休んだ
        Drink,           // 灯火の雫を飲む
        Heal,            // 回復した
        EstusEmpty,      // 灯火の雫が空
        Respawn,         // 復活
        GateOpen,        // ボス部屋の門が開いた
        TutorialStep,    // チュートリアルの段階を達成
        ComboMilestone,  // 連続ヒット数の区切り（50/100/200…）
        Cleared,         // クリア
        // --- 当たりの重ね（斬撃の「ザシュ」に、機械の装甲を打つ「ガン」を重ねて厚みを出す）---
        HitLayer,        // 通常の当たりに重ねる
        HitHeavyLayer,   // 吹き飛ばす一撃に重ねる
        KickHit,         // 蹴りが当たった
        // --- 主人公の声（2D）---
        VoiceAttack,     // 攻撃の掛け声（毎回ではなく時々＋締めの一撃）
        VoiceSpecial,    // スキルの発動
        VoiceUltimate,   // 無双乱舞の発動
        VoiceGuard,      // パリィ成功
        VoiceHurt,       // 被弾
        VoiceDeath,      // 力尽きた
        VoiceVictory,    // クリア
        VoiceBattleStart,// 戦いの始まり（平原の群れ・ボスの登場）
        // --- 足音（地面の種類で鳴らし分け）---
        FootstepGrass,
        FootstepDirt,
        FootstepStone,
        BossBreathBurst, // ブレスの出だしの衝撃（本体の BossBreath は止むまで鳴り続ける）
        // --- 雑魚の種類 ---
        EnemyBlock,      // 盾兵が攻撃を盾で弾いた
        EnemyGuardBreak, // 盾兵の盾を崩した
        EnemyShotCharge, // 射手が光弾を溜め始めた
        EnemyShot,       // 射手が光弾を放った
        EnemyShotImpact, // 光弾が当たった・消えた
        CaptainAppear,   // 隊長が現れた（2D）
        // --- 物語・プロローグ（2D）---
        StoryOpen,       // 黒い板に章の札と題が出た（重い角笛）
        StoryLine,       // 語りの 1 行が出た（小さなきらめき）
        StoryAwaken,     // 目覚め：光が戻る（癒やしの光）
        StoryRise,       // 目覚め：起き上がる（力が満ちる）
        StoryGreeting,   // 灯火の声の 1 行（魔法陣の響き＝声の代わり）
        AreaName,        // 地名が出た（低く響く一打）
        TreasureOpen,    // 宝箱を開けて灯片を手に入れた（2D）
        // --- メニュー（2D）---
        UiMove,          // カーソルが動いた
        UiConfirm,       // 決定
        UiBack,          // 戻る
        UiPause,         // ポーズメニューを開いた
        UiUnpause,       // ポーズメニューを閉じた
        // --- 第 2 章のボス（機械のカニ）：恐竜の咆哮ではなく海の怪物＋機械の音 ---
        CrabRoar,        // 名乗り・挑発・形態変化（海の怪物の叫び）
        CrabSwing,       // 爪を振る（重い金属の刃の風切り）
        CrabShot,        // 泡の弾を吐く
        CrabShotImpact,  // 泡の弾が弾ける
        CrabElectric,    // 水面を伝う電撃の輪
        CrabKnockdown,   // ひっくり返った（モーターが止まる音）
        ShellDeflect,    // ボスの殻に弾かれた（高い金属音「シャキン」）
        // --- 第 3 章のボス（機械のカエル）：竜の咆哮ではなく水の生き物の声 ---
        FrogRoar,        // 名乗り・挑発（水の生き物のごぼごぼしたうなり）
        FrogPhase,       // 形態変化（獣の低いうなり＝霧が満ちる）
        FrogSwing,       // 舌・手を振る（くぐもったカエルの鳴き声）
        // --- 第 4 章のボス（機械のヘビ）：爬虫類の叫びと金属の鱗 ---
        SnakeRoar,       // 名乗り・形態変化（爬虫類の甲高い叫び）
        SnakeSwing,      // 尾を振る・噛みつく（金属の鱗が擦れて唸る）
        // --- 衣擦れ（フォーリー）・足音の追加（2026-11-16 音の仕上げ）---
        FoleyCloth,      // 動き出し・布の擦れ
        FoleyArmor,      // 止まった時の鎧・革の小さな鳴り
        FoleyEvade,      // 回避の衣擦れ（風を切る布）
        FoleyLand,       // 着地の革・装備の鳴り
        FootstepWater,   // 浅瀬の足音（水しぶき）
        FootstepWood,    // 木の床・桟橋・橋の足音
        // --- 第 1 章の無双（2026-12-05、Docs/Notes/MusouBgm.md）---
        MusouAwaken,     // 覚醒の入りの決め音（オケの強打＋合唱の叫び、2.5 秒）。曲の切り替えと同時に 1 回
    }

    /// <summary>BGM の曲。どれを流すかは <see cref="BgmSelector"/> が決める。</summary>
    public enum BgmTrack
    {
        None,
        Explore,     // 中庭・草原・密林など標準の道中
        Battle,      // 平原・通常章の群れ戦
        Boss,        // 標準のボス戦（蒼白の竜・ヘビ等）
        Victory,     // クリア
        Prologue,    // プロローグ（あらすじ → 目覚め → 灯火の声）
        ExploreDark, // 沼・要塞・火山炉など緊迫感のある道中
        BattleFinal, // 第 6 章など終盤の熱い群れ戦
        BossBeast,   // 獣系ボス戦（オルトロス・カエル等）
        BossHeroic,  // 決戦・使徒・巨蟹戦
        BossFinal,   // 真ラスボス（永遠の鋳造者、アルケウス）
        ExploreCh2,  // 第 2 章 潮の海辺の道中
        ExploreCh3,  // 第 3 章 腐沼の道中
        ExploreCh4,  // 第 4 章 砂丘・鏡の遺跡の道中
        ExploreCh5,  // 第 5 章 嵐の要塞の道中
        ExploreCh6,  // 第 6 章 溶岩の火山炉の道中
        BossCrab,    // 第 2 章 潮鉄の巨蟹
        BossFrog,    // 第 3 章 腐沼の大蛙
        BossSnake,   // 第 4 章 砂の大蛇
        BossShark,   // 第 5 章 嵐牙の番人、テュポーン
        // --- 第 1 章の無双だけ（MusouRun の時。AudioDirector.ResolveMusouBgm が振り分ける）---
        MusouBattle,    // 無双の群れ戦（①群れ ②隊長 の広場）。D Minor 150BPM のオケ
        MusouWave,      // 大群の波（③ の広場）。重い太鼓＋ホルンの突撃
        MusouAwakening, // 覚醒中（8〜16 秒）。フィドルが主旋律のロック＋太鼓、E Minor 180BPM（群れ戦より一段上の調）
        // --- エンディング ---
        StaffRoll,      // 第 6 章の結末の後のスタッフロール（ACE-Step で作曲。1 回だけ流して終わる）
        // --- ムービー（2026-12-12。ACE-Step で尺に合わせて作曲。1 回だけ流す）---
        MovieOpening,   // オープニングムービー（80 秒。静かな入り → 16 秒から太鼓 → 64 秒で引いて題字）
        MovieEnding,    // エンディングムービー（120 秒。ピアノ → 弦、64 秒で一度静まる＝巫女の別れ）
    }
}

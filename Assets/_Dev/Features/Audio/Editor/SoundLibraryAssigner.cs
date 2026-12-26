using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Audio.EditorTools
{
    /// <summary>
    /// 入れてある素材パックから SoundLibrary へ素材を割り当てるエディタツール。メニュー <c>Tinker/Audio/Assign Sounds</c>。
    ///
    /// 【なぜコードで割り当てるか】どの素材をどの音に使ったかがコードに残る（別の環境でもパックを入れて実行すれば同じ割り当てになる）。
    /// 素材を足したら、ここの表に 1 行足して実行し直すだけ。Inspector で手で入れた割り当ては、表に載っている種類だけ上書きされる。
    /// 【使っているパック】（どれも git 対象外。THIRDPARTY_ASSETS.md 参照）
    ///   Leohpaz RPG Essentials（Asset Store）/ Kenney Impact・Sci-fi（CC0）/ Hove Audio Sword Combat（無料版）/ Combat Fantasy Free Pack（BGM）
        ///   / Sonniss GDC 2026（咆哮・映画的な重低音・重い剣・草原の環境音）
    /// 【音の路線】アニメ調の無双（主人公はアニメ系の女性剣士）。洋ゲー寄りの地味な風切り・工事のような金属音は「合わない」と言われたので、
    /// 振り・当たり・スキル・声は効果音ラボ（日本の素材）に揃えた。
    /// 【世界観】敵は機械（遺跡の機械兵・機械のドラゴン）なので、当たりは肉ではなく金属・装甲の音、ボスの攻撃はエンジン・レーザー系。
    /// </summary>
    public static class SoundLibraryAssigner
    {
        const string LibraryPath = "Assets/_Dev/Features/Audio/Data/SoundLibrary.asset";
        const string L = "Assets/Leohpaz/RPG_Essentials_Free";
        const string KImpact = "Assets/_Dev/Audio/kenney_impact-sounds/Audio";
        const string KSciFi = "Assets/_Dev/Audio/kenney_sci-fi-sounds/Audio";
        const string H = "Assets/_Dev/Audio/Sword Combat Sound Effects Pack FREE VERSION";
        const string KRpg = "Assets/_Dev/Audio/kenney_rpg-audio/Audio"; // 布・革・ベルトの小さな音（衣擦れ）
        const string Music = "Assets/Audio/Music/Combat Fantasy Free Pack";
        const string S = "Assets/_Dev/Audio/Sonniss";
        // 効果音ラボ（商用無料・表記不要。素材の再配布は不可なので git 対象外）。アニメ調の斬撃・機械の打撃・魔法・女性剣士の戦闘ボイス。
        const string VL = "Assets/VL_08_Battle/VL_08_Battle/ogg"; // VOICELIB #08 戦闘ボイス（BOOTH・ししゃも）。.meta だけコミット
        const string E = "Assets/_Dev/Audio/SoundEffectLab"; // Sonniss GDC 2026 から選んだ物だけ（Tools/sound_search.py で探した）

        /// <summary>割り当て 1 行：種類・素材（フォルダ＋ファイル名の先頭）・音量・音程の幅。</summary>
        readonly struct Row
        {
            public readonly SoundId Id;
            public readonly (string folder, string prefix)[] Sources;
            public readonly float Volume;
            public readonly Vector2 Pitch;

            public Row(SoundId id, float volume, Vector2 pitch, params (string, string)[] sources)
            {
                Id = id;
                Volume = volume;
                Pitch = pitch;
                Sources = sources;
            }
        }

        static readonly Vector2 P = new Vector2(0.95f, 1.05f);   // 普通のばらつき
        static readonly Vector2 Low = new Vector2(0.8f, 0.88f);  // 低め（重い振り・大きい物）
        static readonly Vector2 High = new Vector2(1.1f, 1.2f);  // 高め（軽い・鋭い）
        static readonly Vector2 Voice = new Vector2(1f, 1f);     // 声は音程を揺らさない（揺らすと別人に聞こえる）

        /// <summary>種類ごとの最短間隔(秒)。声は重なると聞き取れないので長め。書いていない種類は既定（0.04 秒）。</summary>
        static readonly Dictionary<SoundId, float> Intervals = new()
        {
            { SoundId.VoiceAttack, 0.7f }, { SoundId.VoiceHurt, 1.2f }, { SoundId.VoiceSpecial, 0.5f },
            { SoundId.VoiceGuard, 0.6f }, { SoundId.VoiceBattleStart, 3f }, { SoundId.HitLayer, 0.06f },
            { SoundId.PlayerHurt, 0.15f }, { SoundId.BossShotImpact, 0.1f }, { SoundId.BossShot, 0.08f },
            { SoundId.FootstepGrass, 0.08f }, { SoundId.FootstepDirt, 0.08f }, { SoundId.FootstepStone, 0.08f },
            { SoundId.BossSwing, 0.2f }, { SoundId.StoryLine, 0.15f },
            { SoundId.CrabSwing, 0.2f }, { SoundId.CrabShot, 0.1f }, { SoundId.CrabShotImpact, 0.1f },
            { SoundId.FrogSwing, 0.4f }, { SoundId.SnakeSwing, 0.4f },
            { SoundId.FootstepWater, 0.08f }, { SoundId.FootstepWood, 0.08f },
            { SoundId.FoleyCloth, 0.3f }, { SoundId.FoleyArmor, 0.3f }, { SoundId.FoleyEvade, 0.2f }, { SoundId.FoleyLand, 0.2f },
        };

        /// <summary>種類ごとの切り上げ秒数（素材が長すぎる物だけ）。咆哮が長くてうるさいと言われたので短く切る。</summary>
        static readonly Dictionary<SoundId, float> MaxSecs = new()
        {
            { SoundId.CrabRoar, 3f }, { SoundId.CrabElectric, 2f },
            { SoundId.FrogRoar, 3f }, { SoundId.FrogPhase, 4f }, { SoundId.FrogSwing, 1.2f },
            { SoundId.SnakeRoar, 3.2f }, { SoundId.SnakeSwing, 1.4f },
            { SoundId.BossRoar, 3.2f }, { SoundId.BossPhaseShift, 5f }, { SoundId.BossKnockdown, 2.5f },
            { SoundId.BossShotImpact, 2.2f }, { SoundId.BossArrive, 6f }, { SoundId.BossLanding, 4f },
            { SoundId.UltimateFinale, 4f }, { SoundId.StoryOpen, 5f }, { SoundId.AreaName, 4f },
        };

        static Row[] Rows() => new[]
        {
            // --- プレイヤーの攻撃（アニメ調：振りは素振りの「ヒュッ」、当たりは斬撃の「ザシュ」＋機械を打つ「ガン」を重ねる）---
            new Row(SoundId.SwingLight, 0.7f, P, (E, "sword-gesture")),
            new Row(SoundId.SwingHeavy, 0.85f, Low, (E, "sword-gesture")),
            new Row(SoundId.Kick, 0.6f, new Vector2(0.85f, 0.9f), (E, "sword-gesture")),
            // 2026-11-15 試遊「ダッシュ斬りの音を変更」：機械のダッシュ音（machdash）をやめ、突きの風切り（Hove の SwordStabwWhoosh_01）に。
            new Row(SoundId.DashAttack, 0.9f, P, (H, "WEAPSwrd_SwordStabwWhoosh_HoveAud_SwordCombat_01")),
            new Row(SoundId.Riposte, 1f, P, (E, "katana-slash")),
            new Row(SoundId.Hit, 0.8f, P, (E, "sword-slash1"), (E, "sword-slash2"), (E, "sword-slash3")),
            new Row(SoundId.HitLayer, 0.55f, P, (E, "machine-hit")),
            new Row(SoundId.HitHeavy, 0.95f, P, (E, "large-sword-slash"), (E, "super-arts-hit")),
            new Row(SoundId.HitHeavyLayer, 0.75f, P, (E, "machine-hard-hit")),
            new Row(SoundId.KickHit, 0.9f, P, (E, "kick-heavy"), (E, "kick-high")),
            // --- 守り ---
            new Row(SoundId.Evade, 0.6f, P, (L, "35_Miss_Evade")),
            new Row(SoundId.PerfectDodge, 0.8f, P, (E, "flash")),
            new Row(SoundId.GuardBlock, 0.8f, Low, (E, "sword-clash2"), (E, "sword-clash4")),
            new Row(SoundId.Parry, 1f, new Vector2(1.05f, 1.1f), (E, "sword-clash1"), (E, "sword-clash3")),
            new Row(SoundId.PlayerHurt, 0.8f, P, (E, "machine-hit")),
            new Row(SoundId.PlayerDeath, 0.9f, new Vector2(0.9f, 0.9f), (L, "21_Debuff")),
            // --- スキル・無双乱舞（光の技：聖なる光・大地・風・連続斬り）---
            new Row(SoundId.SkillShockwave, 0.9f, P, (E, "magic-quake1")),
            new Row(SoundId.SkillSlash, 0.9f, P, (E, "large-sword-slash")),
            new Row(SoundId.SkillWave, 0.9f, P, (E, "magic-wind1")),
            new Row(SoundId.SkillSpin, 0.8f, P, (E, "sword-slash4"), (E, "sword-slash5"), (E, "sword-slash6")),
            new Row(SoundId.UltimatePillar, 1f, P, (E, "magic-attack-holy")),
            new Row(SoundId.UltimateFinale, 1f, P, (E, "big-explosion2")),
            // --- 主人公の声（VOICELIB #08 クールなヒロインの声・CV ししゃも）---
            // 2026-12-12 ユーザーが購入した VOICELIB「クールなヒロインの声 #08」（CV：ししゃも）に差し替え（効果音ラボの剣士の声から）。
            // 台本は同梱の 08B_Scripts_VOICELIB.pdf。ファイル名の頭（08B_番号_）で選ぶ。ゲーム向けの OGG を使う。
            new Row(SoundId.VoiceAttack, 0.9f, Voice,            // 攻撃（弱・中）：はっ／そこ！／やっ！／ふん！／これで！／たぁっ！／えいっ！
                (VL, "08B_08_"), (VL, "08B_09_"), (VL, "08B_10_"), (VL, "08B_11_"), (VL, "08B_12_"), (VL, "08B_13_"), (VL, "08B_14_")),
            new Row(SoundId.VoiceSpecial, 1f, Voice,             // 特殊攻撃：これで決める／くらえ！／とどめ！／はぁっ！
                (VL, "08B_26_"), (VL, "08B_27_"), (VL, "08B_15_"), (VL, "08B_16_")),
            new Row(SoundId.VoiceUltimate, 1f, Voice, (VL, "08B_28_")),                    // 覚醒・無双乱舞：許さない…！
            new Row(SoundId.VoiceGuard, 0.9f, Voice, (VL, "08B_32_"), (VL, "08B_33_")),    // パリィ成功：守る／っ！
            new Row(SoundId.VoiceHurt, 0.9f, Voice,              // 被弾：くっ…！／なっ…／いた…っ／きゃあっ／くぅっ…！
                (VL, "08B_36_"), (VL, "08B_37_"), (VL, "08B_38_"), (VL, "08B_39_"), (VL, "08B_40_")),
            new Row(SoundId.VoiceDeath, 1f, Voice, (VL, "08B_43_")),                       // 力尽きた：こんな、ところで…
            new Row(SoundId.VoiceVictory, 1f, Voice, (VL, "08B_45_"), (VL, "08B_47_")),    // 章クリア：先に進もう／危なかった…
            new Row(SoundId.VoiceBattleStart, 1f, Voice, (VL, "08B_01_"), (VL, "08B_06_")), // 戦いの始まり：殲滅する／攻めるよ
            // --- 雑魚：機械兵が光になって散る ---
            new Row(SoundId.GruntDeath, 0.5f, P, (S, "ROBTMvmt_Tower Deploy Hitech Robot"), (L, "88_Teleport")), // 機械が止まる音／光になる音
            // --- ボス（機械のドラゴン）：咆哮は恐竜、飛び立ちはジェット、登場は映画的なホルン（Braam）---
            new Row(SoundId.BossArrive, 0.9f, P, (S, "DSGNBram____Cinematic Horn Braam")),
            new Row(SoundId.BossLanding, 1f, P, (S, "EffectiveTrailer_Booms_Vol2_011"), (S, "EffectiveTrailer_Booms_Vol2_075")),
            new Row(SoundId.BossRoar, 0.75f, new Vector2(0.85f, 0.9f), (S, "ANMLRept_T Rex")),
            new Row(SoundId.BossPhaseShift, 0.8f, new Vector2(0.8f, 0.8f), (S, "ANMLRept_Large Herbivore Roar")),
            new Row(SoundId.BossKnockdown, 0.8f, P, (S, "CREAMnstr_Designed Sea Beast Creature Pain")),
            new Row(SoundId.BossDefeated, 1f, new Vector2(0.8f, 0.8f), (S, "CREAEthr_Ethereal Entity Grim Pain")),
            new Row(SoundId.BossTakeOff, 0.9f, P, (S, "AEROJet_Blast Off Clean")),
            new Row(SoundId.BossStomp, 0.9f, P, (S, "DSGNImpt_Metal Hit Thud Thump Low Ring"), (KSciFi, "lowFrequency_explosion")),
            new Row(SoundId.BossTelegraph, 0.8f, P, (L, "45_Charge")),
            // 爪の振りは唸り声の入った素材だと毎回唸ってうるさかったので、重い風切り（素振りを低く）＋爪に。
            new Row(SoundId.BossSwing, 0.8f, new Vector2(0.6f, 0.7f), (E, "sword-gesture"), (L, "03_Claw")),
            // ブレス：本体はずっと同じ強さで鳴る「必殺技の音波」（止んだら AudioDirector がフェードアウト）＋出だしの電撃の衝撃。
            new Row(SoundId.BossBreath, 1f, new Vector2(0.8f, 0.85f), (E, "killer-sound-wave")),
            new Row(SoundId.BossBreathBurst, 1f, P, (S, "ELECMisc_Impact Electric Tonal Deep")),
            // 光弾：発射は電撃の「バチッ」、着弾は大爆発（長いので 2.2 秒で切り上げ）。
            new Row(SoundId.BossShot, 0.8f, new Vector2(0.75f, 0.85f), (S, "ELECArc_ArcDesign15")),
            new Row(SoundId.BossShotImpact, 0.85f, P, (E, "big-explosion1"), (S, "EXPLDsgn_Explosion Small Blast")),
            // --- 第 2 章のボス（機械のカニ）：恐竜の咆哮は合わないので海の怪物の叫び、泡はぬめった音、電撃は放電 ---
            new Row(SoundId.CrabRoar, 0.8f, new Vector2(0.7f, 0.75f), (S, "CREAMnstr_Designed Sea Beast Creature Pain")),
            new Row(SoundId.CrabSwing, 0.75f, new Vector2(0.7f, 0.8f), (S, "METLFric_SWING SCRAPE Swift Melee Weapon")),
            new Row(SoundId.CrabShot, 0.7f, new Vector2(0.75f, 0.9f), (KSciFi, "slime_000"), (KSciFi, "slime_001")),
            new Row(SoundId.CrabShotImpact, 0.75f, new Vector2(0.6f, 0.7f), (KSciFi, "slime_001"), (KSciFi, "forceField_002")),
            new Row(SoundId.CrabElectric, 0.85f, P, (S, "ELECArc_ArcPowerUpDesign04")),
            // 殻に弾かれた：抜刀の「シャキン」を高めに＝刃が硬い物に弾かれた高い音（ふつうの当たりの「斬る」音と聞き分けられる）。
            new Row(SoundId.ShellDeflect, 0.9f, new Vector2(1.25f, 1.4f), (E, "shakin")),
            new Row(SoundId.CrabKnockdown, 0.9f, new Vector2(0.7f, 0.7f), (S, "ROBTMvmt_Tower Deploy Hitech Robot")),
            // --- 第 3 章のカエル：水の生き物のごぼごぼしたうなり（名乗り）・獣のうなりを低く（形態変化）・カエルの鳴き声（振り） ---
            new Row(SoundId.FrogRoar, 0.85f, new Vector2(0.75f, 0.85f), (S, "CREAAqua_Aquatic Creature Gurgling")),
            new Row(SoundId.FrogPhase, 0.9f, new Vector2(0.7f, 0.75f), (S, "CREABeast_Creature Werewolf Growl")),
            new Row(SoundId.FrogSwing, 0.6f, new Vector2(0.6f, 0.8f), (S, "ANMLAmph_Animal Frog Echo Short")),
            new Row(SoundId.SnakeRoar, 0.85f, new Vector2(0.7f, 0.8f), (S, "ANMLRept_Raptor Flair")),           // 低めに＝大蛇の叫び
            new Row(SoundId.SnakeSwing, 0.6f, new Vector2(0.85f, 1.05f), (S, "METLMisc_Metal, Slow Whoosh, Rattle")), // 金属の鱗
            // --- 衣擦れ（Kenney RPG Audio：布・革・ベルト）。小さく、毎回違う音（ランダム選択）で足音の山を邪魔しない ---
            new Row(SoundId.FoleyCloth, 0.4f, new Vector2(0.9f, 1.05f), (KRpg, "cloth1"), (KRpg, "cloth2"), (KRpg, "cloth3"), (KRpg, "cloth4")),
            new Row(SoundId.FoleyArmor, 0.38f, new Vector2(0.9f, 1.1f), (KRpg, "beltHandle1"), (KRpg, "beltHandle2"), (KRpg, "handleSmallLeather")),
            new Row(SoundId.FoleyEvade, 0.5f, High, (KRpg, "clothBelt")),
            new Row(SoundId.FoleyLand, 0.5f, new Vector2(0.85f, 1f), (KRpg, "dropLeather"), (KRpg, "beltHandle2")),
            // --- 足音の追加：浅瀬のしぶき（Leohpaz）・木の床（Kenney）---
            new Row(SoundId.FootstepWater, 0.8f, P, (L, "14_Step_water")),
            new Row(SoundId.FootstepWood, 0.8f, P, (KImpact, "footstep_wood")),
            // --- ゲームの流れ・UI ---
            new Row(SoundId.BonfireLit, 0.8f, P, (E, "kira")),
            new Row(SoundId.Rest, 0.8f, P, (E, "magic-statusup")),
            new Row(SoundId.Drink, 0.7f, P, (L, "051_use_item")),
            new Row(SoundId.Heal, 0.8f, P, (S, "MAGAngl_Magic Light Spell Enchantment")),
            new Row(SoundId.EstusEmpty, 0.7f, P, (L, "033_Denied")),
            new Row(SoundId.Respawn, 0.8f, P, (L, "39_Absorb")),
            new Row(SoundId.GateOpen, 0.9f, Low, (KSciFi, "forceField")),
            new Row(SoundId.TutorialStep, 0.7f, P, (L, "013_Confirm")),
            new Row(SoundId.ComboMilestone, 0.9f, P, (E, "jean")),
            // --- 雑魚の種類：盾で弾く＝剣の打ち合い、崩す＝機械を強く殴る、光弾＝魔力の溜め→電撃→爆発、隊長の出現＝遭遇の合図 ---
            new Row(SoundId.EnemyBlock, 0.8f, new Vector2(1.05f, 1.15f), (E, "sword-clash")),
            new Row(SoundId.EnemyGuardBreak, 1f, Low, (E, "machine-hard-hit")),
            new Row(SoundId.EnemyShotCharge, 0.6f, P, (E, "magic-charge")),
            new Row(SoundId.EnemyShot, 0.6f, High, (S, "ELECArc_ArcDesign15")),
            new Row(SoundId.EnemyShotImpact, 0.6f, High, (S, "EXPLDsgn_Explosion Small Blast")),
            new Row(SoundId.CaptainAppear, 0.9f, P, (L, "55_Encounter")),
            // --- 足音（Kenney）。土は草を低く、石畳・遺跡の床はコンクリート ---
            new Row(SoundId.FootstepGrass, 0.8f, P, (KImpact, "footstep_grass")),
            new Row(SoundId.FootstepDirt, 0.8f, Low, (KImpact, "footstep_grass")),
            new Row(SoundId.FootstepStone, 0.7f, P, (KImpact, "footstep_concrete")),
            // --- 物語・プロローグ：題は重い角笛、行は小さなきらめき、目覚めは癒やしの光、起き上がりは力が満ちる音、
            //     灯火の声は魔法陣の響き（声の素材が無いので「語りかけてくる光」として）、地名は低く響く一打（フロムゲーの地名）---
            new Row(SoundId.StoryOpen, 0.55f, new Vector2(0.9f, 0.9f), (S, "DSGNBram____Cinematic Horn Braam, Epic, Cinematic, Dark, Instrument, Huge-67")),
            new Row(SoundId.StoryLine, 0.3f, new Vector2(0.7f, 0.8f), (E, "kira")),
            new Row(SoundId.StoryAwaken, 0.6f, Low, (E, "magic-cure")),
            new Row(SoundId.StoryRise, 0.5f, P, (E, "power-up")),
            new Row(SoundId.StoryGreeting, 0.35f, new Vector2(0.85f, 0.95f), (E, "magic-circle")),
            new Row(SoundId.AreaName, 0.7f, P, (S, "EffectiveTrailer_Booms_Vol2_214")),
            // 宝箱：力が満ちる音（灯片を手に入れた）。
            new Row(SoundId.TreasureOpen, 0.9f, new Vector2(1.05f, 1.05f), (E, "power-up")),
            // メニュー（Leohpaz の UI 音）。
            new Row(SoundId.UiMove, 0.5f, new Vector2(1f, 1f), (L, "001_Hover")),
            new Row(SoundId.UiConfirm, 0.7f, new Vector2(1f, 1f), (L, "013_Confirm")),
            new Row(SoundId.UiBack, 0.6f, new Vector2(1f, 1f), (L, "029_Decline")),
            new Row(SoundId.UiPause, 0.7f, new Vector2(1f, 1f), (L, "092_Pause")),
            new Row(SoundId.UiUnpause, 0.7f, new Vector2(1f, 1f), (L, "098_Unpause")),
        };

        const string MusouMusic = "Assets/Audio/Music/Musou";
        const string MusouStinger = "Assets/_Dev/Audio/Musou/MusouAwaken_Stinger.wav";

        /// <summary>
        /// 第 1 章の無双の曲 3 本と覚醒の決め音だけを割り当てる（Docs/Notes/MusouBgm.md）。
        /// 【なぜ別メニューか】Assign Sounds は BGM を古い素材パックで上書きする（今の Wingless Seraph の割り当てが消える）ため、
        /// 無双の分だけを触るメニューに分けた。曲は ACE-Step で作り Tools/Audio/loop_cut.py で小節の頭からループに切った物。
        /// </summary>
        [MenuItem("Tinker/Audio/Assign Musou Music")]
        public static void AssignMusou()
        {
            var lib = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
            if (lib == null) { Debug.LogWarning($"[SoundLibraryAssigner] {LibraryPath} がありません。"); return; }
            lib.EnsureAllEntries(); // MusouAwaken の行を作る
            var so = new SerializedObject(lib);
            var missing = new List<string>();
            foreach (var (field, file) in new[] { ("_musouBattleBgm", "Musou_Battle"), ("_musouWaveBgm", "Musou_Wave"), ("_musouAwakeningBgm", "Musou_Awakening"),
                                                   ("_staffRollBgm", "StaffRoll_Ending"), // スタッフロールの曲も ACE-Step の曲なので同じ場所
                                                   ("_movieOpeningBgm", "Movie_Opening"), ("_movieEndingBgm", "Movie_Ending") }) // ムービーの曲（2026-12-12）
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{MusouMusic}/{file}.wav");
                if (clip == null) { missing.Add(file); continue; }
                so.FindProperty(field).objectReferenceValue = clip;
                SetStreaming(clip); // 1 曲 4〜10MB を丸ごとメモリに展開しない
            }
            var stinger = AssetDatabase.LoadAssetAtPath<AudioClip>(MusouStinger);
            var entry = FindEntry(so.FindProperty("_sounds"), SoundId.MusouAwaken.ToString());
            if (stinger == null || entry == null) missing.Add("MusouAwaken");
            else
            {
                var clips = entry.FindPropertyRelative("Clips");
                clips.arraySize = 1;
                clips.GetArrayElementAtIndex(0).objectReferenceValue = stinger;
                entry.FindPropertyRelative("Volume").floatValue = 0.9f;                   // 曲の上に乗る大きさ（試聴では -3dB で重ねた。ほぼ同じ）
                entry.FindPropertyRelative("Pitch").vector2Value = new Vector2(1f, 1f);   // 決め音は毎回同じ高さ（揺らすと調が曲とずれる）
                entry.FindPropertyRelative("Spatial").boolValue = false;                  // 画面全体の合図＝2D
                entry.FindPropertyRelative("MinInterval").floatValue = 1f;                // 覚醒は 8 秒以上なので連打は起きないが念のため
            }
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log("[SoundLibraryAssigner] 無双の曲と覚醒の決め音を割り当てました。" +
                      (missing.Count > 0 ? $" 見つからない: {string.Join(", ", missing)}" : ""));
        }

        /// <summary>
        /// 主人公の声（SoundId.Voice*）だけを割り当てる。Assign Sounds は BGM を古い Combat Fantasy の割り当てに戻してしまう
        /// （今の BGM は Wingless Seraph・ACE-Step）ので、声の差し替えはこちらで行う（2026-12-12 VOICELIB #08 へ差し替え）。
        /// </summary>
        [MenuItem("Tinker/Audio/Assign Voices")]
        public static void AssignVoices()
        {
            var lib = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
            if (lib == null) { Debug.LogWarning($"[SoundLibraryAssigner] {LibraryPath} がありません。"); return; }
            lib.EnsureAllEntries();
            var so = new SerializedObject(lib);
            var sounds = so.FindProperty("_sounds");
            int assigned = 0;
            var missing = new List<string>();
            foreach (var row in Rows())
            {
                if (!row.Id.ToString().StartsWith("Voice")) continue;
                if (ApplyRow(sounds, row)) assigned++; else missing.Add(row.Id.ToString());
            }
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log($"[SoundLibraryAssigner] 声を {assigned} 種類割り当てました。" + (missing.Count > 0 ? $" 見つからない: {string.Join(", ", missing)}" : ""));
        }

        /// <summary>1 行ぶん（種類ごとの音・音量・音程・間隔）を書く。素材が 1 つも見つからなければ false（今の割り当てを残す）。</summary>
        static bool ApplyRow(SerializedProperty sounds, Row row)
        {
            var clips = new List<AudioClip>();
            foreach (var (folder, prefix) in row.Sources) clips.AddRange(Find(folder, prefix));
            if (clips.Count == 0) return false;
            var entry = FindEntry(sounds, row.Id.ToString());
            if (entry == null) return false;
            var arr = entry.FindPropertyRelative("Clips");
            arr.arraySize = clips.Count;
            for (int i = 0; i < clips.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
            entry.FindPropertyRelative("Volume").floatValue = row.Volume;
            entry.FindPropertyRelative("Pitch").vector2Value = row.Pitch;
            entry.FindPropertyRelative("MinInterval").floatValue = Intervals.TryGetValue(row.Id, out float iv) ? iv : 0.04f;
            entry.FindPropertyRelative("MaxSeconds").floatValue = MaxSecs.TryGetValue(row.Id, out float ms) ? ms : 0f;
            return true;
        }

        [MenuItem("Tinker/Audio/Assign Sounds")]
        public static void Assign()
        {
            var lib = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
            if (lib == null) { Debug.LogWarning($"[SoundLibraryAssigner] {LibraryPath} がありません。"); return; }
            lib.EnsureAllEntries(); // SoundId に後から足した種類（声など）の行を作る
            EditorUtility.SetDirty(lib);
            var so = new SerializedObject(lib);
            var sounds = so.FindProperty("_sounds");

            int assigned = 0;
            var missing = new List<string>();
            foreach (var row in Rows())
            {
                if (!ApplyRow(sounds, row)) { missing.Add(row.Id.ToString()); continue; }
                assigned++;
            }

            // BGM：Combat Fantasy は全曲が戦闘曲なので、道中（Explore）は曲ではなく草原の環境音（風・鳥・虫）にする＝BotW 風の静けさ。
            foreach (var clip in Find(S, "AMBSwmp_Meadow")) { so.FindProperty("_exploreBgm").objectReferenceValue = clip; SetStreaming(clip); }
            SetBgm(so, "_battleBgm", "4. Sentinels");               // 平原の群れ（90 秒の長いループ）
            SetBgm(so, "_bossBgm", "7. Your Time Draws Near");      // ボス戦（題名どおり）
            SetBgm(so, "_victoryBgm", "10. Blood for Blood");       // クリアのジングル（最後に消えて終わる）
            SetBgm(so, "_prologueBgm", "8. Guided by Oath");        // プロローグ（誓いに導かれて＝灯守の目覚め）

            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            SetMusicStreaming();
            Debug.Log($"[SoundLibraryAssigner] {assigned} 種類に割り当てました。" +
                      (missing.Count > 0 ? $" 素材が見つからない: {string.Join(", ", missing)}" : ""));
        }

        /// <summary>フォルダ（下も含む）から、ファイル名が prefix で始まる AudioClip を集める。</summary>
        static IEnumerable<AudioClip> Find(string folder, string prefix)
        {
            if (!AssetDatabase.IsValidFolder(folder)) yield break;
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!Path.GetFileNameWithoutExtension(path).StartsWith(prefix)) continue;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip != null) yield return clip;
            }
        }

        static SerializedProperty FindEntry(SerializedProperty sounds, string id)
        {
            for (int i = 0; i < sounds.arraySize; i++)
            {
                var e = sounds.GetArrayElementAtIndex(i);
                if (e.FindPropertyRelative("Id").stringValue == id) return e;
            }
            return null;
        }

        static void SetBgm(SerializedObject so, string field, string prefix)
        {
            foreach (var clip in Find(Music, prefix))
            {
                so.FindProperty(field).objectReferenceValue = clip;
                return;
            }
        }

        /// <summary>BGM はストリーミング再生にする（1 曲 10〜20MB を丸ごとメモリに展開しない）。</summary>
        static void SetMusicStreaming()
        {
            if (!AssetDatabase.IsValidFolder(Music)) return;
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Music }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                SetStreaming(AssetDatabase.LoadAssetAtPath<AudioClip>(path));
            }
        }

        static void SetStreaming(AudioClip clip)
        {
            if (clip == null || AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip)) is not AudioImporter imp) return;
            var s = imp.defaultSampleSettings;
            if (s.loadType == AudioClipLoadType.Streaming) return;
            s.loadType = AudioClipLoadType.Streaming;
            imp.defaultSampleSettings = s;
            imp.SaveAndReimport();
        }
    }
}

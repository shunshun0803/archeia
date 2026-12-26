using System.Collections.Generic;
using TinkerTinker.Grunt;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor
{
    /// <summary>
    /// 拠点の外の部隊（道の途中の待ち伏せ・見回り）を置くエディタツール。メニュー <c>Tinker/Field/Build Squads</c>
    /// （開いているシーンが港なら港の配置、それ以外は第 1 章の配置）。第 1 章の組み立て（Build Field Areas）と
    /// 港の組み立て（Build Harbor Scene）の中でも実行する。何度実行しても同じ結果（シーンの <c>FieldSquads</c> を作り直す）。
    ///
    /// 【配置の考え方】「拠点の周り以外にも敵が出るとおもろい」（2026-10-06）。拠点・群れの湧く範囲から離れた所に置く：
    ///  ・待ち伏せ＝寄り道の宝箱の前、坂の途中、水を抜いた船渠・運河の底（宝箱の番）。踏み込むと周りから這い出る。
    ///  ・見回り＝道を行き来する小隊。遠くから見えるので、避けるか先に仕掛けるかを選べる。
    /// 部隊の雑魚は群れと同じプールを使うので、<see cref="EnsurePools"/> で部隊の分だけプールを足す（足りないと出せた分だけになる）。
    /// </summary>
    public static class SquadBuilder
    {
        const string RootName = "FieldSquads";

        internal readonly struct SquadSpec
        {
            public readonly string Name;
            public readonly SquadKind Kind;
            public readonly Vector3 Position;   // 待ち伏せの中心（見回りは Waypoints[0]）
            public readonly SquadMember[] Members;
            public readonly Vector3[] Waypoints;
            public readonly float Trigger, Leash;
            public readonly int Bonus;

            public SquadSpec(string name, SquadKind kind, Vector3 position, SquadMember[] members,
                             float trigger, float leash, int bonus, params Vector3[] waypoints)
            {
                Name = name; Kind = kind; Position = position; Members = members;
                Trigger = trigger; Leash = leash; Bonus = bonus; Waypoints = waypoints;
            }
        }

        static SquadMember[] M(params (string v, int n)[] rows)
        {
            var list = new SquadMember[rows.Length];
            for (int i = 0; i < rows.Length; i++) list[i] = new SquadMember(rows[i].v, rows[i].n);
            return list;
        }

        static Vector3 P(float x, float z) => new Vector3(x, 0f, z);
        /// <summary>建物の上に置く：probe(m) の高さから下へ当たり判定を調べ、最初の床（屋根・基壇・階段）に立たせる。</summary>
        static Vector3 Up(float x, float probe, float z) => new Vector3(x, probe, z);

        // 2026-11-15 試遊「待ち伏せが少ない」：待ち伏せ（Ambush）の人数をほぼ倍にした（種類の顔ぶれは保つ）。
        // 親衛隊（合図で出る部隊）は別枠なのでそのまま。プールは EnsurePools が「上限＋部隊の人数の合計」まで広げる。
        /// <summary>第 1 章：森の坂・尾根の参道・街道沿いの待ち伏せと見回り（移動中も途切れず斬れる密度）。</summary>
        internal static readonly SquadSpec[] Chapter1 =
        {
            new SquadSpec("森の坂の待ち伏せ", SquadKind.Ambush, P(-72f, 30f), M(("剣兵", 6), ("盾兵", 3)), 7f, 22f, 8),
            new SquadSpec("尾根の待ち伏せ", SquadKind.Ambush, P(-40f, 57f), M(("剣兵", 7), ("射手", 3)), 8f, 24f, 10),
            new SquadSpec("崖沿いの見回り", SquadKind.Patrol, P(56f, -40f), M(("剣兵", 5), ("盾兵", 2)), 11f, 24f, 8,
                          P(56f, -40f), P(48f, -52f), P(36f, -64f)),
            new SquadSpec("草原街道の見回り", SquadKind.Patrol, P(-22f, -38f), M(("剣兵", 6), ("射手", 2)), 11f, 24f, 8,
                          P(-22f, -38f), P(-8f, -24f), P(10f, -34f)),
            new SquadSpec("西森の巡回隊", SquadKind.Patrol, P(-48f, -12f), M(("剣兵", 5), ("盾兵", 2), ("射手", 2)), 11f, 24f, 9,
                          P(-48f, -12f), P(-34f, 8f), P(-52f, 18f)),
            new SquadSpec("中庭前の駐屯隊", SquadKind.Ambush, P(24f, 36f), M(("剣兵", 6), ("盾兵", 3), ("重装兵", 1)), 8f, 24f, 10),
        };

        /// <summary>
        /// 第 2 章（港）：岬から市場へ下る坂に見回り、水を抜いた船渠・運河の底（宝箱の番）と、潮が引くと現れる防波堤、
        /// 鐘楼の島への土手道の先に待ち伏せ。座標は HarborLayout の道・掘り込み・宝箱から。
        /// </summary>
        internal static readonly SquadSpec[] Harbor =
        {
            new SquadSpec("岬の坂の見回り", SquadKind.Patrol, P(0f, -100f), M(("剣兵", 5), ("射手", 2)), 11f, 24f, 8,
                          P(0f, -100f), P(0f, -88f), P(2f, -76f)),
            new SquadSpec("市場通りの見回り", SquadKind.Patrol, P(18f, -50f), M(("剣兵", 6), ("盾兵", 2)), 11f, 24f, 8,
                          P(18f, -50f), P(-10f, -44f), P(8f, -26f)),
            new SquadSpec("船渠の底の待ち伏せ", SquadKind.Ambush, P(79f, -9f), M(("剣兵", 6), ("重装兵", 2), ("射手", 2)), 7f, 20f, 12),
            new SquadSpec("運河の底の待ち伏せ", SquadKind.Ambush, P(-86f, 17f), M(("剣兵", 6), ("盾兵", 3)), 6f, 18f, 10),
            new SquadSpec("防波堤の待ち伏せ", SquadKind.Ambush, P(0f, 40f), M(("盾兵", 4), ("重装兵", 2), ("剣兵", 5)), 8f, 22f, 14),
            new SquadSpec("浅瀬の潜り兵", SquadKind.Ambush, P(-14f, -60f), M(("潜り兵", 8)), 8f, 20f, 10),
            new SquadSpec("土手道の待ち伏せ", SquadKind.Ambush, P(-81f, 40f), M(("剣兵", 6), ("射手", 3)), 7f, 20f, 10),
        };

        /// <summary>水門の防衛：初めて開ける水門の周りに這い出る守りの部隊（合図で出る・波で来る）。</summary>
        internal readonly struct DefenseSpec
        {
            public readonly string Name;
            public readonly TinkerTinker.Tide.Sluice Sluice;
            public readonly Vector3 TowardLand; // 塔から部隊の中心までのずれ(m)（陸の側）
            public readonly SquadMember[] Members;
            public readonly int Waves;
            public readonly int Bonus;

            public DefenseSpec(string name, TinkerTinker.Tide.Sluice sluice, Vector3 towardLand, SquadMember[] members, int waves, int bonus)
            {
                Name = name; Sluice = sluice; TowardLand = towardLand; Members = members; Waves = waves; Bonus = bonus;
            }
        }

        /// <summary>
        /// 港の水門 2 つの守り（2 波）。東＝造船所の重装兵入り、西＝倉庫街の盾兵入り。
        /// 「ボス戦以外は 1 章の焼き直し」（2026-10-06）への答えの 1 つ：謎解き（潮）と戦い（防衛）を結びつけた、港だけの目的。
        /// </summary>
        internal static readonly DefenseSpec[] HarborDefenses =
        {
            new DefenseSpec("東の水門の守り", TinkerTinker.Tide.Sluice.East, new Vector3(2f, 0f, -12f), // 塔の西は船渠・北は海なので南の陸へ（船渠の東の岸）
                            M(("剣兵", 3), ("重装兵", 1), ("射手", 1)), 2, 20),
            new DefenseSpec("西の水門の守り", TinkerTinker.Tide.Sluice.West, new Vector3(6f, 0f, -6f), // 北は運河・西は海なので南東の陸へ（土手道の入口）
                            M(("剣兵", 3), ("盾兵", 2), ("射手", 1)), 2, 20),
        };

        /// <summary>
        /// 港の武将グラウコスの親衛隊：第 2 形態の咆哮で武将の周りに這い出る（重装兵 2・潜り兵 3）。
        /// 「武将が地味」（2026-10-06）への答えの 1 つ＝一騎打ちの後半に戦場が変わる。武将がいる間は攻撃の番が 1 体に絞られる
        /// （GruntHordePresenter.GeneralPressure）ので、親衛隊は囲んで圧をかけ、潜り兵が背後を突く。
        /// </summary>
        internal static readonly SquadSpec HarborGeneralGuard =
            new SquadSpec("グラウコスの親衛隊", SquadKind.Ambush, P(0f, -48f), M(("重装兵", 2), ("潜り兵", 3)), 0f, 40f, 20);

        /// <summary>
        /// 平原の武将ヴァルガの親衛隊：第 2 形態の咆哮で武将の周りに這い出る（隊長 1・盾兵 2・剣兵 2）。
        /// 平原の中央（武将の降りる所）。武将を Build General で作り直したら、Build Squads も実行し直して結び直す。
        /// </summary>
        internal static readonly SquadSpec Chapter1GeneralGuard =
            new SquadSpec("ヴァルガの親衛隊", SquadKind.Ambush, P(0f, 4f), M(("隊長", 1), ("盾兵", 2), ("剣兵", 2)), 0f, 40f, 20);

        /// <summary>
        /// 第 4 章「密林の寺院」の部隊（2026-10-21「敵が拠点の周辺しか出ないので退屈、建物の上とかフィールド上の様々な場所に。ソウル系を意識」）。
        /// 第 4 章には拠点の外の部隊が 1 つも無かった。ソウル系の「持ち場に立つ見張り」＝見回り（Patrol）で道を持たない部隊を、
        /// 道の要所・屋根の上・基壇の上・階段の踊り場・石橋の上に置く。近づくと見つかり、離れると持ち場へ戻る。
        /// 高い所には射手（下の道を撃ち下ろす）、狭い所（回廊の中・石橋・塔の踊り場）には重装兵・剣兵（1 対 1 の圧）。
        /// 雑魚は縁から自分では落ちない（GruntView.WouldDrop）ので、屋根の上の剣兵は縁で待つ＝登ってきた所を迎え撃つ。
        /// Up(x, 調べ始める高さ, z) は建物の上、P(x, z) は地面。
        /// 建物の上の部隊は見晴らしが良いので、気づく距離 15m 以上・諦める距離 24m 以上（下を通るプレイヤーに気づいて飛び降りてくる。2026-10-21）。
        /// </summary>
        internal static readonly SquadSpec[] Chapter4 =
        {
            // ---- 南の密林（参道口 → 小寺院 → 散らばる遺跡）
            new SquadSpec("参道の見回り", SquadKind.Patrol, P(-3f, -150f), M(("剣兵", 2), ("盾兵", 1)), 11f, 22f, 6,
                          P(-3f, -150f), P(-5f, -140f), P(-6f, -132f)),
            new SquadSpec("小寺院の基壇の見張り", SquadKind.Patrol, Up(-2f, 14f, -112f), M(("剣兵", 2), ("射手", 1)), 15f, 24f, 7),
            new SquadSpec("小寺院の屋根の射手", SquadKind.Patrol, Up(-19f, 24f, -110f), M(("射手", 1)), 20f, 28f, 4),
            new SquadSpec("祠堂の基壇の見張り", SquadKind.Patrol, Up(-39f, 14f, -45f), M(("盾兵", 1), ("射手", 1)), 15f, 24f, 6),
            new SquadSpec("高い基壇の射手", SquadKind.Patrol, Up(45f, 22f, -45f), M(("射手", 2)), 20f, 28f, 6),
            new SquadSpec("崩れた回廊の上", SquadKind.Patrol, Up(16.5f, 20f, -90f), M(("射手", 1), ("剣兵", 1)), 16f, 24f, 5),
            new SquadSpec("西の小道の見回り", SquadKind.Patrol, P(-55f, -62f), M(("剣兵", 2), ("盾兵", 1)), 11f, 22f, 6,
                          P(-55f, -62f), P(-75f, -57f), P(-92f, -50f)),
            new SquadSpec("東の小道の見回り", SquadKind.Patrol, P(55f, -77f), M(("剣兵", 2), ("射手", 1)), 11f, 22f, 6,
                          P(55f, -77f), P(75f, -78f), P(92f, -73f)),
            // ---- 西の廃塔（外の階段を回り込む途中と頂）
            new SquadSpec("廃塔の踊り場", SquadKind.Patrol, Up(-112f, 20f, -55f), M(("剣兵", 2)), 15f, 24f, 6),
            new SquadSpec("大歯車の番", SquadKind.Patrol, Up(-116f, 30f, -41f), M(("重装兵", 1), ("剣兵", 1)), 15f, 24f, 12),
            // ---- 涸れた水路・東の大伽藍
            new SquadSpec("水路の底の待ち伏せ", SquadKind.Ambush, P(-92f, -4f), M(("剣兵", 4), ("盾兵", 2)), 6f, 16f, 8),
            new SquadSpec("大伽藍の前庭", SquadKind.Patrol, P(80f, -76f), M(("剣兵", 2), ("盾兵", 1)), 11f, 20f, 6),
            new SquadSpec("大伽藍の屋根の射手", SquadKind.Patrol, Up(124f, 30f, -84f), M(("射手", 2), ("剣兵", 1)), 16f, 24f, 8),
            // ---- 濠と外回廊
            new SquadSpec("ナーガの参道の番", SquadKind.Patrol, Up(0f, 10f, -6f), M(("盾兵", 2), ("剣兵", 1)), 15f, 24f, 7),
            new SquadSpec("楼門の上の射手", SquadKind.Patrol, Up(9f, 26f, 36f), M(("射手", 2)), 20f, 28f, 6),
            new SquadSpec("回廊の屋根の見張り", SquadKind.Patrol, Up(-30f, 26f, 37f), M(("剣兵", 2), ("盾兵", 1)), 15f, 24f, 7),
            new SquadSpec("西の回廊の中", SquadKind.Patrol, Up(-70f, 12f, 70f), M(("剣兵", 2), ("重装兵", 1)), 15f, 24f, 9),
            new SquadSpec("中庭の見回り", SquadKind.Patrol, P(36f, 62f), M(("剣兵", 3), ("射手", 1)), 12f, 22f, 7,
                          P(36f, 62f), P(48f, 76f), P(40f, 92f)),
            new SquadSpec("東の屋根の見張り", SquadKind.Patrol, Up(70f, 26f, 58f), M(("盾兵", 1), ("剣兵", 1)), 15f, 24f, 6),
            new SquadSpec("鐘楼の射手", SquadKind.Patrol, Up(70f, 32f, 98f), M(("射手", 1)), 20f, 28f, 5),
            // ---- 月の回廊の基壇・大塔・空中の石橋
            new SquadSpec("月の回廊の門番", SquadKind.Patrol, Up(4f, 26f, 87f), M(("重装兵", 1), ("剣兵", 2)), 15f, 24f, 12),
            new SquadSpec("大塔の一段目", SquadKind.Patrol, Up(8f, 32f, 91.5f), M(("剣兵", 2)), 15f, 24f, 8),
            new SquadSpec("大塔の二段目", SquadKind.Patrol, Up(9.5f, 40f, 100f), M(("重装兵", 1), ("射手", 1)), 15f, 24f, 12),
            new SquadSpec("石橋の番", SquadKind.Patrol, Up(0f, 50f, 140f), M(("重装兵", 1), ("剣兵", 1)), 15f, 24f, 14),
        };

        /// <summary>刀の武将シラヌイの親衛隊：第 2 形態の咆哮で周りに這い出る（散らばる遺跡）。</summary>
        internal static readonly SquadSpec Chapter4GeneralGuard =
            new SquadSpec("シラヌイの親衛隊", SquadKind.Ambush, P(4f, -50f), M(("重装兵", 1), ("剣兵", 2), ("射手", 1)), 0f, 40f, 20);

        /// <summary>
        /// 第 5 章「嵐の海上要塞」の部隊：外海壁の堤道（見回り）・暗渠（狭い通路の待ち伏せ）・城壁の歩廊の射手・灯台の岩の見張り・
        /// 電線の降り場（滑り降りた先に待ち構える）。狭い堤道・暗渠は海に湧かないよう、待ち伏せの輪を小さくする（NarrowSpawnRadius）。
        /// 雷槍兵は嵐の目の下で帯電する＝嵐が近い場所の見張りに混ぜる。
        /// </summary>
        internal static readonly SquadSpec[] Chapter5 =
        {
            new SquadSpec("外海壁の見回り", SquadKind.Patrol, P(3f, -150f), M(("剣兵", 2), ("盾兵", 1), ("雷槍兵", 1)), 12f, 24f, 7,
                          P(3f, -150f), P(-3f, -134f), P(0f, -124f)),
            new SquadSpec("暗渠の待ち伏せ", SquadKind.Ambush, P(-84f, -118f), M(("剣兵", 3), ("盾兵", 1)), 6f, 16f, 8),
            new SquadSpec("暗渠の奥の待ち伏せ", SquadKind.Ambush, P(-62f, -152f), M(("剣兵", 2), ("雷槍兵", 2)), 6f, 16f, 8),
            new SquadSpec("西の城壁の射手", SquadKind.Patrol, Up(-56f, 30f, -72f), M(("射手", 2), ("剣兵", 1)), 16f, 26f, 6),
            new SquadSpec("東の城壁の射手", SquadKind.Patrol, Up(62f, 30f, -84f), M(("射手", 2), ("盾兵", 1)), 16f, 26f, 6),
            new SquadSpec("灯台の岩の見張り", SquadKind.Patrol, P(93f, 6f), M(("雷槍兵", 2), ("射手", 1)), 15f, 26f, 8),
            new SquadSpec("内郭の電線の降り場", SquadKind.Ambush, P(-3f, -101f), M(("剣兵", 2), ("盾兵", 1), ("雷槍兵", 1)), 7f, 18f, 7),
            new SquadSpec("船渠の電線の降り場", SquadKind.Patrol, P(98f, -53f), M(("剣兵", 2), ("雷槍兵", 1)), 12f, 22f, 6),
            new SquadSpec("砲台の電線の降り場", SquadKind.Patrol, P(-60f, -44f), M(("射手", 1), ("剣兵", 1)), 12f, 22f, 6),
            new SquadSpec("祭壇の門前の見張り", SquadKind.Patrol, P(0f, 150f), M(("重装兵", 1), ("雷槍兵", 2)), 15f, 26f, 12),
        };

        /// <summary>二刀の機騎士テンペスタの親衛隊：第 2 形態の咆哮で周りに這い出る（雷槍兵 3＋盾兵 1）。</summary>
        internal static readonly SquadSpec Chapter5GeneralGuard =
            new SquadSpec("テンペスタの親衛隊", SquadKind.Ambush, P(-6f, -84f), M(("雷槍兵", 3), ("盾兵", 1)), 0f, 40f, 20);

        /// <summary>
        /// 第 6 章「溶岩の火山炉」（コンパクト高密度版）の拠点外の部隊：火口の縁〜第 3 層・寄り道に濃い塊を配置。
        /// 炉の底の前室とボス部屋（炉心の祭壇）には配置しない。
        /// </summary>
        internal static readonly SquadSpec[] Chapter6 =
        {
            new SquadSpec("火口下りの先遣隊", SquadKind.Patrol, P(-24f, -86f), M(("剣兵", 5), ("盾兵", 2), ("射手", 1)), 16f, 26f, 12,
                          P(-18f, -90f), P(-32f, -82f)),
            new SquadSpec("灰の斜面の防衛隊", SquadKind.Patrol, P(-50f, -72f), M(("剣兵", 5), ("盾兵", 2), ("射手", 2)), 16f, 26f, 14,
                          P(-44f, -76f), P(-56f, -64f)),
            new SquadSpec("灰の斜面・下の待ち伏せ", SquadKind.Ambush, P(-64f, -48f), M(("剣兵", 6), ("霧影兵", 3)), 14f, 24f, 14),
            new SquadSpec("第一橋の防衛隊", SquadKind.Patrol, P(-64f, 18f), M(("剣兵", 5), ("盾兵", 2), ("雷槍兵", 2)), 16f, 26f, 14,
                          P(-68f, 6f), P(-62f, 22f), P(-54f, 36f)),
            new SquadSpec("第二橋の巡回隊", SquadKind.Patrol, P(-2f, 60f), M(("剣兵", 5), ("霧影兵", 2), ("雷槍兵", 2)), 16f, 26f, 14,
                          P(-18f, 58f), P(0f, 62f), P(18f, 62f)),
            new SquadSpec("広場出口の防衛隊", SquadKind.Patrol, P(62f, 40f), M(("剣兵", 5), ("雷槍兵", 2), ("盾兵", 2)), 16f, 26f, 14),
            new SquadSpec("昇降坑の待ち伏せ", SquadKind.Ambush, P(74f, 16f), M(("剣兵", 6), ("霧影兵", 2), ("雷槍兵", 2)), 14f, 22f, 16),
            new SquadSpec("外周近道の見張り", SquadKind.Patrol, P(56f, -78f), M(("剣兵", 5), ("射手", 2)), 14f, 22f, 12),
        };

        /// <summary>灰炉の使徒ヴルカンの親衛隊：第 2 形態の咆哮で周りに這い出る（重装兵 1＋雷槍兵 2＋盾兵 1）。</summary>
        internal static readonly SquadSpec Chapter6GeneralGuard =
            new SquadSpec("ヴルカンの親衛隊", SquadKind.Ambush, P(44f, 60f), M(("重装兵", 1), ("雷槍兵", 2), ("盾兵", 1)), 0f, 36f, 24);

        /// <summary>待ち伏せの輪を小さくする部隊（名前に含まれる語 → 半径 m）。狭い通路・堤道で海や壁の中に湧かないように。</summary>
        static float NarrowSpawnRadius(string name) => name.Contains("暗渠") ? 1.3f : name.Contains("降り場") || name.Contains("昇降坑") ? 3f : 0f;

        [MenuItem("Tinker/Field/Build Squads")]
        public static void BuildForOpenScene()
        {
            string path = EditorSceneManager.GetActiveScene().path;
            if (path.Contains("Harbor")) Build(Harbor, HarborDefenses, HarborGeneralGuard);
            else if (path.Contains("Jungle")) Build(Chapter4, null, Chapter4GeneralGuard);
            else if (path.Contains("Fortress")) Build(Chapter5, null, Chapter5GeneralGuard);
            else if (path.Contains("Volcano")) Build(Chapter6, null, Chapter6GeneralGuard);
            else Build(Chapter1, null, Chapter1GeneralGuard);
        }

        internal static void Build(IReadOnlyList<SquadSpec> specs, IReadOnlyList<DefenseSpec> defenses = null, SquadSpec? generalGuard = null)
        {
            var terrain = Terrain.activeTerrain;
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(RootName);

            var squads = new List<GruntSquad>();
            foreach (var spec in specs)
            {
                var go = new GameObject(spec.Name);
                go.transform.SetParent(root.transform, false);
                Vector3 start = spec.Kind == SquadKind.Patrol && spec.Waypoints.Length > 0 ? spec.Waypoints[0] : spec.Position;
                go.transform.position = Ground(terrain, start);
                var wps = new Vector3[spec.Waypoints.Length];
                for (int i = 0; i < wps.Length; i++) wps[i] = Ground(terrain, spec.Waypoints[i]);
                var squad = go.AddComponent<GruntSquad>();
                squad.Configure(spec.Name, spec.Kind, spec.Members, spec.Trigger, spec.Leash, wps, spec.Bonus);
                float narrow = NarrowSpawnRadius(spec.Name);
                if (narrow > 0f && spec.Kind == SquadKind.Ambush)
                {
                    var sso = new SerializedObject(squad);
                    sso.FindProperty("_spawnRadius").floatValue = narrow;
                    sso.ApplyModifiedPropertiesWithoutUndo();
                }
                squads.Add(squad);
            }

            // 水門の防衛：塔の陸の側に部隊を置き、塔に結びつける。
            if (defenses != null)
            {
                var towers = Object.FindObjectsByType<TinkerTinker.Tide.SluiceTower>(FindObjectsSortMode.None);
                foreach (var def in defenses)
                {
                    TinkerTinker.Tide.SluiceTower tower = null;
                    foreach (var t in towers) if (t.Sluice == def.Sluice) tower = t;
                    if (tower == null) { Debug.LogWarning($"[SquadBuilder] 水門の塔（{def.Sluice}）がありません。"); continue; }
                    var go = new GameObject(def.Name);
                    go.transform.SetParent(root.transform, false);
                    go.transform.position = Ground(terrain, tower.Position + def.TowardLand);
                    var squad = go.AddComponent<GruntSquad>();
                    squad.Configure(def.Name, SquadKind.Ambush, def.Members, 0f, 30f, null, def.Bonus);
                    squad.ConfigureWaves(true, def.Waves, 5f);
                    Undo.RecordObject(tower, "Build Squads");
                    tower.SetDefenseSquad(squad);
                    EditorUtility.SetDirty(tower);
                    squads.Add(squad);
                }
            }

            // 武将の親衛隊：合図で出る部隊を武将（最後のボスでない BossView）に結びつける。
            if (generalGuard.HasValue)
            {
                var spec = generalGuard.Value;
                TinkerTinker.Boss.BossView general = null;
                foreach (var bv in Object.FindObjectsByType<TinkerTinker.Boss.BossView>(FindObjectsSortMode.None))
                    if (!bv.IsFinalBoss) general = bv;
                if (general == null) Debug.LogWarning("[SquadBuilder] 武将（最後のボスでない BossView）がありません。親衛隊は置きません。");
                else
                {
                    var go = new GameObject(spec.Name);
                    go.transform.SetParent(root.transform, false);
                    go.transform.position = Ground(terrain, spec.Position);
                    var squad = go.AddComponent<GruntSquad>();
                    squad.Configure(spec.Name, SquadKind.Ambush, spec.Members, spec.Trigger, spec.Leash, null, spec.Bonus);
                    squad.ConfigureWaves(true, 1, 6f);
                    Undo.RecordObject(general, "Build Squads");
                    general.SetPhaseSquad(squad);
                    EditorUtility.SetDirty(general);
                    squads.Add(squad);
                }
            }

            var config = Object.FindFirstObjectByType<GruntHordeConfig>();
            if (config != null)
            {
                Undo.RecordObject(config, "Build Squads");
                config.SetSquads(squads.ToArray());
                EnsurePools(config);
                EditorUtility.SetDirty(config);
            }
            else Debug.LogWarning("[SquadBuilder] シーンに GruntHordeConfig がありません（部隊の目印だけ作りました）。");

            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log($"[SquadBuilder] 拠点の外の部隊を {squads.Count} つ置きました。");
        }

        /// <summary>
        /// 種類ごとのプールを「拠点と平原で同時に出る上限（MaxAlive）＋ 部隊の数の合計」以上にする
        /// （部隊が全部出ていても拠点の守りが減らないように）。種類を組み直すツールのあとにも呼ぶ。
        /// </summary>
        public static void EnsurePools(GruntHordeConfig config)
        {
            var need = new Dictionary<string, int>();
            foreach (var sq in config.Squads)
            {
                if (sq == null) continue;
                foreach (var m in sq.Members)
                    need[m.Variant] = (need.TryGetValue(m.Variant, out int n) ? n : 0) + Mathf.Max(0, m.Count);
            }
            foreach (var v in config.Variants)
            {
                if (!need.TryGetValue(v.Name, out int extra)) continue;
                v.PoolSize = Mathf.Max(v.PoolSize, v.MaxAlive + extra);
            }
        }

        /// <summary>
        /// 部隊の高さ：p.y が 0 なら地面、正なら（Up で）その高さから下へ当たり判定（建物＝Environment と地形）を調べた最初の床。
        /// </summary>
        static Vector3 Ground(Terrain terrain, Vector3 p)
        {
            if (p.y > 0f)
            {
                int mask = LayerMask.GetMask("Environment", "Default");
                if (Physics.Raycast(p, Vector3.down, out var hit, p.y + 60f, mask, QueryTriggerInteraction.Ignore)) { p.y = hit.point.y; return p; }
            }
            if (terrain != null) p.y = terrain.SampleHeight(p) + terrain.GetPosition().y;
            return p;
        }
    }
}

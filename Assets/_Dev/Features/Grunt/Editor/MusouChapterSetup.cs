using System.IO;
using TinkerTinker.Perks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Grunt.EditorTools
{
    /// <summary>
    /// 章ごとの MusouChapterConfig アセットを決定的に作成・更新し、シーンの GruntHordeConfig へ紐づけるエディタツール。
    ///
    /// 【設計理由】
    ///   第 1 章（Dev.unity）の値をそのまま ScriptableObject へ移し、何度実行しても同じ結果になるようにする。
    ///   アセットは Assets/_Dev/Features/Grunt/Data/ にテキスト YAML で保存する。
    /// </summary>
    public static class MusouChapterSetup
    {
        public const string DataFolder = "Assets/_Dev/Features/Grunt/Data";
        public const string Chapter1AssetPath = DataFolder + "/MusouChapter_Ch1.asset";
        public const string Chapter1ScenePath = "Assets/_Dev/Scenes/Dev.unity";

        static readonly Vector3[] Chapter1Waypoints =
        {
            new Vector3(12f, 0f, -74f), new Vector3(32.6f, 0f, -72f), new Vector3(34f, 0f, -67f), new Vector3(47.4f, 0f, -52.7f),
            new Vector3(53.6f, 0f, -42.7f), new Vector3(57.5f, 0f, -36.7f), new Vector3(60f, 0f, -22f),
            new Vector3(46f, 1f, -19f), new Vector3(40f, 1f, -15f), new Vector3(30f, 1f, -9f), new Vector3(16f, 1f, -9f), new Vector3(-2f, 1f, -18f),
            new Vector3(-34f, 2f, -1f), new Vector3(-59f, 2f, 2f), new Vector3(-65f, 3f, 19f), new Vector3(-61f, 3f, 46f),
            new Vector3(-47f, 4f, 51f), new Vector3(-42f, 4f, 55f), new Vector3(-29f, 5f, 62f), new Vector3(0f, 5f, 62f),
        };

        /// <summary>第 1 章のアセットを作成・更新し、Dev.unity の GruntHordeConfig._musouChapter へ接続して保存する。</summary>
        [MenuItem("Tinker/Musou/Setup Chapter 1 Config")]
        public static void SetupChapter1()
        {
            var asset = EnsureAsset(
                Chapter1AssetPath,
                "ch1",
                new[] { 100, 120, 130, 150 },
                new[]
                {
                    new Vector2(60f, -22f), new Vector2(-2f, -18f), new Vector2(-59f, 2f),
                    new Vector2(-61f, 46f), new Vector2(-42f, 55f), new Vector2(0f, 62f),
                },
                wavePlaza: 3,
                new[] { PerkFamily.Sky, PerkFamily.Fire, PerkFamily.Wisp, PerkFamily.Afterglow },
                Chapter1Waypoints);

            var scene = EditorSceneManager.GetActiveScene();
            bool openedTemp = scene.path != Chapter1ScenePath;
            if (openedTemp) scene = EditorSceneManager.OpenScene(Chapter1ScenePath, OpenSceneMode.Single);

            var horde = Object.FindFirstObjectByType<GruntHordeConfig>();
            if (horde == null)
            {
                Debug.LogError("[MusouChapterSetup] Dev.unity に GruntHordeConfig が見つかりません。");
                return;
            }
            var so = new SerializedObject(horde);
            so.FindProperty("_musouChapter").objectReferenceValue = asset;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(horde);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[MusouChapterSetup] {Chapter1AssetPath} を更新し、{Chapter1ScenePath} の GruntHordeConfig へ接続しました。");
        }

        /// <summary>MusouChapterConfig アセットを作成（既存なら上書き更新）して保存する共通ヘルパー。</summary>
        public static MusouChapterConfig EnsureAsset(
            string assetPath,
            string chapterId,
            int[] areaKills,
            Vector2[] plazas,
            int wavePlaza,
            PerkFamily[] allowedFamilies,
            Vector3[] probeWaypoints)
        {
            string dir = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(dir) && !AssetDatabase.IsValidFolder(dir))
            {
                Directory.CreateDirectory(dir);
                AssetDatabase.Refresh();
            }

            var asset = AssetDatabase.LoadAssetAtPath<MusouChapterConfig>(assetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<MusouChapterConfig>();
                AssetDatabase.CreateAsset(asset, assetPath);
            }

            var so = new SerializedObject(asset);
            so.FindProperty("_chapterId").stringValue = chapterId;
            WriteIntArray(so.FindProperty("_areaKills"), areaKills);
            WriteVector2Array(so.FindProperty("_plazas"), plazas);
            so.FindProperty("_wavePlaza").intValue = wavePlaza;
            WriteEnumArray(so.FindProperty("_allowedFamilies"), allowedFamilies);
            WriteVector3Array(so.FindProperty("_probeWaypoints"), probeWaypoints);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<MusouChapterConfig>(assetPath);
        }

        static void WriteIntArray(SerializedProperty prop, int[] values)
        {
            prop.arraySize = values?.Length ?? 0;
            for (int i = 0; i < prop.arraySize; i++) prop.GetArrayElementAtIndex(i).intValue = values[i];
        }

        static void WriteVector2Array(SerializedProperty prop, Vector2[] values)
        {
            prop.arraySize = values?.Length ?? 0;
            for (int i = 0; i < prop.arraySize; i++) prop.GetArrayElementAtIndex(i).vector2Value = values[i];
        }

        static void WriteVector3Array(SerializedProperty prop, Vector3[] values)
        {
            prop.arraySize = values?.Length ?? 0;
            for (int i = 0; i < prop.arraySize; i++) prop.GetArrayElementAtIndex(i).vector3Value = values[i];
        }

        static void WriteEnumArray(SerializedProperty prop, PerkFamily[] values)
        {
            prop.arraySize = values?.Length ?? 0;
            for (int i = 0; i < prop.arraySize; i++) prop.GetArrayElementAtIndex(i).intValue = (int)values[i];
        }

        static readonly string[] Chapter2To6Scenes =
        {
            "Assets/_Dev/Scenes/Dev.unity",
            "Assets/_Dev/Scenes/Chapter2_Harbor.unity",
            "Assets/_Dev/Scenes/Chapter3_Marsh.unity",
            "Assets/_Dev/Scenes/Chapter4_Jungle.unity",
            "Assets/_Dev/Scenes/Chapter5_Fortress.unity",
            "Assets/_Dev/Scenes/Chapter6_Volcano.unity",
        };

        /// <summary>
        /// 第 2〜6 章の GruntHordeConfig._excludeCenter / _excludeRadius を各シーンの BossArena に合わせて設定する。
        /// 【なぜ】ボス部屋（祭壇・聖骸アリーナ）に雑魚が湧いてしまう不具合を防ぐため。各シーンの BossArena の中心・半径＋10m を除外する。
        /// </summary>
        [MenuItem("Tinker/Musou/Setup Boss Exclude Areas (Ch2-Ch6)")]
        public static void SetupBossExcludeAreas()
        {
            string prevScene = EditorSceneManager.GetActiveScene().path;
            foreach (string path in Chapter2To6Scenes)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var horde = Object.FindFirstObjectByType<GruntHordeConfig>();
                var arenas = Object.FindObjectsByType<TinkerTinker.Boss.BossArena>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                if (horde == null || arenas == null || arenas.Length == 0)
                {
                    Debug.LogWarning($"[MusouChapterSetup] {path}: GruntHordeConfig または BossArena が見つかりません。");
                    continue;
                }
                TinkerTinker.Boss.BossArena mainArena = arenas[0];
                for (int i = 1; i < arenas.Length; i++)
                {
                    if (arenas[i].Radius > mainArena.Radius) mainArena = arenas[i];
                }
                float excludeRadius = mainArena.Radius + 10f;
                var so = new SerializedObject(horde);
                so.FindProperty("_excludeCenter").vector3Value = mainArena.Center;
                so.FindProperty("_excludeRadius").floatValue = excludeRadius;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(horde);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[MusouChapterSetup] {path}: BossArena({mainArena.name}) center={mainArena.Center} excludeRadius={excludeRadius:F1} を設定しました。");
            }
            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene))
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
        }

        /// <summary>
        /// 第 2 弾 B のシーン調整を一括適用する：
        ///  1) 第 6 章前座ボス「オルトロス」の MaxHp（最低 950）と攻撃威力（1.2 倍）を底上げして手応えを増す。
        ///  2) 第 3 章「霧の湿地」の MarshFogController の基本霧色を赤みを帯びた色へ寄せ、冒頭の「赤い霧」と見た目を一致させる。
        /// </summary>
        [MenuItem("Tinker/Musou/Tune Bosses And Marsh Fog (Batch 2B)")]
        public static void TuneBossesAndMarshFog()
        {
            string prevScene = EditorSceneManager.GetActiveScene().path;

            // 1) 第 6 章オルトロス強化
            var ch6 = EditorSceneManager.OpenScene("Assets/_Dev/Scenes/Chapter6_Volcano.unity", OpenSceneMode.Single);
            var bosses = Object.FindObjectsByType<TinkerTinker.Boss.BossView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var b in bosses)
            {
                if (b == null || string.IsNullOrEmpty(b.DisplayName) || !b.DisplayName.Contains("オルトロス")) continue;
                var so = new SerializedObject(b);
                var hpProp = so.FindProperty("_settings.MaxHp");
                if (hpProp != null && hpProp.floatValue < 920f)
                {
                    float oldHp = hpProp.floatValue;
                    hpProp.floatValue = Mathf.Round(Mathf.Max(950f, oldHp * 1.35f));
                    var attacks = so.FindProperty("_attacks");
                    if (attacks != null && attacks.isArray)
                    {
                        for (int i = 0; i < attacks.arraySize; i++)
                        {
                            var dmg = attacks.GetArrayElementAtIndex(i).FindPropertyRelative("Damage");
                            if (dmg != null && dmg.floatValue > 0f) dmg.floatValue = Mathf.Round(dmg.floatValue * 1.2f);
                        }
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(b);
                    EditorSceneManager.MarkSceneDirty(ch6);
                    EditorSceneManager.SaveScene(ch6);
                    Debug.Log($"[MusouChapterSetup] オルトロスを強化しました: MaxHp {oldHp:F0} -> {hpProp.floatValue:F0} (攻撃威力 1.2 倍)");
                }
                else
                {
                    Debug.Log($"[MusouChapterSetup] オルトロスは既に強化済みです (MaxHp={hpProp?.floatValue:F0})。");
                }
            }

            // 2) 第 3 章の霧の色を「赤い霧」と一致させる（冒頭からほのかに緋色が混じる霧色＋赤域の広がり）
            var ch3 = EditorSceneManager.OpenScene("Assets/_Dev/Scenes/Chapter3_Marsh.unity", OpenSceneMode.Single);
            var fog = Object.FindFirstObjectByType<TinkerTinker.Field.MarshFogController>();
            if (fog != null)
            {
                var so = new SerializedObject(fog);
                so.FindProperty("_fogColor").colorValue = new Color(0.24f, 0.12f, 0.11f, 1f);
                so.FindProperty("_fogColorRed").colorValue = new Color(0.32f, 0.06f, 0.05f, 1f);
                so.FindProperty("_redOuter").floatValue = 160f;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(fog);
                EditorSceneManager.MarkSceneDirty(ch3);
                EditorSceneManager.SaveScene(ch3);
                Debug.Log("[MusouChapterSetup] Chapter3_Marsh の MarshFogController を「赤い霧」トーンへ統一・保存しました。");
            }

            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene))
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
        }

        /// <summary>
        /// 第 3 弾：全 6 章の StageDefinition（冒頭あらすじ・目覚め直後の語り）を、
        /// 「主人公の目的（終われずに狂う聖骸を灰へ還して葬る）・なぜ戦うのか」（2026-12-12 WorldBible の言葉に揃えた）が一目で分かりノリ良く読める文章へ更新する。
        /// </summary>
        [MenuItem("Tinker/Musou/Refresh Story Lines (Batch 3)")]
        public static void RefreshStoryLines()
        {
            string[] guids = AssetDatabase.FindAssets("t:StageDefinition");
            int updated = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var stage = AssetDatabase.LoadAssetAtPath<TinkerTinker.Story.StageDefinition>(path);
                if (stage == null || string.IsNullOrEmpty(stage.RegionId)) continue;

                // 2026-12-12 物語の改訂（WorldBible 1 節「物語の因果」）：あらすじ・灯火の声・結末を一本の因果でつなぐ。
                // 都が「人の火」を捨てて「不滅の火」を入れた → 千年で澱んで緋の澱 → 死ねない民が遺兵に → 捨てられた人の火（熾火）が村の少女を灯守に選ぶ。
                // 「腐る」は使わない（澱む）。祓った後は蒼白ではなく、灰と夜明けの色。
                var lines = StoryLinesFor(stage.RegionId);
                if (lines.opening == null) continue;
                stage.OpeningLines = lines.opening;
                stage.GreetingLines = lines.greeting;
                stage.EndingLines = lines.ending;
                EditorUtility.SetDirty(stage);
                updated++;
                Debug.Log($"[MusouChapterSetup] {stage.RegionId} ({path}) のあらすじ・語り・結末を刷新しました。");
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[MusouChapterSetup] StageDefinition 計 {updated} 件を更新・保存しました。");
        }
    
        /// <summary>章ごとのあらすじ・灯火の声・結末（2026-12-12 改訂。WorldBible 1 節）。</summary>
        public static (string[] opening, string[] greeting, string[] ending) StoryLinesFor(string regionId) => regionId switch
        {
            "ch1" => (
                new[]
                {
                    "かつて空を治めた都アルケイアは、死を拒み、胸の「人の火」を「不滅の火」に替えた。",
                    "消えない火は千年かけて澱み、赤い熱――緋の澱となった。死ねない民は心を失い、遺兵となって彷徨う。",
                    "緋の澱が村まで届いた夜、祠に隠された最後の人の火――熾火が、ひとりの少女を灯守に選んだ。",
                    "不滅の火の炉は、五つの楔で閉ざされている。草原の楔を守る空門の古竜ウラノスを葬れ！",
                },
                new[]
                {
                    "……目を覚ましたのですね、灯守さん。",
                    "緋の澱が草原を呑み、遺兵――死ねなくなった都の民が、道を塞いでいます。",
                    "その火で斬ってあげてください。彼らはようやく、眠れるのです。空門の聖骸は、この道の先です。",
                    "……熾火は、あなたの命火を薪にして燃えます。どうか、燃え尽きる前に。",
                },
                new[]
                {
                    "古竜ウラノスの胸の不滅の火が、千年ぶりに消え、静かに灰へと還っていく。",
                    "帰らぬ王の船を待ち続けた空門の守り手は、ようやく眠りについた。",
                    "草原の楔の火も消え、炉の門の錠がひとつ外れた。草原に、久しく見なかった朝の色が差す。",
                    "だが遠く海の方角――沈んだ港の空に、同じ赤い熱が脈打っている。",
                    "灯守は熾火の眠る祠へと還り、次なる葬りの地へ向かう。",
                }),
            "ch2" => (
                new[]
                {
                    "次の地は、緋の澱に潮を狂わされ、海に沈んだ古い港町。",
                    "沖の祭殿では、空の船を迎えた水門の守り手――満潮の聖骸カルキノスが、沈んだ港を抱えて手放せずにいる。",
                    "港の広場を制圧して水門を開き、潮の引いた先で港の楔を守る聖骸を葬れ！",
                },
                new[]
                {
                    "……沈んだ港ですね。かつて白帆が並んだ石畳も、いまは暗い潮の底です。",
                    "東と西の水門が狂ったまま、千年のあいだ満ちた潮を呼び続けています。",
                    "……鳴らぬ鐘の音が、まだ海の底で響いている気がします。",
                },
                new[]
                {
                    "満潮を抱き続けた巨殻は灰へと還り、港の楔の火も消えた。炉の門の錠が、またひとつ外れる。",
                    "港に本来の潮の満ち引きが戻り、灯守は次なる葬りを求めて祠へと還る。",
                }),
            "ch3" => (
                new[]
                {
                    "浄水炉の楔から溢れた緋の澱が、赤い霧となって湿原を呑み込んでいる。",
                    "霧の奥では、かつて都に清い水を配った浄水炉の主――聖骸バトラクスが、澱みを呑み続けて異形と化している。",
                    "導きの灯りを頼りに赤い霧を突き進み、奥の祭殿で湿原の楔を守る聖骸を葬れ！",
                },
                new[]
                {
                    "……濃い赤い霧ですね。かつて都を潤した清らかな水も、いまは澱みに沈んでいます。",
                    "消えない火の霧が恐れるのは、いずれ消える人の火だけ。",
                    "古い灯籠にそっと熾火を分けてあげれば、霧も少しは退いてくれるはずです。",
                },
                new[]
                {
                    "澱みを呑み続けた浄水炉の主は灰へと還り、湿地に久しく見なかった月の光が差した。",
                    "名無き墓標に静けさが戻り、灯守は次なる葬りを求めて祠へと還る。",
                }),
            "ch4" => (
                new[]
                {
                    "深い密林の奥に眠る古代寺院も、緋の澱に侵されている。",
                    "跳ね橋と封印の扉の先では、届かぬ祈りを回し続ける古蛇の聖骸ナーガラジャが狂乱している。",
                    "立ちはだかる遺兵と使徒を突破し、祭壇の奥で寺院の楔を守る聖骸を葬れ！",
                },
                new[]
                {
                    "……千年の根に抱かれた、古い祈祷所ですね。",
                    "僧たちが消えて久しい今も、歯車だけは空へ祈りを刻み続けています。",
                    "屋根も、大樹の根も、すべてが古の巡礼路でした。……どうか足元にお気をつけて。",
                },
                new[]
                {
                    "祭壇の緋の澱は灰へと還り、古蛇ナーガラジャは石の眠りについた。",
                    "寺院の歯車は千年ぶりに静かに止まり、根の下に夜明けの光が差しこむ。",
                    "草原も、港も、湿地も、密林も。四つの地の聖骸は葬られた。",
                    "だが嵐の海の彼方と、不滅の火が生まれた火山炉の奥で、緋の澱はなお脈打っている。",
                    "灯守は次なる葬りを求め、祠へと還る。",
                    "つづく",
                }),
            "ch5" => (
                new[]
                {
                    "荒れ狂う雷雲の中心──空と海を支配する海上要塞にたどり着いた。",
                    "頂上の王座では、都が墜ちた日から戦い続ける嵐牙の聖骸テュポーンが、雷を従えて待ち受けている。",
                    "要塞の防衛線を一気に突破し、最後の楔を守る嵐の主を葬れ！",
                },
                new[]
                {
                    "……荒れる海のただなかに、都が墜ちた日の要塞が残っています。",
                    "嵐の夜ごと避雷針に雷が落ち、終わらぬ戦の備えを続けているのですね。",
                    "空の暗い渦の下には、絶えず雷が落ちてきます。……どうか、無理はなさらないで。",
                },
                new[]
                {
                    "雷は止み、嵐の海に静かな月が戻った。",
                    "避雷針の塔の赤い光は、千年ぶりに静かに消えていく。",
                    "沈んだ甲板の底から、最後の赤い熱が一筋、南の空へ流れていった。",
                    "海のはるか南、不滅の火が生まれた始原の炉が脈打っている。千年の永遠が始まった場所だ。",
                    "五つの楔の火はすべて消え、始原の炉の門が開いた。灯守は最後の儀を果たすため、祠へと還る。",
                    "つづく",
                }),
            "ch6" => (
                new[]
                {
                    "五つの楔が消え、ついに始原の炉の門が開いた。すべての火の源──始原の火山炉へ。",
                    "炉心の奥では、不滅の火を鋳造し、自ら炉に籠もって千年それを守り続けた古王アルケウスが待っている。",
                    "これが最後の葬りだ。命火を燃やし尽くしてでも、千年の永遠に終わりを告げよ！",
                },
                new[]
                {
                    "……ここが永遠の始まりにして、緋の澱の源――始原の火山炉です。",
                    "あなたが胸に抱くその熾火は、千年前に民が捨てた人の火の、最後のひと欠片。……私が、祠へ隠したものです。",
                    "下へ降りるほど、澱みの熱は濃くなります。……どうか、最後まで火種を絶やさぬように。",
                },
                new[]
                {
                    "千年燃え続けた不滅の火が、いま初めて、静かに消えた。",
                    "緋の澱は灰へと還り、止まっていたアルケイアの時間が、ようやく終わりを迎える。",
                    "胸の熾火もまた役目を終え、やわらかな火の粉となって空へ昇っていく。",
                    "永遠は澱み、灰のみが清い。",
                    "熾火の離れた胸には、少女自身の小さな火だけが、静かに灯っていた。",
                    "少女は生きて、新しい朝の中を、村へと帰っていった。",
                }),
            _ => (null, null, null),
        };

        /// <summary>
        /// 第 1〜6 章の MusouChapterConfig._allowedFamilies を ChapterBuilds.ForRegion の最新配分と同期して保存する。
        /// </summary>
        [MenuItem("Tinker/Musou/Sync Chapter Builds (Ch1-Ch6)")]
        public static void SyncChapterBuilds()
        {
            var entries = new (string file, string region, System.Collections.Generic.IReadOnlyCollection<PerkFamily> families)[]
            {
                ("MusouChapter_Ch1.asset", "ch1", ChapterBuilds.Chapter1),
                ("MusouChapter_Ch2.asset", "ch2", ChapterBuilds.Chapter2),
                ("MusouChapter_Ch3.asset", "ch3", ChapterBuilds.Chapter3),
                ("MusouChapter_Ch4.asset", "ch4", ChapterBuilds.Chapter4),
                ("MusouChapter_Ch5.asset", "ch5", ChapterBuilds.Chapter5),
                ("MusouChapter_Ch6.asset", "ch6", ChapterBuilds.Chapter6),
            };
            int updated = 0;
            foreach (var (file, region, famCol) in entries)
            {
                string path = DataFolder + "/" + file;
                var asset = AssetDatabase.LoadAssetAtPath<MusouChapterConfig>(path);
                if (asset == null)
                {
                    Debug.LogWarning($"[MusouChapterSetup] {path} が見つかりません。");
                    continue;
                }
                var families = new PerkFamily[famCol.Count];
                int idx = 0;
                foreach (var f in famCol) families[idx++] = f;
                var so = new SerializedObject(asset);
                WriteEnumArray(so.FindProperty("_allowedFamilies"), families);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
                updated++;
                Debug.Log($"[MusouChapterSetup] {path} ({region}) のビルド系統を {string.Join(", ", families)} に同期しました。");
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[MusouChapterSetup] MusouChapterConfig 計 {updated} 件のビルド配分を同期しました。");
        }

        /// <summary>
        /// 第 4 弾（ユーザー承認済み）：
        ///   ・全 6 章の使徒（中ボス 6 体：ヴァルガ・グラウコス・ネブラ・シラヌイ・テンペスタ・ヴルカン）を現在サイズ ×1.28 に拡大
        ///   ・第 3 章バトラクス（カエル）・第 4 章ナーガラジャ（蛇）・第 5 章テュポーン（サメ）を現在サイズ ×1.30 に拡大
        /// 2 回実行しても二重拡大されないよう、適用済みボスの子にマーカー（_ScaledBatch4）を残して冪等に保つ。
        /// </summary>
        [MenuItem("Tinker/Musou/Scale Apostles And Bosses (Batch 4)")]
        public static void ScaleApostlesAndBosses()
        {
            const string MarkerName = "_ScaledBatch4";
            string[] apostleKeys = { "ヴァルガ", "グラウコス", "ネブラ", "シラヌイ", "テンペスタ", "ヴルカン", "使徒" };
            string[] sacredKeys = { "バトラクス", "ナーガラジャ", "テュポーン" };

            string prevScene = EditorSceneManager.GetActiveScene().path;
            int scaledCount = 0;
            foreach (string path in Chapter2To6Scenes)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var bosses = Object.FindObjectsByType<TinkerTinker.Boss.BossView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                bool dirty = false;
                foreach (var b in bosses)
                {
                    if (b == null) continue;
                    string label = string.IsNullOrEmpty(b.DisplayName) ? b.name : b.DisplayName;
                    float factor = 1f;
                    if (!b.IsFinalBoss && ContainsAny(label, apostleKeys))
                        factor = 1.28f;
                    else if (b.IsFinalBoss && ContainsAny(label, sacredKeys))
                        factor = 1.30f;

                    if (factor <= 1.001f) continue;
                    if (b.transform.Find(MarkerName) != null)
                    {
                        Debug.Log($"[MusouChapterSetup] {path}: {label} は既にサイズ拡大済み (scale={b.transform.localScale})。");
                        continue;
                    }
                    Vector3 oldScale = b.transform.localScale;
                    b.transform.localScale = oldScale * factor;
                    var marker = new GameObject(MarkerName);
                    marker.transform.SetParent(b.transform, false);
                    marker.SetActive(false);
                    EditorUtility.SetDirty(b.transform);
                    dirty = true;
                    scaledCount++;
                    Debug.Log($"[MusouChapterSetup] {path}: {label} を ×{factor:F2} に拡大しました ({oldScale} -> {b.transform.localScale})。");
                }
                if (dirty)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
            }
            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene))
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
            Debug.Log($"[MusouChapterSetup] サイズ拡大完了: 計 {scaledCount} 体を更新しました。");
        }

        static bool ContainsAny(string text, string[] keys)
        {
            if (string.IsNullOrEmpty(text)) return false;
            foreach (var k in keys)
                if (text.IndexOf(k, System.StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        /// <summary>
        /// 第 3 章「霧の湿地」を 2 エリア → 3 エリア構成へ拡張する（2 回実行しても壊れない冪等設計）。
        /// 水車場(108, -42) と 使徒ネブラ(104, 100) の間の長い東道の中腹(114, 28)に新エリア 2「東の霧野」を挟み、
        /// MusouChapter_Ch3.asset と Chapter3_Marsh.unity の MusouRouteView（霧の門・導きの灯）を更新保存する。
        /// </summary>
        [MenuItem("Tinker/Musou/Expand Chapter 3 To Three Areas")]
        public static void ExpandChapter3ToThreeAreas()
        {
            const string ch3AssetPath = DataFolder + "/MusouChapter_Ch3.asset";
            const string ch3ScenePath = "Assets/_Dev/Scenes/Chapter3_Marsh.unity";

            var existing = AssetDatabase.LoadAssetAtPath<MusouChapterConfig>(ch3AssetPath);
            var waypoints = new Vector3[]
            {
                new Vector3(0f, 0f, -136f), new Vector3(-5f, 0f, -108f), new Vector3(3f, 0f, -76f),
                new Vector3(-12f, 0f, -42f), new Vector3(0f, 0f, -25f),
                new Vector3(38f, 1f, -18f), new Vector3(62f, 1f, -32f), new Vector3(85f, 1f, -40f), new Vector3(108f, 1f, -42f),
                new Vector3(112f, 2f, -16f), new Vector3(114f, 2f, 28f), new Vector3(110f, 2f, 60f),
                new Vector3(104f, 2f, 100f), new Vector3(90f, 3f, 104f), new Vector3(60f, 3f, 120f),
                new Vector3(26f, 3f, 136f), new Vector3(0f, 3f, 140f),
            };
            var families = new PerkFamily[ChapterBuilds.Chapter3.Count];
            int fi = 0;
            foreach (var f in ChapterBuilds.Chapter3) families[fi++] = f;

            EnsureAsset(
                ch3AssetPath,
                "ch3",
                new[] { 180, 200, 220 },
                new[]
                {
                    new Vector2(0f, -25f),
                    new Vector2(108f, -42f),
                    new Vector2(114f, 28f),
                    new Vector2(104f, 100f),
                    new Vector2(0f, 140f),
                },
                wavePlaza: 2,
                families,
                waypoints);

            string prevScene = EditorSceneManager.GetActiveScene().path;
            var scene = EditorSceneManager.OpenScene(ch3ScenePath, OpenSceneMode.Single);
            var route = Object.FindFirstObjectByType<MusouRouteView>();
            if (route == null)
            {
                Debug.LogError("[MusouChapterSetup] Chapter3_Marsh に MusouRouteView が見つかりません。");
                return;
            }

            var terrain = Terrain.activeTerrain;
            float SampleY(float x, float z) => terrain != null ? terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y : 2f;

            var so = new SerializedObject(route);
            var gatesProp = so.FindProperty("_gates");
            var guidesProp = so.FindProperty("_guides");

            // 既存の門を取得（[0]=水車場への霧, [1]=灯台坂への霧）
            TinkerTinker.Boss.FogGate gate0 = gatesProp.arraySize > 0 ? gatesProp.GetArrayElementAtIndex(0).objectReferenceValue as TinkerTinker.Boss.FogGate : null;
            TinkerTinker.Boss.FogGate gateLast = null;
            for (int i = 1; i < gatesProp.arraySize; i++)
            {
                var g = gatesProp.GetArrayElementAtIndex(i).objectReferenceValue as TinkerTinker.Boss.FogGate;
                if (g != null && g.name != "霧野への霧") gateLast = g;
            }

            // 新設の門「霧野への霧」を水車場→霧野の間(111, -8)に配置（既にあれば再利用）
            Transform existingGateTr = route.transform.Find("霧野への霧");
            TinkerTinker.Boss.FogGate midGate = existingGateTr != null ? existingGateTr.GetComponent<TinkerTinker.Boss.FogGate>() : null;
            if (midGate == null && gateLast != null)
            {
                var clone = Object.Instantiate(gateLast.gameObject, route.transform);
                clone.name = "霧野への霧";
                clone.transform.position = new Vector3(111f, SampleY(111f, -8f), -8f);
                clone.transform.rotation = Quaternion.Euler(0f, 5f, 0f);
                midGate = clone.GetComponent<TinkerTinker.Boss.FogGate>();
            }
            if (midGate != null && gate0 != null && gateLast != null)
            {
                gatesProp.arraySize = 4;
                gatesProp.GetArrayElementAtIndex(0).objectReferenceValue = gate0;
                gatesProp.GetArrayElementAtIndex(1).objectReferenceValue = midGate;
                gatesProp.GetArrayElementAtIndex(2).objectReferenceValue = gateLast;
                gatesProp.GetArrayElementAtIndex(3).objectReferenceValue = null;
            }

            // 導きの灯も 4 要素（水車場 / 霧野 / 使徒ネブラ / 聖骸）へ拡張
            Transform existingGuideTr = route.transform.Find("導きの灯_霧野");
            Light midGuide = existingGuideTr != null ? existingGuideTr.GetComponent<Light>() : null;
            Light templateGuide = guidesProp.arraySize > 0 ? guidesProp.GetArrayElementAtIndex(0).objectReferenceValue as Light : null;
            if (midGuide == null && templateGuide != null)
            {
                var gClone = Object.Instantiate(templateGuide.gameObject, route.transform);
                gClone.name = "導きの灯_霧野";
                gClone.transform.position = new Vector3(114f, SampleY(114f, 28f) + 6f, 28f);
                midGuide = gClone.GetComponent<Light>();
                if (midGuide != null) midGuide.enabled = false;
            }
            if (midGuide != null && guidesProp.arraySize >= 3)
            {
                var g0 = guidesProp.GetArrayElementAtIndex(0).objectReferenceValue as Light;
                var g1 = guidesProp.GetArrayElementAtIndex(1).objectReferenceValue as Light;
                var g2 = guidesProp.GetArrayElementAtIndex(guidesProp.arraySize - 1).objectReferenceValue as Light;
                if (g1 == midGuide && guidesProp.arraySize >= 4) g1 = guidesProp.GetArrayElementAtIndex(2).objectReferenceValue as Light;
                guidesProp.arraySize = 4;
                guidesProp.GetArrayElementAtIndex(0).objectReferenceValue = g0;
                guidesProp.GetArrayElementAtIndex(1).objectReferenceValue = midGuide;
                guidesProp.GetArrayElementAtIndex(2).objectReferenceValue = g1;
                guidesProp.GetArrayElementAtIndex(3).objectReferenceValue = g2;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(route);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene) && prevScene != ch3ScenePath)
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
            Debug.Log("[MusouChapterSetup] 第 3 章を 3 エリア構成（中央・水車場・東の霧野）へ拡張し保存しました。");
        }

        /// <summary>
        /// 第 3 章の使徒ネブラを狭い灯台の上(104, 16, 100 / 半径15m)から、
        /// 広くて平らな「止水の水車場」(108, 2, -42 / 半径24m)へ移し、
        /// 3 エリア構成を「中央の腐れ沼 → 白骨の森(半径30m) → 東の浮島・水車場前 → 使徒ネブラ(水車場) → 聖骸バトラクス」へ整える。
        /// </summary>
        [MenuItem("Tinker/Musou/Relocate Ch3 Nebula To Mill")]
        public static void RelocateChapter3NebulaToMill()
        {
            const string ch3AssetPath = DataFolder + "/MusouChapter_Ch3.asset";
            const string ch3ScenePath = "Assets/_Dev/Scenes/Chapter3_Marsh.unity";

            var waypoints = new Vector3[]
            {
                new Vector3(0f, 1f, -136f), new Vector3(-5f, 1f, -108f), new Vector3(3f, 0.6f, -76f),
                new Vector3(0f, 0f, -25f),
                new Vector3(-34f, 0.8f, -38f), new Vector3(-60f, 0.7f, -24f), new Vector3(-84f, 0.6f, -9f), new Vector3(-112f, 0.6f, -5f),
                new Vector3(-60f, 0.7f, -24f), new Vector3(-24f, 0.8f, -42f), new Vector3(28f, 0.8f, -14f), new Vector3(52f, 1.0f, -26f),
                new Vector3(85f, 2f, -40f), new Vector3(108f, 2f, -42f),
                new Vector3(112f, 2f, -16f), new Vector3(116f, 6f, 20f), new Vector3(110f, 12f, 60f),
                new Vector3(104f, 16f, 100f), new Vector3(60f, 10f, 120f), new Vector3(26f, 1.5f, 136f), new Vector3(0f, 1.5f, 140f),
            };
            var families = new PerkFamily[ChapterBuilds.Chapter3.Count];
            int fi = 0;
            foreach (var f in ChapterBuilds.Chapter3) families[fi++] = f;

            EnsureAsset(
                ch3AssetPath,
                "ch3",
                new[] { 180, 200, 220 },
                new[]
                {
                    new Vector2(0f, -25f),    // エリア 1：中央の腐れ沼
                    new Vector2(-112f, -5f),  // エリア 2：白骨の森（半径 30m の広大な平地）
                    new Vector2(52f, -26f),   // エリア 3：東の浮島〜水車場前
                    new Vector2(108f, -42f),  // 使徒ネブラ：止水の水車場（半径 24m・高さ 2m の平地）
                    new Vector2(0f, 140f),    // 聖骸バトラクス：霧の炉の祭殿
                },
                wavePlaza: 2,
                families,
                waypoints);

            string prevScene = EditorSceneManager.GetActiveScene().path;
            var scene = EditorSceneManager.OpenScene(ch3ScenePath, OpenSceneMode.Single);
            var terrain = Terrain.activeTerrain;
            float SampleY(float x, float z) => terrain != null ? terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y : 2f;

            // 1) 使徒ネブラを止水の水車場(108, y, -42)へ移動（西＝プレイヤーが来る方向を向かせる）
            var bosses = Object.FindObjectsByType<TinkerTinker.Boss.BossView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var b in bosses)
            {
                if (b == null || b.IsFinalBoss) continue;
                string label = string.IsNullOrEmpty(b.DisplayName) ? b.name : b.DisplayName;
                if (label.Contains("ネブラ") || label.Contains("Nebula"))
                {
                    Vector3 oldPos = b.transform.position;
                    b.transform.position = new Vector3(108f, SampleY(108f, -42f), -42f);
                    b.transform.rotation = Quaternion.Euler(0f, -80f, 0f);
                    EditorUtility.SetDirty(b.transform);
                    Debug.Log($"[MusouChapterSetup] 使徒ネブラを広い平地（止水の水車場）へ移動しました: {oldPos} -> {b.transform.position}");
                }
            }

            // 2) MusouRouteView の霧の門と導きの灯を新ルートに合わせて再配置
            var route = Object.FindFirstObjectByType<MusouRouteView>();
            if (route != null)
            {
                var so = new SerializedObject(route);
                var gatesProp = so.FindProperty("_gates");
                var guidesProp = so.FindProperty("_guides");

                // 門 0：白骨の森への入口(-60, -24)、門 1：東の浮島への入口(38, -18)、門 2：水車場（ネブラ）入口(85, -40)
                if (gatesProp.arraySize >= 3)
                {
                    var g0 = gatesProp.GetArrayElementAtIndex(0).objectReferenceValue as TinkerTinker.Boss.FogGate;
                    var g1 = gatesProp.GetArrayElementAtIndex(1).objectReferenceValue as TinkerTinker.Boss.FogGate;
                    var g2 = gatesProp.GetArrayElementAtIndex(2).objectReferenceValue as TinkerTinker.Boss.FogGate;
                    if (g0 != null) { g0.transform.position = new Vector3(-60f, SampleY(-60f, -24f), -24f); g0.transform.rotation = Quaternion.Euler(0f, -65f, 0f); EditorUtility.SetDirty(g0.transform); }
                    if (g1 != null) { g1.transform.position = new Vector3(38f, SampleY(38f, -18f), -18f); g1.transform.rotation = Quaternion.Euler(0f, 110f, 0f); EditorUtility.SetDirty(g1.transform); }
                    if (g2 != null) { g2.transform.position = new Vector3(85f, SampleY(85f, -40f), -40f); g2.transform.rotation = Quaternion.Euler(0f, 105f, 0f); EditorUtility.SetDirty(g2.transform); }
                }
                if (guidesProp.arraySize >= 4)
                {
                    Vector2[] guidePos = { new(-112f, -5f), new(52f, -26f), new(108f, -42f), new(0f, 140f) };
                    for (int i = 0; i < 4; i++)
                    {
                        var l = guidesProp.GetArrayElementAtIndex(i).objectReferenceValue as Light;
                        if (l == null) continue;
                        l.transform.position = new Vector3(guidePos[i].x, SampleY(guidePos[i].x, guidePos[i].y) + 6f, guidePos[i].y);
                        EditorUtility.SetDirty(l.transform);
                    }
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(route);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene) && prevScene != ch3ScenePath)
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
            Debug.Log("[MusouChapterSetup] 第 3 章の新ルート（中央→白骨の森→東の水車場前→ネブラ[水車場]→聖骸）を保存しました。");
        }

        /// <summary>
        /// 全 6 章のシーンを開いて、MusouChapterConfig・MusouRouteView・全 FogGate の配置と接続漏れを一斉監査する（シーンは変更しない）。
        /// </summary>
        [MenuItem("Tinker/Musou/Audit All Chapters Routes")]
        public static void AuditAllChaptersRoutes()
        {
            string prevScene = EditorSceneManager.GetActiveScene().path;
            foreach (string path in Chapter2To6Scenes)
            {
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var horde = Object.FindFirstObjectByType<GruntHordeConfig>();
                var route = Object.FindFirstObjectByType<MusouRouteView>();
                var allGates = Object.FindObjectsByType<TinkerTinker.Boss.FogGate>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                var arenas = Object.FindObjectsByType<TinkerTinker.Boss.BossArena>(FindObjectsInactive.Include, FindObjectsSortMode.None);

                var routeGateSet = new System.Collections.Generic.HashSet<TinkerTinker.Boss.FogGate>();
                string gatesSummary = "none";
                string alwaysSummary = "none";
                if (route != null)
                {
                    var rso = new SerializedObject(route);
                    var gp = rso.FindProperty("_gates");
                    var gList = new System.Collections.Generic.List<string>();
                    for (int i = 0; i < gp.arraySize; i++)
                    {
                        var g = gp.GetArrayElementAtIndex(i).objectReferenceValue as TinkerTinker.Boss.FogGate;
                        if (g != null) routeGateSet.Add(g);
                        gList.Add(g != null ? $"[{i}]{g.name}@({g.transform.position.x:F0},{g.transform.position.z:F0})" : $"[{i}]null");
                    }
                    gatesSummary = string.Join(", ", gList);
                    var ap = rso.FindProperty("_alwaysLocked");
                    var aList = new System.Collections.Generic.List<string>();
                    for (int i = 0; i < ap.arraySize; i++)
                    {
                        var g = ap.GetArrayElementAtIndex(i).objectReferenceValue as TinkerTinker.Boss.FogGate;
                        if (g != null) routeGateSet.Add(g);
                        aList.Add(g != null ? $"{g.name}@({g.transform.position.x:F0},{g.transform.position.z:F0})" : "null");
                    }
                    alwaysSummary = aList.Count > 0 ? string.Join(", ", aList) : "none";
                }

                var arenaGateSet = new System.Collections.Generic.HashSet<TinkerTinker.Boss.FogGate>();
                foreach (var a in arenas)
                {
                    var aso = new SerializedObject(a);
                    var agp = aso.FindProperty("_gates");
                    if (agp == null) continue;
                    for (int i = 0; i < agp.arraySize; i++)
                    {
                        var g = agp.GetArrayElementAtIndex(i).objectReferenceValue as TinkerTinker.Boss.FogGate;
                        if (g != null) arenaGateSet.Add(g);
                    }
                }

                var extraGates = new System.Collections.Generic.List<string>();
                foreach (var g in allGates)
                {
                    if (g == null || routeGateSet.Contains(g) || arenaGateSet.Contains(g)) continue;
                    string parent = g.transform.parent != null ? g.transform.parent.name : "root";
                    extraGates.Add($"{parent}/{g.name}@({g.transform.position.x:F0},{g.transform.position.z:F0})");
                }

                string cfgInfo = horde != null && horde.MusouChapter != null
                    ? $"{horde.MusouChapter.ChapterId} areas={horde.MusouChapter.ToLayout().AreaCount}"
                    : "MISSING_CFG";
                Debug.Log($"[Audit] {Path.GetFileNameWithoutExtension(path)} | {cfgInfo} | route={(horde != null && horde.MusouRoute == route ? "OK" : "MISMATCH")} | _gates=[{gatesSummary}] | alwaysLocked=[{alwaysSummary}] | extraFogGates=[{(extraGates.Count > 0 ? string.Join(", ", extraGates) : "none")}]");
            }
            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene))
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
        }

        /// <summary>
        /// 第 4 章「密林の寺院」を東西へ大きく巡る開けた平地 3 エリア構成（案 A：南参道 → 西の廃塔前 → 東の僧院前庭）へ刷新し、
        /// 各エリア間を 126〜152m 離しつつ、大塔の階段〜空中石橋〜蛇神の祭壇までの立体経由点（ProbeWaypoints）を細かく設定する。
        /// </summary>
        [MenuItem("Tinker/Musou/Expand Chapter 4 To Three Areas")]
        public static void ExpandChapter4ToThreeAreas()
        {
            const string ch4AssetPath = DataFolder + "/MusouChapter_Ch4.asset";
            var waypoints = new Vector3[]
            {
                new Vector3(0f, 4f, -170f),    // 参道口
                new Vector3(0f, 4f, -148f),    // エリア 1：南の密林参道（小寺院の手前・開けた平地）
                new Vector3(-35f, 4f, -108f),  // 西の廃塔への小道（入口）
                new Vector3(-62f, 4f, -78f),   // 西の廃塔への小道（中ほど）
                new Vector3(-82f, 4f, -52f),   // エリア 2：西の廃塔前の広場（距離約 126m）
                new Vector3(-40f, 4f, -64f),   // 中央遺跡へ戻る小道
                new Vector3(0f, 4f, -66f),     // 中央遺跡の十字路
                new Vector3(36f, 4f, -70f),    // 東の僧院への小道
                new Vector3(64f, 4f, -70f),    // エリア 3：東の僧院・大伽藍前庭（距離約 147m）
                new Vector3(32f, 4f, -38f),    // 跳ね橋方面へ北上
                new Vector3(0f, 4f, -8f),      // ナーガの参道（跳ね橋手前）
                new Vector3(0f, 6f, 20f),      // 跳ね橋
                new Vector3(0f, 6f, 46f),      // 外回廊の楼門
                new Vector3(0f, 6f, 68f),      // 使徒シラヌイ（内の中庭・距離約 152m）
                new Vector3(0f, 11f, 74f),     // 月の回廊の大階段
                new Vector3(0f, 18f, 82f),     // 月の回廊の基壇
                new Vector3(-17f, 18f, 86f),   // 大塔の外側階段の登り口
                new Vector3(-14f, 26f, 108f),  // 大塔 1 段目
                new Vector3(8f, 34f, 112f),    // 大塔 2 段目
                new Vector3(0f, 42f, 116f),    // 大塔てっぺん（石橋の入口）
                new Vector3(0f, 36f, 140f),    // 空中の石橋（中ほど）
                new Vector3(0f, 30f, 165f),    // 蛇神の祭壇の入口
                new Vector3(0f, 30f, 188f),    // 聖骸ナーガラジャ（蛇神の祭壇）
            };
            var families = new PerkFamily[ChapterBuilds.Chapter4.Count];
            int fi = 0;
            foreach (var f in ChapterBuilds.Chapter4) families[fi++] = f;

            EnsureAsset(
                ch4AssetPath,
                "ch4",
                new[] { 160, 180, 200 },
                new[]
                {
                    new Vector2(0f, -148f),  // エリア 1：南の密林参道（小寺院の手前）
                    new Vector2(-82f, -52f), // エリア 2：西の廃塔前の広場（約 126m）
                    new Vector2(64f, -70f),  // エリア 3：東の僧院・大伽藍前庭（約 147m）
                    new Vector2(0f, 68f),    // 使徒シラヌイ（内の中庭・約 152m）
                    new Vector2(0f, 188f),   // 聖骸ナーガラジャ（蛇神の祭壇）
                },
                wavePlaza: 2,
                families,
                waypoints);
            Debug.Log("[MusouChapterSetup] 第 4 章を東西へ大きく巡る 3 エリア構成（案 A）＋細かい立体経由点へ更新しました。");
        }

        /// <summary>
        /// 第 3 章の進行不能（旧 SealGate 2 枚＆道を塞ぐ霧の門）をすべて撤去し、
        /// 第 2 章カルキノスの MaxHp を適正化、さらに灯守の祠の会話＆第 3 章冒頭文見切れを修正保存する。
        /// </summary>
        [MenuItem("Tinker/Musou/Fix Ch3 Gates And Tune Karkinos")]
        public static void FixCh3GatesAndTuneKarkinos()
        {
            string prevScene = EditorSceneManager.GetActiveScene().path;

            // 1) 第 3 章：道を塞いでいた旧 SealGate と中間霧の門をすべて無効化＆MusouRoute._gates をクリア（結界リングで制御）
            var ch3 = EditorSceneManager.OpenScene("Assets/_Dev/Scenes/Chapter3_Marsh.unity", OpenSceneMode.Single);
            var route = Object.FindFirstObjectByType<MusouRouteView>();
            if (route != null)
            {
                var rso = new SerializedObject(route);
                var gp = rso.FindProperty("_gates");
                if (gp != null)
                {
                    for (int i = 0; i < gp.arraySize; i++)
                    {
                        var g = gp.GetArrayElementAtIndex(i).objectReferenceValue as TinkerTinker.Boss.FogGate;
                        if (g != null) g.gameObject.SetActive(false);
                        gp.GetArrayElementAtIndex(i).objectReferenceValue = null;
                    }
                }
                rso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(route);
            }
            var arenaGateSet = new System.Collections.Generic.HashSet<TinkerTinker.Boss.FogGate>();
            foreach (var arena in Object.FindObjectsByType<TinkerTinker.Boss.BossArena>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var aso = new SerializedObject(arena);
                var agp = aso.FindProperty("_gates");
                if (agp == null) continue;
                for (int i = 0; i < agp.arraySize; i++)
                    if (agp.GetArrayElementAtIndex(i).objectReferenceValue is TinkerTinker.Boss.FogGate g) arenaGateSet.Add(g);
            }
            int disabledCh3 = 0;
            var disabledNames = new System.Collections.Generic.List<string>();
            if (route != null)
            {
                // FogGate を持たない permanent=true の常時封鎖霧（白骨の森への封鎖霧・北参道の封鎖霧・根の洞近道の封鎖霧）も含めて無効化する。
                foreach (Transform child in route.transform)
                {
                    if (!child.gameObject.activeSelf) continue;
                    if (child.name.Contains("封鎖霧") || child.name.Contains("への霧"))
                    {
                        child.gameObject.SetActive(false);
                        disabledCh3++;
                        disabledNames.Add(child.name);
                    }
                }
            }
            foreach (var g in Object.FindObjectsByType<TinkerTinker.Boss.FogGate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (arenaGateSet.Contains(g)) continue;
                if (g.gameObject.activeSelf) { g.gameObject.SetActive(false); disabledCh3++; disabledNames.Add(g.name); }
            }
            EditorSceneManager.MarkSceneDirty(ch3);
            EditorSceneManager.SaveScene(ch3);
            Debug.Log($"[MusouChapterSetup] Chapter3_Marsh の進行を塞ぐ不要門・封鎖霧 {disabledCh3} 枚を無効化・保存しました: {string.Join(", ", disabledNames)}");

            // 2) 第 2 章：カルキノスの MaxHp を適正化（1050 へ引き下げ）
            var ch2 = EditorSceneManager.OpenScene("Assets/_Dev/Scenes/Chapter2_Harbor.unity", OpenSceneMode.Single);
            foreach (var bv in Object.FindObjectsByType<TinkerTinker.Boss.BossView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!bv.DisplayName.Contains("カルキノス")) continue;
                var bso = new SerializedObject(bv);
                var hpProp = bso.FindProperty("_settings.MaxHp");
                if (hpProp != null && hpProp.floatValue > 700f)
                {
                    float old = hpProp.floatValue;
                    hpProp.floatValue = 700f;
                    bso.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(bv);
                    EditorSceneManager.MarkSceneDirty(ch2);
                    EditorSceneManager.SaveScene(ch2);
                    Debug.Log($"[MusouChapterSetup] カルキノスの MaxHp を調整しました: {old:F0} -> 700");
                }
            }

            // 3) 灯守の祠（Hub_Shrine.asset）に灯火の声のカジュアルな会話・案内を追加し、第 3 章冒頭文の見切れを解消
            var hubStage = AssetDatabase.LoadAssetAtPath<TinkerTinker.Story.StageDefinition>("Assets/_Dev/Features/Story/Data/Hub_Shrine.asset");
            if (hubStage != null)
            {
                hubStage.GreetingSpeaker = "灯火の声";
                hubStage.GreetingLines = new[]
                {
                    "おかえり！ここは灯守の祠だよ。戦いの合間にひと息つける、僕たちの拠点なんだ。",
                    "並んでいる光の扉が各地の楔へつながってるよ。金色に光っている扉が次に向かう場所！",
                    "クリアした章の扉からは、前の記録を見たり最初の祝福を選んで再挑戦もできるよ。準備ができたら行こう！",
                };
                EditorUtility.SetDirty(hubStage);
            }
            var ch3Stage = AssetDatabase.LoadAssetAtPath<TinkerTinker.Story.StageDefinition>("Assets/_Dev/Features/Story/Data/Chapter3_MistMarsh.asset");
            if (ch3Stage != null)
            {
                ch3Stage.OpeningLines = new[]
                {
                    "浄水炉の楔から溢れた緋の澱が、赤い霧となって湿原を呑み込んでいる。",
                    "霧の奥では浄水炉の主――聖骸バトラクスが、澱みを呑み続けて異形と化している。",
                    "導きの灯りを頼りに赤い霧を突き進み、奥の祭殿で聖骸を葬れ！",
                };
                EditorUtility.SetDirty(ch3Stage);
            }
            AssetDatabase.SaveAssets();

            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene))
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
        }

        /// <summary>第 4 章の中ボス「使徒シラヌイ」の MaxHp を後半章にふさわしい手応え（1200）へ引き上げて保存する。</summary>
        [MenuItem("Tinker/Musou/Tune Ch4 Shiranui Hp")]
        public static void TuneCh4ShiranuiHp()
        {
            string prevScene = EditorSceneManager.GetActiveScene().path;
            var ch4 = EditorSceneManager.OpenScene("Assets/_Dev/Scenes/Chapter4_Jungle.unity", OpenSceneMode.Single);
            foreach (var bv in Object.FindObjectsByType<TinkerTinker.Boss.BossView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!bv.DisplayName.Contains("シラヌイ")) continue;
                var bso = new SerializedObject(bv);
                var hpProp = bso.FindProperty("_settings.MaxHp");
                if (hpProp != null)
                {
                    float old = hpProp.floatValue;
                    hpProp.floatValue = 1200f;
                    bso.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(bv);
                    EditorSceneManager.MarkSceneDirty(ch4);
                    EditorSceneManager.SaveScene(ch4);
                    Debug.Log($"[MusouChapterSetup] 使徒シラヌイの MaxHp を引き上げました: {old:F0} -> 1200");
                }
            }
            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene))
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
        }

        /// <summary>
        /// 第 5 章のテンペスタ戦広場（内郭）を塞いでいた中央の建物・階段・遮蔽物を撤去して開けた大闘技場にし、
        /// 聖骸テュポーンの硬さ・攻撃力・速度・攻撃判定（パリィの拾いやすさ）を適正化して保存する。
        /// </summary>
        [MenuItem("Tinker/Musou/Fix Ch5 Tempesta And Typhon")]
        public static void FixCh5TempestaAndTyphon()
        {
            string prevScene = EditorSceneManager.GetActiveScene().path;
            var ch5 = EditorSceneManager.OpenScene("Assets/_Dev/Scenes/Chapter5_Fortress.unity", OpenSceneMode.Single);
            int cleared = 0;

            // 1) 内郭 (0, 14, 15) のど真ん中を塞いでいた KeepHall・KeepHallStairs・屋上の主塔 Donjon を非アクティブ化して広い円形闘技場にする
            foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (tr.name == "KeepHall" || tr.name == "KeepHallStairs" || tr.name == "Donjon")
                {
                    tr.gameObject.SetActive(false);
                    cleared++;
                }
            }
            // 内郭中央（半径 20m 以内）の邪魔な遮蔽物と、KeepHall の屋上（y >= 16m）に浮いて残った旗・装飾・屋根パーツも一括で非アクティブ化
            var keepCenter = new Vector3(0f, 14f, 15f);
            foreach (var col in Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (col.isTrigger || col is TerrainCollider) continue;
                var go = col.gameObject;
                if (go.GetComponentInParent<TinkerTinker.Boss.BossView>() != null) continue;
                if (go.name.Contains("Bonfire") || go.name.Contains("Gate") || go.name.Contains("Fog") || go.name.Contains("Hook") || go.name.Contains("Rod")) continue;
                Vector3 p = col.bounds.center;
                float dx = p.x - keepCenter.x, dz = p.z - keepCenter.z;
                if (dx * dx + dz * dz <= 20f * 20f && p.y >= 13.5f && p.y <= 36f && col.bounds.size.y >= 1.2f && col.bounds.size.y <= 14f)
                {
                    go.SetActive(false);
                    cleared++;
                }
            }
            foreach (var rend in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var go = rend.gameObject;
                if (go.GetComponentInParent<TinkerTinker.Boss.BossView>() != null) continue;
                if (go.name.Contains("Bonfire") || go.name.Contains("Gate") || go.name.Contains("Fog") || go.name.Contains("Rod") || go.name.Contains("Wall") || go.name.Contains("Turret")) continue;
                Vector3 p = rend.bounds.center;
                float dx = p.x - keepCenter.x, dz = p.z - keepCenter.z;
                if (dx * dx + dz * dz <= 18f * 18f && rend.bounds.min.y >= 15.8f)
                {
                    go.SetActive(false);
                    cleared++;
                }
            }
            var tempesta = GameObject.Find("General_Tempesta");
            if (tempesta != null)
            {
                tempesta.transform.position = new Vector3(0f, 14f, 15f);
                EditorUtility.SetDirty(tempesta);
            }

            // 2) 嵐牙の聖骸テュポーン：HP 1050、体幹 210、攻撃倍率 0.85、速度緩和、接近距離短縮＆地上到達補正（頭上空振り防止）
            int hitboxesExpanded = 0;
            foreach (var bv in Object.FindObjectsByType<TinkerTinker.Boss.BossView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!bv.DisplayName.Contains("テュポーン")) continue;
                var bso = new SerializedObject(bv);
                bso.FindProperty("_settings.MaxHp").floatValue = 1050f;
                bso.FindProperty("_settings.MaxPoise").floatValue = 210f;
                bso.FindProperty("_settings.AttackPower").floatValue = 0.85f;
                bso.FindProperty("_settings.BaseSpeed").floatValue = 1.05f;
                bso.FindProperty("_settings.Phase2Speed").floatValue = 1.20f;
                bso.FindProperty("_settings.StopDistance").floatValue = 3.6f;
                bso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(bv);

                foreach (var hb in bv.GetComponentsInChildren<TinkerTinker.Combat.AttackHitbox>(true))
                {
                    var hso = new SerializedObject(hb);
                    var rProp = hso.FindProperty("_radius");
                    if (rProp != null) rProp.floatValue = Mathf.Clamp(rProp.floatValue, 1.25f, 1.85f);
                    var gProp = hso.FindProperty("_groundReachY");
                    if (gProp != null) gProp.floatValue = 1.15f;
                    hso.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(hb);
                    hitboxesExpanded++;
                }
            }

            // 3) 嵐の祭壇（ボスエリア）の見えない壁（EdgeWalls）と甲板内側の引っかかり柱コライダー（DeckPillar）を撤去
            int bossWallsRemoved = 0;
            var sharkArena = GameObject.Find("SharkArena");
            if (sharkArena != null)
            {
                var edgeWalls = sharkArena.transform.Find("EdgeWalls");
                if (edgeWalls != null && edgeWalls.gameObject.activeSelf)
                {
                    edgeWalls.gameObject.SetActive(false);
                    bossWallsRemoved++;
                }
                // 4つの島の階段（IslandStairs）の両脇に立っていた見た目なし・高さ 2.7m の透明手すり壁コライダー 8 枚も無効化する（Ramp は残す）。
                foreach (var tr in sharkArena.GetComponentsInChildren<Transform>(true))
                {
                    if (tr.name != "IslandStairs") continue;
                    foreach (Transform child in tr)
                    {
                        if (child.name != "Collider") continue;
                        var col = child.GetComponent<Collider>();
                        if (col != null && col.enabled) { col.enabled = false; bossWallsRemoved++; }
                    }
                }
                // SharkArena(0,0,182) の配下で TempleKit メッシュの見た目だけが z=+182m 二重加算されて北の海(z=353..375)へ飛び、
                // コライダーだけが甲板上に透明の壁として残っていたバグを修正：見た目をコライダーの位置へ戻す（子のワールド座標は保持）。
                foreach (var rend in sharkArena.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (rend.name != "IslandBase" && rend.name != "IslandStairs" && rend.name != "Base") continue;
                    if (rend.bounds.center.z < 260f) continue; // 既に補正済みならスキップ
                    var tr = rend.transform;
                    var childWorldPos = new System.Collections.Generic.List<(Transform t, Vector3 p, Quaternion r)>();
                    foreach (Transform c in tr) childWorldPos.Add((c, c.position, c.rotation));
                    tr.position -= new Vector3(0f, 0f, sharkArena.transform.position.z);
                    foreach (var item in childWorldPos) item.t.SetPositionAndRotation(item.p, item.r);
                    EditorUtility.SetDirty(tr);
                    bossWallsRemoved++;
                }
            }
            // 第 5 章の避雷針の塔 7 基の石台座（RodBase / RodBase2 計 14 個）も同じ親座標二重加算バグで見た目が 2 倍位置へ飛んでいたため補正する。
            var rodTowers = GameObject.Find("FortressArchitecture/RodTowers");
            if (rodTowers != null)
            {
                foreach (var rend in rodTowers.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (rend.name != "RodBase" && rend.name != "RodBase2") continue;
                    var col = rend.GetComponentInChildren<Collider>(false);
                    if (col == null || Vector3.Distance(rend.bounds.center, col.bounds.center) < 4f) continue;
                    var tr = rend.transform;
                    var parentPos = tr.parent != null ? tr.parent.position : Vector3.zero;
                    var childWorldPos = new System.Collections.Generic.List<(Transform t, Vector3 p, Quaternion r)>();
                    foreach (Transform c in tr) childWorldPos.Add((c, c.position, c.rotation));
                    tr.position -= parentPos;
                    foreach (var item in childWorldPos) item.t.SetPositionAndRotation(item.p, item.r);
                    EditorUtility.SetDirty(tr);
                    bossWallsRemoved++;
                }
            }
            foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (tr.name != "DeckPillar") continue;
                foreach (var col in tr.GetComponentsInChildren<Collider>(false))
                {
                    if (col.enabled) { col.enabled = false; bossWallsRemoved++; }
                }
            }

            EditorSceneManager.MarkSceneDirty(ch5);
            EditorSceneManager.SaveScene(ch5);
            Debug.Log($"[MusouChapterSetup] 第5章調整完了: 内郭障害物撤去={cleared}個, ボス部屋見えない壁撤去={bossWallsRemoved}個, テュポーン(HP1050/Poise210/Atk0.85/Stop3.6), Hitbox拡大={hitboxesExpanded}個");

            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene))
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
        }
    }
}

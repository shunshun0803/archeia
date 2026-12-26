using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Video;

namespace TinkerTinker.Story.EditorTools
{
    /// <summary>
    /// エンディングムービーを第 6 章のシーンに組み立てる（メニュー <c>Tinker/Story/Build Ending Movie</c>）。
    /// 再生の仕組みはオープニングと同じ <see cref="OpeningMovie"/>（カットの並びをコードで再生する）を 2 つ目として置き、
    /// StageConfig の EndingMovie に入れる。StoryPresenter が「アルケウス撃破 → 結果画面 → このムービー → スタッフロール」とつなぐ。
    ///
    /// 【カメラ】戦いが終わった時に灯守がどこに立っているかは決まらないので、3D のカットは全部プレイヤー基準（Relative）で書く。
    /// 【仮組み】脚本 v2（Docs/Notes/Movies.md の E1〜E6）の尺と曲（Movie_Ending、120 秒）を確かめる段階。
    ///   E3 の「五つの地の夜明け」は各章で撮った夜明けの空撮（Story/OpeningClips/chN_dawn.mp4）。
    ///   E4 の巫女（光の人影 MovieSpirit）・E5 の昇る熾火（MovieEmberOrb）・E2 の冷えていく溶岩（LavaCool）は本番の画。
    /// </summary>
    public static class EndingMovieBuilder
    {
        const string ScenePath = "Assets/_Dev/Scenes/Chapter6_Volcano.unity";
        const string RootName = "EndingMovie";

        [MenuItem("Tinker/Story/Build Ending Movie")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            // 他の作業のシーンを保存しない。保存済みの第 6 章を単独で開いた状態だけで組み立てる。
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath || scene.isDirty || EditorSceneManager.sceneCount != 1)
            {
                Debug.LogWarning("[EndingMovieBuilder] 保存済みの第 6 章（Chapter6_Volcano）を単独で開いてから実行してください。");
                return;
            }
            var shots = Shots();
            foreach (var shot in shots)
            {
                if (shot.Seconds > 0f) continue;
                Debug.LogError("[EndingMovieBuilder] 各章の映像（Story/OpeningClips）がそろっていません。");
                return;
            }

            var root = GameObject.Find(RootName);
            if (root == null) root = new GameObject(RootName);
            var movie = root.GetComponent<OpeningMovie>();
            if (movie == null) movie = root.AddComponent<OpeningMovie>();
            // 竜も遺跡も使わない。題は最後に 6 秒（そのままスタッフロールへ）。
            movie.Configure(shots, null, null);
            // 光の人影（巫女）は灯守の正面 2.6m に、灯守の方を向いて立つ。熾火の玉・溶岩の冷え・空は同じ部品。
            var spirit = OpeningMovieBuilder.BuildSpiritActor(root.transform);
            movie.ConfigureActors(spirit, new Vector3(0f, 0f, 2.6f), OpeningMovieBuilder.EmberMaterial(), Object.FindFirstObjectByType<TinkerTinker.Field.SkyAtmosphere>());
            movie.ConfigureTitle("ARCHEIA", "─ The Ember Rite ─", 6f, ruinsStartPure: false);
            EditorUtility.SetDirty(movie);

            var stage = Object.FindFirstObjectByType<StageConfig>();
            if (stage != null)
            {
                stage.SetEndingMovie(movie);
                EditorUtility.SetDirty(stage);
            }
            else Debug.LogWarning("[EndingMovieBuilder] StageConfig がありません。ムービーは流れません。");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[EndingMovieBuilder] エンディングムービー（脚本 v2・約 113 秒）を組み立てました。");
        }

        /// <summary>映像のカットを決めた秒数ぴったりに見せる（短い映像はゆっくり再生して伸ばす）。</summary>
        static MovieShot Timed(string name, string subtitle, float seconds)
        {
            var clip = AssetDatabase.LoadAssetAtPath<VideoClip>(OpeningMovieBuilder.ClipDir + name + ".mp4");
            if (clip == null) return new MovieShot { Seconds = 0f };
            float len = (float)clip.length;
            return new MovieShot
            {
                Seconds = seconds, Video = clip, Subtitle = subtitle,
                VideoSpeed = len < seconds ? Mathf.Max(0.3f, len / seconds) : 1f,
            };
        }

        /// <summary>
        /// カットの並び（題を含め約 113 秒）。座標はプレイヤー基準：x＝右、y＝上、z＝プレイヤーの前（足元が原点）。
        /// 曲（ED A-1）は 0〜26 秒が静かなピアノ、26 秒から弦で広がり、64 秒で一度静まる（巫女の別れ）、106 秒から引いて 113 秒で消える
        /// （ファイルは 120 秒だが終わりの 7 秒は無音。題をその余韻に重ねるため、E5・E6 を詰めて 113 秒で終える）。
        /// </summary>
        static MovieShot[] Shots() => new[]
        {
            // E1（0〜12）戦いの終わった炉心。灰が降る中、灯守がひとり立っている。背中から回り込む。
            new MovieShot
            {
                Seconds = 12f, Fov = 40f, Relative = true,
                From = new Vector3(-3.2f, 1.7f, -4.2f), To = new Vector3(-1.6f, 1.6f, -3.0f),
                LookFrom = new Vector3(0f, 1.3f, 0f), LookTo = new Vector3(0f, 1.45f, 0.5f),
            },
            // E2（12〜26）炉心の空撮：溶岩が冷えて黒い岩へ（割れ目の光が消え、赤い灯りが弱まる）。真上へ引いていく。
            new MovieShot
            {
                // 高く引いて、台座を囲む溶岩の海（LavaSea）まで見せる（低いと赤い地面しか映らず、冷えるのが分からなかった）。
                Seconds = 14f, Fov = 55f, Relative = true, Event = MovieEvent.LavaCool, EventAt = 0.8f,
                From = new Vector3(0f, 16f, -12f), To = new Vector3(0f, 60f, -38f),
                LookFrom = new Vector3(0f, 0f, 6f), LookTo = new Vector3(0f, 0f, 14f),
                Subtitle = "千年燃え続けた不滅の火が、初めて静かに消えた。",
            },
            // E3（26〜60）五つの地に朝が来る：草原・港・湿地・寺院・要塞の夜明けの空撮（Tinker/Story/Capture Ending Dawn Clips で撮る。
            //   聖骸を葬った後と同じ夜明けの空、敵・赤い霧・澱の柱は消してある）。1 本 6.8 秒、短い映像は少しゆっくり流す。
            Timed("ch1_dawn", "止まっていたアルケイアの時間が、ようやく動き出す。", 6.8f),
            Timed("ch2_dawn", "", 6.8f),
            Timed("ch3_dawn", "", 6.8f),
            Timed("ch4_dawn", "", 6.8f),
            Timed("ch5_dawn", "", 6.8f),
            // E4（60〜80）灯守の前（2.6m）に、灯火の声（初代の巫女）の光の人影が現れ、一言のあと火の粉になってほどける。
            //   二人を横から（灯守の右手側）ゆっくり寄って撮る。
            new MovieShot
            {
                Seconds = 20f, Fov = 36f, Relative = true,
                Event = MovieEvent.SpiritAppear, EventAt = 0.5f,
                Event2 = MovieEvent.SpiritDissolve, Event2At = 14.5f,
                From = new Vector3(3.6f, 1.5f, 1.3f), To = new Vector3(2.6f, 1.5f, 1.3f),
                LookFrom = new Vector3(0f, 1.35f, 1.3f), LookTo = new Vector3(0f, 1.4f, 1.3f),
                Subtitle = "灯火の声「……ありがとう。これで、私も眠れます。」",
            },
            // E5（80〜96）胸の熾火が胸を離れ、空へ昇って消える。灯守は生きて見上げる。低い所から見上げる。
            new MovieShot
            {
                Seconds = 16f, Fov = 42f, Relative = true,
                Event = MovieEvent.OrbAtPlayer, EventAt = 0.5f,
                Event2 = MovieEvent.OrbRise, Event2At = 3.5f,
                From = new Vector3(1.3f, 0.6f, 1.9f), To = new Vector3(0.9f, 0.7f, 1.4f),
                LookFrom = new Vector3(0f, 1.5f, 0f), LookTo = new Vector3(0f, 5f, 1.5f),
                Subtitle = "胸の熾火もまた役目を終え、空へと還っていく。",
            },
            // E6（96〜107）朝日と後ろ姿。背中から離れていき、正面の低い朝日を見る（MorningSky）。題（107〜113）→ スタッフロール。
            new MovieShot
            {
                Seconds = 11f, Fov = 45f, Relative = true, MorningSky = true,
                // 低い所から見上げて、後ろ姿の向こうを朝の空で満たす（高い所からだと炉の暗い岩壁しか映らなかった）。
                From = new Vector3(-1.1f, 0.5f, -3.0f), To = new Vector3(-0.7f, 0.7f, -6.0f),
                LookFrom = new Vector3(0.2f, 1.6f, 0f), LookTo = new Vector3(0.4f, 2.1f, 0f),
                Subtitle = "永遠は澱み、灰のみが清い。",
            },
        };
    }
}

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Video;

namespace TinkerTinker.Story.EditorTools
{
    /// <summary>
    /// オープニングムービー（<see cref="OpeningMovie"/>）を第 1 章のシーンに組み立てる（メニュー <c>Tinker/Story/Build Opening Movie</c>）。
    /// シーンの <c>OpeningMovie</c> を作り直し、見た目だけの竜（ゲームの竜を複製して頭脳・当たり判定・演出部品を外した物）と
    /// カットの並びを入れ、StageConfig に登録する。カメラの位置は第 1 章の地形（遺跡・平原・中庭）の座標で書く。
    /// </summary>
    public static class OpeningMovieBuilder
    {
        const string ScenePath = "Assets/_Dev/Scenes/Dev.unity";
        const string RootName = "OpeningMovie";
        public const string ClipDir = "Assets/_Dev/Features/Story/OpeningClips/";

        [MenuItem("Tinker/Story/Build Opening Movie")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            // 他の作業のシーンを保存しない。単独で保存済みの第1章を開いた状態だけで組み立てる。
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath || scene.isDirty || EditorSceneManager.sceneCount != 1)
            {
                Debug.LogWarning("[OpeningMovieBuilder] 保存済みの第1章を単独で開いてから実行してください。");
                return;
            }
            var shots = Shots();
            foreach (var shot in shots)
            {
                // 映像のカットは長さを撮った映像に合わせる。映像が無ければ（Capture Opening Clips 未実行）組み立てない。
                if (shot.Seconds > 0f) continue;
                Debug.LogError("[OpeningMovieBuilder] 第2〜6章の映像がそろっていません。先に Tinker/Story/Capture Opening Clips を実行してください。");
                return;
            }

            // 既存の撮影用の竜と StageConfig の参照を再利用し、カットだけを更新する。
            var root = GameObject.Find(RootName);
            if (root == null) root = new GameObject(RootName);

            var arena = Object.FindFirstObjectByType<TinkerTinker.Boss.BossArena>();
            // 竜は名前で探す（光の人影も Animator を持つので、GetComponentInChildren だと人影を拾ってしまう）。
            var dragonT = root.transform.Find("DragonActor");
            var dragon = dragonT != null ? dragonT.GetComponent<Animator>() : null;
            if (dragon == null) dragon = BuildDragonActor(root.transform);
            var movie = root.GetComponent<OpeningMovie>();
            if (movie == null) movie = root.AddComponent<OpeningMovie>();
            movie.Configure(shots, dragon, arena);
            // 光の人影（巫女）は、倒れた少女の頭の先 4.5m に立つ（プレイヤー基準）。
            var spirit = BuildSpiritActor(root.transform);
            movie.ConfigureActors(spirit, new Vector3(0f, 0f, 4.5f), EmberMaterial(), Object.FindFirstObjectByType<TinkerTinker.Field.SkyAtmosphere>());
            movie.ConfigureTitle("ARCHEIA", "─ The Ember Rite ─", 10f, ruinsStartPure: true);
            EditorUtility.SetDirty(movie);

            var stage = Object.FindFirstObjectByType<StageConfig>();
            if (stage != null)
            {
                stage.SetOpeningMovie(movie);
                EditorUtility.SetDirty(stage);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[OpeningMovieBuilder] オープニングムービー（脚本 v2・約 80 秒）を組み立てました。");
        }

        /// <summary>
        /// 見た目だけの竜：シーンの竜（Boss_SciFiDragon）を複製し、ゲームの部品（頭脳・当たり判定・ロックオン・演出・当たりの軌跡）を外す。
        /// Animator は実時間で動かす（ムービーの間に時間が止まっても動くように）。遺跡の竜の居場所（同じ位置と向き）に置く。
        /// </summary>
        static Animator BuildDragonActor(Transform parent)
        {
            var src = GameObject.Find("Boss_SciFiDragon");
            if (src == null) { Debug.LogWarning("[OpeningMovieBuilder] Boss_SciFiDragon がありません。竜は映りません。"); return null; }
            var actor = Object.Instantiate(src, parent);
            actor.name = "DragonActor";
            actor.transform.SetPositionAndRotation(src.transform.position, src.transform.rotation);
            actor.transform.localScale = src.transform.lossyScale;
            // 演出部品の子（剣閃・ブレス）は外す。
            foreach (var n in new[] { "Trail_Tail", "Trail_ClawL", "Trail_ClawR", "Trail_Head", "Breath" })
            {
                var c = actor.transform.Find(n);
                if (c != null) Object.DestroyImmediate(c.gameObject);
            }
            // ゲームの部品（自作の MonoBehaviour 全部）と当たり判定を外す。依存の順に何度か回す（RequireComponent で消せない物がある）。
            for (int pass = 0; pass < 4; pass++)
            {
                foreach (var mb in actor.GetComponentsInChildren<MonoBehaviour>(true))
                    if (mb != null && mb.GetType().Namespace != null && mb.GetType().Namespace.StartsWith("TinkerTinker")) Object.DestroyImmediate(mb);
                foreach (var mb in actor.GetComponentsInChildren<MonoBehaviour>(true))
                    if (mb != null && mb.GetType().Namespace != null && mb.GetType().Namespace.StartsWith("VContainer")) Object.DestroyImmediate(mb);
            }
            foreach (var c in actor.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var rb in actor.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            foreach (var l in actor.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l.gameObject);
            var animator = actor.GetComponent<Animator>();
            if (animator != null)
            {
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = false;
            }
            // 地面に立たせる（ゲームの竜は登場前は上空にいるが、ムービーでは遺跡の床で眠っている）。
            Vector3 p = actor.transform.position;
            if (Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out var hit, 80f, LayerMask.GetMask("Default", "Environment"), QueryTriggerInteraction.Ignore))
                actor.transform.position = new Vector3(p.x, hit.point.y, p.z);
            actor.SetActive(false);
            return animator;
        }

        // ---------------------------------------------------------------- 光の人影（巫女）と熾火の粒（両方のムービーで使う）

        const string SpiritMaterialPath = "Assets/_Dev/Features/Story/Data/SpiritGlow.mat";

        /// <summary>光の人影のマテリアル（Tinker/SpiritGlow、琥珀の輪郭の光）。無ければ作る。</summary>
        internal static Material SpiritMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(SpiritMaterialPath);
            if (mat != null) return mat;
            var shader = Shader.Find("Tinker/SpiritGlow");
            if (shader == null) { Debug.LogError("[OpeningMovieBuilder] シェーダー Tinker/SpiritGlow がありません。"); return null; }
            mat = new Material(shader) { name = "SpiritGlow" };
            mat.SetColor("_Color", new Color(1.6f, 0.9f, 0.35f, 1f));
            AssetDatabase.CreateAsset(mat, SpiritMaterialPath);
            return mat;
        }

        /// <summary>熾火の光の玉の粒：AshFx の火の粉と同じマテリアル（加算の粒）。</summary>
        internal static Material EmberMaterial()
        {
            var ash = Object.FindFirstObjectByType<TinkerTinker.CombatVfx.AshFx>();
            if (ash == null) { Debug.LogWarning("[OpeningMovieBuilder] AshFx がありません。熾火の玉は出ません（Tinker/Story/Wire Ash And Dawn を先に）。"); return null; }
            return new SerializedObject(ash).FindProperty("_emberMaterial").objectReferenceValue as Material;
        }

        const string SpiritIdleSource = "Assets/Frank_Slash_Pack/Assets/Animations/Frank_SlashPack_Sword2/FBX_Animation_Pack/Frank_Sword2_01_Equip.FBX";
        const string SpiritIdlePath = "Assets/_Dev/Animation/Frank/SpiritIdle.anim";
        const string SpiritControllerPath = "Assets/_Dev/Features/Story/Data/SpiritIdle.controller";

        /// <summary>
        /// 巫女の立ち姿（剣を収めた待機）だけを繰り返す Animator Controller。無ければ作る。
        /// 【なぜ専用か】主人公の待機は剣の構えで、上体が約 13 度前に傾く。巫女は戦う人ではなく祈る人なので、
        /// 足をそろえて背筋を伸ばした立ち姿にする（2026-12-12 の指摘）。動きは 0.6 倍で、ゆっくりした呼吸に見せる。
        /// </summary>
        static RuntimeAnimatorController SpiritController()
        {
            var made = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(SpiritControllerPath);
            if (made != null) return made;
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(SpiritIdlePath);
            if (clip == null)
            {
                AnimationClip source = null;
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(SpiritIdleSource))
                    if (o is AnimationClip c && c.name == "Frank_Sword2@Unequip_Idle") source = c;
                if (source == null) { Debug.LogWarning("[OpeningMovieBuilder] 巫女の立ち姿のモーションが見つかりません（主人公の待機のまま）。"); return null; }
                // 元の素材は変えず、複製にだけ繰り返しの設定を入れる（Loop Pose で始めと終わりの差もならす）。
                clip = Object.Instantiate(source);
                clip.name = "SpiritIdle";
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = true;
                settings.loopBlend = true;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                AssetDatabase.CreateAsset(clip, SpiritIdlePath);
            }
            made = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(SpiritControllerPath);
            var state = made.AddMotion(clip);
            state.name = "SpiritIdle";
            state.speed = 0.6f;
            AssetDatabase.SaveAssets();
            return made;
        }

        /// <summary>
        /// 光の人影の役者：シーンの主人公（PlayerView）を複製し、骨と Animator と体の見た目（SkinnedMeshRenderer）だけを残す。
        /// 頭脳・入力・当たり判定・剣・揺れもの・演出の部品は全部外す（竜の役者と同じ考え方）。表示されていない古いメッシュも外す。
        /// 体のマテリアルは全部 SpiritGlow へ。Animator は巫女専用の静かな立ち姿（SpiritController）を実時間で再生する。作り直すたびに古い物は消す。
        /// </summary>
        internal static MovieSpirit BuildSpiritActor(Transform parent)
        {
            var old = parent.Find("SpiritActor");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var pv = Object.FindFirstObjectByType<TinkerTinker.PlayerController.PlayerView>();
            var srcAnim = pv != null ? pv.GetComponentInChildren<Animator>() : null;
            var mat = SpiritMaterial();
            if (srcAnim == null || mat == null) { Debug.LogWarning("[OpeningMovieBuilder] 主人公が見つからないので、光の人影は出ません。"); return null; }

            var actor = Object.Instantiate(srcAnim.gameObject, parent);
            actor.name = "SpiritActor";
            // 表示されていない古いメッシュ（差し替え前の顔・服）は、元で見えている物だけを残す。
            var srcSmr = srcAnim.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var dstSmr = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var keep = new System.Collections.Generic.List<Renderer>();
            for (int i = 0; i < dstSmr.Length && i < srcSmr.Length; i++)
            {
                if (!srcSmr[i].gameObject.activeInHierarchy || !srcSmr[i].enabled) { Object.DestroyImmediate(dstSmr[i]); continue; }
                var mats = new Material[dstSmr[i].sharedMaterials.Length];
                for (int m = 0; m < mats.Length; m++) mats[m] = mat;
                dstSmr[i].sharedMaterials = mats;
                dstSmr[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                dstSmr[i].receiveShadows = false;
                dstSmr[i].updateWhenOffscreen = true;
                keep.Add(dstSmr[i]);
            }
            // 残すのは Transform・Animator・SkinnedMeshRenderer だけ。依存の順に何度か回す（RequireComponent で先に消せない物がある）。
            for (int pass = 0; pass < 6; pass++)
            {
                foreach (var mb in actor.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null) Object.DestroyImmediate(mb);
                foreach (var c in actor.GetComponentsInChildren<Component>(true))
                {
                    if (c == null || c is Transform || c is Animator || c is SkinnedMeshRenderer) continue;
                    if (c is ParticleSystemRenderer) continue; // ParticleSystem と一緒に消える
                    Object.DestroyImmediate(c);
                }
            }
            var animator = actor.GetComponent<Animator>();
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
            var calm = SpiritController();
            if (calm != null) animator.runtimeAnimatorController = calm;
            var spirit = actor.AddComponent<MovieSpirit>();
            spirit.Configure(keep.ToArray(), animator, Object.FindFirstObjectByType<TinkerTinker.CombatVfx.AshFx>());
            actor.SetActive(false);
            return spirit;
        }

        static float Ground(float x, float z)
        {
            var t = Terrain.activeTerrain;
            return t != null ? t.SampleHeight(new Vector3(x, 0f, z)) + t.transform.position.y : 0f;
        }

        static Vector3 G(float x, float h, float z) => new Vector3(x, Ground(x, z) + h, z);

        /// <summary>映像のカット：長さは映像そのもの。映像が無ければ Seconds=0 にして呼び出し側へ知らせる。</summary>
        static MovieShot Clip(string name, string subtitle, float maxSeconds = float.PositiveInfinity)
        {
            var clip = AssetDatabase.LoadAssetAtPath<VideoClip>(ClipDir + name + ".mp4");
            return new MovieShot { Seconds = clip != null ? Mathf.Min((float)clip.length, maxSeconds) : 0f, Video = clip, Subtitle = subtitle };
        }

        /// <summary>映像のカットを、決めた秒数ぴったりに見せる（映像が短ければゆっくり再生して伸ばす）。</summary>
        static MovieShot Timed(string name, string subtitle, float seconds, bool hardCut = false)
        {
            var clip = AssetDatabase.LoadAssetAtPath<VideoClip>(ClipDir + name + ".mp4");
            if (clip == null) return new MovieShot { Seconds = 0f };
            float len = (float)clip.length;
            return new MovieShot
            {
                Seconds = seconds, Video = clip, Subtitle = subtitle, HardCut = hardCut,
                VideoSpeed = len < seconds ? Mathf.Max(0.3f, len / seconds) : 1f,
            };
        }

        /// <summary>
        /// カットの並び（脚本 v2：Docs/Notes/Movies.md の O1〜O9。題を含め約 80 秒）。曲（Movie_Opening、80 秒）の山に合わせる：
        /// 0〜28 秒は静かな入り（都 → 澱み）、28〜44 秒は曲の太鼓に乗せて六つの地を暗転なしで連打、64 秒から曲が引いて目覚め、70 秒から題。
        /// 座標は第 1 章：遺跡の中心 (0,*,62)・竜 (10,*,62) 西向き、中庭のプレイヤー（倒れている）。
        /// O1 は画面の上の火の粉、O6 は光の人影（巫女）と熾火の玉（MovieSpirit / MovieEmberOrb）。
        /// </summary>
        static MovieShot[] Shots()
        {
            Vector3 dragonHead = G(4f, 6.5f, 62f);
            return new[]
            {
                // O1（0〜5）闇に琥珀の火の粉が 1 つ灯り、ゆっくり落ちる（画面の上に描く）。
                new MovieShot { Seconds = 5f, Black = true, UiEmber = true },
                // O2（5〜13）空の都：夜の空撮で平原の向こうの遺跡へ降りていく（遺跡はまだ蒼白の光）。
                new MovieShot
                {
                    Seconds = 8f, Fov = 45f, ShowDragon = true, PaleSky = true, // 蒼白の律が満ちていた頃の青白い空
                    From = G(-12f, 70f, -150f), To = G(-6f, 48f, -105f),
                    LookFrom = G(0f, 0f, 30f), LookTo = G(4f, 6f, 60f),
                    Subtitle = "かつて、空を治めた都があった。",
                },
                // O3（13〜20）始原の炉の奥（第 6 章の映像をゆっくり）。
                Timed("ch6_world", "都は死を拒み、胸の「人の火」を、消えない火に替えた。", 7f),
                // O4（20〜28）遺跡の光が蒼白から赤へ濁る。眠る聖骸の脇から。
                new MovieShot
                {
                    Seconds = 8f, Fov = 38f, ShowDragon = true, Event = MovieEvent.RuinsTurnRed, EventAt = 2.5f,
                    From = G(-7f, 3.5f, 73f), To = G(-3f, 3.2f, 70f),
                    LookFrom = G(10f, 4f, 62f), LookTo = G(10f, 5f, 62f),
                    Subtitle = "だが、消えない火は澱む。千年の澱みは、赤い熱となって溢れ出した。",
                },
                // O5（28〜44）六つの地の連打（字幕なし、暗転なし）。古竜の咆哮から。
                new MovieShot
                {
                    Seconds = 2.5f, Fov = 52f, ShowDragon = true, Event = MovieEvent.DragonRoar, EventAt = 0.2f,
                    From = G(-2f, 1.2f, 59f), To = G(-1f, 1.0f, 60.5f),
                    LookFrom = dragonHead - Vector3.up * 1.5f, LookTo = dragonHead - Vector3.up * 0.5f,
                },
                Timed("ch2_boss", "", 2.5f, hardCut: true),
                Timed("ch3_boss", "", 2.5f, hardCut: true),
                Timed("ch4_boss", "", 2.5f, hardCut: true),
                Timed("ch5_boss", "", 2.5f, hardCut: true),
                Timed("ch6_boss", "", 2.5f, hardCut: true),
                Timed("ch6_archeus", "", 1.5f, hardCut: true),
                // O6（44〜54）灯守の長の巫女：熾火を胸に抱いた光の人影が、倒れた少女の先に立つ → 火の粉になってほどける（自らを薪にして声だけが残る）。
                //   手前の下に少女、奥に巫女。熾火は巫女の胸に残り、次のカットで少女の胸へ移る。
                new MovieShot
                {
                    Seconds = 10f, Fov = 38f, Relative = true,
                    From = new Vector3(2.4f, 1.5f, 1.6f), To = new Vector3(1.6f, 1.45f, 2.3f),
                    LookFrom = new Vector3(0f, 1.1f, 4.5f), LookTo = new Vector3(0f, 1.2f, 4.5f),
                    Event = MovieEvent.SpiritAppear, EventAt = 0.2f,
                    Event2 = MovieEvent.OrbAtSpirit, Event2At = 1.4f,
                    Event3 = MovieEvent.SpiritDissolve, Event3At = 6f,
                    Subtitle = "ただ一人、捨てられた人の火を守り抜いた巫女がいた。",
                },
                // O7（54〜64）中庭に横たわる少女。灯火台の火が胸のブローチへ移る（その姿勢を目覚めの演出へ引き継ぐ）。
                new MovieShot
                {
                    Seconds = 10f, Fov = 34f, Relative = true, Event = MovieEvent.OrbToPlayer, EventAt = 0.4f, // 巫女の熾火が少女の胸へ
                    From = new Vector3(3.2f, 1.1f, 2.6f), To = new Vector3(1.8f, 0.6f, 1.3f),
                    LookFrom = new Vector3(0f, 0.25f, 0.2f), LookTo = new Vector3(0f, 0.3f, 0.3f),
                    Subtitle = "熾火は千年を経て、村の少女を灯守に選ぶ。",
                },
                // O8（64〜70）胸の熾火が強く灯り、指が動く → 白く飛ぶ。
                new MovieShot
                {
                    Seconds = 6f, Fov = 28f, Relative = true, Event = MovieEvent.WhiteOut, EventAt = 3.5f,
                    Event2 = MovieEvent.OrbHide, Event2At = 5.8f, // 白く飛んだ所で熾火は胸に沈む
                    From = new Vector3(1.2f, 0.55f, 0.9f), To = new Vector3(0.9f, 0.5f, 0.7f),
                    LookFrom = new Vector3(0f, 0.3f, 0.3f), LookTo = new Vector3(0f, 0.3f, 0.35f),
                },
                // O9（70〜80）題字は OpeningMovie の題（ConfigureTitle の 10 秒）。
            };
        }
    }
}

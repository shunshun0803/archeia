using System.Collections.Generic;
using TinkerTinker.GameFlow;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinkerTinker.Field.Editor
{
    /// <summary>
    /// 地面の言伝（<see cref="HintMessage"/>＝ダークソウルのメッセージ）を置く（メニュー <c>Tinker/Field/Build Hint Messages</c>、
    /// 第 2 章は Build Harbor Scene の中でも実行）。シーンの <c>HintMessages</c> を作り直して GameFlowConfig に登録する。
    ///
    /// 【置き方】言伝は「その決まりに気づく必要がある場所の手前」に置く（ボス部屋の門の前・防波堤の入口など）。
    ///   灯火台の近くには置かない（どちらも ↑ / G なので、休むつもりで言伝を読んでしまう）。
    /// 【文】先に来た灯守が書き残した短い言葉。答えをそのまま書かず、気づくきっかけだけ（謎解きの楽しみを残す）。
    /// </summary>
    public static class HintMessageBuilder
    {
        const string RootName = "HintMessages";
        const string MaterialPath = "Assets/_Dev/ShaderLab/Materials/HintSigil.mat";

        /// <summary>言伝 1 つ分（置き場所の xz と本文）。</summary>
        public readonly struct Spec
        {
            public readonly float X, Z;
            public readonly string Text;
            public Spec(float x, float z, string text) { X = x; Z = z; Text = text; }
        }

        /// <summary>
        /// 第 1 章「灯の草原」の言伝（灯火台・近道の扉から 10m 以上離す）。チュートリアルで教えない決まりを中心に：
        /// ジャストガードとその後の反撃・拠点の落とし方・盾兵の崩し方・遺跡の門の向き（南に門が無い）・寄り道の宝・竜が空へ昇った時。
        /// </summary>
        public static readonly Spec[] Chapter1 =
        {
            // 中庭の門の内側：チュートリアルはガードを教えるが、ジャストガード（押した瞬間に弾く）と致命の反撃は教えない。
            new Spec(-4f, -61f, "刃が触れる一瞬に盾を合わせれば、狂いの勢いごと弾き返せる\n弾いた直後の反撃は、深く穿つ"),
            // 谷道を下りきって平原へ出る所：拠点の楔と兵長。
            new Spec(-3f, -26f, "赤く立ち昇る澱の柱が拠点の目印\n遺兵を退け兵長を葬れば、澱の柱は消える"),
            // 平原の東の出口（岩場へ）：盾兵は強い一撃で崩す。
            new Spec(27f, -6f, "大盾を抱く遺兵には特殊攻撃（△）\n盾ごと体勢を砕け"),
            // 平原の北＝遺跡の南の壁の前：南に門は無い。森から塔跡を経て、尾根を回り込む。
            new Spec(-8f, 30f, "空門の入口は南ではなく西に開く\n森から塔跡を経て、尾根の巡礼路を回り込め"),
            // 囁きの森の西の端＝細い寄り道の入口：奥に宝箱（命の灯片）。
            new Spec(-79f, 5f, "この細い道の先に古き宝箱が眠る\n中の欠片は、この地でのみ灯を強める祝福"),
            // 遺跡の門（西）の手前：竜が空へ昇ると剣は届かない。降りてきた時の隙を待つ。
            new Spec(-33f, 61f, "古竜ウラノスは千年間、帰らぬ主の船を待ち続けている\n空へ昇れば刃は届かぬ　降り立つ隙を待て"),
            // 中庭の北西（始まりの灯火台から 15m）：強化の選び方とビルド。
            new Spec(-8f, -70f, "戦いで魂が満ちたら B / 十字キー上で祝福を受けよ\n同じ系統を二つ重ねれば「共鳴」に至る"),
            // 谷道の途中（谷底の灯火台の 12m 手前）：灯火台で休むと回復と、強化の選び直し。
            new Spec(2f, -49f, "灯火台に身を寄せれば回復薬と気力が満ちる\n祝福の選び直しも一度増える　火種を絶やすな"),
            // 平原の中ほど：隊長・兵長は経験値が多い＝強化を早く重ねられる。
            new Spec(12f, 0f, "精鋭や兵長は濃い澱みを抱えている\n葬って祝福を重ね、己の型を築け"),
            // 灯葬：使徒ヴァルガが降りてくる平原の真ん中の手前。
            new Spec(-6f, -6f, "聖骸や使徒の体勢を崩し切れば膝をつく\n近づき □ で終の秘跡「ラストライツ」――灰へ還せ"),
        };

        /// <summary>第 2 章「水没した港」の言伝。</summary>
        public static readonly Spec[] Harbor =
        {
            // 岬から市場へ下りきった所：市場の拠点は潮の拠点。
            new Spec(3f, -80f, "市場の澱の柱は満潮の底に沈んでいる\n水門を開いて潮を引かせれば、祓うことができる"),
            // 造船所の拠点の手前：兵長は大盾の重装兵。
            new Spec(51f, -28f, "大盾を構える兵長は\n造船所の起重機から吊り荷を落として砕け"),
            // 倉庫街の拠点の手前：狼煙台。
            new Spec(-52f, -21f, "狼煙台が燃えきれば増援の遺兵が集う\n火が回る前に台を砕け"),
            // 市場の西の出口（倉庫街へ）：重装兵の大盾。
            new Spec(-27f, -29f, "大盾の遺兵には通常攻撃が通らぬ\nスキルか強化特殊攻撃（△ 長押し）で崩せ"),
            // 防波堤の入口（市場の北）：満潮では沈んでいる。
            new Spec(4f, -12f, "かつて白帆が並んだ沖への石畳は、潮の下に沈んでいる\n東と西の水門を両方開けば道が現れる"),
            // 鐘楼の島の入口：光の導管の謎解き。
            new Spec(-79f, 48f, "鳴らぬ鐘楼の鏡を回し、灯の光を運べ\n封印の結晶には西から光を射すのだ"),
            // 沖の祭殿の門の手前：聖骸カルキノス。
            new Spec(2f, 80f, "聖骸カルキノスは沈んだ港を抱き、正面の巨殻は極めて硬い\n横か背後を穿て　ひっくり返れば葬りの好機"),
            // 岬を下りる坂：深い海には入れない。
            new Spec(0f, -100f, "深い海へ踏み込めば潮に飲まれ、岸へ戻される"),
            // 市場の南：使徒グラウコス。
            new Spec(14f, -56f, "沈鐘の使徒グラウコスは槍の間合いが長い\n足元に円が浮かべば潮柱が噴く　離れよ"),
            // 造船所の拠点の東：水門を開ければ船渠の底へ。
            new Spec(74f, -28f, "東の水門で水を抜けば\n干上がった船渠の底に眠る宝箱へ届く"),
        };

        /// <summary>
        /// 第 3 章「霧の湿地」の言伝。
        /// </summary>
        public static readonly Spec[] Marsh =
        {
            // 葦原の参道の入口：灯籠の決まり。
            new Spec(-1.5f, -127f, "古い灯籠に熾火を移せば、その周りだけ赤い霧が退く\n永遠の霧が恐れるのは、いずれ消える人の火だけだ"),
            // 参道を抜けて腐れ沼へ出る所：霧の拠点。
            new Spec(5f, -78f, "赤い霧に包まれた澱の柱は祓えぬ\n島の灯籠に火を入れてから戦え"),
            // 腐れ沼の南西：霧影兵。
            new Spec(-12f, -64f, "霧の中に潜む赤い目の影には刃が通らぬ\n灯籠の明かりの下へ誘い出せ"),
            // 東の浮島の北東（残り火の灯籠のそば）。
            new Spec(30f, -1f, "残り火の灯籠は儚く、すぐ消える\n光の足場が浮かんでいるうちに沈んだ祠へ渡れ"),
            // 腐れ沼の北：使徒ネブラ。
            new Spec(-16f, -4f, "名無き霧影の使徒ネブラは霧に消え、背後を斬る\n姿が消えた瞬間、背後に備えよ"),
            // 白骨の森の入口：大灯籠は 3 つ。
            new Spec(-80f, -12f, "霧を晴らす大灯籠は三つ\n白骨の森・止水の水車場・見捨てられた灯台に眠る"),
            // 止水の水車場の入口：灯台への道。
            new Spec(88f, -38f, "見捨てられた灯台へは北の坂を上れ\n高みからなら、沈んだ道筋が見える"),
            // 祭殿への南の道：赤い霧の壁。
            new Spec(0f, 92f, "霧炉の祭殿を閉ざす赤い霧の壁は\n三つの大灯籠すべてに火を灯せば消える"),
            // 祭殿の南の門の手前：聖骸バトラクス。
            new Spec(3f, 104f, "聖骸バトラクスは霧の上へ跳び、頭上から落ちてくる\n四隅の灯籠を灯せば、落ちる場所が霧に浮かぶ"),
            // 祭殿の東の門の手前：同じ。
            new Spec(44f, 128f, "聖骸バトラクスは霧の上へ跳び、頭上から落ちてくる\n四隅の灯籠を灯せば、落ちる場所が霧に浮かぶ"),
        };

        [MenuItem("Tinker/Field/Build Hint Messages")]
        public static void BuildForActiveScene()
        {
            string scene = EditorSceneManager.GetActiveScene().name;
            if (scene == "Chapter2_Harbor") Build(Harbor, HarborSigilFloor);
            else if (scene == "Chapter3_Marsh") Build(Marsh, HarborSigilFloor); // 沼の水面も 0
            else if (scene == "Chapter4_Jungle") Build(TinkerTinker.Field.Editor.Jungle.JungleExtrasBuilder.Hints);
            else if (scene == "Chapter6_Volcano") Build(TinkerTinker.Field.Editor.Volcano.VolcanoMechanismBuilder.Hints());
            else if (scene == "Chapter5_Fortress") Build(TinkerTinker.Field.Editor.Fortress.FortressMechanismBuilder.Hints, 0.08f);
            else if (scene == "Dev") Build(Chapter1);
            else Debug.LogWarning($"[HintMessageBuilder] このシーン（{scene}）の言伝はまだ決めていません。");
        }

        /// <summary>港の紋様の下限の高さ＝満潮の水面のすぐ上（浅瀬に置いた言伝が水に沈んで見えなくならないように）。</summary>
        public const float HarborSigilFloor = 0.08f;

        /// <summary>シーンの言伝を作り直して GameFlowConfig に登録する。</summary>
        /// <param name="sigilFloor">紋様をこの高さより下に置かない（水に浮かべる。潮の無い場面は指定しない）。</param>
        public static void Build(IReadOnlyList<Spec> specs, float sigilFloor = float.MinValue)
        {
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(RootName).transform;
            var mat = SigilMaterial();

            var list = new List<HintMessage>();
            for (int i = 0; i < specs.Count; i++)
            {
                var s = specs[i];
                var go = new GameObject($"Message_{i}");
                go.transform.SetParent(root, false);
                go.transform.position = Ground(s.X, s.Z);

                // 地面の紋様：寝かせた Quad（草に埋もれないよう 0.25m 浮かせる。SkillFx の足元の紋様と同じ）。
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "Sigil";
                Object.DestroyImmediate(quad.GetComponent<Collider>());
                quad.transform.SetParent(go.transform, false);
                // 浅瀬では満潮の水面に浮かべる（潮が引けば少し宙に浮くが、光の紋様なので気にならない）。
                float sigilY = Mathf.Max(go.transform.position.y + 0.25f, sigilFloor);
                quad.transform.position = new Vector3(go.transform.position.x, sigilY, go.transform.position.z);
                quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                quad.transform.localScale = Vector3.one * 1.8f;
                var r = quad.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;

                // 足元を照らす小さな琥珀色の灯り（遠目にも「何かある」と分かる）。
                var lightGo = new GameObject("Light");
                lightGo.transform.SetParent(go.transform, false);
                lightGo.transform.localPosition = Vector3.up * 0.6f;
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.62f, 0.3f);
                light.range = 3.5f;
                light.intensity = 1.2f;
                light.shadows = LightShadows.None;

                var msg = go.AddComponent<HintMessage>();
                msg.Configure(s.Text, 2.2f, r, light);
                list.Add(msg);
            }

            var flow = Object.FindFirstObjectByType<GameFlowConfig>();
            if (flow != null)
            {
                Undo.RecordObject(flow, "Hint Messages");
                flow.SetMessages(list.ToArray());
                EditorUtility.SetDirty(flow);
            }
            else Debug.LogWarning("[HintMessageBuilder] GameFlowConfig が見つからないので、言伝を登録できませんでした。");

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[HintMessageBuilder] 言伝を {list.Count} 個置きました。シーンを保存してください。");
        }

        /// <summary>地面（地形・組み立てた床）の高さ。上から光線を落とす（トリガー・見えない壁は無視）。</summary>
        static Vector3 Ground(float x, float z)
        {
            int mask = LayerMask.GetMask("Default", "Environment");
            var top = new Vector3(x, 80f, z);
            if (Physics.Raycast(top, Vector3.down, out var hit, 200f, mask, QueryTriggerInteraction.Ignore)) return hit.point;
            var t = Terrain.activeTerrain;
            float y = t != null ? t.SampleHeight(top) + t.transform.position.y : 0f;
            return new Vector3(x, y, z);
        }

        /// <summary>琥珀色の紋様のマテリアル（SkillFx の複製。無ければ作る）。</summary>
        static Material SigilMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat != null) return mat;
            var shader = Shader.Find("Tinker/SkillFx");
            mat = new Material(shader) { name = "HintSigil" };
            mat.SetColor("_Color", new Color(3.2f, 1.4f, 0.45f, 1f));     // 琥珀（灯火の色。剣閃のシアン・敵の赤と見分ける）
            mat.SetColor("_CoreColor", new Color(3.2f, 2.4f, 1.4f, 1f));
            mat.SetFloat("_Mode", 3f);
            AssetDatabase.CreateAsset(mat, MaterialPath);
            return mat;
        }
    }
}

using System;
using UnityEngine;

namespace TinkerTinker.Transitions
{
    /// <summary>読み込み画面に出す内容（行き先の章の札・題・背景の絵の名前）。</summary>
    public readonly struct LoadingInfo
    {
        public readonly string Label;
        public readonly string Title;
        /// <summary>背景の絵の名前（LoadingArtSet の鍵。空なら絵なし）。</summary>
        public readonly string ArtKey;

        public LoadingInfo(string label, string title, string artKey)
        {
            Label = label;
            Title = title;
            ArtKey = artKey;
        }
    }

    /// <summary>
    /// 行き先のシーン → 読み込み画面の内容の表（純粋関数・テスト TransitionTests）。
    /// 読み込み前は行き先の StageDefinition に触れない（シーンの中の StageConfig が参照している）ので、
    /// 札と題だけをここに写して持つ。StageDefinition の ChapterLabel/Title を直したらこの表も直す
    /// （TransitionTests が両者のずれを検出する）。
    /// </summary>
    public static class LoadingTable
    {
        struct Row
        {
            public string Scene, Label, Title, Art;
        }

        static readonly Row[] Rows =
        {
            new Row { Scene = "Dev",             Label = "第一章", Title = "灯の草原",   Art = "ch1" },
            new Row { Scene = "Chapter2_Harbor", Label = "第二章", Title = "水没した港", Art = "ch2" },
            new Row { Scene = "Chapter3_Marsh",  Label = "第三章", Title = "霧の湿地",   Art = "ch3" },
            new Row { Scene = "Chapter4_Jungle", Label = "第四章", Title = "密林の寺院", Art = "ch4" },
            new Row { Scene = "Chapter5_Fortress", Label = "第五章", Title = "嵐の海上要塞", Art = "ch5" },
            new Row { Scene = "Chapter6_Volcano", Label = "第六章", Title = "溶岩の火山炉", Art = "ch6" },
            new Row { Scene = "Hub",             Label = "",       Title = "灯守の祠",   Art = "hub" },
            new Row { Scene = "Title",           Label = "",       Title = "ARCHEIA",    Art = "title" },
        };

        /// <summary>シーンの名前（拡張子・フォルダなし）の一覧（キャプチャやテストが使う）。</summary>
        public static string[] SceneNames()
        {
            var names = new string[Rows.Length];
            for (int i = 0; i < Rows.Length; i++) names[i] = Rows[i].Scene;
            return names;
        }

        public static LoadingInfo ByIndex(int i) => new LoadingInfo(Rows[i].Label, Rows[i].Title, Rows[i].Art);

        /// <summary>path は "Assets/_Dev/Scenes/Dev.unity" でも "Dev" でもよい（大文字小文字は区別しない）。表に無いシーンは札・題・絵とも空。</summary>
        public static LoadingInfo Resolve(string path)
        {
            string name = SceneName(path);
            if (!string.IsNullOrEmpty(name))
            {
                for (int i = 0; i < Rows.Length; i++)
                    if (string.Equals(Rows[i].Scene, name, StringComparison.OrdinalIgnoreCase))
                        return new LoadingInfo(Rows[i].Label, Rows[i].Title, Rows[i].Art);
            }
            return new LoadingInfo("", "", "");
        }

        /// <summary>パス → シーン名（フォルダと拡張子を除く）。</summary>
        public static string SceneName(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            int slash = Mathf.Max(path.LastIndexOf('/'), path.LastIndexOf('\\'));
            string file = slash >= 0 ? path.Substring(slash + 1) : path;
            int dot = file.LastIndexOf('.');
            return dot > 0 ? file.Substring(0, dot) : file;
        }
    }

    /// <summary>読み込み画面のヒント（用語は CLAUDE.md の「用語」表の平易な言い方）。</summary>
    public static class LoadingTips
    {
        public static readonly string[] All =
        {
            "一定数倒すたびに自動で「祝福」を選べる。祝福はその章だけ有効。",
            "同じ系統の祝福を 2 枚そろえると共鳴、4 枚で大共鳴。見た目と技が変わる。",
            "ガードを押した瞬間に攻撃を受けると、ジャストガードで弾ける。弾いたあとは反撃のチャンス。",
            "聖骸や使徒の体勢が崩れて倒れたら、近づいて終の秘跡「ラストライツ」で緋の澱を穿て。",
            "灯火台で身を休めれば回復薬と火種が満ち、祝福の選び直しが増える。回復薬は飲みながら歩ける。",
            "地面の琥珀の紋様は灰文。道半ばで灰になった先代の灯守たちが灰で書き遺した、仕掛けと道の手がかりである。",
            "祝福のビルドは天空・残光・氷・灯の精・狂戦士・雷・炎・祓い・鋼の 9 つ。混ぜて選んでもよい。",
            "回避の間は攻撃を受けない。刃を交える一瞬のすり抜けが、反撃の隙を生む。",
            "△ は特殊攻撃。押し続けると、ゲージ 1 本を使う強化特殊攻撃（攻撃が当たらない）。",
            "必殺ゲージが満タンになったら、ブレイズストーム。囲まれたときの切り札になる。",
            "エリアの遺兵を斬り払えば、そこを覆う緋の澱が引いていく。聖骸を葬れば、その地に朝が来る。",
            "ロックオンすると、敵を向いたまま横へ歩ける。",
            "寄り道の宝箱には、その章だけ効く体力・回復薬・気力の欠片が眠っている。",
            "嵐の海の要塞では、地面の青白い円が 1 秒後の落雷。屋根の下なら狙われない。",
            "嵐の海の要塞の仕掛けは、横の避雷針の前で ↑ / G。雷を呼べば動く。電線は途中で □ か ○ を押すと飛び降りて攻撃できる。",
            "火山の炉では、各層の炉の火の祭壇で ↑ / G。約 2 秒で火が灯り、その層の溶岩が引いたままになって扉が開く。",
            "永遠は澱み、灰のみが清い。緋の澱に狂った聖骸を葬るのが、灯守の務めである。",
        };

        /// <summary>
        /// ヒントを 1 つ選ぶ。r01＝0〜1 の乱数、last＝前に出した番号（-1 なら制限なし）。
        /// 2 つ以上あれば last と同じ番号は選ばない（続けて同じヒントが出ないように）。
        /// </summary>
        public static int PickIndex(int count, float r01, int last)
        {
            if (count <= 0) return -1;
            if (count == 1) return 0;
            bool hasLast = last >= 0 && last < count;
            int pool = hasLast ? count - 1 : count;
            int k = Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(r01) * pool), 0, pool - 1);
            return hasLast && k >= last ? k + 1 : k;
        }
    }

    /// <summary>
    /// 暗転・明転の曲線と時間（リスポーン・渡り・シーンの始まり・読み込み画面でそろえる）。
    /// 呼び出し側は今までどおり「直線の進み t」を渡し、View が <see cref="Ease"/> を通して濃さにする。
    /// </summary>
    public static class FadeCurve
    {
        /// <summary>暗くする時間（秒）。GameFlowSettings.FadeSeconds の既定と同じ。</summary>
        public const float OutSeconds = 0.6f;
        /// <summary>明けていく時間（秒）。</summary>
        public const float InSeconds = 0.8f;
        /// <summary>読み込み画面を最低でも見せる秒数（一瞬で消えて目が追いつかないのを避ける）。</summary>
        public const float MinLoadSeconds = 1.2f;

        /// <summary>なめらかな始まりと終わり（smoothstep）。0..1 → 0..1。範囲外は丸める。</summary>
        public static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>黒の濃さ（暗くする側）：経過 elapsed / 長さ duration → 0..1。</summary>
        public static float FadeOutAlpha(float elapsed, float duration) => Ease(duration <= 0f ? 1f : elapsed / duration);

        /// <summary>黒の濃さ（明ける側）：経過 elapsed / 長さ duration → 1..0。</summary>
        public static float FadeInAlpha(float elapsed, float duration) => 1f - Ease(duration <= 0f ? 1f : elapsed / duration);

        /// <summary>非同期の読み込みの進み（0〜0.9 で止まる）を 0..1 の表示用に直す。</summary>
        public static float NormalizeLoadProgress(float asyncProgress) => Mathf.Clamp01(asyncProgress / 0.9f);

        /// <summary>読み込み画面を閉じてよいか：読み込みが済み（progress 0.9 以上）かつ最低秒数を過ぎた。</summary>
        public static bool CanReveal(float asyncProgress, float shownSeconds) =>
            asyncProgress >= 0.9f && shownSeconds >= MinLoadSeconds;
    }
}

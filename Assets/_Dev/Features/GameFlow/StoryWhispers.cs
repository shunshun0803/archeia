namespace TinkerTinker.GameFlow
{
    /// <summary>
    /// プレイ中の節目で画面下にそっと流れるささやき字幕（純粋 C#）。
    /// 「灯火の声」（最初の巫女の残響）は静かで優しい女性口調で語り、
    /// プレイヤーへ次の目標を命令・指示せず、世界の記憶と情景だけを添える。
    /// 使徒を葬った瞬間には、緋の澱が晴れて正気に戻った使徒自身の最期のひとことを返す。
    /// </summary>
    public static class StoryWhispers
    {
        /// <summary>最初の巫女の残響の表示名。</summary>
        public const string Speaker = "灯火の声";

        /// <summary>その章で初めて拠点（エリア）の緋の澱を祓った時のささやき（楔そのものは聖骸を葬った時に消える）。</summary>
        public static string FirstBaseCaptured(string regionId) => regionId switch
        {
            "ch1" => "……ここの緋が、ひとつ引きましたね。古い草原の風が、すこしだけ澄みました。",
            "ch2" => "……波音が、ほんのすこし穏やかになりました。港の灯を待っていた舟も、きっと喜んでいます。",
            "ch3" => "……霧の奥で、白い花がひとひら揺れました。湿原にも、まだ澄んだ水が眠っているのですね。",
            "ch4" => "……梢を吹く風が、古い歌を運んでいます。森は、火のぬくもりを忘れてはいませんでした。",
            "ch5" => "……雲を裂く雷鳴が、ひとつ遠ざかりました。天の要塞にも、静かな空はあったのですよ。",
            "ch6" => "……炉の底から、懐かしい灰の匂いが昇ってきます。かつて私が、最初の火を捧げた頃の匂いです。",
            _ => "……緋の澱が、ひとつ引きましたね。この地の古い風が、静かに応えています。",
        };

        /// <summary>その章の拠点をすべて祓った時のささやき。</summary>
        public static string AllBasesCaptured(string regionId) => regionId switch
        {
            "ch1" => "……この地の澱が、ほとんど引きました。空門の奥で、古竜もまた、長い眠りの終わりを感じているのでしょう。",
            "ch2" => "……港を縛っていた澱が、潮とともに引いてゆきます。深い海の底から、古い殻の軋む音が聞こえますね。",
            "ch3" => "……湿原の澱が静まりました。沼の底の浄水炉の主にも、もうすぐ眠りが訪れるのでしょう。",
            "ch4" => "……森の樹々が、いっせいに葉を鳴らしています。古い大蛇の夢も、もうすぐ解けるのかもしれませんね。",
            "ch5" => "……要塞の雷が、ひととき息を潜めました。嵐の王座に、静けさが降りてきています。",
            "ch6" => "……炉の澱が引いていきます。ありがとう、灯守さん……これでようやく、私の残響も眠れそうです。",
            _ => "……この地の澱が、すべて引きましたね。古い門の向こうから、静かな気配が漂っています。",
        };

        /// <summary>探索中に初めて灯火台へ火を移した時のささやき。</summary>
        public static string FirstBonfireLit()
            => "……灯火台に火が移りましたね。疲れた時は、いつでもこの小さな火に当たってください。";

        /// <summary>使徒（中ボス）が現れた時の巫女のささやき。個人名が含まれるかで判定する。</summary>
        public static string ApostleAppeared(string name)
        {
            if (string.IsNullOrEmpty(name)) return DefaultApostleAppeared;
            if (name.Contains("ヴァルガ"))
                return "……あの方はヴァルガ。かつて平原の民を守り続けた大剣の使徒……いまは緋の澱に囚われてしまっています。";
            if (name.Contains("グラウコス"))
                return "……あの方はグラウコス。嵐の夜に灯台を守った使徒です。波に呑まれてなお、槍を離せずにいるのですね。";
            if (name.Contains("ネブラ"))
                return "……あの方はネブラ。霧の湿原で迷い人を導いた使徒……いまはその刃だけが、暗い霧を彷徨っています。";
            if (name.Contains("シラヌイ"))
                return "……あの方はシラヌイ。森の聖域を静かに守った剣士……緋に染まっても、その太刀筋だけは美しいままですね。";
            if (name.Contains("テンペスタ"))
                return "……あの方はテンペスタ。天の要塞で嵐を鎮めた双剣の使徒……雷鳴の奥に、まだ澄んだ心が残っています。";
            if (name.Contains("ヴルカン"))
                return "……あの方はヴルカン。始原の炉を守り続けた大斧の使徒……熱い灰の中で、今も古王の誓いを抱いています。";
            return DefaultApostleAppeared;
        }

        const string DefaultApostleAppeared
            = "……かつて聖骸に仕えた使徒のひとりですね。緋の澱に囚われて、長い夜を彷徨っています。";

        /// <summary>使徒を葬った瞬間に、正気に戻った使徒自身が遺す最期のひとこと。</summary>
        public static string ApostleLastWords(string name)
        {
            if (string.IsNullOrEmpty(name)) return DefaultApostleLastWords;
            if (name.Contains("ヴァルガ"))
                return "……そうか、火は……まだ消えていなかったのだな。……ありがとう、灯守よ。";
            if (name.Contains("グラウコス"))
                return "……ようやく、潮騒が静かになった。……これで、港の灯を見届けられる……";
            if (name.Contains("ネブラ"))
                return "……霧が、晴れてゆく……ああ、こんなにも、あたたかい火だったのだな……";
            if (name.Contains("シラヌイ"))
                return "……見事な一太刀だ。……森の風よ、あとは……この者に託そう……";
            if (name.Contains("テンペスタ"))
                return "……雷が、止んだか。……長い嵐だった……さあ、静かな空へ還ろう……";
            if (name.Contains("ヴルカン"))
                return "……炉の熱が、ようやく静まるか……古王にも、安らかな灰を……頼んだぞ、灯守……";
            return DefaultApostleLastWords;
        }

        /// <summary>
        /// 章の聖骸の名（葬った瞬間の最期のひとことの話し手）。地方 ID で決める（ボスの撃破の合図は名前を持たないため）。
        /// </summary>
        public static string SaintName(string regionId) => regionId switch
        {
            "ch1" => "空墜ちの古竜ウラノス",
            "ch2" => "満潮の聖骸カルキノス",
            "ch3" => "澱み呑みの聖骸バトラクス",
            "ch4" => "古蛇の聖骸ナーガラジャ",
            "ch5" => "嵐牙の聖骸テュポーン",
            "ch6" => "永遠の鋳造者アルケウス",
            _ => "",
        };

        /// <summary>
        /// 聖骸を葬った瞬間の最期のひとこと（2026-12-12）。聖骸は悪者ではなく「終わることを禁じられ、終われずにいた者」。
        /// 葬られて、やっと終われた安堵を 1 行で言う＝「灰のみが清い」の意味を、倒した手応えと一緒に渡す。
        /// 結果画面（撃破の 4 秒後）より前に読み切れる長さにする。
        /// </summary>
        public static string SaintLastWords(string regionId) => regionId switch
        {
            "ch1" => "……主よ……もう、門を守らなくて……よいのですね……",
            "ch2" => "……潮が、引いていく……やっと、港を手放せる……",
            "ch3" => "……ああ……水が、澄んでいる……これで、眠れる……",
            "ch4" => "……祈りは、届いていたのか……もう、回らなくていい……",
            "ch5" => "……戦は、終わったのか……ならば、この牙も……",
            "ch6" => "……そうか……終わりを恐れていたのは……余だけだったか……",
            _ => "",
        };

        const string DefaultApostleLastWords
            = "……澱が、晴れてゆく……ありがとう、灯守よ……";
    }
}

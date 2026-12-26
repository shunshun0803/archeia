using System;
using TinkerTinker.Travel;

namespace TinkerTinker.Story
{
    /// <summary>
    /// 灯守の祠（Hub）で流れる「灯火の声」の会話・雑談を進捗に応じて選ぶ純粋 C# クラス。
    ///
    /// 【設計意図】
    /// - 各章クリア後に初めて祠へ戻った時は、その章の振り返り・祠の案内・次の章への声かけを語る。
    /// - 同じ進行度で再び戻ってきた時は、都アルケイアの昔話・熾火の記憶・灯守への気遣いなどの短い雑談をローテーションする。
    /// - 第 6 章（ch6）クリア後＝エンディング後は、熾火の役目が終わり「灯火の声」はもう聞こえない（空配列を返す）。
    /// </summary>
    public static class HubDialogues
    {
        /// <summary>第 6 章（最終章）をクリア済み＝エンディング後か。</summary>
        public static bool IsPostEnding(ProgressModel progress) => progress != null && progress.IsCleared("ch6");

        /// <summary>
        /// 祠へ入った時に灯火の声が語る台詞一覧を返す。
        /// エンディング後（ch6 クリア済み）は声が聞こえないため空配列を返す。
        /// </summary>
        public static string[] Resolve(ProgressModel progress, int visitSerial, out string progressSwitchKey)
        {
            progressSwitchKey = null;
            if (IsPostEnding(progress)) return Array.Empty<string>();

            // 各章クリア後の初回帰還時：その章の振り返り＋次の章への案内（進行度ごとに 1 回ずつ）
            if (progress != null)
            {
                if (progress.IsCleared("ch5") && !progress.IsSwitchOn("hub:talk:ch5"))
                {
                    progressSwitchKey = "hub:talk:ch5";
                    return new[]
                    {
                        "……おかえりなさい、灯守さん。五つの楔がすべて外れ、ついに炉の門が開きました。",
                        "火山の奥では、不滅の火を鋳造した永遠の王――アルケウスが待っています。",
                        "……これが最後の葬りになりますね。ここまで一緒に歩いてくれて、本当にありがとう。",
                    };
                }
                if (progress.IsCleared("ch4") && !progress.IsSwitchOn("hub:talk:ch4"))
                {
                    progressSwitchKey = "hub:talk:ch4";
                    return new[]
                    {
                        "……おかえりなさい。密林の寺院に、ようやく静かな風が戻りましたね。",
                        "次の扉は、雷雲に閉ざされた天の要塞へつながっています。嵐と落雷に気をつけてくださいね。",
                        "……少しずつ、あなたの命火の揺らぎが大きくなっています。ここでは無理をせず、ひと息ついてから行きましょう。",
                    };
                }
                if (progress.IsCleared("ch3") && !progress.IsSwitchOn("hub:talk:ch3"))
                {
                    progressSwitchKey = "hub:talk:ch3";
                    return new[]
                    {
                        "……おかえりなさい、灯守さん。あの濃い赤い霧も、湿原からすっと引いていきましたね。",
                        "都の人々は水を澄ませる術を極めたのに、自分の心の澱みだけは止められなかったのですね……。",
                        "次は密林に呑まれた古い寺院です。金色に光っている扉から向かいましょう。",
                    };
                }
                if (progress.IsCleared("ch2") && !progress.IsSwitchOn("hub:talk:ch2"))
                {
                    progressSwitchKey = "hub:talk:ch2";
                    return new[]
                    {
                        "……おかえりなさい。沈んだ港の潮が引いて、久しぶりに白い石畳が見えましたよ。",
                        "あの港の鐘、昔は夜明けに船を送り出す優しい音だったんですって。少しだけ思い出しました。",
                        "次は赤い霧に包まれた湿原です。準備ができたら、光っている扉から出発しましょう。",
                    };
                }
                if (progress.IsCleared("ch1") && !progress.IsSwitchOn("hub:talk:ch1"))
                {
                    progressSwitchKey = "hub:talk:ch1";
                    return new[]
                    {
                        "……おかえりなさい、灯守さん。ここが「灯守の祠」――私たちがひと息つける拠点です。",
                        "草原の古竜ウラノス、静かに眠りにつきましたね。並んでいる光の扉が、各地の楔へつながる道です。",
                        "金色に光る扉が次に向かう沈んだ港ですよ。クリアした扉に入れば、前の記録を見たり再挑戦もできますからね。",
                    };
                }
            }

            // 同じ進行度で再び戻ってきた時：ストーリーの裏話・昔話・気遣いの雑談をローテーション
            int idx = Math.Abs(visitSerial) % CasualChats.Length;
            return CasualChats[idx];
        }

        static readonly string[][] CasualChats =
        {
            new[]
            {
                "……ねえ、灯守さん。都アルケイアの空には昔、星よりたくさんの船の灯りが浮かんでいたんですよ。",
                "永遠を願ったのも、きっと誰かを失いたくなかったからなのでしょうね……少しだけ、切ないです。",
            },
            new[]
            {
                "……熾火ってね、本当はすごく臆病な火なんです。消えるのが怖くて、人の胸の中でしか燃えられないから。",
                "それでも、あなたが強く握ってくれるから、今もちゃんと前を照らせています。",
            },
            new[]
            {
                "……クリアした章の扉からもう一度出かけると、最初の祝福を自分で選んで挑めるんですよ。",
                "別の戦い方を試してみたくなったら、気軽に立ち寄ってみてくださいね。",
            },
            new[]
            {
                "……緋の澱は「終われなかった熱」の塊。だから、怒っているというより、ずっと苦しんでいるのかもしれません。",
                "あなたの刃で灰へ還してあげられるなら、それはきっと優しい葬りになりますよ。",
            },
            new[]
            {
                "……この祠の中だけは、不思議と命火が燃え減らないでしょう？",
                "千年前、最初の灯守が「せめて帰る場所だけは温かく」と残してくれたんですって。素敵な人ですよね。",
            },
            new[]
            {
                "……戦いが終わったら、灯守さんは何をしたいですか？",
                "私は……そうですね、緋の色が消えた本物の朝焼けを、あなたと一緒に見られたら嬉しいな。",
            },
        };
    }
}

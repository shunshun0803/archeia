using System.Collections.Generic;

namespace TinkerTinker.Tutorial
{
    /// <summary>戦いの中の知らせの種類（仕様：Docs/Notes/Tutorial.md「戦いの中の知らせ」）。</summary>
    public enum BattleTip
    {
        Unrest,     // 乱れが初めて積もった
        Fever,      // 熾火フィーバーの段 1（熾火昂揚）に初めて届いた
        Ember,      // 種火が初めて落ちた
        LowFlame,   // 命火が初めて 2 割を切った
        Awaken,     // 必殺ゲージが初めて満タンになった
        Captain,    // 精鋭（コード上は隊長＝MusouCaptain）が初めて現れた
    }

    /// <summary>
    /// 戦いの中の知らせの順番待ち（純粋 C#。2026-12-06 チュートリアル作り直し 案 B）。
    ///
    /// 【なぜ】命火・乱れ・種火・覚醒は、囲いの練習場で止めて説明するより、本編の群れの中で「初めてその場面になった瞬間」に
    ///   1 行で教えた方が覚えやすく、遊びも止めない（桜井氏の原則「チュートリアルは本編の形で」）。
    /// 【決まり】・同じ知らせは 1 回だけ（倒れて復活しても出し直さない）。
    ///   ・出している間に次が来たら、前の知らせが消えてから出す（置き換えると読み終える前に消える）。
    ///   ・出せない間（囲いの段の最中・目覚めの演出の間）に来た知らせは捨てる（後で古い場面の話が出ると分かりにくい。
    ///     状態の知らせ＝乱れ・低火などは、出せるようになってからもう一度条件を満たせば出る）。
    /// </summary>
    public sealed class BattleTipQueue
    {
        /// <summary>【知らせの長さ】秒。</summary>
        public const float ShowSeconds = 6f;
        /// <summary>【知らせの間】前の知らせが消えてから次を出すまでの秒（続けて出ると目が追いつかない）。</summary>
        public const float GapSeconds = 0.6f;

        readonly HashSet<BattleTip> _shown = new();
        readonly Queue<BattleTip> _pending = new();
        float _busy; // 今の知らせ（＋間）が終わるまでの秒

        /// <summary>もう出したか（出す順番待ちに入ったものも含む）。</summary>
        public bool WasShown(BattleTip tip) => _shown.Contains(tip);

        /// <summary>場面が起きた。canShow＝今は知らせを出してよいか。新しく順番待ちに入れたら true。</summary>
        public bool Trigger(BattleTip tip, bool canShow)
        {
            if (!canShow || _shown.Contains(tip)) return false;
            _shown.Add(tip);
            _pending.Enqueue(tip);
            return true;
        }

        /// <summary>ほかの表示（チュートリアルの完了など）がパネルを使う間、知らせを待たせる。</summary>
        public void Hold(float seconds) => _busy = System.Math.Max(_busy, seconds);

        /// <summary>毎フレーム。出す番になった知らせを返す（無ければ null）。</summary>
        public BattleTip? Tick(float dt)
        {
            _busy = System.Math.Max(0f, _busy - dt);
            if (_busy > 0f || _pending.Count == 0) return null;
            _busy = ShowSeconds + GapSeconds;
            return _pending.Dequeue();
        }
    }

    /// <summary>知らせの見出しと説明（ゲームパッドは PS の表記、/ の後ろはキーボード・マウス）。</summary>
    public static class BattleTipTexts
    {
        public static string Title(BattleTip tip)
        {
            switch (tip)
            {
                case BattleTip.Unrest: return "命火の減少速度が上がった"; // 12-09 ユーザー「乱れ」をやめ、減少速度として明示
                case BattleTip.Fever: return "熾火昂揚"; // 届いた瞬間に右の連撃の表示に出る名前と合わせる（12-06 撮影で食い違いに気づいた）
                case BattleTip.Ember: return "種火";
                case BattleTip.LowFlame: return "命火が細い";
                case BattleTip.Awaken: return "覚醒";
                default: return "精鋭";
            }
        }

        public static string Body(BattleTip tip)
        {
            switch (tip)
            {
                case BattleTip.Unrest: return "攻撃を受けるほど命火の減りが速くなる（炎が荒れて見える。5 回分まで重なる）。種火を拾う・パリィ・50 連撃で落ち着く";
                case BattleTip.Fever: return "連撃をつなげるほど攻撃が上がり、倒した時の命火の戻りも大きくなる。50 連撃の熾火高鳴で命火の減少速度が元に戻る";
                case BattleTip.Ember: return "光る種火に近づくと吸い寄せて命火が戻る。大きな種火は命火の減少速度も元に戻す";
                case BattleTip.LowFlame: return "命火が尽きると倒れる。敵を倒すか種火を拾って命火を戻せ";
                case BattleTip.Awaken: return "[R1 / V] で覚醒。覚醒中は命火が燃えない";
                default: return "[R3 / Tab] でロックオンすると狙いやすい。倒すと大きな種火を落とす";
            }
        }
    }
}

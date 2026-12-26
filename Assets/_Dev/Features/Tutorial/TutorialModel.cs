using System;
using R3;
using UnityEngine;

namespace TinkerTinker.Tutorial
{
    /// <summary>チュートリアルの段階（この順に進む）。</summary>
    /// <summary>
    /// 囲いの段（2026-12-06 作り直し 案 B：無双で使う操作だけの 5 段。仕様：Docs/Notes/Tutorial.md「作り直しの仕様」）。
    /// 外した段（ジャンプ攻撃・急降下・ガード・回復・ロックオン・無双乱舞）：回復薬は命火に置き換えて無く、
    /// ロックオンと覚醒は本編の群れの中で初めてその場面になった時の知らせ（BattleTips）で教える。
    /// </summary>
    public enum TutorialStep
    {
        Move,
        Attack,
        SpecialAttack, // 特殊攻撃（△）2 回 → 強化特殊攻撃（△ 長押し）1 回
        Evade,
        Skill,
        Done,
    }

    /// <summary>プレイヤーがしたこと（Presenter が集めて TutorialModel.Report へ渡す）。</summary>
    public enum TutorialAction
    {
        Moved,      // 量＝移動した距離(m)
        HitLanded,  // 通常攻撃が当たった
        SpecialUsed,    // 特殊攻撃（△）を出した
        ExUsed,         // 強化特殊攻撃（△ 長押し）を出した
        AirAttacked,    // 空中攻撃を振った（1 振りごと）
        Plunged,        // 急降下斬りで着地した
        Evaded,     // 回避した
        Guarded,    // 量＝ガードしていた秒数
        Drank,      // 回復薬を飲み始めた
        LockedOn,   // ロックオンした
        SkillUsed,  // スキルを使った
        MusouUsed,  // 無双乱舞を使った
    }

    /// <summary>
    /// チュートリアルの進行（純粋 C#）。今の段階でやるべきことを「量」で数え、必要な量に届いたら次の段階へ進む。
    ///
    /// 【なぜ「量」で数えるか】移動は距離、ガードは秒数、攻撃は当てた回数…と段階ごとに単位が違っても、
    /// 「今の段階に対応する行動なら量を足す」だけの同じ仕組みで扱える。違う段階の行動は無視する
    /// （移動の段階で攻撃しても進まない＝順番どおりに 1 つずつ覚えられる）。
    /// 文言は <see cref="TutorialTexts"/>、入力の検出は Presenter、表示は View の担当。
    /// </summary>
    public sealed class TutorialModel : IDisposable
    {
        readonly ReactiveProperty<TutorialStep> _step = new(TutorialStep.Done);
        readonly ReactiveProperty<float> _amount = new(0f);

        /// <summary>今の段階。</summary>
        public ReadOnlyReactiveProperty<TutorialStep> Step => _step;

        /// <summary>今の段階で積み上げた量（Required に届くと次へ）。</summary>
        public ReadOnlyReactiveProperty<float> Amount => _amount;

        public bool IsRunning => _step.Value != TutorialStep.Done;

        /// <summary>段階の数（Done を除く）。表示の「2 / 7」に使う。</summary>
        public const int StepCount = (int)TutorialStep.Done;

        /// <summary>最初から始める。</summary>
        public void Begin()
        {
            _amount.Value = 0f;
            _step.Value = TutorialStep.Move;
        }

        /// <summary>チュートリアルを飛ばす（初期エリアの外から始めた時など）。</summary>
        public void Skip()
        {
            _amount.Value = 0f;
            _step.Value = TutorialStep.Done;
        }

        /// <summary>特殊攻撃の段階で、強化特殊攻撃の前に出す特殊攻撃の回数。</summary>
        public const float SpecialUsesRequired = 2f;

        /// <summary>その段階で必要な量。</summary>
        public static float Required(TutorialStep step)
        {
            switch (step)
            {
                case TutorialStep.Move: return 8f;     // 8m 歩く
                case TutorialStep.Attack: return 8f;   // 8 回当てる（4 段コンボ 2 回分）
                case TutorialStep.SpecialAttack: return SpecialUsesRequired + 1f; // 特殊攻撃 2 回＋強化特殊攻撃 1 回
                case TutorialStep.Evade: return 2f;
                case TutorialStep.Skill: return 2f;
                default: return 0f;
            }
        }

        /// <summary>その段階で数える行動。</summary>
        public static TutorialAction ActionFor(TutorialStep step)
        {
            switch (step)
            {
                case TutorialStep.Move: return TutorialAction.Moved;
                case TutorialStep.Attack: return TutorialAction.HitLanded;
                case TutorialStep.SpecialAttack: return TutorialAction.SpecialUsed; // 2 回出したあとは ExUsed（Report が切り替える）
                case TutorialStep.Evade: return TutorialAction.Evaded;
                default: return TutorialAction.SkillUsed;
            }
        }

        /// <summary>プレイヤーがしたことを知らせる。今の段階の行動なら量を足し、届いたら次の段階へ。進んだら true。</summary>
        public bool Report(TutorialAction action, float amount = 1f)
        {
            if (!IsRunning || amount <= 0f) return false;
            var expected = ActionFor(_step.Value);
            if (_step.Value == TutorialStep.SpecialAttack)
            {
                // 特殊攻撃 2 回 → 強化特殊攻撃 1 回の順。2 回出すまでは特殊攻撃だけを数え（2 を超えて数えない）、そのあとは強化特殊攻撃だけを数える。
                bool exPhase = _amount.Value >= SpecialUsesRequired;
                expected = exPhase ? TutorialAction.ExUsed : TutorialAction.SpecialUsed;
                if (!exPhase) amount = Mathf.Min(amount, SpecialUsesRequired - _amount.Value);
            }
            if (action != expected || amount <= 0f) return false;
            float required = Required(_step.Value);
            _amount.Value = Mathf.Min(required, _amount.Value + amount);
            if (_amount.Value < required) return false;
            _amount.Value = 0f;
            _step.Value = _step.Value + 1;
            return true;
        }

        public void Dispose()
        {
            _step.Dispose();
            _amount.Dispose();
        }
    }

    /// <summary>各段階の見出しと説明（ゲームパッドは PS の表記、/ の後ろはキーボード・マウス）。</summary>
    public static class TutorialTexts
    {
        public static string Title(TutorialStep step)
        {
            switch (step)
            {
                case TutorialStep.Move: return "移動";
                case TutorialStep.Attack: return "通常攻撃";
                case TutorialStep.SpecialAttack: return "特殊攻撃";
                case TutorialStep.Evade: return "回避";
                case TutorialStep.Skill: return "スキル";
                default: return "準備完了";
            }
        }

        public static string Body(TutorialStep step)
        {
            switch (step)
            {
                case TutorialStep.Move: return "[左スティック / WASD] で歩こう。[L3 / Shift] でダッシュ（押すたびに切り替え）";
                case TutorialStep.Attack: return "[□ / 左クリック] で通常攻撃。続けて押すと 4 段コンボ。木人を斬ろう（ダッシュ中に押すとダッシュ攻撃）";
                case TutorialStep.SpecialAttack: return "[△ / E] で特殊攻撃（ヘビースラッシュ）を 2 回。さらに [△ / E] 長押しで、左上の「小さな菱形（特殊ゲージ）」を 1 本使う強化特殊攻撃（出している間は無敵）";
                case TutorialStep.Evade: return "[○ / Space] で回避。スティックの向きへ素早く跳び、敵の攻撃をすり抜ける（ジャスト回避で種火が出現）";
                case TutorialStep.Skill: return "[L2] を押しながら [□ △ ○ / Q R F] でスキル。左上の「青い菱形（気力）」を使い、通常攻撃を当てると戻る";
                // 祝福は自動で開くため ↑/B 案内は出さない。画面の各 UI の意味と命火ルールをまとめて伝える。
                // 2026-12-07：無双の道では出口が北の門ではなく東の裏口（北の門は無双の間ずっと閉じている）。
                // 北の門へ行って「開かない」と詰まったので、出口の場所をはっきり書く。
                default: return "東の裏口が開いた！ 中庭の東の扉から岩場へ（北の門は閉ざされたまま）。まもなく最初の「祝福」を選べる。\n【画面の見方】左上の炎＝命火（時間で減り、撃破や光る種火で回復）／炎が荒れる＝攻撃を受けて減りが速くなっている（5 回分まで重なる。連撃 50・種火・パリィで落ち着く）／淡い金のバー＝覚醒（満タンで [R1 / V]）／右上＝エリアの残り討伐数";
            }
        }

        /// <summary>進み具合の表示（「3 / 8」「1.2 / 1.5 秒」など）。</summary>
        public static string Progress(TutorialStep step, float amount)
        {
            float req = TutorialModel.Required(step);
            switch (step)
            {
                case TutorialStep.Move: return $"{Mathf.FloorToInt(amount)} / {req:0} m";
                case TutorialStep.SpecialAttack:
                    return amount < TutorialModel.SpecialUsesRequired
                        ? $"特殊攻撃 {Mathf.FloorToInt(amount)} / {TutorialModel.SpecialUsesRequired:0}"
                        : $"強化特殊攻撃 {Mathf.FloorToInt(amount - TutorialModel.SpecialUsesRequired)} / 1";
                case TutorialStep.Done: return "";
                default: return $"{Mathf.FloorToInt(amount)} / {req:0}";
            }
        }
    }
}

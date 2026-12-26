using UnityEngine;

namespace TinkerTinker.CombatFx
{
    /// <summary>
    /// インパクトフレームの時間割（純粋 C#・EditMode でテストする）。
    ///
    /// 【インパクトフレームとは】アニメや格闘ゲームで、強い一撃が入った瞬間の 1〜3 コマだけ画面を
    /// 「黒と白の 2 色」に塗り替える表現。色の情報を消してシルエットと放射の線だけにすると、
    /// 目が一瞬「止め絵」を見て、そのあと色が戻ることで当たった重さがはっきり残る。
    ///
    /// 【2 段にする理由】
    ///  1 段目（反転）：明るい所を黒、暗い所を白に。いつもの絵と明暗が逆なので「何か起きた」と一瞬で分かる。
    ///  2 段目（正位）：明るい所を白、暗い所を黒。反転からいつもの明暗へ戻る中継ぎ＝チカッと 1 回だけで終わらせない。
    ///  その後は普段の絵（色）に戻る。
    ///
    /// 【時間は実時間】ヒットストップ（timeScale を落とす）中も同じ長さで進める。
    ///  60fps で 1 段 3 コマ前後（0.05 秒）。30fps でも 1 段 1〜2 コマは必ず見えるよう、
    ///  段の長さはフレーム数でなく秒で持ち、1 段が 1 フレームより短くならないようにしている（下の MinPhaseSeconds）。
    ///
    /// 【出す場面は絞る】雑魚の 1 撃ごとに出すと目が疲れ、無双の流れも止まる。
    ///  ラストライツ（致命の一撃）・ボス撃破・覚醒の一斉掃射の締め、の 3 つだけ（CombatFxDirector が呼ぶ）。
    ///  連続で呼ばれても、出し終えてから <see cref="CooldownSeconds"/> は出し直さない（二重の白黒でチカチカしない）。
    /// </summary>
    public sealed class ImpactFrame
    {
        /// <summary>今の段。</summary>
        public enum Phase { Off, Inverted, Normal }

        /// <summary>【反転の段の長さ】秒。60fps で約 3 コマ。</summary>
        public const float InvertedSeconds = 0.05f;
        /// <summary>【正位の段の長さ】秒。60fps で約 3 コマ。</summary>
        public const float NormalSeconds = 0.05f;
        /// <summary>【1 段の最短】秒。30fps（1 コマ 0.033 秒）でも各段が最低 1 コマ見える長さ。</summary>
        public const float MinPhaseSeconds = 0.034f;
        /// <summary>【出し直しの間隔】秒。終わってからこの間は新しい要求を無視する。</summary>
        public const float CooldownSeconds = 0.6f;

        float _time = -1f;       // 経過（実時間）。負＝出していない
        float _inverted, _normal; // 今回の各段の長さ
        float _cooldown;         // 残りの待ち

        /// <summary>今の段。</summary>
        public Phase Current
        {
            get
            {
                if (_time < 0f) return Phase.Off;
                if (_time < _inverted) return Phase.Inverted;
                if (_time < _inverted + _normal) return Phase.Normal;
                return Phase.Off;
            }
        }

        /// <summary>画面の中心（放射の線が出る点。0..1 の画面 UV）。</summary>
        public Vector2 Center { get; private set; } = new(0.5f, 0.5f);

        /// <summary>
        /// 出す。強さ scale（0.5〜1.5 程度）で段の長さを伸び縮みさせる（ボス撃破は長め、など）。
        /// 出している途中・待ちの間なら無視して false を返す。
        /// </summary>
        public bool Trigger(Vector2 center, float scale = 1f)
        {
            if (_time >= 0f || _cooldown > 0f) return false;
            scale = Mathf.Max(0f, scale);
            _inverted = Mathf.Max(MinPhaseSeconds, InvertedSeconds * scale);
            _normal = Mathf.Max(MinPhaseSeconds, NormalSeconds * scale);
            Center = new Vector2(Mathf.Clamp01(center.x), Mathf.Clamp01(center.y));
            _time = 0f;
            return true;
        }

        /// <summary>実時間で進める（ヒットストップ中も同じ速さ）。</summary>
        public void Tick(float unscaledDeltaTime)
        {
            if (_time >= 0f)
            {
                _time += unscaledDeltaTime;
                if (_time >= _inverted + _normal)
                {
                    _time = -1f;
                    _cooldown = CooldownSeconds;
                }
                return;
            }
            if (_cooldown > 0f) _cooldown = Mathf.Max(0f, _cooldown - unscaledDeltaTime);
        }

        /// <summary>シェーダーへ渡す値：強さ（0＝出さない／1＝2 色）と反転（1＝反転の段）。</summary>
        public (float amount, float invert) ShaderValues()
        {
            switch (Current)
            {
                case Phase.Inverted: return (1f, 1f);
                case Phase.Normal: return (1f, 0f);
                default: return (0f, 0f);
            }
        }
    }
}

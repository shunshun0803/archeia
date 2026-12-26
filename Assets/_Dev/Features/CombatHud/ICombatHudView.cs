namespace TinkerTinker.CombatHud
{
    /// <summary>
    /// 戦闘 HUD（HP バー）の View の抽象。Presenter は割合(0..1)と名前を渡すだけで、見た目の作りは知らない。
    /// </summary>
    public interface ICombatHudView
    {
        /// <summary>プレイヤーの HP 割合（0..1）を表示する。</summary>
        void SetPlayerHp(float ratio);

        /// <summary>
        /// 命火（無双の第 1 章）の燃える HP バーに切り替える。既定は何もしない（テストのスタブ・他の章は今まで通り）。
        /// </summary>
        void SetFlameMode(bool on) { }

        /// <summary>命火の炎の強さ（heat 0..1＝乱れ・低火で琥珀→緋へ、揺らぎが速く・舌が高く）。</summary>
        void SetFlameHeat(float heat) { }

        /// <summary>命火の乱れの数（0..5）。命火のバーの燃え方が段ごとに荒れる（案 C）。</summary>
        void SetUnrest(int unrest) { }

        /// <summary>
        /// 無双の右上の石板（12-06 案 1）：上に「エリア 1 ／ 3」、主役に大きな残りの数＋「体 残り」。
        /// number が空なら suffix を大きな文字で出す（「制圧」「使徒」など）。
        /// </summary>
        void SetMusouArea(string areaLine, string number, string suffix) { }

        /// <summary>ボスバーの表示/非表示。</summary>
        void SetBossVisible(bool visible);

        /// <summary>ボスの名前を表示する。</summary>
        void SetBossName(string bossName);

        /// <summary>ボスの肩書き（名前の上に小さく）。既定は何もしない（テストのスタブを壊さないため）。</summary>
        void SetBossEpithet(string epithet) { }

        /// <summary>ボスの HP 割合（0..1）を表示する。</summary>
        void SetBossHp(float ratio);

        /// <summary>ボスの体幹の残り（1＝満タン）。崩れに近いほど HP バーの下の帯が真ん中から伸び、赤くなる。</summary>
        void SetBossPoise(float ratio);

        /// <summary>撃破数の表示（quota が 0 なら隠す）。</summary>
        void SetKills(int kills, int quota);
        /// <summary>無双の撃破の小さな表示（kills が負なら隠す）。label は「エリア 2　残り 37」の形。</summary>
        void SetMusouProgress(int kills, string label) { }

        /// <summary>目的の表示（拠点の制圧状況。複数行・リッチテキスト可）。空なら隠す。SetKills と同じ場所を使う。</summary>
        void SetObjective(string text);

        /// <summary>気力（スキルのコスト）の割合 0..1。</summary>
        void SetSpirit(float ratio);

        /// <summary>無双ゲージの割合 0..1（1 で満タン＝無双乱舞を撃てる）。</summary>
        void SetMusou(float ratio);

        /// <summary>
        /// 特殊ゲージ（△ 長押しの強化特殊攻撃）。bars＝溜まった本数、maxBars＝最大本数、partial＝次の 1 本に向けた端数（0..1）、
        /// showHint＝「△ 長押し」の案内を出すか（最初の数回だけ）。必殺ゲージの隣の小さな菱形で見せる。既定は何もしない（テストの偽 View を壊さない）。
        /// </summary>
        void SetSpecial(int bars, int maxBars, float partial, bool showHint) { }

        /// <summary>連続ヒット数（2 未満なら隠す）。増えるたびに数字が弾む。</summary>
        void SetCombo(int count);

        /// <summary>連続ヒットが途切れるまでの残り時間の割合 0..1。</summary>
        void SetComboTimer(float ratio);

        /// <summary>区切り（50, 100, …）に届いた：大きく弾んで光る。</summary>
        void PlayComboMilestone(int count);
    }
}

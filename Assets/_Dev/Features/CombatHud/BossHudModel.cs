using System;
using R3;

namespace TinkerTinker.CombatHud
{
    /// <summary>
    /// 画面下のボス HP バーに「何を出すか」を持つ純粋 C# クラス（VContainer Scoped）。
    ///
    /// 【なぜ独立させるか】ボス本体は自分専用のスコープ（BossScope）で動くが、HUD はプレイヤー側のスコープにある。
    /// ボスはこのモデルに「戦闘開始・HP 変化・撃破」を書き込むだけにし、HUD（CombatHudPresenter）がそれを購読して描く。
    /// ボス側が HUD の見た目（Image や Text）を一切知らずに済む。
    /// </summary>
    public sealed class BossHudModel : IDisposable
    {
        /// <summary>ボスバーを表示中か。</summary>
        public ReadOnlyReactiveProperty<bool> Visible => _visible;

        /// <summary>ボスの表示名。</summary>
        public ReadOnlyReactiveProperty<string> BossName => _bossName;

        /// <summary>ボスの HP 割合（0..1）。</summary>
        public ReadOnlyReactiveProperty<float> HpRatio => _hpRatio;

        /// <summary>ボスの肩書き（名前の上に小さく出す）。空なら出さない。</summary>
        public ReadOnlyReactiveProperty<string> Epithet => _epithet;

        readonly ReactiveProperty<string> _epithet = new(string.Empty);
        readonly ReactiveProperty<bool> _visible = new(false);
        readonly ReactiveProperty<string> _bossName = new(string.Empty);
        readonly ReactiveProperty<float> _hpRatio = new(1f);
        readonly ReactiveProperty<float> _poiseRatio = new(1f);

        /// <summary>体幹の残り（1＝満タン、0＝崩れた＝ダウン）。HP バーの下の体幹のバー（灯葬を狙う目安）。</summary>
        public ReadOnlyReactiveProperty<float> PoiseRatio => _poiseRatio;

        public void SetPoiseRatio(float ratio) => _poiseRatio.Value = Math.Clamp(ratio, 0f, 1f);

        /// <summary>ボス戦開始（バーを出す）。</summary>
        public void Show(string bossName, float hpRatio, string epithet = "")
        {
            _epithet.Value = epithet ?? string.Empty;
            _bossName.Value = bossName;
            _hpRatio.Value = hpRatio;
            _visible.Value = true;
        }

        /// <summary>HP の変化を伝える（割合 0..1）。</summary>
        public void SetHpRatio(float ratio) => _hpRatio.Value = Math.Clamp(ratio, 0f, 1f);

        /// <summary>バーを隠す（撃破・戦闘終了）。</summary>
        public void Hide() => _visible.Value = false;

        public void Dispose()
        {
            _visible.Dispose();
            _bossName.Dispose();
            _epithet.Dispose();
            _hpRatio.Dispose();
            _poiseRatio.Dispose();
        }
    }
}

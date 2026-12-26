using System;
using R3;
using TinkerTinker.Combat;
using UnityEngine;

namespace TinkerTinker.PlayerController
{
    /// <summary>気力（スキルのコスト）と無双ゲージの調整値。</summary>
    [Serializable]
    public struct PlayerResourceSettings
    {
        [Header("気力（スキルのコスト）")]
        public float MaxSpirit;
        [Tooltip("何もしなくても 1 秒に回復する量")]
        public float SpiritRegenPerSecond;
        [Tooltip("通常攻撃が 1 体に当たるたびに回復する量（攻めるほどスキルが撃てる）")]
        public float SpiritPerHit;
        public float SkillCost1;
        public float SkillCost2;
        public float SkillCost3;

        [Header("無双ゲージ（満タンで無双乱舞）")]
        public float MaxMusou;
        [Tooltip("攻撃（通常・スキル）が 1 体に当たるたびに溜まる量。無双乱舞の当たりでは溜まらない")]
        public float MusouPerHit;
        [Tooltip("受けたダメージ 1 あたりに溜まる量（押されている時の逆転の一手）")]
        public float MusouPerDamageTaken;

        [Header("特殊ゲージ（△ 長押しの強化特殊攻撃。気力とは別。0 の値は既定値として扱う）")]
        [Tooltip("1 本の量（既定 100）")]
        public float SpecialBarSize;
        [Tooltip("最大の本数（既定 2。祝福「熟練」で 3）")]
        public int SpecialMaxBars;
        [Tooltip("攻撃が 1 体に当たるたびに溜まる量（特殊攻撃の当たりでは溜まらない。既定 3）")]
        public float SpecialPerHit;
        [Tooltip("回避ですり抜けた時に溜まる量（既定 25）")]
        public float SpecialPerDodge;
        [Tooltip("パリィに成功した時に溜まる量（既定 30）")]
        public float SpecialPerParry;

        // シーンに保存済みの設定には後から足したこのフィールドが無く 0 で読まれる。0 以下は既定値に読み替える。
        public readonly float BarSize => SpecialBarSize > 0f ? SpecialBarSize : 100f;
        public readonly int MaxBars => SpecialMaxBars > 0 ? SpecialMaxBars : 2;
        public readonly float PerHit => SpecialPerHit > 0f ? SpecialPerHit : 3f;
        public readonly float PerDodge => SpecialPerDodge > 0f ? SpecialPerDodge : 25f;
        public readonly float PerParry => SpecialPerParry > 0f ? SpecialPerParry : 30f;

        public readonly float GetSkillCost(int index)
        {
            switch (index)
            {
                case 1: return SkillCost1;
                case 2: return SkillCost2;
                case 3: return SkillCost3;
                default: return 0f;
            }
        }

        public static PlayerResourceSettings Default => new PlayerResourceSettings
        {
            MaxSpirit = 100f,
            // 2026-11-15 試遊「スキルをもっと厳しく」：気力の回復 4 → 2/秒（何もしないと 50 秒で満タン）、
            // 当たり 1 回 2.5 → 1.2、無双ゲージ 1.0 → 0.6、受けたダメージ ×0.35 → ×0.25。
            SpiritRegenPerSecond = 2f,
            SpiritPerHit = 1.2f,
            SkillCost1 = 30f,
            SkillCost2 = 35f,
            SkillCost3 = 45f,
            MaxMusou = 100f,
            MusouPerHit = 0.6f,         // 2026-10-14 で 1.5 → 1.0、2026-11-15 でさらに 0.6
            MusouPerDamageTaken = 0.25f, // 同 0.5 → 0.35 → 0.25
            SpecialBarSize = 100f,
            SpecialMaxBars = 2,
            SpecialPerHit = 3f,
            SpecialPerDodge = 25f,
            SpecialPerParry = 30f,
        };
    }

    /// <summary>
    /// 気力と無双ゲージ（純粋 C#）。スキルは気力を払って撃ち、無双乱舞は無双ゲージが満タンの時だけ撃てる（撃つと 0 に）。
    ///
    /// 【なぜクールダウンではなくコストか】クールダウンだと「待てば撃てる」ので攻める理由にならない。
    /// 当てるほど気力が戻る形にすると、通常攻撃で群れを削る → スキルで吹き飛ばす → また削る、の無双のリズムができる。
    /// （スキルの連打防止に短いクールダウンは PlayerSkillSettings に残してある。）
    /// </summary>
    public sealed class PlayerResourceModel : IDisposable
    {
        readonly ReactiveProperty<float> _spirit = new(0f);
        readonly ReactiveProperty<float> _musou = new(0f);

        public ReadOnlyReactiveProperty<float> Spirit => _spirit;
        public ReadOnlyReactiveProperty<float> Musou => _musou;

        // ---- 特殊ゲージ（気力・必殺ゲージとは別）。2 本（1 本 100）。
        // 【なぜ別か】気力はスキルのコスト、必殺は 1 本きりの大技。特殊ゲージは「当てる・避ける・弾く」で溜まり、△ 長押しの大技 1 回につき 1 本払う。
        readonly ReactiveProperty<float> _special = new(0f);
        readonly Subject<int> _specialBarReached = new();

        /// <summary>特殊ゲージの量（0〜BarSize×MaxBars）。</summary>
        public ReadOnlyReactiveProperty<float> Special => _special;

        /// <summary>ゲージが新しい 1 本分に届いた（溜まって本数が増えた）瞬間。値は届いた後の本数。HUD の脈動・剣の光に使う。</summary>
        public Observable<int> SpecialBarReached => _specialBarReached;

        /// <summary>最大本数への加算（強化「特殊の心得」段階 2 で +1）。</summary>
        public int ExtraSpecialBars { get; set; }

        /// <summary>溜まる量の倍率（強化「特殊の心得」段階 1 で 1.3）。</summary>
        public float SpecialGainScale { get; set; } = 1f;

        public int SpecialMaxBarCount(in PlayerResourceSettings s) => s.MaxBars + ExtraSpecialBars;

        /// <summary>今ある本数（端数は切り捨て）。</summary>
        public int SpecialBars(in PlayerResourceSettings s) => Mathf.FloorToInt(_special.Value / s.BarSize + 1e-4f);

        /// <summary>強化特殊攻撃を出せるか（1 本以上）。</summary>
        public bool CanAffordEx(in PlayerResourceSettings s) => SpecialBars(s) >= 1;

        /// <summary>強化特殊攻撃が始まった時に 1 本払う。払えたら true。</summary>
        public bool TrySpendSpecialBar(in PlayerResourceSettings s)
        {
            if (!CanAffordEx(s)) return false;
            _special.Value = Mathf.Max(0f, _special.Value - s.BarSize);
            return true;
        }

        /// <summary>特殊ゲージを足す（上限は最大本数まで）。本数が増えたら SpecialBarReached を流す。</summary>
        public void AddSpecial(float amount, in PlayerResourceSettings s)
        {
            if (amount <= 0f) return;
            int before = SpecialBars(s);
            float max = s.BarSize * SpecialMaxBarCount(s);
            _special.Value = Mathf.Min(max, _special.Value + amount * SpecialGainScale * DifficultyTuning.SpecialGaugeGainScale);
            int after = SpecialBars(s);
            if (after > before) _specialBarReached.OnNext(after);
        }

        /// <summary>攻撃が 1 体に当たった（特殊攻撃・強化特殊攻撃自身の当たりでは呼ばない）。</summary>
        public void AddSpecialOnHit(in PlayerResourceSettings s) => AddSpecial(s.PerHit, s);

        /// <summary>回避ですり抜けた。</summary>
        public void OnDodged(in PlayerResourceSettings s) => AddSpecial(s.PerDodge, s);

        /// <summary>特殊ゲージだけ満タンにする（チュートリアルで強化特殊攻撃を試させる時）。</summary>
        public void FillSpecial(in PlayerResourceSettings s) => _special.Value = s.BarSize * SpecialMaxBarCount(s);

        /// <summary>始めからやり直す（気力は満タン、無双ゲージは空）。</summary>
        public void Reset(in PlayerResourceSettings s)
        {
            _spirit.Value = s.MaxSpirit;
            _musou.Value = 0f;
            _special.Value = 0f;
        }

        /// <summary>満タンにする（チュートリアルでスキル・無双乱舞を試させる時など）。</summary>
        public void Fill(bool spirit, bool musou, in PlayerResourceSettings s)
        {
            if (spirit) _spirit.Value = s.MaxSpirit;
            if (musou) _musou.Value = s.MaxMusou;
        }

        public void Tick(float deltaTime, in PlayerResourceSettings s)
        {
            if (_spirit.Value < s.MaxSpirit)
                _spirit.Value = Mathf.Min(s.MaxSpirit, _spirit.Value + s.SpiritRegenPerSecond * DifficultyTuning.SpiritGainScale * deltaTime);
        }

        /// <summary>そのスキル（1..3、無双乱舞は PlayerModel.UltimateSkillIndex）を今撃てるか。</summary>
        public bool CanAfford(int index, in PlayerResourceSettings s)
        {
            if (index == PlayerModel.UltimateSkillIndex) return _musou.Value >= s.MaxMusou;
            if (index < 1 || index > 3) return false;
            return _spirit.Value >= s.GetSkillCost(index);
        }

        /// <summary>スキルが始まった時に払う。</summary>
        public void Spend(int index, in PlayerResourceSettings s)
        {
            if (index == PlayerModel.UltimateSkillIndex) { _musou.Value = 0f; return; }
            _spirit.Value = Mathf.Max(0f, _spirit.Value - s.GetSkillCost(index));
        }

        /// <summary>攻撃が 1 体に当たった。normalAttack=通常攻撃（気力が戻る）、ultimate=無双乱舞の当たり（ゲージは溜まらない）。</summary>
        /// <param name="vsCrowd">当てた相手が雑魚（ICrowdTarget）か。雑魚への当たりは必殺ゲージの難度倍率を掛けない（無双＝雑魚を斬るほど溜まる。2026-11-28）。</param>
        public void OnHitLanded(bool normalAttack, bool ultimate, in PlayerResourceSettings s, bool vsCrowd = false)
        {
            if (normalAttack) _spirit.Value = Mathf.Min(s.MaxSpirit, _spirit.Value + s.SpiritPerHit * DifficultyTuning.SpiritGainScale);
            if (!ultimate && !MusouLocked) _musou.Value = Mathf.Min(s.MaxMusou, _musou.Value + s.MusouPerHit * MusouGainScale * DifficultyTuning.MusouGainFor(vsCrowd));
        }

        /// <summary>
        /// 必殺ゲージを溜めない間（第 1 章の覚醒中）。true の間は当たり・撃破の節目・パリィ・強化で足す分をすべて捨てる。
        /// 【なぜ】覚醒中の灯の刃は 1 回で 100 体以上に当たるので、当たりごとに溜めると覚醒が終わる頃には満タンに戻り、
        ///   すぐまた覚醒できた（12-06 試し走行：241 秒に覚醒→終わった直後の 258 秒にまた覚醒。ユーザー「覚醒がずっと続いてる時がある」）。
        ///   入口が 6 か所あるので、1 か所ずつ塞がずにここで止める。PlayerPresenter が毎フレーム覚醒の有無を書く。
        /// </summary>
        public bool MusouLocked { get; set; }

        /// <summary>無双ゲージを足す（強化「見切り」）。</summary>
        public void AddMusou(float amount, in PlayerResourceSettings s)
        {
            if (amount > 0f && !MusouLocked) _musou.Value = Mathf.Min(s.MaxMusou, _musou.Value + amount * DifficultyTuning.MusouGainScale);
        }

        /// <summary>気力を足す（強化「見切り」）。</summary>
        public void AddSpirit(float amount, in PlayerResourceSettings s)
        {
            if (amount > 0f) _spirit.Value = Mathf.Min(s.MaxSpirit, _spirit.Value + amount * DifficultyTuning.SpiritGainScale);
        }

        /// <summary>無双ゲージの溜まる量の倍率（灯火台の強化「無双」。GrowthRules.MusouGainMultiplier）。</summary>
        public float MusouGainScale { get; set; } = 1f;

        /// <summary>パリィ（ジャストガード）に成功した：気力と無双ゲージが一気に溜まる（弾くほど攻められる）。</summary>
        public void OnParried(in PlayerResourceSettings s)
        {
            _spirit.Value = Mathf.Min(s.MaxSpirit, _spirit.Value + ParrySpirit * DifficultyTuning.SpiritGainScale);
            if (!MusouLocked) _musou.Value = Mathf.Min(s.MaxMusou, _musou.Value + ParryMusou * DifficultyTuning.MusouGainScale);
            AddSpecial(s.PerParry, s);
        }

        // 2026-11-15 試遊「パリィが強過ぎる」：報酬を半分に（25 → 12.5、12 → 6）。
        public const float ParrySpirit = 12.5f;
        public const float ParryMusou = 6f;

        public void OnDamaged(float damage, in PlayerResourceSettings s)
        {
            if (!MusouLocked) _musou.Value = Mathf.Min(s.MaxMusou, _musou.Value + damage * s.MusouPerDamageTaken * DifficultyTuning.MusouGainScale);
        }

        public void Dispose()
        {
            _spirit.Dispose();
            _musou.Dispose();
            _special.Dispose();
            _specialBarReached.Dispose();
        }
    }
}

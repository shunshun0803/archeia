using System;
using R3;
using UnityEngine;

namespace TinkerTinker.CombatFx
{
    /// <summary>
    /// 命火の状態ごとの画面の見え方を決める純粋なルール（仕様：Docs/Notes/LifeFlame.md「見た目・演出」）。
    /// 【なぜ分けるか】「乱れ・低火・覚醒の時にどれだけ効かせるか」を Unity 無しでテストし、数値を 1 か所に集める。
    /// 【方針】強い演出は意味のある時だけ（普段は 0＝今のまま）。状態ごとに違う絵にする（研究室の指摘「同じ絵が続く」）。
    /// </summary>
    public static class LifeFlameFxRules
    {
        /// <summary>【乱れの縁】乱れ 1 つあたりの縁の炎の強さ（乱れ 3 で 0.24。乱れは積もったままのことが多いので、続く間は控えめに）。</summary>
        public const float EdgePerUnrest = 0.05f; // 12-06 乱れ 5 段：最大の強さを前（3×0.08）と同じくらいに保つ
        /// <summary>【乱れが積もった瞬間】縁の炎をこの強さまで一瞬燃え上がらせる（積もったのが分かる）。</summary>
        public const float UnrestSpike = 0.85f;
        /// <summary>【恐れの始まり】【恐れの最大】命火の割合：始まりから最大へ、色が抜けて暗く・鼓動が強くなる。</summary>
        public const float DreadStart = 0.2f, DreadFull = 0.04f;
        /// <summary>【鼓動の速さ】回/分：恐れ 0 → 1 で速くなる（焦り）。</summary>
        public const float HeartBpmCalm = 72f, HeartBpmPanic = 128f;
        /// <summary>【覚醒の熱】画面の色合いの強さ・縁の炎・火の粉。
        /// 縁の炎は 0（12-06：覚醒は集中線と火の粉で見せ、額縁のような縁は外す＝乱れの縁と見分けやすく）。</summary>
        public const float AwakeTint = 0.45f, AwakeEdge = 0f, AwakeEmbers = 1f;
        /// <summary>【乱れの火の粉】乱れが 1 つでもある間、縁から中心へ飛び込む火の粉の強さ（基本＋乱れ 1 つあたり）。積もった瞬間は 1。</summary>
        public const float SparksBase = 0.15f, SparksPerUnrest = 0.072f; // 12-06 乱れ 5 段で前の最大 0.51 に揃える // 乱れ 3 で 0.51（12-06 試し撮り：0.85 だと戦闘中に画面がうるさかった）
        /// <summary>【炎の輪の長さ】乱れが積もった瞬間、縁から内へ炎の輪が走る秒。</summary>
        public const float RingSeconds = 0.5f;
        /// <summary>【積もった揺れ】乱れが積もった瞬間の画面の揺れ（強さ・秒）。被弾の揺れに重なるので小さく。</summary>
        public const float RingShake = 0.12f, RingShakeSeconds = 0.2f;
        /// <summary>【種火の温かさ】拾った瞬間の色合いと縁の強さ（【種火の温かさの長さ】秒で消える）。</summary>
        public const float PickupTint = 0.3f, PickupEdge = 0.55f, PickupSeconds = 0.6f;

        public static readonly Color UnrestColor = new(1.5f, 0.32f, 0.05f);
        public static readonly Color WarmColor = new(1.5f, 0.85f, 0.3f);
        public static readonly Color AwakeTintColor = new(1.22f, 0.94f, 0.68f);
        public static readonly Color PickupTintColor = new(1.3f, 1.05f, 0.75f);

        /// <summary>低火の恐れ（0..1）。</summary>
        public static float Dread(float flame) => Mathf.InverseLerp(DreadStart, DreadFull, flame);

        /// <summary>
        /// 鼓動の形（0..1）：「ドクン、ドクン」の 2 拍（2 拍目は少し弱い）、あとは休み。phase は 0..1（1 拍の周期）。
        /// </summary>
        public static float Heartbeat(float phase)
        {
            phase -= Mathf.Floor(phase);
            float a = Mathf.Exp(-Mathf.Pow((phase - 0.04f) / 0.05f, 2f));
            float b = 0.7f * Mathf.Exp(-Mathf.Pow((phase - 0.24f) / 0.05f, 2f));
            return Mathf.Max(a, b);
        }

        public static float HeartBpm(float dread) => Mathf.Lerp(HeartBpmCalm, HeartBpmPanic, Mathf.Clamp01(dread));

        /// <summary>乱れの数での縁の炎の強さ（覚醒中は燃えないので乱れの縁を出さない）。</summary>
        public static float UnrestEdge(int unrest, bool awake) => awake ? 0f : Mathf.Clamp01(unrest * EdgePerUnrest);

        /// <summary>乱れの数での、縁から飛び込む火の粉の強さ（乱れ 0・覚醒中は 0）。</summary>
        public static float UnrestSparks(int unrest, bool awake) =>
            awake || unrest <= 0 ? 0f : Mathf.Clamp01(SparksBase + unrest * SparksPerUnrest);
    }

    /// <summary>
    /// 命火の状態を画面の「状態の層」（CombatScreenFxVolumeComponent の stateEdge 等）へ書く。CombatFxDirector が毎フレーム呼ぶ。
    /// 【責務】乱れ・低火・覚醒・種火を、なめらかに切り替わる強さにして書く（急に切り替わると目が疲れる）。
    /// 実時間で進める（ヒットストップ・スロー中も鼓動が止まらない）。
    /// </summary>
    public sealed class LifeFlameScreenFx : IDisposable
    {
        readonly TinkerTinker.LifeFlame.LifeFlameModel _flame;
        readonly TinkerTinker.Grunt.EncounterModel _encounter;
        readonly CompositeDisposable _disposables = new();

        readonly Action<float, float> _shake;
        float _edge, _tint, _dread, _embers, _sparks;
        float _spike;     // 乱れが積もった瞬間の燃え上がり（1→0）
        float _ring;      // 乱れが積もった瞬間の炎の輪（1→0）
        float _pickup;    // 種火を拾った瞬間の温かさ（1→0）
        float _heartPhase;
        int _lastUnrest;

        public LifeFlameScreenFx(TinkerTinker.LifeFlame.LifeFlameModel flame, TinkerTinker.Grunt.EncounterModel encounter,
                                 TinkerTinker.LifeFlame.IEmberField embers, Action<float, float> shake = null)
        {
            _flame = flame;
            _encounter = encounter;
            _shake = shake;
            _flame.Unrest.Subscribe(u =>
            {
                if (u > _lastUnrest)
                {
                    _spike = 1f;
                    _ring = 1f;
                    _shake?.Invoke(LifeFlameFxRules.RingShake, LifeFlameFxRules.RingShakeSeconds);
                }
                _lastUnrest = u;
            }).AddTo(_disposables);
            embers?.Picked.Subscribe(_ => _pickup = 1f).AddTo(_disposables);
        }

        public void Tick(CombatScreenFxVolumeComponent fx, float dt)
        {
            bool awake = _encounter != null && _encounter.Awakening.Active;
            float flame = _flame.Flame.CurrentValue;
            bool dead = _flame.IsBurnedOut;

            _spike = Mathf.Max(0f, _spike - dt * 2.2f);
            _pickup = Mathf.Max(0f, _pickup - dt / LifeFlameFxRules.PickupSeconds);
            _ring = Mathf.Max(0f, _ring - dt / LifeFlameFxRules.RingSeconds);

            // 目標へなめらかに寄せる（入りは速く、抜けはゆっくり）。
            float unrestEdge = LifeFlameFxRules.UnrestEdge(_flame.Unrest.CurrentValue, awake);
            float edgeTarget = dead ? 0f : Mathf.Max(awake ? LifeFlameFxRules.AwakeEdge : unrestEdge, _spike * LifeFlameFxRules.UnrestSpike);
            _edge = Approach(_edge, edgeTarget, dt, 4f, 1.5f);
            _tint = Approach(_tint, awake ? LifeFlameFxRules.AwakeTint : 0f, dt, 2.5f, 1.2f);
            _embers = Approach(_embers, awake ? LifeFlameFxRules.AwakeEmbers : 0f, dt, 2f, 0.8f);
            float sparkTarget = dead ? 0f : Mathf.Max(LifeFlameFxRules.UnrestSparks(_flame.Unrest.CurrentValue, awake), _spike);
            _sparks = Approach(_sparks, sparkTarget, dt, 6f, 0.8f);
            _dread = Approach(_dread, dead || awake ? 0f : LifeFlameFxRules.Dread(flame), dt, 1.5f, 1.5f);

            _heartPhase += dt * LifeFlameFxRules.HeartBpm(_dread) / 60f;
            float pulse = LifeFlameFxRules.Heartbeat(_heartPhase);

            // 縁の色：覚醒と種火は琥珀、乱れは緋。種火の瞬間は温かさが勝つ。
            float warm = Mathf.Max(awake ? 1f : 0f, _pickup);
            fx.stateEdgeColor.value = Color.Lerp(LifeFlameFxRules.UnrestColor, LifeFlameFxRules.WarmColor, warm);
            fx.stateEdge.value = Mathf.Clamp01(Mathf.Max(_edge, _pickup * LifeFlameFxRules.PickupEdge));
            fx.stateTintColor.value = _pickup > 0.01f && !awake ? LifeFlameFxRules.PickupTintColor : LifeFlameFxRules.AwakeTintColor;
            fx.stateTint.value = Mathf.Clamp01(Mathf.Max(_tint, _pickup * LifeFlameFxRules.PickupTint));
            fx.dread.value = Mathf.Clamp01(_dread);
            fx.dreadPulse.value = pulse;
            fx.screenEmbers.value = Mathf.Clamp01(_embers);
            fx.edgeSparks.value = Mathf.Clamp01(_sparks);
            fx.flameRing.value = dead ? 0f : _ring;
        }

        static float Approach(float v, float target, float dt, float upPerSec, float downPerSec) =>
            Mathf.MoveTowards(v, target, dt * (target > v ? upPerSec : downPerSec));

        public void Dispose() => _disposables.Dispose();
    }
}

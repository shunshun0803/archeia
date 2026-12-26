using System;

namespace TinkerTinker.Perks
{
    /// <summary>鋼の被弾・パリィの計算。ダメージの適用や衝撃波を出す処理は戦闘側が受け持つ。</summary>
    public static class SteelRules
    {
        // 【アイアン L2】技の終了後の猶予（秒）と、盾で受けるダメージの倍率。
        public const float SkillGuardTailSeconds = 1f;
        public const float SkillTakenScale = 0.8f;
        public const float SkillMasteryTakenScale = 0.6f;
        public static float ParryWindow(int level, float original) => PerkEffects.SteelParryWindow(level, original);

        public static float GuardGauge(float damageTaken, int wallLevel) =>
            wallLevel >= 1 ? Math.Max(0f, damageTaken) * PerkEffects.SteelGuardGaugeScale : 0f;

        public static float Reflect(float damageTaken, bool mastery) =>
            mastery ? Math.Max(0f, damageTaken) * PerkEffects.SteelReflectRatio : 0f;

        public static float BossPoiseDamage(float maxPoise, bool mastery) =>
            mastery ? Math.Max(0f, maxPoise) * PerkEffects.SteelBossPoiseRatio : 0f;
    }

    /// <summary>ガードで貯める返し。次の通常攻撃の開始時に一度だけ盾打ちに置き換えるために使う。</summary>
    public sealed class SteelShieldMemory
    {
        public int Count { get; private set; }

        public void OnGuard(int level) => Count = Math.Min(Count + 1, PerkEffects.SteelMemoryCap(level));

        public bool TryShieldBash(int level)
        {
            if (level < 1 || Count == 0) return false;
            Count = PerkEffects.SteelMemoryRetained(level);
            return true;
        }

        public void Clear() => Count = 0;
    }

    /// <summary>不動の構えの時間と自動パリィ数。期限に達した時に一度だけ大反撃の威力を返す。</summary>
    public sealed class SteelSteadfastStance
    {
        float _endsAt;
        bool _started;
        int _hits;

        public bool Begin(float now)
        {
            if (_started) return false;
            _endsAt = now + PerkEffects.SteadfastSeconds;
            _hits = 0;
            _started = true;
            return true;
        }

        public bool IsActive(float now) => _started && now < _endsAt;

        public bool TryAutoParry(float now)
        {
            if (!IsActive(now)) return false;
            _hits++;
            return true;
        }

        public bool TryFinish(float now, out float damage)
        {
            damage = 0f;
            if (!_started || IsActive(now)) return false;
            damage = _hits * PerkEffects.SteadfastDamagePerHit;
            Cancel();
            return true;
        }

        public void Cancel()
        {
            _started = false;
            _hits = 0;
        }
    }
}

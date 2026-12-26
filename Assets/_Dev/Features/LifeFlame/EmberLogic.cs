using System;

namespace TinkerTinker.LifeFlame
{
    /// <summary>種火の経過時間・距離から、跳ね・吸い寄せ・取得・消滅を計算する。</summary>
    public static class EmberLogic
    {
        public static bool IsExpired(float age) => age >= LifeFlameRules.EmberLifetime;
        public static bool IsBlinking(float age) =>
            !IsExpired(age) && age >= LifeFlameRules.EmberLifetime - LifeFlameRules.EmberBlinkSeconds;

        public static bool CanAttract(float age, float distance) =>
            !IsExpired(age) && age >= LifeFlameRules.EmberBounceSeconds && distance <= LifeFlameRules.MagnetRadius;

        public static bool CanPickUp(float age, float distance) =>
            CanAttract(age, distance) && distance <= LifeFlameRules.EmberPickupRadius;

        public static float BounceHeight(float age)
        {
            if (age <= 0f || age >= LifeFlameRules.EmberBounceSeconds) return 0f;
            float t = age / LifeFlameRules.EmberBounceSeconds;
            return LifeFlameRules.EmberBounceHeight * 4f * t * (1f - t);
        }

        public static float BlinkOpacity(float age)
        {
            if (IsExpired(age)) return 0f;
            if (!IsBlinking(age)) return 1f;
            double t = age - (LifeFlameRules.EmberLifetime - LifeFlameRules.EmberBlinkSeconds);
            double ramp = (LifeFlameRules.EmberBlinkEndHz - LifeFlameRules.EmberBlinkStartHz) / LifeFlameRules.EmberBlinkSeconds;
            // 周波数を積分して位相を求める。加速しても明滅の山が飛ばない。
            double cycles = LifeFlameRules.EmberBlinkStartHz * t + 0.5 * ramp * t * t;
            return 0.24f + 0.76f * (float)(0.5 + 0.5 * Math.Cos(2.0 * Math.PI * cycles));
        }

        public static float Advance(float speed, float dt, out float nextSpeed)
        {
            dt = Math.Max(0f, dt);
            speed = Math.Clamp(speed, LifeFlameRules.EmberInitialSpeed, LifeFlameRules.EmberMaxSpeed);
            float accelerationTime = Math.Min(dt, (LifeFlameRules.EmberMaxSpeed - speed) / LifeFlameRules.EmberAcceleration);
            nextSpeed = speed + LifeFlameRules.EmberAcceleration * accelerationTime;
            return (speed + nextSpeed) * 0.5f * accelerationTime + nextSpeed * (dt - accelerationTime);
        }
    }
}

namespace TinkerTinker.Combat
{
    /// <summary>凍結の代わりに、一時的に動作を遅くできる相手。</summary>
    public interface ISlowable
    {
        void ApplySlow(float seconds, float speedScale);
    }
}

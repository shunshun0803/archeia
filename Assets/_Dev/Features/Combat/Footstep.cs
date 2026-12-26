using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>足の着地 1 回分（位置・移動速度・スプリント中か）。足音（AudioDirector）が受け取る。</summary>
    public readonly struct Footstep
    {
        public readonly Vector3 Position;
        public readonly float Speed;
        public readonly bool Sprinting;

        public Footstep(Vector3 position, float speed, bool sprinting)
        {
            Position = position;
            Speed = speed;
            Sprinting = sprinting;
        }
    }
}

namespace TinkerTinker.Combat
{
    /// <summary>自動歩きの依頼（向き・秒数）。ボス（子スコープ）が出し、プレイヤー側（GameFlow）が受けて PlayerModel.StartAutoWalk する。</summary>
    public readonly struct AutoWalkRequest
    {
        public readonly UnityEngine.Vector3 Direction;
        public readonly float Seconds;

        public AutoWalkRequest(UnityEngine.Vector3 direction, float seconds)
        {
            Direction = direction;
            Seconds = seconds;
        }
    }
}

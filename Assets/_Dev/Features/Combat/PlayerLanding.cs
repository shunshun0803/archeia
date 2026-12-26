using UnityEngine;

namespace TinkerTinker.Combat
{
    /// <summary>
    /// 着地の重さ（2026-10-28、TASKS.md C「着地の重さ」）。落ちた高さで 3 段に分ける。
    /// Light＝ふつうのジャンプ（今まで通りの軽い着地）／Medium＝段差・屋根から（少し沈んで一瞬止まる）／Heavy＝高い所から（深く沈んで踏ん張る）。
    /// </summary>
    public enum LandWeight
    {
        Light,
        Medium,
        Heavy,
    }

    /// <summary>プレイヤーが重く着地した（Medium 以上）。揺れ・振動・砂煙・音のきっかけ。</summary>
    public readonly struct PlayerLanding
    {
        public readonly Vector3 Position;
        public readonly LandWeight Weight;
        /// <summary>落ちた高さ(m)。演出の強さを高さで少し変えたい時に使う。</summary>
        public readonly float Height;

        public PlayerLanding(Vector3 position, LandWeight weight, float height)
        {
            Position = position;
            Weight = weight;
            Height = height;
        }
    }
}

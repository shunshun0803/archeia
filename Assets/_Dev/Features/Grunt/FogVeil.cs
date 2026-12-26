using UnityEngine;

namespace TinkerTinker.Grunt
{
    /// <summary>
    /// 霧影兵の「霧に溶ける／実体化する」の切り替え（純粋 C#・テスト FogShadeTests）。
    ///
    /// 【決まり】晴れている所（プレイヤーの周り・灯籠の光・灯火台の周り）に入った瞬間に実体化する。
    ///   霧へ出ても HideDelay 秒はそのまま（晴れの縁を行き来してちらつかないように）。その後また霧に溶ける。
    ///   溶けている間は見えない（赤い目だけ）・刃が通らない・ロックオンできない（GruntHordePresenter が View に反映）。
    /// </summary>
    public struct FogVeil
    {
        /// <summary>霧へ出てから溶けるまでの秒数。</summary>
        public const float HideDelay = 0.6f;

        public bool Veiled;
        float _outTimer;

        /// <summary>出現した時：霧の中なら最初から溶けている。</summary>
        public static FogVeil Start(bool inClear) => new FogVeil { Veiled = !inClear };

        /// <summary>1 フレーム進める。状態が変わったら true（実体化した／溶けた瞬間）。</summary>
        public bool Step(bool inClear, float dt)
        {
            if (inClear)
            {
                _outTimer = 0f;
                if (!Veiled) return false;
                Veiled = false;
                return true;
            }
            if (Veiled) return false;
            _outTimer += Mathf.Max(0f, dt);
            if (_outTimer < HideDelay) return false;
            Veiled = true;
            return true;
        }
    }
}

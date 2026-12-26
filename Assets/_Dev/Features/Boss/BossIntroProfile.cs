using UnityEngine;

namespace TinkerTinker.Boss
{
    /// <summary>
    /// ソウル系ボス登場ムービーの 1 カット定義（純粋データ）。
    /// 座標はボス基準のローカル空間（+Z＝ボスの正面＝プレイヤー側、+X＝ボスの右、+Y＝上方向）。
    /// <see cref="OverShoulder"/> が true のカットは、プレイヤーの肩越しにボスを仰ぎ見る映画的対峙構図を自動計算する。
    /// </summary>
    public readonly struct BossIntroShot
    {
        public readonly float Seconds;
        public readonly Vector3 From;
        public readonly Vector3 To;
        public readonly Vector3 LookFrom;
        public readonly Vector3 LookTo;
        public readonly float Fov;
        public readonly bool ShowSubtitle;
        public readonly bool OverShoulder;

        public BossIntroShot(float seconds, Vector3 from, Vector3 to, Vector3 lookFrom, Vector3 lookTo,
                             float fov, bool showSubtitle = false, bool overShoulder = false)
        {
            Seconds = seconds;
            From = from;
            To = to;
            LookFrom = lookFrom;
            LookTo = lookTo;
            Fov = fov;
            ShowSubtitle = showSubtitle;
            OverShoulder = overShoulder;
        }
    }

    /// <summary>
    /// 全 6 章の看板ボス（最終ボス 6 体＋第 6 章前座オルトロス）ごとのソウルゲー風 3 カット登場ムービーレシピ（純粋 C#）。
    ///
    /// 【ソウル系テイストの原則】
    ///  ・カット 1（象徴のアップ）：低いローアングルで武器・爪・光背・巨躯を超スローに舐める
    ///  ・カット 2（静かな覚醒と一言）：胸〜顔へゆっくり這い上がる望遠アップ＋静かな 1 行セリフ字幕
    ///  ・カット 3（肩越しの対峙）：手前に灯守、奥に巨大なボスを据えた対峙構図 → シームレスに戦闘へ
    /// </summary>
    public static class BossIntroProfile
    {
        /// <summary>このボスで登場ムービーを流すか（各章の最終ボス＋第 6 章前座オルトロス）。</summary>
        public static bool ShouldPlay(string bossName, bool isFinalBoss)
        {
            if (isFinalBoss) return true;
            return !string.IsNullOrEmpty(bossName) && bossName.Contains("オルトロス");
        }

        /// <summary>ボス名に応じた 3 カット構成と、セリフが空だった場合の既定の静かな一言を返す。</summary>
        public static (BossIntroShot[] Shots, string FallbackLine) Build(string bossName)
        {
            string n = bossName ?? "";

            // 真ラスボス：永遠の鋳造者、アルケウス（身長 3.15m・王剣・二重回転光背）
            if (n.Contains("アルケウス"))
            {
                return (new[]
                {
                    new BossIntroShot(2.1f,
                        from: new Vector3(-2.6f, 0.9f, 3.8f), to: new Vector3(-1.4f, 1.9f, 3.5f),
                        lookFrom: new Vector3(0.4f, 1.1f, 0.2f), lookTo: new Vector3(0f, 2.5f, 0f),
                        fov: 34f),
                    new BossIntroShot(2.3f,
                        from: new Vector3(1.6f, 2.3f, 3.3f), to: new Vector3(0.6f, 2.95f, 2.8f),
                        lookFrom: new Vector3(0f, 2.4f, 0f), lookTo: new Vector3(0f, 2.95f, 0f),
                        fov: 30f, showSubtitle: true),
                    new BossIntroShot(1.7f,
                        from: new Vector3(1.5f, 1.8f, 7.5f), to: new Vector3(-1.2f, 2.1f, 6.8f),
                        lookFrom: new Vector3(0f, 2.2f, 0f), lookTo: new Vector3(0f, 2.5f, 0f),
                        fov: 42f, overShoulder: true),
                }, "……民が捨てたはずの火か。ならば、ここで鋳直してやろう");
            }

            // 第 6 章前座：炉獣の聖骸、オルトロス（巨大化四足番獣）
            if (n.Contains("オルトロス"))
            {
                return (new[]
                {
                    new BossIntroShot(1.9f,
                        from: new Vector3(4.2f, 0.7f, 4.6f), to: new Vector3(2.8f, 1.5f, 5.2f),
                        lookFrom: new Vector3(0f, 1.0f, 1.2f), lookTo: new Vector3(0f, 2.0f, 0.6f),
                        fov: 36f),
                    new BossIntroShot(2.1f,
                        from: new Vector3(-2.4f, 1.8f, 5.2f), to: new Vector3(-1.0f, 2.3f, 4.6f),
                        lookFrom: new Vector3(0f, 2.0f, 1.4f), lookTo: new Vector3(0f, 2.3f, 1.6f),
                        fov: 32f, showSubtitle: true),
                    new BossIntroShot(1.6f,
                        from: new Vector3(1.8f, 1.9f, 9.0f), to: new Vector3(-1.4f, 2.2f, 8.2f),
                        lookFrom: new Vector3(0f, 2.1f, 0f), lookTo: new Vector3(0f, 2.3f, 0f),
                        fov: 44f, overShoulder: true),
                }, "……炉の門は通さぬ。王の火を消しに来た火種よ、ここで噛み砕く");
            }

            // 第 2〜5 章の大型聖骸（カニ・カエル・ヘビ・サメ）および第 1 章ドラゴン共通の重厚 3 カット
            bool tall = n.Contains("竜") || n.Contains("ドラゴン") || n.Contains("ヘビ") || n.Contains("蛇") || n.Contains("サメ") || n.Contains("テュポーン");
            float headY = tall ? 4.2f : 2.8f;
            float dist = tall ? 8.5f : 6.8f;
            return (new[]
            {
                new BossIntroShot(2.0f,
                    from: new Vector3(-dist * 0.65f, 1.0f, dist * 0.75f), to: new Vector3(-dist * 0.35f, headY * 0.65f, dist * 0.85f),
                    lookFrom: new Vector3(0f, headY * 0.35f, 0f), lookTo: new Vector3(0f, headY * 0.8f, 0f),
                    fov: 36f),
                new BossIntroShot(2.2f,
                    from: new Vector3(dist * 0.45f, headY * 0.75f, dist * 0.72f), to: new Vector3(dist * 0.2f, headY * 0.95f, dist * 0.65f),
                    lookFrom: new Vector3(0f, headY * 0.8f, 0f), lookTo: new Vector3(0f, headY, 0f),
                    fov: 32f, showSubtitle: true),
                new BossIntroShot(1.6f,
                    from: new Vector3(1.8f, 1.9f, dist + 2.5f), to: new Vector3(-1.4f, 2.3f, dist + 1.8f),
                    lookFrom: new Vector3(0f, headY * 0.65f, 0f), lookTo: new Vector3(0f, headY * 0.75f, 0f),
                    fov: 44f, overShoulder: true),
            }, "……古き聖骸が、静かに目を覚ました");
        }
    }
}

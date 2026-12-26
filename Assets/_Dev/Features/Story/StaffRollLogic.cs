using System;
using System.Collections.Generic;

namespace TinkerTinker.Story
{
    /// <summary>スタッフロールの表示順と、実時間から移動距離を求める計算。Unity の画面や入力には依存しない。</summary>
    public static class StaffRollLogic
    {
        public const float StartDelay = 0.55f;
        public const float EndDelay = 0.55f;
        public const float SkipGuard = 0.75f;
        // 1 秒に 52px（1080p で約 62 秒）。66 から下げた（2026-12-12）：名前が 14 項目に増え、曲（約 65 秒）と長さを揃えるため。
        public const float ScrollSpeed = 52f;

        public readonly struct Credit
        {
            public readonly string Heading;
            public readonly string Body;
            public Credit(string heading, string body) { Heading = heading; Body = body; }
        }

        // 開発者名はリポジトリの公開名。素材は「実際にゲームのシーン・プレハブ・アニメーターから参照されている物」だけを載せる
        // （2026-12-12 に GUID で参照を調べて揃えた。入れてあるだけで使っていないパックは載せない）。
        // Wingless Seraph（ユーフルカ）は利用規約でクレジット表記が求められている。素材の一覧と入手先は THIRDPARTY_ASSETS.md。
        // 1 つの役割に名前が多い時は Body を改行（\n）で複数行にする（StaffRollView が行ごとに並べる）。
        public static IReadOnlyList<Credit> Credits { get; } = Array.AsReadOnly(new[]
        {
            new Credit("制作", "shunshun0803"),
            new Credit("開発協力（AI）", "Claude Code（Anthropic）\nCodex（OpenAI）  ／  Gemini（Google）"),
            new Credit("主人公の 3D モデル", "Tripo AI"),
            new Credit("作曲（AI）", "ACE-Step\n無双の戦闘曲  ／  覚醒の曲\nオープニング  ／  エンディング  ／  スタッフロール"),
            new Credit("主人公の声", "ししゃも（VOICELIB）"),
            new Credit("音楽", "Wingless Seraph（ユーフルカ）\nCombat Fantasy Free Pack"),
            new Credit("効果音", "Sonniss  ／  効果音ラボ  ／  Kenney\nLeohpaz  ／  Hove Audio  ／  Archanor VFX"),
            new Credit("ボス", "Sci-Fi Boss pack"),
            new Credit("モーション", "Frank Slash Pack  ／  ARPG Animation Pack\nShinabro  ／  Mixamo  ／  Combat Girls Character Pack"),
            new Credit("背景", "ToonScapes"),
            new Credit("エフェクト", "Hovl Studio  ／  JMO（Cartoon FX Remaster）"),
            new Credit("シェーダー・布", "Unity Toon Shader  ／  Flat Kit  ／  Magica Cloth 2"),
            new Credit("書体", "Noto Serif JP  ／  Zen Kaku Gothic New\nCinzel  ／  Rajdhani"),
            new Credit("ライブラリ", "VContainer  ／  R3  ／  UniTask  ／  DOTween"),
            new Credit("ゲームエンジン", "Unity"),
            new Credit("", "遊んでくださって、ありがとうございました。"),
        });

        /// <summary>Body の行（改行で区切る）。空の行は詰めない（意図して空けた行として残す）。</summary>
        public static string[] BodyLines(Credit credit) => (credit.Body ?? "").Split('\n');

        /// <summary>第6章の既存データや、次の行き先をタイトルにしたステージでスタッフロールを使う。</summary>
        public static bool IsFinale(string regionId, string nextScenePath)
        {
            if (string.Equals(regionId, "ch6", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.IsNullOrEmpty(nextScenePath)) return false;
            int separator = Math.Max(nextScenePath.LastIndexOf('/'), nextScenePath.LastIndexOf('\\'));
            return string.Equals(nextScenePath.Substring(separator + 1), "Title.unity", StringComparison.OrdinalIgnoreCase);
        }

        public static float ScrollY(float elapsed, float viewportHeight, float contentHeight) =>
            Math.Min(Travel(viewportHeight, contentHeight), Math.Max(0f, elapsed - StartDelay) * ScrollSpeed);

        public static bool IsDone(float elapsed, float viewportHeight, float contentHeight) =>
            elapsed + 1e-4f >= StartDelay + Travel(viewportHeight, contentHeight) / ScrollSpeed + EndDelay;

        public static bool CanSkip(float elapsed) => elapsed >= SkipGuard;

        static float Travel(float viewportHeight, float contentHeight) =>
            Math.Max(0f, viewportHeight) + Math.Max(0f, contentHeight);
    }
}

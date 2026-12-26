using System.Linq;
using System.Text;
using TinkerTinker.Boss;
using TinkerTinker.GameFlow;
using TinkerTinker.Grunt;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TinkerTinker.Perks.EditorTools
{
    /// <summary>
    /// 章ごとの「確実に手に入る経験値」を数える点検ツール（メニュー Tinker/Perks/Audit Chapter XP）。
    ///
    /// 【なぜ数えるか】経験値の曲線（PerkRules）は「1 章で 6〜7 回レベルが上がる」ように合わせる。そのために、各章のシーンに置いた
    /// 拠点（守備隊＋兵長）・拠点の外の部隊・武将・ボスが、倒すと何体・何点の経験値を出すかを合計する。
    /// 平原を歩き回る雑魚（_fieldMaxAlive）は倒し放題なので数に入れない（寄り道の上乗せ分）。結果は Console と Captures/perks_a/xp_audit.md へ。
    /// 開いているシーンは触らず、各章のシーンを Additive で開いて数え、閉じる。
    /// </summary>
    public static class PerkXpAudit
    {
        static readonly string[] Scenes =
        {
            "Assets/_Dev/Scenes/Dev.unity",
            "Assets/_Dev/Scenes/Chapter2_Harbor.unity",
            "Assets/_Dev/Scenes/Chapter3_Marsh.unity",
            "Assets/_Dev/Scenes/Chapter4_Jungle.unity",
        };

        [MenuItem("Tinker/Perks/Audit Chapter XP")]
        public static void Run()
        {
            var sb = new StringBuilder("# 章ごとの経験値（欠片と同じ値）の見積もり\n\n");
            foreach (var path in Scenes)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try { sb.AppendLine(Count(scene)); }
                finally { EditorSceneManager.CloseScene(scene, true); }
            }
            Debug.Log("[PerkXpAudit]\n" + sb);
            System.IO.Directory.CreateDirectory("Captures/perks_a");
            System.IO.File.WriteAllText("Captures/perks_a/xp_audit.md", sb.ToString());
        }

        static string Count(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            var horde = roots.SelectMany(r => r.GetComponentsInChildren<GruntHordeConfig>(true)).FirstOrDefault();
            if (horde == null) return $"## {scene.name}\n群れなし\n";
            // 補充で出る種類の 1 体あたりの平均（重み付き）。兵長にならない種類だけ。
            var variants = horde.Variants.Where(v => !v.Commander && v.Weight > 0f).ToList();
            float totalWeight = variants.Sum(v => v.Weight);
            float avg = totalWeight > 0f ? variants.Sum(v => v.Weight * GrowthRules.GruntEmbers(v.Name, false)) / totalWeight : 1f;
            int camps = 0, garrison = 0;
            float campXp = 0f;
            foreach (var b in horde.Bases)
            {
                if (b == null) continue;
                camps++;
                int kills = b.KillsToCommander;
                garrison += kills;
                campXp += kills * avg + GrowthRules.GruntEmbers("", true);
            }
            int squads = 0, squadGrunts = 0;
            float squadXp = 0f;
            foreach (var s in horde.Squads)
            {
                if (s == null) continue;
                squads++;
                float one = 0f;
                int n = 0;
                foreach (var m in s.Members) { one += m.Count * GrowthRules.GruntEmbers(m.Variant, false); n += m.Count; }
                squadGrunts += n * s.Waves;
                squadXp += (one + s.BonusEmbers) * s.Waves;
            }
            int generals = 0, finals = 0;
            foreach (var bv in roots.SelectMany(r => r.GetComponentsInChildren<BossView>(true)))
            {
                if (bv.IsFinalBoss) finals++; else generals++;
            }
            float bossXp = generals * GrowthRules.BossEmbers(false) + finals * GrowthRules.BossEmbers(true);
            float total = campXp + squadXp + bossXp;
            return $"## {scene.name}\n- 拠点 {camps}（守備隊 {garrison} 体、1 体平均 {avg:0.00} 点、兵長 15 点）= {campXp:0}\n" +
                   $"- 部隊 {squads}（{squadGrunts} 体、おまけ込み）= {squadXp:0}\n- 機騎士 {generals}・ボス {finals} = {bossXp:0}\n" +
                   $"- 平原の雑魚の同時数 {horde.FieldMaxAlive}（倒し放題・合計には入れない）\n- **合計 {total:0}**\n";
        }
    }
}

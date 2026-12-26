using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Boss.EditorTools
{
    /// <summary>パックの配布元は編集せず、色が元から合うバリアントをボス用台本へ割り当てる。</summary>
    public static class BossFxSequenceBuilder
    {
        const string Output = "Assets/_Dev/Features/Boss/Resources/BossFx/";
        const string Cfxr = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/";
        const string Hovl = "Assets/ThirdParty/Hovl Studio/Sword slash VFX/Prefabs/";
        const string Orange = "Explosions/CFXR4 Explosion Orange (HDR) + Smoke";
        const string Purple = "Explosions/Variants/CFXR4 Explosion Purple (HDR)";
        const string Green = "Explosions/Variants/CFXR4 Explosion Green (HDR)";
        const string RedWave = "Explosions/Variants/CFXR4 Wave Explosion Red";
        const string PurpleWave = "Explosions/CFXR4 Wave Explosion Purple";
        const string BlueWave = "Explosions/Variants/CFXR4 Wave Explosion Blue";
        // Teleporter Rings（球状リング）の代替：四方へ鋭く走る直進スパーク・HDR スパーク爆発・粒子拡散。
        const string StraightSparks = "Electric/Variants/CFXR4 Sparks Explosion Straight (HDR)";
        const string BlueSparks = "Electric/Variants/CFXR4 Sparks Explosion (HDR, Blue)";
        const string OrangeSparks = "Electric/Variants/CFXR4 Sparks Explosion (HDR, Orange)";
        const string Disintegrate = "Magic Misc/CFXR4 Disintegrate (HDR)";
        const string DisintegrateCyan = "Magic Misc/Variants/CFXR4 Disintegrate Cyan (HDR)";
        const string Sparks = "Electric/Variants/CFXR4 Sparks Explosion (HDR, Small, Orange)";

        [MenuItem("Tinker/VFX/Build Boss FX Sequences")]
        public static void Build()
        {
            Directory.CreateDirectory(Output);
            // 橙の斬撃を赤や琥珀に寄せる。紫・緑は白ベースや同系色の素材を選ぶ。
            BuildProfile("Guardian", Orange, RedWave, OrangeSparks, Hovl + "Sword Slash 3", new Color(1f, .55f, .43f), false);
            BuildProfile("Varga", Orange, RedWave, OrangeSparks, Hovl + "Sword Slash 3", new Color(.9f, .33f, .34f), false);
            BuildProfile("Glaukos", Purple, PurpleWave, BlueSparks, Hovl + "Sword Slash 5", new Color(.95f, .48f, .8f), true);
            BuildProfile("Nebula", Green, Green, StraightSparks, Cfxr + "Sword Trails/Magical/CFXR4 Sword Slash POISON (180 Thick)", new Color(.62f, .95f, .52f), false);
            BuildProfile("Shiranui", Orange, Orange, OrangeSparks, Hovl + "Sword Slash 3", new Color(.95f, .85f, .43f), false);
            // 嵐牙の番人テュポーン（サメ）：紫白の雷と海のしぶき。
            BuildProfile("Typhon", Purple, BlueWave, BlueSparks, Hovl + "Sword Slash 5", new Color(.82f, .78f, 1.1f), true);
            AssetDatabase.SaveAssets();
        }

        static void BuildProfile(string name, string burst, string wave, string pillar, string slash, Color tint, bool tidal)
        {
            var steps = new List<BossFxSequence.Step>();
            void Add(BossFxEvent cue, string path, float scale, Color color, float y = 0f, float pitch = 0f)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path + ".prefab");
                if (prefab == null) { Debug.LogWarning("[BossFX] 素材なし: " + path); return; }
                steps.Add(new BossFxSequence.Step
                {
                    Event = cue, Prefab = prefab, Tint = color, Scale = scale,
                    Offset = Vector3.up * y, Euler = new Vector3(pitch, 0f, 0f)
                });
            }

            // 地面系の入力倍率は当たり半径。空中系はボスの体格を入力する。
            Add(BossFxEvent.Slash, slash, 1.25f, tint);
            Add(BossFxEvent.GroundImpact, Cfxr + wave, .30f, tint, .04f);
            Add(BossFxEvent.GroundImpact, Cfxr + burst, .22f, tint, .08f);
            Add(BossFxEvent.Roar, Cfxr + burst, .55f, tint);
            // Teleporter Rings の代替：直進スパーク・HDR スパーク爆発・粒子拡散でシャープかつ迫力ある演出に。
            Add(BossFxEvent.PhaseShift, Cfxr + StraightSparks, 1.0f, tint, .8f);
            Add(BossFxEvent.PhaseShift, Cfxr + burst, .8f, tint);
            Add(BossFxEvent.Knockdown, Cfxr + burst, .55f, tint);
            Add(BossFxEvent.Defeated, Cfxr + burst, 1.3f, tint);
            Add(BossFxEvent.Defeated, Cfxr + (tidal ? DisintegrateCyan : Disintegrate), 1.4f, tint, .6f);
            Add(BossFxEvent.Telegraph, Cfxr + pillar, .50f, tidal ? Color.white : tint);
            Add(BossFxEvent.Glint, Cfxr + Sparks, .43f, new Color(.85f, .75f, .6f));
            Add(BossFxEvent.Breath, Cfxr + Sparks, .6f, tint);
            Add(BossFxEvent.BreathImpact, Cfxr + burst, .46f, tint);
            Add(BossFxEvent.ShotImpact, Cfxr + wave, .35f, tint, .04f);
            Add(BossFxEvent.ShotImpact, Cfxr + burst, .34f, tint, .1f);
            Add(BossFxEvent.Geyser, Cfxr + pillar, .55f, tidal ? Color.white : tint, .15f);
            Add(BossFxEvent.Geyser, Cfxr + (tidal ? BlueWave : burst), .36f, tidal ? Color.white : tint, .08f);

            string path = Output + name + ".asset";
            var sequence = AssetDatabase.LoadAssetAtPath<BossFxSequence>(path);
            if (sequence == null)
            {
                sequence = ScriptableObject.CreateInstance<BossFxSequence>();
                AssetDatabase.CreateAsset(sequence, path);
            }
            sequence.Steps = steps.ToArray();
            EditorUtility.SetDirty(sequence);
        }
    }
}

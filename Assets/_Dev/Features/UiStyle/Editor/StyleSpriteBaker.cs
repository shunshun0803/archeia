using System.IO;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.UiKit.Editor
{
    /// <summary>
    /// メニュー `Tinker/UI/Bake Style Sprites`：方向 F1 のスプライトを PNG に焼く（決定的＝何度実行しても同じ）。
    /// 出力は Assets/_Dev/UI/Style/Resources/UiStyle/*.png。実行時は UiStyle.Sprite が Resources から読む。
    /// 9-slice の枠（Spec.Border）はインポート設定の spriteBorder に書く。
    /// </summary>
    public static class StyleSpriteBaker
    {
        const string Folder = "Assets/_Dev/UI/Style/Resources/UiStyle";

        [MenuItem("Tinker/UI/Bake Style Sprites")]
        public static void Bake()
        {
            Directory.CreateDirectory(Folder);
            // 旧い方向（真鍮など）の PNG が残らないよう、一覧にない物は消す。
            var keep = new System.Collections.Generic.HashSet<string>();
            foreach (var sp in StyleSpriteFactory.Specs) keep.Add(sp.Name);
            foreach (var f in Directory.GetFiles(Folder, "*.png"))
                if (!keep.Contains(Path.GetFileNameWithoutExtension(f))) AssetDatabase.DeleteAsset(f.Replace(Path.DirectorySeparatorChar, '/'));
            foreach (var spec in StyleSpriteFactory.Specs)
            {
                var tex = StyleSpriteFactory.CreateTexture(spec.Name);
                string path = $"{Folder}/{spec.Name}.png";
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = 100f;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.filterMode = FilterMode.Bilinear;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.spriteBorder = spec.Border > 0 ? new Vector4(spec.Border, spec.Border, spec.Border, spec.Border) : Vector4.zero;
                imp.SaveAndReimport();
            }
            UiStyle.ClearCache();
            AssetDatabase.SaveAssets();
            Debug.Log($"[UiStyle] {StyleSpriteFactory.Specs.Length} 枚のスプライトを {Folder} に焼きました");
        }
    }
}

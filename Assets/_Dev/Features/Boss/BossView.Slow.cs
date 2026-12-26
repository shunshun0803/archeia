using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Boss
{
    public sealed partial class BossView
    {
        static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        readonly List<(Renderer Renderer, int Index, MaterialPropertyBlock Original)> _slowTint = new();
        bool _showingSlow;

        /// <summary>体の発光を少し氷色に寄せる。開始・終了時だけ書き、素材や元の個別設定は保持する。</summary>
        public void SetSlowed(bool slowed)
        {
            if (_showingSlow == slowed) return;
            _showingSlow = slowed;
            if (!slowed)
            {
                foreach (var entry in _slowTint)
                    if (entry.Renderer != null)
                        entry.Renderer.SetPropertyBlock(entry.Original, entry.Index);
                _slowTint.Clear();
                return;
            }

            if (_renderers == null) return;
            var block = new MaterialPropertyBlock();
            foreach (var renderer in _renderers)
            {
                if (renderer is not (MeshRenderer or SkinnedMeshRenderer)) continue;
                var materials = renderer.sharedMaterials;
                for (int index = 0; index < materials.Length; index++)
                {
                    var material = materials[index];
                    if (material == null) continue;
                    int id = material.HasProperty(GlowColorId) ? GlowColorId : EmissionColorId;
                    if (!material.HasProperty(id)) continue;

                    // マテリアル単位の設定がなければ、Renderer 全体に効いている設定を引き継ぐ。
                    var original = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(original, index);
                    renderer.GetPropertyBlock(block, index);
                    if (block.isEmpty) renderer.GetPropertyBlock(block);
                    Color color = block.HasColor(id) ? block.GetColor(id) : material.GetColor(id);
                    if (color.maxColorComponent <= 0f) continue;
                    var ice = new Color(.32f, .76f, 1f, color.a) * color.maxColorComponent;
                    ice.a = color.a;
                    block.SetColor(id, Color.Lerp(color, ice, .4f));
                    renderer.SetPropertyBlock(block, index);
                    _slowTint.Add((renderer, index, original.isEmpty ? null : original));
                }
            }
        }
    }
}

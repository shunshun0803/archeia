using UnityEngine;

namespace TinkerTinker.Volcano
{
    /// <summary>
    /// 第 6 章④ 最終ボス「永遠の鋳造者、アルケウス」（ヘルキャット）の 3 段階決戦の配線。
    /// ボスのルートに付け、BossScope._hellcat に入れる（VolcanoBossBuilder が組む）。
    /// </summary>
    public sealed class HellcatConfig : MonoBehaviour
    {
        [SerializeField] Vector3 _altarCenter;
        [SerializeField] float _arenaRadius = 22f;
        [SerializeField] bool _waitForBeastDefeat;
        [SerializeField] string _bodyMaterialName = "Archeus";
        [SerializeField] Color _kingGlow = new Color(1.6f, 0.45f, 0.14f);
        [SerializeField] Color _meltdownGlow = new Color(2.2f, 0.72f, 0.18f);
        [SerializeField] Color _finalRiteGlow = new Color(1.6f, 2.0f, 2.5f);
        [SerializeField] Light[] _arenaLights = System.Array.Empty<Light>();

        public Vector3 AltarCenter => _altarCenter;
        public float ArenaRadius => _arenaRadius;
        public bool WaitForBeastDefeat => _waitForBeastDefeat;
        public string BodyMaterialName => _bodyMaterialName;
        public Color KingGlow => _kingGlow;
        public Color MeltdownGlow => _meltdownGlow;
        public Color FinalRiteGlow => _finalRiteGlow;
        public Light[] ArenaLights => _arenaLights;
    }
}

using TinkerTinker.Travel;

namespace TinkerTinker.Perks
{
    /// <summary>強化の保存先を ProgressModel（PlayerPrefs の JSON）へつなぐ薄い橋。</summary>
    public sealed class PerkStore : IPerkStore
    {
        readonly ProgressModel _progress;
        public PerkStore(ProgressModel progress) { _progress = progress; }
        public string Region => _progress.PerkRegion;
        public string Json => _progress.PerkJson;
        public void Write(string region, string json, bool immediate) => _progress.SetPerkState(region, json, immediate);
    }
}

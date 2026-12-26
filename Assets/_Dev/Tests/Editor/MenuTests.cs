using NUnit.Framework;
using TinkerTinker.Menu;
using TinkerTinker.Travel;

namespace TinkerTinker.Tests.EditMode
{
    /// <summary>メニュー：設定の保存、タイトルの「つづきから」。</summary>
    public sealed class MenuTests
    {
        sealed class MemorySettings : ISettingsStorage
        {
            public string Json = "";
            public string Load() => Json;
            public void Save(string json) => Json = json;
        }

        sealed class MemoryProgress : IProgressStorage
        {
            public string Json = "";
            public string Load() => Json;
            public void Save(string json) => Json = json;
        }

        [Test]
        public void Settings_DefaultsClampAndPersist()
        {
            var storage = new MemorySettings();
            var s = new SettingsModel(storage);
            Assert.AreEqual(1f, s.Master.CurrentValue);
            s.Set(SettingKind.Bgm, 0.3f);
            s.Set(SettingKind.Sfx, 2f);
            Assert.AreEqual(1f, s.Sfx.CurrentValue, "1 を超えない");
            var reloaded = new SettingsModel(storage); // 別のシーンで作り直した
            Assert.AreEqual(0.3f, reloaded.Bgm.CurrentValue, 1e-4f);
            Assert.AreEqual(1f, reloaded.Get(SettingKind.Sfx));
        }

        [Test]
        public void Progress_LastSceneEnablesContinue()
        {
            var storage = new MemoryProgress();
            var p = new ProgressModel(storage);
            Assert.IsFalse(p.HasAnyProgress, "始めたばかりは つづきから を押せない");
            p.SetLastScene("Assets/_Dev/Scenes/Hub.unity");
            var reloaded = new ProgressModel(storage);
            Assert.IsTrue(reloaded.HasAnyProgress);
            Assert.AreEqual("Assets/_Dev/Scenes/Hub.unity", reloaded.LastScene);
            reloaded.ResetAll();
            Assert.IsFalse(new ProgressModel(storage).HasAnyProgress, "はじめからで消える");
        }
    }
}

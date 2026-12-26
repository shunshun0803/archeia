using System;
using R3;
using UnityEngine;

namespace TinkerTinker.Menu
{
    /// <summary>設定の保存先（テストで差し替えられるように）。</summary>
    public interface ISettingsStorage
    {
        string Load();
        void Save(string json);
    }

    /// <summary>PlayerPrefs に JSON で保存する（セーブ＝ProgressModel とは別の鍵。「はじめから」で設定は消えない）。</summary>
    public sealed class PlayerPrefsSettingsStorage : ISettingsStorage
    {
        const string Key = "TinkerTinker.Settings";

        public string Load() => PlayerPrefs.GetString(Key, "");

        public void Save(string json)
        {
            PlayerPrefs.SetString(Key, json);
            PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// 設定（純粋 C#・テスト `MenuTests`）：全体・BGM・効果音の音量（0..1）。
    /// タイトル画面とポーズメニューの両方から変える。値が変わるたびに保存し、音の監督（AudioDirector）やタイトルが購読して反映する。
    /// シーンをまたいでも同じ値にしたいが static は使わない方針なので、各シーンのスコープで作り直して保存先から読み直す（ProgressModel と同じ）。
    /// </summary>
    public sealed class SettingsModel : IDisposable
    {
        [Serializable]
        sealed class Data
        {
            public float Master = 1f;
            public float Bgm = 0.8f;
            public float Sfx = 1f;
            public float Vibration = 1f; // コントローラーの振動の強さ（0＝切る）
            public float Outline = 0f;   // 輪郭線（FlatKit Outline）の ON(1)/OFF(0)。試験導入なので既定は OFF
        }

        readonly ISettingsStorage _storage;
        readonly ReactiveProperty<float> _master;
        readonly ReactiveProperty<float> _bgm;
        readonly ReactiveProperty<float> _sfx;
        readonly ReactiveProperty<float> _vibration;
        readonly ReactiveProperty<float> _outline;

        public ReadOnlyReactiveProperty<float> Master => _master;
        public ReadOnlyReactiveProperty<float> Bgm => _bgm;
        public ReadOnlyReactiveProperty<float> Sfx => _sfx;
        public ReadOnlyReactiveProperty<float> Vibration => _vibration;
        /// <summary>輪郭線の ON/OFF（0 か 1）。画面の見た目の好みなのでセーブとは別にここへ保存する。</summary>
        public ReadOnlyReactiveProperty<float> Outline => _outline;

        public SettingsModel(ISettingsStorage storage)
        {
            _storage = storage;
            var d = Parse(storage.Load());
            _master = new ReactiveProperty<float>(Mathf.Clamp01(d.Master));
            _bgm = new ReactiveProperty<float>(Mathf.Clamp01(d.Bgm));
            _sfx = new ReactiveProperty<float>(Mathf.Clamp01(d.Sfx));
            _vibration = new ReactiveProperty<float>(Mathf.Clamp01(d.Vibration));
            _outline = new ReactiveProperty<float>(d.Outline >= 0.5f ? 1f : 0f);
        }

        static Data Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return new Data();
            try { return JsonUtility.FromJson<Data>(json) ?? new Data(); }
            catch (ArgumentException) { return new Data(); }
        }

        public void Set(SettingKind kind, float value)
        {
            value = Mathf.Clamp01(value);
            switch (kind)
            {
                case SettingKind.Master: _master.Value = value; break;
                case SettingKind.Bgm: _bgm.Value = value; break;
                case SettingKind.Sfx: _sfx.Value = value; break;
                case SettingKind.Vibration: _vibration.Value = value; break;
                case SettingKind.Outline: _outline.Value = value >= 0.5f ? 1f : 0f; break;
            }
            _storage.Save(JsonUtility.ToJson(new Data { Master = _master.Value, Bgm = _bgm.Value, Sfx = _sfx.Value, Vibration = _vibration.Value, Outline = _outline.Value }));
        }

        public float Get(SettingKind kind) => kind switch
        {
            SettingKind.Master => _master.Value,
            SettingKind.Bgm => _bgm.Value,
            SettingKind.Vibration => _vibration.Value,
            SettingKind.Outline => _outline.Value,
            _ => _sfx.Value,
        };

        public void Dispose()
        {
            _master.Dispose();
            _bgm.Dispose();
            _sfx.Dispose();
            _vibration.Dispose();
            _outline.Dispose();
        }
    }

    public enum SettingKind
    {
        Master,
        Bgm,
        Sfx,
        Vibration,
        Outline,
    }
}

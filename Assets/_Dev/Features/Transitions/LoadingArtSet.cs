using System;
using UnityEngine;

namespace TinkerTinker.Transitions
{
    /// <summary>
    /// 読み込み画面の背景の絵の一覧（Assets/_Dev/Resources/Loading/LoadingArtSet.asset）。
    /// 読み込み画面は常駐の UI で、シーンに参照を置けないので Resources 経由で読む（UiFontSet と同じ方式）。
    /// 絵は `Tinker/Transitions/Capture Loading Art` が Assets/_Dev/UI/Loading/*.png に撮って、この一覧へ入れる。
    /// </summary>
    public sealed class LoadingArtSet : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string Key;
            public Sprite Art;
        }

        public Entry[] Entries = Array.Empty<Entry>();

        public Sprite Find(string key)
        {
            if (string.IsNullOrEmpty(key) || Entries == null) return null;
            foreach (var e in Entries) if (e.Key == key) return e.Art;
            return null;
        }
    }
}

using TinkerTinker.Transitions;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TinkerTinker.Story
{
    /// <summary>
    /// 章のシーンを読み込む（状態を持たない道具）。
    /// 2026-11-16 から、読み込みは読み込み画面（<see cref="LoadingScreen"/>）を挟んだ非同期読み込みになった
    /// （暗転 → 行き先の章の札・題・絵・ヒント → LoadSceneAsync → 明転）。
    /// エディタではビルド設定に入っていないシーンも読めるよう、パスで読み込む（EditorSceneManager.LoadSceneAsyncInPlayMode）。
    /// ビルドではビルド設定のシーン一覧から名前で探す（章のシーンはビルド設定に入れておくこと）。
    /// </summary>
    public static class SceneLoader
    {
        /// <summary>
        /// path（Assets/ からのパス）のシーンへ。空なら今のシーンを読み直す。
        /// alreadyBlack＝呼び出し側がすでに画面を真っ黒にしている（渡りの門・タイトルの退場）。暗転をほぼ省く。
        /// plain＝絵・ヒントの読み込み画面を出さず、黒い画面だけでつなぐ（スタッフロール → タイトル）。
        /// </summary>
        public static void Load(string path, bool alreadyBlack = false, bool plain = false)
        {
            if (!Application.isPlaying) { LoadImmediate(path); return; }
            LoadingScreen.Load(path, alreadyBlack, plain);
        }

        /// <summary>読み込み画面を挟まず、その場で切り替える（試作のやり直しなど）。</summary>
        public static void LoadImmediate(string path)
        {
            Time.timeScale = 1f;
            if (string.IsNullOrEmpty(path)) path = SceneManager.GetActiveScene().path;
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            SceneManager.LoadScene(name);
#endif
        }
    }
}

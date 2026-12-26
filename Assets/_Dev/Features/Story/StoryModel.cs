using System;
using System.Collections.Generic;
using R3;
using UnityEngine;

namespace TinkerTinker.Story
{
    /// <summary>流れているムービーの種類（曲を選ぶのに使う）。</summary>
    public enum StoryMovie { None, Opening, Ending }

    /// <summary>
    /// 物語の進み具合（純粋 C#・Scoped）。
    ///  ・どの場所に入ったことがあるか（地名は初めて入った時だけ出す＝何度も出るとうるさい）
    ///  ・結末を見せてほしいという合図（GameFlowPresenter が結果画面のボタンで出し、StoryPresenter が受ける）
    /// </summary>
    public sealed class StoryModel : IDisposable
    {
        bool[] _visited = Array.Empty<bool>();
        readonly Subject<Unit> _endingRequested = new();
        readonly ReactiveProperty<bool> _playReady = new(true);
        readonly Subject<StoryCue> _cues = new();

        /// <summary>
        /// 物語の節目の合図（語りが始まった・行が出た・目覚め・起き上がり・灯火の声・地名…）。AudioDirector が聞いて BGM・効果音を鳴らす。
        /// 表示（StoryView）と音を分けるため、Presenter は合図を出すだけで音の中身は知らない。
        /// </summary>
        public Observable<StoryCue> Cues => _cues;

        public void Publish(StoryCue cue) => _cues.OnNext(cue);

        readonly ReactiveProperty<bool> _inPrologue = new(false);
        readonly ReactiveProperty<bool> _inGreeting = new(false);

        /// <summary>
        /// プロローグ（あらすじ → 目覚め → 灯火の声）の最中か＝プロローグの曲を流す。合図（Subject）ではなく状態にしているのは、
        /// StoryPresenter の Start が AudioDirector の購読より先に走ることがあり、始まりの合図を取りこぼしたため。
        /// </summary>
        public ReadOnlyReactiveProperty<bool> InPrologue => _inPrologue;

        public void SetInPrologue(bool value) => _inPrologue.Value = value;

        /// <summary>目覚め直後の「灯火の声」が語りかけている最中か。チュートリアルはこれが終わるまで表示を待つ。</summary>
        public ReadOnlyReactiveProperty<bool> InGreeting => _inGreeting;

        public void SetInGreeting(bool value) => _inGreeting.Value = value;

        readonly ReactiveProperty<StoryMovie> _movie = new(StoryMovie.None);

        /// <summary>今流れているムービー（オープニング／エンディング）＝ムービー専用の曲を流す。取りこぼさないよう状態にする。</summary>
        public ReadOnlyReactiveProperty<StoryMovie> Movie => _movie;

        public void SetMovie(StoryMovie movie) => _movie.Value = movie;

        readonly ReactiveProperty<bool> _inStaffRoll = new(false);

        /// <summary>スタッフロールの最中か＝スタッフロールの曲を流す。プロローグと同じく、取りこぼさないよう合図ではなく状態にする。</summary>
        public ReadOnlyReactiveProperty<bool> InStaffRoll => _inStaffRoll;

        public void SetInStaffRoll(bool value) => _inStaffRoll.Value = value;

        /// <summary>
        /// 始まりの演出（目覚め・灯火の声）が終わって、遊び始めてよいか。チュートリアルはこれを待ってから最初の段階を出す。
        /// 物語のデータが無いシーンでは最初から true（StoryPresenter が演出を始める時に false にする）。
        /// </summary>
        public ReadOnlyReactiveProperty<bool> PlayReady => _playReady;

        public void SetPlayReady(bool ready) => _playReady.Value = ready;

        /// <summary>結末を見せて次の章へ進んでほしい。</summary>
        public Observable<Unit> EndingRequested => _endingRequested;

        public void RequestEnding() => _endingRequested.OnNext(Unit.Default);

        public void Begin(int areaCount) => _visited = new bool[Mathf.Max(0, areaCount)];

        /// <summary>
        /// プレイヤーの位置から、初めて入った場所の番号を返す（無ければ -1）。並びの先にある場所を優先する
        /// （初期エリアの中庭と谷道のように重なる所は、狭い方を先に並べる）。入った場所は覚えて、次からは返さない。
        /// </summary>
        public int CheckArea(Vector3 position, IReadOnlyList<StoryArea> areas)
        {
            for (int i = 0; i < areas.Count && i < _visited.Length; i++)
            {
                Vector3 d = position - areas[i].Center;
                d.y = 0f;
                if (d.magnitude > areas[i].Radius) continue;
                // 重なっている時は先の場所だけを見る（後ろの広い場所に「入った」ことにはしない）。
                if (_visited[i]) return -1;
                _visited[i] = true;
                return i;
            }
            return -1;
        }

        public void Dispose()
        {
            _endingRequested.Dispose();
            _playReady.Dispose();
            _cues.Dispose();
            _inPrologue.Dispose();
            _inStaffRoll.Dispose();
            _movie.Dispose();
        }
    }

    /// <summary>物語の節目（音を鳴らすきっかけ）。</summary>
    public enum StoryCue
    {
        NarrationOpen,   // 黒い板に章の札と題が出た（始まり・結末）
        NarrationLine,   // 語りの 1 行が出た
        Awaken,          // 目覚め：暗転が明け始めた（光が戻る）
        Rise,            // 目覚め：起き上がり始めた
        Arrive,          // 到着：灯火台の前で立ち上がる（祠から渡ってきた・復活ではない）
        GreetingLine,    // 灯火の声の 1 行が出た
        AreaName,        // 地名が出た
        MovieRed,        // ムービー：遺跡の光が赤く染まった
        MovieRoar,       // ムービー：竜の咆哮
        MovieTitle,      // ムービー：題が出た
    }
}

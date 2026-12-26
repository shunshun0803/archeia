using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TinkerTinker.Boss.EditorTools
{
    /// <summary>
    /// デバッグ：ボスの「硬直」を見張る（エディタだけ。Play 中は常に動く）。
    ///
    /// 【なぜ】「条件は分からないがボスが硬直する時がある」（2026-10-13）。再現の条件が分からないので、遊んでいる間ずっと見張り、
    ///   起きた瞬間の様子をコンソールに残す。ボスの頭脳（BossModel）は「アニメの進捗が終わりの点に届いたら次へ」で進むものが多く、
    ///   進捗が止まる・届かないと抜けられなくなる。
    /// 【何を見るか】ボスごとに、状態（State）・アニメの名前・再生し直しの番号（AnimationSerial）・進捗（normalizedTime）を毎更新読む。
    ///   次のどちらかが <see cref="StallSeconds"/> 秒続いたら警告を 1 回出す（同じ硬直では繰り返さない）：
    ///    ① 状態もアニメの番号も変わらない（様子見・横歩き・ダウン中など、時間で抜ける状態は対象外）
    ///    ② 進捗が止まっている（Animator の速さ・遷移の様子も一緒に出す）
    /// 登場前・撃破後は見ない。
    /// </summary>
    [InitializeOnLoad]
    public static class BossStallWatch
    {
        const float StallSeconds = 6f;

        sealed class Track
        {
            public string State, Anim;
            public int Serial;
            public float Nt;
            public double SinceChange, SinceNtMove;
            public bool Reported;
        }

        static readonly Dictionary<int, Track> _tracks = new();

        /// <summary>時間で抜ける・ずっと続いてよい状態（見張りの ① から外す）。</summary>
        static readonly HashSet<string> LongStates = new()
        {
            "Hidden", "Dormant", "Dead", "Observe", "Strafe", "Chase", "KnockdownLoop", "AirHover", "Arrive",
        };

        static BossStallWatch()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.ExitingPlayMode) _tracks.Clear(); };
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isPaused) return;
            double now = EditorApplication.timeSinceStartup;
            foreach (var scope in Object.FindObjectsByType<BossScope>(FindObjectsSortMode.None))
            {
                if (scope.Container == null) continue;
                var view = scope.GetComponentInChildren<BossView>();
                if (view == null) continue;
                BossModel model;
                try { model = (BossModel)scope.Container.Resolve(typeof(BossModel)); }
                catch { continue; }

                string state = model.State.CurrentValue.ToString();
                if (state == "Hidden" || state == "Dead") { _tracks.Remove(scope.GetInstanceID()); continue; }
                string anim = model.Animation;
                float nt = view.GetNormalizedTime(anim);

                int id = scope.GetInstanceID();
                if (!_tracks.TryGetValue(id, out var t))
                {
                    _tracks[id] = new Track { State = state, Anim = anim, Serial = model.AnimationSerial, Nt = nt, SinceChange = now, SinceNtMove = now };
                    continue;
                }
                if (t.State != state || t.Anim != anim || t.Serial != model.AnimationSerial)
                {
                    t.State = state; t.Anim = anim; t.Serial = model.AnimationSerial;
                    t.SinceChange = now; t.SinceNtMove = now; t.Reported = false;
                }
                if (Mathf.Abs(nt - t.Nt) > 1e-4f) t.SinceNtMove = now;
                t.Nt = nt;
                if (t.Reported) continue;

                bool stuckState = !LongStates.Contains(state) && now - t.SinceChange > StallSeconds;
                bool stuckAnim = now - t.SinceNtMove > StallSeconds && Time.timeScale > 0f;
                if (!stuckState && !stuckAnim) continue;
                t.Reported = true;

                var an = view.GetComponentInChildren<Animator>();
                string animInfo = "Animator なし";
                if (an != null)
                {
                    var cur = an.GetCurrentAnimatorStateInfo(0);
                    var next = an.GetNextAnimatorStateInfo(0);
                    bool tr = an.IsInTransition(0);
                    animInfo = $"Animator speed={an.speed:F2} enabled={an.enabled} 遷移中={tr} 今のステートが目的と一致={cur.IsName(anim)} " +
                               $"今の進捗={cur.normalizedTime:F2} 次={(tr ? next.normalizedTime.ToString("F2") : "-")}";
                }
                Debug.LogWarning($"[BossStallWatch] {view.name} が {(stuckState ? "同じ状態のまま" : "アニメの進捗が止まったまま")} {StallSeconds} 秒以上：" +
                                 $"状態={state} アニメ={anim} 番号={model.AnimationSerial} 進捗={nt:F2} 速さの倍率={model.AnimationSpeed * model.AnimationSpeedScale:F2} " +
                                 $"HP={model.Hp.CurrentValue:F0} 形態={model.Phase.CurrentValue} timeScale={Time.timeScale:F2} / {animInfo}", view);
            }
        }
    }
}

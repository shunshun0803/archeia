using System;
using System.Collections.Generic;
using R3;
using TinkerTinker.Combat;
using TinkerTinker.Grunt;
using TinkerTinker.Tutorial;
using UnityEngine;
using VContainer.Unity;

namespace TinkerTinker.Navigation
{
    /// <summary>
    /// 道しるべの Presenter（純粋 C#）。毎フレーム「今の状況」を集めて <see cref="NavObjectives.Build"/> に決めさせ、View へ渡す。
    ///
    /// 状況の出どころ：
    ///  ・拠点の状態・平原に入ったか・門が開いたか → EncounterModel（Singleton。ボスの子スコープとも共有）
    ///  ・武将が戦場にいるか → EncounterModel.GeneralEvents（Appeared で ON、Defeated / Retreated で OFF）
    ///  ・チュートリアル中か → TutorialModel
    ///  ・章のボスと戦っているか → CombatEventHub.BossCues（最後のボスの Arrive で ON、倒れてやり直し＝PlayerRespawned で OFF。
    ///    撃破後も ON のまま）。戦闘中も門の矢印が出ていた（2026-10-13）ので、ボスが現れたら門は指さない
    ///  ・各物の位置 → View（シーンの参照）
    ///
    /// 【地図は少しずつ・目印は見つけてから】（2026-10-02）地図の輪と道は歩いた所から描き足し（MapReveal）、拠点・灯火台・門・武将は
    ///  そのエリアが地図に出たか近くまで行った物だけ、地図と画面の端の矢印に出す（行ったことのない所は指さない＝探索して見つける。
    ///  拠点は空への光の柱が遠くから見えるので、それを頼りに近づく）。チュートリアル直後の「平原へ」だけは常に出す。
    ///  見えた所は ProgressModel に地方ごとに残す。
    /// </summary>
    public sealed class NavigationPresenter : IStartable, ITickable, IDisposable
    {
        readonly INavigationView _view;
        readonly EncounterModel _encounter;
        readonly TutorialModel _tutorial;
        readonly TinkerTinker.Travel.ProgressModel _progress;
        readonly TinkerTinker.Story.StageConfig _stage;
        readonly CombatEventHub _combatEvents;
        readonly TinkerTinker.Fortress.FortressInteractions _fortress; // 第 5 章：嵐の目の位置・見晴らしで地図を開く合図
        readonly TinkerTinker.GameFlow.GameFlowConfig _flow;           // 灯守の祠：次に進む章の門へ目標マーカーを向ける
        readonly GruntHordeConfig _horde;                              // 無双：細かい経由地（ProbeWaypoints）ナビ用
        readonly CompositeDisposable _disposables = new();
        readonly List<NavTarget> _targets = new();
        readonly List<NavTarget> _shown = new();
        readonly List<int> _newAreas = new();
        readonly List<int> _newSegments = new();
        readonly List<string> _newKeys = new();
        MapReveal _reveal;
        bool _generalActive;
        bool _bossFight;

        public NavigationPresenter(INavigationView view, EncounterModel encounter, TutorialModel tutorial,
                                   TinkerTinker.Travel.ProgressModel progress, TinkerTinker.Story.StageConfig stage,
                                   CombatEventHub combatEvents, TinkerTinker.Fortress.FortressInteractions fortress,
                                   TinkerTinker.GameFlow.GameFlowConfig flow = null, GruntHordeConfig horde = null)
        {
            _fortress = fortress;
            _flow = flow;
            _horde = horde;
            _view = view;
            _encounter = encounter;
            _tutorial = tutorial;
            _progress = progress;
            _stage = stage;
            _combatEvents = combatEvents;
        }

        int _navWaypointIdx = -1;
        int _navWaypointTargetPlaza = -1;

        string RegionId => _stage != null && _stage.Stage != null ? _stage.Stage.RegionId : "";

        public void Start()
        {
            _reveal = new MapReveal(_view.MapAreas, _view.MapSegments);
            // 保存から戻す（「a3」「s12」「m-62,2」）。
            foreach (var key in _progress.MapRevealsOf(RegionId))
            {
                if (key.Length < 2) continue;
                string body = key.Substring(1);
                if (key[0] == 'a' && int.TryParse(body, out int a)) _reveal.RestoreArea(a);
                else if (key[0] == 's' && int.TryParse(body, out int s)) _reveal.RestoreSegment(s);
                else if (key[0] == 'm')
                {
                    var xy = body.Split(',');
                    if (xy.Length == 2 && int.TryParse(xy[0], out int x) && int.TryParse(xy[1], out int z)) _reveal.RestoreMarker(new Vector2Int(x, z));
                }
            }
            _view.SetMapRevealed(_reveal.AreaShown, _reveal.SegmentShown);

            _encounter.GeneralEvents
                .Subscribe(e => _generalActive = e.Kind == GeneralEventKind.Appeared)
                .AddTo(_disposables);
            // 章のボス（中ボスの武将は除く）が現れたら門の矢印を消す。倒れてやり直すと登場前に戻るので矢印も戻す。
            _combatEvents.BossCues
                .Subscribe(c => { if (c.Final && c.Kind == BossCueKind.Arrive) _bossFight = true; })
                .AddTo(_disposables);
            _combatEvents.PlayerRespawned.Subscribe(_ => _bossFight = false).AddTo(_disposables);
        }

        public void Tick()
        {
            var s = new NavSituation
            {
                TutorialRunning = _tutorial.IsRunning,
                PlainEngaged = _encounter.Engaged.CurrentValue,
                BossUnlocked = _encounter.BossUnlocked.CurrentValue,
                GeneralActive = _generalActive && _view.TryGetGeneralPosition(out _),
                PlainCenter = _view.PlainCenter,
                HasPlain = _view.HasPlain,
                HasGate = _view.HasGate,
                GatePosition = _view.GatePosition,
                BossFight = _bossFight,
                PlayerPosition = _view.PlayerPosition,
                HasPlayerPosition = true,
            };
            if (_view.TryGetGeneralPosition(out var general)) s.GeneralPosition = general;
            NavObjectives.Build(s, _view.BasePositions, _encounter.Bases, _view.BonfirePositions, _view.BonfireLit, _targets);

            // 地図を描き足し、目印は見つけた物だけに絞る。新しく分かった所はまとめて保存する。
            Vector3 player = _view.PlayerPosition;
            _newAreas.Clear();
            _newSegments.Clear();
            _newKeys.Clear();
            if (_reveal.Explore(player, _newAreas, _newSegments))
            {
                _view.SetMapRevealed(_reveal.AreaShown, _reveal.SegmentShown);
                foreach (int i in _newAreas) _newKeys.Add("a" + i);
                foreach (int i in _newSegments) _newKeys.Add("s" + i);
            }
            // 灯台の見晴らし（第 5 章）：地図の全域が見える。見えた分は保存する。
            if (_fortress != null && _fortress.RevealWholeMap && RevealAllNow())
            {
                _view.SetMapRevealed(_reveal.AreaShown, _reveal.SegmentShown);
                foreach (int i in _newAreas) _newKeys.Add("a" + i);
                foreach (int i in _newSegments) _newKeys.Add("s" + i);
            }
            _shown.Clear();
            // 灯守の祠：次に進むべき章の門（Available）へ目標マーカー（方角帯＋金の矢印）を向ける。
            if (!_encounter.MusouRun && _flow != null && _flow.Gates != null && _flow.Gates.Length >= 3)
            {
                foreach (var gate in _flow.Gates)
                {
                    if (gate == null) continue;
                    var state = TinkerTinker.Travel.TravelGate.Evaluate(gate.ScenePath, gate.RegionId, gate.RequiredCleared, _progress);
                    if (state != TinkerTinker.Travel.TravelGateState.Available) continue;
                    _shown.Add(new NavTarget(NavKind.NextArea, gate.Position + Vector3.up * 1.2f, gate.Label, true, true));
                    break;
                }
            }
            // 無双：次の広場（移動中は細かい経由地チェックポイントも順次案内して階段・橋・曲がり角で迷わせない）。
            if (_encounter.MusouRun)
            {
                var layout = _encounter.MusouArea.Layout;
                // 群れとの戦いが始まる前は、まだ最初のエリアにも着いていない＝そこを指す。
                int next = _encounter.Engaged.CurrentValue ? layout.NextPlaza(_encounter.MusouPlaza) : 0;
                if (next >= 0)
                {
                    var p = layout.PlazaAt(next);
                    Vector3 dest = new Vector3(p.X, 0f, p.Z);
                    var terrain = Terrain.activeTerrain; // 広場の床の高さ。矢印が地面の下を指さないように
                    if (terrain != null) dest.y = terrain.SampleHeight(dest) + terrain.transform.position.y;
                    bool open = _encounter.MusouArea.CanEnter(next, _encounter.BossUnlocked.CurrentValue);
                    Vector3 guidePos = dest;
                    string guideLabel = layout.PlazaLabel(next);
                    if (open && TryResolveNextWaypoint(player, next, dest, out Vector3 wp))
                    {
                        guidePos = wp;
                        guideLabel = $"{layout.PlazaLabel(next)}へ";
                    }
                    _shown.Add(new NavTarget(NavKind.NextArea, guidePos, guideLabel, open, open));
                }
            }
            if (_encounter.MusouCaptainPosition is Vector3 captain)
                _shown.Add(new NavTarget(NavKind.Captain, captain, "精鋭", true));
            var battlefield = _encounter.MusouBattle;
            if (battlefield != null && battlefield.Started)
            {
                if (battlefield.Defending)
                    _shown.Add(new NavTarget(NavKind.BossGate, _encounter.MusouBeacon, "味方の灯台", true, true));
                if (!battlefield.GateClosed)
                    _shown.Add(new NavTarget(NavKind.BossGate, _encounter.MusouGate, "増援の門", true, true));
            }
            // 嵐の目は動く目印：見つける必要も覚える必要もなく、いつも地図に出す（矢印は出さない）。
            if (_fortress != null && _fortress.StormActive)
                _shown.Add(new NavTarget(NavKind.Storm, _fortress.StormPosition, "嵐の目", false));
            // 第 5 章：今やることの仕掛け（雷を呼ぶ避雷針）へ矢印。見つける必要はない（最初に覚える決まりなので）。
            if (_fortress != null && _fortress.HasObjectivePoint)
                _shown.Add(new NavTarget(NavKind.BossGate, _fortress.ObjectivePoint, _fortress.ObjectiveLabel, true, true));
            // 未制圧の拠点のうち最も近い 1 つは未踏でも常に道しるべへ出す（広いマップで迷子になるのを防ぐ）。
            int nearestBaseIdx = -1;
            float nearestBaseSq = float.MaxValue;
            for (int i = 0; i < _targets.Count; i++)
            {
                if (_targets[i].Kind != NavKind.Base) continue;
                float sq = (_targets[i].Position - player).sqrMagnitude;
                if (sq < nearestBaseSq) { nearestBaseSq = sq; nearestBaseIdx = i; }
            }
            for (int i = 0; i < _targets.Count; i++)
            {
                var t = _targets[i];
                // 無双では「チュートリアル直後は平原へ」の古い案内を出さない（2026-12-09 試遊「右側へ進むはずが中央の平原が目標」）。
                // 無双の道は東の岩場（エリア 1）から始まり、平原へ行く北の門は閉じたまま。行き先は上の「次のエリア」が受け持つ。
                if (_encounter.MusouRun && t.Kind == NavKind.Plain) continue;
                // 試作の拠点は立ち寄り先。地図の位置は残し、次の必須目標としては案内しない。
                if (_encounter.MusouRun && (t.Kind is NavKind.Base or NavKind.BaseCommander))
                    t = new NavTarget(t.Kind, t.Position, t.Label, false);
                // 同じ地点の拠点矢印は重ねず、地図上の拠点の印は残す。
                if (battlefield != null && battlefield.Started && (t.Kind is NavKind.Base or NavKind.BaseCommander) &&
                    ((battlefield.Defending && Vector3.SqrMagnitude(t.Position - _encounter.MusouBeacon) < 1f) ||
                     (!battlefield.GateClosed && Vector3.SqrMagnitude(t.Position - _encounter.MusouGate) < 1f)))
                    t = new NavTarget(t.Kind, t.Position, t.Label, false);
                // チュートリアル直後の平原、解放されたボス門、最も近い未制圧拠点は未踏でも常時案内する。
                if (t.Kind == NavKind.Plain || t.Kind == NavKind.BossGate || i == nearestBaseIdx)
                {
                    _shown.Add(t);
                    continue;
                }
                bool remember = t.Kind != NavKind.General;               // 動く武将は覚えない（その場で近い時だけ）
                if (!_reveal.IsMarkerKnown(t.Position, player, out bool newly, remember)) continue;
                if (newly && remember)
                {
                    var k = MapReveal.MarkerKey(t.Position);
                    _newKeys.Add("m" + k.x + "," + k.y);
                }
                _shown.Add(t);
            }
            // 拠点を見つけたら戦いの進み具合へ（HUD 右上の一覧が「未発見」から残りの敵の数に変わる）。
            var bases = _view.BasePositions;
            for (int i = 0; i < bases.Count && i < _encounter.Bases.Count; i++)
            {
                if (_encounter.Bases[i].Discovered) continue;
                if (_reveal.IsMarkerKnown(bases[i], player, out bool newlyBase))
                {
                    _encounter.MarkBaseDiscovered(i);
                    if (newlyBase)
                    {
                        var k = MapReveal.MarkerKey(bases[i]);
                        _newKeys.Add("m" + k.x + "," + k.y);
                    }
                }
            }
            if (_newKeys.Count > 0) _progress.AddMapReveals(RegionId, _newKeys);
            _view.SetTargets(_shown);
        }

        /// <summary>
        /// 次の目標広場までの道順（MusouChapter.ProbeWaypoints）から、今目指すべき細かい経由点（階段・橋・曲がり角）を選ぶ。
        /// 経由点から 14m 以内に近づくと自動で次の経由点へ進み、最後は目標広場そのものを指す。
        /// </summary>
        bool TryResolveNextWaypoint(Vector3 player, int targetPlaza, Vector3 dest, out Vector3 waypoint)
        {
            waypoint = dest;
            var wps = _horde != null && _horde.MusouChapter != null ? _horde.MusouChapter.ProbeWaypoints : null;
            if (wps == null || wps.Length == 0) return false;

            // 目標広場に一番近い経由点インデックスをゴールとする
            int goalIdx = -1;
            float bestGoalSq = float.MaxValue;
            for (int i = 0; i < wps.Length; i++)
            {
                float dx = wps[i].x - dest.x, dz = wps[i].z - dest.z;
                float sq = dx * dx + dz * dz;
                if (sq < bestGoalSq) { bestGoalSq = sq; goalIdx = i; }
            }
            if (goalIdx < 0) return false;

            // 目標広場が変わったら、プレイヤーに最も近い経由点（goalIdx 以下）の次から開始する
            if (_navWaypointTargetPlaza != targetPlaza || _navWaypointIdx < 0 || _navWaypointIdx > goalIdx)
            {
                _navWaypointTargetPlaza = targetPlaza;
                int nearest = 0;
                float bestSq = float.MaxValue;
                for (int i = 0; i <= goalIdx; i++)
                {
                    float sq = (wps[i] - player).sqrMagnitude;
                    if (sq < bestSq) { bestSq = sq; nearest = i; }
                }
                _navWaypointIdx = Mathf.Min(nearest + 1, goalIdx);
            }

            // 既に到達した（水平 14m 以内・高低差 8m 以内）最も奥の経由点まで一気に進め、ショートカット時の「後ろへ戻れ」逆走を防ぐ。
            for (int i = goalIdx; i >= _navWaypointIdx; i--)
            {
                float dx = wps[i].x - player.x, dz = wps[i].z - player.z, dy = Mathf.Abs(wps[i].y - player.y);
                if (dx * dx + dz * dz <= 14f * 14f && dy <= 8f)
                {
                    _navWaypointIdx = Mathf.Min(i + 1, goalIdx);
                    break;
                }
            }
            // 現在の経由点を少し脇で通り過ぎて先の経由点の方が近い場合も、前方へ自動スキップする。
            float curDx = wps[_navWaypointIdx].x - player.x, curDz = wps[_navWaypointIdx].z - player.z;
            float curSq = curDx * curDx + curDz * curDz;
            for (int j = _navWaypointIdx + 1; j <= goalIdx; j++)
            {
                float dx = wps[j].x - player.x, dz = wps[j].z - player.z;
                float sq = dx * dx + dz * dz;
                if (sq < curSq * 0.85f && sq <= 38f * 38f)
                {
                    _navWaypointIdx = j;
                    curSq = sq;
                }
            }

            // ゴール広場自体がもう近い（24m 以内）なら直接広場を指す
            if (new Vector2(dest.x - player.x, dest.z - player.z).sqrMagnitude <= 24f * 24f)
                return false;

            waypoint = wps[_navWaypointIdx] + Vector3.up * 1.4f;
            return true;
        }

        /// <summary>Explore で集めた分は _newKeys へ移し済みなので、一覧を空にしてから全域を開く（同じ鍵を 2 回入れない）。</summary>
        bool RevealAllNow()
        {
            _newAreas.Clear();
            _newSegments.Clear();
            return _reveal.RevealAll(_newAreas, _newSegments);
        }

        public void Dispose() => _disposables.Dispose();
    }
}

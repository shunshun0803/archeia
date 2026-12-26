using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Perks
{
    public static class AfterglowSkillRules
    {
        // 【ミラージュ L2】追撃の遅れ（秒）と元の技に対する威力（倍率）。
        public const float DelaySeconds = 0.25f;
        public const float DamageScale = 0.5f;
        public const float MasteryScale = 0.65f;
    }

    /// <summary>
    /// 残光（Afterglow）ビルドの「時間の決まり」を持つ純粋 C# の部品群（テスト `AfterglowTests`）。
    ///
    /// 【なぜ純粋クラスに分けるか】残光の強化はどれも「いつ出るか・いつ切れるか・何秒に 1 回か」という時間の決まりが中心。
    /// Unity の物理・描画から切り離しておくと、テストで秒数や回数をそのまま確かめられる（SkyTornado と同じ方針）。
    /// 当たりの実行（周りを集めてダメージ）は PlayerPresenter.Afterglow.cs、見た目は BuildVisualsPresenter がここの結果を読むだけ。
    /// 時刻は呼び出し側が渡す（Time.time や Time.unscaledTime）＝テストでは好きな値を入れられる。
    /// </summary>

    /// <summary>
    /// 加速（115）：すり抜けた（ジャスト回避）後の一定時間、移動と攻撃が速くなる。
    /// 時間が切れる前にもう一度すり抜けたら、重ねず「最初から数え直す」（倍率は強い方）。
    /// </summary>
    public sealed class AccelerationState
    {
        float _until = float.NegativeInfinity;
        float _scale = 1f;

        /// <summary>すり抜けた瞬間に呼ぶ。段階 0 なら何もしない。</summary>
        public void Trigger(int level, float now)
        {
            float scale = PerkEffects.AccelerationScale(level);
            if (scale <= 1f) return;
            _until = now + PerkEffects.AccelerationSeconds(level);
            _scale = scale;
        }

        public bool IsActive(float now) => now < _until;
        public float RemainingSeconds(float now) => Mathf.Max(0f, _until - now);

        /// <summary>今の速さの倍率（切れていれば 1）。</summary>
        public float Scale(float now) => now < _until ? _scale : 1f;

        public void Clear() { _until = float.NegativeInfinity; _scale = 1f; }
    }

    /// <summary>
    /// 残像の刃（114）：回避の終わり…ではなく「回避を始めた」瞬間に残した残像が、0.3 秒後に同じ場所を斬る。
    /// 段階 2 は残像が 2 体（回避の始まりと、その 0.15 秒後＝回避の中ほどの位置）。
    /// 続けて回避（二段ワープ）した時は、それぞれの回避が自分の残像を残す（待っている分は消さずに全部斬る）。
    /// </summary>
    public sealed class AfterimageBladeState
    {
        struct Pending
        {
            public Vector3 Position;
            public float FireAt;
        }

        readonly List<Pending> _pending = new List<Pending>();
        bool _midWaiting;
        float _midAt;
        float _midFireAt;

        public int PendingCount => _pending.Count + (_midWaiting ? 1 : 0);

        /// <summary>回避が始まった瞬間に呼ぶ。位置＝その時のプレイヤーの位置（ここに残像を置く）。</summary>
        public void OnEvadeStart(int level, float now, Vector3 position)
        {
            int count = PerkEffects.AfterimageBladeCount(level);
            if (count <= 0) return;
            _pending.Add(new Pending { Position = position, FireAt = now + PerkEffects.AfterimageBladeDelay });
            if (count >= 2)
            {
                _midWaiting = true;
                _midAt = now + PerkEffects.AfterimageBladeMidSeconds;
                _midFireAt = now + PerkEffects.AfterimageBladeDelay;
            }
        }

        /// <summary>
        /// 毎フレーム。currentPosition＝今のプレイヤーの位置（中ほどの残像の位置に使う）。
        /// markers＝今フレームに「残像を新しく置く」位置（見た目の側が使う）、fired＝今フレームに斬る位置。
        /// </summary>
        public void Tick(float now, Vector3 currentPosition, List<Vector3> markers, List<Vector3> fired)
        {
            if (_midWaiting && now >= _midAt)
            {
                _midWaiting = false;
                _pending.Add(new Pending { Position = currentPosition, FireAt = _midFireAt });
                markers?.Add(currentPosition);
            }
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                if (now < _pending[i].FireAt) continue;
                fired?.Add(_pending[i].Position);
                _pending.RemoveAt(i);
            }
        }

        public void Clear() { _pending.Clear(); _midWaiting = false; }
    }

    /// <summary>
    /// 残光の極み（残光カード 4 枚以上）の決め技「時間停止の連斬」の状態（純粋 C#）。
    /// すり抜けた瞬間に時間が止まり、近くの敵を最大 6 体、順番に斬って戻る。8 秒に 1 回。
    /// ここは「いつ・何番目の斬りを出すか」と「クールダウン」「無敵の期間」だけ。誰を斬るかは <see cref="PickTargets"/>（純粋関数）。
    /// 時刻は実時間（Time.unscaledTime）を渡すこと＝世界の時間を 0.05 倍に落としている間も進む。
    /// </summary>
    public sealed class AfterglowMasteryState
    {
        float _lastStart = float.NegativeInfinity;
        float _startedAt;
        int _cuts;
        int _next;
        bool _active;

        public bool IsActive => _active;
        public int CutCount => _cuts;

        /// <summary>始められるか（動いていない・クールダウンが明けている）。</summary>
        public bool CanStart(float now) => !_active && now - _lastStart >= PerkEffects.TimeStopCooldownSeconds;

        /// <summary>クールダウンの残り秒（0 なら使える）。</summary>
        public float CooldownRemaining(float now) => Mathf.Max(0f, PerkEffects.TimeStopCooldownSeconds - (now - _lastStart));

        public bool TryStart(float now, int cuts)
        {
            if (cuts <= 0 || !CanStart(now)) return false;
            _active = true;
            _lastStart = now;
            _startedAt = now;
            _cuts = Mathf.Min(cuts, PerkEffects.TimeStopMaxTargets);
            _next = 0;
            return true;
        }

        /// <summary>斬りを出す時刻（始めてからの秒）。n 回を 0.05〜0.5 秒に等間隔、戻るのは TimeStopSeconds。</summary>
        public static float CutTime(int index, int count) =>
            PerkEffects.TimeStopFirstCutSeconds + (PerkEffects.TimeStopLastCutSeconds - PerkEffects.TimeStopFirstCutSeconds) * index / Mathf.Max(1, count);

        /// <summary>次に出す斬りの番号（まだ時刻でなければ false）。続けて呼べば遅れて溜まった分も順に出る。</summary>
        public bool TryNextCut(float now, out int index)
        {
            index = -1;
            if (!_active || _next >= _cuts) return false;
            if (now - _startedAt < CutTime(_next, _cuts)) return false;
            index = _next++;
            return true;
        }

        /// <summary>全部斬り終えて戻る時刻になったか。</summary>
        public bool IsDone(float now) => _active && _next >= _cuts && now - _startedAt >= PerkEffects.TimeStopSeconds;

        float _graceUntil = float.NegativeInfinity;

        /// <summary>終わらせる（時間が戻る）。そこから少しの間は無敵のまま。</summary>
        public void Finish(float now)
        {
            _active = false;
            _graceUntil = now + PerkEffects.TimeStopGraceSeconds;
        }

        /// <summary>無敵か：動いている間と、終わってから少しの間（時間が戻る瞬間に当たらないように）。</summary>
        public bool IsInvulnerable(float now) => _active || now < _graceUntil;

        /// <summary>
        /// 斬る相手を選ぶ（純粋関数）。origin から range 以内（水平）の相手を、1 体につき一番近い点だけ数え、近い順に最大 max 体。
        /// points＝食らい判定の点、owners＝その点の持ち主の番号（同じ持ち主の点は 1 体として数える＝ボスの複数の食らい判定を 6 回斬りにしない）。
        /// 戻り値は points の添字（近い順）。
        /// </summary>
        public static List<int> PickTargets(Vector3 origin, IReadOnlyList<Vector3> points, IReadOnlyList<int> owners, float range, int max)
        {
            var result = new List<int>();
            if (points == null || owners == null || max <= 0) return result;
            var bestByOwner = new Dictionary<int, int>();
            for (int i = 0; i < points.Count && i < owners.Count; i++)
            {
                float d = Flat(points[i] - origin).magnitude;
                if (d > range) continue;
                if (!bestByOwner.TryGetValue(owners[i], out int j) || d < Flat(points[j] - origin).magnitude) bestByOwner[owners[i]] = i;
            }
            var picked = new List<int>(bestByOwner.Values);
            picked.Sort((a, b) =>
            {
                int c = Flat(points[a] - origin).sqrMagnitude.CompareTo(Flat(points[b] - origin).sqrMagnitude);
                return c != 0 ? c : a.CompareTo(b); // 同じ距離なら添字の小さい方（結果を決定的に）
            });
            for (int i = 0; i < picked.Count && i < max; i++) result.Add(picked[i]);
            return result;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}

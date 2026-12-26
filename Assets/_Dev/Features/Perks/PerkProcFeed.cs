using System.Collections.Generic;
using UnityEngine;

namespace TinkerTinker.Perks
{
    /// <summary>
    /// 左下 HUD に表示する「祝福発動（プロック）通知」の純粋 C# 管理モデル（EditMode テスト対象）。
    ///
    /// 【役割】
    ///  ・最大 3 行（新しいものが下、古いものが上へ押し出される）に制限し、戦闘視界を塞がない。
    ///  ・同じ祝福（PerkId）は CooldownSeconds（1.0 秒）以内の連発をスパム抑制し、
    ///    表示中であれば行を増やさず文言・残り時間・パルスだけ更新する。
    /// </summary>
    public sealed class PerkProcFeed
    {
        public const int MaxEntries = 3;
        public const float DisplaySeconds = 1.6f;
        public const float CooldownSeconds = 1.0f;

        public struct Entry
        {
            public int PerkId;
            public string Title;
            public string Detail;
            public Color Accent;
            public float CreatedAt;
            public float ExpiresAt;
            public int PulseSerial;
        }

        readonly List<Entry> _entries = new(MaxEntries + 1);
        readonly Dictionary<int, float> _lastTriggeredAt = new();

        public IReadOnlyList<Entry> Entries => _entries;

        /// <summary>通知を 1 件追加・更新する。表示内容が変わった（または新規追加された）ら true。</summary>
        public bool Push(int perkId, string title, string detail, Color accent, float now)
        {
            Prune(now);
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].PerkId != perkId) continue;
                var e = _entries[i];
                e.Title = title ?? "";
                e.Detail = detail ?? "";
                e.Accent = accent;
                e.ExpiresAt = now + DisplaySeconds;
                e.PulseSerial++;
                _entries[i] = e;
                _lastTriggeredAt[perkId] = now;
                return true;
            }

            if (_lastTriggeredAt.TryGetValue(perkId, out float last) && now - last < CooldownSeconds)
                return false;

            _lastTriggeredAt[perkId] = now;
            if (_entries.Count >= MaxEntries)
                _entries.RemoveAt(0);
            _entries.Add(new Entry
            {
                PerkId = perkId,
                Title = title ?? "",
                Detail = detail ?? "",
                Accent = accent,
                CreatedAt = now,
                ExpiresAt = now + DisplaySeconds,
                PulseSerial = 1,
            });
            return true;
        }

        /// <summary>期限切れの行を取り除く。1 件以上消えたら true。</summary>
        public bool Prune(float now)
        {
            bool removed = false;
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                if (now >= _entries[i].ExpiresAt)
                {
                    _entries.RemoveAt(i);
                    removed = true;
                }
            }
            return removed;
        }

        public void Clear()
        {
            _entries.Clear();
            _lastTriggeredAt.Clear();
        }
    }
}

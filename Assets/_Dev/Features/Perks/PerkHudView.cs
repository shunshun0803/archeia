using System.Collections.Generic;
using TinkerTinker.CombatHud;
using TinkerTinker.Menu;
using TinkerTinker.UiKit;
using UnityEngine;
using UnityEngine.UI;

namespace TinkerTinker.Perks
{
    /// <summary>強化の HUD（経験値の線・選べる回数・レベルアップの知らせ・持っている強化の印）。</summary>
    public interface IPerkHudView
    {
        void SetVisible(bool visible);
        /// <summary>レベルと、次のレベルまでの割合 0..1。</summary>
        void SetExperience(int level, float ratio);
        /// <summary>選べる回数（0 なら知らせを隠す）。</summary>
        void SetPending(int count);
        /// <summary>レベルが上がった瞬間（1.5 秒の知らせ）。</summary>
        void PlayLevelUp(int level);
        /// <summary>持っている強化の印。系統ごとにまとめて並べ、共鳴・極みに届いた系統には段階の文字を添える。special は特殊攻撃のカード。</summary>
        void SetOwned(IReadOnlyList<(PerkFamily family, int level, bool special)> owned, BuildState build);
        /// <summary>祝福由来の効果・攻撃が発動した時の左下プロック通知を出す。</summary>
        void ShowPerkProc(int perkId, string title, string detail, Color accent) { }
        /// <summary>現在アクティブな継続バフ・スタック型祝福のバッジ一覧を更新する。</summary>
        void SetActiveBadges(IReadOnlyList<TinkerTinker.Combat.PerkBadgeState> badges) { }
    }

    /// <summary>
    /// 強化の HUD（mock_Perk_hud.html をコードで組む）。シーンには置かず、PlayerControllerScope が実行時に GameObject を作る。
    ///
    /// 【配置】1920x1080 の基準で、左上のゲージ（HP・気力・必殺）のすぐ下に細い経験値の線と「Lv n」、その下に
    /// 「強化 ×n [↑ / B]」、左下に系統別の取得数と共鳴・極み、右の中ほどにレベルアップの知らせ（1.5 秒）。
    /// 【見せ方】経験値の線はいちばん細く（2px）、満ちる直前は脈打って光る。レベルが上がったら一瞬満ちて光る。時間が止まっていても動くよう実時間。
    /// </summary>
    public sealed class PerkHudView : MonoBehaviour, IPerkHudView
    {
        RectTransform _root;
        CanvasGroup _group;
        Text _levelText;
        RectTransform _xpFill;
        Image _xpFillImage;
        float _xpTarget, _xpShown;
        float _flash;          // レベルアップの瞬間の線の光（1→0）

        RectTransform _pendingRoot;
        GlyphLine _pendingGlyph;

        CanvasGroup _levelUpGroup;
        Text _levelUpNumber;
        float _levelUpTimer = -1f;
        const float LevelUpSeconds = 1.5f;

        RectTransform _perksRoot;
        readonly List<(PerkFamily Family, RectTransform Root, Text Count, Text Tier)> _familyRows = new();

        // 左下プロック通知（最大 3 行）＆アクティブ・バッジ（最大 5 個）
        readonly PerkProcFeed _procFeed = new();
        RectTransform _procRoot;
        readonly List<(RectTransform Root, CanvasGroup Group, Image Bar, Text Title, Text Detail)> _procRows = new();
        RectTransform _badgeRoot;
        readonly List<(RectTransform Root, Image Bg, Image Bar, Text Label)> _badgeItems = new();
        const int MaxBadges = 5;

        void Awake()
        {
            // 戦闘 HUD（CombatHUD）と同じ 1920x1080 基準の別 Canvas。ゲージより手前・メニューより奥。
            var canvas = MenuUi.MakeCanvas(transform, "PerkHudCanvas", 12);
            _group = canvas.gameObject.AddComponent<CanvasGroup>();
            canvas.GetComponent<GraphicRaycaster>().enabled = false; // HUD は押せない（後ろの UI を邪魔しない）
            _root = UiTheme.NewRect(canvas.transform, "Root");
            _root.anchorMin = Vector2.zero; _root.anchorMax = Vector2.one; _root.offsetMin = _root.offsetMax = Vector2.zero;

            BuildExperience();
            // 方向 A：戦闘 HUD から Lv・経験値の行は外す（祝福の選択画面と一時停止に残る）。値の更新は従来どおり受けて、表示だけ消す。
            _levelText.gameObject.SetActive(false);
            _root.Find("XpTrack").gameObject.SetActive(false);
            BuildPending();
            BuildLevelUp();
            BuildPerks();
            BuildActiveBadges();
            BuildProcFeed();
        }

        void BuildExperience()
        {
            // 経験値：細い線（2px）と Lv。HP・気力・必殺ゲージの下（左 64px）、モックの「いちばん細い線」。
            _levelText = UiTheme.NewText(_root, "Lv", 18, UiTheme.Warm, TextAnchor.MiddleLeft, UiTheme.Number);
            UiTheme.PlaceTopLeft(_levelText.rectTransform, 64f, 216f, 70f, 24f);
            _levelText.text = "Lv 1";
            var track = UiTheme.NewImage(_root, "XpTrack", null, UiTheme.Track);
            UiTheme.PlaceTopLeft(track.rectTransform, 64f + 62f, 227f, 258f, 2f);
            _xpFillImage = UiTheme.NewImage(track.transform, "XpFill", null, UiTheme.Warm);
            _xpFill = _xpFillImage.rectTransform;
            _xpFill.anchorMin = Vector2.zero; _xpFill.anchorMax = new Vector2(0f, 1f);
            _xpFill.offsetMin = _xpFill.offsetMax = Vector2.zero;
            // 目盛り（ほかのゲージと同じ細い切れ目）。
            var ticks = UiTheme.NewImage(track.transform, "Ticks", UiSprites.Tick(), Color.white);
            ticks.type = Image.Type.Tiled;
            ticks.rectTransform.anchorMin = Vector2.zero; ticks.rectTransform.anchorMax = Vector2.one;
            ticks.rectTransform.offsetMin = ticks.rectTransform.offsetMax = Vector2.zero;
        }

        void BuildPending()
        {
            // ゲージ群から少し離し、残数と操作だけを一行に収める。
            // 方向 A：「祝福 ×n [↑ / B]」を板つきの案内 1 行に（デバイスに追従）。下敷きや菱形の飾りは使わない。
            _pendingRoot = UiTheme.NewRect(_root, "Pending");
            UiTheme.PlaceTopLeft(_pendingRoot, 48f, 188f, 1f, 1f);
            _pendingGlyph = GlyphLine.Create(_pendingRoot, "Glyph", 22, TinkerTinker.UiKit.UiStyle.Bone);
            var grt = (RectTransform)_pendingGlyph.transform;
            grt.anchorMin = grt.anchorMax = new Vector2(0f, 1f);
            grt.pivot = new Vector2(0f, 0.5f);
            grt.anchoredPosition = new Vector2(0f, 0f);
            _pendingRoot.gameObject.SetActive(false);
        }

        void BuildLevelUp()
        {
            // 右の中ほど：「Level Up」「Lv n」金の線。上がった瞬間だけ 1.5 秒。
            var root = UiTheme.NewRect(_root, "LevelUp");
            UiTheme.PlaceTopLeft(root, 1920f - 70f - 320f, 508f, 320f, 130f);
            _levelUpGroup = root.gameObject.AddComponent<CanvasGroup>();
            var label = UiTheme.NewText(root, "Label", 17, UiTheme.Cyan, TextAnchor.UpperRight);
            UiTheme.PlaceTopLeft(label.rectTransform, 0f, 0f, 320f, 24f);
            label.text = "レベルアップ";
            _levelUpNumber = UiTheme.NewText(root, "Number", 36, UiTheme.Warm, TextAnchor.UpperRight, UiTheme.Number);
            UiTheme.PlaceTopLeft(_levelUpNumber.rectTransform, 0f, 26f, 320f, 64f);
            // F1：英語の副題（Cinzel・字間広め）。知らせ（GameFlowView）と同じ作法で、レベルアップにも付ける。
            var sub = UiTheme.NewText(root, "Subtitle", 15, new Color(0.663f, 0.737f, 0.776f), TextAnchor.UpperRight, UiTheme.Display);
            UiTheme.PlaceTopLeft(sub.rectTransform, 0f, 90f, 320f, 22f);
            sub.text = TinkerTinker.GameFlow.NoticeSubtitles.Track(TinkerTinker.GameFlow.NoticeSubtitles.For("レベルアップ", ""));
            var line = UiTheme.NewImage(root, "Line", UiSprites.Fade(), UiTheme.Silver);
            UiTheme.PlaceTopLeft(line.rectTransform, 320f, 118f, 200f, 1f);
            line.rectTransform.localScale = new Vector3(-1f, 1f, 1f); // 右端から左へ薄れる
            _levelUpGroup.alpha = 0f;
        }

        void BuildPerks()
        {
            // 欠片・強化石・回復薬の上に固定。系統が増えたら上方向へ最大 3 行まで広げる。
            _perksRoot = UiTheme.NewRect(_root, "Perks");
            _perksRoot.anchorMin = _perksRoot.anchorMax = _perksRoot.pivot = Vector2.zero;
            _perksRoot.anchoredPosition = new Vector2(48f, 150f);
            var shade = UiTheme.NewImage(_perksRoot, "Shade", null, new Color(.025f, .045f, .065f, .76f));
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
            var label = UiTheme.NewText(_perksRoot, "Label", 16, UiTheme.Ink, TextAnchor.MiddleLeft);
            UiTheme.PlaceTopLeft(label.rectTransform, 16f, 5f, 100f, 22f);
            label.text = "祝福";

            // 各系統の行を一度だけ作り、取得時は位置と文字だけを更新する。
            foreach (var family in PerkFamilies.All)
            {
                var cell = UiTheme.NewRect(_perksRoot, family.ToString());
                Color color = PerkFamilies.Color(family);
                var icon = UiTheme.NewImage(cell, "Icon", UiSprites.Diamond(false), color);
                UiTheme.PlaceTopLeft(icon.rectTransform, 0f, 6f, 16f, 16f);
                var name = UiTheme.NewText(cell, "Name", 17, UiTheme.Ink, TextAnchor.MiddleLeft);
                UiTheme.PlaceTopLeft(name.rectTransform, 23f, 0f, 54f, 28f);
                name.text = PerkFamilies.Japanese(family);
                var count = UiTheme.NewText(cell, "Count", 20, UiTheme.Warm, TextAnchor.MiddleRight, UiTheme.Number);
                UiTheme.PlaceTopLeft(count.rectTransform, 78f, 0f, 29f, 28f);
                var tier = UiTheme.NewText(cell, "Tier", 15, color, TextAnchor.MiddleLeft);
                UiTheme.PlaceTopLeft(tier.rectTransform, 110f, 0f, 48f, 28f); // 12-09「極み」→「大共鳴」で 3 文字になり、幅 38 だと折り返した（15px×3≒45）
                _familyRows.Add((family, cell, count, tier));
            }

            _perksRoot.gameObject.SetActive(false);
        }

        void BuildActiveBadges()
        {
            _badgeRoot = UiTheme.NewRect(_root, "ActiveBadges");
            _badgeRoot.anchorMin = _badgeRoot.anchorMax = _badgeRoot.pivot = Vector2.zero;
            _badgeRoot.anchoredPosition = new Vector2(48f, 276f);
            _badgeRoot.sizeDelta = new Vector2(560f, 28f);

            for (int i = 0; i < MaxBadges; i++)
            {
                var item = UiTheme.NewRect(_badgeRoot, "Badge_" + i);
                item.anchorMin = item.anchorMax = item.pivot = Vector2.zero;
                item.sizeDelta = new Vector2(128f, 26f);
                var bg = UiTheme.NewImage(item, "Bg", null, new Color(0.03f, 0.05f, 0.08f, 0.84f));
                bg.rectTransform.anchorMin = Vector2.zero; bg.rectTransform.anchorMax = Vector2.one;
                bg.rectTransform.offsetMin = bg.rectTransform.offsetMax = Vector2.zero;
                var bar = UiTheme.NewImage(item, "Bar", null, UiTheme.Warm);
                UiTheme.PlaceTopLeft(bar.rectTransform, 0f, 0f, 4f, 26f);
                var label = UiTheme.NewText(item, "Label", 15, UiTheme.Warm, TextAnchor.MiddleLeft);
                UiTheme.PlaceTopLeft(label.rectTransform, 10f, 0f, 114f, 26f);
                item.gameObject.SetActive(false);
                _badgeItems.Add((item, bg, bar, label));
            }
        }

        void BuildProcFeed()
        {
            _procRoot = UiTheme.NewRect(_root, "PerkProcFeed");
            _procRoot.anchorMin = _procRoot.anchorMax = _procRoot.pivot = Vector2.zero;
            _procRoot.anchoredPosition = new Vector2(48f, 312f);
            _procRoot.sizeDelta = new Vector2(360f, 114f);

            for (int i = 0; i < PerkProcFeed.MaxEntries; i++)
            {
                var row = UiTheme.NewRect(_procRoot, "Proc_" + i);
                row.anchorMin = row.anchorMax = row.pivot = Vector2.zero;
                row.anchoredPosition = new Vector2(0f, i * 36f);
                row.sizeDelta = new Vector2(360f, 32f);
                var cg = row.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = 0f;
                var bg = UiTheme.NewImage(row, "Bg", null, new Color(0.025f, 0.045f, 0.07f, 0.78f));
                bg.rectTransform.anchorMin = Vector2.zero; bg.rectTransform.anchorMax = Vector2.one;
                bg.rectTransform.offsetMin = bg.rectTransform.offsetMax = Vector2.zero;
                var bar = UiTheme.NewImage(row, "Bar", null, UiTheme.Warm);
                UiTheme.PlaceTopLeft(bar.rectTransform, 0f, 0f, 4f, 32f);
                var title = UiTheme.NewText(row, "Title", 16, UiTheme.Warm, TextAnchor.MiddleLeft);
                UiTheme.PlaceTopLeft(title.rectTransform, 12f, 0f, 136f, 32f);
                var detail = UiTheme.NewText(row, "Detail", 15, UiTheme.Ink, TextAnchor.MiddleLeft);
                UiTheme.PlaceTopLeft(detail.rectTransform, 150f, 0f, 204f, 32f);
                row.gameObject.SetActive(false);
                _procRows.Add((row, cg, bar, title, detail));
            }
        }

        // ---------------------------------------------------------------- IPerkHudView

        public void SetVisible(bool visible) => _group.alpha = visible ? 1f : 0f;

        public void SetExperience(int level, float ratio)
        {
            _levelText.text = "Lv " + level;
            _xpTarget = Mathf.Clamp01(ratio);
            if (_xpTarget < _xpShown - 0.5f) _xpShown = 0f; // レベルが上がって線が空に戻る時は、戻るところを見せずに 0 から
        }

        public void SetPending(int count)
        {
            // 祝福はすべて自動で開く仕様へ統一したため、「[↑ / B]」の手動案内は出さない。
            if (_pendingRoot != null) _pendingRoot.gameObject.SetActive(false);
        }

        public void PlayLevelUp(int level)
        {
            _levelUpNumber.text = "Lv " + level;
            _levelUpTimer = 0f;
            _flash = 1f;
        }

        public void SetOwned(IReadOnlyList<(PerkFamily family, int level, bool special)> owned, BuildState build)
        {
            int visible = 0;
            foreach (var row in _familyRows)
            {
                // カードのレベルとは別に、取得した種類の数を表示する。
                int count = 0;
                foreach (var item in owned)
                    if (item.family == row.Family) count++;

                row.Root.gameObject.SetActive(count > 0);
                if (count == 0) continue;

                row.Count.text = count.ToString();
                var tier = build != null && PerkFamilies.IsBuild(row.Family) ? build.TierOf(row.Family) : ResonanceTier.None;
                row.Tier.text = BlessingGroups.TierWord(tier); // 「大共鳴」「共鳴」（言葉は BlessingList の 1 か所で決める）
                UiTheme.PlaceTopLeft(row.Root, 16f + (visible % 2) * 170f, 27f + (visible / 2) * 28f, 155f, 28f);
                visible++;
            }

            int rows = (visible + 1) / 2;
            float perksHeight = 34f + rows * 28f;
            _perksRoot.sizeDelta = new Vector2(visible == 1 ? 186f : 356f, perksHeight);
            _perksRoot.gameObject.SetActive(visible > 0);

            // 所持祝福パネルの高さに合わせてアクティブ・バッジとプロック通知の Y 位置を自動調整し、絶対に重ならないようにする。
            float topY = visible > 0 ? 150f + perksHeight + 8f : 150f;
            if (_badgeRoot != null) _badgeRoot.anchoredPosition = new Vector2(48f, topY);
            if (_procRoot != null) _procRoot.anchoredPosition = new Vector2(48f, topY + 34f);
        }

        public void ShowPerkProc(int perkId, string title, string detail, Color accent)
        {
            if (_procFeed.Push(perkId, title, detail, accent, Time.unscaledTime))
                RefreshProcRows(Time.unscaledTime);
        }

        public void SetActiveBadges(IReadOnlyList<TinkerTinker.Combat.PerkBadgeState> badges)
        {
            int count = badges != null ? Mathf.Min(badges.Count, _badgeItems.Count) : 0;
            float x = 0f;
            for (int i = 0; i < _badgeItems.Count; i++)
            {
                var b = _badgeItems[i];
                bool active = i < count;
                b.Root.gameObject.SetActive(active);
                if (!active) continue;
                var state = badges[i];
                float w = Mathf.Clamp(24f + state.Label.Length * 15f, 84f, 158f);
                b.Root.anchoredPosition = new Vector2(x, 0f);
                b.Root.sizeDelta = new Vector2(w, 26f);
                b.Bar.color = state.Accent;
                b.Label.color = Color.Lerp(Color.white, state.Accent, 0.35f);
                b.Label.text = state.Label;
                b.Label.rectTransform.sizeDelta = new Vector2(w - 14f, 26f);
                x += w + 8f;
            }
        }

        void RefreshProcRows(float now)
        {
            var entries = _procFeed.Entries;
            for (int i = 0; i < _procRows.Count; i++)
            {
                var row = _procRows[i];
                if (i >= entries.Count)
                {
                    row.Root.gameObject.SetActive(false);
                    row.Group.alpha = 0f;
                    continue;
                }
                // 新しいものを一番下（0）、古いものを上へ積む。
                var e = entries[entries.Count - 1 - i];
                row.Root.gameObject.SetActive(true);
                row.Bar.color = e.Accent;
                row.Title.color = Color.Lerp(Color.white, e.Accent, 0.55f);
                row.Title.text = e.Title;
                row.Detail.text = e.Detail;
                float rem = e.ExpiresAt - now;
                float age = now - e.CreatedAt;
                float a = age < 0.10f ? age / 0.10f : rem < 0.35f ? Mathf.Clamp01(rem / 0.35f) : 1f;
                row.Group.alpha = a;
            }
        }

        // ---------------------------------------------------------------- 毎フレーム（実時間）

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            // 経験値の線：目標へなめらかに（上がる時は速く）。
            _xpShown = Mathf.MoveTowards(_xpShown, _xpTarget, dt * 1.2f);
            _flash = Mathf.Max(0f, _flash - dt * 1.6f);
            _xpFill.anchorMax = new Vector2(_xpShown, 1f);
            // 満ちる直前（88% 以上）は脈打って、上がった瞬間は白く光る。
            float near = Mathf.InverseLerp(0.85f, 1f, _xpShown);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
            Color baseColor = Color.Lerp(UiTheme.Warm, new Color(1f, 0.95f, 0.75f), near * pulse);
            _xpFillImage.color = Color.Lerp(baseColor, Color.white, _flash);

            // レベルアップの知らせ：すっと出て、少し留まり、消える（1.5 秒）。
            if (_levelUpTimer >= 0f)
            {
                _levelUpTimer += dt;
                float t = _levelUpTimer;
                float a = t < 0.15f ? t / 0.15f : t < LevelUpSeconds - 0.4f ? 1f : Mathf.Clamp01((LevelUpSeconds - t) / 0.4f);
                _levelUpGroup.alpha = a;
                if (t >= LevelUpSeconds) { _levelUpTimer = -1f; _levelUpGroup.alpha = 0f; }
            }

            if (_procFeed.Entries.Count > 0)
            {
                float now = Time.unscaledTime;
                _procFeed.Prune(now);
                RefreshProcRows(now);
            }
        }
    }
}

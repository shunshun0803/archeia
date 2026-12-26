using System.Collections.Generic;
using UnityEngine;
using TinkerTinker.CombatHud;
using TinkerTinker.UiKit;
using UnityEngine.UI;

namespace TinkerTinker.Story
{
    /// <summary>物語の表示の抽象（Presenter はこれ越しに出す）。</summary>
    public interface IStoryView
    {
        /// <summary>黒い画面に章の題と文を 1 行ずつ出す（始まりのあらすじ・結末）。</summary>
        void PlayNarration(string label, string title, IReadOnlyList<string> lines, string hint);

        /// <summary>語りを最後まで出しきって閉じたか（出していない時も true）。</summary>
        bool NarrationDone { get; }

        /// <summary>語りを最後の行まで飛ばす。全部出ている時は閉じる。</summary>
        void AdvanceNarration();

        /// <summary>語りの何行目まで出ているか（行が出るたびに効果音を鳴らすため）。</summary>
        int NarrationShownLines { get; }

        /// <summary>語りを出し始めてからの秒数（実時間。押しっぱなしの誤操作を防ぐ）。</summary>
        float NarrationElapsed { get; }

        /// <summary>暗転の上にスタッフロールを表示し、実時間で進める。</summary>
        void ShowStaffRoll();
        bool RenderStaffRoll(float elapsed);
        void HideStaffRoll();

        /// <summary>地名を画面の上寄りに出す（フロムゲーの地名表示）。</summary>
        void ShowAreaName(string name, string subtitle);

        /// <summary>目覚めの演出のカメラ：target（プレイヤー）の周りをゆっくり回りながら、低い所から立ち上がる姿を映す。</summary>
        void PlayIntroCamera(Transform target);

        /// <summary>演出のカメラを止める（いつものカメラへなめらかに戻る）。</summary>
        void StopIntroCamera();

        /// <summary>字幕（話し手の名前＋台詞）を画面の下寄りに出す。text が空なら消す。</summary>
        void ShowSubtitle(string speaker, string text);
        void PositionMusouSubtitle() { }
    }

    /// <summary>
    /// 物語の表示（シーンの `Story` に付ける）。GameFlowView と同じく Awake で自前の Canvas を組む（配線漏れが無い）。
    ///
    /// 【語り】黒い板の上に「第一章」→ 章の題 → 文が 1 行ずつ現れる（実時間＝始まりは時間を止めて見せるため）。
    ///  全部出たら案内（「続ける」）を出し、ボタンで閉じる。途中で押すと残りを一度に出す。
    /// 【地名】画面の上寄りに、一言（小さく）→ 左右へ伸びる線 → 大きな地名。3 秒で消える。
    ///  ボスの名乗り（下寄り）と重ならないよう上に置く。
    /// </summary>
    public sealed class StoryView : MonoBehaviour, IStoryView
    {
        [SerializeField] int _sortingOrder = 70; // 暗転・結果画面（50）より上
        [Tooltip("1 行が現れる間隔(秒)")]
        [SerializeField] float _lineInterval = 1.6f;

        RectTransform _canvasRoot;
        StaffRollView _staffRoll;
        GameObject _narrationRoot;
        CanvasGroup _narrationGroup;
        Text _label, _title, _body;
        GlyphLine _hint;
        CanvasGroup _hintGroup;
        readonly List<string> _lines = new();
        float _narrationTime;  // 出し始めてからの秒数
        int _shownLines;
        bool _closing;
        float _closeTimer;
        bool _active;

        RectTransform _areaRoot;
        Text _areaName, _areaSubtitle;
        Image _areaLine;
        float _areaTimer;
        const float AreaSeconds = 3.2f;

        public bool NarrationDone => !_active;
        public int NarrationShownLines => _shownLines;
        public float NarrationElapsed => _narrationTime;

        void Awake() => Build();

        void Build()
        {
            var canvasGo = new GameObject("StoryCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = _sortingOrder;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var root = _canvasRoot = (RectTransform)canvasGo.transform;

            // 語り：全面の黒い板＋文字。
            _narrationRoot = new GameObject("Narration", typeof(RectTransform));
            _narrationRoot.transform.SetParent(root, false);
            var nrt = (RectTransform)_narrationRoot.transform;
            nrt.anchorMin = Vector2.zero;
            nrt.anchorMax = Vector2.one;
            nrt.offsetMin = nrt.offsetMax = Vector2.zero;
            var bg = _narrationRoot.AddComponent<Image>();
            bg.color = Color.black;
            bg.raycastTarget = false;
            _narrationGroup = _narrationRoot.AddComponent<CanvasGroup>();
            _label = MakeText(nrt, "Label", new Vector2(0f, 300f), new Vector2(1200f, 50f), 34, TextAnchor.MiddleCenter);
            _label.color = UiTheme.Cyan;
            _title = MakeText(nrt, "Title", new Vector2(0f, 220f), new Vector2(1600f, 110f), 84, TextAnchor.MiddleCenter);
            _title.color = UiTheme.Ink; _title.font = UiTheme.SerifBold;
            _body = MakeText(nrt, "Body", new Vector2(0f, -150f), new Vector2(1640f, 560f), 34, TextAnchor.UpperCenter); // 長めのあらすじでも見切れないよう幅・高さを拡張
            _body.lineSpacing = 1.5f;
            _body.supportRichText = true;
            _hint = GlyphLine.Create(nrt, "Hint", 28, UiStyle.Bone);
            ((RectTransform)_hint.transform).anchorMin = ((RectTransform)_hint.transform).anchorMax = new Vector2(0.5f, 0.5f);
            ((RectTransform)_hint.transform).anchoredPosition = new Vector2(0f, -400f);
            _hintGroup = _hint.gameObject.AddComponent<CanvasGroup>();
            _narrationRoot.SetActive(false);

            // 地名：上寄り（高さ 72%）に一言 → 線 → 地名。
            var areaGo = new GameObject("AreaName", typeof(RectTransform));
            areaGo.transform.SetParent(root, false);
            _areaRoot = (RectTransform)areaGo.transform;
            _areaRoot.anchorMin = _areaRoot.anchorMax = new Vector2(0.5f, 0.72f);
            _areaRoot.sizeDelta = new Vector2(1400f, 200f);
            _areaSubtitle = MakeText(_areaRoot, "Subtitle", new Vector2(0f, 56f), new Vector2(1200f, 44f), 28, TextAnchor.MiddleCenter);
            var lineGo = new GameObject("Line", typeof(RectTransform));
            lineGo.transform.SetParent(_areaRoot, false);
            var lrt = (RectTransform)lineGo.transform;
            lrt.anchoredPosition = new Vector2(0f, 26f);
            lrt.sizeDelta = new Vector2(700f, 8f);
            _areaLine = lineGo.AddComponent<Image>();
            _areaLine.sprite = UiSprites.CircuitLine(0.5f); // 細いシアンの回路線（まっすぐ）
            _areaLine.raycastTarget = false;
            _areaName = MakeText(_areaRoot, "Name", new Vector2(0f, -28f), new Vector2(1400f, 100f), 72, TextAnchor.MiddleCenter);
            areaGo.SetActive(false);

            // 字幕：画面の下寄り（高さ 20%）。話し手の名前（小さく・水色）＋台詞。うすい黒の帯の上に。
            var subGo = new GameObject("Subtitle", typeof(RectTransform));
            subGo.transform.SetParent(root, false);
            _subtitleRoot = (RectTransform)subGo.transform;
            _subtitleRoot.anchorMin = _subtitleRoot.anchorMax = new Vector2(0.5f, 0.2f);
            _subtitleRoot.sizeDelta = new Vector2(1500f, 120f);
            var band = subGo.AddComponent<Image>();
            band.color = new Color(0f, 0f, 0f, 0.28f);
            band.raycastTarget = false;
            _subtitleGroup = subGo.AddComponent<CanvasGroup>();
            _subtitleSpeaker = MakeText(_subtitleRoot, "Speaker", new Vector2(0f, 30f), new Vector2(1400f, 36f), 26, TextAnchor.MiddleCenter);
            _subtitleSpeaker.color = UiTheme.Cyan;
            _subtitleLine = MakeText(_subtitleRoot, "Line", new Vector2(0f, -14f), new Vector2(1400f, 60f), 36, TextAnchor.MiddleCenter);
            _subtitleGroup.alpha = 0f;
            subGo.SetActive(false);
        }

        static Text MakeText(RectTransform parent, string name, Vector2 pos, Vector2 size, int fontSize, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.AddComponent<Text>();
            // 2026-11-15 試遊2：太い黒の縁影（2px）をやめ、UiTheme の素の文字＋やわらかい影（デザイン D）に統一。
            UiTheme.Style(t, fontSize, UiTheme.Ink);
            t.alignment = align;
            return t;
        }

        public void ShowStaffRoll()
        {
            _staffRoll ??= new StaffRollView(_canvasRoot);
            _staffRoll.Show();
        }

        public bool RenderStaffRoll(float elapsed) => _staffRoll != null && _staffRoll.Render(elapsed);
        public void HideStaffRoll() => _staffRoll?.Hide();

        // ---------------------------------------------------------------- 語り

        public void PlayNarration(string label, string title, IReadOnlyList<string> lines, string hint)
        {
            _lines.Clear();
            if (lines != null) foreach (var l in lines) _lines.Add(l);
            _label.text = label ?? "";
            _title.text = title ?? "";
            _hint.Set(hint ?? "");
            _narrationTime = 0f;
            _shownLines = 0;
            _closing = false;
            _active = true;
            _narrationGroup.alpha = 1f;
            _narrationRoot.SetActive(true);
            Refresh();
        }

        public void AdvanceNarration()
        {
            if (!_active || _closing) return;
            if (_shownLines < _lines.Count)
            {
                // 途中なら残りを一度に出す（すぐ読みたい人向け）。
                _shownLines = _lines.Count;
                _narrationTime = Mathf.Max(_narrationTime, LinesStart + _lines.Count * _lineInterval);
                Refresh();
                return;
            }
            _closing = true;
            _closeTimer = 0.8f;
        }

        // 題が出てから文が始まるまで（秒）。
        const float LinesStart = 1.2f;

        void UpdateNarration(float dt)
        {
            if (!_active) return;
            _narrationTime += dt;
            if (_closing)
            {
                // 0.8 秒で黒い板ごと消える（下のゲーム画面が現れる）。
                _closeTimer -= dt;
                _narrationGroup.alpha = Mathf.Clamp01(_closeTimer / 0.8f);
                if (_closeTimer <= 0f)
                {
                    _active = false;
                    _narrationRoot.SetActive(false);
                }
                return;
            }
            int shouldShow = Mathf.Clamp(Mathf.FloorToInt((_narrationTime - LinesStart) / _lineInterval) + 1, 0, _lines.Count);
            if (shouldShow != _shownLines)
            {
                _shownLines = shouldShow;
                Refresh();
            }
            // 題と章の札は出だしの 0.8 秒で現れる。案内は全部の行が出てから点滅する。
            float head = Mathf.Clamp01(_narrationTime / 0.8f);
            _label.color = new Color(_label.color.r, _label.color.g, _label.color.b, head);
            _title.color = new Color(_title.color.r, _title.color.g, _title.color.b, head);
            bool allShown = _shownLines >= _lines.Count;
            _hintGroup.alpha = allShown ? 0.55f + 0.45f * Mathf.Sin(_narrationTime * 3f) : 0f;
        }

        void Refresh()
        {
            // 最後に出た行だけ少し明るく、それより前は落ち着いた色に（今読む行が分かる）。
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < _shownLines; i++)
            {
                string color = i == _shownLines - 1 ? "#FFFFFF" : "#B8C4CC";
                sb.Append("<color=").Append(color).Append('>').Append(_lines[i]).Append("</color>");
                if (i < _shownLines - 1) sb.Append('\n');
            }
            _body.text = sb.ToString();
        }

        // ---------------------------------------------------------------- 地名

        public void ShowAreaName(string name, string subtitle)
        {
            if (string.IsNullOrEmpty(name)) return;
            _areaName.text = name;
            _areaSubtitle.text = subtitle ?? "";
            _areaTimer = AreaSeconds;
            _areaRoot.gameObject.SetActive(true);
            UpdateArea(0f);
        }

        void UpdateArea(float dt)
        {
            if (_areaTimer <= 0f) return;
            _areaTimer -= dt;
            float t = AreaSeconds - _areaTimer;
            float alpha = Mathf.Clamp01(t / 0.6f) * Mathf.Clamp01(_areaTimer / 0.9f);
            _areaName.color = new Color(UiTheme.Ink.r, UiTheme.Ink.g, UiTheme.Ink.b, alpha);
            _areaSubtitle.color = new Color(UiTheme.Dim.r, UiTheme.Dim.g, UiTheme.Dim.b, alpha * 0.9f);
            _areaLine.color = new Color(UiTheme.Cyan.r, UiTheme.Cyan.g, UiTheme.Cyan.b, alpha * 0.6f);
            _areaLine.rectTransform.localScale = new Vector3(Mathf.Clamp01(t / 0.9f), 1f, 1f);
            if (_areaTimer <= 0f) _areaRoot.gameObject.SetActive(false);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime; // 始まりの語りは時間を止めて見せるので実時間で進める
            UpdateNarration(dt);
            UpdateArea(dt);
            UpdateSubtitle(dt);
        }

        // ---------------------------------------------------------------- 字幕

        RectTransform _subtitleRoot;
        CanvasGroup _subtitleGroup;
        Text _subtitleSpeaker, _subtitleLine;
        bool _subtitleVisible;

        public void PositionMusouSubtitle()
        {
            if (_subtitleRoot == null) return;
            // 下のボスゲージと離し、上半分は目標と知らせに空ける。
            var anchor = new Vector2(0.5f, 0.30f);
            _subtitleRoot.anchorMin = _subtitleRoot.anchorMax = anchor;
        }

        public void ShowSubtitle(string speaker, string text)
        {
            if (_subtitleRoot == null) return;
            _subtitleVisible = !string.IsNullOrEmpty(text);
            if (!_subtitleVisible) return; // 消す時はフェードアウト（UpdateSubtitle）
            _subtitleSpeaker.text = speaker ?? "";
            _subtitleLine.text = text;
            _subtitleRoot.gameObject.SetActive(true);
            _subtitleGroup.alpha = Mathf.Min(_subtitleGroup.alpha, 0.35f); // 行が替わるたびに少し沈めて浮かび直す
        }

        /// <summary>字幕のフェード（出す時 0.35 秒で現れ、消す時 0.5 秒で消える）。</summary>
        void UpdateSubtitle(float dt)
        {
            if (_subtitleRoot == null || !_subtitleRoot.gameObject.activeSelf) return;
            float target = _subtitleVisible ? 1f : 0f;
            float speed = _subtitleVisible ? 1f / 0.35f : 1f / 0.5f;
            _subtitleGroup.alpha = Mathf.MoveTowards(_subtitleGroup.alpha, target, speed * dt);
            if (!_subtitleVisible && _subtitleGroup.alpha <= 0f) _subtitleRoot.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- 目覚めのカメラ

        [Header("目覚めのカメラ")]
        [Tooltip("回り始める向き（プレイヤーの正面から右回りに何度の所から映すか）")]
        [SerializeField] float _introStartAngle = 35f;
        [Tooltip("回る速さ(度/秒)")]
        [SerializeField] float _introOrbitSpeed = 9f;
        [Tooltip("距離(m)：始め → 終わり（立ち上がるにつれて少し引く）")]
        [SerializeField] Vector2 _introDistance = new Vector2(2.4f, 3.6f);
        [Tooltip("カメラの高さ(m)：始め（倒れた姿を低く）→ 終わり")]
        [SerializeField] Vector2 _introHeight = new Vector2(0.45f, 1.7f);
        [Tooltip("見る所の高さ(m)：始め（倒れた顔）→ 終わり（立った胸）")]
        [SerializeField] Vector2 _introLookHeight = new Vector2(0.25f, 1.25f);
        [Tooltip("始めから終わりまでの秒数")]
        [SerializeField] float _introSeconds = 6f;

        Unity.Cinemachine.CinemachineCamera _introCamera;
        Transform _introTarget;
        float _introTime;
        Quaternion _introBase; // 演出を始めた時のプレイヤーの向き（倒れている間に向きが変わっても回る軌道は動かさない）

        /// <summary>
        /// 演出用の CinemachineCamera を必要になった時に作る（シーンに置かずに済む）。手続き的な Body/Aim は付けず、
        /// LateUpdate で位置と向きを直接書く＝ただのカメラとして使う。Priority を高くして、有効な間はこちらが映る
        /// （有効/無効の切り替えは CinemachineBrain がブレンドする。ロックオンのカメラと同じ方式）。
        /// </summary>
        Unity.Cinemachine.CinemachineCamera IntroCamera()
        {
            if (_introCamera != null) return _introCamera;
            var go = new GameObject("IntroCamera");
            go.transform.SetParent(transform, false);
            _introCamera = go.AddComponent<Unity.Cinemachine.CinemachineCamera>();
            _introCamera.Priority = 100;
            var lens = _introCamera.Lens;
            lens.FieldOfView = 38f; // 少し望遠＝映画っぽく、背景がぼけて見える
            _introCamera.Lens = lens;
            _introCamera.enabled = false;
            return _introCamera;
        }

        public void PlayIntroCamera(Transform target)
        {
            if (target == null) return;
            // 目覚め演出で倒れた姿勢のキャラへカメラが寄った時、頭・顔のメッシュがバウンディング外判定で消えないようカリングを無効化する。
            foreach (var smr in target.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr != null) smr.updateWhenOffscreen = true;
            _introTarget = target;
            _introTime = 0f;
            _introBase = Quaternion.Euler(0f, target.eulerAngles.y, 0f);
            var cam = IntroCamera();
            if (Camera.main != null && Camera.main.nearClipPlane > 0.1f) Camera.main.nearClipPlane = 0.08f;
            PlaceIntroCamera();
            // 始まりは暗転中なので、いつものカメラからブレンドせずに切り替える（ブレンドだと最初の数秒、倒れた姿が画面の端に流れた）。
            // CinemachineBrain の既定のブレンドを 1 フレームだけ「切り替え」にして、次の LateUpdate で元に戻す（戻る時はなめらかにブレンド）。
            var brain = Camera.main != null ? Camera.main.GetComponent<Unity.Cinemachine.CinemachineBrain>() : null;
            if (brain != null)
            {
                _savedBlend = brain.DefaultBlend;
                _brain = brain;
                brain.DefaultBlend = new Unity.Cinemachine.CinemachineBlendDefinition(Unity.Cinemachine.CinemachineBlendDefinition.Styles.Cut, 0f);
                _restoreBlendFrames = 2;
            }
            cam.enabled = true;
        }

        Unity.Cinemachine.CinemachineBrain _brain;
        Unity.Cinemachine.CinemachineBlendDefinition _savedBlend;
        int _restoreBlendFrames;

        public void StopIntroCamera()
        {
            _introTarget = null;
            if (_introCamera != null) _introCamera.enabled = false;
        }

        void LateUpdate()
        {
            if (_restoreBlendFrames > 0 && --_restoreBlendFrames == 0 && _brain != null) _brain.DefaultBlend = _savedBlend;
            if (_introTarget == null) return;
            _introTime += Time.unscaledDeltaTime;
            PlaceIntroCamera();
        }

        /// <summary>プレイヤーの周りの円の上に置く：時間とともに回り、引き、上がる。見る所も顔から胸へ上がる。</summary>
        void PlaceIntroCamera()
        {
            if (_introCamera == null || _introTarget == null) return;
            float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_introTime / Mathf.Max(0.1f, _introSeconds)));
            float angle = _introStartAngle + _introOrbitSpeed * _introTime;
            Vector3 dir = _introBase * Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            Vector3 center = _introTarget.position;
            Vector3 pos = center + dir * Mathf.Lerp(_introDistance.x, _introDistance.y, s) + Vector3.up * Mathf.Lerp(_introHeight.x, _introHeight.y, s);
            Vector3 look = center + Vector3.up * Mathf.Lerp(_introLookHeight.x, _introLookHeight.y, s);
            _introCamera.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));
        }
    }
}

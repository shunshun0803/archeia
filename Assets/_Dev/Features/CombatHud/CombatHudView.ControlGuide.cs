using TinkerTinker.UiKit;
using UnityEngine;
using UnityEngine.UI;

namespace TinkerTinker.CombatHud
{
    /// <summary>
    /// 戦闘 HUD 右下のコンパクトな操作ボタンガイド（CombatHudView の partial）。
    ///
    /// 【デバイス自動切替】
    ///  ・各行を <see cref="GlyphLine"/> で組み、<see cref="InputDeviceTracker"/> に追従させる。
    ///  ・最後に押したボタンがコントローラーならパッド表記のみ、キーマウならキーマウ表記のみを即座に表示する。
    ///  ・覚醒ゲージが満タンの間は「覚醒」の行を金色で強調する。
    /// </summary>
    public sealed partial class CombatHudView
    {
        RectTransform _controlGuideRoot;
        GlyphLine _awakenGuideLine;
        bool _lastGuideAwakenFull;

        static readonly string[] LeftGuideEntries =
        {
            "[□ / 左クリック] 攻撃",
            "[△ / E] 特殊（長押し強化）",
            "[L2+□△○ / Q R F] スキル",
            "[R1 / V] 覚醒",
        };

        static readonly string[] RightGuideEntries =
        {
            "[○ / Space] 回避",
            "[L1 / 右クリック] パリィ・ガード",
            "[✕ / C] 跳躍",
            "[R3 / Tab] ロックオン",
        };

        void BuildControlGuide()
        {
            if (_controlGuideRoot != null) return;
            var rootGo = new GameObject("ControlGuide", typeof(RectTransform));
            rootGo.transform.SetParent(transform, false);
            _controlGuideRoot = (RectTransform)rootGo.transform;
            _controlGuideRoot.anchorMin = new Vector2(1f, 0f);
            _controlGuideRoot.anchorMax = new Vector2(1f, 0f);
            _controlGuideRoot.pivot = new Vector2(1f, 0f);
            _controlGuideRoot.anchoredPosition = new Vector2(-28f, 22f);
            _controlGuideRoot.sizeDelta = new Vector2(468f, 126f);

            var bg = rootGo.AddComponent<Image>();
            bg.color = new Color(0.025f, 0.04f, 0.065f, 0.68f);
            bg.raycastTarget = false;

            // 上端の細い装飾線
            var lineGo = new GameObject("TopRule", typeof(RectTransform));
            lineGo.transform.SetParent(_controlGuideRoot, false);
            var lrt = (RectTransform)lineGo.transform;
            lrt.anchorMin = new Vector2(0f, 1f);
            lrt.anchorMax = new Vector2(1f, 1f);
            lrt.pivot = new Vector2(0.5f, 1f);
            lrt.anchoredPosition = Vector2.zero;
            lrt.sizeDelta = new Vector2(0f, 1.5f);
            var lineImg = lineGo.AddComponent<Image>();
            lineImg.color = new Color(0.76f, 0.72f, 0.62f, 0.35f);
            lineImg.raycastTarget = false;

            Color ink = new Color(0.92f, 0.90f, 0.85f, 0.92f);
            for (int i = 0; i < LeftGuideEntries.Length; i++)
            {
                var gl = AddGuideRow(_controlGuideRoot, "GuideL_" + i, 14f, -18f - i * 28f, LeftGuideEntries[i], ink);
                if (i == LeftGuideEntries.Length - 1) _awakenGuideLine = gl;
            }
            for (int i = 0; i < RightGuideEntries.Length; i++)
            {
                AddGuideRow(_controlGuideRoot, "GuideR_" + i, 246f, -18f - i * 28f, RightGuideEntries[i], ink);
            }
        }

        static GlyphLine AddGuideRow(Transform parent, string name, float x, float yFromTop, string raw, Color textColor)
        {
            var gl = GlyphLine.Create(parent, name, 15, textColor);
            var rt = (RectTransform)gl.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(x, yFromTop);
            gl.Set(raw);
            return gl;
        }

        void TickControlGuide()
        {
            if (_awakenGuideLine == null) return;
            if (_musouFull == _lastGuideAwakenFull) return;
            _lastGuideAwakenFull = _musouFull;
            _awakenGuideLine.Set(_musouFull ? "[R1 / V] 覚醒（発動可！）" : "[R1 / V] 覚醒");
        }
    }
}

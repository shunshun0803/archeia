using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TinkerTinker.CombatHud.EditorTools
{
    /// <summary>
    /// UI 文字のはみ出し点検（Play 中に使う）。メニュー Tinker/UI/Audit Text Overflow。
    ///
    /// 【なぜ作ったか】UiFontSet の読み込み不具合が直り、UI が本当に Noto Serif JP / Rajdhani で描かれるようになった。
    /// 字幅・行の高さが変わったので、全 UI の Legacy Text について次を機械的に調べる。
    ///  ・RECT  : 文字の実寸（TextGenerator の頂点範囲）が自分の RectTransform からはみ出している量
    ///  ・SCREEN: 文字がルート Canvas（＝画面。基準解像度 1920x1080 で 16:9 なら 1280x720 でも同じ割合）の外へ出ている量
    ///  ・CLIP  : 親の Mask / RectMask2D に切られる量
    ///  ・TRUNC : Truncate / Wrap で表示しきれず切り捨てられる文字
    ///  ・FONT  : フォントに無い文字（日本語に Rajdhani を使った等）
    /// 結果は Console と Captures/text_audit.md（追記）へ。DontDestroyOnLoad も含め全シーンの Canvas を見る。
    /// </summary>
    public static class TextOverflowAudit
    {
        const float Tol = 1.5f; // これ未満のはみ出しは丸め誤差として無視（canvas 単位）

        public sealed class Finding
        {
            public string Kind, Path, Text, Detail;
            public float Amount;
        }

        static string OutPath => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Captures", "text_audit.md"));

        [MenuItem("Tinker/UI/Audit Text Overflow")]
        public static void Menu()
        {
            if (!Application.isPlaying) { Debug.LogWarning("[TextAudit] Play 中に実行してください（UI の多くは起動時にコードで作られる）"); return; }
            Run("Manual " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        }

        public static void ResetReport()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(OutPath));
            File.WriteAllText(OutPath, "# Text overflow audit\n\n");
        }

        /// <summary>全 Canvas の全アクティブ Text を点検して結果を返す。</summary>
        public static List<Finding> Run(string state, bool ignoreAlpha = false)
        {
            var list = new List<Finding>();
            int count = 0;
            var all = Resources.FindObjectsOfTypeAll<Text>();
            foreach (var t in all)
            {
                if (t == null || !t.gameObject.scene.IsValid() || !t.isActiveAndEnabled) continue;
                if (string.IsNullOrEmpty(t.text)) continue;
                var canvas = t.canvas;
                if (canvas == null || !canvas.enabled) continue;
                if (!ignoreAlpha && EffectiveAlpha(t) < 0.02f) continue;
                count++;
                Check(t, list);
            }

            var sb = new StringBuilder();
            foreach (var cv in Resources.FindObjectsOfTypeAll<Canvas>())
            {
                if (!cv.gameObject.scene.IsValid() || !cv.isRootCanvas || !cv.isActiveAndEnabled) continue;
                var sc = cv.GetComponent<CanvasScaler>();
                if (sc == null || sc.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize)
                    sb.AppendLine("> note: canvas " + cv.name + " is not ScaleWithScreenSize (resolution dependent)");
            }
            sb.AppendLine("## " + state + "  (screen " + Screen.width + "x" + Screen.height + ", texts " + count + ", findings " + list.Count + ")");
            if (list.Count == 0) sb.AppendLine("clean\n");
            else
            {
                sb.AppendLine("| kind | amount | path | text | detail |");
                sb.AppendLine("|---|---|---|---|---|");
                foreach (var f in list)
                    sb.AppendLine("| " + f.Kind + " | " + f.Amount.ToString("0.#") + " | " + f.Path + " | " + Esc(f.Text) + " | " + f.Detail + " |");
                sb.AppendLine();
            }
            Directory.CreateDirectory(Path.GetDirectoryName(OutPath));
            File.AppendAllText(OutPath, sb.ToString());
            Debug.Log("[TextAudit] " + state + ": texts " + count + ", findings " + list.Count + (list.Count > 0 ? "\n" + sb : ""));
            return list;
        }

        static string Esc(string s)
        {
            s = s.Replace("\n", "\\n").Replace("|", "/");
            return s.Length > 60 ? s.Substring(0, 60) + "..." : s;
        }

        static float EffectiveAlpha(Text t)
        {
            float a = t.color.a;
            for (var tr = t.transform; tr != null; tr = tr.parent)
            {
                var g = tr.GetComponent<CanvasGroup>();
                if (g != null) { a *= g.alpha; if (g.ignoreParentGroups) break; }
            }
            return a;
        }

        static string PathOf(Transform t)
        {
            var sb = new StringBuilder(t.name);
            for (var p = t.parent; p != null; p = p.parent) sb.Insert(0, p.name + "/");
            return sb.ToString();
        }

        static readonly Regex Tags = new Regex("<[^>]+>");

        static void Check(Text t, List<Finding> list)
        {
            var rt = t.rectTransform;
            var size = rt.rect.size;
            var settings = t.GetGenerationSettings(size);
            float ppu = t.pixelsPerUnit;
            var gen = new TextGenerator();
            gen.Populate(t.text, settings);
            string path = PathOf(t.transform);

            // 実寸（頂点範囲、ローカル座標）
            var verts = gen.verts;
            int vc = gen.vertexCount;
            if (vc > 0)
            {
                Vector2 mn = new Vector2(float.MaxValue, float.MaxValue), mx = new Vector2(float.MinValue, float.MinValue);
                for (int i = 0; i < vc; i++)
                {
                    var p = (Vector2)verts[i].position / ppu;
                    mn = Vector2.Min(mn, p); mx = Vector2.Max(mx, p);
                }
                var r = rt.rect;
                float dl = r.xMin - mn.x, dr = mx.x - r.xMax, dt = mx.y - r.yMax, db = r.yMin - mn.y;
                float rectOver = Mathf.Max(0f, Mathf.Max(dl, dr, dt, db));
                // 文字の「余白」は行間や字の上下で数 px 出るので、縦は少し大きめの許容にする
                float rectOverH = Mathf.Max(0f, Mathf.Max(dl, dr)) - 2.5f; // 字の左右の余白（アドバンス）ぶんは許容
                float rectOverV = Mathf.Max(0f, Mathf.Max(dt, db));
                if (rectOverH > Tol || rectOverV > 8f)
                    list.Add(new Finding { Kind = "RECT", Amount = Mathf.Max(rectOverH, rectOverV), Path = path, Text = t.text,
                        Detail = "rect " + size.x.ToString("0") + "x" + size.y.ToString("0") + " text " + (mx.x - mn.x).ToString("0") + "x" + (mx.y - mn.y).ToString("0") + " fs" + t.fontSize + " " + (t.font != null ? t.font.name : "null") });

                // 画面（ルート Canvas）からのはみ出し
                var root = t.canvas.rootCanvas;
                var rootRt = (RectTransform)root.transform;
                Vector2 cmn = new Vector2(float.MaxValue, float.MaxValue), cmx = new Vector2(float.MinValue, float.MinValue);
                Vector2[] c4 = { new Vector2(mn.x, mn.y), new Vector2(mx.x, mn.y), new Vector2(mn.x, mx.y), new Vector2(mx.x, mx.y) };
                foreach (var c in c4)
                {
                    var w = rt.TransformPoint(c);
                    var lp = (Vector2)rootRt.InverseTransformPoint(w);
                    cmn = Vector2.Min(cmn, lp); cmx = Vector2.Max(cmx, lp);
                }
                var cr = rootRt.rect;
                float so = Mathf.Max(0f, Mathf.Max(cr.xMin - cmn.x, cmx.x - cr.xMax, cr.yMin - cmn.y, cmx.y - cr.yMax));
                if (so > Tol)
                    list.Add(new Finding { Kind = "SCREEN", Amount = so, Path = path, Text = t.text,
                        Detail = "canvas " + cr.width.ToString("0") + "x" + cr.height.ToString("0") + " text x[" + cmn.x.ToString("0") + "," + cmx.x.ToString("0") + "] y[" + cmn.y.ToString("0") + "," + cmx.y.ToString("0") + "]" });

                // マスクによる切れ
                for (var p = t.transform.parent; p != null; p = p.parent)
                {
                    var m2 = p.GetComponent<RectMask2D>();
                    var m = p.GetComponent<Mask>();
                    if ((m2 != null && m2.enabled) || (m != null && m.enabled))
                    {
                        var mrt = (RectTransform)p;
                        Vector2 a = new Vector2(float.MaxValue, float.MaxValue), b = new Vector2(float.MinValue, float.MinValue);
                        foreach (var c in c4)
                        {
                            var lp = (Vector2)mrt.InverseTransformPoint(rt.TransformPoint(c));
                            a = Vector2.Min(a, lp); b = Vector2.Max(b, lp);
                        }
                        var mr = mrt.rect;
                        float co = Mathf.Max(0f, Mathf.Max(mr.xMin - a.x, b.x - mr.xMax, mr.yMin - a.y, b.y - mr.yMax));
                        if (co > Tol) list.Add(new Finding { Kind = "CLIP", Amount = co, Path = path, Text = t.text, Detail = "mask " + PathOf(p) });
                        break;
                    }
                }
            }

            // 切り捨て（Truncate / Wrap）
            if (t.verticalOverflow == VerticalWrapMode.Truncate || t.horizontalOverflow == HorizontalWrapMode.Wrap)
            {
                int vis = gen.characterCountVisible;
                int total = Tags.Replace(t.text, "").Replace("\n", "").Length;
                if (vis < total && !(t.text.Length > 0 && vis == total - 1))
                    list.Add(new Finding { Kind = "TRUNC", Amount = total - vis, Path = path, Text = t.text,
                        Detail = "visible " + vis + "/" + total + " lines " + gen.lineCount + " rect " + size.x.ToString("0") + "x" + size.y.ToString("0") });
            }

            // フォントに無い文字
            if (t.font != null && t.font.name.StartsWith("Rajdhani"))
            {
                // Rajdhani は日本語・罫線・矢印を持たない（HasCharacter は OS の代替字体を拾って当てにならないので範囲で判定）。
                var bad = new StringBuilder();
                foreach (var ch in Tags.Replace(t.text, "")) if (UiTheme.NeedsCjk(ch.ToString())) bad.Append(ch);
                if (bad.Length > 0) list.Add(new Finding { Kind = "FONT", Amount = bad.Length, Path = path, Text = t.text, Detail = "Number font with non-Latin chars: " + bad });
            }
            else if (t.font != null)
            {
                var plain = Tags.Replace(t.text, "");
                var missing = new HashSet<char>();
                foreach (var ch in plain)
                {
                    if (ch == '\n' || ch == ' ' || ch == '\r' || ch == '\t') continue;
                    if (!t.font.HasCharacter(ch)) missing.Add(ch);
                }
                if (missing.Count > 0)
                {
                    var sb = new StringBuilder();
                    foreach (var ch in missing) sb.Append(ch);
                    list.Add(new Finding { Kind = "FONT", Amount = missing.Count, Path = path, Text = t.text, Detail = "font " + t.font.name + " lacks: " + sb });
                }
            }
        }
    }
}

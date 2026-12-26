using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace TinkerTinker.UiKit
{
    public enum GlyphDevice { Gamepad, Keyboard }

    /// <summary>文字列を分けた 1 片。IsKey ならボタン板に描く表記、そうでなければふつうの文字。</summary>
    public readonly struct GlyphSegment
    {
        public readonly bool IsKey;
        public readonly string Text;
        public GlyphSegment(bool isKey, string text) { IsKey = isKey; Text = text; }
    }

    /// <summary>
    /// ボタン表記の変換（純粋関数）。ゲームの文言は昔から「[↑ / G]」「[□ / 左クリック]」のように
    /// 「ゲームパッド / キーボード・マウス」を斜線で並べて書いてある。ここではその 1 組から、いま使っているデバイスの側だけを選ぶ。
    ///   ゲームパッド側は PlayStation の配置の表記（□△○✕ / L1 R1 L2 R2 / ↑ など）に直す。
    ///   斜線が無い表記（例「[Esc]」）はどちらのデバイスでもそのまま。
    /// 文言の側は変えずに済み、表示だけが板（<see cref="GlyphLine"/>）になってデバイスに追従する。
    /// </summary>
    public static class InputGlyphs
    {
        const string Separator = " / ";

        /// <summary>「A / B」から、デバイスに合う側のボタン表記を返す。</summary>
        public static string KeyLabel(string token, GlyphDevice device)
        {
            if (string.IsNullOrEmpty(token)) return "";
            int i = token.IndexOf(Separator, StringComparison.Ordinal);
            string pad = i < 0 ? token : token.Substring(0, i);
            string key = i < 0 ? token : token.Substring(i + Separator.Length);
            string label = (device == GlyphDevice.Gamepad ? pad : key).Trim();
            return device == GlyphDevice.Gamepad ? PadLabel(label) : label;
        }

        /// <summary>ゲームパッドの表記を PlayStation の配置のラベルへ（Xbox 系の LB/RB/LT/RT・Start を直す）。</summary>
        public static string PadLabel(string label)
        {
            switch (label)
            {
                case "LB": return "L1";
                case "RB": return "R1";
                case "LT": return "L2";
                case "RT": return "R2";
                case "Start": return "OPTIONS";
                default: return label;
            }
        }

        /// <summary>
        /// 文字列を「ふつうの文字」と「ボタン板」の並びに分ける。ボタン表記は角かっこ「[…]」の中身。
        /// 板の前後の余分な空白は除く（板どうしの間隔は表示側が決める）。
        /// </summary>
        public static List<GlyphSegment> Parse(string raw, GlyphDevice device)
        {
            var list = new List<GlyphSegment>();
            if (string.IsNullOrEmpty(raw)) return list;
            int pos = 0;
            while (pos < raw.Length)
            {
                int open = raw.IndexOf('[', pos);
                int close = open < 0 ? -1 : raw.IndexOf(']', open + 1);
                if (open < 0 || close < 0)
                {
                    AddText(list, raw.Substring(pos));
                    break;
                }
                AddText(list, raw.Substring(pos, open - pos));
                list.Add(new GlyphSegment(true, KeyLabel(raw.Substring(open + 1, close - open - 1), device)));
                pos = close + 1;
            }
            return list;
        }

        static void AddText(List<GlyphSegment> list, string text)
        {
            string t = text.Trim(' ', '　');
            if (t.Length > 0) list.Add(new GlyphSegment(false, t));
        }

        /// <summary>板を描けない所（ログ・テスト）向け：「雷を呼ぶ [G]」のように 1 本の文字へ。</summary>
        public static string Plain(string raw, GlyphDevice device)
        {
            var sb = new StringBuilder();
            foreach (var s in Parse(raw, device))
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(s.IsKey ? "[" + s.Text + "]" : s.Text);
            }
            return sb.ToString();
        }

        /// <summary>ボタン表記を 1 つでも含むか。</summary>
        public static bool HasKey(string raw) => raw != null && raw.IndexOf('[') >= 0 && raw.IndexOf(']') > raw.IndexOf('[');
    }

    /// <summary>
    /// いま使っているデバイス（ゲームパッド／キーボード・マウス）を追う小さな常駐サービス。
    /// Input System の「どれかのボタンが押された」通知でだけ切り替える（スティックの微小なぶれや
    /// マウスの移動では変わらない＝案内がちらつかない）。表示側は <see cref="Version"/> の変化を見て描き直す。
    /// 【static について】UI は DI を使わずコードで組むので、全 View が共有する「最後に触ったデバイス」だけをここに持つ。
    /// </summary>
    public static class InputDeviceTracker
    {
        static GlyphDevice _device;
        static bool _initialized;
        static IDisposable _subscription;

        /// <summary>切り替わるたびに増える。表示側が自分の描いた番号と比べて描き直す。</summary>
        public static int Version { get; private set; }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            _subscription?.Dispose();
            _subscription = null;
            _initialized = false;
            Version = 0;
        }

        public static GlyphDevice Device
        {
            get
            {
                if (!_initialized) Init();
                return _device;
            }
        }

        /// <summary>テスト・デバッグ用：デバイスを直接指定する。</summary>
        public static void Force(GlyphDevice device)
        {
            if (!_initialized) Init();
            Set(device);
        }

        static void Init()
        {
            _initialized = true;
            // 最初は、ゲームパッドが繋がっていればそちら（遊び始めの案内がパッド表記になる）。
            _device = Gamepad.current != null ? GlyphDevice.Gamepad : GlyphDevice.Keyboard;
            _subscription = InputSystem.onAnyButtonPress.Call(ctrl =>
                Set(ctrl.device is Gamepad ? GlyphDevice.Gamepad : GlyphDevice.Keyboard));
        }

        static void Set(GlyphDevice d)
        {
            if (d == _device) return;
            _device = d;
            Version++;
        }
    }
}

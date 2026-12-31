using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;

namespace JixiangReview
{
    internal static class ReviewPrecision
    {
        static readonly Regex Functions = new Regex(@"\b(rgb|rgba|hsl|hsla)\s*\(([^()]*)\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Hex = new Regex(@"(?<![a-z0-9_-])#(?:[a-f0-9]{3}0|[a-f0-9]{6}00)(?![a-f0-9])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex TransparentWord = new Regex(@"(?:^|[\s,])transparent(?=$|[\s,])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static string T(string zh, string en) { return Lang.T(zh, en); }
        static bool Numeric(string text, out double number)
        {
            return double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out number) && !double.IsInfinity(number) && !double.IsNaN(number);
        }
        static bool Alpha(string text, out double alpha)
        {
            text = text.Trim();
            bool percent = text.EndsWith("%", StringComparison.Ordinal);
            if (percent) text = text.Substring(0, text.Length - 1);
            if (!Numeric(text, out alpha)) return false;
            if (percent) alpha /= 100;
            return true;
        }
        static bool Components(string body, out string[] channels, out double alpha)
        {
            alpha = 1;
            channels = null;
            if (body.IndexOf(',') >= 0)
            {
                if (body.IndexOf('/') >= 0) return false;
                string[] parts = body.Split(',');
                if (parts.Length != 3 && parts.Length != 4) return false;
                channels = new string[] { parts[0].Trim(), parts[1].Trim(), parts[2].Trim() };
                if (parts.Length == 4 && !Alpha(parts[3], out alpha)) return false;
            }
            else
            {
                string[] halves = body.Split('/');
                if (halves.Length > 2) return false;
                channels = Regex.Split(halves[0].Trim(), @"\s+");
                if (channels.Length != 3) return false;
                if (halves.Length == 2 && !Alpha(halves[1], out alpha)) return false;
            }
            return channels[0].Length > 0 && channels[1].Length > 0 && channels[2].Length > 0;
        }
        internal static bool Transparent(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            if (TransparentWord.IsMatch(text) || Hex.IsMatch(text)) return true;
            foreach (Match match in Functions.Matches(text))
            {
                string[] channels;
                double alpha;
                if (Components(match.Groups[2].Value, out channels, out alpha) && alpha <= 0) return true;
            }
            return false;
        }
        static bool Percent(string text, out double n)
        {
            n = 0;
            text = text.Trim();
            if (!text.EndsWith("%", StringComparison.Ordinal)) return false;
            if (!Numeric(text.Substring(0, text.Length - 1), out n)) return false;
            n /= 100;
            return n >= 0 && n <= 1;
        }
        static int ByteValue(double n) { return (int)Math.Round(Math.Max(0, Math.Min(1, n)) * 255, MidpointRounding.AwayFromZero); }
        static double Hue(double p, double q, double t)
        {
            t -= Math.Floor(t);
            if (t < 1.0 / 6) return p + (q - p) * 6 * t;
            if (t < 0.5) return q;
            if (t < 2.0 / 3) return p + (q - p) * (2.0 / 3 - t) * 6;
            return p;
        }
        internal static bool ColorValue(string text, out Color color)
        {
            color = Color.Empty;
            if (string.IsNullOrWhiteSpace(text) || text.Length > 160) return false;
            string s = text.Trim().ToLowerInvariant();
            if (s == "grey") s = "gray";
            if (Regex.IsMatch(s, @"^(white|black|red|blue|gray|green|yellow|orange|purple|pink|navy|teal|silver|maroon|lime|aqua|fuchsia|olive)$"))
            {
                color = Color.FromName(s);
                return color.A == 255;
            }
            if (Regex.IsMatch(s, @"^#[a-f0-9]{3}f$")) s = s.Substring(0, 4);
            if (Regex.IsMatch(s, @"^#[a-f0-9]{6}ff$")) s = s.Substring(0, 7);
            if (Regex.IsMatch(s, @"^#[a-f0-9]{3}$")) s = "#" + s[1] + s[1] + s[2] + s[2] + s[3] + s[3];
            if (Regex.IsMatch(s, @"^#[a-f0-9]{6}$"))
            {
                color = Color.FromArgb(Convert.ToInt32(s.Substring(1, 2), 16), Convert.ToInt32(s.Substring(3, 2), 16), Convert.ToInt32(s.Substring(5, 2), 16));
                return true;
            }
            Match m = Functions.Match(s);
            if (!m.Success || m.Index != 0 || m.Length != s.Length) return false;
            string[] c;
            double alpha;
            if (!Components(m.Groups[2].Value, out c, out alpha) || alpha != 1) return false;
            if (m.Groups[1].Value.StartsWith("rgb", StringComparison.Ordinal))
            {
                int[] rgb = new int[3];
                for (int i = 0; i < 3; i++)
                {
                    double n;
                    if (Percent(c[i], out n)) rgb[i] = ByteValue(n);
                    else
                    {
                        if (!Numeric(c[i], out n) || n < 0 || n > 255) return false;
                        rgb[i] = ByteValue(n / 255);
                    }
                }
                color = Color.FromArgb(rgb[0], rgb[1], rgb[2]);
                return true;
            }
            double h, saturation, lightness;
            string angle = c[0];
            double scale = 360;
            if (angle.EndsWith("turn", StringComparison.Ordinal)) { angle = angle.Substring(0, angle.Length - 4); scale = 1; }
            else if (angle.EndsWith("grad", StringComparison.Ordinal)) { angle = angle.Substring(0, angle.Length - 4); scale = 400; }
            else if (angle.EndsWith("rad", StringComparison.Ordinal)) { angle = angle.Substring(0, angle.Length - 3); scale = 2 * Math.PI; }
            else if (angle.EndsWith("deg", StringComparison.Ordinal)) angle = angle.Substring(0, angle.Length - 3);
            if (!Numeric(angle, out h) || !Percent(c[1], out saturation) || !Percent(c[2], out lightness)) return false;
            h /= scale;
            h -= Math.Floor(h);
            double q = lightness < 0.5 ? lightness * (1 + saturation) : lightness + saturation - lightness * saturation;
            double p = 2 * lightness - q;
            color = Color.FromArgb(ByteValue(Hue(p, q, h + 1.0 / 3)), ByteValue(Hue(p, q, h)), ByteValue(Hue(p, q, h - 1.0 / 3)));
            return true;
        }
        internal sealed class FocusValue
        {
            internal string Name, Text;
            internal int Rank, At;
            internal bool Important;
        }
        internal static bool Wins(FocusValue candidate, FocusValue old)
        {
            if (candidate == null) return false;
            if (old == null) return true;
            if (candidate.Important != old.Important) return candidate.Important;
            if (candidate.Rank != old.Rank) return candidate.Rank > old.Rank;
            return candidate.At >= old.At;
        }
        internal static void PutFocus(Dictionary<string, FocusValue> map, FocusValue value)
        {
            FocusValue old;
            if (!map.TryGetValue(value.Name, out old) || Wins(value, old)) map[value.Name] = value;
        }
        internal static FocusValue FocusGet(Dictionary<string, FocusValue> map, string key)
        {
            FocusValue v;
            return map.TryGetValue(key, out v) ? v : null;
        }
        static FocusValue Effective(Dictionary<string, FocusValue> map, string key)
        {
            FocusValue item = FocusGet(map, key), shorthand = FocusGet(map, "outline");
            return Wins(item, shorthand) ? item : shorthand;
        }
        internal static string MaskColorFunctions(string text)
        {
            return Functions.Replace(text ?? string.Empty, "color");
        }
        internal static bool IsZeroWidth(string text)
        {
            string width = MaskColorFunctions(text);
            return Regex.IsMatch(width, @"(?:^|\s)(?:0+(?:\.0+)?|\.0+)(?:px|em|rem|pt|%)?(?=\s|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
        internal static bool FocusVisible(Dictionary<string, FocusValue> current, Dictionary<string, FocusValue> normal)
        {
            FocusValue style = Effective(current, "outline-style");
            FocusValue width = Effective(current, "outline-width");
            FocusValue color = Effective(current, "outline-color");
            bool visible = style != null && Regex.IsMatch(style.Text, @"(?:^|\s)(auto|solid|double|dashed|dotted|groove|ridge|inset|outset)(?=\s|$)", RegexOptions.IgnoreCase);
            if (width != null && (IsZeroWidth(width.Text) || width.Text.IndexOf("var(", StringComparison.OrdinalIgnoreCase) >= 0)) visible = false;
            if (color != null && (Transparent(color.Text) || color.Text.IndexOf("var(", StringComparison.OrdinalIgnoreCase) >= 0)) visible = false;
            if (visible) return true;
            FocusValue ring = FocusGet(current, "box-shadow"), ordinary = FocusGet(normal, "box-shadow");
            if (ring == null || ring.Rank <= 0 || (ordinary != null && string.Equals(ordinary.Text, ring.Text, StringComparison.OrdinalIgnoreCase))) return false;
            if (Transparent(ring.Text) || ring.Text.IndexOf("var(", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return Regex.IsMatch(ring.Text, @"(?:^|,)\s*(?:inset\s+)?0(?:px)?\s+0(?:px)?\s+0(?:px)?\s+(?:[1-9]\d*(?:\.\d+)?)px(?:\s|$)", RegexOptions.IgnoreCase);
        }
        internal static string UncertainTitle() { return T("部分样式需要复核", "Some styles need review"); }
        internal static string UncertainAdvice() { return T("请在浏览器中核对条件样式、变量和实际计算值。相关结果暂不作为确定结论。", "Inspect conditional styles, variables and computed values in a browser. Affected results remain uncertain."); }
        internal static string LayoutAdvice() { return T("请在实际页面核对容器偏移、弹性排列、遮挡和文字换行。", "Verify container offsets, flex layout, obstruction and text wrapping on the rendered page."); }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace JixiangReview
{
    internal static partial class PageCascade
    {
        sealed class HeightRange
        {
            internal double Fixed = double.NaN;
            internal double Ceiling = double.NaN;
            internal Value Origin;
        }

        static bool HasHiddenAttribute(string opening)
        {
            int i = 1;
            while (i < opening.Length && !char.IsWhiteSpace(opening[i]) && opening[i] != '>') i++;
            while (i < opening.Length)
            {
                while (i < opening.Length && (char.IsWhiteSpace(opening[i]) || opening[i] == '/')) i++;
                if (i >= opening.Length || opening[i] == '>') break;
                int start = i;
                while (i < opening.Length && !char.IsWhiteSpace(opening[i]) && opening[i] != '=' && opening[i] != '>' && opening[i] != '/') i++;
                if (i == start) { i++; continue; }
                if (string.Equals(opening.Substring(start, i - start), "hidden", StringComparison.OrdinalIgnoreCase)) return true;
                while (i < opening.Length && char.IsWhiteSpace(opening[i])) i++;
                if (i >= opening.Length || opening[i] != '=') continue;
                i++;
                while (i < opening.Length && char.IsWhiteSpace(opening[i])) i++;
                if (i >= opening.Length) break;
                char quote = opening[i];
                if (quote == '\'' || quote == '"')
                {
                    i++;
                    while (i < opening.Length && opening[i] != quote) i++;
                    if (i < opening.Length) i++;
                }
                else while (i < opening.Length && !char.IsWhiteSpace(opening[i]) && opening[i] != '>') i++;
            }
            return false;
        }

        static bool InvisiblePaint(Node node)
        {
            int depth = 0;
            for (Node p = node; p != null; p = p.Parent)
            {
                if (++depth > 64) return true;
                string opacity = Read(p.Values, "opacity");
                if (opacity.EndsWith("%", StringComparison.Ordinal)) opacity = opacity.Substring(0, opacity.Length - 1);
                double n;
                if (double.TryParse(opacity, NumberStyles.Float, CultureInfo.InvariantCulture, out n) && n <= 0) return true;
            }
            return false;
        }

        static double Dimension(string text, double basis, int viewport, Node node)
        {
            string s = Lower(text);
            if (s.EndsWith("em", StringComparison.Ordinal) && !s.EndsWith("rem", StringComparison.Ordinal))
            {
                if (node.FontUnknown || double.IsNaN(node.FontPixels)) return double.NaN;
                Match m = Regex.Match(s, @"^(-?(?:\d{1,6}(?:\.\d{1,4})?|\.\d{1,4}))em$");
                double n;
                if (!m.Success || !double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out n)) return double.NaN;
                return n * node.FontPixels;
            }
            return Size(s, basis, viewport, node.RootFontPixels);
        }

        static HeightRange HeightsFor(Context context, Node node, int viewport, double basis)
        {
            HeightRange range = new HeightRange();
            Dictionary<string, Value> map = node.Values;
            Value height = Get(map, "height"), minimum = Get(map, "min-height"), maximum = Get(map, "max-height");
            double h = double.NaN, min = 0, max = double.NaN;
            foreach (Value value in new Value[] { height, minimum, maximum })
            {
                if (value == null) continue;
                string s = Lower(value.Text);
                if (s == "initial" || s == "unset") continue;
                if (value == maximum && s == "none") continue;
                if (value != maximum && s == "auto") continue;
                double n = Dimension(s, basis, viewport, node);
                if (double.IsNaN(n) || double.IsInfinity(n) || n < 0)
                {
                    if (!node.LayoutUnknown) LayoutNotice(context, node, value, viewport);
                    return range;
                }
                if (value == height) h = n;
                else if (value == minimum) min = n;
                else max = n;
            }
            if (!double.IsNaN(h))
            {
                range.Origin = height;
                if (!double.IsNaN(max) && h > max) { h = max; range.Origin = maximum; }
                if (h < min) { h = min; range.Origin = minimum; }
                range.Fixed = h;
                range.Ceiling = h;
            }
            else if (!double.IsNaN(max))
            {
                range.Ceiling = Math.Max(min, max);
                range.Origin = min > max ? minimum : maximum;
                if (min >= max) range.Fixed = min;
            }
            return range;
        }

        static void CheckTextSize(Context context, Node node, int viewport)
        {
            if (node.FontOrigin == null || node.FontUnknown || node.VisibilityUnknown || InvisiblePaint(node)) return;
            double px = node.FontPixels;
            if (double.IsNaN(px) || px <= 0 || px >= 12) return;
            if (Read(node.Values, "display") == "contents" && node.Text.Trim().Length == 0) return;
            Add(context, node, node.FontOrigin, 0, "SMALL_TEXT", T("排版", "Typography"), T("文字可能过小", "Text may be too small"), T("估算字号 ", "Estimated font size ") + Number(px) + " px", T("核对实际字号、阅读距离和放大后的可读性。正文可从 16px 起步。", "Check rendered type size, reading distance and zoom. Start body text around 16px."), viewport);
        }

        static bool Interactive(Node node)
        {
            return Is(node.Tag, @"^(button|input|select|textarea)$") || node.Classes.Contains("btn") || node.Classes.Contains("icon-button");
        }

        static void CheckTarget(Context context, Node node, int viewport, double basis, double horizontal, double vertical, bool borderBox, HeightRange range)
        {
            if (!Interactive(node) || node.VisibilityUnknown || node.LayoutUnknown || InvisiblePaint(node)) return;
            Dictionary<string, Value> map = node.Values;
            if (Read(map, "display") == "contents" || Read(map, "pointer-events") == "none") return;
            string sizing = Read(map, "box-sizing");
            if (sizing != "" && sizing != "content-box" && sizing != "border-box" && sizing != "initial" && sizing != "unset")
            {
                LayoutNotice(context, node, Get(map, "box-sizing"), viewport);
                return;
            }
            foreach (string name in new string[] { "inline-size", "block-size", "min-inline-size", "min-block-size", "max-inline-size", "max-block-size", "padding-inline", "padding-block", "padding-inline-start", "padding-inline-end", "padding-block-start", "padding-block-end", "all" })
            {
                Value unsupported = Get(map, name);
                if (unsupported != null) { LayoutNotice(context, node, unsupported, viewport); return; }
            }
            Value width = Get(map, "width"), minimum = Get(map, "min-width"), maximum = Get(map, "max-width");
            Value widthOrigin = width;
            double w = Dimension(Read(map, "width"), basis, viewport, node);
            double min = Dimension(Read(map, "min-width"), basis, viewport, node);
            double max = Dimension(Read(map, "max-width"), basis, viewport, node);
            if (!double.IsNaN(max) && (double.IsNaN(w) || max < w)) { w = max; widthOrigin = maximum; }
            if (!double.IsNaN(min) && !double.IsNaN(w) && min > w) { w = min; widthOrigin = minimum; }
            double h = range.Ceiling;
            if (w < 0 || h < 0 || horizontal < 0 || vertical < 0) return;
            double outerWidth = borderBox ? Math.Max(w, horizontal) : w + horizontal;
            double outerHeight = borderBox ? Math.Max(h, vertical) : h + vertical;
            bool shortHeight = !double.IsNaN(outerHeight) && outerHeight < 24;
            bool shortWidth = !double.IsNaN(outerWidth) && outerWidth < 24;
            if (!shortHeight && !shortWidth) return;
            Value origin = shortHeight ? range.Origin : widthOrigin;
            if (origin == null) return;
            string evidence = shortHeight ? T("估算高度 ", "Estimated height ") + Number(outerHeight) + " px" : T("估算宽度 ", "Estimated width ") + Number(outerWidth) + " px";
            Add(context, node, origin, 0, "TARGET", T("交互", "Interaction"), T("点击区域可能过小", "Target may be too small"), evidence, T("核对可点击边界、内边距和控件默认样式，尽量达到 24×24 CSS 像素。", "Check the hit area, padding and default control styles. Aim for at least 24 by 24 CSS pixels."), viewport);
        }
    }
}

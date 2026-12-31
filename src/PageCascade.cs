using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace JixiangReview
{
    internal static partial class PageCascade
    {
        internal sealed class Node
        {
            internal string Tag, Id, Inline, Text;
            internal int At, Length, InlineAt;
            internal Node Parent;
            internal HashSet<string> Classes = new HashSet<string>(StringComparer.Ordinal);
            internal Dictionary<string, Value> Values;
            internal bool ColorUnknown, LayoutUnknown, HiddenAttribute, HiddenInput, FontUnknown, VisibilityUnknown;
            internal double FontPixels, RootFontPixels;
            internal Value FontOrigin;
        }
        internal sealed class Value
        {
            internal string Name, Text;
            internal int At, Length, Rank;
            internal bool Important;
            internal Value Copy(string text) { return new Value { Name = Name, Text = text, At = At, Length = Length, Rank = Rank, Important = Important }; }
        }
        sealed class Style
        {
            internal string Selector;
            internal int Rank;
            internal double Min, Max;
            internal List<Value> Values;
            internal bool Unknown;
        }
        sealed class Box
        {
            internal double Left, Top, Width, Height;
            internal bool Known;
        }
        sealed class Context
        {
            internal string Source;
            internal AuditResult Result;
            internal List<Node> Nodes = new List<Node>();
            internal List<Style> Styles = new List<Style>();
            internal List<int> Lines = new List<int>();
            internal Dictionary<string, Finding> Findings = new Dictionary<string, Finding>();
            internal Dictionary<string, List<int>> Widths = new Dictionary<string, List<int>>();
            internal HashSet<string> Measured = new HashSet<string>();
            internal HashSet<string> Unresolved = new HashSet<string>();
            internal HashSet<int> Estimated = new HashSet<int>();
            internal Dictionary<Node, Value> UncertainFlex = new Dictionary<Node, Value>();
            internal int Budget = 1200000;
            internal bool Limited;
        }
        static readonly Regex TagPattern = new Regex(@"<!--([\s\S]*?)-->|<(script|style|textarea|title)\b(?:[^>""']|""[^""]*""|'[^']*')*>([\s\S]*?)</\2\s*>|<(/?)([a-z][a-z0-9:-]*)\b(?:[^>""']|""[^""]*""|'[^']*')*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex AttributePattern = new Regex(@"(?:^|\s)([a-zA-Z_:][-a-zA-Z0-9_:.]*)\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))");
        static readonly Regex SimpleSelector = new Regex(@"^(?:\*|[a-zA-Z][a-zA-Z0-9-]*)?(?:[.#][a-zA-Z_][a-zA-Z0-9_-]*)*$", RegexOptions.CultureInvariant);
        static readonly int[] Screens = new int[] { 360, 768, 1280 };
        static readonly int[] Heights = new int[] { 800, 1024, 800 };
        static string T(string zh, string en) { return Lang.T(zh, en); }
        static bool Is(string s, string p) { return Regex.IsMatch(s ?? "", p, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); }
        static string Lower(string s) { return (s ?? "").Trim().ToLowerInvariant(); }
        static string Number(double n) { return n.ToString("0.##", CultureInfo.InvariantCulture); }
        static Value Get(Dictionary<string, Value> values, string key)
        {
            Value value;
            return values != null && values.TryGetValue(key, out value) ? value : null;
        }
        static string Read(Dictionary<string, Value> values, string key)
        {
            Value value = Get(values, key);
            return value == null ? "" : Lower(value.Text);
        }
        static bool Wins(Value a, Value b)
        {
            if (a == null) return false;
            if (b == null) return true;
            if (a.Important != b.Important) return a.Important;
            if (a.Rank != b.Rank) return a.Rank > b.Rank;
            return a.At >= b.At;
        }
        static void Put(Dictionary<string, Value> values, Value value) { if (Wins(value, Get(values, value.Name))) values[value.Name] = value; }
        static Value Later(Value a, Value b) { return Wins(a, b) ? a : b; }
        internal static bool Transparent(string value) { return ReviewPrecision.Transparent(value); }
        internal static bool HasImage(string value)
        {
            return Is(value, @"(?:url|(?:repeating-)?(?:linear|radial|conic)-gradient|image-set|cross-fade|element|image)\s*\(");
        }
        internal static string Mask(string text)
        {
            char[] a = text.ToCharArray(); char quote = '\0'; bool comment = false;
            for (int i = 0; i < a.Length; i++)
            {
                char c = a[i];
                if (comment)
                {
                    if (c == '*' && i + 1 < a.Length && a[i + 1] == '/') { a[i] = a[i + 1] = ' '; i++; comment = false; }
                    else if (c != '\n' && c != '\r') a[i] = ' ';
                }
                else if (quote != '\0') { if (c == '\\') i++; else if (c == quote) quote = '\0'; }
                else if (c == '\'' || c == '"') quote = c;
                else if (c == '/' && i + 1 < a.Length && a[i + 1] == '*') { a[i] = a[i + 1] = ' '; i++; comment = true; }
            }
            return new string(a);
        }
        internal static List<Value> Declarations(string source, int offset, int rank)
        {
            List<Value> values = new List<Value>(); string text = Mask(source);
            int start = 0, depth = 0; char quote = '\0';
            for (int i = 0; i <= text.Length; i++)
            {
                char c = i == text.Length ? ';' : text[i];
                if (quote != '\0') { if (c == '\\') i++; else if (c == quote) quote = '\0'; continue; }
                if (c == '\'' || c == '"') { quote = c; continue; }
                if (c == '(' || c == '[' || c == '{') depth++;
                else if (c == ')' || c == ']' || c == '}') depth = Math.Max(0, depth - 1);
                else if (c == ';' && depth == 0)
                {
                    string raw = text.Substring(start, i - start), part = raw.Trim(); int colon = part.IndexOf(':');
                    if (colon > 0)
                    {
                        string key = part.Substring(0, colon).Trim();
                        if (Is(key, @"^[-a-z][a-z0-9_-]*$"))
                        {
                            if (!key.StartsWith("--", StringComparison.Ordinal)) key = Lower(key);
                            string value = part.Substring(colon + 1).Trim(); bool important = Is(value, @"!\s*important\s*$");
                            if (important) value = Regex.Replace(value, @"!\s*important\s*$", "", RegexOptions.IgnoreCase).Trim();
                            if (value.Length > 0) values.Add(new Value { Name = key, Text = value, At = offset + start + raw.Length - raw.TrimStart().Length, Length = part.Length, Rank = rank, Important = important });
                        }
                    }
                    start = i + 1;
                }
            }
            return values;
        }
        static bool Media(string text, ref double min, ref double max)
        {
            string s = Lower(text);
            if (!s.StartsWith("@media", StringComparison.Ordinal)) return false;
            s = Regex.Replace(s.Substring(6).Trim(), @"^(?:only\s+)?(?:all|screen)(?:\s+and\s+|$)", "");
            if (s.Length == 0) return true;
            foreach (string part in Regex.Split(s, @"\s+and\s+"))
            {
                Match m = Regex.Match(part.Trim(), @"^\(\s*(min|max)-width\s*:\s*(\d+(?:\.\d+)?)px\s*\)$"); double n;
                if (!m.Success || !double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out n)) return false;
                if (m.Groups[1].Value == "min") min = Math.Max(min, n); else max = Math.Min(max, n);
            }
            return true;
        }
        static int Specificity(string selector)
        {
            if (selector == ":root") return 100;
            int rank = 0;
            string[] parts = Regex.Split(Regex.Replace(selector.Trim(), @"\s*>\s*", " > "), @"\s+");
            if (parts.Length > 24 || parts[0] == ">" || parts[parts.Length - 1] == ">") return -1;
            foreach (string part in parts)
            {
                if (part == ">") continue;
                if (part.Length == 0 || !SimpleSelector.IsMatch(part)) return -1;
                if (char.IsLetter(part[0])) rank++;
                foreach (char c in part) { if (c == '#') rank += 10000; if (c == '.') rank += 100; }
            }
            return rank;
        }
        static bool MatchPart(Node node, string part)
        {
            if (node == null || part.Length == 0 || part == ">") return false;
            if (part == ":root") return node.Tag == "html";
            Match tag = Regex.Match(part, @"^[a-zA-Z][a-zA-Z0-9-]*");
            if (tag.Success && !string.Equals(tag.Value, node.Tag, StringComparison.OrdinalIgnoreCase)) return false;
            foreach (Match m in Regex.Matches(part, @"([.#])([a-zA-Z_][a-zA-Z0-9_-]*)"))
            {
                if (m.Groups[1].Value == "#") { if (node.Id != m.Groups[2].Value) return false; }
                else if (!node.Classes.Contains(m.Groups[2].Value)) return false;
            }
            return true;
        }
        static bool Matches(Node node, string selector)
        {
            if (selector == ":root") return node.Tag == "html";
            if (selector == "*") return true;
            string[] parts = Regex.Split(Regex.Replace(selector.Trim(), @"\s*>\s*", " > "), @"\s+");
            int index = parts.Length - 1;
            if (index < 0 || !MatchPart(node, parts[index])) return false;
            while (--index >= 0)
            {
                bool direct = parts[index] == ">";
                if (direct && --index < 0) return false;
                node = node.Parent; int depth = 0;
                while (node != null && !MatchPart(node, parts[index])) { if (direct || ++depth > 64) return false; node = node.Parent; }
                if (node == null) return false;
            }
            return true;
        }
        static IEnumerable<string> SplitSelectors(string text)
        {
            int start = 0, depth = 0; char quote = '\0';
            for (int i = 0; i <= text.Length; i++)
            {
                char c = i == text.Length ? ',' : text[i];
                if (quote != '\0') { if (c == '\\') i++; else if (c == quote) quote = '\0'; continue; }
                if (c == '\'' || c == '"') { quote = c; continue; }
                if (c == '[' || c == '(') depth++;
                else if (c == ']' || c == ')') depth = Math.Max(0, depth - 1);
                else if (c == ',' && depth == 0) { yield return text.Substring(start, i - start).Trim(); start = i + 1; }
            }
        }
        static string Candidate(string selector)
        {
            if (selector.Length > 4096 || Is(selector, @"[+~]|:(?:is|where|not|has)\(")) return "*";
            string simple = Regex.Replace(selector, @"\[[^\]]*\]|::?[a-zA-Z-]+(?:\([^()]*\))?", "").Trim();
            if (simple.Length == 0 || Specificity(simple) < 0) return "*";
            return simple;
        }
        static void ParseStyles(Context context, string text, int offset, double min, double max, int nesting, bool uncertain)
        {
            if (nesting > 32 || context.Styles.Count >= 5000) { context.Limited = true; return; }
            int start = 0, open = -1, depth = 0, grouping = 0; char quote = '\0';
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quote != '\0') { if (c == '\\') i++; else if (c == quote) quote = '\0'; continue; }
                if (c == '\'' || c == '"') { quote = c; continue; }
                if (c == '\\') { i++; continue; }
                if (c == '(' || c == '[') grouping++;
                else if (c == ')' || c == ']') grouping = Math.Max(0, grouping - 1);
                if (grouping != 0) continue;
                if (c == ';' && depth == 0) start = i + 1;
                else if (c == '{') { if (depth++ == 0) open = i; }
                else if (c == '}' && depth > 0 && --depth == 0)
                {
                    string selector = text.Substring(start, open - start).Trim();
                    string body = text.Substring(open + 1, i - open - 1);
                    if (selector.StartsWith("@", StringComparison.Ordinal))
                    {
                        if (!Is(selector, @"^@(?:font-face|page|property|(?:-webkit-)?keyframes)\b"))
                        {
                            double low = min, high = max;
                            bool known = Media(selector, ref low, ref high);
                            if (!known) { low = min; high = max; }
                            if (low <= high) ParseStyles(context, body, offset + open + 1, low, high, nesting + 1, uncertain || !known);
                        }
                    }
                    else if (selector.Length > 0)
                    {
                        List<Value> declarations = Declarations(body, offset + open + 1, 0);
                        if (body.IndexOf('{') >= 0) ParseStyles(context, body, offset + open + 1, min, max, nesting + 1, true);
                        foreach (string raw in SplitSelectors(selector))
                        {
                            if (raw.Length == 0 || declarations.Count == 0) continue;
                            int rank = raw.Length > 4096 ? -1 : Specificity(raw);
                            if (context.Styles.Count >= 5000) { context.Limited = true; return; }
                            context.Styles.Add(new Style { Selector = rank < 0 ? Candidate(raw) : raw, Rank = Math.Max(0, rank), Min = min, Max = max, Values = declarations, Unknown = uncertain || rank < 0 });
                        }
                    }
                    start = i + 1;
                }
            }
        }
        static Group Attribute(string opening, string name)
        {
            foreach (Match m in AttributePattern.Matches(opening))
            {
                if (!string.Equals(m.Groups[1].Value, name, StringComparison.OrdinalIgnoreCase)) continue;
                return m.Groups[2].Success ? m.Groups[2] : m.Groups[3].Success ? m.Groups[3] : m.Groups[4];
            }
            return null;
        }
        static void ParsePage(Context context)
        {
            context.Lines.Add(0);
            for (int i = 0; i < context.Source.Length; i++) if (context.Source[i] == '\n' || (context.Source[i] == '\r' && (i + 1 == context.Source.Length || context.Source[i + 1] != '\n'))) context.Lines.Add(i + 1);
            Stack<Node> stack = new Stack<Node>(); int previous = 0;
            foreach (Match tag in TagPattern.Matches(context.Source))
            {
                if (stack.Count > 0 && tag.Index > previous)
                {
                    string content = context.Source.Substring(previous, tag.Index - previous).Trim(); Node parent = stack.Peek();
                    if (content.Length > 0 && parent.Text.Length < 4096) parent.Text += " " + content.Substring(0, Math.Min(content.Length, 4096 - parent.Text.Length));
                }
                previous = tag.Index + tag.Length;
                bool textarea = tag.Groups[2].Success && Lower(tag.Groups[2].Value) == "textarea";
                if (tag.Groups[2].Success && !textarea)
                {
                    if (Lower(tag.Groups[2].Value) == "style")
                    {
                        Group css = tag.Groups[3]; string opening = tag.Value.Substring(0, css.Index - tag.Index);
                        Group media = Attribute(opening, "media");
                        double low = 0, high = double.MaxValue; bool unknown = false;
                        if (media != null)
                        {
                            unknown = !Media("@media " + media.Value, ref low, ref high);
                            if (unknown) { low = 0; high = double.MaxValue; }
                        }
                        ParseStyles(context, Mask(css.Value), css.Index, low, high, 0, unknown);
                    }
                    continue;
                }
                if (!textarea && !tag.Groups[5].Success) continue;
                string name = textarea ? "textarea" : Lower(tag.Groups[5].Value);
                if (!textarea && tag.Groups[4].Length > 0)
                {
                    bool found = false; foreach (Node n in stack) if (n.Tag == name) { found = true; break; }
                    if (found) while (stack.Count > 0 && stack.Pop().Tag != name) { }
                    continue;
                }
                if (context.Nodes.Count >= 2000) { context.Limited = true; break; }
                int openingLength = textarea ? tag.Groups[3].Index - tag.Index : tag.Length;
                string startTag = tag.Value.Substring(0, openingLength);
                Group id = Attribute(startTag, "id"), classes = Attribute(startTag, "class"), inline = Attribute(startTag, "style");
                string text = "";
                if (textarea)
                {
                    Group raw = tag.Groups[3];
                    int begin = raw.Index;
                    int end = raw.Index + raw.Length;
                    if (begin < end && context.Source[begin] == '\r') { begin++; if (begin < end && context.Source[begin] == '\n') begin++; }
                    else if (begin < end && context.Source[begin] == '\n') begin++;
                    text = context.Source.Substring(begin, Math.Min(4096, end - begin));
                }
                Node node = new Node { Tag = name, Id = id == null ? "" : id.Value, At = tag.Index, Length = openingLength, Text = text, Inline = inline == null ? "" : inline.Value, InlineAt = inline == null ? tag.Index : tag.Index + inline.Index, Parent = stack.Count == 0 ? null : stack.Peek() };
                Group inputType = Attribute(startTag, "type");
                node.HiddenAttribute = HasHiddenAttribute(startTag);
                node.HiddenInput = name == "input" && inputType != null && Lower(inputType.Value) == "hidden";
                if (classes != null) foreach (string value in Regex.Split(classes.Value.Trim(), @"\s+")) if (value.Length > 0) node.Classes.Add(value);
                context.Nodes.Add(node);
                if (!textarea && !startTag.EndsWith("/>", StringComparison.Ordinal) && !Is(name, @"^(area|base|br|col|embed|hr|img|input|link|meta|param|source|track|wbr)$")) stack.Push(node);
            }
            if (stack.Count > 0 && previous < context.Source.Length)
            {
                string tail = context.Source.Substring(previous).Trim(); stack.Peek().Text += tail.Substring(0, Math.Min(4096, tail.Length));
            }
        }
        static string Resolve(Dictionary<string, Value> values, string source, HashSet<string> seen, int depth, ref int budget, ref bool cycle)
        {
            if (source == null || source.Length > 8192 || depth > 12 || budget-- <= 0) return null;
            int begin = source.IndexOf("var(", StringComparison.OrdinalIgnoreCase);
            if (begin < 0) return source.Trim();
            int closing = -1, comma = -1, nesting = 1;
            for (int i = begin + 4; i < source.Length; i++)
            {
                if (source[i] == '(') nesting++;
                else if (source[i] == ')' && --nesting == 0) { closing = i; break; }
                else if (source[i] == ',' && nesting == 1 && comma < 0) comma = i;
            }
            if (closing < 0) return null;
            string key = source.Substring(begin + 4, (comma < 0 ? closing : comma) - begin - 4).Trim();
            if (!key.StartsWith("--", StringComparison.Ordinal)) return null;
            Value variable = Get(values, key); string resolved = null;
            if (variable != null)
            {
                if (!seen.Add(key)) { cycle = true; return null; }
                resolved = Resolve(values, variable.Text, seen, depth + 1, ref budget, ref cycle); seen.Remove(key);
            }
            if (cycle) return null;
            if (resolved == null && comma >= 0) resolved = Resolve(values, source.Substring(comma + 1, closing - comma - 1), seen, depth + 1, ref budget, ref cycle);
            if (resolved == null) return null;
            return Resolve(values, source.Substring(0, begin) + resolved + source.Substring(closing + 1), seen, depth + 1, ref budget, ref cycle);
        }
        static bool AffectsColor(string name) { return name.StartsWith("--", StringComparison.Ordinal) || Is(name, @"^(color|background(?:-color|-image)?|opacity|font(?:-size|-weight)?|visibility|display|all)$"); }
        static bool AffectsLayout(string name) { return name.StartsWith("--", StringComparison.Ordinal) || Is(name, @"^(?:width|height|min-width|max-width|min-height|max-height|padding.*|margin.*|border.*|box-sizing|position|left|right|top|bottom|inset.*|display|visibility|content-visibility|flex.*|order|justify-content|align-.*|direction|writing-mode|grid.*|gap|column-gap|row-gap|overflow.*|font.*|line-height|white-space|transform|all)$"); }
        static void Uncertain(Context context, Node node, Value value, int width, string reason)
        {
            bool color = AffectsColor(value.Name), layout = AffectsLayout(value.Name);
            if (!color && !layout) return;
            node.ColorUnknown |= color; node.LayoutUnknown |= layout;
            if (value.Name.StartsWith("--", StringComparison.Ordinal) || Is(value.Name, @"^(font|font-size|all)$")) node.FontUnknown = true;
            if (value.Name.StartsWith("--", StringComparison.Ordinal) || Is(value.Name, @"^(display|visibility|opacity|content-visibility|all)$")) node.VisibilityUnknown = true;
            Add(context, node, value, 1, "STYLE_UNRESOLVED", T("页面", "Page"), ReviewPrecision.UncertainTitle(), reason, ReviewPrecision.UncertainAdvice(), width);
        }
        static double FontSize(string text, double parent, double root, int viewport)
        {
            string s = Lower(text);
            if (s == "" || s == "inherit" || s == "unset") return parent;
            if (s == "initial" || s == "medium") return 16;
            Match m = Regex.Match(s, @"^(\d{1,6}(?:\.\d{1,6})?|\.\d{1,6})(px|%|em|rem|vw|pt)?$");
            double n;
            if (!m.Success || !double.TryParse(m.Groups[1].Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out n)) return double.NaN;
            switch (m.Groups[2].Value)
            {
                case "px": break;
                case "%": n = parent * n / 100; break;
                case "em": n *= parent; break;
                case "rem": n *= root; break;
                case "vw": n = n * viewport / 100; break;
                case "pt": n = n * 96 / 72; break;
                default: if (n != 0) return double.NaN; break;
            }
            return double.IsInfinity(n) || n < 0 || n > 1000000 ? double.NaN : n;
        }
        static double RootSize(Dictionary<string, Value> roots, int viewport)
        {
            Value size = Later(Get(roots, "font-size"), Get(roots, "font"));
            if (size == null) return 16;
            int budget = 48; bool cycle = false;
            string text = Resolve(roots, size.Text, new HashSet<string>(StringComparer.Ordinal), 0, ref budget, ref cycle);
            if (text == null || cycle) return double.NaN;
            if (size.Name == "font") return Is(Lower(text), @"^(initial|inherit|unset)$") ? 16 : double.NaN;
            return FontSize(text, 16, 16, viewport);
        }
        static void ComputeFont(Context context, Node node, Dictionary<string, Value> values, Value ownSize, Value ownFont, Dictionary<string, Value> roots, int width, double rootSize)
        {
            bool actualRoot = node.Parent == null && node.Tag == "html";
            double parent = node.Parent != null ? node.Parent.FontPixels : actualRoot ? 16 : rootSize;
            double root = node.Parent != null ? node.Parent.RootFontPixels : actualRoot ? 16 : rootSize;
            Value own = Later(ownSize, ownFont);
            Value inheritedOrigin = node.Parent != null ? node.Parent.FontOrigin : actualRoot ? null : Later(Get(roots, "font-size"), Get(roots, "font"));
            node.FontOrigin = own ?? inheritedOrigin;
            if (own == null) node.FontPixels = parent;
            else
            {
                Value resolved = Get(values, own.Name);
                string raw = Lower(own.Text);
                string s = resolved == null ? raw : Lower(resolved.Text);
                if (raw == "inherit" || raw == "unset" || s == "inherit" || s == "unset")
                {
                    node.FontPixels = parent;
                    node.FontOrigin = inheritedOrigin ?? own;
                }
                else if (own.Name == "font") node.FontPixels = s == "initial" ? 16 : double.NaN;
                else node.FontPixels = FontSize(s, parent, root, width);
            }
            node.RootFontPixels = actualRoot ? node.FontPixels : root;
            if (double.IsNaN(node.FontPixels) && node.FontOrigin != null)
            {
                Add(context, node, node.FontOrigin, 1, "STYLE_UNRESOLVED", T("排版", "Typography"), ReviewPrecision.UncertainTitle(), T("无法确定继承后的字号，相关对比度和文字截断需要复核。", "Computed font size is uncertain. Review contrast and text clipping."), T("在对应视口查看父元素和当前元素的计算字号。", "Check the computed font sizes of the parent and current element at the indicated viewport."), width);
            }
        }
        static Dictionary<string, Value> Compute(Context context, Node node, int width, Dictionary<string, Value> roots, double rootSize)
        {
            Dictionary<string, Value> values = new Dictionary<string, Value>(StringComparer.Ordinal);
            node.ColorUnknown = node.Parent != null && node.Parent.ColorUnknown;
            node.LayoutUnknown = node.Parent != null && node.Parent.LayoutUnknown;
            node.FontUnknown = node.Parent != null && node.Parent.FontUnknown;
            node.VisibilityUnknown = node.Parent != null && node.Parent.VisibilityUnknown;
            foreach (Style style in context.Styles)
            {
                if (--context.Budget < 0) { context.Limited = true; break; }
                if (width < style.Min || width > style.Max) continue;
                bool rootFallback = node.Parent == null && node.Tag != "html" && (style.Selector == ":root" || string.Equals(style.Selector, "html", StringComparison.OrdinalIgnoreCase));
                if (!rootFallback && !Matches(node, style.Selector)) continue;
                foreach (Value original in style.Values)
                {
                    if (--context.Budget < 0) { context.Limited = true; break; }
                    if (style.Unknown)
                    {
                        Uncertain(context, node, original, width, T("选择器或条件无法完整解析。", "Selector or condition cannot be resolved reliably."));
                        continue;
                    }
                    if (rootFallback) continue;
                    Value value = original.Copy(original.Text); value.Rank = style.Rank; Put(values, value);
                }
            }
            if (node.Inline.Length > 0) foreach (Value value in Declarations(node.Inline, node.InlineAt, 100000000)) Put(values, value);
            Value ownSize = Get(values, "font-size"), ownFont = Get(values, "font");
            Dictionary<string, Value> inherited = node.Parent == null ? (node.Tag == "html" ? null : roots) : node.Parent.Values;
            if (inherited != null) foreach (KeyValuePair<string, Value> pair in inherited)
            {
                if (!pair.Key.StartsWith("--", StringComparison.Ordinal) && !Is(pair.Key, @"^(color|font-size|font-weight|line-height|visibility|white-space|font-family|direction|writing-mode)$")) continue;
                Value own = Get(values, pair.Key);
                if (own == null || Lower(own.Text) == "inherit" || Lower(own.Text) == "unset") values[pair.Key] = pair.Value;
            }
            Dictionary<string, Value> originalValues = new Dictionary<string, Value>(values, StringComparer.Ordinal);
            foreach (KeyValuePair<string, Value> pair in originalValues)
            {
                Value value = pair.Value;
                if (value.Text.IndexOf("var(", StringComparison.OrdinalIgnoreCase) < 0) continue;
                int budget = 48; bool cycle = false;
                string resolved = Resolve(originalValues, value.Text, new HashSet<string>(StringComparer.Ordinal), 0, ref budget, ref cycle);
                if (resolved != null && !cycle) values[pair.Key] = value.Copy(resolved);
                else if (!pair.Key.StartsWith("--", StringComparison.Ordinal)) Uncertain(context, node, value, width, cycle ? T("变量存在循环引用。", "Variable cycle detected.") : T("变量值无法确定。", "Variable value is unresolved."));
            }
            ComputeFont(context, node, values, ownSize, ownFont, roots, width, rootSize);
            return values;
        }
        static int Line(Context context, int position) { int i = context.Lines.BinarySearch(position); return i < 0 ? ~i : i + 1; }
        static void Add(Context context, Node node, Value value, int level, string code, string category, string title, string evidence, string advice, int width)
        {
            int at = value == null ? node.At : value.At, length = value == null ? node.Length : value.Length;
            string key = code + "|" + (code == "STYLE_UNRESOLVED" ? 0 : node.At) + "|" + at;
            if (!context.Findings.ContainsKey(key))
            {
                if (context.Findings.Count >= 5000) { context.Limited = true; return; }
                context.Findings[key] = new Finding { Code = code, Level = level, Position = at, Length = length, Line = Line(context, at), Category = category, Title = title, Evidence = evidence, Advice = advice };
                context.Widths[key] = new List<int>();
            }
            if (width > 0 && !context.Widths[key].Contains(width)) context.Widths[key].Add(width);
        }
        static double Size(string text, double basis, int viewport, double rootPixels)
        {
            Match m = Regex.Match(Lower(text), @"^(-?(?:\d{1,6}(?:\.\d{1,4})?|\.\d{1,4}))(px|%|vw|rem)?$"); double n;
            if (!m.Success || !double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out n)) return double.NaN;
            switch (m.Groups[2].Value)
            {
                case "px": return n;
                case "%": return n * basis / 100;
                case "vw": return n * viewport / 100;
                case "rem": return n == 0 ? 0 : n * rootPixels;
                default: return n == 0 ? 0 : double.NaN;
            }
        }
        static bool UnknownRem(string text, double rootPixels)
        {
            if (!double.IsNaN(rootPixels)) return false;
            string s = Lower(text);
            return s.EndsWith("rem", StringComparison.Ordinal) && double.IsNaN(Size(s, 0, 0, rootPixels));
        }
        static string SideText(Dictionary<string, Value> map, string property, int side)
        {
            string[] names = new string[] { "top", "right", "bottom", "left" };
            Value shorthand = Get(map, property), specific = Get(map, property + "-" + names[side]);
            if (Wins(specific, shorthand)) return Lower(specific.Text);
            if (shorthand == null) return "0";
            string[] parts = Regex.Split(Lower(shorthand.Text), @"\s+");
            if (parts.Length > 4) return "?";
            if (side == 0) return parts[0];
            if (side == 1) return parts.Length > 1 ? parts[1] : parts[0];
            if (side == 2) return parts.Length > 2 ? parts[2] : parts[0];
            return parts.Length > 3 ? parts[3] : parts.Length > 1 ? parts[1] : parts[0];
        }
        static double Side(Dictionary<string, Value> map, string property, int side, double basis, int viewport, double rootPixels)
        {
            return Size(SideText(map, property, side), basis, viewport, rootPixels);
        }
        static double Border(Dictionary<string, Value> map, int side, int viewport, double rootPixels)
        {
            string name = new string[] { "top", "right", "bottom", "left" }[side];
            Value combined = Later(Get(map, "border-" + name), Get(map, "border"));
            Value width = Later(Get(map, "border-" + name + "-width"), Get(map, "border-width"));
            Value style = Later(Get(map, "border-" + name + "-style"), Get(map, "border-style"));
            string styleText = Wins(style, combined) ? (style.Name == "border-style" ? SideText(map, "border-style", side) : Lower(style.Text)) : combined == null ? "none" : Lower(combined.Text);
            if (!Is(styleText, @"(?:^|\s)(solid|dotted|dashed|double|groove|ridge|inset|outset)(?:\s|$)")) return 0;
            string length = "";
            if (Wins(width, combined)) length = width.Name == "border-width" ? SideText(map, "border-width", side) : Lower(width.Text);
            else if (combined != null)
            {
                Match m = Regex.Match(Lower(combined.Text), @"(?:^|\s)((?:\d+(?:\.\d+)?|\.\d+)(?:px|rem)|0|thin|medium|thick)(?=\s|$)");
                if (m.Success) length = m.Groups[1].Value;
            }
            if (length == "thin") return 1;
            if (length == "medium" || length == "") return 3;
            if (length == "thick") return 5;
            return Size(length, 0, viewport, rootPixels);
        }
        static bool Hidden(Node node)
        {
            int depth = 0;
            for (Node p = node; p != null && depth++ < 64; p = p.Parent)
            {
                string display = Read(p.Values, "display");
                if (display == "none" || p.HiddenInput || (p.HiddenAttribute && display == "") || p.Tag == "template" || Read(p.Values, "content-visibility") == "hidden") return true;
            }
            string visibility = Read(node.Values, "visibility");
            return visibility == "hidden" || visibility == "collapse";
        }
        static bool IsFlex(Node node)
        {
            if (node == null) return false;
            string display = Read(node.Values, "display");
            return display == "flex" || display == "inline-flex";
        }
        static bool Zero(string text)
        {
            return Is(text, @"^[+\-]?(?:0+(?:\.0+)?|\.0+)$");
        }
        static Value FlexItemRisk(Node node, int viewport)
        {
            Dictionary<string, Value> map = node.Values;
            double root = node.RootFontPixels;
            Value shorthand = Get(map, "flex");
            Value grow = Get(map, "flex-grow"), shrink = Get(map, "flex-shrink"), basis = Get(map, "flex-basis");
            Value order = Get(map, "order");
            if (order != null && !Zero(Lower(order.Text)) && !Is(order.Text.Trim(), @"^(initial|unset)$")) return order;
            string g = "0", s = "1", b = "auto";
            if (shorthand != null)
            {
                string text = Lower(shorthand.Text);
                if (text == "none") { g = "0"; s = "0"; b = "auto"; }
                else if (text == "initial" || text == "unset") { g = "0"; s = "1"; b = "auto"; }
                else if (text == "auto") { g = "1"; s = "1"; b = "auto"; }
                else
                {
                    string[] parts = Regex.Split(text, @"\s+");
                    if (parts.Length == 3 && Is(parts[0], @"^(?:\d+(?:\.\d+)?|\.\d+)$") && Is(parts[1], @"^(?:\d+(?:\.\d+)?|\.\d+)$"))
                    {
                        g = parts[0]; s = parts[1]; b = parts[2];
                    }
                    else if (parts.Length == 2 && Is(parts[0], @"^(?:\d+(?:\.\d+)?|\.\d+)$"))
                    {
                        g = parts[0];
                        if (Is(parts[1], @"^(?:\d+(?:\.\d+)?|\.\d+)$")) { s = parts[1]; b = "0%"; }
                        else { s = "1"; b = parts[1]; }
                    }
                    else if (parts.Length == 1 && Is(parts[0], @"^(?:\d+(?:\.\d+)?|\.\d+)$")) { g = parts[0]; s = "1"; b = "0%"; }
                    else if (!(Wins(grow, shorthand) && Wins(shrink, shorthand) && Wins(basis, shorthand))) return shorthand;
                }
            }
            if (Wins(grow, shorthand)) g = Lower(grow.Text);
            if (Wins(shrink, shorthand)) s = Lower(shrink.Text);
            if (Wins(basis, shorthand)) b = Lower(basis.Text);
            if (g == "initial" || g == "unset") g = "0";
            if (s == "initial" || s == "unset") s = "1";
            if (b == "initial" || b == "unset") b = "auto";
            if (!Zero(g)) return Later(grow, shorthand) ?? Get(node.Parent.Values, "display");
            if (b != "auto") return Later(basis, shorthand) ?? Get(node.Parent.Values, "display");
            if (!Zero(s)) return Later(shrink, shorthand) ?? Get(node.Parent.Values, "display");
            for (int side = 1; side <= 3; side += 2)
            {
                string margin = SideText(map, "margin", side);
                if (margin == "auto" || double.IsNaN(Size(margin, viewport, viewport, root)))
                    return Later(Get(map, side == 1 ? "margin-right" : "margin-left"), Get(map, "margin")) ?? Get(node.Parent.Values, "display");
                if (double.IsNaN(Side(map, "padding", side, viewport, viewport, root)))
                    return Later(Get(map, side == 1 ? "padding-right" : "padding-left"), Get(map, "padding")) ?? Get(node.Parent.Values, "display");
            }
            Value width = Get(map, "width");
            if (width == null || double.IsNaN(Size(width.Text, viewport, viewport, root))) return width ?? Get(node.Parent.Values, "display");
            foreach (string property in new string[] { "min-width", "max-width" })
            {
                Value bound = Get(map, property);
                if (bound != null && !Is(Lower(bound.Text), @"^(?:auto|none)$") && double.IsNaN(Size(bound.Text, viewport, viewport, root))) return bound;
            }
            foreach (string key in new string[] { "margin-inline", "margin-inline-start", "margin-inline-end", "padding-inline", "padding-inline-start", "padding-inline-end", "inline-size", "min-inline-size", "max-inline-size", "all" })
            {
                Value logical = Get(map, key); if (logical != null) return logical;
            }
            if (Read(map, "display") == "contents") return Get(map, "display");
            return null;
        }
        static Value FlexContainerRisk(Node parent, int viewport)
        {
            Dictionary<string, Value> map = parent.Values;
            if (parent.LayoutUnknown) return Get(map, "display");
            if (Read(map, "display") == "inline-flex" && Get(map, "width") == null) return Get(map, "display");
            if (parent.Text.Trim().Length > 0) return Get(map, "display");
            Value flow = Get(map, "flex-flow");
            if (flow != null && !Is(Lower(flow.Text), @"^(?:row(?:\s+nowrap)?|nowrap(?:\s+row)?|initial|unset)$")) return flow;
            Value direction = Get(map, "flex-direction");
            if (Wins(direction, flow) && !Is(Lower(direction.Text), @"^(?:row|initial|unset)$")) return direction;
            Value wrap = Get(map, "flex-wrap");
            if (Wins(wrap, flow) && !Is(Lower(wrap.Text), @"^(?:nowrap|initial|unset)$")) return wrap;
            foreach (string key in new string[] { "justify-content", "direction", "writing-mode" })
            {
                Value value = Get(map, key);
                if (value == null) continue;
                string text = Lower(value.Text);
                if (key == "justify-content" && !Is(text, @"^(?:normal|start|flex-start|initial|unset)$")) return value;
                if (key == "direction" && !Is(text, @"^(?:ltr|initial)$")) return value;
                if (key == "writing-mode" && !Is(text, @"^(?:horizontal-tb|initial)$")) return value;
            }
            Value gap = Later(Get(map, "column-gap"), Get(map, "gap"));
            if (gap != null)
            {
                string[] parts = Regex.Split(Lower(gap.Text), @"\s+");
                if (parts.Length > (gap.Name == "gap" ? 2 : 1)) return gap;
                string gapText = parts[parts.Length - 1];
                if (gapText != "normal" && double.IsNaN(Size(gapText, viewport, viewport, parent.RootFontPixels))) return gap;
            }
            return null;
        }
        static void PrepareFlex(Context context, int count, int viewport)
        {
            context.UncertainFlex.Clear();
            for (int i = 0; i < count; i++)
            {
                Node item = context.Nodes[i], parent = item.Parent;
                if (!IsFlex(parent) || context.UncertainFlex.ContainsKey(parent)) continue;
                string position = Read(item.Values, "position");
                if (position == "fixed" || position == "absolute" || Read(item.Values, "display") == "none" || item.HiddenInput || (item.HiddenAttribute && Read(item.Values, "display") == "")) continue;
                Value risk = FlexContainerRisk(parent, viewport);
                if (risk == null && (item.LayoutUnknown || Read(item.Values, "visibility") == "hidden")) risk = Get(item.Values, "visibility") ?? Get(parent.Values, "display");
                if (risk == null) risk = FlexItemRisk(item, viewport);
                if (risk == null) continue;
                context.UncertainFlex[parent] = risk;
                if (!Hidden(parent))
                    Add(context, parent, risk, 1, "LAYOUT_UNRESOLVED", T("布局", "Layout"), T("弹性排列需要实际复核", "Flex layout needs rendered review"), T("伸缩、基准尺寸、排序或容器条件可能改变同组元素的位置。", "Sizing, basis, order or container conditions may change sibling positions."), T("在对应视口核对弹性元素的实际宽度、排列顺序、间距和滚动范围。", "Check computed flex item widths, ordering, gaps and scrolling at the indicated viewport."), viewport);
            }
        }
        static double Channel(byte value) { double n = value / 255.0; return n <= 0.04045 ? n / 12.92 : Math.Pow((n + 0.055) / 1.055, 2.4); }
        static double Light(Color color) { return 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B); }
        static void Contrast(Context context, Node node, int width)
        {
            Dictionary<string, Value> map = node.Values; Value foreground = Get(map, "color"), background = null;
            bool uncertain = node.ColorUnknown || double.IsNaN(node.FontPixels), styled = foreground != null || node.ColorUnknown; int depth = 0;
            for (Node p = node; p != null && depth++ < 64; p = p.Parent)
            {
                string opacity = Read(p.Values, "opacity");
                if (opacity.Length > 0 && !Is(opacity, @"^(?:1(?:\.0+)?|100%)$")) uncertain = true;
                if (background != null) continue;
                Value shorthand = Get(p.Values, "background"), image = Later(Get(p.Values, "background-image"), shorthand), color = Later(Get(p.Values, "background-color"), shorthand);
                if (image != null)
                {
                    styled = true;
                    if (image.Name == "background-image" ? Lower(image.Text) != "none" : HasImage(image.Text) || image.Text.IndexOf("var(", StringComparison.OrdinalIgnoreCase) >= 0) uncertain = true;
                }
                if (color == null) continue;
                styled = true; string s = Lower(color.Text);
                if (s == "transparent" || s == "none" || s == "initial" || s == "unset" || Transparent(s)) continue;
                background = color;
            }
            if (!styled) return;
            string key = node.At + "|" + (foreground == null ? "-" : foreground.At + "/" + foreground.Text) + "|" + (background == null ? "-" : background.At + "/" + background.Text) + "|" + node.FontPixels.ToString("R", CultureInfo.InvariantCulture) + "|" + Read(map, "font-weight");
            Color front, back;
            if (uncertain || foreground == null || background == null || !ReviewPrecision.ColorValue(foreground.Text, out front) || !ReviewPrecision.ColorValue(background.Text, out back))
            {
                if (context.Unresolved.Add(key)) context.Result.SkippedContrast++;
                return;
            }
            if (context.Measured.Add(key)) context.Result.ContrastChecks++;
            double a = Light(front), b = Light(back), ratio = (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
            double font = node.FontPixels, weight;
            bool bold = Read(map, "font-weight") == "bold" || (double.TryParse(Read(map, "font-weight"), NumberStyles.Float, CultureInfo.InvariantCulture, out weight) && weight >= 700);
            double target = font >= 24 || (bold && font >= 18.6667) ? 3 : 4.5;
            if (ratio < target) Add(context, node, foreground, 0, "CONTRAST", T("无障碍", "Accessibility"), T("文字对比度不足", "Insufficient text contrast"), ratio.ToString("0.00", CultureInfo.InvariantCulture) + ":1", T("调整文字或背景颜色，目标至少为 ", "Adjust text or background color to reach at least ") + Number(target) + T(":1。请复核实际显示。", ":1. Verify rendered output."), width);
        }
        static void LayoutNotice(Context context, Node node, Value origin, int width)
        {
            Add(context, node, origin, 1, "LAYOUT_UNRESOLVED", T("布局", "Layout"), T("布局需要实际复核", "Layout needs rendered review"), T("无法可靠确定元素位置或尺寸。", "Element position or dimensions are uncertain."), ReviewPrecision.LayoutAdvice(), width);
        }
        static string OverflowAxis(Node node, bool horizontal, int depth)
        {
            if (node == null) return "visible";
            if (depth > 64) return "?";
            Dictionary<string, Value> map = node.Values;
            Value shorthand = Get(map, "overflow");
            Value specific = Get(map, horizontal ? "overflow-x" : "overflow-y");
            Value winner = Later(specific, shorthand);
            if (winner == null) return "visible";
            string[] parts = Regex.Split(Lower(winner.Text), @"\s+");
            if (parts.Length > (winner.Name == "overflow" ? 2 : 1)) return "?";
            if (parts.Length == 1)
            {
                if (parts[0] == "inherit") return OverflowAxis(node.Parent, horizontal, depth + 1);
                if (parts[0] == "initial" || parts[0] == "unset") return "visible";
            }
            foreach (string part in parts)
                if (!Is(part, @"^(visible|auto|hidden|clip|scroll|overlay)$")) return "?";
            return horizontal || parts.Length == 1 ? parts[0] : parts[1];
        }
        static void TextClip(Context context, Node node, int width, double inner, double h, double vertical, bool borderBox, Value heightOrigin)
        {
            Dictionary<string, Value> map = node.Values;
            if (node.Text.Trim().Length == 0 || inner <= 0 || inner > 100000 || node.VisibilityUnknown || node.FontUnknown || InvisiblePaint(node)) return;
            string overflowX = OverflowAxis(node, true, 0), overflowY = OverflowAxis(node, false, 0);
            if (overflowX == "?" || overflowY == "?")
            {
                Value specific = Get(map, overflowX == "?" ? "overflow-x" : "overflow-y");
                LayoutNotice(context, node, Later(specific, Get(map, "overflow")), width);
                return;
            }
            bool clipX = overflowX == "hidden" || overflowX == "clip";
            bool clipY = overflowY == "hidden" || overflowY == "clip";
            if (!clipX && !clipY) return;
            double font = node.FontPixels;
            if (double.IsNaN(font) || font < 1 || font > 200) return;
            string lineText = Read(map, "line-height");
            double line = Dimension(lineText, font, width, node), unit;
            if (double.IsNaN(line) && double.TryParse(lineText, NumberStyles.Float, CultureInfo.InvariantCulture, out unit) && !double.IsInfinity(unit) && unit >= 0) line = unit * font;
            if (double.IsNaN(line) && lineText != "" && lineText != "normal" && lineText != "initial" && clipY && !double.IsNaN(h))
            {
                LayoutNotice(context, node, Get(map, "line-height"), width);
                clipY = false;
            }
            if (double.IsNaN(line) || line < 0) line = font * 1.2;
            string white = Read(map, "white-space");
            bool nowrap = white == "nowrap" || white == "pre";
            bool preserveLines = white == "pre" || white == "pre-wrap" || white == "pre-line" || white == "break-spaces" || (node.Tag == "textarea" && white == "");
            string content = node.Text.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = preserveLines ? content.Split('\n') : new string[] { Regex.Replace(content.Trim(), @"\s+", " ") };
            double rows = 0, longest = 0;
            foreach (string segment in lines)
            {
                double estimated = 0;
                foreach (char c in segment) estimated += c >= 0x2e80 ? font : char.IsWhiteSpace(c) ? font * 0.3 : font * 0.52;
                longest = Math.Max(longest, estimated);
                rows += nowrap ? 1 : Math.Max(1, Math.Ceiling(estimated / inner));
            }
            double available = Math.Max(0, h - (borderBox ? vertical : 0));
            bool verticalClip = clipY && !double.IsNaN(h) && rows * line > available + 1;
            bool horizontalClip = clipX && nowrap && longest > inner + 1;
            if (verticalClip || horizontalClip)
            {
                Value origin = verticalClip ? heightOrigin : Get(map, "width");
                if (origin == null) origin = Later(Get(map, verticalClip ? "overflow-y" : "overflow-x"), Get(map, "overflow"));
                Add(context, node, origin, 1, "TEXT_CLIP", T("布局", "Layout"), T("文字可能被截断", "Text may be clipped"), T("估算行数 ", "Estimated lines ") + Number(rows), T("用实际字体、长文本和放大字号复核，必要时允许换行或使用最小高度。", "Verify actual fonts, long text and zoom. Allow wrapping or use min-height where appropriate."), width);
            }
        }
        static void Layout(Context context, Node node, int width, int height, Dictionary<Node, Box> boxes, List<Box> fixedBoxes, Dictionary<Node, double> cursors)
        {
            Dictionary<string, Value> map = node.Values;
            double root = node.RootFontPixels;
            string position = Read(map, "position"); bool fixedBox = position == "fixed";
            Box parent = null;
            if (!fixedBox && node.Parent != null) boxes.TryGetValue(node.Parent, out parent);
            double basis = parent == null ? width : parent.Width;
            double parentLeft = parent == null ? 0 : parent.Left;
            Value origin = Get(map, "width") ?? Get(map, "min-width") ?? Get(map, "height") ?? Get(map, "max-height") ?? Get(map, "position");
            bool uncertain = node.LayoutUnknown || (parent != null && !parent.Known) || (Read(map, "transform") != "" && Read(map, "transform") != "none") || position == "absolute" || position == "sticky";
            string parentDisplay = node.Parent == null ? "" : Read(node.Parent.Values, "display");
            bool flex = !fixedBox && position != "absolute" && IsFlex(node.Parent);
            if (flex && context.UncertainFlex.ContainsKey(node.Parent))
            {
                boxes[node] = new Box { Left = parentLeft, Width = basis, Known = false };
                return;
            }
            if (!fixedBox && (parentDisplay == "grid" || parentDisplay == "inline-grid")) uncertain = true;
            double pl = Side(map, "padding", 3, basis, width, root), pr = Side(map, "padding", 1, basis, width, root), pt = Side(map, "padding", 0, basis, width, root), pb = Side(map, "padding", 2, basis, width, root);
            double bl = Border(map, 3, width, root), br = Border(map, 1, width, root), bt = Border(map, 0, width, root), bb = Border(map, 2, width, root);
            double ml = Side(map, "margin", 3, basis, width, root), mr = Side(map, "margin", 1, basis, width, root);
            bool autoLeft = SideText(map, "margin", 3) == "auto", autoRight = SideText(map, "margin", 1) == "auto";
            if (autoLeft) ml = 0; if (autoRight) mr = 0;
            double extra = pl + pr + bl + br, vertical = pt + pb + bt + bb;
            double w = Dimension(Read(map, "width"), basis, width, node);
            double min = Dimension(Read(map, "min-width"), basis, width, node), max = Dimension(Read(map, "max-width"), basis, width, node);
            HeightRange range = HeightsFor(context, node, width, fixedBox ? height : double.NaN);
            double h = range.Fixed;
            bool explicitWidth = !double.IsNaN(w) || !double.IsNaN(min), borderBox = Read(map, "box-sizing") == "border-box";
            if (double.IsNaN(extra + ml + mr + vertical) || double.IsNaN(basis)) uncertain = true;
            if (Read(map, "width") != "" && Read(map, "width") != "auto" && double.IsNaN(w)) uncertain = true;
            if (Read(map, "max-width") != "" && Read(map, "max-width") != "none" && double.IsNaN(max)) uncertain = true;
            if (Read(map, "min-width") != "" && Read(map, "min-width") != "auto" && double.IsNaN(min)) uncertain = true;
            if (double.IsNaN(root))
            {
                if (uncertain && origin == null)
                {
                    foreach (KeyValuePair<string, Value> pair in map)
                    {
                        if (Is(pair.Key, @"^(?:padding|margin|border)(?:-|$)|^max-width$") && Is(pair.Value.Text, @"[0-9]rem\b")) { origin = pair.Value; break; }
                    }
                }
            }
            if (double.IsNaN(w)) w = Math.Max(0, basis - ml - mr - (borderBox ? 0 : extra));
            if (!double.IsNaN(max)) w = Math.Min(w, max);
            if (!double.IsNaN(min)) w = Math.Max(w, min);
            double outer = borderBox ? Math.Max(w, extra) : w + extra, inner = Math.Max(0, outer - extra);
            if (autoLeft) ml = Math.Max(0, basis - outer - mr) / (autoRight ? 2 : 1);
            double x = parentLeft + ml;
            double left = Size(Read(map, "left"), basis, width, root), right = Size(Read(map, "right"), basis, width, root);
            if ((fixedBox || position == "relative") && (UnknownRem(Read(map, "left"), root) || (double.IsNaN(left) && UnknownRem(Read(map, "right"), root))))
            {
                uncertain = true;
                origin = UnknownRem(Read(map, "left"), root) ? Get(map, "left") : Get(map, "right");
            }
            if (fixedBox)
            {
                if (!double.IsNaN(left)) x = left + ml;
                else if (!double.IsNaN(right)) x = width - right - mr - outer;
                else uncertain = true;
                if (!explicitWidth && !double.IsNaN(left) && !double.IsNaN(right))
                {
                    outer = Math.Max(0, width - left - right - ml - mr); inner = Math.Max(0, outer - extra); explicitWidth = true;
                }
                else if (!explicitWidth) uncertain = true;
            }
            else if (position == "relative")
            {
                if (!double.IsNaN(left)) x += left; else if (!double.IsNaN(right)) x -= right;
            }
            if (flex)
            {
                double cursor; if (!cursors.TryGetValue(node.Parent, out cursor)) cursor = 0;
                Value gapValue = Later(Get(node.Parent.Values, "column-gap"), Get(node.Parent.Values, "gap"));
                string gapText = gapValue == null ? "" : Lower(gapValue.Text);
                if (gapValue != null && gapValue.Name == "gap") { string[] parts = Regex.Split(gapText, @"\s+"); gapText = parts[parts.Length - 1]; }
                double gapSize = gapText == "" || gapText == "normal" ? 0 : Size(gapText, basis, width, node.Parent.RootFontPixels);
                if (!explicitWidth || double.IsNaN(gapSize) || double.IsNaN(cursor)) uncertain = true;
                x += cursor; cursors[node.Parent] = cursor + ml + outer + mr + gapSize;
            }
            boxes[node] = new Box { Left = x + bl + pl, Width = inner, Known = !uncertain };
            if (uncertain)
            {
                if (!node.LayoutUnknown && (origin != null || flex || parentDisplay == "grid" || Get(map, "transform") != null)) LayoutNotice(context, node, origin, width);
                return;
            }
            if (!explicitWidth && double.IsNaN(range.Ceiling) && double.IsNaN(max) && !fixedBox) return;
            if (!context.Estimated.Contains(node.At) && context.Estimated.Count >= 500) { context.Limited = true; return; }
            context.Estimated.Add(node.At);
            CheckTarget(context, node, width, basis, extra, vertical, borderBox, range);
            if (explicitWidth && outer > 0 && (outer + x > width + 0.5 || x < -0.5))
                Add(context, node, origin, 1, "VIEWPORT", T("布局", "Layout"), T("元素可能超出视口", "Element may exceed the viewport"), Number(x) + " + " + Number(outer) + " px", T("核对容器偏移、外边距、边框和实际滚动范围。", "Check container offsets, margins, borders and actual scrolling."), width);
            if (fixedBox && explicitWidth && !double.IsNaN(h) && h > 0 && outer > 0)
            {
                double top = Size(Read(map, "top"), height, width, root), bottom = Size(Read(map, "bottom"), height, width, root);
                double mt = Side(map, "margin", 0, basis, width, root), mb = Side(map, "margin", 2, basis, width, root);
                double outerHeight = borderBox ? Math.Max(h, vertical) : h + vertical;
                double y = !double.IsNaN(top) ? top + mt : height - bottom - outerHeight - mb;
                if (UnknownRem(Read(map, "top"), root)) y = double.NaN;
                if (double.IsNaN(y)) LayoutNotice(context, node, Get(map, "position"), width);
                else
                {
                    Box box = new Box { Left = x, Top = y, Width = outer, Height = outerHeight, Known = true };
                    foreach (Box other in fixedBoxes)
                    {
                        if (box.Left < other.Left + other.Width && other.Left < box.Left + box.Width && box.Top < other.Top + other.Height && other.Top < box.Top + box.Height)
                        {
                            Add(context, node, Get(map, "left") ?? Get(map, "right") ?? origin, 1, "FIXED_OVERLAP", T("布局", "Layout"), T("固定元素可能重叠", "Fixed elements may overlap"), T("估算视口 ", "Estimated viewport ") + width + " × " + height, T("检查层级和操作区域，确认重叠是否符合预期。", "Check stacking and interactive areas. Verify whether overlap is intentional."), width); break;
                        }
                    }
                    fixedBoxes.Add(box);
                }
            }
            TextClip(context, node, width, inner, range.Ceiling, vertical, borderBox, range.Origin);
        }
        internal static Action Prepare(string source, AuditResult result, out bool hasElements)
        {
            Context context = new Context { Source = source, Result = result }; ParsePage(context);
            hasElements = false;
            foreach (Node candidate in context.Nodes)
            {
                if (!Is(candidate.Tag, @"^(head|link|meta|base|html|script|style|title)$")) { hasElements = true; break; }
            }
            // Decide before collecting declarations. Truncated reports cannot undo old totals.
            bool page = hasElements;
            return delegate { Evaluate(context, page); };
        }

        static void Evaluate(Context context, bool hasElements)
        {
            AuditResult result = context.Result;
            string source = context.Source;
            for (int screen = 0; screen < Screens.Length; screen++)
            {
                int width = Screens[screen]; Dictionary<string, Value> roots = new Dictionary<string, Value>(StringComparer.Ordinal);
                foreach (Style style in context.Styles)
                {
                    if (style.Unknown || width < style.Min || width > style.Max) continue;
                    if (style.Selector != ":root" && !string.Equals(style.Selector, "html", StringComparison.OrdinalIgnoreCase)) continue;
                    foreach (Value original in style.Values) { Value value = original.Copy(original.Text); value.Rank = style.Rank; Put(roots, value); }
                }
                double rootSize = RootSize(roots, width);
                Dictionary<Node, Box> boxes = new Dictionary<Node, Box>(); List<Box> fixedBoxes = new List<Box>(); Dictionary<Node, double> cursors = new Dictionary<Node, double>();
                int computed = 0;
                foreach (Node node in context.Nodes)
                {
                    if (context.Budget <= 0) { context.Limited = true; break; }
                    node.Values = Compute(context, node, width, roots, rootSize);
                    if (context.Budget < 0) { context.Limited = true; break; }
                    computed++;
                }
                PrepareFlex(context, computed, width);
                for (int index = 0; index < computed; index++)
                {
                    Node node = context.Nodes[index];
                    if (Hidden(node) || Is(node.Tag, @"^(head|link|meta|base|script|style|title)$")) continue;
                    if (node.Text.Trim().Length > 0 || Is(node.Tag, @"^(input|button|select|textarea|option)$"))
                    {
                        Contrast(context, node, width);
                        if (hasElements) CheckTextSize(context, node, width);
                    }
                    if (computed < context.Nodes.Count && IsFlex(node.Parent) && Read(node.Values, "position") != "fixed")
                    {
                        boxes[node] = new Box { Known = false };
                        continue;
                    }
                    Layout(context, node, width, Heights[screen], boxes, fixedBoxes, cursors);
                }
                if (computed < context.Nodes.Count) break;
            }
            result.EstimatedElements += context.Estimated.Count;
            foreach (KeyValuePair<string, Finding> pair in context.Findings)
            {
                List<string> labels = new List<string>(); foreach (int width in context.Widths[pair.Key]) labels.Add(width.ToString(CultureInfo.InvariantCulture));
                if (labels.Count > 0) pair.Value.Evidence += " / " + string.Join(" / ", labels.ToArray()) + " px";
                result.Add(pair.Value);
            }
            if (context.Limited) result.Add(new Finding { Level = 1, Code = "VIEWPORT_LIMIT", Position = 0, Length = Math.Min(1, source.Length), Line = 1, Category = T("布局", "Layout"), Title = T("页面估算达到上限", "Page estimate limit reached"), Evidence = T("部分元素或样式未参与估算。", "Some elements or styles were excluded from estimates."), Advice = T("请分段检查并复核实际页面。", "Review smaller sections and verify the rendered page.") });
        }
    }
}

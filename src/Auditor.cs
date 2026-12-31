using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace JixiangReview
{
    sealed class Auditor
    {
        sealed class Token
        {
            public string Name, Value;
            public int At, Length;
            public bool Important;
            public Token With(string value) { return new Token { Name = Name, Value = value, At = At, Length = Length, Important = Important }; }
        }
        sealed class Rule
        {
            public string Selector, Scope, Conditions;
            public Rule Parent;
            public bool Reduced;
            public Dictionary<string, Token> Values = new Dictionary<string, Token>(StringComparer.Ordinal);
        }
        sealed class Frame
        {
            public Rule Rule;
            public string Scope, Conditions;
            public int Open;
            public bool Reduced;
        }
        string source, clean;
        AuditResult result;
        List<int> lines;
        List<Rule> ordered;
        Dictionary<string, Rule> rules;
        Dictionary<string, Token> radii, sizes, colors, spacing;
        Token gradient, shadow, card, heading, body;
        int gradients, shadows, cards, serial;
        bool html, pageElements;
        Dictionary<string, List<Rule>> bySelector;
        HashSet<int> reportedCycles;
        static string T(string zh, string en) { return Lang.T(zh, en); }
        static bool Is(string text, string pattern) { return Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); }
        static string Lower(string value) { return value.ToLowerInvariant(); }
        static string Num(double value) { return value.ToString("0.##", CultureInfo.InvariantCulture); }
        static Token Get(Dictionary<string, Token> map, string key) { Token t; return map.TryGetValue(key, out t) ? t : null; }
        static bool Wins(Token newer, Token older) { return newer != null && (older == null || (newer.Important != older.Important ? newer.Important : newer.At >= older.At)); }
        static void Put(Dictionary<string, Token> map, Token token) { if (Wins(token, Get(map, token.Name))) map[token.Name] = token; }
        public AuditResult Run(string text)
        {
            result = new AuditResult(); result.Documents = 1; source = text ?? "";
            if (source.Length > 200000) { result.Error = T("内容超过 200,000 个字符，请分段检查。", "Input exceeds 200,000 characters. Review smaller sections."); return result; }
            if (string.IsNullOrWhiteSpace(source)) { result.Error = T("请先粘贴 CSS 或包含样式的 HTML。", "Paste CSS or HTML containing styles first."); return result; }
            lines = new List<int>(); lines.Add(0);
            for (int i = 0; i < source.Length; i++) if (source[i] == '\n' || (source[i] == '\r' && (i + 1 == source.Length || source[i + 1] != '\n'))) lines.Add(i + 1);
            ordered = new List<Rule>(); rules = new Dictionary<string, Rule>(StringComparer.Ordinal); bySelector = new Dictionary<string, List<Rule>>(StringComparer.Ordinal);
            reportedCycles = new HashSet<int>();
            radii = new Dictionary<string, Token>(); sizes = new Dictionary<string, Token>(); colors = new Dictionary<string, Token>(); spacing = new Dictionary<string, Token>();
            gradients = shadows = cards = serial = 0; gradient = shadow = card = heading = body = null; clean = source; pageElements = false;
            html = Is(source, @"^\s*(?:<!doctype\b|<!--|<[a-z][a-z0-9:-]*[\s/>])") || Is(source, @"<style\b[^>]*>");
            Action evaluate = html ? PageCascade.Prepare(source, result, out pageElements) : null;
            if (html) ParseHtml(); else { clean = MaskCss(source, 0); Parse(0, clean.Length, "", null); }
            if (result.Error != null) return result;
            foreach (Rule r in ordered)
            {
                if (r.Scope == "inline") continue;
                foreach (string s in Selectors(r.Selector))
                {
                    List<Rule> list; if (!bySelector.TryGetValue(s, out list)) { list = new List<Rule>(); bySelector[s] = list; } list.Add(r);
                }
            }
            foreach (Rule rule in ordered) if (rule.Values.Count > 0) Check(rule);
            if (evaluate != null) evaluate();
            if (result.Declarations == 0 && result.Items.Count == 0 && !html) { result.Error = T("未识别到样式。请粘贴 CSS 规则、样式声明或含 style 的 HTML。", "No styles recognized. Paste CSS rules, declarations or HTML with styles."); return result; }
            if (html && result.Declarations == 0 && result.Items.Count == 0 && !pageElements && !Is(source, @"<(?:html|body|main|div|button|img|p|form|h[1-6]|link|section|article)\b")) { result.Error = T("未识别到可检查的页面内容。", "No reviewable page content was recognized."); return result; }
            Aggregate(radii, 5, "RADII", T("圆角规格过多", "Too many corner radii"), T("将常用圆角统一为 2 至 3 档，保留必要的圆形控件。", "Use two or three common radii and keep circular controls where needed."));
            Aggregate(sizes, 8, "TYPE_SCALE", T("字号层级过多", "Too many font sizes"), T("按标题、正文和辅助信息建立字号层级。", "Define a scale for headings, body text and supporting labels."));
            Aggregate(colors, 13, "PALETTE", T("固定颜色较分散", "Many hard-coded colors"), T("合并近似颜色，统一文字、背景、边框和状态色。", "Consolidate similar text, surface, border and state colors."));
            Aggregate(spacing, 9, "SPACE_SCALE", T("间距取值较分散", "Inconsistent spacing scale"), T("核对相邻区域的留白，合并用途相同且只差少量像素的间距。", "Compare whitespace across adjacent sections and consolidate near-identical spacing values."));
            if (gradients >= 3) Add(1, gradient, "GRADIENTS", T("视觉", "Visual"), T("渐变重复出现", "Repeated gradients"), gradients + T(" 处渐变背景", " gradient backgrounds"), T("保留需要强调的渐变，其余区域尝试纯色。", "Reserve gradients for emphasis and use solid surfaces elsewhere."));
            if (shadows >= 5) Add(1, shadow, "SHADOWS", T("视觉", "Visual"), T("阴影使用频繁", "Frequent shadows"), shadows + T(" 处阴影", " shadows"), T("用阴影表现层级，普通分组优先使用间距或细边框。", "Use shadows for elevation and spacing or subtle borders for ordinary groups."));
            if (cards >= 3) Add(1, card, "CARDS", T("布局", "Layout"), T("重复使用卡片装饰", "Repeated card styling"), cards + T(" 组圆角、底色与阴影组合", " radius, background and shadow combinations"), T("检查每段内容是否需要独立卡片，尝试用对齐和留白分组。", "Check whether each section needs a card. Try grouping with alignment and whitespace."));
            if (heading != null && body != null && Px(heading) > 0 && Px(body) > 0 && Px(heading) <= Px(body)) Add(1, heading, "HIERARCHY", T("排版", "Typography"), T("主标题字号未突出", "Heading size lacks distinction"), heading.Value + " / " + body.Value, T("核对主标题与正文的视觉层级，结合字重和留白区分。", "Verify heading hierarchy against body text using size, weight and spacing."));
            result.Sort(); return result;
        }
        static IEnumerable<string> Selectors(string selector)
        {
            int start = 0, depth = 0; char quote = '\0';
            for (int i = 0; i <= selector.Length; i++)
            {
                char c = i == selector.Length ? ',' : selector[i];
                if (quote != '\0') { if (c == '\\') i++; else if (c == quote) quote = '\0'; continue; }
                if (c == '\'' || c == '"') { quote = c; continue; }
                if (c == '(' || c == '[') depth++;
                else if (c == ')' || c == ']') depth = Math.Max(0, depth - 1);
                else if (c == ',' && depth == 0) { string part = selector.Substring(start, i - start).Trim(); if (part.Length > 0) yield return part; start = i + 1; }
            }
        }
        string MaskCss(string input, int offset)
        {
            char[] chars = input.ToCharArray(); char quote = '\0'; int comment = -1;
            for (int i = 0; i < chars.Length; i++)
            {
                char c = chars[i];
                if (comment >= 0)
                {
                    if (c == '*' && i + 1 < chars.Length && chars[i + 1] == '/') { chars[i] = chars[i + 1] = ' '; i++; comment = -1; }
                    else if (c != '\r' && c != '\n') chars[i] = ' ';
                }
                else if (quote != '\0') { if (c == '\\') i++; else if (c == quote) quote = '\0'; }
                else if (c == '\'' || c == '"') quote = c;
                else if (c == '/' && i + 1 < chars.Length && chars[i + 1] == '*') { comment = i; chars[i] = chars[i + 1] = ' '; i++; }
            }
            if (comment >= 0) Syntax(offset + comment, 2, "COMMENT", T("注释未闭合", "Unclosed comment"), T("补上注释结束符 */。", "Close the comment with */."));
            return new string(chars);
        }
        static int TagEnd(string text, int start)
        {
            char quote = '\0';
            for (int i = start + 1; i < text.Length; i++)
            {
                char c = text[i]; if (quote != '\0') { if (c == quote) quote = '\0'; }
                else if (c == '\'' || c == '"') quote = c; else if (c == '>') return i;
            }
            return -1;
        }
        void ParseHtml()
        {
            char[] masked = source.ToCharArray(); List<int[]> sections = new List<int[]>(); List<Rule> inline = new List<Rule>(); Stack<Rule> parents = new Stack<Rule>(); int cursor = 0;
            while (cursor < source.Length)
            {
                int start = source.IndexOf('<', cursor); if (start < 0) break;
                if (start + 4 <= source.Length && source.Substring(start, 4) == "<!--") { int close = source.IndexOf("-->", start + 4, StringComparison.Ordinal); cursor = close < 0 ? source.Length : close + 3; continue; }
                int end = TagEnd(source, start); if (end < 0) { Syntax(start, 1, "TAG", T("标签未闭合", "Unclosed tag"), T("检查引号和标签结束符。", "Check quotes and the closing angle bracket.")); break; }
                string tag = source.Substring(start, end - start + 1); cursor = end + 1;
                Match match = Regex.Match(tag, @"^<\s*(/?)\s*([a-zA-Z][a-zA-Z0-9:-]*)"); if (!match.Success) continue;
                string name = Lower(match.Groups[2].Value);
                if (match.Groups[1].Length > 0) { if (parents.Count > 0 && parents.Peek().Selector == name) parents.Pop(); continue; }
                if (name == "style" || name == "script" || name == "textarea" || name == "title")
                {
                    int close = source.IndexOf("</" + name, cursor, StringComparison.OrdinalIgnoreCase);
                    if (close < 0) { Syntax(start, tag.Length, "TAG", T("标签未闭合", "Unclosed tag"), T("补上对应的结束标签。", "Add the matching closing tag.")); close = source.Length; }
                    if (name == "style") { sections.Add(new int[] { cursor, close - cursor }); inline.Add(null); }
                    int finish = close == source.Length ? -1 : source.IndexOf('>', close); cursor = finish < 0 ? source.Length : finish + 1; continue;
                }
                Rule parent = parents.Count == 0 ? null : parents.Peek(); Rule element = new Rule { Selector = name, Scope = "inline", Parent = parent, Conditions = "" };
                Dictionary<string, Group> attrs = new Dictionary<string, Group>(StringComparer.OrdinalIgnoreCase);
                foreach (Match attr in Regex.Matches(tag.Substring(match.Length), @"([^\s=/>]+)(?:\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+)))?"))
                {
                    Group value = attr.Groups[2].Success ? attr.Groups[2] : attr.Groups[3].Success ? attr.Groups[3] : attr.Groups[4];
                    if (!attrs.ContainsKey(attr.Groups[1].Value)) attrs[attr.Groups[1].Value] = value;
                }
                Group style;
                if (attrs.TryGetValue("style", out style) && style.Success) { sections.Add(new int[] { start + match.Length + style.Index, style.Length }); inline.Add(element); }
                if (name == "img" && !attrs.ContainsKey("alt")) At(0, start, tag.Length, "ALT", T("无障碍", "Accessibility"), T("图片缺少替代文本", "Image missing alternative text"), "<img>", T("为信息图片填写 alt，纯装饰图片使用空 alt。", "Provide meaningful alt text, or empty alt for decorative images."));
                if (name == "button")
                {
                    int next = cursor; while (next < source.Length && char.IsWhiteSpace(source[next])) next++;
                    Group label, labelled; bool named = (attrs.TryGetValue("aria-label", out label) && !string.IsNullOrWhiteSpace(label.Value)) || (attrs.TryGetValue("aria-labelledby", out labelled) && !string.IsNullOrWhiteSpace(labelled.Value));
                    if (!named && next + 8 <= source.Length && string.Compare(source, next, "</button", 0, 8, StringComparison.OrdinalIgnoreCase) == 0) At(0, start, tag.Length, "BUTTON_NAME", T("无障碍", "Accessibility"), T("空按钮缺少名称", "Empty button has no name"), "<button>", T("添加按钮文字或可访问名称，说明操作结果。", "Add button text or an accessible name describing the action."));
                }
                if (!tag.EndsWith("/>", StringComparison.Ordinal) && !Is(name, @"^(area|base|br|col|embed|hr|img|input|link|meta|param|source|track|wbr)$")) parents.Push(element);
            }
            for (int i = 0; i < sections.Count; i++) { int[] s = sections[i]; string part = MaskCss(source.Substring(s[0], s[1]), s[0]); part.CopyTo(0, masked, s[0], s[1]); }
            clean = new string(masked);
            for (int i = 0; i < sections.Count; i++) { int[] s = sections[i]; if (inline[i] != null) ordered.Add(inline[i]); Parse(s[0], s[1], "", inline[i]); if (result.Error != null) return; }
        }
        Rule RuleFor(string selector, string scope, Rule parent)
        {
            string key = scope + "\u001f" + selector; Rule rule;
            if (!rules.TryGetValue(key, out rule)) { rule = new Rule { Selector = selector, Scope = scope, Parent = parent, Conditions = "" }; rules[key] = rule; ordered.Add(rule); }
            return rule;
        }
        void Parse(int start, int length, string scope, Rule initial)
        {
            int end = start + length, begin = start, parens = 0, bracket = 0, quoteAt = -1; char quote = '\0';
            Stack<Frame> stack = new Stack<Frame>(); Frame frame = new Frame { Rule = initial, Scope = scope, Open = -1, Conditions = "" };
            if (initial == null && clean.IndexOf('{', start, length) < 0) frame.Rule = RuleFor("#declarations-" + (++serial), scope, null);
            HashSet<Rule> counted = new HashSet<Rule>();
            for (int i = start; i <= end; i++)
            {
                char c = i == end ? ';' : clean[i];
                if (quote != '\0') { if (c == '\\' && i < end) i++; else if (c == quote) quote = '\0'; continue; }
                if (c == '\'' || c == '"') { quote = c; quoteAt = i; continue; }
                if (c == '\\' && i < end) { i++; continue; }
                if (c == '(') { parens++; continue; }
                if (c == ')') { if (parens == 0) Syntax(i, 1, "PAREN", T("多余的右括号", "Unexpected closing parenthesis"), T("检查函数括号。", "Check function parentheses.")); else parens--; continue; }
                if (c == '[') { bracket++; continue; }
                if (c == ']') { if (bracket == 0) Syntax(i, 1, "GROUP", T("多余的右方括号", "Unexpected closing bracket"), T("检查方括号配对。", "Check bracket pairs.")); else bracket--; continue; }
                if (parens > 0 || bracket > 0) continue;
                if (c == '{')
                {
                    string selector = clean.Substring(begin, i - begin).Trim();
                    if (stack.Count >= 64 || selector.Length > 4096) { result.Error = T("样式嵌套过深或选择器过长，请分段检查。", "Nesting is too deep or a selector is too long. Review smaller sections."); return; }
                    stack.Push(frame); Frame next = new Frame { Open = i, Scope = frame.Scope, Reduced = frame.Reduced, Conditions = frame.Conditions };
                    if (selector.StartsWith("@", StringComparison.Ordinal) && !Is(selector, @"^@(font-face|page|property)\b"))
                    {
                        next.Scope = "scope-" + (++serial);
                        if (Is(selector, @"^@media\s*(?:all\s+and\s*)?\(\s*prefers-reduced-motion\s*:\s*reduce\s*\)\s*$")) next.Reduced = true;
                        else if (!Is(selector, @"^@media\s+all\s*$")) next.Conditions = frame.Conditions + "|" + Regex.Replace(Lower(selector), @"\s+", "");
                        if (frame.Rule != null) next.Rule = RuleFor(frame.Rule.Selector, next.Scope, frame.Rule);
                    }
                    else
                    {
                        if (frame.Rule != null)
                        {
                            string parent = frame.Rule.Selector;
                            if (selector.IndexOf('&') >= 0 && selector.Length * (long)Math.Max(1, parent.Length) <= 16384) selector = selector.Replace("&", parent); else selector = parent + " " + selector;
                        }
                        if (selector.Length > 8192) { result.Error = T("嵌套选择器过长，请分段检查。", "Nested selector is too long. Review smaller sections."); return; }
                        next.Rule = RuleFor(selector, next.Scope, frame.Rule);
                    }
                    if (next.Rule != null) { next.Rule.Reduced = next.Reduced; next.Rule.Conditions = next.Conditions; }
                    frame = next; begin = i + 1;
                }
                else if (c == ';' || c == '}')
                {
                    if (frame.Rule != null && i > begin && Declaration(frame.Rule, begin, i - begin) && counted.Add(frame.Rule)) result.Blocks++;
                    if (c == '}') { if (stack.Count == 0) Syntax(i, 1, "BRACE_CLOSE", T("多余的右花括号", "Unexpected closing brace"), T("检查相邻规则的花括号配对。", "Check braces around adjacent rules.")); else frame = stack.Pop(); }
                    begin = i + 1;
                }
            }
            if (quote != '\0') Syntax(quoteAt, 1, "QUOTE", T("字符串未闭合", "Unclosed string"), T("补上对应的引号。", "Add the matching quote."));
            if (parens > 0 || bracket > 0) Syntax(Math.Max(start, end - 1), 1, "GROUP", T("括号未闭合", "Unclosed group"), T("检查函数或选择器括号。", "Check function and selector brackets."));
            while (stack.Count > 0) { Syntax(frame.Open, 1, "BRACE_OPEN", T("样式规则未闭合", "Unclosed style rule"), T("补上对应的右花括号。", "Add the matching closing brace.")); frame = stack.Pop(); }
        }
        bool Declaration(Rule rule, int start, int length)
        {
            string raw = clean.Substring(start, length), part = raw.Trim(); if (part.Length == 0 || part.StartsWith("@", StringComparison.Ordinal)) return false;
            int at = start + raw.Length - raw.TrimStart().Length, colon = part.IndexOf(':');
            if (colon <= 0) { if (rule.Scope == "inline" || rule.Selector.IndexOf("#declarations-", StringComparison.Ordinal) != 0) Syntax(at, part.Length, "DECLARATION", T("样式声明缺少冒号", "Missing declaration colon"), T("检查属性名和值之间的冒号。", "Check the colon between property and value.")); return false; }
            string name = part.Substring(0, colon).Trim(); if (!Is(name, @"^[-a-z][a-z0-9_-]*$")) return false;
            if (!name.StartsWith("--", StringComparison.Ordinal)) name = Lower(name);
            string value = part.Substring(colon + 1).Trim(); bool important = Is(value, @"!\s*important\s*$");
            if (important) value = Regex.Replace(value, @"!\s*important\s*$", "", RegexOptions.IgnoreCase).Trim();
            if (value.Length == 0) { Syntax(at, part.Length, "VALUE", T("样式值为空", "Missing declaration value"), T("填写属性值或删除该声明。", "Provide a value or remove the declaration.")); return false; }
            Token token = new Token { Name = name, Value = value, At = at, Length = part.Length, Important = important }; Put(rule.Values, token); result.Declarations++;
            if (important) Add(2, token, "IMPORTANT", T("维护", "Maintenance"), T("使用了 !important", "Use of !important"), name + ": " + value, T("检查选择器优先级和覆盖顺序。", "Review selector specificity and rule order."));
            return true;
        }
        Token Lookup(Rule rule, string name, bool root)
        {
            Rule p = rule; int depth = 0;
            while (p != null && depth++ < 64) { Token t = Get(p.Values, name); if (t != null && !string.Equals(t.Value, "inherit", StringComparison.OrdinalIgnoreCase)) return t; p = p.Parent; }
            if (root)
            {
                Rule r; Token best = null;
                if (rules.TryGetValue("\u001fhtml", out r)) best = Get(r.Values, name);
                if (rules.TryGetValue("\u001f:root", out r)) { Token t = Get(r.Values, name); if (t != null && (best == null || !best.Important || t.Important)) best = t; }
                return best;
            }
            return null;
        }
        string Resolve(Rule rule, string value, HashSet<string> seen, int depth, ref int budget, ref bool cycle, ref bool exhausted)
        {
            if (cycle || exhausted) return null;
            if (depth > 12 || value.Length > 8192 || budget-- <= 0) { exhausted = true; return null; }
            int begin = value.IndexOf("var(", StringComparison.OrdinalIgnoreCase); if (begin < 0) return value.Trim();
            int close = -1, comma = -1, level = 1;
            for (int i = begin + 4; i < value.Length; i++)
            {
                if (value[i] == '(') level++; else if (value[i] == ')' && --level == 0) { close = i; break; }
                else if (value[i] == ',' && level == 1 && comma < 0) comma = i;
            }
            if (close < 0) return null;
            string name = value.Substring(begin + 4, (comma < 0 ? close : comma) - begin - 4).Trim(); if (!name.StartsWith("--", StringComparison.Ordinal)) return null;
            string resolved = null; Token variable = Lookup(rule, name, true);
            if (variable != null)
            {
                if (!seen.Add(name)) { cycle = true; return null; }
                resolved = Resolve(rule, variable.Value, seen, depth + 1, ref budget, ref cycle, ref exhausted);
                seen.Remove(name);
            }
            if (cycle || exhausted) return null;
            if (resolved == null && comma >= 0) resolved = Resolve(rule, value.Substring(comma + 1, close - comma - 1), seen, depth + 1, ref budget, ref cycle, ref exhausted);
            if (resolved == null || cycle || exhausted) return null;
            return Resolve(rule, value.Substring(0, begin) + resolved + value.Substring(close + 1), seen, depth + 1, ref budget, ref cycle, ref exhausted);
        }
        Token Resolved(Rule rule, Token token)
        {
            if (token == null) return null;
            int budget = 48; bool cycle = false, exhausted = false;
            string value = Resolve(rule, token.Value, new HashSet<string>(StringComparer.Ordinal), 0, ref budget, ref cycle, ref exhausted);
            if ((cycle || exhausted) && (!html || !pageElements) && token.Value.IndexOf("var(", StringComparison.OrdinalIgnoreCase) >= 0 && reportedCycles.Add(token.At))
            {
                Add(1, token, "STYLE_UNRESOLVED", T("样式", "Styles"), ReviewPrecision.UncertainTitle(), cycle ? T("变量存在循环引用。", "Variable cycle detected.") : T("变量解析达到处理上限。", "Variable resolution reached a processing limit."), ReviewPrecision.UncertainAdvice());
            }
            return token.With(Lower(value ?? token.Value));
        }
        static double Number(string value, string unit)
        {
            if (value == null || value.Length > 64) return -1;
            Match m = Regex.Match(value, @"^(\d+(?:\.\d+)?|\.\d+)" + unit + "$", RegexOptions.IgnoreCase); double n;
            return m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out n) ? n : -1;
        }
        static double Px(Token token) { return token == null ? -1 : Number(token.Value, "px"); }
        static Token Background(Dictionary<string, Token> map) { return Later(Get(map, "background-color"), Get(map, "background")); }
        static Token Later(Token a, Token b) { return Wins(a, b) ? a : b; }
        static bool DisabledAnimation(Token t)
        {
            if (t == null) return false;
            foreach (string entry in t.Value.Split(','))
            {
                string v = entry.Trim();
                if (t.Name == "animation-duration") { double ms = Number(v, "ms"), seconds = Number(v, "s"); if (!(ms >= 0 && ms <= 1) && !(seconds >= 0 && seconds <= 0.001)) return false; }
                else if (t.Name == "animation-iteration-count") { if (Number(v, "") != 0) return false; }
                else if (t.Name == "animation-play-state") { if (v != "paused") return false; }
                else if (v != "none" && v != "initial" && v != "unset" && !Is(v, @"^none\s+0(?:ms|s)$")) return false;
            }
            return true;
        }
        bool MotionCovered(Rule rule, Token active)
        {
            if (rule.Scope == "inline") return false; bool any = false;
            foreach (string selector in Selectors(rule.Selector))
            {
                any = true; List<Rule> candidates; if (!bySelector.TryGetValue(selector, out candidates)) return false;
                Dictionary<string, Token> effective = new Dictionary<string, Token>();
                foreach (Rule candidate in candidates)
                {
                    if (!candidate.Reduced || (!string.IsNullOrEmpty(candidate.Conditions) && candidate.Conditions != rule.Conditions)) continue;
                    foreach (string key in new string[] { "animation", "animation-name", "animation-duration", "animation-iteration-count", "animation-play-state" }) { Token t = Resolved(candidate, Get(candidate.Values, key)); if (t != null) Put(effective, t); }
                }
                Token shorthand = Get(effective, "animation"); bool covered = false;
                foreach (string key in new string[] { "animation-name", "animation-duration", "animation-iteration-count", "animation-play-state" })
                {
                    Token candidate = Later(Get(effective, key), shorthand), original = Later(Get(rule.Values, key), Get(rule.Values, "animation"));
                    if (original == null && key == "animation-name") original = active;
                    if (candidate != null && Wins(candidate, original) && DisabledAnimation(candidate)) { covered = true; break; }
                }
                if (!covered) return false;
            }
            return any;
        }
        void CheckMotion(Rule rule, Dictionary<string, Token> map)
        {
            if (rule.Reduced) return;
            Token shorthand = Get(map, "animation"), active = Later(Get(map, "animation-name"), shorthand);
            if (active == null || DisabledAnimation(active)) return;
            foreach (string key in new string[] { "animation-duration", "animation-iteration-count", "animation-play-state" }) { Token t = Get(map, key); if (Wins(t, shorthand) && DisabledAnimation(t)) return; }
            if (!MotionCovered(rule, active)) Add(1, active, "MOTION", T("动效", "Motion"), T("动画缺少对应的减弱规则", "Animation lacks a matching reduced-motion rule"), active.Name, T("在 prefers-reduced-motion: reduce 下为相同选择器停用动画或缩短持续时间，核对媒体范围和覆盖顺序。", "Disable or shorten the animation for the same selector under prefers-reduced-motion: reduce. Check media conditions and cascade order."));
        }
        static bool RemovedOutline(Token t)
        {
            if (t == null) return false;
            string masked = ReviewPrecision.MaskColorFunctions(t.Value);
            return Is(masked, @"(?:^|\s)(?:none|hidden|transparent)(?:\s|$)") || ReviewPrecision.IsZeroWidth(t.Value) || PageCascade.Transparent(t.Value);
        }
        void CollectFocus(string selector, Rule origin, int rank, Dictionary<string, ReviewPrecision.FocusValue> target)
        {
            List<Rule> candidates;
            if (!bySelector.TryGetValue(selector, out candidates)) return;
            foreach (Rule candidate in candidates)
            {
                if (candidate.Scope != origin.Scope && (candidate.Scope != "" || origin.Scope == "")) continue;
                foreach (string key in new string[] { "outline", "outline-color", "outline-style", "outline-width", "box-shadow" })
                {
                    Token token = Resolved(candidate, Get(candidate.Values, key)); if (token == null) continue;
                    ReviewPrecision.PutFocus(target, new ReviewPrecision.FocusValue { Name = key, Text = token.Value, Rank = rank, At = token.At, Important = token.Important });
                }
            }
        }
        bool FocusCovered(Rule rule)
        {
            if (rule.Scope == "inline") return false;
            bool any = false;
            foreach (string selector in Selectors(rule.Selector))
            {
                any = true;
                string basic = Regex.Replace(selector, @"(?::focus(?:-visible)?)+$", "", RegexOptions.IgnoreCase);
                Dictionary<string, ReviewPrecision.FocusValue> normal = new Dictionary<string, ReviewPrecision.FocusValue>(StringComparer.Ordinal);
                CollectFocus(basic, rule, 0, normal);
                Dictionary<string, ReviewPrecision.FocusValue> current = new Dictionary<string, ReviewPrecision.FocusValue>(normal, StringComparer.Ordinal);
                CollectFocus(basic + ":focus", rule, 1, current);
                CollectFocus(basic + ":focus-visible", rule, 1, current);
                CollectFocus(basic + ":focus:focus-visible", rule, 2, current);
                CollectFocus(basic + ":focus-visible:focus", rule, 2, current);
                if (!ReviewPrecision.FocusVisible(current, normal)) return false;
            }
            return any;
        }
        void Check(Rule rule)
        {
            Dictionary<string, Token> map = new Dictionary<string, Token>(StringComparer.Ordinal);
            foreach (Token raw in rule.Values.Values) if (!raw.Name.StartsWith("--", StringComparison.Ordinal)) map[raw.Name] = Resolved(rule, raw);
            Token font = Get(map, "font-size"), weight = Get(map, "font-weight"), line = Get(map, "line-height"), radius = Get(map, "border-radius"), shade = Get(map, "box-shadow"), bg = Background(map), fg = Get(map, "color");
            double px = Px(font); string selector = rule.Selector;
            if (px > 0)
            {
                if (!sizes.ContainsKey(font.Value)) sizes.Add(font.Value, font);
                if (rule.Scope == "" && Lower(selector) == "h1") heading = font;
                if (rule.Scope == "" && Lower(selector) == "body") body = font;
                if (!pageElements && px < 12) Add(0, font, "SMALL_TEXT", T("排版", "Typography"), T("文字可能过小", "Text may be too small"), font.Value, T("检查阅读距离，正文可从 16px 起步，辅助文字也应清晰。", "Check reading distance. Start body copy around 16px and keep secondary text legible."));
            }
            if (line != null)
            {
                double ratio = Number(line.Value, ""); if (ratio < 0 && px > 0 && Px(line) >= 0) ratio = Px(line) / px;
                if (ratio < 0 && Number(line.Value, "%") >= 0) ratio = Number(line.Value, "%") / 100;
                if (ratio >= 0 && ratio < 1.15 && px < 24) Add(1, line, "LINE_HEIGHT", T("排版", "Typography"), T("行高偏紧", "Tight line height"), line.Value, T("多行正文可尝试 1.4 至 1.6 倍行高，检查换行后的可读性。", "Try 1.4 to 1.6 line height for body text and inspect wrapped lines."));
            }
            if (Px(radius) > 0 && Px(radius) < 100 && !radii.ContainsKey(radius.Value)) radii.Add(radius.Value, radius);
            if (shade != null && shade.Value != "none" && shade.Value != "initial")
            {
                shadows++; if (shadow == null) shadow = shade;
                if (Is(shade.Value, @"\)\s*,|px\s*,|#[a-f0-9]{3,8}\s*,")) Add(2, shade, "LAYERED_SHADOW", T("视觉", "Visual"), T("多层阴影需要复核", "Review layered shadows"), shade.Value, T("检查边缘是否浑浊，减少不必要的阴影层。", "Inspect muddy edges and remove unnecessary shadow layers."));
                if (radius != null && bg != null && radius.Value != "0" && radius.Value != "0px") { cards++; if (card == null) card = radius; }
            }
            foreach (Token t in map.Values)
            {
                if (t.Name.StartsWith("background", StringComparison.Ordinal) && t.Value.Contains("gradient(")) { gradients++; if (gradient == null) gradient = t; }
                if (t.Name.Contains("color") || t.Name == "background" || t.Name == "border") foreach (Match m in Regex.Matches(t.Value, @"#[0-9a-f]{3,8}\b")) { Color color; if (TryColor(m.Value, out color)) { string key = color.ToArgb().ToString(); if (!colors.ContainsKey(key)) colors.Add(key, t); } }
                if (Is(t.Name, @"^(margin|padding|gap|row-gap|column-gap)(-(top|right|bottom|left))?$")) foreach (string piece in t.Value.Split(new char[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) { double n = Number(piece, "px"); if (n > 0 && n <= 128 && !spacing.ContainsKey(piece)) spacing.Add(piece, t); }
                if (t.Name == "transition" && Is(t.Value, @"(?:^|,)\s*all\b")) Add(2, t, "TRANSITION_ALL", T("动效", "Motion"), T("过渡作用于全部属性", "Transition targets all properties"), t.Value, T("明确列出需要变化的属性，避免布局尺寸意外参与过渡。", "List properties explicitly to avoid unexpected layout transitions."));
                if ((t.Name == "transition-duration" || t.Name == "transition") && Is(t.Value, @"(?:^|[\s,])(?:[6-9]\d{2}|[1-9]\d{3,})ms\b|(?:^|[\s,])(?:0?\.[6-9]\d*|[1-9]\d*(?:\.\d+)?)s\b")) Add(1, t, "SLOW_TRANSITION", T("动效", "Motion"), T("交互过渡可能过慢", "Interaction may feel slow"), t.Value, T("检查按钮与菜单反馈，常规交互可尝试 150 至 300 毫秒。", "Check button and menu feedback. Try 150 to 300 ms for routine interactions."));
            }
            CheckMotion(rule, map);
            if (!html || !pageElements) CheckContrast(rule, map, fg, bg, font, weight);
            Token outline = Get(map, "outline"), removed = RemovedOutline(outline) ? outline : null;
            foreach (string key in new string[] { "outline-style", "outline-width", "outline-color" }) { Token t = Get(map, key); if (Wins(t, outline) && RemovedOutline(t)) removed = Later(t, removed); }
            if (removed != null && !FocusCovered(rule)) Add(0, removed, "FOCUS", T("无障碍", "Accessibility"), T("未确认可见的焦点标记", "Visible focus indicator unconfirmed"), removed.Name, T("用键盘切换焦点，核对 :focus 与 :focus-visible 合并后的轮廓或独立焦点环。", "Tab through controls and inspect the combined :focus and :focus-visible outline or distinct focus ring."));
            Token width = Get(map, "width"), height = Get(map, "height"), max = Get(map, "max-width"), minimum = Get(map, "min-width");
            if (!html && Px(width) >= 600 && max == null) Add(1, width, "FIXED_WIDTH", T("布局", "Layout"), T("固定宽度可能溢出", "Fixed width may overflow"), width.Value, T("检查窄屏布局，考虑使用 max-width 和自适应宽度。", "Inspect narrow screens and consider max-width with a fluid width."));
            else if (!html && ((Px(width) > 360 && max == null) || Px(minimum) > 360))
            {
                Token wide = Px(minimum) > 360 ? minimum : width;
                Add(1, wide, "NARROW_SCREEN", T("布局", "Layout"), T("窄屏宽度估算超限", "Estimated narrow-screen overflow"), wide.Value + " / 360px", T("按 360px 可用宽度估算。核对媒体查询、外边距和实际容器宽度。", "Estimated against 360px of available width. Verify media queries, margins and container width."));
            }
            if (!html && width != null && width.Value == "100%" && (Get(map, "box-sizing") == null || Get(map, "box-sizing").Value == "content-box"))
            {
                double padding = HorizontalPadding(map);
                if (padding > 0) Add(1, width, "BOX_MODEL", T("布局", "Layout"), T("内边距可能撑宽容器", "Padding may expand the container"), "360px + " + Num(padding) + "px", T("按默认盒模型估算。确认全局 box-sizing 配置，必要时使用 border-box。", "Estimated using the default box model. Check global box-sizing and use border-box where appropriate."));
            }
            if (Is(selector, @"\b(button|input|select|textarea|btn|icon-button)\b"))
            {
                Token small = Px(height) >= 0 && Px(height) < 24 && Px(Get(map, "min-height")) < 24 ? height : Px(width) >= 0 && Px(width) < 24 && Px(minimum) < 24 ? width : null;
                if (!pageElements && small != null) Add(0, small, "TARGET", T("交互", "Interaction"), T("点击区域可能过小", "Target may be too small"), small.Name + ": " + small.Value, T("核对内边距和实际点击范围，尽量达到 24×24 CSS 像素。", "Check padding and the actual hit area. Aim for at least 24 by 24 CSS pixels."));
            }
            Token overflow = Get(map, "overflow");
            if (!pageElements && overflow != null && overflow.Value == "hidden" && Px(height) > 0) Add(1, overflow, "CLIPPING", T("布局", "Layout"), T("固定高度可能截断内容", "Fixed height may clip content"), height.Value + " / overflow: hidden", T("使用长文本、英文和放大字号检查内容，必要时改用最小高度。", "Test long text, translations and enlarged type. Use min-height where appropriate."));
        }
        static double HorizontalPadding(Dictionary<string, Token> map)
        {
            Token shorthand = Get(map, "padding"), left = Get(map, "padding-left"), right = Get(map, "padding-right"); double a = 0, b = 0;
            if (shorthand != null) { string[] parts = Regex.Split(shorthand.Value.Trim(), @"\s+"); if (parts.Length > 4) return -1; b = Number(parts.Length == 1 ? parts[0] : parts[1], "px"); a = parts.Length == 4 ? Number(parts[3], "px") : b; }
            if (Wins(left, shorthand)) a = Px(left); if (Wins(right, shorthand)) b = Px(right); return a < 0 || b < 0 ? -1 : a + b;
        }
        void CheckContrast(Rule rule, Dictionary<string, Token> map, Token fg, Token bg, Token font, Token weight)
        {
            bool inherited = false; Token image = Later(Get(map, "background-image"), Get(map, "background")), opacity = Get(map, "opacity");
            bool hasImage = image != null && (image.Name == "background" ? PageCascade.HasImage(image.Value) || image.Value.Contains("var(") : image.Value != "none");
            if (fg == null && bg == null && !hasImage) return;
            if ((fg == null || fg.Value == "inherit") && rule.Parent != null) { fg = Resolved(rule, Lookup(rule.Parent, "color", false)); inherited = fg != null; }
            if (bg == null && fg != null && rule.Scope == "inline")
            {
                Rule p = rule.Parent; int limit = 64;
                while (p != null && limit-- > 0) { if (Get(p.Values, "opacity") != null || Get(p.Values, "background-image") != null) break; Token t = Background(p.Values); if (t != null) { bg = Resolved(p, t); inherited = true; break; } p = p.Parent; }
            }
            if (fg == null || bg == null) { result.SkippedContrast++; return; }
            Color front, back;
            if (hasImage || (opacity != null && opacity.Value != "1" && opacity.Value != "100%") || !TryColor(fg.Value, out front) || !TryColor(bg.Value, out back)) { result.SkippedContrast++; return; }
            if (font == null && rule.Parent != null) font = Resolved(rule, Lookup(rule.Parent, "font-size", false));
            if (weight == null && rule.Parent != null) weight = Resolved(rule, Lookup(rule.Parent, "font-weight", false));
            if ((font != null && reportedCycles.Contains(font.At)) || (weight != null && reportedCycles.Contains(weight.At))) { result.SkippedContrast++; return; }
            result.ContrastChecks++; double a = Luminance(front), b = Luminance(back), ratio = (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
            bool bold = weight != null && (weight.Value == "bold" || Number(weight.Value, "") >= 700); double px = Px(font), target = px >= 24 || (bold && px >= 18.6667) ? 3.0 : 4.5;
            if (ratio < target) Add(0, inherited && Get(map, "color") == null ? bg : fg, "CONTRAST", T("无障碍", "Accessibility"), T("文字对比度不足", "Insufficient text contrast"), fg.Value + " / " + bg.Value + "  " + ratio.ToString("0.00", CultureInfo.InvariantCulture) + ":1" + (inherited ? T("（继承估算）", " (inherited estimate)") : ""), T("调整文字或背景颜色，对比度建议至少达到 ", "Adjust text or background color to reach at least ") + Num(target) + T(":1。请核对实际字号和背景。", ":1. Verify the rendered size and background."));
        }
        static bool TryColor(string s, out Color color) { return ReviewPrecision.ColorValue(s, out color); }
        static double Channel(byte b) { double n = b / 255.0; return n <= 0.04045 ? n / 12.92 : Math.Pow((n + 0.055) / 1.055, 2.4); }
        static double Luminance(Color c) { return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B); }
        void Aggregate(Dictionary<string, Token> values, int threshold, string code, string title, string advice)
        {
            if (values.Count < threshold) return; Token first = null; foreach (Token token in values.Values) if (first == null || token.At < first.At) first = token;
            Add(2, first, code, T("一致性", "Consistency"), title, values.Count + T(" 种不同取值", " distinct values"), advice);
        }
        void Syntax(int at, int length, string code, string title, string advice)
        {
            at = Math.Min(source.Length, Math.Max(0, at)); length = Math.Max(0, Math.Min(source.Length - at, length));
            At(0, at, length, code, T("语法", "Syntax"), title, source.Substring(at, Math.Min(length, 60)), advice);
        }
        void Add(int level, Token token, string code, string category, string title, string evidence, string advice) { if (token != null) At(level, token.At, token.Length, code, category, title, evidence, advice); }
        void At(int level, int at, int length, string code, string category, string title, string evidence, string advice)
        {
            int line = lines.BinarySearch(at); if (line < 0) line = ~line - 1;
            if (Is(evidence, @"url\s*\(|https?://|(?:password|secret|authorization|api[-_]?key|access[-_]?token|bearer|cookie)|[a-z]:[\\/]|\\\\|[\u202a-\u202e\u2066-\u2069]")) evidence = T("请在源码中查看该声明。", "Inspect this declaration in the source.");
            if (evidence.Length > 180) evidence = evidence.Substring(0, 180) + T("（已截短）", " (truncated)");
            evidence = Regex.Replace(evidence, @"[\x00-\x1f\x7f]", " ");
            result.Add(new Finding { Level = level, Position = at, Length = length, Line = line + 1, Code = code, Category = category, Title = title, Evidence = evidence, Advice = advice });
        }
    }
    static class SelfTest
    {
        static bool Has(AuditResult result, string code) { foreach (Finding f in result.Items) if (f.Code == code) return true; return false; }
        static void Expect(List<string> errors, bool condition, string name) { if (!condition) errors.Add(name); AcceptanceReview.Record("Base-" + name,condition); }
        public static string Run()
        {
            AcceptanceReview.Begin();
            List<string> errors = new List<string>(); Auditor auditor = new Auditor(); AuditResult a;
            a = auditor.Run("p{color:#aaa;background:#fff;font-size:11px}"); Expect(errors, Has(a, "CONTRAST") && Has(a, "SMALL_TEXT") && a.ContrastChecks == 1, "01");
            a = auditor.Run("p{color:#111;background:#fff;font-size:16px;line-height:1.5}"); Expect(errors, a.Error == null && a.Items.Count == 0 && a.ContrastChecks == 1, "02");
            a = auditor.Run(":root{--Ink:#aaa}.x{color:var(--Ink)}.x{background:#fff}"); Expect(errors, Has(a, "CONTRAST"), "03");
            a = auditor.Run(".x{color:#aaa;background:#fff}.x{color:#111}"); Expect(errors, !Has(a, "CONTRAST") && a.ContrastChecks == 1, "04");
            a = auditor.Run(".x{font-size:10px;&:hover{outline:none}width:800px}"); Expect(errors, Has(a, "SMALL_TEXT") && Has(a, "FOCUS") && Has(a, "FIXED_WIDTH"), "05");
            a = auditor.Run(".x{color:var(--missing,#aaa);background:white}"); Expect(errors, Has(a, "CONTRAST"), "06");
            a = auditor.Run(":root{--a:var(--b);--b:var(--a)}p{color:var(--a);background:#fff}"); Expect(errors, a.SkippedContrast == 1, "07");
            a = auditor.Run("<div style='color:#aaa'><button style='background:#fff;height:20px'></button></div><img>"); Expect(errors, Has(a, "CONTRAST") && Has(a, "BUTTON_NAME") && Has(a, "ALT") && Has(a, "TARGET"), "08");
            a = auditor.Run("<style>p{color:black;background:white}</style><script>var s='<img>';</script><!-- <img> -->"); Expect(errors, a.Items.Count == 0 && a.ContrastChecks == 1, "09");
            Expect(errors, auditor.Run("  ").Error != null, "10");
            Expect(errors, auditor.Run(new string(' ', 200001)).Error != null, "11");
            string valid = "p{color:#111;background:#fff}"; Expect(errors, auditor.Run(valid + new string(' ', 200000 - valid.Length)).Error == null, "12");
            Expect(errors, Has(auditor.Run("p{color:red"), "BRACE_OPEN"), "13");
            Expect(errors, Has(auditor.Run("/* unfinished"), "COMMENT"), "14");
            a = auditor.Run("button{height:24px;width:24px;font-size:12px}"); Expect(errors, !Has(a, "TARGET") && !Has(a, "SMALL_TEXT"), "15");
            StringBuilder bulk = new StringBuilder(); for (int i = 0; i < 260; i++) bulk.Append(".a" + i + "{color:red!important}\n"); bulk.Append("button{outline:none}");
            a = auditor.Run(bulk.ToString()); Expect(errors, a.Limited && a.Items.Count == 250 && a.Counts[2] == 260 && a.Counts[0] == 1 && Has(a, "FOCUS") && a.Items[0].Line == 261, "16");
            a = auditor.Run("p{color:#999!important;background:#fff}p{color:#000}"); Expect(errors, Has(a, "CONTRAST"), "17");
            a = auditor.Run(".x{width:100%;padding:8px 16px}"); Expect(errors, Has(a, "BOX_MODEL"), "18");
            a = auditor.Run(".x{width:100%;padding:8px 16px;box-sizing:border-box}"); Expect(errors, !Has(a, "BOX_MODEL"), "19");
            a = auditor.Run(".x{animation:spin 1s infinite}@media(prefers-reduced-motion:reduce){.x{animation:none}}"); Expect(errors, !Has(a, "MOTION"), "20");
            a = auditor.Run("p{color:#aaa;background:#fff;background-image:linear-gradient(red,blue)}"); Expect(errors, a.ContrastChecks == 0 && a.SkippedContrast == 1, "21");
            a = auditor.Run("p{color:#888;background:#fff;font-size:24px}"); Expect(errors, !Has(a, "CONTRAST"), "22");
            a = auditor.Run("p{font-size:16px}\nbutton{outline:none}"); Expect(errors, a.Items.Count == 1 && a.Items[0].Line == 2 && a.Items[0].Position == 25, "23");
            List<SourceDocument> docs = new List<SourceDocument> { new SourceDocument("a", valid), new SourceDocument("b", "p{font-size:10px}") };
            a = Batch.Review(docs); Expect(errors, a.Documents == 2 && a.Items.Count == 1 && a.Items[0].Document == 1, "24");
            a = auditor.Run(".x{animation:spin 1s}@media(prefers-reduced-motion:reduce){.y{animation:none}}"); Expect(errors, Has(a, "MOTION"), "25");
            a = auditor.Run(".x{animation:spin 1s}@media(prefers-reduced-motion:reduce){.x{color:red}}"); Expect(errors, Has(a, "MOTION"), "26");
            a = auditor.Run(".x{animation:spin 1s}@media(prefers-reduced-motion:reduce){.x{animation-duration:0.01ms}}"); Expect(errors, !Has(a, "MOTION"), "27");
            a = auditor.Run(".x{animation:spin 1s!important}@media(prefers-reduced-motion:reduce){.x{animation:none}}"); Expect(errors, Has(a, "MOTION"), "28");
            a = auditor.Run("p{color:#222}.box{background:white}"); Expect(errors, a.SkippedContrast == 2 && a.ContrastChecks == 0, "29");
            a = auditor.Run("button{outline:none;box-shadow:0 2px 8px #aaa}"); Expect(errors, Has(a, "FOCUS"), "30");
            a = auditor.Run("button{outline:none}button:focus-visible{outline:2px solid blue}"); Expect(errors, !Has(a, "FOCUS"), "31");
            a = auditor.Run("button{outline:none}button:focus-visible{box-shadow:0 0 0 3px blue}"); Expect(errors, !Has(a, "FOCUS"), "32");
            a = auditor.Run("button{outline:none}a:focus-visible{outline:2px solid blue}"); Expect(errors, Has(a, "FOCUS"), "33");
            a = auditor.Run("button{outline:none!important}button:focus-visible{outline:2px solid blue}"); Expect(errors, Has(a, "FOCUS"), "34");
            a = auditor.Run(".x{background:url(private-image)!important}"); Expect(errors, !Reports.Build(a, true).Contains("private-image") && !Reports.Build(a, false).Contains("private-image"), "35");
            docs = new List<SourceDocument> { new SourceDocument("page.html", "<link rel='stylesheet' href='base.css'><link rel='stylesheet' href='theme.css'><p>Text</p>"), new SourceDocument("base.css", ":root{--ink:#aaa}p{color:var(--ink)}"), new SourceDocument("theme.css", "p{background:#fff}") };
            a = Batch.Review(docs); Expect(errors, Has(a, "CONTRAST") && a.Documents == 3 && a.Items[0].Document == 1, "36");
            docs[2].Text = "p{background:#fff;color:#111}"; a = Batch.Review(docs); Expect(errors, !Has(a, "CONTRAST") && a.ContrastChecks == 1, "37");
            docs = new List<SourceDocument> { new SourceDocument("page.html", "<div style='width:500px'>Hi</div>") }; a = Batch.Review(docs); Expect(errors, Has(a, "VIEWPORT"), "38");
            a = Batch.Review(new List<SourceDocument> { new SourceDocument("a", ""), new SourceDocument("b", valid) }); Expect(errors, a.Invalid == 1 && Command.ExitCode(a) == 2, "39");
            Expect(errors, Command.ExitCode(auditor.Run(valid)) == 0 && Command.ExitCode(auditor.Run("p{font-size:10px}")) == 1, "40");
            a = auditor.Run(".x,.y{animation:spin 1s}@media(prefers-reduced-motion:reduce){.x{animation:none}}"); Expect(errors, Has(a, "MOTION"), "41");
            a = auditor.Run("button:focus{outline:none;box-shadow:0 2px 6px #ddd}"); Expect(errors, Has(a, "FOCUS"), "42");
            docs = new List<SourceDocument> { new SourceDocument("page.html", "<link rel='stylesheet' href='missing.css'><main>Text</main>") }; a = Batch.Review(docs); Expect(errors, Has(a, "LINK_UNRESOLVED"), "43");
            a = auditor.Run("button{outline:none}button:focus-visible{outline:2px solid transparent}"); Expect(errors, Has(a, "FOCUS"), "44");
            a = auditor.Run(".x{animation:spin 1s}@media(prefers-reduced-motion:reduce){.x{animation:spin 1s}}"); Expect(errors, Has(a, "MOTION"), "45");
            a = auditor.Run("button{outline:none}button:focus-visible{outline:2px solid rgb(255 0 0)}");
            Expect(errors, !Has(a, "FOCUS") && Command.ExitCode(a) == 0, "F10");
            a = auditor.Run("button{outline:none}button:focus-visible{outline:rgb(0 0 0 / 100%) solid 2px}");
            Expect(errors, !Has(a, "FOCUS"), "F11");
            a = auditor.Run("button{outline:none}button:focus-visible{outline:2px solid hsl(0 100% 50%)}");
            Expect(errors, !Has(a, "FOCUS"), "F12");
            a = auditor.Run("button{outline:none}button:focus-visible{outline:0 solid rgb(255 0 0)}");
            Expect(errors, Has(a, "FOCUS") && Command.ExitCode(a) == 1, "F13");
            a = auditor.Run("button{outline:none}button:focus-visible{outline:2px solid rgb(255 0 0 / 0%)}");
            Expect(errors, Has(a, "FOCUS"), "F14");
            a = auditor.Run("button{outline:none}button:focus-visible{outline:2px solid rgb(255 0 0);outline-width:.0px}");
            Expect(errors, Has(a, "FOCUS"), "F15");
            a = auditor.Run("button{outline:none}button:focus-visible{outline:2px solid rgb(255 0 0 / 0);outline-color:rgb(0 0 0)}");
            Expect(errors, !Has(a, "FOCUS"), "F16");
            a = auditor.Run(":root{--a:var(--b);--b:var(--a)}p{color:var(--a,#aaa);background:white}");
            Expect(errors, Has(a, "STYLE_UNRESOLVED") && !Has(a, "CONTRAST") && a.ContrastChecks == 0 && a.SkippedContrast == 1, "V01");
            a = auditor.Run("p{--a:var(--a,#aaa);color:var(--a,black);background:white}");
            Expect(errors, Has(a, "STYLE_UNRESOLVED") && a.ContrastChecks == 0 && a.SkippedContrast == 1 && !Has(a, "CONTRAST"), "V02");
            a = auditor.Run("p{color:var(--missing,#aaa);background:white}");
            Expect(errors, !Has(a, "STYLE_UNRESOLVED") && a.ContrastChecks == 1 && a.SkippedContrast == 0 && Has(a, "CONTRAST"), "V03");
            a = auditor.Run(":root{--channel:0}p{color:rgb(var(--channel) var(--channel) var(--channel));background:white}");
            Expect(errors, a.ContrastChecks == 1 && a.SkippedContrast == 0 && !Has(a, "STYLE_UNRESOLVED"), "V04");
            a = auditor.Run(":root{--a:var(--b);--b:var(--a)}p{color:black;background:var(--a,white)}div{color:black;background:white}");
            Expect(errors, Has(a, "STYLE_UNRESOLVED") && a.SkippedContrast == 1 && a.ContrastChecks == 1 && !Has(a, "CONTRAST"), "V05");
            a = auditor.Run("p{--a:var(--a);color:var(--missing,var(--a,#aaa));background:white}");
            Expect(errors, Has(a, "STYLE_UNRESOLVED") && !Has(a, "CONTRAST") && a.SkippedContrast == 1 && a.ContrastChecks == 0, "V06");
            a = auditor.Run("p{--a:var(--a);font-size:var(--a,12px);color:#888;background:white}");
            Expect(errors, Has(a, "STYLE_UNRESOLVED") && !Has(a, "CONTRAST") && a.SkippedContrast == 1 && a.ContrastChecks == 0, "V07");
            string reference = "<link rel='stylesheet' href='theme.css'>";
            string markup = "<p>Text</p>";
            int capacity = 200000 - markup.Length - "<style></style>".Length;
            docs = new List<SourceDocument> { new SourceDocument("page.html", reference + markup), new SourceDocument("theme.css", valid.PadRight(capacity)) };
            a = Batch.Review(docs);
            Expect(errors, a.LinkedSheets == 1 && !a.Incomplete && !Has(a, "LINK_LIMIT") && Command.ExitCode(a) == 0, "A01");
            docs[1].Text = valid.PadRight(capacity + 1);
            a = Batch.Review(docs);
            Expect(errors, a.LinkedSheets == 0 && a.Invalid == 1 && a.Incomplete && Has(a, "LINK_LIMIT") && Command.ExitCode(a) == 2, "A02");
            string incomplete = Lang.T("部分输入未完成检查", "Some inputs could not be reviewed");
            Expect(errors, Reports.Build(a, false).Contains(incomplete) && Reports.Build(a, true).Contains(incomplete) && Reports.Build(a, false).Contains("LINK_LIMIT") && Reports.Build(a, true).Contains("LINK_LIMIT"), "A03");
            Expect(errors, a.ContrastChecks == 1 && a.Documents == 2 && !Reports.Build(a, true).Contains("theme.css"), "A04");
            StringBuilder repeated = new StringBuilder();
            for (int i = 0; i < 100; i++) repeated.Append(reference);
            docs[0].Text = repeated.ToString() + markup; docs[1].Text = valid;
            a = Batch.Review(docs);
            Expect(errors, a.LinkedSheets == 100 && !a.Incomplete && Command.ExitCode(a) == 0, "A05");
            docs[0].Text = repeated.ToString() + reference + markup;
            a = Batch.Review(docs);
            Expect(errors, a.LinkedSheets == 0 && a.Invalid == 1 && Has(a, "LINK_LIMIT") && Command.ExitCode(a) == 2, "A06");
            StringBuilder images = new StringBuilder();
            for (int i = 0; i < 260; i++) images.Append("<img>");
            docs[0].Text = reference + images.ToString(); docs[1].Text = valid.PadRight(capacity + 1);
            a = Batch.Review(docs);
            Expect(errors, a.Limited && a.Items.Count == AuditResult.Limit && !Has(a, "LINK_LIMIT") && a.Incomplete && a.Invalid == 1 && Command.ExitCode(a) == 2, "A07");
            Expect(errors, Reports.Build(a, false).Contains(incomplete) && Reports.Build(a, true).Contains(incomplete), "A08");
            string regression = ReviewRegression.Run();
            string precision = PrecisionRegression.Run();
            if (precision.Length > 0) regression = regression.Length == 0 ? precision : regression + Environment.NewLine + precision;
            string baseline = errors.Count == 0 ? "" : Lang.T("未通过的检查编号　", "Failed check numbers  ") + string.Join(", ", errors.ToArray());
            if (baseline.Length == 0) return regression;
            return regression.Length == 0 ? baseline : baseline + Environment.NewLine + regression;
        }
    }
}

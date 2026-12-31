using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace JixiangReview
{
    static class ProjectReview
    {
        sealed class Segment
        {
            public int Start, Length, Document, Original;
        }
        sealed class Link
        {
            public int Start, Length, Document;
        }
        static string T(string zh, string en) { return Lang.T(zh, en); }
        static readonly Regex Tags = new Regex(@"<!--([\s\S]*?)-->|<(script|style|textarea|title)\b(?:[^>""']|""[^""]*""|'[^']*')*>[\s\S]*?</\2\s*>|<([a-z][a-z0-9:-]*)\b(?:[^>""']|""[^""]*""|'[^']*')*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Attributes = new Regex(@"(?:^|\s)([a-zA-Z_:][-a-zA-Z0-9_:.]*)\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))");
        static string Attr(string tag, string name)
        {
            foreach (Match m in Attributes.Matches(tag)) if (string.Equals(m.Groups[1].Value, name, StringComparison.OrdinalIgnoreCase)) return m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Success ? m.Groups[3].Value : m.Groups[4].Value;
            return "";
        }
        static int Line(string text, int at)
        {
            int n = 1;
            for (int i = 0; i < at && i < text.Length; i++) if (text[i] == '\n' || (text[i] == '\r' && (i + 1 == text.Length || text[i + 1] != '\n'))) n++;
            return n;
        }
        static Finding Notice(int doc, string text, int at, int length, string code, string zh, string en, string evidence, string adviceZh, string adviceEn)
        {
            return new Finding { Document = doc, Position = at, Length = length, Line = Line(text, at), Level = 1, Code = code, Category = T("页面", "Page"), Title = T(zh, en), Evidence = evidence, Advice = T(adviceZh, adviceEn) };
        }
        static bool Html(SourceDocument doc)
        {
            return doc.Name.EndsWith(".html", StringComparison.OrdinalIgnoreCase) || doc.Name.EndsWith(".htm", StringComparison.OrdinalIgnoreCase) || Regex.IsMatch(doc.Text, @"^\s*<(?:!|[a-z])", RegexOptions.IgnoreCase);
        }
        static List<Link> Links(List<SourceDocument> docs, int index, AuditResult all, out Link excess)
        {
            List<Link> links = new List<Link>(); string text = docs[index].Text;
            excess = null;
            foreach (Match tag in Tags.Matches(text))
            {
                if (!string.Equals(tag.Groups[3].Value, "link", StringComparison.OrdinalIgnoreCase)) continue;
                if (!Regex.IsMatch(Attr(tag.Value, "rel"), @"(?:^|\s)stylesheet(?:\s|$)", RegexOptions.IgnoreCase)) continue;
                string href = Attr(tag.Value, "href").Trim(); int split = href.IndexOfAny(new char[] { '?', '#' }); if (split >= 0) href = href.Substring(0, split);
                int found = -1;
                if (Regex.IsMatch(href, @"^(?:\./)?[^/\\:?#]+\.css$", RegexOptions.IgnoreCase) && !Regex.IsMatch(tag.Value, @"\sdisabled(?:\s|=|/?>)", RegexOptions.IgnoreCase) && !Regex.IsMatch(Attr(tag.Value, "rel"), @"\balternate\b", RegexOptions.IgnoreCase) && Regex.IsMatch(Attr(tag.Value, "media").Trim(), @"^(?:all|screen)?$", RegexOptions.IgnoreCase))
                {
                    if (href.StartsWith("./", StringComparison.Ordinal)) href = href.Substring(2);
                    for (int i = 0; i < docs.Count; i++) if (docs[i].Error == null && string.Equals(docs[i].Name, href, StringComparison.OrdinalIgnoreCase))
                    {
                        if (found >= 0) { found = -2; break; }
                        found = i;
                    }
                }
                if (found >= 0 && docs[found].Text.IndexOf("</style", StringComparison.OrdinalIgnoreCase) < 0 && !string.IsNullOrWhiteSpace(docs[found].Text))
                {
                    Link link = new Link { Start = tag.Index, Length = tag.Length, Document = found };
                    if (links.Count < 100) links.Add(link);
                    else if (excess == null) excess = link;
                }
                else all.Add(Notice(index, text, tag.Index, tag.Length, "LINK_UNRESOLVED", "关联样式未纳入检查", "Linked stylesheet excluded", T("仅关联同批次中名称唯一的简单本地引用。", "Only unique simple local references in this batch are linked."), "同时选择引用的样式文件，核对重名、媒体条件和路径。不会自动读取其他文件。", "Select the referenced stylesheet in the same batch. Check duplicate names, media conditions and references. No additional files are read."));
            }
            return links;
        }
        static void Append(StringBuilder builder, List<Segment> map, int doc, string text, int start, int length)
        {
            if (length == 0) return;
            map.Add(new Segment { Start = builder.Length, Length = length, Document = doc, Original = start }); builder.Append(text, start, length);
        }
        static void MergeMapped(AuditResult all, AuditResult result, List<Segment> map, List<SourceDocument> docs, int page)
        {
            all.Blocks += result.Blocks;
            all.Declarations += result.Declarations;
            all.ContrastChecks += result.ContrastChecks;
            all.SkippedContrast += result.SkippedContrast;
            all.EstimatedElements += result.EstimatedElements;
            all.Limited |= result.Limited;
            all.EstimateIncomplete |= result.EstimateIncomplete;
            if (result.Error != null)
            {
                all.Invalid++;
                all.Add(new Finding { Document = page, Line = 1, Level = 0, Code = "INPUT", Category = T("输入", "Input"), Title = T("页面检查未完成", "Page review incomplete"), Evidence = result.Error, Advice = T("请分段检查。", "Review smaller sections.") });
            }
            foreach (Finding f in result.Items)
            {
                int pos = f.Position; f.Document = page;
                bool mapped = false;
                if (f.Code != "VIEWPORT_LIMIT")
                {
                    foreach (Segment segment in map) if (pos >= segment.Start && pos < segment.Start + segment.Length)
                    {
                        f.Document = segment.Document; f.Position = segment.Original + pos - segment.Start;
                        f.Length = Math.Min(f.Length, segment.Start + segment.Length - pos); mapped = true; break;
                    }
                }
                if (!mapped) { f.Position = 0; f.Length = 0; }
                f.Position = Math.Max(0, Math.Min(f.Position, docs[f.Document].Text.Length));
                f.Length = Math.Max(0, Math.Min(f.Length, docs[f.Document].Text.Length - f.Position));
                f.Line = Line(docs[f.Document].Text, f.Position); all.Add(f);
            }
            for (int level = 0; level < 3; level++)
            {
                int shown = 0; foreach (Finding f in result.Items) if (f.Level == level) shown++;
                all.Counts[level] += result.Counts[level] - shown;
            }
        }
        public static AuditResult Run(List<SourceDocument> docs)
        {
            AuditResult all = new AuditResult(); HashSet<int> linked = new HashSet<int>(); HashSet<int> pages = new HashSet<int>();
            int processed = 0;
            for (int i = 0; i < docs.Count; i++)
            {
                SourceDocument page = docs[i]; if (page.Error != null || !Html(page)) continue;
                pages.Add(i);
                if (page.Text.Length > 200000)
                {
                    all.Merge(new Auditor().Run(page.Text), i);
                    continue;
                }
                Link excess;
                List<Link> links = Links(docs, i, all, out excess);
                long size = page.Text.Length;
                foreach (Link link in links) size += docs[link.Document].Text.Length + 15 - link.Length;
                bool linkLimit = excess != null || (links.Count > 0 && (size > 200000 || processed + size > Batch.MaxTotal));
                if (linkLimit)
                {
                    Link location = excess ?? links[0];
                    string evidence = excess != null ? T("单页关联样式引用超过 100 次。", "More than 100 stylesheet references on one page.") : size > 200000 ? T("页面与关联样式合并后超过 200,000 个字符。", "The combined page exceeds 200,000 characters.") : T("本批次合并页面超过 4,000,000 个字符。", "Combined pages exceed 4,000,000 characters in this batch.");
                    all.Add(Notice(i, page.Text, location.Start, location.Length, "LINK_LIMIT", "关联样式检查未完成", "Linked stylesheet review incomplete", evidence, "请减少关联引用、缩小页面或拆分批次后重试。当前页面未合并关联样式。", "Reduce references, shorten the page or split the batch and retry. Linked styles were not merged into this page."));
                    links.Clear();
                }
                if (links.Count == 0)
                {
                    AuditResult single = new Auditor().Run(page.Text);
                    all.Merge(single, i);
                    if (linkLimit && single.Error == null) all.Invalid++;
                }
                else
                {
                    StringBuilder builder = new StringBuilder(); List<Segment> map = new List<Segment>(); int cursor = 0;
                    foreach (Link link in links)
                    {
                        Append(builder, map, i, page.Text, cursor, link.Start - cursor); builder.Append("<style>");
                        string css = docs[link.Document].Text; Append(builder, map, link.Document, css, 0, css.Length); builder.Append("</style>");
                        cursor = link.Start + link.Length; linked.Add(link.Document); all.LinkedSheets++;
                    }
                    Append(builder, map, i, page.Text, cursor, page.Text.Length - cursor);
                    processed += builder.Length;
                    MergeMapped(all, new Auditor().Run(builder.ToString()), map, docs, i);
                }
            }
            for (int i = 0; i < docs.Count; i++)
            {
                if (pages.Contains(i) || linked.Contains(i)) continue;
                AuditResult result;
                if (docs[i].Error != null) { result = new AuditResult(); result.Error = docs[i].Error; }
                else result = new Auditor().Run(docs[i].Text);
                all.Merge(result, i);
            }
            all.Documents = docs.Count; all.Sort(); return all;
        }
    }
}

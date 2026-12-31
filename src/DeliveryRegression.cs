using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace JixiangReview
{
    internal static class DeliveryRegression
    {
        static void Check(List<string> failures, bool condition, string id)
        {
            if (!condition) failures.Add(id);
            AcceptanceReview.Record(id, condition);
        }
        static Finding Find(AuditResult result, string code)
        {
            foreach (Finding f in result.Items) if (f.Code == code) return f;
            return null;
        }
        static string Elements(int count, string element)
        {
            StringBuilder text = new StringBuilder();
            for (int i = 0; i < count; i++) text.Append(element);
            return text.ToString();
        }
        static AuditResult Linked(string markup, string css)
        {
            return Batch.Review(new List<SourceDocument> {
                new SourceDocument("page.html", "<link rel='stylesheet' href='theme.css'>" + markup),
                new SourceDocument("theme.css", css)
            });
        }
        static bool Rejected(List<SourceDocument> docs)
        {
            try { Batch.Review(docs); return false; }
            catch (InvalidDataException) { return true; }
        }
        static void RemCheck(List<string> failures, bool condition, string id)
        {
            if (!condition) failures.Add(id);
            AcceptanceReview.Record(id + Lang.T(" 根字号与布局", " Root font and layout"), condition);
        }
        static bool OnlyScreen(Finding finding, int width)
        {
            return finding != null && finding.Evidence.EndsWith(" / " + width + " px", StringComparison.Ordinal) && finding.Evidence.IndexOf(" / ", StringComparison.Ordinal) == finding.Evidence.LastIndexOf(" / ", StringComparison.Ordinal);
        }
        static void RemChecks(List<string> failures)
        {
            string element = "<div>Text</div>";
            string root = ":root{font-size:20px}";
            string css = root + "\ndiv{font-size:14px;width:19rem}";
            AuditResult a = Linked(element, css);
            Finding f = Find(a, "VIEWPORT");
            RemCheck(failures, OnlyScreen(f, 360) && f.Evidence.Contains("380 px") && f.Document == 1 && f.Line == 2 && f.Position == css.IndexOf("width:19rem", StringComparison.Ordinal) && f.Length == "width:19rem".Length, "RM01");
            a = Linked(element, root + "div{width:18rem}");
            RemCheck(failures, Find(a, "VIEWPORT") == null && Find(a, "LAYOUT_UNRESOLVED") == null && a.EstimatedElements == 1 && Command.ExitCode(a) == 0, "RM02");
            a = Linked(element, ":root{font-size:12px}div{width:30rem}");
            RemCheck(failures, Find(a, "VIEWPORT") == null && a.EstimatedElements == 1, "RM03");
            a = Linked(element, "div{width:22.5rem}");
            RemCheck(failures, Find(a, "VIEWPORT") == null && a.EstimatedElements == 1, "RM04");
            a = Linked(element, "html{font-size:125%}div{width:18.05rem}");
            RemCheck(failures, OnlyScreen(Find(a, "VIEWPORT"), 360), "RM05");
            a = Linked(element, ":root{font-size:16px}@media(max-width:600px){:root{font-size:20px}}div{width:19rem}");
            RemCheck(failures, OnlyScreen(Find(a, "VIEWPORT"), 360) && !a.Incomplete, "RM06");
            a = Linked(element, ":root{font-size:16px}@media(min-width:768px){:root{font-size:40px}}div{width:20rem}");
            RemCheck(failures, OnlyScreen(Find(a, "VIEWPORT"), 768), "RM07");
            a = Linked(element, root + "div{width:342px;margin-left:1rem}");
            RemCheck(failures, OnlyScreen(Find(a, "VIEWPORT"), 360), "RM08");
            a = Linked("<main>" + element + "</main>", root + "main{padding-left:1rem}div{width:340px}");
            RemCheck(failures, Find(a, "VIEWPORT") == null && a.EstimatedElements == 1, "RM09");
            a = Linked("<main>" + element + "</main>", root + "main{padding-left:1rem}div{width:342px}");
            RemCheck(failures, OnlyScreen(Find(a, "VIEWPORT"), 360), "RM10");
            a = Linked(element, root + "div{width:342px;border:.5rem solid black}");
            RemCheck(failures, OnlyScreen(Find(a, "VIEWPORT"), 360), "RM11");
            a = Linked(element, root + "div{width:18rem;padding:1rem;border:.5rem solid black;box-sizing:border-box}");
            RemCheck(failures, Find(a, "VIEWPORT") == null && Find(a, "LAYOUT_UNRESOLVED") == null, "RM12");
            string row = "<div><span>A</span><span>B</span></div>";
            a = Linked(row, root + "div{display:flex;gap:1rem}span{width:171px;flex:none}");
            RemCheck(failures, OnlyScreen(Find(a, "VIEWPORT"), 360) && Find(a, "LAYOUT_UNRESOLVED") == null && a.EstimatedElements == 2, "RM13");
            a = Linked(row, root + "div{display:flex;gap:2rem 1rem}span{width:8.5rem;flex:none}");
            RemCheck(failures, Find(a, "VIEWPORT") == null && Find(a, "LAYOUT_UNRESOLVED") == null && a.EstimatedElements == 2, "RM14");
            a = Linked(row, root + "div{display:flex;gap:0;column-gap:1rem}span{width:171px;flex:none}");
            RemCheck(failures, OnlyScreen(Find(a, "VIEWPORT"), 360), "RM15");
            a = Linked(element, root + "div{min-width:19rem;width:100px}");
            RemCheck(failures, OnlyScreen(Find(a, "VIEWPORT"), 360), "RM16");
            a = Linked(element, ":root{font-size:12px}div{width:500px;max-width:30rem}");
            RemCheck(failures, Find(a, "VIEWPORT") == null && a.EstimatedElements == 1, "RM17");
            a = Linked(element, root + "div{position:relative;left:1rem;width:342px}");
            RemCheck(failures, OnlyScreen(Find(a, "VIEWPORT"), 360), "RM18");
            string fixedMarkup = "<div class='a'>A</div><div class='b'>B</div>";
            a = Linked(fixedMarkup, root + "div{position:fixed;width:100px;left:0;height:1rem}.a{top:0}.b{top:18px}");
            RemCheck(failures, Find(a, "FIXED_OVERLAP") != null && Find(a, "LAYOUT_UNRESOLVED") == null, "RM19");
            a = Linked(fixedMarkup, root + "div{position:fixed;width:100px;left:0;height:20px}.a{top:0}.b{top:1rem}");
            RemCheck(failures, Find(a, "FIXED_OVERLAP") == null && a.EstimatedElements == 2, "RM20");
            a = Linked(element, root + "div{font-size:14px;width:100px;height:18px;line-height:1rem;overflow:hidden}");
            RemCheck(failures, Find(a, "TEXT_CLIP") != null, "RM21");
            a = Linked(element, root + "div{font-size:14px;width:100px;height:1rem;line-height:20px;overflow:hidden}");
            RemCheck(failures, Find(a, "TEXT_CLIP") == null && a.EstimatedElements == 1, "RM22");
            a = Linked(element, ":root{--base:20px;font-size:var(--base)}div{width:19rem}");
            RemCheck(failures, OnlyScreen(Find(a, "VIEWPORT"), 360) && Find(a, "STYLE_UNRESOLVED") == null, "RM23");
            a = Linked("<html style='font-size:20px'><body><div>Text</div></body></html>", "html{font-size:16px}body{font-size:14px}div{width:19rem}");
            RemCheck(failures, OnlyScreen(Find(a, "VIEWPORT"), 360), "RM24");
            a = Linked(element, ":root{font-size:1.25rem}div{width:19rem}");
            RemCheck(failures, OnlyScreen(Find(a, "VIEWPORT"), 360), "RM25");
            a = Linked(element, ":root{font-size:clamp(12px,3vw,24px)}div{width:30rem}");
            RemCheck(failures, Find(a, "STYLE_UNRESOLVED") != null && Find(a, "LAYOUT_UNRESOLVED") != null && Find(a, "VIEWPORT") == null && a.EstimatedElements == 0, "RM26");
            a = Linked(element, ":root{font-size:clamp(12px,3vw,24px)}div{font-size:16px;width:500px}");
            RemCheck(failures, OnlyScreen(Find(a, "VIEWPORT"), 360) && a.EstimatedElements == 1, "RM27");
            a = Linked(row, ":root{font-size:calc(12px + 2vw)}div{display:flex;gap:1rem}span{width:180px;flex:none}");
            RemCheck(failures, Find(a, "LAYOUT_UNRESOLVED") != null && Find(a, "VIEWPORT") == null && a.EstimatedElements == 0, "RM28");
            a = Linked(element, ":root{font-size:20px!important}html{font-size:12px}div{width:19rem}");
            RemCheck(failures, OnlyScreen(Find(a, "VIEWPORT"), 360) && !Reports.Build(a, true).Contains("19rem"), "RM29");
            a = Linked(element, ":root{font-size:20px}div{width:18.025rem}");
            RemCheck(failures, Find(a, "VIEWPORT") == null && a.EstimatedElements == 1, "RM30");
            a = Linked(element, ":root{font-size:20px}div{width:18.03rem}");
            RemCheck(failures, OnlyScreen(Find(a, "VIEWPORT"), 360), "RM31");
            a = Linked(element, ":root{font-size:20px}@media(max-width:600px){:root{font-size:calc(10px + 2vw)}}div{width:40rem}");
            RemCheck(failures, OnlyScreen(Find(a, "VIEWPORT"), 768) && OnlyScreen(Find(a, "LAYOUT_UNRESOLVED"), 360) && !a.Incomplete, "RM32");
        }
        internal static string Run()
        {
            List<string> failures = new List<string>();
            Auditor auditor = new Auditor();
            AuditResult result;
            string simple = "<div style='width:20px'></div>";
            result = auditor.Run(Elements(500, simple));
            Check(failures, result.EstimatedElements == 500 && !result.EstimateIncomplete && Command.ExitCode(result) == 0, "D01");
            result = auditor.Run(Elements(501, simple));
            Check(failures, result.EstimatedElements == 500 && result.EstimateIncomplete && Find(result, "VIEWPORT_LIMIT") != null && Command.ExitCode(result) == 2, "D02");
            Check(failures, Reports.Build(result, false).Contains(Reports.EstimateWarning()) && Reports.Build(result, true).Contains(Reports.EstimateWarning()), "D03");
            result = Batch.Review(new List<SourceDocument> { new SourceDocument("test.html", Elements(501, simple)) });
            Check(failures, result.EstimateIncomplete && result.Invalid == 0 && Command.ExitCode(result) == 2, "D04");
            result = Linked(Elements(501, "<div></div>"), "div{width:20px}");
            Finding limit = Find(result, "VIEWPORT_LIMIT");
            Check(failures, result.LinkedSheets == 1 && result.EstimateIncomplete && limit != null && limit.Document == 0 && Command.ExitCode(result) == 2, "D05");
            result = Linked(Elements(500, "<div></div>"), "div{width:20px}");
            Check(failures, result.EstimatedElements == 500 && !result.EstimateIncomplete && Command.ExitCode(result) == 0, "D06");
            result = auditor.Run(Elements(2000, "<div></div>"));
            Check(failures, !result.EstimateIncomplete && Command.ExitCode(result) == 0, "D07");
            result = auditor.Run(Elements(2001, "<div></div>"));
            Check(failures, result.EstimateIncomplete && Command.ExitCode(result) == 2, "D08");
            result = Linked(Elements(260, "<img>") + Elements(501, "<div></div>"), "div{width:20px}");
            Check(failures, result.Limited && result.EstimateIncomplete && result.Items.Count == AuditResult.Limit && result.Counts[0] == 260 && Find(result, "VIEWPORT_LIMIT") == null && Command.ExitCode(result) == 2, "D09");
            Check(failures, Reports.Build(result, false).Contains(Reports.EstimateWarning()) && Reports.Build(result, true).Contains(Reports.EstimateWarning()), "D10");
            StringBuilder many = new StringBuilder();
            for (int i = 0; i < 260; i++) many.Append(".item" + i + "{margin:4px!important}\n");
            result = auditor.Run(many.ToString());
            Check(failures, result.Limited && !result.EstimateIncomplete && result.Counts[2] == 260 && result.Items.Count == 250 && Command.ExitCode(result) == 0, "D11");
            result = auditor.Run(many.ToString() + "button{outline:none}");
            Check(failures, result.Limited && !result.EstimateIncomplete && Find(result, "FOCUS") != null && Command.ExitCode(result) == 1, "D12");
            string css = "p{font-size:16px}\n.wide{width:500px}";
            result = Linked("<div class='wide'>Text</div>", css);
            Finding wide = Find(result, "VIEWPORT");
            Check(failures, wide != null && wide.Document == 1 && wide.Line == 2 && wide.Position == css.IndexOf("width:500px", StringComparison.Ordinal) && wide.Length == "width:500px".Length, "D13");
            Check(failures, result.EstimatedElements == 1 && result.LinkedSheets == 1 && Command.ExitCode(result) == 0, "D14");
            string report = Reports.Build(result, false);
            string checklist = Reports.Build(result, true);
            Check(failures, report.Contains(Reports.Scope()) && checklist.Contains(Reports.Scope()) && Command.Help().Contains(Reports.Scope()), "D15");
            Check(failures, report.Contains(Lang.T("同批次关联样式", "linked styles from this batch")) && !report.Contains(Lang.T("个行内样式元素", "inline-styled elements")), "D16");
            Check(failures, !checklist.Contains("width:500px") && !checklist.Contains("theme.css") && !report.Contains("theme.css"), "D17");
            result = auditor.Run(".sample{background:url(private-review-sample)!important}");
            Check(failures, !Reports.Build(result, false).Contains("private-review-sample") && !Reports.Build(result, true).Contains("private-review-sample"), "D18");
            string valid = "p{color:black;background:white}";
            result = Batch.Review(new List<SourceDocument> { new SourceDocument("a.css", valid.PadRight(200000)) });
            Check(failures, !result.Incomplete && Command.ExitCode(result) == 0, "D19");
            result = Batch.Review(new List<SourceDocument> { new SourceDocument("a.css", valid.PadRight(200001)) });
            Check(failures, result.Invalid == 1 && result.Incomplete && Command.ExitCode(result) == 2, "D20");
            List<SourceDocument> docs = new List<SourceDocument>();
            for (int i = 0; i < Batch.MaxFiles; i++) docs.Add(new SourceDocument("sample" + i + ".css", valid));
            result = Batch.Review(docs);
            Check(failures, result.Documents == 100 && Command.ExitCode(result) == 0, "D21");
            docs.Add(new SourceDocument("extra.css", valid));
            Check(failures, Rejected(docs), "D22");
            docs.Clear();
            string full = valid.PadRight(200000);
            for (int i = 0; i < 20; i++) docs.Add(new SourceDocument("large" + i + ".css", full));
            result = Batch.Review(docs);
            Check(failures, result.Documents == 20 && !result.Incomplete && Command.ExitCode(result) == 0, "D23");
            docs.Add(new SourceDocument("extra.css", "x"));
            Check(failures, Rejected(docs), "D24");
            result = Linked("<p>Text</p>", "p{color:#aaa;background:white}");
            Check(failures, result.ContrastChecks == 1 && Find(result, "CONTRAST") != null && Command.ExitCode(result) == 1, "D25");
            result = Linked("<p>Text</p>", "p{color:black;background:white}");
            Check(failures, result.ContrastChecks == 1 && Find(result, "CONTRAST") == null && Command.ExitCode(result) == 0, "D26");
            AuditResult synthetic = new AuditResult();
            synthetic.EstimateIncomplete = true;
            Check(failures, Command.ExitCode(synthetic) == 2 && !Reports.Build(synthetic, false).Contains(Lang.T("当前规则未发现问题。", "No findings under the current rules.")), "D27");
            result = Batch.Review(new List<SourceDocument> {
                new SourceDocument("first.html", Elements(501, simple)),
                new SourceDocument("second.css", valid)
            });
            Check(failures, result.Documents == 2 && result.EstimateIncomplete && result.ContrastChecks == 1 && Command.ExitCode(result) == 2, "D28");
            RemChecks(failures);
            PageDimensionRegression.Run(failures);
            PageCollectionRegression.Run(failures);
            AcceptanceReview.Finish();
            return failures.Count == 0 ? string.Empty : Lang.T("未通过的交付检查编号　", "Failed delivery checks  ") + string.Join(", ", failures.ToArray());
        }
    }
}

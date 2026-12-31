using System;
using System.Collections.Generic;

namespace JixiangReview
{
    internal static class PageDimensionRegression
    {
        static AuditResult Page(string markup, string css)
        {
            return Batch.Review(new List<SourceDocument> {
                new SourceDocument("page.html", "<link rel='stylesheet' href='theme.css'>" + markup),
                new SourceDocument("theme.css", css)
            });
        }
        static Finding Find(AuditResult result, string code)
        {
            foreach (Finding item in result.Items) if (item.Code == code) return item;
            return null;
        }
        static bool Has(AuditResult result, string code) { return Find(result, code) != null; }
        static bool Only(Finding finding, int width)
        {
            if (finding == null) return false;
            string suffix = " / " + width + " px";
            return finding.Evidence.EndsWith(suffix, StringComparison.Ordinal) && finding.Evidence.IndexOf(" / ", StringComparison.Ordinal) == finding.Evidence.LastIndexOf(" / ", StringComparison.Ordinal);
        }
        static void Check(List<string> failures, bool condition, string id)
        {
            if (!condition) failures.Add(id);
            AcceptanceReview.Record(id + Lang.T(" 页面字号、点击区域与高度约束", " Page typography, targets and height constraints"), condition);
        }
        internal static void Run(List<string> failures)
        {
            string button = "<button class='action'>Save</button>";
            AuditResult a = Page(button, "button{font-size:10px;height:18px}.action{font-size:16px;height:32px}");
            Check(failures, !Has(a, "SMALL_TEXT") && !Has(a, "TARGET") && Command.ExitCode(a) == 0, "PD01");
            a = Page(button, "button{font-size:10px!important;height:18px!important}.action{font-size:16px;height:32px}");
            Check(failures, Has(a, "SMALL_TEXT") && Has(a, "TARGET") && Command.ExitCode(a) == 1, "PD02");
            a = Page("<button style='font-size:16px;height:30px'>Save</button>", "button{font-size:10px;height:18px}");
            Check(failures, !Has(a, "SMALL_TEXT") && !Has(a, "TARGET"), "PD03");
            a = Page(button, "button{font-size:12px;width:24px;height:24px}");
            Check(failures, !Has(a, "SMALL_TEXT") && !Has(a, "TARGET"), "PD04");
            a = Page(button, "button{font-size:11.99px;width:23.99px;height:24px}");
            Check(failures, Has(a, "SMALL_TEXT") && Has(a, "TARGET"), "PD05");
            a = Page(button, "button{height:20px;min-height:24px;width:18px;min-width:24px}");
            Check(failures, !Has(a, "TARGET"), "PD06");
            a = Page(button, "button{height:20px;padding:2px 0;box-sizing:content-box}");
            Check(failures, !Has(a, "TARGET"), "PD07");
            a = Page(button, "button{height:20px;padding:2px 0;box-sizing:border-box}");
            Check(failures, Has(a, "TARGET"), "PD08");
            a = Page(button, "button{height:32px;max-height:22px}");
            Check(failures, Has(a, "TARGET") && Find(a, "TARGET").Position == "button{height:32px;".Length, "PD09");
            a = Page(button, "button{height:32px;max-height:22px;min-height:24px}");
            Check(failures, !Has(a, "TARGET"), "PD10");
            a = Page(button, "button{height:16px;font-size:10px;display:none}");
            Check(failures, !Has(a, "TARGET") && !Has(a, "SMALL_TEXT"), "PD11");
            a = Page("<section>" + button + "</section>", "section{display:none}button{height:16px;font-size:10px}");
            Check(failures, !Has(a, "TARGET") && !Has(a, "SMALL_TEXT"), "PD12");
            a = Page("<section>" + button + "</section>", "section{visibility:hidden}button{height:16px;font-size:10px}");
            Check(failures, !Has(a, "TARGET") && !Has(a, "SMALL_TEXT"), "PD13");
            a = Page("<section>" + button + "</section>", "section{visibility:hidden}button{visibility:visible;height:16px;font-size:10px}");
            Check(failures, Has(a, "TARGET") && Has(a, "SMALL_TEXT"), "PD14");
            a = Page("<input type='hidden'><button hidden>Save</button>", "input,button{height:16px;font-size:10px}");
            Check(failures, !Has(a, "TARGET") && !Has(a, "SMALL_TEXT"), "PD15");
            a = Page(button, "button{height:32px;font-size:16px}@media(max-width:600px){button{height:20px;font-size:10px}}");
            Check(failures, Only(Find(a, "TARGET"), 360) && Only(Find(a, "SMALL_TEXT"), 360), "PD16");
            a = Page(button, "button{height:20px;font-size:10px}@media(max-width:600px){button{display:none}}");
            Finding f = Find(a, "TARGET");
            Check(failures, f != null && !f.Evidence.Contains("360") && f.Evidence.Contains("768") && f.Evidence.Contains("1280"), "PD17");
            a = Page("<section><p>Text</p></section>", "section{font-size:16px}p{font-size:70%}");
            Check(failures, Has(a, "SMALL_TEXT"), "PD18");
            a = Page("<section><p>Text</p></section>", "section{font-size:10px}p{font-size:120%}");
            Check(failures, !Has(a, "SMALL_TEXT"), "PD19");
            a = Page(button, ":root{font-size:20px}button{height:1.2rem;font-size:.6rem}");
            Check(failures, !Has(a, "SMALL_TEXT") && !Has(a, "TARGET"), "PD20");
            a = Page(button, "button{font-size:10px;height:20px}@supports(display:grid){button{font-size:16px;height:32px}}");
            Check(failures, Has(a, "STYLE_UNRESOLVED") && !Has(a, "SMALL_TEXT") && !Has(a, "TARGET"), "PD21");
            string css = "p{font-size:16px}\n.action{height:18px;font-size:10px}";
            a = Page(button, css);
            f = Find(a, "TARGET");
            Finding text = Find(a, "SMALL_TEXT");
            Check(failures, f != null && f.Document == 1 && f.Line == 2 && f.Position == css.IndexOf("height:18px", StringComparison.Ordinal) && f.Length == "height:18px".Length && text != null && text.Document == 1 && text.Line == 2 && text.Position == css.IndexOf("font-size:10px", StringComparison.Ordinal), "PD22");
            a = Page("<p>Text</p>", "button{font-size:10px;height:18px}p{font-size:16px}");
            Check(failures, !Has(a, "TARGET") && !Has(a, "SMALL_TEXT"), "PD23");
            a = new Auditor().Run("button{font-size:10px;height:18px}");
            Check(failures, Has(a, "SMALL_TEXT") && Has(a, "TARGET"), "PD24");
            string markup = "<textarea>First\nSecond</textarea>";
            string start = "textarea{width:180px;font-size:16px;line-height:20px;overflow:hidden;";
            a = Page(markup, start + "height:20px;min-height:40px}");
            Check(failures, !Has(a, "TEXT_CLIP"), "PD25");
            a = Page(markup, start + "height:20px;min-height:38px}");
            Check(failures, Has(a, "TEXT_CLIP"), "PD26");
            a = Page(markup, start + "height:60px;max-height:20px}");
            Check(failures, Has(a, "TEXT_CLIP") && Find(a, "TEXT_CLIP").Position == (start + "height:60px;").Length, "PD27");
            a = Page(markup, start + "max-height:20px}");
            Check(failures, Has(a, "TEXT_CLIP"), "PD28");
            a = Page(markup, start + "max-height:40px}");
            Check(failures, !Has(a, "TEXT_CLIP"), "PD29");
            a = Page(markup, start + "height:20px;max-height:20px;min-height:40px}");
            Check(failures, !Has(a, "TEXT_CLIP"), "PD30");
            a = Page(markup, start + "height:auto;min-height:20px}");
            Check(failures, !Has(a, "TEXT_CLIP"), "PD31");
            a = Page(markup, start + "height:20px;min-height:48px;box-sizing:border-box;padding:4px}");
            Check(failures, !Has(a, "TEXT_CLIP"), "PD32");
            a = Page(markup, start + "height:20px;min-height:46px;box-sizing:border-box;padding:4px}");
            Check(failures, Has(a, "TEXT_CLIP"), "PD33");
            a = Page(markup, start + "max-height:40px;box-sizing:content-box;padding:4px}");
            Check(failures, !Has(a, "TEXT_CLIP"), "PD34");
            a = Page(markup, start + "height:20px;min-height:calc(30px + 2vw)}");
            Check(failures, Has(a, "LAYOUT_UNRESOLVED") && !Has(a, "TEXT_CLIP"), "PD35");
            a = Page(markup, start + "height:60px;max-height:var(--missing)}");
            Check(failures, Has(a, "STYLE_UNRESOLVED") && !Has(a, "TEXT_CLIP"), "PD36");
            a = Page(markup, start + "height:60px}@media(max-width:600px){textarea{max-height:20px}}");
            Check(failures, Only(Find(a, "TEXT_CLIP"), 360), "PD37");
            a = Page(markup, ":root{font-size:20px}" + start + "height:1rem;min-height:2rem}");
            Check(failures, !Has(a, "TEXT_CLIP"), "PD38");
            a = Page(markup, start + "height:60px;max-height:20px;overflow-y:auto}");
            Check(failures, !Has(a, "TEXT_CLIP"), "PD39");
            a = Page(markup, start + "height:20px;min-height:40px!important;min-height:10px}");
            Check(failures, !Has(a, "TEXT_CLIP"), "PD40");
            a = Page(markup, start + "max-height:20px}");
            string checklist = Reports.Build(a, true);
            Check(failures, checklist.Contains("TEXT_CLIP") && !checklist.Contains("First") && !checklist.Contains("max-height:20px") && !checklist.Contains("theme.css"), "PD41");
            a = Page(button, "button{height:20px;font-size:10px;opacity:0}");
            Check(failures, !Has(a, "SMALL_TEXT") && !Has(a, "TARGET"), "PD42");
            a = Page(button, "button{height:20px;border:2px solid black;box-sizing:content-box}");
            Check(failures, !Has(a, "TARGET"), "PD43");
            a = Page(markup, start + "height:20px;min-height:39px}");
            Check(failures, !Has(a, "TEXT_CLIP"), "PD44");
        }
    }
}

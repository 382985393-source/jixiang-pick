using System;
using System.Collections.Generic;
using System.Drawing;

namespace JixiangReview
{
    internal static class PrecisionRegression
    {
        static bool Has(AuditResult result, string code)
        {
            foreach (Finding item in result.Items) if (item.Code == code) return true;
            return false;
        }
        static Finding Find(AuditResult result, string code)
        {
            foreach (Finding item in result.Items) if (item.Code == code) return item;
            return null;
        }
        static void Check(List<string> failures, bool condition, string id)
        {
            if (!condition) failures.Add(id);
            AcceptanceReview.Record("Precision-" + id,condition);
        }
        static AuditResult Page(string markup, string css)
        {
            return Batch.Review(new List<SourceDocument> {
                new SourceDocument("page.html", "<link rel='stylesheet' href='theme.css'>" + markup),
                new SourceDocument("theme.css", css)
            });
        }
        static void FlexChecks(List<string> failures)
        {
            string items = "<div><span class='first'>A</span><span class='second'>B</span></div>";
            string fixedItems = "div{display:flex;gap:16px}span{width:190px;flex-shrink:0}";
            AuditResult a = Page(items, fixedItems);
            Finding viewport = Find(a, "VIEWPORT");
            Check(failures, viewport != null && viewport.Evidence.Contains("360") && !viewport.Evidence.Contains("768") && !viewport.Evidence.Contains("1280") && !Has(a, "LAYOUT_UNRESOLVED"), "FX01");
            a = Page(items, "div{display:flex;gap:16px}span{width:172px;flex:none}");
            Check(failures, !Has(a, "VIEWPORT") && !Has(a, "LAYOUT_UNRESOLVED") && a.EstimatedElements == 2, "FX02");
            a = Page(items, fixedItems + ".first{flex-grow:1}");
            Check(failures, Has(a, "LAYOUT_UNRESOLVED") && !Has(a, "VIEWPORT") && a.EstimatedElements == 0, "FX03");
            a = Page(items, fixedItems + ".second{flex-basis:80px}");
            Check(failures, Has(a, "LAYOUT_UNRESOLVED") && !Has(a, "VIEWPORT"), "FX04");
            a = Page(items, fixedItems + ".second{order:-1}");
            Check(failures, Has(a, "LAYOUT_UNRESOLVED") && !Has(a, "VIEWPORT"), "FX05");
            a = Page(items, fixedItems + ".second{order:0;flex-grow:0;flex-basis:auto}");
            Check(failures, Has(a, "VIEWPORT") && !Has(a, "LAYOUT_UNRESOLVED"), "FX06");
            a = Page(items, "div{display:flex}span{width:190px;flex:0 0 auto}");
            Check(failures, Has(a, "VIEWPORT") && !Has(a, "LAYOUT_UNRESOLVED"), "FX07");
            a = Page(items, "div{display:flex}span{width:190px;flex:0 0 70px}");
            Check(failures, !Has(a, "VIEWPORT") && Has(a, "LAYOUT_UNRESOLVED"), "FX08");
            a = Page(items, "div{display:flex}span{width:190px;flex:0 0}");
            Check(failures, !Has(a, "VIEWPORT") && Has(a, "LAYOUT_UNRESOLVED"), "FX09");
            a = Page(items, "div{display:flex}span{width:190px;flex-grow:1;flex:none}");
            Check(failures, Has(a, "VIEWPORT") && !Has(a, "LAYOUT_UNRESOLVED"), "FX10");
            a = Page(items, "div{display:flex}span{width:190px;flex-grow:1!important;flex:none}");
            Check(failures, !Has(a, "VIEWPORT") && Has(a, "LAYOUT_UNRESOLVED"), "FX11");
            a = Page(items, "div{display:flex}span{width:190px;flex:1 1 0%;flex-grow:0;flex-shrink:0;flex-basis:auto}");
            Check(failures, Has(a, "VIEWPORT") && !Has(a, "LAYOUT_UNRESOLVED"), "FX12");
            a = Page(items, fixedItems + ".second{margin-left:auto}");
            Check(failures, !Has(a, "VIEWPORT") && Has(a, "LAYOUT_UNRESOLVED"), "FX13");
            a = Page(items, fixedItems + "div{flex-wrap:wrap}");
            Check(failures, !Has(a, "VIEWPORT") && Has(a, "LAYOUT_UNRESOLVED"), "FX14");
            a = Page(items, fixedItems + "div{flex-direction:row-reverse}");
            Check(failures, !Has(a, "VIEWPORT") && Has(a, "LAYOUT_UNRESOLVED"), "FX15");
            a = Page(items, fixedItems + "@media(max-width:600px){.second{order:-1}}");
            Finding review = Find(a, "LAYOUT_UNRESOLVED");
            Check(failures, review != null && review.Evidence.Contains("360") && !review.Evidence.Contains("768") && !review.Evidence.Contains("1280") && !Has(a, "VIEWPORT") && a.EstimatedElements == 2, "FX16");
            a = Page(items, fixedItems + "@media(min-width:768px){.second{flex-grow:1}}");
            review = Find(a, "LAYOUT_UNRESOLVED");
            viewport = Find(a, "VIEWPORT");
            Check(failures, review != null && review.Evidence.Contains("768") && review.Evidence.Contains("1280") && !review.Evidence.Contains("360") && viewport != null && viewport.Evidence.Contains("360"), "FX17");
            a = Page(items, fixedItems + "@supports(display:grid){.second{order:-1}}");
            Check(failures, Has(a, "STYLE_UNRESOLVED") && Has(a, "LAYOUT_UNRESOLVED") && !Has(a, "VIEWPORT"), "FX18");
            a = Page(items, fixedItems + ".second{flex-basis:var(--unknown)}");
            Check(failures, Has(a, "STYLE_UNRESOLVED") && !Has(a, "VIEWPORT"), "FX19");
            a = Page(items, fixedItems + ".second{display:none;order:-1}");
            Check(failures, !Has(a, "LAYOUT_UNRESOLVED") && !Has(a, "VIEWPORT") && a.EstimatedElements == 1, "FX20");
            a = Page(items, fixedItems + ".first{color:#aaa;background:white;flex-grow:1}");
            Check(failures, Has(a, "CONTRAST") && Has(a, "LAYOUT_UNRESOLVED") && !Has(a, "VIEWPORT") && Command.ExitCode(a) == 1, "FX21");
            string linked = fixedItems + "\n.second{order:-1}";
            a = Page(items, linked);
            review = Find(a, "LAYOUT_UNRESOLVED");
            Check(failures, review != null && review.Document == 1 && review.Line == 2 && review.Position == linked.IndexOf("order:-1", StringComparison.Ordinal) && review.Length == "order:-1".Length, "FX22");
            Check(failures, !a.Incomplete && Command.ExitCode(a) == 0 && Reports.Build(a, true).Contains("LAYOUT_UNRESOLVED") && !Reports.Build(a, true).Contains("order:-1") && !Reports.Build(a, true).Contains("theme.css"), "FX23");
            a = Page("<div><span><b>Text</b></span><span class='second'>B</span></div>", fixedItems + ".second{flex-grow:1}b{width:500px}");
            Check(failures, Has(a, "LAYOUT_UNRESOLVED") && !Has(a, "VIEWPORT"), "FX24");
            a = Page(items + "<section>Outside</section>", fixedItems + ".first{flex-grow:1}section{width:500px}");
            viewport = Find(a, "VIEWPORT");
            Check(failures, Has(a, "LAYOUT_UNRESOLVED") && viewport != null && viewport.Document == 1 && a.EstimatedElements == 1, "FX25");
            a = Page(items, "div{display:flex;column-gap:30px;gap:0}span{width:180px;flex:none}");
            Check(failures, !Has(a, "VIEWPORT") && !Has(a, "LAYOUT_UNRESOLVED"), "FX26");
            a = Page(items, "div{display:flex;column-gap:30px!important;gap:0}span{width:180px;flex:none}");
            Check(failures, Has(a, "VIEWPORT") && !Has(a, "LAYOUT_UNRESOLVED"), "FX27");
            a = Page(items, fixedItems + ".second{position:fixed;left:0;top:0;height:40px;order:2}");
            Check(failures, !Has(a, "VIEWPORT") && !Has(a, "LAYOUT_UNRESOLVED") && a.EstimatedElements == 2, "FX28");
            a = Page(items, "div{display:flex}span{width:190px;flex:none}.second{flex:1!important;flex-grow:0;flex-shrink:0;flex-basis:auto}");
            Check(failures, !Has(a, "VIEWPORT") && Has(a, "LAYOUT_UNRESOLVED"), "FX29");
            a = Page(items, fixedItems + ".first{--grow:0;flex-grow:var(--grow)}");
            Check(failures, Has(a, "VIEWPORT") && !Has(a, "LAYOUT_UNRESOLVED"), "FX30");
        }
        static void ViewportChecks(List<string> failures)
        {
            AuditResult a = Page("<main><p>Text</p></main>", "main{padding-left:24px}p{width:350px}");
            Finding f = Find(a, "VIEWPORT");
            Check(failures, f != null && f.Evidence.Contains("360") && !f.Evidence.Contains("768") && !f.Evidence.Contains("1280"), "VP01");
            a = Page("<main><p>Text</p></main>", "main{padding-left:24px}p{width:336px}");
            Check(failures, !Has(a, "VIEWPORT"), "VP02");
            string markup = "<div class='a'>A</div><div class='b'>B</div>";
            string css = ".a,.b{position:fixed;width:200px;height:40px;top:0}.a{left:0}.b{right:0}";
            a = Page(markup, css);
            f = Find(a, "FIXED_OVERLAP");
            Check(failures, f != null && f.Evidence.Contains("360") && !f.Evidence.Contains("768") && !f.Evidence.Contains("1280"), "VP03");
            a = Page(markup, css + ".a,.b{width:180px}");
            Check(failures, !Has(a, "FIXED_OVERLAP"), "VP04");
            a = Page("<p>Long text that cannot fit inside this box</p>", "p{width:80px;white-space:nowrap;overflow:hidden;font-size:16px}");
            f = Find(a, "TEXT_CLIP");
            Check(failures, f != null && f.Evidence.Contains("360") && f.Evidence.Contains("768") && f.Evidence.Contains("1280"), "VP05");
            a = Page("<p>Short</p>", "p{width:200px;white-space:nowrap;overflow:hidden;font-size:16px}");
            Check(failures, !Has(a, "TEXT_CLIP"), "VP06");
            a = Page("<p>Long text that cannot fit inside this box</p>", "p{width:80px;line-height:20px;height:20px;overflow:hidden}@media(min-width:768px){p{width:600px}}");
            f = Find(a, "TEXT_CLIP");
            Check(failures, f != null && f.Evidence.Contains("360") && !f.Evidence.Contains("768") && !f.Evidence.Contains("1280"), "VP07");
            a = Page("<div>Text</div>", "div{width:800px}");
            f = Find(a, "VIEWPORT");
            Check(failures, f != null && f.Evidence.Contains("360") && f.Evidence.Contains("768") && !f.Evidence.Contains("1280"), "VP08");
            a = Page("<div>Text</div>", "div{width:1280px}@media(max-width:768px){div{width:100%}}");
            Check(failures, !Has(a, "VIEWPORT") && !a.Incomplete, "VP09");
        }
        internal static string Run()
        {
            List<string> failures = new List<string>();
            Auditor auditor = new Auditor(); AuditResult a; Color color;
            Check(failures, !PageCascade.Transparent("rgb(255,0,0)"), "P01");
            Check(failures, !PageCascade.Transparent("rgb(0,0,0)"), "P02");
            Check(failures, !PageCascade.Transparent("hsl(0,100%,0%)"), "P03");
            Check(failures, PageCascade.Transparent("rgba(255,0,0,0)"), "P04");
            Check(failures, PageCascade.Transparent("rgb(255 0 0 / 0%)"), "P05");
            Check(failures, PageCascade.Transparent("hsla(240,100%,50%,.0)"), "P06");
            Check(failures, !PageCascade.Transparent("rgba(255,0,0,1)"), "P07");
            Check(failures, !PageCascade.Transparent("hsl(0 100% 50% / 100%)"), "P08");
            Check(failures, ReviewPrecision.ColorValue("hsl(0,100%,50%)", out color) && color.R == 255 && color.G == 0 && color.B == 0, "P09");
            Check(failures, ReviewPrecision.ColorValue("hsl(120 100% 50%)", out color) && color.G == 255 && color.R == 0 && color.B == 0, "P10");
            Check(failures, !ReviewPrecision.ColorValue("rgba(0,0,0,.5)", out color), "P11");
            a = Page("<p>Text</p>", "p{color:rgb(255,0,0);background:white}");
            Check(failures, a.ContrastChecks == 1 && Has(a, "CONTRAST"), "P12");
            a = Page("<p>Text</p>", "p{color:rgb(0,0,0);background:white}");
            Check(failures, a.ContrastChecks == 1 && !Has(a, "CONTRAST"), "P13");
            a = Page("<p>Text</p>", "p{color:hsl(0,0%,0%);background:white}");
            Check(failures, a.ContrastChecks == 1 && !Has(a, "CONTRAST"), "P14");
            a = auditor.Run("p{color:hsl(0 100% 50%);background:white}");
            Check(failures, a.ContrastChecks == 1 && Has(a, "CONTRAST"), "P15");
            a = auditor.Run("button{outline:none}button:focus{outline:2px solid blue}button:focus-visible{outline:none}");
            Check(failures, Has(a, "FOCUS"), "K01");
            a = auditor.Run("button{outline:none}button:focus-visible{outline:none}button:focus{outline:2px solid blue}");
            Check(failures, !Has(a, "FOCUS"), "K02");
            a = auditor.Run("button{outline:none}button:focus{outline:2px solid blue!important}button:focus-visible{outline:none}");
            Check(failures, !Has(a, "FOCUS"), "K03");
            a = auditor.Run("button{outline:none}button:focus{outline:2px solid blue}button:focus-visible{outline-color:transparent}");
            Check(failures, Has(a, "FOCUS"), "K04");
            a = auditor.Run("button{outline:none}button:focus{outline:2px solid blue}button:focus-visible{outline-width:0}");
            Check(failures, Has(a, "FOCUS"), "K05");
            a = auditor.Run("button{outline:none}button:focus{box-shadow:0 0 0 3px blue}button:focus-visible{box-shadow:none}");
            Check(failures, Has(a, "FOCUS"), "K06");
            a = auditor.Run("button{outline:none}button:focus{outline:2px solid rgb(255,0,0)}");
            Check(failures, !Has(a, "FOCUS"), "K07");
            a = auditor.Run("button{outline:none}button:focus{outline:2px solid blue}button:focus:focus-visible{outline:none}button:focus-visible{outline:3px solid black}");
            Check(failures, Has(a, "FOCUS"), "K08");
            a = auditor.Run("button{outline:none}button:focus{outline:2px solid blue}button:focus-visible{outline:none;box-shadow:0 0 0 3px red}");
            Check(failures, !Has(a, "FOCUS"), "K09");
            a = Page("<p>Text</p>", ":root{--a:var(--b);--b:var(--a)}p{color:var(--a,#aaa);background:white}");
            Check(failures, Has(a, "STYLE_UNRESOLVED") && a.ContrastChecks == 0 && a.SkippedContrast > 0 && !Has(a, "CONTRAST"), "U01");
            a = Page("<p>Text</p>", "p{color:#aaa;background:white}@media(prefers-color-scheme:dark){p{color:black}}");
            Check(failures, Has(a, "STYLE_UNRESOLVED") && !Has(a, "CONTRAST") && a.SkippedContrast > 0, "U02");
            a = Page("<p data-mode='dark'>Text</p>", "p{color:#aaa;background:white}p[data-mode]{color:black}");
            Check(failures, Has(a, "STYLE_UNRESOLVED") && !Has(a, "CONTRAST"), "U03");
            a = Page("<p>Text</p>", "p{color:var(--missing,#aaa);background:white}");
            Check(failures, Has(a, "CONTRAST") && !Has(a, "STYLE_UNRESOLVED"), "U04");
            a = Page("<p>Text</p>", "p{color:#aaa;background:white}div[data-mode]{color:black}");
            Check(failures, Has(a, "CONTRAST") && a.ContrastChecks == 1, "U05");
            a = Page("<div>Text</div>", "div{width:500px}@supports(display:grid){div{width:100%}}");
            Check(failures, Has(a, "STYLE_UNRESOLVED") && !Has(a, "VIEWPORT"), "U06");
            a = Page("<div>Text</div>", "div{width:500px}@media(max-width:600px){div{width:100%}}");
            Check(failures, !Has(a, "STYLE_UNRESOLVED") && !Has(a, "VIEWPORT"), "U07");
            a = Page("<div><p>Text</p></div>", "div{padding-left:24px}p{width:350px}");
            Check(failures, Has(a, "VIEWPORT"), "G01");
            a = Page("<div>Text</div>", "div{width:350px;margin-left:12px}");
            Check(failures, Has(a, "VIEWPORT"), "G02");
            a = Page("<div>Text</div>", "div{width:360px;border:2px solid black}");
            Check(failures, Has(a, "VIEWPORT"), "G03");
            a = Page("<div>Text</div>", "div{width:360px;border:2px solid black;box-sizing:border-box}");
            Check(failures, !Has(a, "VIEWPORT"), "G04");
            a = Page("<div class='a'>A</div><div class='b'>B</div>", ".a,.b{position:fixed;width:100px;height:40px;bottom:10px}.a{right:0}.b{right:50px}");
            Check(failures, Has(a, "FIXED_OVERLAP"), "G05");
            a = Page("<div class='a'>A</div><div class='b'>B</div>", ".a,.b{position:fixed;width:100px;height:40px;bottom:10px}.a{right:0}.b{right:100px}");
            Check(failures, !Has(a, "FIXED_OVERLAP"), "G06");
            a = Page("<div>Long text that cannot fit inside this box</div>", "div{width:80px;height:16px;line-height:20px;overflow:hidden}");
            Check(failures, Has(a, "TEXT_CLIP"), "G07");
            a = Page("<div><span>A</span><span>B</span></div>", "div{display:flex;gap:16px}span{width:190px;flex-shrink:0}");
            Check(failures, Has(a, "VIEWPORT"), "G08");
            a = Page("<div><span>A</span><span>B</span></div>", "div{display:flex}span{width:190px}");
            Check(failures, Has(a, "LAYOUT_UNRESOLVED") && !Has(a, "VIEWPORT"), "G09");
            a = Page("<div>Text</div>", "div{width:360px}");
            Check(failures, !Has(a, "VIEWPORT"), "G10");
            FlexChecks(failures);
            ViewportChecks(failures);
            return failures.Count == 0 ? string.Empty : Lang.T("未通过的精度检查编号　", "Failed precision checks  ") + string.Join(", ", failures.ToArray());
        }
    }
}

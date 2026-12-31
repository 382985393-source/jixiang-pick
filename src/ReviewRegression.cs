using System;
using System.Collections.Generic;
using System.Text;

namespace JixiangReview
{
    static class ReviewRegression
    {
        static string T(string zh, string en)
        {
            return Lang.T(zh, en);
        }

        static bool Has(AuditResult result, string code)
        {
            foreach (Finding item in result.Items)
                if (item.Code == code) return true;
            return false;
        }

        static Finding Find(AuditResult result, string code)
        {
            foreach (Finding item in result.Items) if (item.Code == code) return item;
            return null;
        }

        static AuditResult Review(string html, string css)
        {
            List<SourceDocument> documents = new List<SourceDocument>();
            documents.Add(new SourceDocument("page.html", "<link rel='stylesheet' href='theme.css'>" + html));
            documents.Add(new SourceDocument("theme.css", css));
            return Batch.Review(documents);
        }

        static void Check(List<string> failures, bool condition, string id)
        {
            if (!condition) failures.Add(id);
            AcceptanceReview.Record("Review-" + id,condition);
        }

        static void TextareaChecks(List<string> failures)
        {
            Auditor auditor = new Auditor();
            string html = "<textarea style='color:#aaa;background:white;width:500px'>Text</textarea>";
            AuditResult a = auditor.Run(html);
            Finding contrast = Find(a, "CONTRAST"), viewport = Find(a, "VIEWPORT");
            Check(failures, contrast != null && a.ContrastChecks == 1 && Command.ExitCode(a) == 1, "TA01");
            Check(failures, viewport != null && viewport.Evidence.Contains("360") && !viewport.Evidence.Contains("768") && !viewport.Evidence.Contains("1280") && a.EstimatedElements == 1, "TA02");
            Check(failures, contrast != null && contrast.Position == html.IndexOf("color:#aaa", StringComparison.Ordinal) && contrast.Length == "color:#aaa".Length && viewport != null && viewport.Position == html.IndexOf("width:500px", StringComparison.Ordinal), "TA03");
            a = auditor.Run("<textarea style='width:360px;color:black;background:white'></textarea>");
            Check(failures, a.ContrastChecks == 1 && !Has(a, "CONTRAST") && !Has(a, "VIEWPORT") && a.EstimatedElements == 1 && Command.ExitCode(a) == 0, "TA04");
            a = auditor.Run("<textarea><img><style>p{width:800px}</style> style='width:999px'</textarea><p>Text</p>");
            Check(failures, !Has(a, "ALT") && !Has(a, "VIEWPORT") && a.EstimatedElements == 0, "TA05");
            a = Review("<section><textarea class='note'>Text</textarea></section>", "section{padding-left:20px}\n.note{width:350px;color:#aaa;background:white}");
            viewport = Find(a, "VIEWPORT"); contrast = Find(a, "CONTRAST");
            Check(failures, viewport != null && viewport.Document == 1 && viewport.Line == 2 && contrast != null && contrast.Document == 1 && a.LinkedSheets == 1, "TA06");
            a = Review("<textarea id='note' style='color:black;width:100%'>Text</textarea>", "#note{color:#aaa;background:white;width:500px}");
            Check(failures, a.ContrastChecks == 1 && !Has(a, "CONTRAST") && !Has(a, "VIEWPORT"), "TA07");
            a = Review("<textarea style='color:black'>Text</textarea>", "textarea{color:#aaa!important;background:white}");
            Check(failures, Has(a, "CONTRAST") && a.ContrastChecks == 1, "TA08");
            a = auditor.Run("<textarea style='display:none;color:#aaa;background:white;width:500px'>Text</textarea>");
            Check(failures, !Has(a, "CONTRAST") && !Has(a, "VIEWPORT") && a.ContrastChecks == 0 && a.EstimatedElements == 0, "TA09");
            a = auditor.Run("<textarea style='width:100px;height:20px;line-height:20px;overflow:hidden'>First\nSecond</textarea>");
            Check(failures, Has(a, "TEXT_CLIP"), "TA10");
            a = auditor.Run("<textarea style='width:100px;height:20px;line-height:20px;overflow:hidden'>\nFirst</textarea>");
            Check(failures, !Has(a, "TEXT_CLIP"), "TA11");
            a = auditor.Run("<textarea style='width:500px'>Text");
            Check(failures, Has(a, "TAG") && Command.ExitCode(a) == 1, "TA12");
            string linkedHtml = "<link rel='stylesheet' href='theme.css'>\n<textarea style='width:500px'>Text</textarea>";
            a = Batch.Review(new List<SourceDocument> { new SourceDocument("page.html", linkedHtml), new SourceDocument("theme.css", "textarea{background:white;color:black}") });
            viewport = Find(a, "VIEWPORT");
            Check(failures, viewport != null && viewport.Document == 0 && viewport.Line == 2 && viewport.Position == linkedHtml.IndexOf("width:500px", StringComparison.Ordinal), "TA13");
            a = auditor.Run("<textarea style='width:80px;white-space:nowrap;overflow:hidden'>PrivateSampleTextForReview</textarea>");
            Check(failures, Has(a, "TEXT_CLIP") && !Reports.Build(a, true).Contains("PrivateSampleTextForReview") && !Reports.Build(a, false).Contains("PrivateSampleTextForReview"), "TA14");
        }

        static void OverflowChecks(List<string> failures)
        {
            string markup = "<p>Long text that cannot fit inside this box</p>";
            string horizontal = "p{width:80px;white-space:nowrap;font-size:16px;";
            string vertical = "p{width:80px;height:20px;line-height:20px;font-size:16px;";
            AuditResult a = Review(markup, horizontal + "overflow:hidden auto}");
            Check(failures, Has(a, "TEXT_CLIP"), "OV01");
            a = Review(markup, horizontal + "overflow:auto hidden}");
            Check(failures, !Has(a, "TEXT_CLIP"), "OV02");
            a = Review(markup, vertical + "overflow:auto hidden}");
            Check(failures, Has(a, "TEXT_CLIP"), "OV03");
            a = Review(markup, vertical + "overflow:hidden auto}");
            Check(failures, !Has(a, "TEXT_CLIP"), "OV04");
            a = Review(markup, horizontal + "overflow-x:visible;overflow:hidden auto}");
            Check(failures, Has(a, "TEXT_CLIP"), "OV05");
            a = Review(markup, horizontal + "overflow:hidden auto;overflow-x:visible}");
            Check(failures, !Has(a, "TEXT_CLIP"), "OV06");
            a = Review(markup, horizontal + "overflow-x:visible!important;overflow:hidden auto}");
            Check(failures, !Has(a, "TEXT_CLIP"), "OV07");
            a = Review(markup, horizontal + "overflow:hidden auto!important;overflow-x:visible}");
            Check(failures, Has(a, "TEXT_CLIP"), "OV08");
            a = Review(markup, vertical + "overflow-y:visible;overflow:visible clip}");
            Check(failures, Has(a, "TEXT_CLIP"), "OV09");
            a = Review(markup, vertical + "overflow:visible clip;overflow-y:visible}");
            Check(failures, !Has(a, "TEXT_CLIP"), "OV10");
            a = Review(markup, vertical + "overflow-y:hidden!important;overflow:visible visible}");
            Check(failures, Has(a, "TEXT_CLIP"), "OV11");
            a = Review(markup, horizontal + "overflow:clip visible}");
            Check(failures, Has(a, "TEXT_CLIP"), "OV12");
            a = Review(markup, horizontal + "overflow:hidden;overflow-x:unset}");
            Check(failures, !Has(a, "TEXT_CLIP"), "OV13");
            a = Review("<p class='note'>Long text that cannot fit inside this box</p>", ".note{overflow-x:visible}" + horizontal + "overflow:hidden auto}");
            Check(failures, !Has(a, "TEXT_CLIP"), "OV14");
            a = Review("<p class='note'>Long text that cannot fit inside this box</p>", ".note{overflow:hidden auto}" + horizontal + "overflow-x:visible}");
            Check(failures, Has(a, "TEXT_CLIP"), "OV15");
            a = Review(markup, horizontal + "overflow:var(--missing)}");
            Check(failures, Has(a, "STYLE_UNRESOLVED") && !Has(a, "TEXT_CLIP"), "OV16");
            a = Review(markup, horizontal + "overflow:hidden visible auto}");
            Check(failures, !Has(a, "TEXT_CLIP") && Has(a, "LAYOUT_UNRESOLVED"), "OV17");
            a = Review("<p>短文</p>", "p{width:32px;font-size:16px;white-space:nowrap;overflow:hidden auto}");
            Check(failures, !Has(a, "TEXT_CLIP"), "OV18");
            a = Review("<p>短文</p>", "p{width:30px;font-size:16px;white-space:nowrap;overflow:hidden auto}");
            Check(failures, Has(a, "TEXT_CLIP"), "OV19");
            a = Review("<p>Short</p>", "p{width:100px;height:20px;line-height:20px;overflow:auto hidden}");
            Check(failures, !Has(a, "TEXT_CLIP"), "OV20");
            a = Review(markup, horizontal + "overflow:visible visible}@media(max-width:600px){p{overflow-x:hidden}}");
            Finding clip = Find(a, "TEXT_CLIP");
            Check(failures, clip != null && clip.Evidence.Contains("360") && !clip.Evidence.Contains("768") && !clip.Evidence.Contains("1280"), "OV21");
            a = Review("<div>" + markup + "</div>", "div{overflow:hidden auto}" + horizontal + "overflow-x:inherit}");
            Check(failures, Has(a, "TEXT_CLIP"), "OV22");
            a = Review(markup, horizontal + "--axes:hidden auto;overflow:var(--axes)}");
            Check(failures, Has(a, "TEXT_CLIP") && !Has(a, "STYLE_UNRESOLVED"), "OV23");
        }

        static void FontChecks(List<string> failures)
        {
            string markup = "<div><p>Text</p></div>";
            string pair = "color:#888;background:white;";
            AuditResult a = Review(markup, "div{font-size:32px}p{" + pair + "font-size:75%}");
            Check(failures, a.ContrastChecks == 1 && !Has(a, "CONTRAST") && !Has(a, "STYLE_UNRESOLVED"), "FS01");
            a = Review(markup, "div{font-size:30px}p{" + pair + "font-size:75%}");
            Check(failures, Has(a, "CONTRAST") && Command.ExitCode(a) == 1, "FS02");
            a = Review(markup, "div{font-size:12px}p{" + pair + "font-size:150%}");
            Check(failures, Has(a, "CONTRAST") && a.ContrastChecks == 1, "FS03");
            a = Review("<section><div><p>Text</p></div></section>", "section{font-size:40px}div{font-size:75%}p{" + pair + "font-size:80%}");
            Check(failures, !Has(a, "CONTRAST") && a.ContrastChecks == 1, "FS04");
            a = Review("<section><div><p>Text</p></div></section>", "section{font-size:32px}div{font-size:75%}p{" + pair + "}");
            Check(failures, !Has(a, "CONTRAST") && a.ContrastChecks == 1, "FS05");
            a = Review("<section><div><p>Text</p></div></section>", "section{font-size:32px}div{font-size:75%}p{" + pair + "font-size:inherit}");
            Check(failures, !Has(a, "CONTRAST") && a.ContrastChecks == 1, "FS06");
            a = Review(markup, "div{font-size:40px}p{" + pair + "font-size:initial}");
            Check(failures, Has(a, "CONTRAST"), "FS07");
            a = Review(markup, ":root{font-size:20px}div{font-size:120%}p{" + pair + "font-size:100%}");
            Check(failures, !Has(a, "CONTRAST") && a.ContrastChecks == 1, "FS08");
            a = Review("<html><body><p>Text</p></body></html>", "html{font-size:125%}body{font-size:120%}p{" + pair + "font-size:100%}");
            Check(failures, !Has(a, "CONTRAST") && a.ContrastChecks == 1, "FS09");
            a = Review(markup, "div{font-size:32px}p{" + pair + "--ratio:75%;font-size:var(--ratio)}");
            Check(failures, !Has(a, "CONTRAST") && a.ContrastChecks == 1 && !Has(a, "STYLE_UNRESOLVED"), "FS10");
            a = Review(markup, "div{font-size:clamp(14px,3vw,32px)}p{" + pair + "font-size:75%}");
            Check(failures, Has(a, "STYLE_UNRESOLVED") && a.ContrastChecks == 0 && a.SkippedContrast == 1 && !Has(a, "CONTRAST"), "FS11");
            a = Review(markup, "div{font-size:clamp(14px,3vw,32px)}p{" + pair + "font-size:24px}");
            Check(failures, Has(a, "STYLE_UNRESOLVED") && a.ContrastChecks == 1 && !Has(a, "CONTRAST"), "FS12");
            a = Review(markup, "div{font-size:32px}p{" + pair + "font-size:75%}@media(max-width:600px){div{font-size:20px}}");
            Finding f = Find(a, "CONTRAST");
            Check(failures, f != null && f.Evidence.Contains("360") && !f.Evidence.Contains("768") && !f.Evidence.Contains("1280") && a.ContrastChecks == 2, "FS13");
            a = Review("<div><p>中文文字</p></div>", "div{font-size:32px}p{font-size:75%;width:80px;white-space:nowrap;overflow:hidden}");
            Check(failures, Has(a, "TEXT_CLIP"), "FS14");
            a = Review("<div><p>中文文字</p></div>", "div{font-size:12px}p{font-size:150%;width:80px;white-space:nowrap;overflow:hidden}");
            Check(failures, !Has(a, "TEXT_CLIP"), "FS15");
            a = Review("<div><p>中文文字</p></div>", "div{font-size:calc(12px + 2vw)}p{font-size:100%;width:30px;white-space:nowrap;overflow:hidden}");
            Check(failures, Has(a, "STYLE_UNRESOLVED") && !Has(a, "TEXT_CLIP"), "FS16");
            a = Review(markup, "div{font-size:25px}p{" + pair + "font-size:75%;font-weight:700}");
            Check(failures, !Has(a, "CONTRAST") && a.ContrastChecks == 1, "FS17");
            a = Review(markup, "div{font-size:24px}p{" + pair + "font-size:75%;font-weight:700}");
            Check(failures, Has(a, "CONTRAST"), "FS18");
            a = Review(markup, "div{font-size:32px}p{" + pair + "font-size:.75em}");
            Check(failures, !Has(a, "CONTRAST") && a.ContrastChecks == 1, "FS19");
            a = Review(markup, ":root{font-size:20px}div{font-size:12px}p{" + pair + "font-size:1.2rem}");
            Check(failures, !Has(a, "CONTRAST") && a.ContrastChecks == 1, "FS20");
            a = Review(markup, "div{font-size:32px}p{" + pair + "font-size:75%!important;font-size:50%}");
            Check(failures, !Has(a, "CONTRAST") && a.ContrastChecks == 1, "FS21");
            a = Review(markup, "div{font-size:var(--missing)}p{" + pair + "font-size:100%}");
            Check(failures, Has(a, "STYLE_UNRESOLVED") && a.ContrastChecks == 0 && a.SkippedContrast > 0 && !Has(a, "CONTRAST"), "FS22");
            a = Review(markup, "div{font-size:32px}\np{" + pair + "font-size:calc(50% + 2px)}");
            f = Find(a, "STYLE_UNRESOLVED");
            Check(failures, f != null && f.Document == 1 && f.Line == 2 && !Reports.Build(a, true).Contains("calc(50% + 2px)"), "FS23");
            a = Review("<div><textarea style='font-size:75%;color:#888;background:white'>Text</textarea></div>", "div{font-size:32px}");
            Check(failures, a.ContrastChecks == 1 && !Has(a, "CONTRAST"), "FS24");
        }

        public static string Run()
        {
            List<string> failures = new List<string>();
            Auditor auditor = new Auditor();
            AuditResult result;

            result = auditor.Run(".spinner{animation:spin 1s infinite}@media(max-width:480px){@media(prefers-reduced-motion:reduce){.spinner{animation:none}}}");
            Check(failures, Has(result, "MOTION"), "M01");

            result = auditor.Run(".spinner{animation:spin 1s infinite}@media(prefers-reduced-motion:reduce){.spinner{animation:none}}");
            Check(failures, !Has(result, "MOTION"), "M02");

            result = auditor.Run(".spinner{animation:spin 1s infinite}@media(prefers-reduced-motion:reduce){@media(max-width:480px){.spinner{animation:none}}}");
            Check(failures, Has(result, "MOTION"), "M03");

            result = auditor.Run(".spinner{animation:spin 1s infinite!important}@media(prefers-reduced-motion:reduce){.spinner{animation:none}}");
            Check(failures, Has(result, "MOTION"), "M04");

            result = auditor.Run("button{outline:none}button:focus-visible{outline:2px solid blue;outline-color:transparent}");
            Check(failures, Has(result, "FOCUS"), "F01");

            result = auditor.Run("button{outline:none}button:focus-visible{outline-color:transparent;outline:2px solid blue}");
            Check(failures, !Has(result, "FOCUS"), "F02");

            result = auditor.Run("button{outline:none}button:focus-visible{outline:2px solid blue;outline-color:rgba(0,0,0,0)}");
            Check(failures, Has(result, "FOCUS"), "F03");

            result = auditor.Run("button{outline:none}button:focus-visible{outline:2px solid blue!important;outline-color:transparent}");
            Check(failures, !Has(result, "FOCUS"), "F04");

            result = auditor.Run("button{outline:none}button:focus-visible{outline:2px solid blue;outline-width:0}");
            Check(failures, Has(result, "FOCUS"), "F05");

            result = auditor.Run("button{outline:none}button:focus-visible{outline:2px solid blue;outline-color:#0000;box-shadow:0 0 0 3px blue}");
            Check(failures, !Has(result, "FOCUS"), "F06");

            result = auditor.Run("p{color:#aaa;background:linear-gradient(red,blue);background-color:#fff}");
            Check(failures, result.ContrastChecks == 0 && result.SkippedContrast == 1 && !Has(result, "CONTRAST"), "C01");

            result = auditor.Run("p{color:#aaa;background:url(sample.png) center;background-color:white}");
            Check(failures, result.ContrastChecks == 0 && result.SkippedContrast == 1, "C02");

            result = auditor.Run("p{color:#aaa;background:linear-gradient(red,blue);background-color:white;background-image:none}");
            Check(failures, result.ContrastChecks == 1 && Has(result, "CONTRAST"), "C03");

            result = auditor.Run("p{color:#aaa;background-image:linear-gradient(red,blue);background:white}");
            Check(failures, result.ContrastChecks == 1 && Has(result, "CONTRAST"), "C04");

            result = auditor.Run("p{color:#aaa;background-image:linear-gradient(red,blue)!important;background:white}");
            Check(failures, result.ContrastChecks == 0 && result.SkippedContrast == 1, "C05");

            result = Review("<p class='caption'>Text</p>", "p{background:white}.caption{color:#aaa}");
            Check(failures, Has(result, "CONTRAST") && result.ContrastChecks > 0, "S01");

            result = Review("<p id='primary' class='caption'>Text</p>", "#primary{color:#111}.caption{color:#aaa;background:white}");
            Check(failures, !Has(result, "CONTRAST") && result.ContrastChecks > 0, "S02");

            result = Review("<p id='primary' class='caption'>Text</p>", "#primary{color:#111}.caption{color:#aaa!important;background:white}");
            Check(failures, Has(result, "CONTRAST"), "S03");

            result = Review("<section class='panel'><p>Text</p></section>", ".panel{background:white;color:#aaa}p{font-size:16px}");
            Check(failures, Has(result, "CONTRAST"), "S04");

            result = Review("<section class='panel'><p class='caption'>Text</p></section>", ".panel{background:white}.caption{color:#aaa}");
            Check(failures, Has(result, "CONTRAST"), "S05");

            result = Review("<p class='caption' style='color:#111'>Text</p>", ".caption{color:#aaa;background:white}");
            Check(failures, !Has(result, "CONTRAST") && result.ContrastChecks > 0, "S06");

            result = Review("<div class='wide'>Text</div>", ".wide{width:500px}");
            Check(failures, Has(result, "VIEWPORT"), "L01");

            result = Review("<div class='wide'>Text</div>", ".wide{width:500px;max-width:100%}");
            Check(failures, !Has(result, "VIEWPORT"), "L02");

            result = Review("<div class='one'>A</div><div class='two'>B</div>", ".one,.two{position:fixed;width:100px;height:40px;top:10px}.one{left:0}.two{left:50px}");
            Check(failures, Has(result, "FIXED_OVERLAP"), "L03");

            result = Review("<div class='one'>A</div><div class='two'>B</div>", ".one,.two{position:fixed;width:100px;height:40px;top:10px}.one{left:0}.two{left:100px}");
            Check(failures, !Has(result, "FIXED_OVERLAP"), "L04");

            result = Review("<div class='wide'>Text</div>", ".wide{width:500px}@media(max-width:600px){.wide{width:100%}}");
            Check(failures, !Has(result, "VIEWPORT"), "L05");

            string valid = "p{color:#111;background:#fff}";
            result = auditor.Run(valid + new string(' ', 200000 - valid.Length));
            Check(failures, result.Error == null && Command.ExitCode(result) == 0, "B01");
            result = auditor.Run(valid + new string(' ', 200001 - valid.Length));
            Check(failures, result.Error != null && Command.ExitCode(result) == 2, "B02");
            result = auditor.Run("button{outline:none}");
            Check(failures, Command.ExitCode(result) == 1, "B03");

            List<SourceDocument> documents = new List<SourceDocument>();
            documents.Add(new SourceDocument("a.css", valid));
            documents.Add(new SourceDocument("b.css", ""));
            result = Batch.Review(documents);
            Check(failures, result.Invalid == 1 && Command.ExitCode(result) == 2, "B04");

            StringBuilder bulk = new StringBuilder();
            for (int i = 0; i < 260; i++) bulk.Append(".item" + i + "{color:red!important}\n");
            bulk.Append("button{outline:none}");
            result = auditor.Run(bulk.ToString());
            Check(failures, result.Limited && result.Items.Count == 250 && result.Counts[2] == 260 && result.Counts[0] == 1 && Has(result, "FOCUS"), "B05");

            result = auditor.Run(".card{background:url(sample-private-image)!important}");
            Check(failures, !Reports.Build(result, true).Contains("sample-private-image") && !Reports.Build(result, false).Contains("sample-private-image"), "B06");

            documents.Clear();
            documents.Add(new SourceDocument("page.html", "<link rel='stylesheet' href='theme.css'><p>Text</p>"));
            documents.Add(new SourceDocument("theme.css", "p{color:#aaa;background:white}"));
            documents.Add(new SourceDocument("theme.css", "p{color:#111;background:white}"));
            result = Batch.Review(documents);
            Check(failures, result.LinkedSheets == 0 && Has(result, "LINK_UNRESOLVED"), "B07");

            TextareaChecks(failures);
            OverflowChecks(failures);
            FontChecks(failures);
            return failures.Count == 0 ? string.Empty : T("未通过的回归检查编号　", "Failed regression checks  ") + string.Join(", ", failures.ToArray());
        }
    }
}

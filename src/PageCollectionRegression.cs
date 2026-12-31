using System.Collections.Generic;
using System.Text;
namespace JixiangReview
{
    internal static class PageCollectionRegression
    {
        static void Check(List<string> failures, bool passed, string id)
        {
            if (!passed) failures.Add(id);
            AcceptanceReview.Record(id + Lang.T(" 页面与独立样式", " Page and standalone styles"), passed);
        }
        static int Count(AuditResult a, string code)
        {
            int n = 0; foreach (Finding f in a.Items) if (f.Code == code) n++; return n;
        }
        static bool Clear(AuditResult a)
        {
            return !a.Incomplete && a.Counts[0] == 0 && !a.Limited && Count(a,"CLIPPING")==0 && Count(a,"TEXT_CLIP")==0;
        }
        internal static void Run(List<string> failures)
        {
            Auditor engine = new Auditor();
            string css = "textarea{color:#aaa;background:#fff}";
            string markup = "<style>"+css+"</style><textarea";
            AuditResult a = engine.Run(markup+">A</textarea>");
            Check(failures,a.ContrastChecks==1 && Count(a,"CONTRAST")==1,"PC01");
            a = engine.Run(markup+" style='color:black'>A</textarea>");
            Check(failures,Clear(a) && a.ContrastChecks==1,"PC02");
            a = engine.Run(markup+" style='display:none'>A</textarea>");
            Check(failures,Clear(a) && a.ContrastChecks==0,"PC03");
            a = Batch.Review(new List<SourceDocument> {
                new SourceDocument("index.html","<link rel='stylesheet' href='a.css'><textarea style='color:black'>A</textarea>"),
                new SourceDocument("a.css",css) });
            Check(failures,Clear(a) && a.LinkedSheets==1 && a.ContrastChecks==1,"PC04");
            StringBuilder many = new StringBuilder(), repeated = new StringBuilder();
            for (int i=0;i<270;i++) {
                many.Append("button.x"+i+"{font-size:8px;width:9px}");
                repeated.Append("button{font-size:8px;width:9px}");
            }
            Check(failures,Clear(engine.Run("<style>"+many+"</style><p>OK</p>")),"PC05");
            Check(failures,Clear(engine.Run("<style>"+repeated+"button{font-size:16px;width:120px}</style><button>OK</button>")),"PC06");
            a = engine.Run(many.ToString());
            Check(failures,!a.Incomplete && a.Limited && a.Items.Count==250 && a.Counts[0]>=270 && Command.ExitCode(a)==1,"PC07");
            css = "p{overflow:hidden;height:8px}";
            Check(failures,Clear(engine.Run("<style>"+css+"p{min-height:100px}</style><p>A</p>")),"PC08");
            Check(failures,Clear(engine.Run("<style>"+css+"p{height:120px}</style><p>A</p>")),"PC09");
            Check(failures,Clear(engine.Run("<style>"+css+"p{display:none}</style><p>A</p>")),"PC10");
            Check(failures,Count(engine.Run(css),"CLIPPING")==1,"PC11");
            Check(failures,Count(engine.Run("<style>"+css+"</style><p>Visible text</p>"),"TEXT_CLIP")==1,"PC12");
        }
    }
}

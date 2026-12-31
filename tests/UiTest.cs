using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;
namespace JixiangReview
{
    static class UiTest
    {
        [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint tid);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr obj,int key,StringBuilder info,int bytes,out int need);
        const BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
        static string capture;
        static void Snapshot(Form f,string tag)
        {
            if(string.IsNullOrEmpty(capture)) return;
            using(var bmp=new Bitmap(f.ClientSize.Width,f.ClientSize.Height))
            {
                using(var g=Graphics.FromImage(bmp))
                {
                    IntPtr dc=g.GetHdc();
                    try { if(!PrintWindow(f.Handle,dc,1)) throw new InvalidOperationException("PrintWindow"); }
                    finally {g.ReleaseHdc(dc);}
                }
                bmp.Save(capture+"-"+tag+".png",System.Drawing.Imaging.ImageFormat.Png);
            }
        }
        static Assembly app;
        static int failures=0;
        static object Call(object o,string name,params object[] args) { return o.GetType().GetMethod(name,F).Invoke(o,args); }
        static T Get<T>(object o,string name) {return (T)o.GetType().GetField(name,F).GetValue(o);}
        static void Set(object o,string name,object value) {o.GetType().GetField(name,F).SetValue(o,value);}
        static void Verify(bool ok,string title)
        {
            Console.WriteLine((ok?"OK ":"FAIL ")+title);
            if(!ok) failures++;
        }
        static void Pump() {Application.DoEvents();Thread.Sleep(15);Application.DoEvents();}
        static Form Create(string name,params object[] args)
        {
            var form=(Form)Activator.CreateInstance(app.GetType("JixiangReview."+name),args);
            form.ShowInTaskbar=false;form.Show();Pump();
            return form;
        }
        static bool Fits(Control root)
        {
            bool ok=true;
            foreach(Control c in root.Controls)
            {
                if (!c.Visible)continue;
                if(c is Button || c is ComboBox || c is RichTextBox || c is ListView || c is TextBox)
                {
                    bool fits=c.Width>12 && c.Height>10 && root.ClientRectangle.Contains(c.Bounds);
                    if (!fits) Console.WriteLine(c.GetType().Name+" "+c.Bounds+" outside "+root.ClientRectangle);
                    ok&=fits;
                }
                ok&=Fits(c);
            }
            return ok;
        }
        static void CheckUI(int pct)
        {
            using(Form f=Create("ReviewForm"))
            {
                float dpi;
                using(var g=f.CreateGraphics())dpi=g.DpiX;
                if(pct!=100) {
                    float factor=pct*.96f/dpi;
                    f.AutoScaleMode=AutoScaleMode.None;f.Scale(new SizeF(factor,factor)); Pump();
                } else {
                    Console.WriteLine("Native DPI "+dpi+" / "+f.DeviceDpi);
                    Verify(dpi==f.DeviceDpi,"window and graphics DPI match");
                    Snapshot(f,"empty");
                }
                Call(f,"Example");Pump();
                var list=Get<ListView>(f,"list"); var filter=Get<ComboBox>(f,"filter");
                var editor=Get<RichTextBox>(f,"editor"); var copy=Get<Button>(f,"copy");
                var status=Get<Label>(f,"status");var assist=Get<Button>(f,"assistant");
                var n=list.Items.Count;
                Verify(Fits(f) && list.ClientSize.Height>65 && editor.ClientSize.Height>80 && n>1,(pct==100?"native layout ":"simulated bounds "+pct+"% ")+f.ClientSize+" example "+n);
                if(pct!=100)return;
                Snapshot(f,"example");
                filter.SelectedIndex=1;Pump();
                bool high=true;
                foreach(ListViewItem it in list.Items)high &= Get<int>(it.Tag,"Level")==0;
                Verify(high && list.Items.Count>0 && list.Items.Count<n,"priority filter");
                filter.SelectedIndex=0;Pump();
                string value="";
                Set(f,"WriteClipboard",new Action<string>(delegate(string text){value=text;}));
                copy.PerformClick();Verify(value.Contains("#86b9f0")||value.Contains("11px"),"full report");
                value="";assist.PerformClick();Verify(value.Length>65&&!value.Contains("#86b9f0")&&!value.Contains("11px"),"redacted checklist");
                Set(f,"WriteClipboard",new Action<string>(delegate { throw new ExternalException(); }));
                copy.PerformClick();Verify((status.Text.Contains("剪贴板")||status.Text.Contains("Clipboard unavailable")) && n==list.Items.Count && editor.TextLength>0,"clipboard failure, retained results");
                bool asked=false;
                Set(f,"ConfirmDiscard",new Func<string,bool>(delegate {asked=true;return false;}));
                editor.Text="p{color:black;background:white}"; Pump();
                Verify(!copy.Enabled && list.Items.Count==0,"edit invalidates report");
                Call(f,"ClearInput"); Verify(asked && editor.TextLength>0,"cancel replace"); asked=false;
                f.Close();Pump();Verify(asked&&!f.IsDisposed,"cancel closing unsaved edits");
                var doc=app.GetType("JixiangReview.SourceDocument");
                var docs=(IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(doc));
                docs.Add(Activator.CreateInstance(doc,new object[]{"page.html","<link rel='stylesheet' href='base.css'><textarea>Hello</textarea>"}));
                docs.Add(Activator.CreateInstance(doc,new object[]{"base.css","\ntextarea{color:#aaa;background:white}"}));
                Call(f,"SetDocuments",docs);
                Call(f,"OnKeyDown",new KeyEventArgs(Keys.Control|Keys.Enter));Pump();
                Verify(list.Items.Count>0 && copy.Enabled,"Ctrl+Enter");
                editor.Focus();Pump();Call(f,"OnKeyDown",new KeyEventArgs(Keys.F6));Pump();
                Verify(list.Focused,"F6 to results");
                foreach(ListViewItem it in list.Items)it.Selected=Get<string>(it.Tag,"Code")=="CONTRAST";
                Call(list,"OnKeyDown",new KeyEventArgs(Keys.Enter));Pump();
                Verify(editor.Focused && editor.SelectedText=="color:#aaa" && Get<int>(f,"active")==1,"Enter linked sheet selection");
            }
        }
        static void Render()
        {
            using(Form f=Create("AcceptanceForm",new List<string>()))
            {
                Call(f,"StartRendering");var until=DateTime.UtcNow.AddSeconds(65);
                while(Get<bool>(f,"running") && DateTime.UtcNow<until)Pump();
                Console.WriteLine(Call(f,"BuildRecord"));
                for(int screen=0;screen<3;screen++)Console.WriteLine(Call(f,"RenderingSummary",screen));
                int measured=0;
                foreach(object m in Get<Array>(f,"measurements"))if(Convert.ToInt32(Get<object>(m,"State"))==1)measured++;
                Verify(measured>0 && measured==Get<Array>(f,"measurements").Length,"all rendering checks measured and matched "+measured);
                f.Close();
            }
        }
        [STAThread] static int Main(string[] args)
        {
            int need; var buf=new StringBuilder(128);
            if(args.Length<4 || !GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,buf,256,out need) || buf.ToString()!=args[2] || !args[2].StartsWith("UiTest")) return 3;
            Console.SetOut(new StreamWriter(args[3],false,new UTF8Encoding(false)){AutoFlush=true});
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            if(Environment.GetEnvironmentVariable("JIXIANG_UI_CAPTURE")=="1")capture=Path.ChangeExtension(args[3],null);
            app=Assembly.LoadFrom(Path.GetFullPath(args[0]));
            if(args[1]=="all" || args[1]=="ui")
                foreach(int pct in new int[]{100,125,150,200})try{CheckUI(pct);}catch(Exception e){Console.WriteLine(e);failures++;}
            if(args[1]=="all" || args[1]=="render")try{Render();}catch(Exception e){Console.WriteLine(e);failures++;}
            return failures==0?0:2;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

namespace JixiangReview
{
    internal static class AcceptanceReview
    {
        static readonly List<string> records = new List<string>();
        static int passed, failed;
        static bool rechecking;
        static string T(string zh, string en) { return Lang.T(zh, en); }
        static bool Enabled(string name)
        {
            return string.Equals(Environment.GetEnvironmentVariable(name), "1", StringComparison.Ordinal);
        }
        internal static void Begin()
        {
            records.Clear();
            passed = failed = 0;
            records.Add(T("中文版本 · 交付回归", "English build / Delivery regression"));
        }
        static string Group(string id)
        {
            if (id.StartsWith("RM", StringComparison.Ordinal) || id.StartsWith("PD", StringComparison.Ordinal)) return "";
            int n;
            if (id.Length < 2 || !int.TryParse(id.Substring(1), out n)) return "";
            if (n <= 10) return T("页面处理边界与未完成状态", "Page limits and incomplete status");
            if (n <= 12) return T("明细上限与优先级", "Detail limit and priority");
            if (n <= 14) return T("关联样式与定位", "Linked styles and source location");
            if (n <= 16) return T("检查范围说明", "Review scope");
            if (n <= 18) return T("报告脱敏", "Report redaction");
            if (n <= 24) return T("输入大小与数量边界", "Input size and count limits");
            if (n <= 26) return T("对比度与退出码", "Contrast and exit codes");
            return T("未完成检查与混合批次", "Incomplete review and mixed batches");
        }
        internal static void Record(string id, bool success)
        {
            if (success) passed++; else failed++;
            records.Add(id + "  " + (success ? T("通过", "Passed") : T("失败", "Failed")) + "  " + Group(id));
        }
        internal static string Recheck()
        {
            if (rechecking) return T("复核正在运行。", "A recheck is running.");
            List<string> previous = new List<string>(records);
            int oldPassed = passed, oldFailed = failed;
            rechecking = true;
            try
            {
                string baseline = SelfTest.Run();
                string delivery = DeliveryRegression.Run();
                StringBuilder result = new StringBuilder();
                result.AppendLine(T("本次进程内完整复核", "Full in-process recheck"));
                result.AppendLine(T("基础、功能及精度回归  ", "Baseline, feature and precision checks  ") + (baseline.Length == 0 ? T("通过", "Passed") : baseline));
                result.AppendLine(T("交付、根字号和页面尺寸回归  ", "Delivery, root font and page dimension checks  ") + (delivery.Length == 0 ? T("通过", "Passed") : delivery));
                foreach (string line in records) result.AppendLine(line);
                result.AppendLine(baseline.Length == 0 && delivery.Length == 0 && failed == 0 ? T("进程内复核通过。", "In-process recheck passed.") : T("进程内复核存在失败项。", "The in-process recheck has failures."));
                result.AppendLine(T("实际进程退出码需在命令结束后核对。", "Verify the actual process exit code after the command finishes."));
                return result.ToString();
            }
            catch (Exception)
            {
                return T("完整复核未完成，请单独运行 --self-test。", "Full recheck incomplete. Run --self-test separately.");
            }
            finally
            {
                records.Clear(); records.AddRange(previous);
                passed = oldPassed; failed = oldFailed; rechecking = false;
            }
        }
        internal static void Finish()
        {
            records.Add(T("交付回归合计 ", "Delivery checks ") + (passed + failed) + T("  通过 ", "  Passed ") + passed + T("  失败 ", "  Failed ") + failed);
            if (rechecking) return;
            bool desktop = Enabled("JIXIANG_ACCEPTANCE");
            if (desktop || Enabled("JIXIANG_TEST_DETAILS"))
            {
                foreach (string line in records) Console.WriteLine(line);
            }
            if (!desktop) return;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (AcceptanceForm form = new AcceptanceForm(records))
            {
                form.ShowDialog();
                Console.WriteLine(form.BuildRecord());
            }
        }
    }

    internal sealed class AcceptanceForm : Form
    {
        sealed class Sample
        {
            internal string Name, Markup, Css, Code, Kind;
            internal int ExpectedWidth, ExpectedHeight, ExpectedLeft, RemUnits;
            internal Sample(string name, string markup, string css, string code, string kind, int width, int height, int left)
            {
                Name = name; Markup = markup; Css = css; Code = code; Kind = kind;
                ExpectedWidth = width; ExpectedHeight = height; ExpectedLeft = left;
            }
        }
        sealed class ManualCheck
        {
            internal string Steps;
            internal int State, RequiredDpi, ObservedDpi;
        }
        enum Verdict { Pending, Match, FalsePositive, FalseNegative, Unmeasurable, Uncertain }
        sealed class Measurement
        {
            internal Verdict State;
            internal string Detail;
        }
        static string T(string zh, string en) { return Lang.T(zh, en); }
        readonly int[] widths = new int[] { 360, 768, 1280 };
        readonly List<Sample> samples = new List<Sample>();
        readonly List<string> delivery;
        readonly ListView manual = new ListView();
        readonly TextBox instruction = new TextBox();
        readonly TextBox output = new TextBox();
        readonly TextBox regression = new TextBox();
        readonly Button render = new Button();
        readonly Button stop = new Button();
        readonly Button recheck = new Button();
        readonly Panel browserHost = new Panel();
        readonly Timer timer = new Timer();
        readonly Label desktopStatus = new Label();
        readonly Label renderingStatus = new Label();
        Measurement[] measurements;
        WebBrowser browser;
        ReviewForm review;
        int current, generation;
        bool running, checking;
        DateTime deadline;
        string expectedId;
        string renderingNote = "";
        string recheckRecord = "";

        public AcceptanceForm(List<string> records)
        {
            SuspendLayout();
            delivery = new List<string>(records);
            Text = T("即象小挑 · 本地验收", "Jixiang UI Review / Local verification");
            Font = new Font(T("Microsoft YaHei UI", "Segoe UI"), 9f);
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1020, 740);
            MinimumSize = new Size(780, 580);
            TableLayoutPanel root = Grid(3);
            root.Padding = new Padding(12);
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            Controls.Add(root);
            Label intro = new Label(); intro.Dock = DockStyle.Fill; intro.TextAlign = ContentAlignment.MiddleLeft;
            intro.Text = T("仅记录本次验收。桌面操作由验收人员确认，渲染只使用内置样例。关闭后不自动保存。", "Session-only results. Confirm desktop checks manually. Rendering uses built-in samples only. Closing does not save records.");
            root.Controls.Add(intro, 0, 0);
            TabControl tabs = new TabControl(); tabs.Dock = DockStyle.Fill; root.Controls.Add(tabs, 0, 1);
            TabPage desktop = new TabPage(T("桌面操作", "Desktop"));
            TabPage rendering = new TabPage(T("页面对照", "Rendering"));
            TabPage machine = new TabPage(T("交付回归", "Delivery regression"));
            tabs.TabPages.Add(desktop); tabs.TabPages.Add(rendering); tabs.TabPages.Add(machine);
            TableLayoutPanel desk = Grid(5); desktop.Controls.Add(desk);
            desk.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            desk.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            desk.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            desk.RowStyles.Add(new RowStyle(SizeType.Absolute, 110));
            desk.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            FlowLayoutPanel launch = Bar(); desk.Controls.Add(launch, 0, 0);
            launch.Controls.Add(MakeButton(T("打开检查窗口", "Open review window"), delegate { OpenReview(); }));
            desktopStatus.Dock = DockStyle.Fill; desktopStatus.TextAlign = ContentAlignment.MiddleLeft;
            desktopStatus.AccessibleName = T("桌面验收统计", "Desktop verification totals");
            desk.Controls.Add(desktopStatus, 0, 1);
            manual.Dock = DockStyle.Fill; manual.View = View.Details; manual.FullRowSelect = true;
            manual.MultiSelect = false; manual.HideSelection = false; manual.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            manual.AccessibleName = T("桌面验收项目", "Desktop verification items");
            manual.Columns.Add(T("状态", "Status"), 130); manual.Columns.Add(T("验收项目", "Check"), 490);
            manual.SelectedIndexChanged += delegate { ShowInstruction(); };
            manual.Resize += delegate {
                if (manual.Columns.Count == 2)
                {
                    manual.Columns[0].Width = Math.Max(120, TextRenderer.MeasureText(State(2), manual.Font).Width + 26);
                    manual.Columns[1].Width = Math.Max(220, manual.ClientSize.Width - manual.Columns[0].Width - SystemInformation.VerticalScrollBarWidth - 8);
                }
            };
            desk.Controls.Add(manual, 0, 2);
            ConfigureText(instruction); instruction.AccessibleName = T("操作及预期结果", "Steps and expected result"); desk.Controls.Add(instruction, 0, 3);
            FlowLayoutPanel marks = Bar(); desk.Controls.Add(marks, 0, 4);
            marks.Controls.Add(MakeButton(T("人工确认通过", "Confirm pass"), delegate { Mark(1); }));
            marks.Controls.Add(MakeButton(T("人工确认失败", "Confirm failure"), delegate { Mark(2); }));
            marks.Controls.Add(MakeButton(T("恢复待测", "Reset to pending"), delegate { Mark(0); }));
            AddManual(T("示例加载与重新检查", "Example and rerun"), T("载入示例，核对问题列表和统计。修改源码后确认旧结果清空、复制按钮禁用。按 Ctrl+Enter 重新检查，确认结果更新。", "Load the example and inspect findings and totals. Edit the source, verify stale findings clear and copy actions disable, then press Ctrl+Enter and verify updated results."));
            AddManual(T("等级筛选与空结果", "Priority filters and empty results"), T("逐一选择三个等级和全部等级，核对列表和详情。输入 p{color:black;background:white} 后检查空结果。筛选不得改变总数。", "Select each priority and all priorities. Verify rows and details. Review p{color:black;background:white} to check the empty state. Filtering must preserve totals."));
            AddManual(T("跨文件定位", "Cross-file location"), T("同时打开已授权的页面及其引用的唯一同名样式文件。选择样式文件中的问题并按回车，核对输入编号、行号和声明选区。", "Open an authorized page with its uniquely named linked stylesheet. Press Enter on a stylesheet finding and verify the input number, line and selected declaration."));
            AddManual(T("剪贴板复制与脱敏", "Clipboard and redaction"), T("分别复制示例报告和修复清单，在允许使用的本地文本框中核对内容。清单不得含原始声明值。复制会替换剪贴板内容。", "Copy the sample report and checklist separately and inspect them in an approved local text field. The checklist must omit raw declaration values. Copying replaces clipboard contents."));
            AddManual(T("剪贴板不可用", "Clipboard unavailable"), T("仅在剪贴板确实不可用时尝试复制，核对可重试提示、输入和结果仍保留。未遇到该情况请保持待测。", "Only when the clipboard is unavailable, try copying. Verify a retry message and retained source and findings. Leave pending if the condition cannot be reproduced."));
            AddManual(T("未保存编辑保护", "Unsaved edits"), T("编辑示例，依次尝试清空、载入示例、打开其他文件和关闭。每次取消并确认编辑保留。最后仅对测试输入确认放弃。", "Edit the example. Try clearing, loading the example, opening other files and closing. Cancel each action and confirm edits remain. Discard only test input at the end."));
            AddManual(T("键盘操作", "Keyboard access"), T("用 Tab 和 Shift+Tab 移动焦点，检查焦点可见。验证 Ctrl+O、Ctrl+Enter、F1、F6 和回车定位。", "Move focus with Tab and Shift+Tab and check its visibility. Verify Ctrl+O, Ctrl+Enter, F1, F6 and Enter to locate."));
            AddDpi(125, 120); AddDpi(150, 144); AddDpi(200, 192);
            if (manual.Items.Count > 0) manual.Items[0].Selected = true;
            UpdateDesktopStatus();
            TableLayoutPanel page = Grid(4); rendering.Controls.Add(page);
            page.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            page.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
            FlowLayoutPanel runBar = Bar(); page.Controls.Add(runBar, 0, 0);
            render.Text = T("开始渲染对照", "Run rendering checks"); render.AutoSize = true; render.Height = 34;
            render.Click += delegate { StartRendering(); }; runBar.Controls.Add(render);
            stop.Text = T("停止", "Stop"); stop.AutoSize = true; stop.Height = 34; stop.Enabled = false;
            stop.Click += delegate { StopRendering(true); }; runBar.Controls.Add(stop);
            renderingStatus.Dock = DockStyle.Fill; renderingStatus.TextAlign = ContentAlignment.MiddleLeft;
            renderingStatus.AccessibleName = T("各视口渲染统计", "Rendering totals by viewport");
            page.Controls.Add(renderingStatus, 0, 1);
            ConfigureText(output); output.AccessibleName = T("渲染对照记录", "Rendering comparison results");
            output.Text = T("尚未运行。仅使用内置页面，不加载用户源码。视口或布局能力无法确认时标为无法测量。", "Not run. Only built-in pages are loaded. User source is excluded. Unconfirmed viewport sizes or layout support are marked unmeasurable.");
            page.Controls.Add(output, 0, 2);
            browserHost.Dock = DockStyle.Fill; browserHost.AutoScroll = true; browserHost.BorderStyle = BorderStyle.FixedSingle; page.Controls.Add(browserHost, 0, 3);
            TableLayoutPanel checks = Grid(2); machine.Controls.Add(checks);
            checks.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            checks.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            FlowLayoutPanel checkBar = Bar(); checks.Controls.Add(checkBar, 0, 0);
            recheck.Text = T("完整复核", "Run full recheck"); recheck.AutoSize = true; recheck.Height = 34;
            recheck.Click += delegate { RunRecheck(); }; checkBar.Controls.Add(recheck);
            ConfigureText(regression); regression.AccessibleName = T("交付回归记录", "Delivery regression record");
            checks.Controls.Add(regression, 0, 1); RefreshRegression();
            FlowLayoutPanel footer = Bar(); root.Controls.Add(footer, 0, 2);
            footer.Controls.Add(MakeButton(T("复制验收记录", "Copy verification record"), delegate { CopyRecord(); }));
            footer.Controls.Add(MakeButton(T("关闭", "Close"), delegate { Close(); }));
            timer.Interval = 150; timer.Tick += delegate { Poll(); };
            FormClosing += delegate(object sender, FormClosingEventArgs e) {
                if (checking) { e.Cancel = true; return; }
                if (review != null && !review.IsDisposed)
                {
                    review.Close();
                    if (!review.IsDisposed) { e.Cancel = true; return; }
                }
                StopRendering(true);
            };
            FormClosed += delegate { timer.Dispose(); };
            CreateSamples(); ResetMeasurements();
            ResumeLayout(true);
            Shown += delegate { ShowInstruction(); UpdateDesktopStatus(); };
        }
        void RefreshRegression()
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine(T("首次运行的交付回归", "Initial delivery regression"));
            foreach (string line in delivery) b.AppendLine(line);
            b.AppendLine();
            b.AppendLine(recheckRecord.Length == 0 ? T("完整复核待测。", "Full recheck pending.") : recheckRecord);
            b.AppendLine(T("中文和英文版需分别运行 --self-test。命令结束后核对实际退出码，0 表示通过，2 表示失败或未完成。", "Run --self-test separately in both language builds. Verify the actual exit code after completion. Zero indicates success and two indicates failure or an incomplete run."));
            regression.Text = b.ToString();
        }
        void RunRecheck()
        {
            if (checking || running) return;
            if (recheckRecord.Length > 0 && MessageBox.Show(this, T("重新复核将替换上次复核记录，是否继续？", "Replace the previous recheck record?"), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            checking = true; recheck.Enabled = false; render.Enabled = false;
            Cursor = Cursors.WaitCursor;
            try
            {
                regression.Text = T("正在复核全部内置检查。", "Running all built-in checks.");
                regression.Refresh();
                recheckRecord = AcceptanceReview.Recheck();
                RefreshRegression();
                int at = regression.Text.IndexOf(recheckRecord, StringComparison.Ordinal);
                if (at >= 0) { regression.SelectionStart = at; regression.SelectionLength = 0; regression.ScrollToCaret(); }
            }
            finally
            {
                checking = false; recheck.Enabled = true; render.Enabled = true; Cursor = Cursors.Default;
            }
        }
        static TableLayoutPanel Grid(int rows)
        {
            TableLayoutPanel p = new TableLayoutPanel(); p.Dock = DockStyle.Fill; p.ColumnCount = 1; p.RowCount = rows;
            p.Padding = new Padding(8); p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); return p;
        }
        static FlowLayoutPanel Bar()
        {
            FlowLayoutPanel p = new FlowLayoutPanel(); p.Dock = DockStyle.Fill; p.AutoScroll = true; p.WrapContents = false; return p;
        }
        static Button MakeButton(string title, EventHandler action)
        {
            Button b = new Button(); b.Text = title; b.AutoSize = true; b.Height = 34; b.Padding = new Padding(5, 2, 5, 2); b.Click += action; return b;
        }
        static void ConfigureText(TextBox box)
        {
            box.Dock = DockStyle.Fill; box.Multiline = true; box.ReadOnly = true; box.ScrollBars = ScrollBars.Vertical; box.BackColor = Color.White; box.MaxLength = 1000000;
        }
        static string State(int state)
        {
            return state == 1 ? T("人工通过", "Manual pass") : state == 2 ? T("人工失败", "Manual failure") : T("待测", "Pending");
        }
        void AddManual(string name, string steps)
        {
            ListViewItem row = new ListViewItem(State(0)); row.SubItems.Add(name);
            row.Tag = new ManualCheck { Steps = steps }; manual.Items.Add(row);
        }
        void AddDpi(int percent, int dpi)
        {
            string scale = percent.ToString(CultureInfo.InvariantCulture) + "%";
            AddManual(T("高分辨率缩放 ", "High DPI scaling ") + scale,
                T("在实际 ", "At actual ") + scale + T(" 缩放下打开检查窗口，分别核对正常和最小窗口中的按钮、列表、筛选、状态、详情及键盘焦点。确认系统缩放与窗口显示一致。无法核实时保持待测。", " scaling, open the review window and inspect actions, list, filters, status, details and keyboard focus at normal and minimum window sizes. Confirm the system scale and window appearance. Leave pending if unverified."));
            ((ManualCheck)manual.Items[manual.Items.Count - 1].Tag).RequiredDpi = dpi;
        }
        int CurrentDpi()
        {
            if (review == null || review.IsDisposed || !review.Visible || !review.IsHandleCreated || review.WindowState == FormWindowState.Minimized) return 0;
            try { using (Graphics graphics = review.CreateGraphics()) return (int)Math.Round(graphics.DpiX); }
            catch (Exception) { return 0; }
        }
        void ShowInstruction()
        {
            if (manual.SelectedItems.Count == 0) { instruction.Text = ""; return; }
            ManualCheck item = (ManualCheck)manual.SelectedItems[0].Tag;
            instruction.Text = item.Steps;
            if (item.RequiredDpi > 0)
            {
                int dpi = CurrentDpi();
                instruction.Text += Environment.NewLine + T("窗口报告的 DPI ", "Window-reported DPI ") + (dpi == 0 ? T("无法确认", "Unavailable") : dpi.ToString(CultureInfo.InvariantCulture)) + T("。仍需人工核对实际系统缩放。", ". Verify the actual system scale manually.");
            }
        }
        string DesktopSummary()
        {
            int pass = 0, fail = 0;
            foreach (ListViewItem row in manual.Items)
            {
                int state = ((ManualCheck)row.Tag).State;
                if (state == 1) pass++; else if (state == 2) fail++;
            }
            return T("人工通过 ", "Manual pass ") + pass + T("  失败 ", "  Failed ") + fail + T("  待测 ", "  Pending ") + (manual.Items.Count - pass - fail);
        }
        void UpdateDesktopStatus() { desktopStatus.Text = DesktopSummary(); }
        void Mark(int state)
        {
            if (manual.SelectedItems.Count == 0) return;
            ListViewItem row = manual.SelectedItems[0]; ManualCheck item = (ManualCheck)row.Tag;
            int dpi = item.RequiredDpi == 0 ? 0 : CurrentDpi();
            if (state == 1 && item.RequiredDpi > 0 && dpi != item.RequiredDpi)
            {
                ShowInstruction();
                MessageBox.Show(this, T("检查窗口报告的 DPI 与目标不符或无法读取。请核实实际缩放，暂时保留原状态。", "The review window DPI is unavailable or differs from the target. Verify the scale. The previous status is retained."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            item.State = state; item.ObservedDpi = state == 0 ? 0 : dpi;
            row.Text = State(state);
            row.ForeColor = state == 1 ? Color.DarkGreen : state == 2 ? Color.DarkRed : SystemColors.WindowText;
            UpdateDesktopStatus(); ShowInstruction();
        }
        void OpenReview()
        {
            if (review == null || review.IsDisposed) review = new ReviewForm();
            if (!review.Visible) review.Show(this);
            if (review.WindowState == FormWindowState.Minimized) review.WindowState = FormWindowState.Normal;
            review.Activate(); ShowInstruction();
        }
        void CreateSamples()
        {
            string nested = "<div id='parent'><div id='target'>A</div></div>";
            samples.Add(new Sample(T("父容器偏移", "Parent offset"), nested, "#parent{padding-left:24px}#target{width:350px}", "VIEWPORT", "offset", 350, 0, 24));
            samples.Add(new Sample(T("父容器恰好容纳", "Exact parent fit"), nested, "#parent{padding-left:24px}#target{width:336px}", "VIEWPORT", "offset", 336, 0, 24));
            string flex = "<div id='row'><div id='first'>A</div><div id='target'>B</div></div>";
            string flexCss = "#row{display:-ms-flexbox;display:flex}#first,#target{-ms-flex:none;flex:none;width:190px}";
            samples.Add(new Sample(T("弹性排列", "Flex row"), flex, flexCss, "VIEWPORT", "flex", 190, 0, 0));
            samples.Add(new Sample(T("弹性排列边界", "Flex boundary"), flex, flexCss.Replace("190px", "180px"), "VIEWPORT", "flex", 180, 0, 0));
            string fixedMarkup = "<div id='first'>A</div><div id='target'>B</div>";
            string fixedCss = "#first,#target{position:fixed;top:20px;width:200px;height:40px}#first{left:0}#target{right:0}";
            samples.Add(new Sample(T("固定元素重叠", "Fixed overlap"), fixedMarkup, fixedCss, "FIXED_OVERLAP", "fixed", 200, 40, 0));
            samples.Add(new Sample(T("固定元素相接", "Touching fixed boxes"), fixedMarkup, fixedCss.Replace("200px", "180px"), "FIXED_OVERLAP", "fixed", 180, 40, 0));
            string longText = "<div id='target'>Long text that cannot fit inside this narrow box</div>";
            string clip = "#target{width:80px;font-size:16px;line-height:20px;white-space:nowrap;overflow:hidden}";
            samples.Add(new Sample(T("长文字截断", "Long text clipping"), longText, clip, "TEXT_CLIP", "clip", 80, 0, 0));
            samples.Add(new Sample(T("短文字容纳", "Short text fit"), "<div id='target'>OK</div>", clip, "TEXT_CLIP", "clip", 80, 0, 0));
            samples.Add(new Sample(T("多行文字截断", "Multiline clipping"), longText, "#target{width:80px;height:20px;font-size:16px;line-height:20px;overflow:hidden}", "TEXT_CLIP", "vertical", 80, 20, 0));
            string single = "<div id='target'>A</div>";
            samples.Add(new Sample(T("根字号换算", "Root font conversion"), single, "html{font-size:20px}#target{font-size:14px;width:19rem}", "VIEWPORT", "offset", 380, 0, 0) { RemUnits = 19 });
            samples.Add(new Sample(T("根字号宽度边界", "Root font width boundary"), single, "html{font-size:20px}#target{font-size:14px;width:18rem}", "VIEWPORT", "offset", 360, 0, 0) { RemUnits = 18 });
            samples.Add(new Sample(T("根字号容器偏移", "Root font parent offset"), nested, "html{font-size:20px}#parent{padding-left:1rem}#target{width:342px}", "VIEWPORT", "offset", 342, 0, 20));
            string twoLines = "<div id='target'>First\nSecond</div>";
            string constrained = "#target{width:180px;font-size:16px;line-height:20px;white-space:pre;overflow:hidden;";
            samples.Add(new Sample(T("最小高度容纳两行", "Minimum height fits two lines"), twoLines, constrained + "height:20px;min-height:40px}", "TEXT_CLIP", "vertical", 180, 40, 0));
            samples.Add(new Sample(T("最小高度仍不足", "Minimum height remains insufficient"), twoLines, constrained + "height:20px;min-height:38px}", "TEXT_CLIP", "vertical", 180, 38, 0));
            samples.Add(new Sample(T("最大高度截断", "Maximum height clipping"), twoLines, constrained + "height:60px;max-height:20px}", "TEXT_CLIP", "vertical", 180, 20, 0));
            samples.Add(new Sample(T("最大高度恰好容纳", "Maximum height exact fit"), twoLines, constrained + "max-height:40px}", "TEXT_CLIP", "vertical", 180, 40, 0));
            samples.Add(new Sample(T("最小高度优先", "Minimum height takes precedence"), twoLines, constrained + "height:20px;max-height:20px;min-height:40px}", "TEXT_CLIP", "vertical", 180, 40, 0));
            string action = "<button id='target'>OK</button>";
            string control = "button{width:80px;padding:0;border:0;box-sizing:border-box;font-size:14px;height:18px}";
            samples.Add(new Sample(T("点击高度被覆盖", "Overridden target height"), action, control + "#target{height:32px}", "TARGET", "target", 80, 32, 0));
            samples.Add(new Sample(T("点击高度边界", "Target height boundary"), action, control + "#target{min-height:24px}", "TARGET", "target", 80, 24, 0));
            samples.Add(new Sample(T("点击高度不足", "Small target height"), action, control + "#target{height:23px}", "TARGET", "target", 80, 23, 0));
        }
        static string VerdictText(Verdict verdict)
        {
            switch (verdict)
            {
                case Verdict.Match: return T("一致", "Match");
                case Verdict.FalsePositive: return T("误报", "False positive");
                case Verdict.FalseNegative: return T("漏报", "False negative");
                case Verdict.Unmeasurable: return T("无法测量", "Unmeasurable");
                case Verdict.Uncertain: return T("静态结果待复核", "Static result uncertain");
                default: return T("待测", "Pending");
            }
        }
        void ResetMeasurements()
        {
            measurements = new Measurement[widths.Length * samples.Count];
            for (int i = 0; i < measurements.Length; i++) measurements[i] = new Measurement { State = Verdict.Pending, Detail = "" };
            current = 0; renderingNote = ""; UpdateRenderingStatus();
        }
        string RenderingSummary(int screen)
        {
            int[] count = new int[6];
            int start = screen * samples.Count;
            for (int i = start; i < start + samples.Count; i++) count[(int)measurements[i].State]++;
            return widths[screen].ToString(CultureInfo.InvariantCulture) + " px  " + T("一致 ", "Match ") + count[1] + T("  误报 ", "  FP ") + count[2] + T("  漏报 ", "  FN ") + count[3] + T("  无法测量 ", "  Unmeasurable ") + count[4] + T("  待复核 ", "  Uncertain ") + count[5] + T("  待测 ", "  Pending ") + count[0];
        }
        void UpdateRenderingStatus()
        {
            StringBuilder totals = new StringBuilder();
            for (int i = 0; i < widths.Length; i++)
            {
                if (i > 0) totals.AppendLine();
                totals.Append(RenderingSummary(i));
            }
            renderingStatus.Text = totals.ToString();
        }
        void StartRendering()
        {
            if (running || checking) return;
            bool previous = false;
            foreach (Measurement item in measurements) if (item.State != Verdict.Pending) { previous = true; break; }
            if (previous && MessageBox.Show(this, T("重新运行会替换本次渲染记录，是否继续？", "Running again replaces the current rendering results. Continue?"), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            ResetMeasurements(); running = true; render.Enabled = false; recheck.Enabled = false; stop.Enabled = true; generation++;
            output.Clear();
            try
            {
                browser = new WebBrowser(); browser.AllowWebBrowserDrop = false;
                browser.IsWebBrowserContextMenuEnabled = false; browser.WebBrowserShortcutsEnabled = false;
                browser.ScriptErrorsSuppressed = true; browser.ScrollBarsEnabled = false;
                browser.MinimumSize = new Size(1, 1);
                browser.Navigating += delegate(object sender, WebBrowserNavigatingEventArgs e) {
                    if (e.Url == null || !string.Equals(e.Url.AbsoluteUri, "about:blank", StringComparison.OrdinalIgnoreCase)) e.Cancel = true;
                };
                browser.NewWindow += delegate(object sender, System.ComponentModel.CancelEventArgs e) { e.Cancel = true; };
                browserHost.Controls.Add(browser); NextSample();
            }
            catch (Exception)
            {
                renderingNote = T("本地页面组件不可用，未测项目保留待测。", "Local rendering is unavailable. Untested checks remain pending.");
                output.AppendText(renderingNote + Environment.NewLine); StopRendering(false);
            }
        }
        static string BaseCss()
        {
            return "html,body{margin:0;padding:0;border:0;overflow:hidden}body{font-family:Arial;font-size:16px}";
        }
        void NextSample()
        {
            if (!running) return;
            if (current >= measurements.Length)
            {
                renderingNote = T("已处理全部内置样例，请核对各项结果。", "All built-in samples were processed. Review individual results.");
                output.AppendText(renderingNote + Environment.NewLine); StopRendering(false); return;
            }
            int width = widths[current / samples.Count];
            Sample sample = samples[current % samples.Count];
            expectedId = "probe" + generation.ToString(CultureInfo.InvariantCulture) + "x" + current.ToString(CultureInfo.InvariantCulture);
            int height = width == 768 ? 1024 : 800;
            browserHost.AutoScrollPosition = Point.Empty;
            browser.Location = Point.Empty; browser.Size = new Size(width, height);
            string css = BaseCss() + "#" + expectedId + "{display:block;width:100%;height:0;margin:0;padding:0;border:0}" + sample.Css;
            // The legacy browser can quantize a 20px root to 19.95 CSS px at 175% DPI.
            // A separate, clipped ruler measures its rem conversion without altering the sample.
            string ruler = sample.RemUnits == 0 ? "" :
                "<div style='position:absolute;left:0;top:0;width:0;height:0;overflow:hidden;visibility:hidden'>" +
                "<div id='remRuler' style='width:100rem;height:1px'></div></div>";
            string html = "<!DOCTYPE html><html><head><meta http-equiv='X-UA-Compatible' content='IE=edge'><style>" + css + "</style></head><body><div id='" + expectedId + "'></div>" + sample.Markup + ruler + "</body></html>";
            deadline = DateTime.UtcNow.AddSeconds(5);
            browser.DocumentText = html; timer.Start();
        }
        string Prefix(int index)
        {
            return widths[index / samples.Count].ToString(CultureInfo.InvariantCulture) + " px  " + samples[index % samples.Count].Name + "  ";
        }
        static Rectangle ElementBounds(HtmlElement element)
        {
            Rectangle r = element.OffsetRectangle;
            HtmlElement parent = element.OffsetParent; int depth = 0;
            while (parent != null && depth++ < 20)
            {
                Rectangle p = parent.OffsetRectangle; r.Offset(p.Left, p.Top); parent = parent.OffsetParent;
            }
            if (parent != null) throw new InvalidOperationException();
            return r;
        }
        static bool Applies(Finding finding, int width, out bool parsed)
        {
            parsed = false;
            string evidence = finding.Evidence ?? "";
            if (!evidence.EndsWith(" px", StringComparison.Ordinal)) return false;
            string[] parts = evidence.Substring(0, evidence.Length - 3).Split(new string[] { " / " }, StringSplitOptions.None);
            bool applies = false;
            for (int i = parts.Length - 1; i >= 1; i--)
            {
                int n;
                if (!int.TryParse(parts[i].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out n)) break;
                if (n != 360 && n != 768 && n != 1280) { parsed = false; return false; }
                parsed = true;
                if (n == width) applies = true;
            }
            return applies;
        }
        static bool Predicted(Sample sample, int width, out bool known)
        {
            string html = "<!DOCTYPE html><html><head><style>" + BaseCss() + sample.Css + "</style></head><body>" + sample.Markup + "</body></html>";
            AuditResult result = new Auditor().Run(html);
            known = !result.Incomplete && !result.Limited && result.EstimatedElements > 0;
            bool predicted = false;
            foreach (Finding f in result.Items)
            {
                bool uncertain = f.Code == "STYLE_UNRESOLVED" || f.Code == "LAYOUT_UNRESOLVED";
                if (!uncertain && f.Code != sample.Code) continue;
                bool parsed;
                bool applies = Applies(f, width, out parsed);
                if (!parsed) { known = false; continue; }
                if (!applies) continue;
                if (uncertain) known = false;
                else predicted = true;
            }
            return predicted;
        }
        static Measurement Unable(string reason)
        {
            return new Measurement { State = Verdict.Unmeasurable, Detail = reason };
        }
        Measurement Measure(HtmlDocument document, int width, Sample sample)
        {
            HtmlElement probe = document.GetElementById(expectedId);
            HtmlElement target = document.GetElementById("target");
            if (probe == null || target == null || document.Body == null) return null;
            int actualWidth = probe.OffsetRectangle.Width;
            if (actualWidth != width) return Unable(T("实际宽度 ", "Actual width ") + actualWidth + " px");
            Rectangle b = ElementBounds(target);
            if (b.Width <= 0 || b.Height <= 0) return Unable(T("元素尺寸无效", "Invalid element dimensions"));
            int expectedWidth = sample.ExpectedWidth;
            string scaleNote = "";
            if (sample.RemUnits > 0)
            {
                HtmlElement ruler = document.GetElementById("remRuler");
                if (ruler == null) return null;
                int span = ruler.OffsetRectangle.Width;
                if (Math.Abs(span - 2000) > 10)
                    return Unable(T("根字号标尺异常 ", "Unexpected root font ruler ") + span + " px / 100rem");
                expectedWidth = (int)Math.Round(span * sample.RemUnits / 100.0, MidpointRounding.AwayFromZero);
                scaleNote = "  ·  1rem = " + (span / 100.0).ToString("0.##", CultureInfo.InvariantCulture) + " px";
            }
            if (b.Width != expectedWidth || (sample.ExpectedHeight > 0 && b.Height != sample.ExpectedHeight))
                return Unable(T("实际尺寸与样例约束不符 ", "Dimensions differ from sample constraints ") + b.Width + " × " + b.Height + " px");
            bool observed; string metric;
            if (sample.Kind == "offset")
            {
                if (b.Left != sample.ExpectedLeft) return Unable(T("容器偏移未生效", "Container offset not applied"));
                observed = b.Right > width || b.Left < 0;
                metric = T("右边界 ", "Right edge ") + b.Right + " px" + scaleNote;
            }
            else if (sample.Kind == "target")
            {
                observed = b.Width < 24 || b.Height < 24;
                metric = T("控件尺寸 ", "Control size ") + b.Width + " × " + b.Height + " px";
            }
            else if (sample.Kind == "flex" || sample.Kind == "fixed")
            {
                HtmlElement first = document.GetElementById("first"); if (first == null) return null;
                Rectangle a = ElementBounds(first);
                if (sample.Kind == "flex")
                {
                    if (a.Width != sample.ExpectedWidth || b.Top != a.Top || b.Left != a.Right || a.Left != 0)
                        return Unable(T("未确认弹性布局支持或实际宽度不符", "Flex support or item width could not be confirmed"));
                    observed = b.Right > width || b.Left < 0;
                    metric = T("右边界 ", "Right edge ") + b.Right + " px";
                }
                else
                {
                    if (a.Top != 20 || b.Top != 20 || a.Left != 0 || b.Right != width || a.Height != sample.ExpectedHeight || a.Width != sample.ExpectedWidth)
                        return Unable(T("固定定位或尺寸未生效", "Fixed positioning or dimensions not applied"));
                    observed = a.IntersectsWith(b);
                    metric = T("重叠宽度 ", "Overlap width ") + Math.Max(0, Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left)) + " px";
                }
            }
            else
            {
                Rectangle scroll = target.ScrollRectangle, client = target.ClientRectangle;
                bool vertical = sample.Kind == "vertical";
                int content = vertical ? scroll.Height : scroll.Width;
                int available = vertical ? client.Height : client.Width;
                if (content <= 0 || available <= 0 || client.Width != sample.ExpectedWidth || (vertical && client.Height != sample.ExpectedHeight))
                    return Unable(T("文字区域尺寸无效", "Invalid text area dimensions"));
                observed = content > available;
                metric = T("内容与可用尺寸 ", "Content and available size ") + content + " / " + available + " px";
            }
            bool known;
            bool predicted = Predicted(sample, width, out known);
            string rendered = T("渲染 ", "Rendered ") + (observed ? T("有风险", "risk") : T("无风险", "clear"));
            if (!known) return new Measurement { State = Verdict.Uncertain, Detail = rendered + "  " + metric };
            Verdict verdict = predicted == observed ? Verdict.Match : predicted ? Verdict.FalsePositive : Verdict.FalseNegative;
            return new Measurement { State = verdict, Detail = T("静态 ", "Static ") + (predicted ? T("有风险", "risk") : T("无风险", "clear")) + "  " + rendered + "  " + metric };
        }
        string MeasurementLine(int index)
        {
            Measurement item = measurements[index];
            return Prefix(index) + VerdictText(item.State) + (string.IsNullOrEmpty(item.Detail) ? "" : "  " + item.Detail);
        }
        void Poll()
        {
            if (!running || browser == null || current >= measurements.Length) return;
            timer.Stop();
            int index = current, run = generation;
            Measurement result = null;
            try
            {
                if (browser.ReadyState == WebBrowserReadyState.Complete && browser.Document != null)
                    result = Measure(browser.Document, widths[index / samples.Count], samples[index % samples.Count]);
                if (!running || generation != run || current != index) return;
                if (result == null && DateTime.UtcNow < deadline) { timer.Start(); return; }
                if (result == null) result = Unable(T("加载超时", "Loading timed out"));
            }
            catch (Exception)
            {
                result = Unable(T("页面组件未返回有效结果", "No valid rendering result"));
            }
            if (!running || generation != run || current != index || current >= measurements.Length) return;
            measurements[current] = result;
            output.AppendText(MeasurementLine(current) + Environment.NewLine);
            current++; UpdateRenderingStatus();
            try { NextSample(); }
            catch (Exception)
            {
                renderingNote = T("无法继续加载样例，剩余项目待测。", "Unable to load further samples. Remaining checks are pending.");
                output.AppendText(renderingNote + Environment.NewLine); StopRendering(false);
            }
        }
        void StopRendering(bool interrupted)
        {
            if (!running) return;
            running = false; timer.Stop(); render.Enabled = true; recheck.Enabled = true; stop.Enabled = false;
            if (interrupted && current < measurements.Length)
            {
                renderingNote = T("对照已停止，剩余项目待测。", "Comparison stopped. Remaining checks are pending.");
                output.AppendText(renderingNote + Environment.NewLine);
            }
            if (browser != null)
            {
                WebBrowser old = browser; browser = null;
                browserHost.Controls.Remove(old); old.Dispose();
            }
            UpdateRenderingStatus();
        }
        internal string BuildRecord()
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine(T("即象小挑 · 中文验收记录", "Jixiang UI Review / English verification record"));
            b.AppendLine(T("交付回归仅覆盖列出的检查。完整自检结果和实际退出码需在命令结束后分别核对。", "Delivery regression covers only the listed checks. Verify the full self-test result and actual exit code after the command finishes."));
            foreach (string line in delivery) b.AppendLine(line);
            b.AppendLine();
            b.AppendLine(recheckRecord.Length == 0 ? T("进程内完整复核待测。", "Full in-process recheck pending.") : recheckRecord);
            b.AppendLine(T("实际进程退出码尚未取得。", "Actual process exit code not yet available."));
            b.AppendLine(); b.AppendLine(T("桌面操作 · 人工记录", "Desktop / Manual record"));
            b.AppendLine(DesktopSummary());
            foreach (ListViewItem row in manual.Items)
            {
                ManualCheck item = (ManualCheck)row.Tag;
                string dpi = item.ObservedDpi > 0 ? "  DPI " + item.ObservedDpi.ToString(CultureInfo.InvariantCulture) : "";
                b.AppendLine(State(item.State) + "  " + row.SubItems[1].Text + dpi);
            }
            b.AppendLine(); b.AppendLine(T("内置页面渲染对照", "Built-in rendering comparison"));
            b.AppendLine(T("仅代表当前本地页面组件。现代浏览器、真实字体、缩放与实际业务页面仍需复核。", "Results apply only to the local rendering component. Verify modern browsers, actual fonts, zoom and production-like pages separately."));
            b.AppendLine(T("误报表示静态检查提示风险但渲染未观察到。漏报表示渲染观察到风险但静态检查未提示。待复核和无法测量均不计入一致。", "FP means a static warning without observed risk. FN means observed risk without a static warning. Uncertain and unmeasurable checks are excluded from matches."));
            for (int screen = 0; screen < widths.Length; screen++)
            {
                b.AppendLine(); b.AppendLine(RenderingSummary(screen));
                int first = screen * samples.Count;
                for (int i = first; i < first + samples.Count; i++) b.AppendLine(MeasurementLine(i));
            }
            if (running) b.AppendLine(T("正在运行，未完成项目待测。", "Running. Unfinished checks are pending."));
            else if (renderingNote.Length > 0) b.AppendLine(renderingNote);
            return b.ToString();
        }
        void CopyRecord()
        {
            try
            {
                Clipboard.SetText(BuildRecord());
                MessageBox.Show(this, T("验收记录已复制。", "Verification record copied."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception)
            {
                MessageBox.Show(this, T("剪贴板暂不可用，请稍后重试。", "Clipboard unavailable. Try again later."), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}

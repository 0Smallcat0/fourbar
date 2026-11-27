using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace FourBar
{
    public class MainForm : Form
    {
        Linkage model = new Linkage();
        double theta2 = 0.6;
        int dir = 1;
        bool updating;
        string currentFile;
        string designName = "Crank-rocker (default)";

        CanvasPanel canvas;
        readonly List<PlotPanel> plots = new List<PlotPanel>();
        Label info;
        Timer timer;
        Button btnPlay;
        TrackBar tbSpeed, tbAngle;
        CheckBox chkCrossed, chkTrace, chkGrid, chkTarget;
        ToolStripStatusLabel stKind, stAngle;
        NumericUpDown nudD, nudR2, nudR3, nudR4, nudP, nudDelta, nudAngle;
        TrackBar tbD, tbR2, tbR3, tbR4, tbP, tbDelta;
        PointF[] target;                       // path from the path synthesis, drawn dashed
        PrintDocument report;

        public MainForm()
        {
            Text = "FourBar - four-bar linkage analysis and synthesis";
            ClientSize = new Size(1180, 760);
            MinimumSize = new Size(980, 640);
            StartPosition = FormStartPosition.CenterScreen;
            BuildUi();
            report = ReportPrinter.CreateDocument(CurrentReport);
            canvas.Model = model;
            foreach (PlotPanel p in plots) p.Model = model;
            RefreshAll();
            timer = new Timer { Interval = 16 };
            timer.Tick += Timer_Tick;
            timer.Start();
        }

        // ---------------------------------------------------------------- UI construction
        void BuildUi()
        {
            MenuStrip menu = new MenuStrip();
            ToolStripMenuItem file = new ToolStripMenuItem("&File");
            file.DropDownItems.Add(Item("&New (default)", Keys.Control | Keys.N, (s, e) => LoadModel(new Linkage(), "Crank-rocker (default)")));
            file.DropDownItems.Add(Item("&Open design...", Keys.Control | Keys.O, OpenDesign));
            file.DropDownItems.Add(Item("&Save design...", Keys.Control | Keys.S, SaveDesign));
            file.DropDownItems.Add(Item("Design &library...", Keys.Control | Keys.L, OpenLibrary));
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add(Item("Export &CSV (360 steps)...", Keys.Control | Keys.E, ExportCsv));
            file.DropDownItems.Add(Item("Export P&NG picture...", Keys.Control | Keys.G, ExportPng));
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add(Item("Page set&up...", Keys.None, PageSetup));
            file.DropDownItems.Add(Item("Print pre&view...", Keys.Control | Keys.Shift | Keys.P, PrintPreview));
            file.DropDownItems.Add(Item("&Print report...", Keys.Control | Keys.P, Print));
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add(Item("E&xit", Keys.Alt | Keys.F4, (s, e) => Close()));

            ToolStripMenuItem examples = new ToolStripMenuItem("&Examples");
            foreach (KeyValuePair<string, Linkage> ex in DesignStore.Examples())
            {
                string name = ex.Key; Linkage design = ex.Value;
                examples.DropDownItems.Add(Item(name, Keys.None, (s, e) => LoadModel(design.Clone(), name)));
            }

            ToolStripMenuItem tools = new ToolStripMenuItem("&Tools");
            tools.DropDownItems.Add(Item("&Path synthesis (draw a path)...", Keys.Control | Keys.D, OpenPathSynthesis));
            tools.DropDownItems.Add(Item("&Function synthesis (3 precision points)...", Keys.Control | Keys.M, OpenSynthesis));
            tools.DropDownItems.Add(Item("&Compare with a design file...", Keys.Control | Keys.K, CompareWithFile));
            tools.DropDownItems.Add(Item("&Gate challenge...", Keys.Control | Keys.J, OpenChallenge));
            tools.DropDownItems.Add(new ToolStripSeparator());
            tools.DropDownItems.Add(Item("&Reset view", Keys.Control | Keys.R, (s, e) => canvas.ResetView()));
            tools.DropDownItems.Add(Item("Run &self test", Keys.None, RunSelfTestFromMenu));
            ToolStripMenuItem help = new ToolStripMenuItem("&Help");
            help.DropDownItems.Add(Item("&Mouse and keyboard", Keys.F1, ShowControls));
            help.DropDownItems.Add(Item("&About", Keys.None, ShowAbout));
            menu.Items.AddRange(new ToolStripItem[] { file, examples, tools, help });
            MainMenuStrip = menu;

            StatusStrip status = new StatusStrip();
            stKind = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
            stAngle = new ToolStripStatusLabel();
            status.Items.AddRange(new ToolStripItem[] { stKind, stAngle });

            // left control panel
            Panel left = new Panel { Dock = DockStyle.Left, Width = 330, AutoScroll = true, Padding = new Padding(6) };
            FlowLayoutPanel flow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
            GroupBox gLinks = new GroupBox { Text = "Link lengths", Width = 310, Height = 196 };
            AddRow(gLinks, 0, "Ground  d", 1, 300, 1, model.D, out nudD, out tbD, v => model.D = v);
            AddRow(gLinks, 1, "Crank  r2", 1, 300, 1, model.R2, out nudR2, out tbR2, v => model.R2 = v);
            AddRow(gLinks, 2, "Coupler  r3", 1, 300, 1, model.R3, out nudR3, out tbR3, v => model.R3 = v);
            AddRow(gLinks, 3, "Rocker  r4", 1, 300, 1, model.R4, out nudR4, out tbR4, v => model.R4 = v);
            chkCrossed = new CheckBox { Text = "Crossed assembly (other branch)", Left = 10, Top = 168, Width = 280 };
            chkCrossed.CheckedChanged += (s, e) => { if (!updating) { model.Branch = chkCrossed.Checked ? -1 : 1; RefreshAll(); } };
            gLinks.Controls.Add(chkCrossed);

            GroupBox gPoint = new GroupBox { Text = "Coupler point P", Width = 310, Height = 104 };
            AddRow(gPoint, 0, "Distance from A", 0, 300, 1, model.P, out nudP, out tbP, v => model.P = v);
            AddRow(gPoint, 1, "Angle from AB (deg)", -180, 180, 1, model.Delta * 180 / Math.PI, out nudDelta, out tbDelta, v => model.Delta = v * Math.PI / 180);

            GroupBox gAnim = new GroupBox { Text = "Motion", Width = 310, Height = 150 };
            btnPlay = new Button { Text = "Pause", Left = 10, Top = 22, Width = 80 };
            btnPlay.Click += (s, e) => TogglePlay();
            tbSpeed = new TrackBar { Left = 100, Top = 18, Width = 200, AutoSize = false, Height = 32, Minimum = 5, Maximum = 240, Value = 60, TickFrequency = 30 };
            Label lblSpeed = new Label { Text = "Speed (deg/s)", Left = 100, Top = 52, Width = 200 };
            Label lblA = new Label { Text = "Input angle (deg)", Left = 10, Top = 80, Width = 110 };
            nudAngle = new NumericUpDown { Left = 120, Top = 78, Width = 70, Minimum = 0, Maximum = 360, DecimalPlaces = 1 };
            tbAngle = new TrackBar { Left = 6, Top = 104, Width = 296, Minimum = 0, Maximum = 3600, TickFrequency = 600 };
            nudAngle.ValueChanged += (s, e) => { if (!updating) SetAngle((double)nudAngle.Value * Math.PI / 180); };
            NumberBox.Keep(nudAngle);
            tbAngle.Scroll += (s, e) => { if (!updating) SetAngle(tbAngle.Value / 10.0 * Math.PI / 180); };
            gAnim.Controls.AddRange(new Control[] { btnPlay, tbSpeed, lblSpeed, lblA, nudAngle, tbAngle });

            GroupBox gView = new GroupBox { Text = "View", Width = 310, Height = 52 };
            chkTrace = new CheckBox { Text = "Coupler curve", Left = 10, Top = 20, Width = 110, Checked = true };
            chkGrid = new CheckBox { Text = "Grid", Left = 128, Top = 20, Width = 60, Checked = true };
            chkTarget = new CheckBox { Text = "Target path", Left = 194, Top = 20, Width = 108, Checked = true, Enabled = false };
            chkTrace.CheckedChanged += (s, e) => { canvas.View.ShowTrace = chkTrace.Checked; canvas.Invalidate(); };
            chkGrid.CheckedChanged += (s, e) => { canvas.View.ShowGrid = chkGrid.Checked; canvas.Invalidate(); };
            chkTarget.CheckedChanged += (s, e) => { canvas.View.Target = chkTarget.Checked ? target : null; canvas.Rebuild(); };
            gView.Controls.AddRange(new Control[] { chkTrace, chkGrid, chkTarget });

            GroupBox gInfo = new GroupBox { Text = "Analysis", Width = 310, Height = 170 };
            info = new Label { Dock = DockStyle.Fill, Font = new Font("Consolas", 9), Padding = new Padding(4) };
            gInfo.Controls.Add(info);

            flow.Controls.AddRange(new Control[] { gLinks, gPoint, gAnim, gView, gInfo });
            left.Controls.Add(flow);

            // right side: canvas on top, chart tabs below
            SplitContainer split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
            canvas = new CanvasPanel { Dock = DockStyle.Fill };
            canvas.AngleDragged += a => SetAngle(a);
            canvas.ModelDragged += () => { SyncModelControls(); RefreshAnalysis(); };
            canvas.StepKey += degrees => { Pause(); StepAngle(degrees); };
            canvas.PlayKey += TogglePlay;
            TabControl tabs = new TabControl { Dock = DockStyle.Fill };
            AddChartTab(tabs, "Angles", ChartSpec.OutputAngle, ChartSpec.Transmission);
            AddChartTab(tabs, "Velocity and acceleration", ChartSpec.VelocityRatio, ChartSpec.AccelerationRatio);
            AddChartTab(tabs, "Coupler point", ChartSpec.PointSpeed, ChartSpec.PointAcceleration);
            split.Panel1.Controls.Add(canvas);
            split.Panel2.Controls.Add(tabs);

            Controls.Add(split);
            Controls.Add(left);
            Controls.Add(status);
            Controls.Add(menu);
            Shown += (s, e) => { split.SplitterDistance = (int)(split.Height * 0.62); canvas.Rebuild(); canvas.Focus(); };
        }

        void AddChartTab(TabControl tabs, string title, params ChartSpec[] charts)
        {
            TabPage page = new TabPage(title);
            PlotPanel panel = new PlotPanel(charts) { Dock = DockStyle.Fill };
            panel.AnglePicked += a => { Pause(); if (model.Solve(a).Valid) SetAngle(a); };
            page.Controls.Add(panel);
            tabs.TabPages.Add(page);
            plots.Add(panel);
        }

        ToolStripMenuItem Item(string text, Keys keys, EventHandler click)
        {
            ToolStripMenuItem it = new ToolStripMenuItem(text, null, click);
            if (keys != Keys.None) it.ShortcutKeys = keys;
            return it;
        }

        void AddRow(GroupBox box, int row, string label, double min, double max, int decimals, double value,
                    out NumericUpDown nud, out TrackBar tb, Action<double> setter)
        {
            int top = 20 + row * 36;
            Label lbl = new Label { Text = label, Left = 10, Top = top + 4, Width = 110 };
            // the number box accepts the whole legal range; the slider covers the usual part and grows when needed
            decimal hardMax = min < 0 ? (decimal)max : (decimal)Linkage.MaxLength;
            decimal hardMin = min > 0 ? (decimal)Linkage.MinLength : (decimal)min;
            NumericUpDown n = new NumericUpDown { Left = 122, Top = top, Width = 66, DecimalPlaces = decimals, Minimum = hardMin, Maximum = hardMax, Value = (decimal)value, Increment = 1 };
            TrackBar t = new TrackBar { Left = 192, Top = top - 2, Width = 112, Minimum = (int)min, Maximum = (int)max, Value = (int)Math.Round(value), TickStyle = TickStyle.None };
            n.ValueChanged += (s, e) =>
            {
                if (updating) return;
                updating = true; SetSlider(t, (double)n.Value); updating = false;
                setter((double)n.Value); RefreshAll();
            };
            NumberBox.Keep(n);
            t.Scroll += (s, e) =>
            {
                if (updating) return;
                updating = true; n.Value = t.Value; updating = false;
                setter(t.Value); RefreshAll();
            };
            box.Controls.AddRange(new Control[] { lbl, n, t });
            nud = n; tb = t;
        }

        static void SetSlider(TrackBar t, double v)
        {
            if (v > t.Maximum) t.Maximum = (int)Math.Ceiling(v);
            t.Value = (int)Math.Max(t.Minimum, Math.Min(t.Maximum, Math.Round(v)));
        }

        // ---------------------------------------------------------------- state
        void SetAngle(double a)
        {
            theta2 = a % (2 * Math.PI);
            if (theta2 < 0) theta2 += 2 * Math.PI;
            SyncAngleControls();
            canvas.Theta2 = theta2;
            canvas.Invalidate();
            foreach (PlotPanel p in plots) { p.Theta2 = theta2; p.Invalidate(); }
            UpdateStatus();
        }

        void SyncAngleControls()
        {
            updating = true;
            double deg = theta2 * 180 / Math.PI;
            nudAngle.Value = (decimal)Math.Min(360, Math.Max(0, Math.Round(deg, 1)));
            tbAngle.Value = (int)Math.Min(3600, Math.Max(0, Math.Round(deg * 10)));
            updating = false;
        }

        /// <summary>Copy the model into the number boxes and sliders without triggering their events.</summary>
        void SyncModelControls()
        {
            updating = true;
            Set(nudD, tbD, model.D); Set(nudR2, tbR2, model.R2); Set(nudR3, tbR3, model.R3); Set(nudR4, tbR4, model.R4);
            Set(nudP, tbP, model.P); Set(nudDelta, tbDelta, Math.IEEERemainder(model.Delta * 180 / Math.PI, 360));
            chkCrossed.Checked = model.Branch < 0;
            updating = false;
        }

        public void LoadModel(Linkage m, string name, PointF[] path = null)
        {
            model = m;
            designName = name;
            target = path;
            canvas.Model = model;
            foreach (PlotPanel p in plots) p.Model = model;
            updating = true;
            chkTarget.Enabled = path != null; chkTarget.Checked = true;
            updating = false;
            canvas.View.Target = path;
            canvas.ResetView();
            SyncModelControls();
            theta2 = FirstValidAngle(0.6);
            RefreshAll();
        }

        void Set(NumericUpDown n, TrackBar t, double v)
        {
            n.Value = (decimal)Math.Max((double)n.Minimum, Math.Min((double)n.Maximum, v));
            SetSlider(t, v);
        }

        double FirstValidAngle(double preferred)
        {
            if (model.Solve(preferred).Valid) return preferred;
            for (int i = 0; i < 360; i++)
            {
                double a = i * Math.PI / 180;
                if (model.Solve(a).Valid) return a;
            }
            return preferred;
        }

        void RefreshAll()
        {
            if (!model.Solve(theta2).Valid) theta2 = FirstValidAngle(theta2);
            canvas.Theta2 = theta2;
            canvas.Rebuild();
            RefreshAnalysis();
        }

        /// <summary>Charts, text and status bar; the canvas is left alone (used while a joint is dragged).</summary>
        void RefreshAnalysis()
        {
            foreach (PlotPanel p in plots) { p.Theta2 = theta2; p.Rebuild(); }
            SyncAngleControls();
            Summary s = Analysis.Analyze(model, 720);
            info.Text = string.Join(Environment.NewLine, Analysis.Describe(s));
            stKind.Text = designName + "   |   " + Analysis.TypeText(s);
            UpdateStatus();
        }

        void UpdateStatus()
        {
            Pose p = model.Solve(theta2);
            stAngle.Text = p.Valid
                ? string.Format("theta2 {0:F1}  theta3 {1:F1}  theta4 {2:F1}  mu {3:F1}  w4/w2 {4:F2}", theta2 * 180 / Math.PI, Deg(p.Theta3), Deg(p.Theta4), p.TransmissionDeg, p.Omega4)
                : "theta2 " + (theta2 * 180 / Math.PI).ToString("F1") + "  (cannot assemble)";
        }

        static double Deg(double r) { return r * 180 / Math.PI; }

        // ---------------------------------------------------------------- motion
        void TogglePlay()
        {
            timer.Enabled = !timer.Enabled;
            btnPlay.Text = timer.Enabled ? "Pause" : "Play";
        }

        void Pause() { if (timer.Enabled) TogglePlay(); }

        void StepAngle(int degrees)
        {
            double a = theta2 + degrees * Math.PI / 180;
            if (model.Solve(a).Valid) SetAngle(a);
        }

        void Timer_Tick(object sender, EventArgs e)
        {
            if (canvas.DraggingJoint) return;
            double step = tbSpeed.Value * Math.PI / 180 * timer.Interval / 1000.0 * dir;
            double next = theta2 + step;
            double nn = next % (2 * Math.PI); if (nn < 0) nn += 2 * Math.PI;
            if (model.Solve(nn).Valid) SetAngle(next);
            else dir = -dir;                       // limited rocker range: bounce back at the dead point
        }

        // ---------------------------------------------------------------- file commands
        void SaveDesign(object s, EventArgs e)
        {
            using (SaveFileDialog dlg = new SaveFileDialog { Filter = "FourBar design (*.fbar)|*.fbar", DefaultExt = "fbar", FileName = currentFile ?? "design.fbar" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (TryFile("Save", () => DesignStore.Save(dlg.FileName, model)))
                {
                    currentFile = dlg.FileName;
                    designName = Path.GetFileNameWithoutExtension(dlg.FileName);
                    RefreshAnalysis();
                }
            }
        }

        void OpenDesign(object s, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog { Filter = "FourBar design (*.fbar)|*.fbar" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                TryFile("Open", () =>
                {
                    LoadModel(DesignStore.Load(dlg.FileName), Path.GetFileNameWithoutExtension(dlg.FileName));
                    currentFile = dlg.FileName;
                });
            }
        }

        /// <summary>Run a file operation and explain a failure instead of crashing.</summary>
        bool TryFile(string title, Action action)
        {
            try { action(); return true; }
            catch (Exception ex) when (ex is IOException || ex is FormatException || ex is UnauthorizedAccessException)
            {
                MessageBox.Show(this, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        void OpenLibrary(object s, EventArgs e)
        {
            TryFile("Design library", () =>
            {
                using (LibraryForm f = new LibraryForm(DesignStore.DefaultLibraryFolder, model))
                    if (f.ShowDialog(this) == DialogResult.OK) { LoadModel(f.Chosen, f.ChosenName); currentFile = null; }
            });
        }

        void CompareWithFile(object s, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog { Filter = "FourBar design (*.fbar)|*.fbar", Title = "Compare the current design with..." })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                TryFile("Compare", () =>
                {
                    Linkage other = DesignStore.Load(dlg.FileName);
                    using (CompareForm f = new CompareForm(model.Clone(), designName, other, Path.GetFileNameWithoutExtension(dlg.FileName))) f.ShowDialog(this);
                });
            }
        }

        /// <summary>The 360-step table written by "Export CSV".</summary>
        public static string CsvText(Linkage m)
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            StringBuilder sb = new StringBuilder("theta2_deg,theta3_deg,theta4_deg,Ax,Ay,Bx,By,Px,Py,omega3_over_omega2,omega4_over_omega2,alpha3_over_omega2sq,alpha4_over_omega2sq,transmission_deg\n");
            foreach (Pose p in m.Sweep(360))
            {
                if (!p.Valid) { sb.Append(Deg(p.Theta2).ToString("F1", c)).Append(',', 13).Append('\n'); continue; }
                sb.Append(string.Join(",", new[] { Deg(p.Theta2), Deg(p.Theta3), Deg(p.Theta4), p.Ax, p.Ay, p.Bx, p.By, p.Px, p.Py, p.Omega3, p.Omega4, p.Alpha3, p.Alpha4, p.TransmissionDeg }
                    .Select(v => v.ToString("F4", c)))).Append('\n');
            }
            return sb.ToString();
        }

        void ExportCsv(object s, EventArgs e)
        {
            using (SaveFileDialog dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", DefaultExt = "csv", FileName = "fourbar_sweep.csv" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                TryFile("Export CSV", () => File.WriteAllText(dlg.FileName, CsvText(model), new UTF8Encoding(false)));
            }
        }

        void ExportPng(object s, EventArgs e)
        {
            using (SaveFileDialog dlg = new SaveFileDialog { Filter = "PNG (*.png)|*.png", DefaultExt = "png", FileName = "fourbar.png" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                TryFile("Export PNG", () =>
                {
                    using (Bitmap bmp = new Bitmap(canvas.Width, canvas.Height))
                    {
                        canvas.DrawToBitmap(bmp, new Rectangle(0, 0, canvas.Width, canvas.Height));
                        bmp.Save(dlg.FileName, ImageFormat.Png);
                    }
                });
            }
        }

        // ---------------------------------------------------------------- printing
        ReportData CurrentReport()
        {
            return new ReportData { Model = model, Name = designName, Theta2 = theta2, Target = chkTarget.Checked ? target : null };
        }

        void PageSetup(object s, EventArgs e)
        {
            TryPrint(() => { using (PageSetupDialog dlg = new PageSetupDialog { Document = report, EnableMetric = true }) dlg.ShowDialog(this); });
        }

        void PrintPreview(object s, EventArgs e)
        {
            TryPrint(() =>
            {
                using (PrintPreviewDialog dlg = new PrintPreviewDialog { Document = report, Width = 900, Height = 900, UseAntiAlias = true }) dlg.ShowDialog(this);
            });
        }

        void Print(object s, EventArgs e)
        {
            TryPrint(() =>
            {
                using (PrintDialog dlg = new PrintDialog { Document = report, UseEXDialog = true })
                    if (dlg.ShowDialog(this) == DialogResult.OK) report.Print();
            });
        }

        /// <summary>Printing fails with an exception when no printer is installed or the job is refused.</summary>
        void TryPrint(Action action)
        {
            bool wasPlaying = timer.Enabled;
            Pause();                                   // the report shows the pose that was on screen
            try { action(); }
            catch (Exception ex) when (ex is InvalidPrinterException || ex is System.ComponentModel.Win32Exception)
            {
                MessageBox.Show(this, "Printing is not possible: " + ex.Message, "Print", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            if (wasPlaying && !timer.Enabled) TogglePlay();
        }

        // ---------------------------------------------------------------- synthesis and help
        void OpenPathSynthesis(object s, EventArgs e)
        {
            using (PathForm f = new PathForm(model.Clone()))
            {
                if (f.ShowDialog(this) == DialogResult.OK && f.Result != null)
                {
                    LoadModel(f.Result.Clone(), "Path synthesis result", f.Target);
                    currentFile = null;
                }
            }
        }

        void OpenSynthesis(object s, EventArgs e)
        {
            using (SynthesisForm f = new SynthesisForm(model.D))
            {
                if (f.ShowDialog(this) == DialogResult.OK && f.Result != null)
                {
                    LoadModel(f.Result.Clone(), "Function synthesis result");
                    currentFile = null;
                }
            }
        }

        void OpenChallenge(object s, EventArgs e)
        {
            bool wasPlaying = timer.Enabled;
            Pause();
            using (ChallengeForm f = new ChallengeForm(1)) f.ShowDialog(this);
            if (wasPlaying) TogglePlay();
        }

        void RunSelfTestFromMenu(object s, EventArgs e)
        {
            string path = Path.Combine(Path.GetTempPath(), "fourbar_selftest.txt");
            Cursor = Cursors.WaitCursor;
            int code = SelfTest.Run(path);
            Cursor = Cursors.Default;
            MessageBox.Show(this, File.ReadAllText(path), code == 0 ? "Self test: all passed" : "Self test: FAILED");
        }

        void ShowControls(object s, EventArgs e)
        {
            MessageBox.Show(this,
                "Left-drag on empty space or on joint A: turn the crank\r\n" +
                "Left-drag joint B: change coupler and rocker length\r\n" +
                "Left-drag point P: move the coupler point\r\n" +
                "Left-drag pivot O4: change the ground link\r\n" +
                "Wheel: zoom     Right-drag: pan     Home: reset view\r\n" +
                "Arrow keys: step the crank 1 deg (Shift: 10 deg)\r\n" +
                "Space: play / pause\r\n" +
                "Ctrl+J: gate challenge (drag the joints so the curve passes every gate)\r\n" +
                "Click on a chart: move the crank to that angle\r\n" +
                "(Keys work after clicking the drawing.)",
                "Mouse and keyboard", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void ShowAbout(object s, EventArgs e)
        {
            MessageBox.Show(this,
                "FourBar - planar four-bar linkage analysis and synthesis\r\n" +
                "Windows Program Design final project\r\n\r\n" +
                "Position: closed-form branch + Newton-Raphson\r\nVelocity and acceleration: Jacobian solve\r\n" +
                "Function synthesis: Freudenstein, 3 precision points\r\nPath synthesis: differential evolution + Nelder-Mead\r\n" +
                "Gate challenge: puzzles generated from a hidden linkage",
                "About", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}

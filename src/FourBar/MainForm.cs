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
    public class MainForm : AppForm
    {
        Linkage model = new Linkage();
        double theta2 = 0.6;
        int dir = 1;
        bool updating;
        string currentFile;
        string designName = Loc.T("Crank-rocker (default)");
        string designKey = "Crank-rocker (default)";   // English key while the name is one the program made up, so a language switch can translate it

        SplitContainer split;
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
        DynamicsForm dynamicsForm;
        MotorForm motorForm;
        RequirementsForm requirementsForm;
        VerificationForm verificationForm;
        MotorResult lastSimulation;
        string simulationKey;

        // undo and redo: a drag, or a run of edits of one number box, is one step
        readonly History history = new History();
        DesignState pendingDrag;
        object lastEditSource;
        long lastEditTick;
        bool restoring;
        ToolStripMenuItem miUndo, miRedo;
        /// <summary>Milliseconds; the self test replaces it to control the time between two edits.</summary>
        internal static Func<long> Clock = () => Environment.TickCount64;
        const long EditGroupMs = 1000;

        public MainForm()
        {
            Font = Loc.Ui();
            Text = Loc.T("FourBar - four-bar linkage analysis and synthesis");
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
            ToolStripMenuItem file = new ToolStripMenuItem(Loc.T("&File"));
            file.DropDownItems.Add(Item(Loc.T("&New (default)"), Keys.Control | Keys.N, (s, e) => LoadModel(new Linkage(), Loc.T("Crank-rocker (default)"), null, "Crank-rocker (default)")));
            file.DropDownItems.Add(Item(Loc.T("&Open design..."), Keys.Control | Keys.O, OpenDesign));
            file.DropDownItems.Add(Item(Loc.T("&Save design..."), Keys.Control | Keys.S, SaveDesign));
            file.DropDownItems.Add(Item(Loc.T("Design &library..."), Keys.Control | Keys.L, OpenLibrary));
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add(Item(Loc.T("Export &CSV (360 steps)..."), Keys.Control | Keys.E, ExportCsv));
            file.DropDownItems.Add(Item(Loc.T("Export P&NG picture..."), Keys.Control | Keys.G, ExportPng));
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add(Item(Loc.T("Page set&up..."), Keys.None, PageSetup));
            file.DropDownItems.Add(Item(Loc.T("Print pre&view..."), Keys.Control | Keys.Shift | Keys.P, PrintPreview));
            file.DropDownItems.Add(Item(Loc.T("&Print report..."), Keys.Control | Keys.P, Print));
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add(Item(Loc.T("E&xit"), Keys.Alt | Keys.F4, (s, e) => Close()));

            ToolStripMenuItem edit = new ToolStripMenuItem(Loc.T("E&dit"));
            miUndo = Item(Loc.T("&Undo"), Keys.Control | Keys.Z, (s, e) => Undo());
            miRedo = Item(Loc.T("&Redo"), Keys.Control | Keys.Y, (s, e) => Redo());
            edit.DropDownItems.AddRange(new ToolStripItem[] { miUndo, miRedo });
            edit.DropDownOpening += (s, e) => UpdateEditMenu();

            ToolStripMenuItem examples = new ToolStripMenuItem(Loc.T("&Examples"));
            foreach (KeyValuePair<string, Linkage> ex in DesignStore.ExampleKeys())
            {
                string key = ex.Key; Linkage design = ex.Value;
                examples.DropDownItems.Add(Item(Loc.T(key), Keys.None, (s, e) => LoadModel(design.Clone(), Loc.T(key), null, key)));
            }

            ToolStripMenuItem tools = new ToolStripMenuItem(Loc.T("&Tools"));
            tools.DropDownItems.Add(Item(Loc.T("&Inverse dynamics..."), Keys.None, (s, e) => OpenDynamics()));
            tools.DropDownItems.Add(Item(Loc.T("&Motor simulation..."), Keys.None, (s, e) => OpenMotor()));
            tools.DropDownItems.Add(Item(Loc.T("&Requirement check..."), Keys.None, (s, e) => OpenRequirements()));
            tools.DropDownItems.Add(Item(Loc.T("&Verification (independent checks)..."), Keys.None, (s, e) => OpenVerification()));
            tools.DropDownItems.Add(Item(Loc.T("&Path synthesis (draw a path)..."), Keys.Control | Keys.D, OpenPathSynthesis));
            tools.DropDownItems.Add(Item(Loc.T("&Function synthesis (3 precision points)..."), Keys.Control | Keys.M, OpenSynthesis));
            tools.DropDownItems.Add(Item(Loc.T("&Compare with a design file..."), Keys.Control | Keys.K, CompareWithFile));
            tools.DropDownItems.Add(new ToolStripSeparator());
            tools.DropDownItems.Add(Item(Loc.T("&Reset view"), Keys.Control | Keys.R, (s, e) => canvas.ResetView()));
            tools.DropDownItems.Add(Item(Loc.T("Run &self test"), Keys.None, RunSelfTestFromMenu));
            ToolStripMenuItem help = new ToolStripMenuItem(Loc.T("&Help"));
            help.DropDownItems.Add(Item(Loc.T("&Demo tour"), Keys.Control | Keys.T, ShowTour));
            help.DropDownItems.Add(Item(Loc.T("&Mouse and keyboard"), Keys.F1, ShowControls));
            help.DropDownItems.Add(Item(Loc.T("&About"), Keys.None, ShowAbout));
            ToolStripMenuItem language = new ToolStripMenuItem(Loc.T("&Language"));
            ToolStripMenuItem zh = Item("繁體中文", Keys.None, (s, e) => SetLanguage(true));
            ToolStripMenuItem en = Item("English", Keys.None, (s, e) => SetLanguage(false));
            zh.Checked = Loc.Chinese; en.Checked = !Loc.Chinese;
            language.DropDownItems.AddRange(new ToolStripItem[] { zh, en });
            menu.Items.AddRange(new ToolStripItem[] { file, edit, examples, tools, help, language });
            UpdateEditMenu();
            MainMenuStrip = menu;

            StatusStrip status = new StatusStrip();
            stKind = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
            stAngle = new ToolStripStatusLabel();
            status.Items.AddRange(new ToolStripItem[] { stKind, stAngle });

            // left control panel
            Panel left = new Panel { Dock = DockStyle.Left, Width = 330, AutoScroll = true, Padding = new Padding(6) };
            FlowLayoutPanel flow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
            GroupBox gLinks = new GroupBox { Text = Loc.T("Link lengths"), Width = 310, Height = 196 };
            AddRow(gLinks, 0, Loc.T("Ground  d"), 1, 300, 1, model.D, out nudD, out tbD, v => model.D = v);
            AddRow(gLinks, 1, Loc.T("Crank  r2"), 1, 300, 1, model.R2, out nudR2, out tbR2, v => model.R2 = v);
            AddRow(gLinks, 2, Loc.T("Coupler  r3"), 1, 300, 1, model.R3, out nudR3, out tbR3, v => model.R3 = v);
            AddRow(gLinks, 3, Loc.T("Rocker  r4"), 1, 300, 1, model.R4, out nudR4, out tbR4, v => model.R4 = v);
            chkCrossed = new CheckBox { Text = Loc.T("Crossed assembly (other branch)"), Left = 10, Top = 168, Width = 290 };
            chkCrossed.CheckedChanged += (s, e) => { if (!updating) { BeginEdit(chkCrossed); model.Branch = chkCrossed.Checked ? -1 : 1; RefreshAll(); } };
            gLinks.Controls.Add(chkCrossed);

            GroupBox gPoint = new GroupBox { Text = Loc.T("Coupler point P"), Width = 310, Height = 104 };
            AddRow(gPoint, 0, Loc.T("Distance from A"), 0, 300, 1, model.P, out nudP, out tbP, v => model.P = v);
            AddRow(gPoint, 1, Loc.T("Angle from AB (deg)"), -180, 180, 1, model.Delta * 180 / Math.PI, out nudDelta, out tbDelta, v => model.Delta = v * Math.PI / 180);

            GroupBox gAnim = new GroupBox { Text = Loc.T("Motion"), Width = 310, Height = 150 };
            btnPlay = new Button { Text = timer != null && !timer.Enabled ? Loc.T("Play") : Loc.T("Pause"), Left = 10, Top = 22, Width = 80 };
            btnPlay.Click += (s, e) => TogglePlay();
            tbSpeed = new TrackBar { Left = 100, Top = 18, Width = 200, AutoSize = false, Height = 32, Minimum = 5, Maximum = 240, Value = 60, TickFrequency = 30 };
            Label lblSpeed = new Label { Text = Loc.T("Speed (deg/s)"), Left = 100, Top = 52, Width = 200 };
            Label lblA = new Label { Text = Loc.T("Input angle (deg)"), Left = 10, Top = 80, Width = 110 };
            nudAngle = new NumericUpDown { Left = 120, Top = 78, Width = 70, Minimum = 0, Maximum = 360, DecimalPlaces = 1 };
            tbAngle = new TrackBar { Left = 6, Top = 104, Width = 296, AutoSize = false, Height = 40, Minimum = 0, Maximum = 3600, TickFrequency = 600 };
            nudAngle.ValueChanged += (s, e) => { if (!updating) SetAngle((double)nudAngle.Value * Math.PI / 180); };
            NumberBox.Keep(nudAngle);
            tbAngle.Scroll += (s, e) => { if (!updating) SetAngle(tbAngle.Value / 10.0 * Math.PI / 180); };
            gAnim.Controls.AddRange(new Control[] { btnPlay, tbSpeed, lblSpeed, lblA, nudAngle, tbAngle });

            GroupBox gView = new GroupBox { Text = Loc.T("View"), Width = 310, Height = 52 };
            chkTrace = new CheckBox { Text = Loc.T("Coupler curve"), Left = 10, Top = 20, Width = 110, Checked = true };
            chkGrid = new CheckBox { Text = Loc.T("Grid"), Left = 128, Top = 20, Width = 60, Checked = true };
            chkTarget = new CheckBox { Text = Loc.T("Target path"), Left = 194, Top = 20, Width = 108, Checked = true, Enabled = target != null };
            chkTrace.CheckedChanged += (s, e) => { canvas.View.ShowTrace = chkTrace.Checked; canvas.Invalidate(); };
            chkGrid.CheckedChanged += (s, e) => { canvas.View.ShowGrid = chkGrid.Checked; canvas.Invalidate(); };
            chkTarget.CheckedChanged += (s, e) => { canvas.View.Target = chkTarget.Checked ? target : null; canvas.Rebuild(); };
            gView.Controls.AddRange(new Control[] { chkTrace, chkGrid, chkTarget });

            GroupBox gInfo = new GroupBox { Text = Loc.T("Analysis"), Width = 310, Height = 170 };
            info = new Label { Dock = DockStyle.Fill, Font = Loc.Mono(9), Padding = new Padding(4) };
            gInfo.Controls.Add(info);

            flow.Controls.AddRange(new Control[] { gLinks, gPoint, gAnim, gView, gInfo });
            left.Controls.Add(flow);

            // right side: canvas on top, chart tabs below
            split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
            canvas = new CanvasPanel { Dock = DockStyle.Fill };
            canvas.AngleDragged += a => SetAngle(a);
            canvas.DragStarted += () => pendingDrag = State();
            canvas.ModelDragged += () =>
            {
                CloseMotor();
                CloseRequirements();
                if (pendingDrag != null) { history.Record(pendingDrag); pendingDrag = null; lastEditSource = null; UpdateEditMenu(); }   // the first real change of a drag
                SyncModelControls(); RefreshAnalysis();
            };
            canvas.StepKey += degrees => { Pause(); StepAngle(degrees); };
            canvas.PlayKey += TogglePlay;
            TabControl tabs = new TabControl { Dock = DockStyle.Fill };
            AddChartTab(tabs, Loc.T("Angles"), ChartSpec.OutputAngle, ChartSpec.Transmission);
            AddChartTab(tabs, Loc.T("Velocity and acceleration"), ChartSpec.VelocityRatio, ChartSpec.AccelerationRatio);
            AddChartTab(tabs, Loc.T("Coupler point"), ChartSpec.PointSpeed, ChartSpec.PointAcceleration);
            split.Panel1.Controls.Add(canvas);
            split.Panel2.Controls.Add(tabs);

            Controls.Add(split);
            Controls.Add(left);
            Controls.Add(status);
            Controls.Add(menu);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            FitSplit();
            canvas.Rebuild();
            if (!Headless.Enabled) canvas.Focus();
        }

        void FitSplit() { split.SplitterDistance = Math.Max(split.Panel1MinSize, (int)(split.Height * 0.62)); }

        /// <summary>Switch the interface language: the whole window is built again in the new language around the same design.</summary>
        internal Linkage Design { get { return model; } }
        internal CanvasPanel Canvas { get { return canvas; } }
        internal string StatusText { get { return stAngle.Text; } }
        internal PointF[] TargetPath { get { return target; } }
        internal NumericUpDown CrankBox { get { return nudR2; } }
        internal NumericUpDown GroundBox { get { return nudD; } }
        internal TrackBar CrankSlider { get { return tbR2; } }
        internal TrackBar GroundSlider { get { return tbD; } }
        internal ToolStripMenuItem UndoItem { get { return miUndo; } }
        internal ToolStripMenuItem RedoItem { get { return miRedo; } }
        internal string DesignName { get { return designName; } }

        internal void SetLanguage(bool chinese)
        {
            if (Loc.Chinese == chinese) return;
            CloseDynamics();
            CloseMotor();
            CloseRequirements();
            bool trace = chkTrace.Checked, grid = chkGrid.Checked, targetOn = chkTarget.Checked;
            int speed = tbSpeed.Value;
            bool playing = timer.Enabled;
            Loc.Set(chinese);
            SuspendLayout();
            foreach (Control c in Controls.Cast<Control>().ToList()) { Controls.Remove(c); c.Dispose(); }
            plots.Clear();
            Font = Loc.Ui();
            Text = Loc.T("FourBar - four-bar linkage analysis and synthesis");
            BuildUi();
            canvas.Model = model;
            canvas.Theta2 = theta2;
            foreach (PlotPanel p in plots) p.Model = model;
            chkTrace.Checked = trace; chkGrid.Checked = grid; chkTarget.Checked = targetOn;
            tbSpeed.Value = speed;
            if (designKey != null) designName = Loc.T(designKey);
            ResumeLayout(true);
            if (IsHandleCreated) FitSplit();
            SyncModelControls();
            canvas.View.Target = chkTarget.Checked ? target : null;
            RefreshAll();
            if (!playing) { timer.Enabled = false; btnPlay.Text = Loc.T("Play"); }
            if (!Headless.Enabled) canvas.Focus();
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
            Label lbl = new Label { Text = label, Left = 10, Top = top + 4, Width = 126 };
            // the number box accepts the whole legal range; the slider covers the usual part and grows when needed
            decimal hardMax = min < 0 ? (decimal)max : (decimal)Linkage.MaxLength;
            decimal hardMin = min > 0 ? (decimal)Linkage.MinLength : (decimal)min;
            NumericUpDown n = new NumericUpDown { Left = 138, Top = top, Width = 62, DecimalPlaces = decimals, Minimum = hardMin, Maximum = hardMax, Value = (decimal)value, Increment = 1 };
            TrackBar t = new TrackBar { Left = 204, Top = top - 2, Width = 100, AutoSize = false, Height = 32, Minimum = (int)min, Maximum = (int)max, Value = (int)Math.Round(value), TickStyle = TickStyle.None, Tag = (int)max };
            n.ValueChanged += (s, e) =>
            {
                if (updating) return;
                BeginEdit(n);
                updating = true; SetSlider(t, (double)n.Value); updating = false;
                setter((double)n.Value); RefreshAll();
            };
            NumberBox.Keep(n);
            t.Scroll += (s, e) =>
            {
                if (updating) return;
                BeginEdit(n);
                updating = true; n.Value = t.Value; updating = false;
                setter(t.Value); RefreshAll();
            };
            box.Controls.AddRange(new Control[] { lbl, n, t });
            nud = n; tb = t;
        }

        /// <summary>The slider covers its usual range, grows for a larger value and goes back to the usual range when the value is small again.</summary>
        static void SetSlider(TrackBar t, double v)
        {
            int usual = t.Tag is int ? (int)t.Tag : t.Maximum;
            int wanted = (int)Math.Max(usual, Math.Ceiling(v));
            if (t.Maximum != wanted) t.Maximum = wanted;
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
            if (dynamicsForm != null) dynamicsForm.Panel.SetAngle(theta2);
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

        /// <param name="key">English key of a name the program made up (translated again when the language changes); null for a name the user chose.</param>
        public void LoadModel(Linkage m, string name, PointF[] path = null, string key = null)
        {
            CloseDynamics();
            CloseMotor();
            CloseRequirements();
            if (!restoring)
            {
                DesignState incoming = new DesignState { Model = m, Name = name, Key = key, Target = path };
                if (!State().SameAs(incoming)) { history.Record(State()); lastEditSource = null; UpdateEditMenu(); }
            }
            model = m;
            if (path != null) model.TargetPath = (PointF[])path.Clone();
            else path = model.TargetPath;
            designName = name;
            designKey = key;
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

        // ---------------------------------------------------------------- undo and redo
        DesignState State()
        {
            return new DesignState { Model = model.Clone(), Name = designName, Key = designKey, Target = target };
        }

        /// <summary>Call before a number box, slider or check box changes the design: the first edit of a run (same control, less than a second apart) records the old state.</summary>
        void BeginEdit(object source)
        {
            long now = Clock();
            if (!(ReferenceEquals(lastEditSource, source) && now - lastEditTick < EditGroupMs)) { history.Record(State()); UpdateEditMenu(); }
            lastEditSource = source; lastEditTick = now;
        }

        void UpdateEditMenu()
        {
            if (miUndo != null) miUndo.Enabled = history.CanUndo;
            if (miRedo != null) miRedo.Enabled = history.CanRedo;
        }

        internal bool CanUndo { get { return history.CanUndo; } }
        internal bool CanRedo { get { return history.CanRedo; } }

        /// <summary>Go back one step (Ctrl+Z). Returns false when there is nothing to undo.</summary>
        internal bool Undo()
        {
            DesignState back = history.Undo(State());
            if (back == null) return false;
            Restore(back);
            return true;
        }

        internal bool Redo()
        {
            DesignState forward = history.Redo(State());
            if (forward == null) return false;
            Restore(forward);
            return true;
        }

        /// <summary>Put a remembered design back; the crank angle and the view stay as they are.</summary>
        void Restore(DesignState s)
        {
            CloseDynamics();
            CloseMotor();
            CloseRequirements();
            restoring = true;
            try
            {
                model = s.Model.Clone();
                designKey = s.Key;
                designName = s.Key != null ? Loc.T(s.Key) : s.Name;
                target = s.Target;
                canvas.Model = model;
                foreach (PlotPanel p in plots) p.Model = model;
                updating = true;
                chkTarget.Enabled = target != null;
                updating = false;
                canvas.View.Target = chkTarget.Checked ? target : null;
                SyncModelControls();
                RefreshAll();
            }
            finally { restoring = false; lastEditSource = null; UpdateEditMenu(); }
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
            CloseMotor();
            CloseRequirements();
            if (!model.Solve(theta2).Valid) theta2 = FirstValidAngle(theta2);
            canvas.Theta2 = theta2;
            if (dynamicsForm != null) dynamicsForm.Panel.SetAngle(theta2);
            canvas.Rebuild();
            RefreshAnalysis();
        }

        /// <summary>Charts, text and status bar; the canvas is left alone (used while a joint is dragged).</summary>
        void RefreshAnalysis()
        {
            if (dynamicsForm != null) dynamicsForm.Panel.Rebuild();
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
                ? Loc.F("theta2 {0:F1}  theta3 {1:F1}  theta4 {2:F1}  mu {3:F1}  w4/w2 {4:F2}", theta2 * 180 / Math.PI, Deg(p.Theta3), Deg(p.Theta4), p.EffectiveTransmissionDeg, p.Omega4)
                : Loc.F("theta2 {0}  (cannot assemble)", (theta2 * 180 / Math.PI).ToString("F1"));
        }

        static double Deg(double r) { return r * 180 / Math.PI; }

        void OpenDynamics()
        {
            CloseMotor();
            CloseRequirements();
            if (dynamicsForm != null) { dynamicsForm.Activate(); return; }
            dynamicsForm = new DynamicsForm(model, () => canvas.Invalidate(), BeginEdit);
            dynamicsForm.Panel.VectorsChanged += value => { canvas.View.ShowForces = value; canvas.Invalidate(); };
            dynamicsForm.FormClosed += (s, e) => { dynamicsForm = null; canvas.View.ShowForces = false; canvas.Invalidate(); };
            dynamicsForm.Panel.SetAngle(theta2);
            dynamicsForm.Show(this);
        }

        void CloseDynamics() { if (dynamicsForm != null) dynamicsForm.Close(); }

        void OpenMotor()
        {
            if (motorForm != null) { motorForm.Activate(); return; }
            CloseDynamics(); CloseRequirements(); Pause();
            motorForm = new MotorForm(model, SetAngle, BeginEdit, result => { lastSimulation = result; simulationKey = result == null ? null : SimulationKey(model); });
            motorForm.FormClosed += (s, e) => motorForm = null;
            motorForm.Show(this);
        }

        void CloseMotor() { if (motorForm != null) motorForm.Close(); }

        static string SimulationKey(Linkage m)
        {
            Linkage copy = m.Clone(); copy.Requirements = new RequirementLimits(); copy.TargetPath = null;
            return DesignStore.Serialize(copy);
        }

        void OpenRequirements()
        {
            if (requirementsForm != null) { requirementsForm.Activate(); return; }
            CloseDynamics(); CloseMotor(); CloseVerification();
            MotorResult simulation = simulationKey == SimulationKey(model) ? lastSimulation : null;
            requirementsForm = new RequirementsForm(model, simulation, BeginEdit);
            requirementsForm.FormClosed += (s, e) => requirementsForm = null;
            requirementsForm.Show(this);
        }
        void CloseRequirements() { if (requirementsForm != null) requirementsForm.Close(); CloseVerification(); }

        void OpenVerification()
        {
            if (verificationForm != null) { verificationForm.Activate(); return; }
            CloseDynamics(); CloseMotor(); if (requirementsForm != null) requirementsForm.Close();
            verificationForm = new VerificationForm(model);
            verificationForm.FormClosed += (s, e) => verificationForm = null;
            verificationForm.Show(this);
        }
        void CloseVerification() { if (verificationForm != null) verificationForm.Close(); }

        // ---------------------------------------------------------------- motion
        void TogglePlay()
        {
            CloseMotor();
            timer.Enabled = !timer.Enabled;
            btnPlay.Text = timer.Enabled ? Loc.T("Pause") : Loc.T("Play");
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
            double step = (dynamicsForm == null ? tbSpeed.Value * Math.PI / 180 : model.Dynamics.Rpm * 2 * Math.PI / 60) * timer.Interval / 1000.0 * dir;
            double next = theta2 + step;
            double nn = next % (2 * Math.PI); if (nn < 0) nn += 2 * Math.PI;
            // Check intermediate positions as well: a large step must not jump across an unassemblable interval.
            int samples = Math.Max(1, (int)Math.Ceiling(Math.Min(Math.Abs(step), 2 * Math.PI) * 180 / Math.PI));
            double checkedStep = Math.Sign(step) * Math.Min(Math.Abs(step), 2 * Math.PI);
            bool valid = true;
            for (int i = 1; i <= samples; i++)
                if (!model.Solve(theta2 + checkedStep * i / samples).Valid) { valid = false; break; }
            if (valid && model.Solve(nn).Valid) SetAngle(next);
            else dir = -dir;                       // limited rocker range: bounce back at the dead point
        }

        // ---------------------------------------------------------------- file commands
        void SaveDesign(object s, EventArgs e)
        {
            using (SaveFileDialog dlg = new SaveFileDialog { Filter = Loc.T("FourBar design (*.fbar)|*.fbar"), DefaultExt = "fbar", FileName = currentFile ?? "design.fbar" })
            {
                if (Headless.Dialog(dlg, this) != DialogResult.OK) return;
                if (TryFile(Loc.T("Save"), () => DesignStore.Save(dlg.FileName, model)))
                {
                    currentFile = dlg.FileName;
                    designName = Path.GetFileNameWithoutExtension(dlg.FileName);
                    designKey = null;
                    RefreshAnalysis();
                }
            }
        }

        void OpenDesign(object s, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog { Filter = Loc.T("FourBar design (*.fbar)|*.fbar") })
            {
                if (Headless.Dialog(dlg, this) != DialogResult.OK) return;
                TryFile(Loc.T("Open"), () =>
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
            catch (Exception ex) when (ex is IOException || ex is FormatException || ex is UnauthorizedAccessException || ex is Microsoft.Data.Sqlite.SqliteException)
            {
                Headless.Message(this, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        void OpenLibrary(object s, EventArgs e)
        {
            TryFile(Loc.T("Design library"), () =>
            {
                using (LibraryForm f = new LibraryForm(DesignDb.Default, model))
                    if (Headless.Dialog(f, this) == DialogResult.OK) { LoadModel(f.Chosen, f.ChosenName); currentFile = null; }
            });
        }

        void CompareWithFile(object s, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog { Filter = Loc.T("FourBar design (*.fbar)|*.fbar"), Title = Loc.T("Compare the current design with...") })
            {
                if (Headless.Dialog(dlg, this) != DialogResult.OK) return;
                TryFile(Loc.T("Compare"), () =>
                {
                    Linkage other = DesignStore.Load(dlg.FileName);
                    using (CompareForm f = new CompareForm(model.Clone(), designName, other, Path.GetFileNameWithoutExtension(dlg.FileName))) Headless.Dialog(f, this);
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
                if (Headless.Dialog(dlg, this) != DialogResult.OK) return;
                TryFile(Loc.T("Export CSV"), () => File.WriteAllText(dlg.FileName, CsvText(model), new UTF8Encoding(false)));
            }
        }

        void ExportPng(object s, EventArgs e)
        {
            using (SaveFileDialog dlg = new SaveFileDialog { Filter = "PNG (*.png)|*.png", DefaultExt = "png", FileName = "fourbar.png" })
            {
                if (Headless.Dialog(dlg, this) != DialogResult.OK) return;
                TryFile(Loc.T("Export PNG"), () =>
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
            TryPrint(() => { using (PageSetupDialog dlg = new PageSetupDialog { Document = report, EnableMetric = true }) Headless.Dialog(dlg, this); });
        }

        void PrintPreview(object s, EventArgs e)
        {
            TryPrint(() =>
            {
                using (PrintPreviewDialog dlg = new PrintPreviewDialog { Document = report, Width = 900, Height = 900, UseAntiAlias = true }) Headless.Dialog(dlg, this);
            });
        }

        void Print(object s, EventArgs e)
        {
            TryPrint(() =>
            {
                using (PrintDialog dlg = new PrintDialog { Document = report, UseEXDialog = true })
                    if (Headless.Dialog(dlg, this) == DialogResult.OK) report.Print();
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
                Headless.Message(this, Loc.F("Printing is not possible: {0}", ex.Message), Loc.T("Print"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            if (wasPlaying && !timer.Enabled) TogglePlay();
        }

        // ---------------------------------------------------------------- synthesis and help
        void OpenPathSynthesis(object s, EventArgs e)
        {
            using (PathForm f = new PathForm(model.Clone()))
            {
                if (Headless.Dialog(f, this) == DialogResult.OK && f.Result != null)
                {
                    LoadModel(f.Result.Clone(), Loc.T("Path synthesis result"), f.Target, "Path synthesis result");
                    currentFile = null;
                }
            }
        }

        void OpenSynthesis(object s, EventArgs e)
        {
            using (SynthesisForm f = new SynthesisForm(model.D))
            {
                if (Headless.Dialog(f, this) == DialogResult.OK && f.Result != null)
                {
                    LoadModel(f.Result.Clone(), Loc.T("Function synthesis result"), null, "Function synthesis result");
                    currentFile = null;
                }
            }
        }

        void RunSelfTestFromMenu(object s, EventArgs e)
        {
            string path = Path.Combine(Path.GetTempPath(), "fourbar_selftest.txt");
            Cursor = Cursors.WaitCursor;
            int code = SelfTest.Run(path);
            Cursor = Cursors.Default;
            Headless.Message(this, File.ReadAllText(path), code == 0 ? Loc.T("Self test: all passed") : Loc.T("Self test: FAILED"));
        }

        TourForm tour;

        void ShowTour(object s, EventArgs e)
        {
            if (tour != null && !tour.IsDisposed) { tour.Activate(); return; }
            tour = new TourForm(this);
            tour.Begin();
        }

        /// <summary>Used by the demo tour: show a design paused at a fixed angle, view reset, nothing else changed.</summary>
        internal void TourSetup(Linkage m, string name, string key, double angleDeg, PointF[] path)
        {
            Pause();
            LoadModel(m, Loc.T(name), path, key);
            double a = angleDeg * Math.PI / 180;
            if (model.Solve(a).Valid) SetAngle(a);
        }

        /// <summary>Set by the self test: the preview window then stays empty, because laying out a page asks the printer driver, which can stall for a minute.</summary>
        internal static bool PreviewWithoutPrinter;

        /// <summary>The print preview of the report as an ordinary window (the tour shows it next to its own window).</summary>
        internal Form CreatePreview(Size size)
        {
            return new AppPreviewDialog { Document = PreviewWithoutPrinter ? null : report, Width = size.Width, Height = size.Height, UseAntiAlias = true };
        }

        void ShowControls(object s, EventArgs e)
        {
            Headless.Message(this,
                Loc.T("Left-drag on empty space or on joint A: turn the crank\r\n" +
                "Left-drag joint B: change coupler and rocker length\r\n" +
                "Left-drag point P: move the coupler point\r\n" +
                "Left-drag pivot O4: change the ground link\r\n" +
                "Wheel: zoom     Right-drag: pan     Home: reset view\r\n" +
                "Arrow keys: step the crank 1 deg (Shift: 10 deg)\r\n" +
                "Space: play / pause\r\n" +
                "Click on a chart: move the crank to that angle\r\n" +
                "(Keys work after clicking the drawing.)"),
                Loc.T("Mouse and keyboard"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void ShowAbout(object s, EventArgs e)
        {
            Headless.Message(this,
                Loc.T("FourBar - planar four-bar linkage analysis and synthesis\r\n" +
                "Windows Program Design final project\r\n\r\n" +
                "Position: closed-form branch + Newton-Raphson\r\nVelocity and acceleration: Jacobian solve\r\n" +
                "Function synthesis: Freudenstein, 3 precision points\r\nPath synthesis: differential evolution + Nelder-Mead"),
                Loc.T("About"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}

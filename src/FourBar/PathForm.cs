using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>
    /// "Draw a path, get a mechanism": the user draws a closed path (or picks a shape), a search running on a background
    /// thread looks for a four-bar whose coupler point follows it, and the best design so far is animated while it works.
    /// </summary>
    public class PathForm : AppForm
    {
        readonly SketchPanel sketch;
        readonly ComboBox shapes, effort;
        readonly NumericUpDown minTrans, maxRatio, maxLength, seedBox;
        readonly CheckBox fullRotation, sameDirection;
        readonly ListView candidates;
        readonly ConvergencePanel convergence;
        bool updatingCandidates;
        bool searchHasFeasible;
        bool searchCancelled;
        readonly Button find, stop, use, clear, copy;
        readonly ProgressBar progress;
        readonly Label report;
        readonly Panel side;
        readonly GroupBox outcome;
        readonly System.Windows.Forms.Timer timer;
        CancellationTokenSource cancel;
        double angle;
        int motionDirection = 1;
        bool choosing;                               // a shape of the box is being put on the board (so the box keeps showing it)

        internal SketchPanel Sketch { get { return sketch; } }
        internal string ShapeBoxText { get { return shapes.Text; } }
        internal int CandidateCount { get { return candidates.Items.Count; } }

        /// <summary>The mechanism accepted by the user and the path it was fitted to.</summary>
        public Linkage Result { get; private set; }
        public PointF[] Target { get; private set; }

        public PathForm(Linkage current)
        {
            Font = Loc.Ui();
            Text = Loc.T("Path synthesis - draw a path, get a mechanism");
            ClientSize = new Size(1040, 660);
            MinimumSize = new Size(860, 560);
            StartPosition = FormStartPosition.CenterParent;

            sketch = new SketchPanel { Dock = DockStyle.Fill };
            sketch.PathDrawn += () => { if (!choosing) shapes.SelectedIndex = 0; ClearResults(); find.Enabled = true; report.Text = Loc.T("Path ready. Press \"Find mechanism\"."); };

            side = new Panel { Dock = DockStyle.Right, Width = 320, Padding = new Padding(8), AutoScroll = true };
            GroupBox target = new GroupBox { Text = Loc.T("1. Target path"), Left = 8, Top = 8, Width = 284, Height = 122 };
            target.Controls.Add(new Label { Text = Loc.T("Draw with the left mouse button, or pick:"), Left = 10, Top = 22, Width = 264 });
            shapes = new ComboBox { Left = 10, Top = 48, Width = 262, DropDownStyle = ComboBoxStyle.DropDownList };
            shapes.Items.Add(Loc.T("Pick a shape..."));        // what the box shows until a shape is picked
            foreach (string name in PathSynthesis.ShapeNames) shapes.Items.Add(Loc.T(name));
            shapes.SelectedIndex = 0;
            shapes.SelectionChangeCommitted += (s, e) => { if (shapes.SelectedIndex > 0) PutShape(PathSynthesis.ShapeNames[shapes.SelectedIndex - 1]); };
            copy = new Button { Text = Loc.T("Copy current curve"), Left = 10, Top = 82, Width = 150, Height = 28 };
            copy.Click += (s, e) => CopyCurve(current);
            clear = new Button { Text = Loc.T("Clear"), Left = 172, Top = 82, Width = 100, Height = 28 };
            clear.Click += (s, e) => { sketch.Clear(); shapes.SelectedIndex = 0; ClearResults(); find.Enabled = false; report.Text = Loc.T("Draw a closed path."); };
            target.Controls.AddRange(new Control[] { shapes, copy, clear });

            GroupBox search = new GroupBox { Text = Loc.T("2. Search"), Left = 8, Top = 138, Width = 284, Height = 320 };
            search.Controls.Add(new Label { Text = Loc.T("Min transmission angle"), Left = 10, Top = 26, Width = 150 });
            minTrans = new NumericUpDown { Left = 172, Top = 22, Width = 100, Minimum = 0, Maximum = 90, Value = 40 };
            NumberBox.Keep(minTrans);
            search.Controls.Add(new Label { Text = Loc.T("Maximum link ratio"), Left = 10, Top = 60, Width = 150 });
            maxRatio = new NumericUpDown { Left = 172, Top = 56, Width = 100, DecimalPlaces = 1, Minimum = 1, Maximum = 100, Value = 8 };
            search.Controls.Add(new Label { Text = Loc.T("Maximum link (mm)"), Left = 10, Top = 94, Width = 150 });
            maxLength = new NumericUpDown { Left = 172, Top = 90, Width = 100, Minimum = 1, Maximum = 5000, Value = 5000 };
            search.Controls.Add(new Label { Text = Loc.T("Random seed"), Left = 10, Top = 128, Width = 150 });
            seedBox = new NumericUpDown { Left = 172, Top = 124, Width = 100, Minimum = 0, Maximum = 1000000, Value = 1 };
            fullRotation = new CheckBox { Left = 10, Top = 156, Width = 260, Height = 24, Text = Loc.T("Require full crank rotation"), Checked = true };
            sameDirection = new CheckBox { Left = 10, Top = 181, Width = 260, Height = 24, Text = Loc.T("Match traversal direction") };
            search.Controls.Add(new Label { Text = Loc.T("Effort"), Left = 10, Top = 214, Width = 150 });
            effort = new ComboBox { Left = 172, Top = 210, Width = 100, DropDownStyle = ComboBoxStyle.DropDownList };
            effort.Items.AddRange(new object[] { Loc.T("Quick"), Loc.T("Normal"), Loc.T("Thorough") });
            effort.SelectedIndex = 1;
            find = new Button { Text = Loc.T("Find mechanism"), Left = 10, Top = 248, Width = 150, Height = 30, Enabled = false };
            find.Click += Find_Click;
            stop = new Button { Text = Loc.T("Stop"), Left = 172, Top = 248, Width = 100, Height = 30, Enabled = false };
            stop.Click += (s, e) => { if (cancel != null) cancel.Cancel(); };
            progress = new ProgressBar { Left = 10, Top = 288, Width = 262, Height = 16 };
            NumberBox.Keep(maxRatio); NumberBox.Keep(maxLength); NumberBox.Keep(seedBox);
            search.Controls.AddRange(new Control[] { minTrans, maxRatio, maxLength, seedBox, fullRotation, sameDirection, effort, find, stop, progress });

            outcome = new GroupBox { Text = Loc.T("3. Result"), Left = 8, Top = 466, Width = 284, Height = 550 };
            report = new Label { Left = 10, Top = 22, Width = 264, Height = 150, Font = Loc.Ui(9), Text = Loc.T("Draw a closed path.") };
            candidates = new ListView { Left = 10, Top = 178, Width = 262, Height = 100, View = View.Details, FullRowSelect = true, MultiSelect = false };
            candidates.Columns.Add(Loc.T("RMS (mm)"), 110); candidates.Columns.Add(Loc.T("Max (mm)"), 96); candidates.Columns.Add(Loc.T("Status"), 55);
            candidates.SelectedIndexChanged += (s, e) => { if (!updatingCandidates && candidates.SelectedItems.Count > 0) ApplyResult((PathResult)candidates.SelectedItems[0].Tag, true, true); };
            convergence = new ConvergencePanel { Left = 10, Top = 286, Width = 262, Height = 100 };
            Label definition = new Label { Left = 10, Top = 393, Width = 264, Height = 110, Text = Loc.T("RMS and maximum: distances between 64 equally spaced point pairs after least-squares similarity, cyclic shift and optional reversal. The candidate uses 120 input samples. Failing candidates are ranked by constraint excess.") };
            use = new Button { Text = Loc.T("Use this mechanism"), Left = 10, Top = 510, Width = 150, Height = 30, Enabled = false, DialogResult = DialogResult.OK };
            Button close = new Button { Text = Loc.T("Cancel"), Left = 172, Top = 510, Width = 100, Height = 30, DialogResult = DialogResult.Cancel };
            CancelButton = close;
            outcome.Controls.AddRange(new Control[] { report, candidates, convergence, definition, use, close });
            side.Controls.AddRange(new Control[] { target, search, outcome });

            Controls.Add(sketch);
            Controls.Add(side);

            timer = new System.Windows.Forms.Timer { Interval = 30 };
            timer.Tick += (s, e) =>
            {
                if (sketch.View.Model == null) return;
                if (!sketch.View.Model.Solve(angle).Valid) angle = Motion.FirstValid(sketch.View.Model, angle);
                double next = angle + 0.04 * motionDirection;
                if (sketch.View.Model.Solve(next).Valid) angle = next;
                else
                {
                    double inside = angle, outside = next;
                    for (int i = 0; i < 30; i++) { double mid = (inside + outside) / 2; if (sketch.View.Model.Solve(mid).Valid) inside = mid; else outside = mid; }
                    angle = inside; motionDirection = -motionDirection;
                }
                angle %= 2 * Math.PI; if (angle < 0) angle += 2 * Math.PI;
                sketch.Theta2 = angle;
                sketch.Invalidate();
            };
            timer.Start();
            FormClosing += (s, e) => { if (cancel != null) cancel.Cancel(); };
            FormClosed += (s, e) => timer.Dispose();
        }

        /// <summary>Preset a shape (used by the screenshot mode).</summary>
        public void SelectShape(string name)
        {
            PutShape(name);
        }

        /// <summary>Put a given target path and search settings on the board (used by the screenshot mode for the feeder case).</summary>
        internal void Preset(PointF[] target, PathOptions o)
        {
            sketch.SetPath(target); shapes.SelectedIndex = 0; find.Enabled = true;
            minTrans.Value = (decimal)o.MinTransmissionDeg; maxRatio.Value = (decimal)Math.Min((double)maxRatio.Maximum, o.MaxLinkRatio);
            maxLength.Value = (decimal)Math.Min((double)maxLength.Maximum, o.MaxLength); seedBox.Value = o.Seed;
            fullRotation.Checked = o.RequireFullRotation; sameDirection.Checked = o.SameDirection; effort.SelectedIndex = 1;
        }

        void PutShape(string name)
        {
            choosing = true;
            try { shapes.SelectedIndex = Array.IndexOf(PathSynthesis.ShapeNames, name) + 1; sketch.SetPath(PathSynthesis.Shape(name)); }
            finally { choosing = false; }
        }

        /// <summary>Show a finished search result (used by the screenshot mode and after each search).</summary>
        public void ShowResult(PathResult r, bool finished)
        {
            searchHasFeasible = r.Feasible;
            if (r.Candidates != null) foreach (PathResult candidate in r.Candidates) if (candidate.Feasible) searchHasFeasible = true;
            updatingCandidates = true;
            try
            {
                candidates.Items.Clear();
                if (r.Candidates != null) foreach (PathResult candidate in r.Candidates)
                {
                    ListViewItem item = new ListViewItem(candidate.RmsError.ToString("F2"));
                    item.SubItems.Add(candidate.MaxError.ToString("F2")); item.SubItems.Add(Loc.T(candidate.Feasible ? "PASS" : "FAIL")); item.Tag = candidate;
                    candidates.Items.Add(item);
                }
            }
            finally { updatingCandidates = false; }
            convergence.Values = r.Convergence; convergence.Invalidate();
            ApplyResult(r, finished, false);
        }

        void ClearResults()
        {
            Result = null; Target = null; use.Enabled = false; candidates.Items.Clear();
            convergence.Values = null; convergence.Invalidate(); progress.Value = 0; searchCancelled = false;
        }

        void ApplyResult(PathResult r, bool finished, bool selected)
        {
            sketch.ShowMechanism(r.Model);
            string headline = !finished ? Loc.F("Searching, run {0} of {1}", r.Run, r.Runs) :
                selected ? Loc.T("Selected candidate") : searchCancelled ? Loc.T("Search stopped; best candidate so far") :
                !r.Feasible ? Loc.T(searchHasFeasible ? "Candidate violates constraints" : "no design meeting the constraints was found in this search (this does not prove none exists)") : Loc.T("Best design found");
            string violations = "";
            if (!r.Feasible) foreach (string violation in r.Violations.Split(new[] { ", " }, StringSplitOptions.None)) violations += " " + Loc.T(violation);
            report.Text = headline + (r.Feasible ? "" : "\r\n" + Loc.T("Violations:") + violations) + "\r\n" +
                Loc.F("RMS {0:F2} mm; max {1:F2} mm\r\nMinimum transmission {2:F1} deg", r.RmsError, r.MaxError, r.MinTransDeg);
            Result = r.Model;
            use.Enabled = finished && (r.Violations == null || !r.Violations.Contains("Editor size limits"));
        }

        void CopyCurve(Linkage m)
        {
            List<PointF> curve = PathSynthesis.CouplerCurve(m, 240);
            if (curve == null)
                Headless.Message(this, Loc.T("The crank of the current design cannot turn a full circle, so its coupler curve is not one closed loop."),
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            else sketch.SetPath(curve);
        }

        PathOptions Options()
        {
            PathOptions o = new PathOptions { MinTransmissionDeg = (double)minTrans.Value, MaxLinkRatio = (double)maxRatio.Value,
                MaxLength = (double)maxLength.Value, Seed = (int)seedBox.Value, RequireFullRotation = fullRotation.Checked, SameDirection = sameDirection.Checked };
            if (effort.SelectedIndex == 0) { o.Runs = 1; o.Generations = 250; }
            else if (effort.SelectedIndex == 2) { o.Runs = 8; o.Generations = 600; o.Population = 100; }
            else { o.Runs = 3; o.Generations = 400; }
            return o;
        }

        async void Find_Click(object sender, EventArgs e) { await SearchAsync(); }

        /// <summary>Run the search for the path on the board (what the "Find mechanism" button does); the task ends when the search has finished.</summary>
        public async Task SearchAsync()
        {
            if (cancel != null) return;                   // one search at a time: a second one would overwrite the token of the first
            Target = sketch.Target; if (Target == null) return;
            PathOptions options = Options();
            searchCancelled = false;
            CancellationTokenSource source = cancel = new CancellationTokenSource();
            CancellationToken token = source.Token;
            SetBusy(true);
            report.Text = Loc.T("Searching...");
            bool finished = false;
            // Progress<T> brings the reports from the worker thread back to the user interface thread
            IProgress<PathResult> updates = new Progress<PathResult>(r =>
            {
                if (finished || IsDisposed) return;
                progress.Value = Math.Min(100, 100 * ((r.Run - 1) * r.Generations + r.Generation) / (r.Runs * r.Generations));
                ShowResult(r, false);
            });
            try
            {
                PointF[] target = Target;
                PathResult best = await Task.Run(() => PathSynthesis.Run(target, options, updates.Report, token));
                finished = true;
                if (IsDisposed) return;
                if (best == null) report.Text = token.IsCancellationRequested ? Loc.T("Stopped before a design was found.") : Loc.T("no design meeting the constraints was found in this search (this does not prove none exists)");
                else
                {
                    searchCancelled = token.IsCancellationRequested;
                    ShowResult(best, true);
                    side.ScrollControlIntoView(outcome);
                    if (!token.IsCancellationRequested) progress.Value = 100;
                }
            }
            catch (ArgumentException ex)
            {
                if (!IsDisposed) report.Text = ex.Message;
            }
            finally
            {
                finished = true;
                if (!IsDisposed) SetBusy(false);
                source.Dispose();
                cancel = null;
            }
        }

        void SetBusy(bool busy)
        {
            find.Enabled = !busy; stop.Enabled = busy; clear.Enabled = !busy; copy.Enabled = !busy;
            shapes.Enabled = !busy; effort.Enabled = !busy; minTrans.Enabled = !busy; maxRatio.Enabled = !busy;
            maxLength.Enabled = !busy; seedBox.Enabled = !busy; fullRotation.Enabled = !busy; sameDirection.Enabled = !busy; candidates.Enabled = !busy;
            sketch.Locked = busy;
            if (busy) { use.Enabled = false; progress.Value = 0; }
        }
    }

    class ConvergencePanel : Panel
    {
        public List<double> Values;
        public ConvergencePanel() { DoubleBuffered = true; BackColor = Color.White; }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); e.Graphics.DrawString(Loc.T("Leader RMS (mm); constraints first"), Font, Brushes.Black, 2, 2);
            if (Values == null || Values.Count < 2) return;
            double lo = double.MaxValue, hi = double.MinValue;
            foreach (double v in Values) { lo = Math.Min(lo, v); hi = Math.Max(hi, v); }
            if (hi - lo < 1e-9) hi = lo + 1;
            PointF? previous = null;
            for (int i = 0; i < Values.Count; i++)
            {
                PointF point = new PointF(5 + (Width - 10) * i / (float)(Values.Count - 1), Height - 5 - (float)((Values[i] - lo) / (hi - lo) * (Height - 30)));
                if (previous.HasValue) e.Graphics.DrawLine(Pens.RoyalBlue, previous.Value, point); previous = point;
            }
        }
    }

    /// <summary>Drawing board for the target path; afterwards it also animates the mechanism that was found.</summary>
    public class SketchPanel : Panel
    {
        public readonly MechanismView View = new MechanismView { ShowLabels = false };
        public double Theta2;
        public bool Locked;
        public event Action PathDrawn;

        /// <summary>The prepared target (equally spaced points), or null.</summary>
        public PointF[] Target { get; private set; }

        readonly List<PointF> stroke = new List<PointF>();
        bool drawing;
        const float Span = 300;                       // world units across the shorter side of the empty board

        public SketchPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.White;
            Cursor = Cursors.Cross;
        }

        float Unit { get { return Math.Max(0.1f, Math.Min(ClientSize.Width, ClientSize.Height) / Span); } }

        PointF ToWorld(Point p) { return new PointF((p.X - ClientSize.Width / 2f) / Unit, (ClientSize.Height / 2f - p.Y) / Unit); }

        PointF ToScreen(PointF w) { return new PointF(ClientSize.Width / 2f + w.X * Unit, ClientSize.Height / 2f - w.Y * Unit); }

        public void Clear()
        {
            stroke.Clear(); Target = null; View.Model = null; View.Target = null;
            Invalidate();
        }

        public bool SetPath(IList<PointF> path)
        {
            PointF[] prepared = PathSynthesis.Prepare(path);
            Clear();
            if (prepared == null) return false;
            Target = prepared;
            if (PathDrawn != null) PathDrawn();
            Invalidate();
            return true;
        }

        public void ShowMechanism(Linkage m)
        {
            bool first = View.Model == null;
            View.Model = m; View.Target = Target;
            View.Area = ClientRectangle;
            View.Rebuild();
            if (first) Theta2 = 0;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (Locked || e.Button != MouseButtons.Left) return;
            Clear();
            drawing = true;
            stroke.Add(ToWorld(e.Location));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!drawing) return;
            PointF w = ToWorld(e.Location), last = stroke[stroke.Count - 1];
            if (Math.Abs(w.X - last.X) + Math.Abs(w.Y - last.Y) < 1) return;
            stroke.Add(w);
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!drawing) return;
            drawing = false;
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (PointF p in stroke) { minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X); minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y); }
            List<PointF> drawn = new List<PointF>(stroke);
            // a click or a tiny scribble is not a path
            if (drawn.Count < 8 || Math.Max(maxX - minX, maxY - minY) < 10) Clear();
            else SetPath(drawn);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (View.Model != null)
            {
                View.Area = ClientRectangle;
                View.Draw(g, Theta2);
                using (Font f = Loc.Ui(9)) g.DrawString(Loc.T("dashed: your path     pink: coupler curve of the mechanism"), f, Brushes.DimGray, 8, 8);
                return;
            }
            using (Pen axis = new Pen(Color.FromArgb(230, 230, 230)))
            {
                g.DrawLine(axis, 0, ClientSize.Height / 2, ClientSize.Width, ClientSize.Height / 2);
                g.DrawLine(axis, ClientSize.Width / 2, 0, ClientSize.Width / 2, ClientSize.Height);
            }
            List<PointF> shown = drawing ? stroke : (Target == null ? null : new List<PointF>(Target));
            if (shown == null || shown.Count < 2)
            {
                using (Font f = Loc.Ui(12))
                using (StringFormat centre = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(Loc.T("Hold the left mouse button and draw one closed loop here."), f, Brushes.Gray, ClientRectangle, centre);
                return;
            }
            PointF[] pts = new PointF[shown.Count];
            for (int i = 0; i < pts.Length; i++) pts[i] = ToScreen(shown[i]);
            using (Pen p = new Pen(Color.FromArgb(40, 40, 40), 2.5f) { DashStyle = drawing ? DashStyle.Solid : DashStyle.Dash })
            {
                if (drawing) g.DrawLines(p, pts); else g.DrawPolygon(p, pts);
            }
        }
    }
}

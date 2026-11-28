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
        readonly NumericUpDown minTrans;
        readonly Button find, stop, use, clear, copy;
        readonly ProgressBar progress;
        readonly Label report;
        readonly System.Windows.Forms.Timer timer;
        CancellationTokenSource cancel;
        double angle;
        int seed = 1;
        bool choosing;                               // a shape of the box is being put on the board (so the box keeps showing it)

        internal SketchPanel Sketch { get { return sketch; } }
        internal string ShapeBoxText { get { return shapes.Text; } }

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
            sketch.PathDrawn += () => { if (!choosing) shapes.SelectedIndex = 0; Result = null; use.Enabled = false; find.Enabled = true; report.Text = Loc.T("Path ready. Press \"Find mechanism\"."); };

            Panel side = new Panel { Dock = DockStyle.Right, Width = 300, Padding = new Padding(8) };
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
            clear.Click += (s, e) => { sketch.Clear(); shapes.SelectedIndex = 0; find.Enabled = false; use.Enabled = false; Result = null; report.Text = Loc.T("Draw a closed path."); };
            target.Controls.AddRange(new Control[] { shapes, copy, clear });

            GroupBox search = new GroupBox { Text = Loc.T("2. Search"), Left = 8, Top = 138, Width = 284, Height = 162 };
            search.Controls.Add(new Label { Text = Loc.T("Min transmission angle"), Left = 10, Top = 26, Width = 150 });
            minTrans = new NumericUpDown { Left = 172, Top = 22, Width = 100, Minimum = 0, Maximum = 60, Value = 30 };
            NumberBox.Keep(minTrans);
            search.Controls.Add(new Label { Text = Loc.T("Effort"), Left = 10, Top = 60, Width = 150 });
            effort = new ComboBox { Left = 172, Top = 56, Width = 100, DropDownStyle = ComboBoxStyle.DropDownList };
            effort.Items.AddRange(new object[] { Loc.T("Quick"), Loc.T("Normal"), Loc.T("Thorough") });
            effort.SelectedIndex = 1;
            find = new Button { Text = Loc.T("Find mechanism"), Left = 10, Top = 92, Width = 150, Height = 30, Enabled = false };
            find.Click += Find_Click;
            stop = new Button { Text = Loc.T("Stop"), Left = 172, Top = 92, Width = 100, Height = 30, Enabled = false };
            stop.Click += (s, e) => { if (cancel != null) cancel.Cancel(); };
            progress = new ProgressBar { Left = 10, Top = 132, Width = 262, Height = 16 };
            search.Controls.AddRange(new Control[] { minTrans, effort, find, stop, progress });

            GroupBox outcome = new GroupBox { Text = Loc.T("3. Result"), Left = 8, Top = 308, Width = 284, Height = 250 };
            report = new Label { Left = 10, Top = 22, Width = 264, Height = 172, Font = Loc.Mono(9), Text = Loc.T("Draw a closed path.") };
            use = new Button { Text = Loc.T("Use this mechanism"), Left = 10, Top = 204, Width = 150, Height = 30, Enabled = false, DialogResult = DialogResult.OK };
            Button close = new Button { Text = Loc.T("Cancel"), Left = 172, Top = 204, Width = 100, Height = 30, DialogResult = DialogResult.Cancel };
            CancelButton = close;
            outcome.Controls.AddRange(new Control[] { report, use, close });
            side.Controls.AddRange(new Control[] { target, search, outcome });

            Controls.Add(sketch);
            Controls.Add(side);

            timer = new System.Windows.Forms.Timer { Interval = 30 };
            timer.Tick += (s, e) =>
            {
                if (sketch.View.Model == null) return;
                angle = (angle + 0.04) % (2 * Math.PI);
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

        void PutShape(string name)
        {
            choosing = true;
            try { shapes.SelectedIndex = Array.IndexOf(PathSynthesis.ShapeNames, name) + 1; sketch.SetPath(PathSynthesis.Shape(name)); }
            finally { choosing = false; }
        }

        /// <summary>Show a finished search result (used by the screenshot mode and after each search).</summary>
        public void ShowResult(PathResult r, bool finished)
        {
            sketch.ShowMechanism(r.Model);
            report.Text = Loc.F(
                "{0}\r\nError (RMS)   {1:F2} units\r\n              {2:P2} of path size\r\nMin trans.    {3:F1} deg\r\n\r\n" +
                "d   {4,8:F2}\r\nr2  {5,8:F2}  (crank)\r\nr3  {6,8:F2}\r\nr4  {7,8:F2}\r\np   {8,8:F2}",
                finished ? Loc.T("Best design found") : Loc.F("Searching, run {0} of {1}", r.Run, r.Runs),
                r.RmsError, r.RelativeError, r.MinTransDeg, r.Model.D, r.Model.R2, r.Model.R3, r.Model.R4, r.Model.P);
            Result = r.Model;
            use.Enabled = finished;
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
            PathOptions o = new PathOptions { MinTransmissionDeg = (double)minTrans.Value, Seed = seed };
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
            seed += 100;                                  // pressing the button again explores other designs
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
                if (best == null) report.Text = Loc.T("Stopped before a design was found.");
                else
                {
                    ShowResult(best, true);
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
            shapes.Enabled = !busy; effort.Enabled = !busy; minTrans.Enabled = !busy;
            sketch.Locked = busy;
            if (busy) { use.Enabled = false; progress.Value = 0; }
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

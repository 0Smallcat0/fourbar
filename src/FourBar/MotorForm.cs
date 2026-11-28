using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FourBar
{
    public class MotorForm : AppForm
    {
        readonly Linkage model;
        readonly Action<double> showAngle;
        readonly Action<object> beforeEdit;
        readonly Action<MotorResult> onResult;
        readonly Button run, stop, play, export;
        readonly Label status;
        readonly MotorPlot plot;
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 30 };
        readonly Stopwatch clock = new Stopwatch();
        readonly NumericUpDown playback;
        CancellationTokenSource cancellation;
        MotorResult result;
        double playbackTime;
        bool closed;
        readonly List<NumericUpDown> inputs = new List<NumericUpDown>();

        public MotorForm(Linkage source, Action<double> showAngle, Action<object> beforeEdit = null, Action<MotorResult> onResult = null)
        {
            model = source; this.showAngle = showAngle; this.beforeEdit = beforeEdit; this.onResult = onResult;
            Text = Loc.T("Motor-driven simulation"); Font = Loc.Ui(); ClientSize = new Size(1100, 720);
            MinimumSize = new Size(980, 640); StartPosition = FormStartPosition.CenterParent;
            Panel left = new Panel { Dock = DockStyle.Left, Width = 375, Padding = new Padding(6), AutoScroll = true };
            MotorParameters p = model.Motor;
            AddNumber(left, 0, Loc.T("Stall torque (N·m)"), p.StallTorque, 0, 100000, 4, v => p.StallTorque = v);
            AddNumber(left, 1, Loc.T("No-load speed (rpm)"), p.NoLoadRpm, 0.001m, 100000, 3, v => p.NoLoadRpm = v);
            AddNumber(left, 2, Loc.T("Flywheel inertia (kg m²)"), p.Flywheel, 0, 1000000, 6, v => p.Flywheel = v);
            AddNumber(left, 3, Loc.T("Viscous friction (N·m s/rad)"), p.Friction, 0, 100000, 5, v => p.Friction = v);
            AddNumber(left, 4, Loc.T("Time step (s)"), p.Step, 0.000001m, 1, 6, v => p.Step = v);
            AddNumber(left, 5, Loc.T("Duration (s)"), p.Duration, 0.001m, 10000, 3, v => p.Duration = v);
            run = new Button { Left = 10, Top = 225, Width = 150, Height = 32, Text = Loc.T("Run simulation") };
            stop = new Button { Left = 175, Top = 225, Width = 150, Height = 32, Text = Loc.T("Stop"), Enabled = false };
            play = new Button { Left = 10, Top = 270, Width = 150, Height = 32, Text = Loc.T("Play"), Enabled = false };
            export = new Button { Left = 175, Top = 270, Width = 150, Height = 32, Text = Loc.T("Export CSV"), Enabled = false };
            Label speedLabel = new Label { Left = 10, Top = 320, Width = 220, Height = 24, Text = Loc.T("Playback speed (×)") };
            playback = new NumericUpDown { Left = 245, Top = 317, Width = 80, DecimalPlaces = 2, Minimum = 0.05m, Maximum = 20, Increment = 0.25m, Value = 1 };
            status = new Label { Left = 10, Top = 355, Width = 335, Height = 150, Text = Loc.T("Run a simulation to see its results.") };
            Label note = new Label { Left = 10, Top = 515, Width = 335, Height = 115, Text = Loc.T("Motor torque is stall torque × (1 − speed / no-load speed). Initial speed is zero; positive rotation is counterclockwise. Stall means |speed| ≤ 0.01 rad/s for the final 0.25 s.") };
            left.Controls.AddRange(new Control[] { run, stop, play, export, speedLabel, playback, status, note });
            plot = new MotorPlot { Dock = DockStyle.Fill }; Controls.Add(plot); Controls.Add(left);
            run.Click += async (s, e) => await RunAsync();
            stop.Click += (s, e) => { if (cancellation != null) cancellation.Cancel(); };
            play.Click += (s, e) => TogglePlay();
            export.Click += (s, e) => Export();
            timer.Tick += (s, e) => AdvancePlayback();
            FormClosing += (s, e) => { closed = true; timer.Stop(); if (cancellation != null) cancellation.Cancel(); };
            FormClosed += (s, e) => timer.Dispose();
        }

        void AddNumber(Control parent, int row, string label, double value, decimal min, decimal max, int decimals, Action<double> set)
        {
            int y = 15 + row * 34;
            Label text = new Label { Text = label, Left = 10, Top = y + 4, Width = 225, Height = 22 };
            NumericUpDown number = new NumericUpDown { Left = 240, Top = y, Width = 115, Minimum = min, Maximum = max, DecimalPlaces = decimals, Value = Math.Max(min, Math.Min(max, (decimal)value)) };
            number.ValueChanged += (s, e) => { if (beforeEdit != null) beforeEdit(number); set((double)number.Value); ClearResult(); };
            NumberBox.Keep(number); inputs.Add(number); parent.Controls.Add(text); parent.Controls.Add(number);
        }

        void ClearResult()
        {
            timer.Stop(); clock.Stop(); result = null;
            if (onResult != null) onResult(null);
            playbackTime = 0;
            if (plot != null) { plot.Result = null; plot.Invalidate(); }
            if (play != null) { play.Enabled = false; play.Text = Loc.T("Play"); export.Enabled = false; }
        }

        async Task RunAsync()
        {
            ClearResult();
            Linkage snapshot = model.Clone(); MotorParameters parameters = snapshot.Motor.Clone();
            cancellation = new CancellationTokenSource(); CancellationToken token = cancellation.Token;
            run.Enabled = false; stop.Enabled = true; foreach (NumericUpDown n in inputs) n.Enabled = false; status.Text = Loc.T("Simulating...");
            try
            {
                MotorResult found = await Task.Run(() => MotorSimulation.Run(snapshot, parameters, 0, 0, token), token);
                token.ThrowIfCancellationRequested();
                if (closed) return;
                result = found; plot.Result = found; plot.Invalidate();
                if (onResult != null) onResult(found.Error == null ? found : null);
                if (found.Error != null) status.Text = Loc.T(found.Error);
                else
                {
                    status.Text = found.HasCycle
                        ? Loc.F("Last cycle mean {0:F3} rad/s; fluctuation {1:P2}.\r\n{2}\r\n{3}", found.MeanSpeed, found.Fluctuation, Loc.T(found.Stalled ? "Motor stalled" : "No sustained stall detected"), Loc.T(found.Steady ? "Cycle mean settled within 1%." : "Steady cycle not established."))
                        : Loc.T("No complete forward cycle; mean and fluctuation are not available.") + "\r\n" + Loc.T(found.Stalled ? "Motor stalled" : "No sustained stall detected");
                    play.Enabled = export.Enabled = found.Samples.Count > 1;
                }
            }
            catch (OperationCanceledException) { if (!closed) status.Text = Loc.T("Simulation cancelled."); }
            finally
            {
                if (cancellation != null) { cancellation.Dispose(); cancellation = null; }
                if (!closed) { run.Enabled = true; stop.Enabled = false; foreach (NumericUpDown n in inputs) n.Enabled = true; }
            }
        }

        internal Task StartForTest() { return RunAsync(); }
        internal MotorResult ResultForTest { get { return result; } }

        void TogglePlay()
        {
            if (timer.Enabled) { timer.Stop(); clock.Stop(); play.Text = Loc.T("Play"); return; }
            if (result == null || result.Samples.Count == 0) return;
            if (playbackTime >= result.Samples[result.Samples.Count - 1].Time) playbackTime = 0;
            clock.Restart(); timer.Start(); play.Text = Loc.T("Pause");
        }

        void AdvancePlayback()
        {
            if (result == null) return;
            playbackTime += clock.Elapsed.TotalSeconds * (double)playback.Value; clock.Restart();
            int lo = 0, hi = result.Samples.Count - 1;
            while (lo < hi) { int mid = (lo + hi) / 2; if (result.Samples[mid].Time < playbackTime) lo = mid + 1; else hi = mid; }
            MotorSample sample = result.Samples[lo];
            if (showAngle != null) showAngle(sample.Q);
            plot.CursorTime = sample.Time; plot.Invalidate();
            if (lo == result.Samples.Count - 1) { timer.Stop(); clock.Stop(); play.Text = Loc.T("Play"); }
        }

        void Export()
        {
            if (result == null) return;
            using (SaveFileDialog dialog = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "motor.csv" })
                if (Headless.Dialog(dialog, this) == DialogResult.OK)
                    try { File.WriteAllText(dialog.FileName, MotorSimulation.Csv(result), new UTF8Encoding(false)); }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    { Headless.Message(this, ex.Message, Loc.T("Export CSV"), MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }

    class MotorPlot : Panel
    {
        public MotorResult Result;
        public double CursorTime;
        public MotorPlot() { DoubleBuffered = true; BackColor = Color.White; }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); if (Result == null || Result.Samples.Count < 2) return;
            for (int row = 0; row < 2; row++)
            {
                RectangleF r = new RectangleF(65, row * Height / 2f + 28, Width - 80, Height / 2f - 55);
                if (r.Width < 10 || r.Height < 10) return;
                Func<MotorSample, double> value = row == 0 ? s => s.Speed : s => s.Torque;
                double lo = double.PositiveInfinity, hi = double.NegativeInfinity;
                foreach (MotorSample s in Result.Samples) { lo = Math.Min(lo, value(s)); hi = Math.Max(hi, value(s)); }
                if (hi - lo < 1e-12) { lo -= 1; hi += 1; }
                double duration = Result.Samples[Result.Samples.Count - 1].Time;
                e.Graphics.DrawString(Loc.T(row == 0 ? "Speed (rad/s)" : "Motor torque (N·m)"), Font, Brushes.Black, r.Left, r.Top - 22);
                e.Graphics.DrawString(hi.ToString("G4"), Font, Brushes.Gray, 0, r.Top);
                e.Graphics.DrawString(lo.ToString("G4"), Font, Brushes.Gray, 0, r.Bottom - Font.Height);
                e.Graphics.DrawRectangle(Pens.Gray, r.X, r.Y, r.Width, r.Height);
                PointF? previous = null;
                int stride = Math.Max(1, Result.Samples.Count / Math.Max(1, Width * 2));
                using (Pen pen = new Pen(row == 0 ? Color.RoyalBlue : Color.DarkRed, 1.5f))
                    for (int index = 0; index < Result.Samples.Count; index += stride)
                    {
                        MotorSample s = Result.Samples[index];
                        PointF point = new PointF(r.Left + (float)(s.Time / duration) * r.Width, r.Bottom - (float)((value(s) - lo) / (hi - lo) * r.Height));
                        if (previous.HasValue) e.Graphics.DrawLine(pen, previous.Value, point); previous = point;
                    }
                float x = r.Left + (float)(CursorTime / duration) * r.Width; e.Graphics.DrawLine(Pens.Gray, x, r.Top, x, r.Bottom);
                e.Graphics.DrawString("0 s", Font, Brushes.Gray, r.Left, r.Bottom);
                e.Graphics.DrawString(duration.ToString("G4") + " s", Font, Brushes.Gray, r.Right - 55, r.Bottom);
            }
        }
    }
}

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>Editable mass properties and a one-revolution inverse-dynamics view.</summary>
    public class DynamicsPanel : UserControl
    {
        readonly Linkage model;
        readonly Action changed;
        readonly Action<object> beforeEdit;
        readonly List<Action> refreshProperties = new List<Action>();
        bool syncing;
        readonly Label current;
        readonly DynamicsPlot plot;
        double angle;
        public event Action<bool> VectorsChanged;

        public DynamicsPanel(Linkage model, Action changed, Action<object> beforeEdit = null)
        {
            this.model = model; this.changed = changed; this.beforeEdit = beforeEdit;
            Panel inputs = new Panel { Dock = DockStyle.Left, Width = 420, AutoScroll = true };
            FlowLayoutPanel flow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = false, FlowDirection = FlowDirection.TopDown };
            DynamicsParameters d = model.Dynamics;
            LinkGroup(flow, Loc.T("Crank 2"), d.Crank, () => model.R2);
            LinkGroup(flow, Loc.T("Coupler 3"), d.Coupler, () => model.R3);
            LinkGroup(flow, Loc.T("Rocker 4"), d.Rocker, () => model.R4);
            GroupBox loads = new GroupBox { Text = Loc.T("Loads and motion"), Width = 390, Height = 280 };
            AddNumber(loads, 0, Loc.T("Payload at P (kg)"), d.Payload, 0, 100000, v => d.Payload = v);
            AddNumber(loads, 1, Loc.T("Force X at P (N)"), d.ForceX, -100000, 100000, v => d.ForceX = v);
            AddNumber(loads, 2, Loc.T("Force Y at P (N)"), d.ForceY, -100000, 100000, v => d.ForceY = v);
            AddNumber(loads, 3, Loc.T("Rocker torque, CCW + (N·m)"), d.LoadTorque, -100000, 100000, v => d.LoadTorque = v);
            AddNumber(loads, 4, Loc.T("Input speed (rpm)"), d.Rpm, -100000, 100000, v => d.Rpm = v);
            AddNumber(loads, 5, Loc.T("Load start angle (deg)"), d.WindowStartDeg, -3600, 3600, v => d.WindowStartDeg = v);
            AddNumber(loads, 6, Loc.T("Load end angle (deg)"), d.WindowEndDeg, -3600, 3600, v => d.WindowEndDeg = v);
            CheckBox gravity = new CheckBox { Text = Loc.T("Gravity (world -Y)"), Left = 10, Top = 220, Width = 180, Checked = d.Gravity };
            CheckBox window = new CheckBox { Text = Loc.T("Limit loads to angle window"), Left = 10, Top = 245, Width = 260, Checked = d.WindowEnabled };
            gravity.CheckedChanged += (s, e) => { Before(gravity); d.Gravity = gravity.Checked; UpdateData(); };
            window.CheckedChanged += (s, e) => { Before(window); d.WindowEnabled = window.Checked; UpdateData(); };
            loads.Controls.AddRange(new Control[] { gravity, window }); flow.Controls.Add(loads);
            CheckBox vectors = new CheckBox { Text = Loc.T("Show joint force vectors"), Width = 300, Height = 26 };
            vectors.CheckedChanged += (s, e) => { if (VectorsChanged != null) VectorsChanged(vectors.Checked); };
            flow.Controls.Add(vectors);
            Label direction = new Label { Text = Loc.T("Vectors: O2 on crank, A on coupler, B on rocker, O4 on rocker; length is relative."), Width = 380, Height = 48 };
            flow.Controls.Add(direction);
            Label alias = new Label { Text = Loc.T("Fast animation can appear stationary or reversed due to display sampling."), Width = 380, Height = 42 };
            flow.Controls.Add(alias);
            Button export = new Button { Text = Loc.T("Export dynamics CSV..."), Width = 230, Height = 30 };
            export.Click += (s, e) =>
            {
                using (SaveFileDialog dialog = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "dynamics.csv" })
                    if (Headless.Dialog(dialog, FindForm()) == DialogResult.OK)
                        try { File.WriteAllText(dialog.FileName, DynamicsCycle.Csv(model), new UTF8Encoding(false)); }
                        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                        { Headless.Message(FindForm(), ex.Message, Loc.T("Export CSV"), MessageBoxButtons.OK, MessageBoxIcon.Error); }
            };
            flow.Controls.Add(export); inputs.Controls.Add(flow);
            current = new Label { Dock = DockStyle.Top, Height = 100, Padding = new Padding(5), Font = Loc.Mono(9) };
            plot = new DynamicsPlot { Dock = DockStyle.Fill };
            Controls.Add(plot); Controls.Add(current); Controls.Add(inputs);
            Rebuild();
        }

        void LinkGroup(FlowLayoutPanel flow, string title, LinkMass link, Func<double> length)
        {
            GroupBox box = new GroupBox { Text = title, Width = 390, Height = 202 };
            NumericUpDown mass = AddNumber(box, 0, Loc.T("Mass (kg)"), link.Mass, 0, 100000, v => link.Mass = v);
            NumericUpDown distance = AddNumber(box, 1, Loc.T("Centre distance (mm)"), link.Distance, 0, 100000, v => link.Distance = v);
            NumericUpDown offset = AddNumber(box, 2, Loc.T("Centre angle offset (deg)"), link.Offset * 180 / Math.PI, -3600, 3600, v => link.Offset = v * Math.PI / 180);
            NumericUpDown inertia = AddNumber(box, 3, Loc.T("Inertia at centre (kg m²)"), link.Inertia, 0, 1000000, v => link.Inertia = v, 9);
            CheckBox auto = new CheckBox { Text = Loc.T("Slender bar: auto centre and inertia"), Left = 10, Top = 158, Width = 360, Checked = link.Auto };
            distance.Enabled = offset.Enabled = inertia.Enabled = !link.Auto;
            auto.CheckedChanged += (s, e) => { Before(auto); link.Auto = auto.Checked; distance.Enabled = offset.Enabled = inertia.Enabled = !link.Auto; UpdateData(); };
            box.Height = 235;
            Label densityLabel = new Label { Text = Loc.T("Mass per length (kg/m)"), Left = 10, Top = 191, Width = 220, Height = 22 };
            NumericUpDown density = new NumericUpDown { Left = 255, Top = 187, Width = 120, DecimalPlaces = 3, Minimum = 0, Maximum = 100000, Value = Math.Min(100000, (decimal)(link.Mass / (length() / 1000))) };
            density.ValueChanged += (s, e) => { if (syncing) return; Before(density); link.Mass = Math.Min((double)mass.Maximum, (double)density.Value * length() / 1000); UpdateData(); };
            NumberBox.Keep(density); box.Controls.AddRange(new Control[] { auto, densityLabel, density });
            refreshProperties.Add(() =>
            {
                mass.Value = Math.Min(mass.Maximum, (decimal)link.Mass);
                distance.Value = Math.Min(distance.Maximum, (decimal)link.Distance);
                offset.Value = Math.Max(offset.Minimum, Math.Min(offset.Maximum, (decimal)(link.Offset * 180 / Math.PI)));
                inertia.Value = Math.Min(inertia.Maximum, (decimal)link.Inertia);
                density.Value = Math.Min(density.Maximum, (decimal)(link.Mass / (length() / 1000)));
            });
            flow.Controls.Add(box);
        }

        NumericUpDown AddNumber(Control box, int row, string label, double value, decimal min, decimal max, Action<double> set, int decimals = 3)
        {
            int y = 22 + row * 28;
            Label text = new Label { Text = label, Left = 10, Top = y + 3, Width = 240, Height = 22 };
            NumericUpDown number = new NumericUpDown { Name = label, Left = 255, Top = y, Width = 120, DecimalPlaces = decimals, Minimum = min, Maximum = max, Value = Math.Max(min, Math.Min(max, (decimal)value)) };
            number.ValueChanged += (s, e) => { if (syncing) return; Before(number); set((double)number.Value); UpdateData(); };
            NumberBox.Keep(number); box.Controls.Add(text); box.Controls.Add(number); return number;
        }

        void Before(object source) { if (beforeEdit != null) beforeEdit(source); }
        void UpdateData() { Rebuild(); if (changed != null) changed(); }
        public void Rebuild()
        {
            plot.Results = DynamicsCycle.Calculate(model); plot.Invalidate(); SetAngle(angle);
            syncing = true;
            try { foreach (Action refresh in refreshProperties) refresh(); } finally { syncing = false; }
        }
        public void SetAngle(double q)
        {
            angle = q; plot.Angle = q; plot.Invalidate();
            DynamicsResult r = Dynamics.Solve(model, model.Dynamics, q, model.Dynamics.Rpm * 2 * Math.PI / 60);
            current.Text = r.Valid
                ? Loc.F("Input torque {0:F3} N·m   Shaking ({1:F2}, {2:F2}) N   Moment {3:F3} N·m\r\nO2 ({4:F2}, {5:F2}) N   A ({6:F2}, {7:F2}) N\r\nB ({8:F2}, {9:F2}) N   O4 ({10:F2}, {11:F2}) N", r.InputTorque, r.ShakingX, r.ShakingY, r.ShakingMoment, r.O2X, r.O2Y, r.AX, r.AY, r.BX, r.BY, r.O4X, r.O4Y)
                : Loc.T("Unassemblable or singular position; no force result.");
        }
    }

    public class DynamicsForm : AppForm
    {
        public readonly DynamicsPanel Panel;
        public DynamicsForm(Linkage model, Action changed, Action<object> beforeEdit = null)
        {
            Text = Loc.T("Inverse dynamics"); Font = Loc.Ui(); ClientSize = new Size(1200, 750);
            MinimumSize = new Size(980, 640); StartPosition = FormStartPosition.CenterParent;
            Panel = new DynamicsPanel(model, changed, beforeEdit) { Dock = DockStyle.Fill }; Controls.Add(Panel);
        }
    }

    class DynamicsPlot : Panel
    {
        public DynamicsResult[] Results;
        public double Angle;
        public DynamicsPlot() { DoubleBuffered = true; BackColor = Color.White; }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); if (Results == null || Width < 120 || Height < 120) return;
            string[] titles = { Loc.T("Input torque (N·m)"), Loc.T("Joint reaction magnitudes (N)"), Loc.T("Shaking force magnitude (N)") };
            Func<DynamicsResult, double>[] get = { r => r.InputTorque, r => Math.Sqrt(r.O2X*r.O2X+r.O2Y*r.O2Y), r => Math.Sqrt(r.AX*r.AX+r.AY*r.AY), r => Math.Sqrt(r.BX*r.BX+r.BY*r.BY), r => Math.Sqrt(r.O4X*r.O4X+r.O4Y*r.O4Y), r => Math.Sqrt(r.ShakingX*r.ShakingX+r.ShakingY*r.ShakingY) };
            Color[] colors = { Color.DarkRed, Color.Blue, Color.Green, Color.DarkOrange, Color.Purple, Color.Teal };
            for (int row = 0; row < 3; row++)
            {
                RectangleF rect = new RectangleF(65, row * Height / 3f + 25, Width - 80, Height / 3f - 45);
                if (rect.Height < 10) return;
                int first = row == 0 ? 0 : row == 1 ? 1 : 5, last = row == 1 ? 4 : first;
                double lo = double.PositiveInfinity, hi = double.NegativeInfinity;
                for (int k = first; k <= last; k++) foreach (DynamicsResult r in Results) if (r.Valid) { double v = get[k](r); if (double.IsFinite(v)) { lo = Math.Min(lo, v); hi = Math.Max(hi, v); } }
                if (!double.IsFinite(lo)) { lo = -1; hi = 1; } if (hi - lo < 1e-9) { lo -= 1; hi += 1; }
                double pad = (hi - lo) * 0.05; lo -= pad; hi += pad;
                e.Graphics.DrawString(titles[row], Font, Brushes.Black, rect.Left, rect.Top - 20);
                if (row == 1)
                {
                    float legendX = rect.Right - 180;
                    for (int k = 1; k <= 4; k++) using (Brush brush = new SolidBrush(colors[k]))
                        e.Graphics.DrawString(new[] { "", "O2", "A", "B", "O4" }[k], Font, brush, legendX + (k - 1) * 42, rect.Top - 20);
                }
                e.Graphics.DrawRectangle(Pens.Gray, rect.X, rect.Y, rect.Width, rect.Height);
                e.Graphics.DrawString(hi.ToString("G4"), Font, Brushes.Gray, 0, rect.Top);
                e.Graphics.DrawString(lo.ToString("G4"), Font, Brushes.Gray, 0, rect.Bottom - Font.Height);
                var state = e.Graphics.Save(); e.Graphics.SetClip(rect, CombineMode.Intersect);
                for (int k = first; k <= last; k++) using (Pen pen = new Pen(colors[k], 1.5f))
                {
                    PointF? prev = null;
                    for (int i = 0; i < Results.Length; i++)
                    {
                        double v = Results[i].Valid ? get[k](Results[i]) : double.NaN;
                        if (!double.IsFinite(v)) { prev = null; continue; }
                        PointF p = new PointF(rect.Left + i * rect.Width / 360, rect.Bottom - (float)((v - lo) / (hi - lo) * rect.Height));
                        if (prev.HasValue) e.Graphics.DrawLine(pen, prev.Value, p); prev = p;
                    }
                }
                float x = rect.Left + (float)(Angle / (2 * Math.PI)) * rect.Width; e.Graphics.DrawLine(Pens.Gray, x, rect.Top, x, rect.Bottom);
                e.Graphics.Restore(state);
                e.Graphics.DrawString("0°", Font, Brushes.Gray, rect.Left, rect.Bottom); e.Graphics.DrawString("360°", Font, Brushes.Gray, rect.Right - 35, rect.Bottom);
            }
        }
    }
}

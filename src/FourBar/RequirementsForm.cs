using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FourBar
{
    public class RequirementsForm : AppForm
    {
        readonly Linkage model;
        readonly MotorResult simulation;
        readonly Action<object> beforeEdit;
        readonly List<Control> inputs = new List<Control>();
        readonly ListView table;
        readonly Label overall;
        readonly Button run, stop;
        CancellationTokenSource cancellation;
        bool closed;

        public RequirementsForm(Linkage model, MotorResult simulation, Action<object> beforeEdit = null)
        {
            this.model = model; this.simulation = simulation; this.beforeEdit = beforeEdit;
            Text = Loc.T("Requirement check"); Font = Loc.Ui(); ClientSize = new Size(1370, 760);
            MinimumSize = new Size(1100, 650); StartPosition = FormStartPosition.CenterParent;
            Panel left = new Panel { Dock = DockStyle.Left, Width = 390, AutoScroll = true };
            RequirementLimits r = model.Requirements;
            AddFlag(left, 0, Loc.T("Require full crank rotation"), r.FullRotation, v => r.FullRotation = v);
            AddFlag(left, 1, Loc.T("Check minimum transmission angle"), r.Transmission, v => r.Transmission = v);
            AddValue(left, 2, Loc.T("Minimum angle (deg)"), r.MinTransmission, 90, v => r.MinTransmission = v);
            AddFlag(left, 3, Loc.T("Check target path errors"), r.Path, v => r.Path = v);
            AddValue(left, 4, Loc.T("Maximum RMS (mm)"), r.MaxRms, 100000, v => r.MaxRms = v);
            AddValue(left, 5, Loc.T("Maximum path error (mm)"), r.MaxPathError, 100000, v => r.MaxPathError = v);
            AddFlag(left, 6, Loc.T("Check straight stroke"), r.Stroke, v => r.Stroke = v);
            AddValue(left, 7, Loc.T("Minimum stroke (mm)"), r.MinStroke, 100000, v => r.MinStroke = v);
            AddValue(left, 8, Loc.T("Maximum deviation (mm)"), r.StrokeDeviation, 100000, v => r.StrokeDeviation = v);
            AddFlag(left, 9, Loc.T("Check peak torque"), r.Torque, v => r.Torque = v);
            AddValue(left, 10, Loc.T("Maximum torque (N·m)"), r.MaxTorque, 100000, v => r.MaxTorque = v);
            AddFlag(left, 11, Loc.T("Check peak reaction"), r.Reaction, v => r.Reaction = v);
            AddValue(left, 12, Loc.T("Maximum reaction (N)"), r.MaxReaction, 100000, v => r.MaxReaction = v);
            AddFlag(left, 13, Loc.T("Check speed fluctuation"), r.Fluctuation, v => r.Fluctuation = v);
            AddValue(left, 14, Loc.T("Maximum fluctuation"), r.MaxFluctuation, 100000, v => r.MaxFluctuation = v);
            AddFlag(left, 15, Loc.T("Require no dead points"), r.NoDeadPoints, v => r.NoDeadPoints = v);
            run = new Button { Left = 10, Top = 525, Width = 160, Height = 30, Text = Loc.T("Check requirements") };
            stop = new Button { Left = 180, Top = 525, Width = 150, Height = 30, Text = Loc.T("Stop"), Enabled = false };
            Label note = new Label { Left = 10, Top = 565, Width = 360, Height = 95, Text = Loc.T("Straight stroke is the largest projected span of a contiguous sampled arc within the maximum deviation from its best-fit line. Save the design to keep these limits.") };
            left.Controls.AddRange(new Control[] { run, stop, note });
            overall = new Label { Dock = DockStyle.Top, Height = 45, Padding = new Padding(8), Text = Loc.T("Not checked") };
            table = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true };
            table.Columns.Add(Loc.T("Requirement"), 220); table.Columns.Add(Loc.T("Status"), 115); table.Columns.Add(Loc.T("Value"), 120);
            table.Columns.Add(Loc.T("Limit"), 250); table.Columns.Add(Loc.T("Method"), 360);
            Controls.Add(table); Controls.Add(overall); Controls.Add(left);
            run.Click += async (s, e) => await RunAsync();
            stop.Click += (s, e) => { if (cancellation != null) cancellation.Cancel(); };
            FormClosing += (s, e) => { closed = true; if (cancellation != null) cancellation.Cancel(); };
        }

        void Changed(Control source) { if (beforeEdit != null) beforeEdit(source); table.Items.Clear(); overall.Text = Loc.T("Not checked"); }
        void AddFlag(Control parent, int row, string text, bool value, Action<bool> set)
        {
            CheckBox box = new CheckBox { Left = 10, Top = 12 + row * 32, Width = 350, Height = 24, Text = text, Checked = value };
            box.CheckedChanged += (s, e) => { Changed(box); set(box.Checked); }; inputs.Add(box); parent.Controls.Add(box);
        }
        void AddValue(Control parent, int row, string text, double value, decimal max, Action<double> set)
        {
            Label label = new Label { Left = 26, Top = 16 + row * 32, Width = 230, Height = 22, Text = text };
            NumericUpDown box = new NumericUpDown { Left = 262, Top = 12 + row * 32, Width = 105, Minimum = 0, Maximum = max, DecimalPlaces = 3, Value = Math.Min(max, (decimal)value) };
            box.ValueChanged += (s, e) => { Changed(box); set((double)box.Value); }; NumberBox.Keep(box); inputs.Add(box); parent.Controls.AddRange(new Control[] { label, box });
        }
        internal async Task RunAsync()
        {
            Linkage snapshot = model.Clone(); cancellation = new CancellationTokenSource(); CancellationToken token = cancellation.Token;
            run.Enabled = false; stop.Enabled = true; foreach (Control c in inputs) c.Enabled = false; table.Items.Clear(); overall.Text = Loc.T("Checking...");
            try
            {
                List<RequirementRow> rows = await Task.Run(() => Requirements.Check(snapshot, simulation, token), token);
                token.ThrowIfCancellationRequested(); if (closed) return;
                foreach (RequirementRow row in rows)
                {
                    string status = !row.Passed.HasValue ? Loc.T("NOT CHECKED") : Loc.T(row.Passed.Value ? "PASS" : "FAIL");
                    ListViewItem item = new ListViewItem(Loc.T(row.Name)); item.SubItems.Add(status); item.SubItems.Add(row.Value == "yes" || row.Value == "no" ? Loc.T(row.Value) : row.Value);
                    item.SubItems.Add(row.Limit == "required" ? Loc.T(row.Limit) : row.Limit);
                    item.SubItems.Add(row.Method.StartsWith("cycle samples=") ? Loc.T("sampled at") + " " + row.Method.Substring(14) + " " + Loc.T("positions") : Loc.T(row.Method)); table.Items.Add(item);
                }
                overall.Text = Loc.T(Requirements.Overall(rows));
            }
            catch (OperationCanceledException) { if (!closed) overall.Text = Loc.T("Check cancelled."); }
            finally
            {
                cancellation.Dispose(); cancellation = null;
                if (!closed) { run.Enabled = true; stop.Enabled = false; foreach (Control c in inputs) c.Enabled = true; }
            }
        }
    }
}

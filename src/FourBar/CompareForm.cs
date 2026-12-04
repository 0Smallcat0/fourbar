using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>
    /// Several designs side by side: their coupler curves overlaid in the drawing plane, their transmission angle and input torque over the crank
    /// angle, and a table of the metrics. The numbers are computed in the background.
    /// </summary>
    public class CompareForm : AppForm
    {
        public const int MaxDesigns = 5;
        readonly List<KeyValuePair<string, Linkage>> designs;
        readonly DataGridView table;
        readonly SeriesPlot curves, transmission, torque;
        readonly Label status;
        readonly CancellationTokenSource cancellation = new CancellationTokenSource();
        bool closed;
        List<DesignMetrics> metrics;

        /// <summary>Completes when all metrics are computed and shown (for the self test).</summary>
        internal Task Ready { get; private set; }
        internal IList<DesignMetrics> Metrics { get { return metrics; } }
        internal int TableRows { get { return table.Rows.Count; } }

        public CompareForm(Linkage a, string nameA, Linkage b, string nameB)
            : this(new List<KeyValuePair<string, Linkage>> { new KeyValuePair<string, Linkage>(nameA, a), new KeyValuePair<string, Linkage>(nameB, b) }) { }

        public CompareForm(IList<KeyValuePair<string, Linkage>> selected)
        {
            designs = new List<KeyValuePair<string, Linkage>>();
            foreach (KeyValuePair<string, Linkage> d in selected) if (designs.Count < MaxDesigns) designs.Add(new KeyValuePair<string, Linkage>(d.Key, d.Value.Clone()));
            Font = Loc.Ui();
            Text = Loc.T("Compare designs");
            ClientSize = new Size(1280, 860);
            MinimumSize = new Size(1000, 700);
            StartPosition = FormStartPosition.CenterParent;
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };

            TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
            status = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0), Text = Loc.T("Computing...") };
            layout.Controls.Add(status, 0, 0);
            layout.SetColumnSpan(status, 2);
            curves = new SeriesPlot { Dock = DockStyle.Fill, Curves = true, Title = Loc.T("Coupler curves in the drawing plane (mm)") };
            Panel right = new Panel { Dock = DockStyle.Fill };
            transmission = new SeriesPlot { Dock = DockStyle.Top, Height = 250, Title = Loc.T("Effective transmission angle (deg) over the crank angle (deg)"), Warn = 40 };
            torque = new SeriesPlot { Dock = DockStyle.Fill, Title = Loc.T("Input torque (N·m) over the crank angle (deg), at the design speed") };
            right.Controls.Add(torque); right.Controls.Add(transmission);
            layout.Controls.Add(curves, 0, 1);
            layout.Controls.Add(right, 1, 1);
            table = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, BackgroundColor = SystemColors.Window, BorderStyle = BorderStyle.None,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize
            };
            table.DefaultCellStyle.WrapMode = DataGridViewTriState.True; table.DefaultCellStyle.Padding = new Padding(2);
            table.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
            table.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = Loc.T("Quantity"), SortMode = DataGridViewColumnSortMode.NotSortable, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 30 });
            foreach (KeyValuePair<string, Linkage> d in designs)
                table.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = d.Key, SortMode = DataGridViewColumnSortMode.NotSortable, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 70.0f / designs.Count });
            layout.Controls.Add(table, 0, 2);
            layout.SetColumnSpan(table, 2);
            Controls.Add(layout);
            FormClosing += (s, e) => { closed = true; cancellation.Cancel(); };
            FormClosed += (s, e) => cancellation.Dispose();
            Ready = LoadAsync();
        }

        async Task LoadAsync()
        {
            List<KeyValuePair<string, Linkage>> work = designs;
            CancellationToken token = cancellation.Token;
            try
            {
                List<DesignMetrics> result = await Task.Run(() =>
                {
                    List<DesignMetrics> list = new List<DesignMetrics>();
                    foreach (KeyValuePair<string, Linkage> d in work) list.Add(DesignMetrics.Compute(d.Key, d.Value, token));
                    return list;
                }, token);
                if (closed) return;
                metrics = result;
                Fill();
            }
            catch (OperationCanceledException) { }
        }

        void Fill()
        {
            List<PlotSeries> shape = new List<PlotSeries>(), mu = new List<PlotSeries>(), tq = new List<PlotSeries>();
            for (int i = 0; i < metrics.Count; i++)
            {
                Color c = ComparePlots.Palette[i % ComparePlots.Palette.Length];
                shape.Add(new PlotSeries { Name = metrics[i].Name, Color = c, Points = metrics[i].Curve });
                mu.Add(new PlotSeries { Name = metrics[i].Name, Color = c, Values = metrics[i].Transmission });
                tq.Add(new PlotSeries { Name = metrics[i].Name, Color = c, Values = metrics[i].Torque });
            }
            curves.Series = shape; transmission.Series = mu; torque.Series = tq;
            curves.Invalidate(); transmission.Invalidate(); torque.Invalidate();
            table.Rows.Clear();
            foreach (string[] row in Rows(metrics)) table.Rows.Add(row);
            status.Text = Loc.T("The torque is computed at the speed of each design (Inverse dynamics window); the straight stroke within the deviation of its design requirement.");
        }

        static string Value(double v, string format) { return double.IsFinite(v) ? v.ToString(format, CultureInfo.CurrentCulture) : "—"; }

        /// <summary>The rows of the metric table: the quantity (with its unit) and one value per design.</summary>
        internal static List<string[]> Rows(IList<DesignMetrics> list)
        {
            List<string[]> rows = new List<string[]>();
            Action<string, Func<DesignMetrics, string>> add = (name, value) =>
            {
                string[] row = new string[list.Count + 1]; row[0] = Loc.T(name);
                for (int i = 0; i < list.Count; i++) row[i + 1] = value(list[i]);
                rows.Add(row);
            };
            add("Type", m => m.Type);
            add("Ground / crank / coupler / rocker (mm)", m => m.Lengths);
            add("Assembles over", m => m.ValidFraction.ToString("P0", CultureInfo.CurrentCulture));
            add("Rocker swing (deg)", m => m.ValidFraction > 0 ? Value(m.RockerSwingDeg, "F1") : "—");
            add("Min transmission angle (deg)", m => m.ValidFraction > 0 ? Value(m.MinTransmissionDeg, "F1") : "—");
            add("Dead points", m => m.DeadPoints.ToString());
            add("Max |omega4 / omega2|", m => m.ValidFraction > 0 ? Value(m.MaxVelocityRatio, "F2") : "—");
            add("Longest straight stroke (mm) / deviation limit (mm)", m => double.IsFinite(m.Stroke) ? Value(m.Stroke, "F1") + " / " + Value(m.StrokeDeviation, "F2") : "—");
            add("Design speed (rpm)", m => Value(m.Rpm, "F0"));
            add("Peak input torque (N·m)", m => Value(m.PeakTorque, "F3"));
            add("Peak joint reaction (N)", m => Value(m.PeakReaction, "F1"));
            add("Peak shaking force (N)", m => Value(m.PeakShaking, "F1"));
            add("Requirements passed / failed / not checked", m => m.Passed + " / " + m.Failed + " / " + m.NotChecked);
            return rows;
        }
    }
}

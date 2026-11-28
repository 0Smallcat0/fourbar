using System;
using System.Drawing;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>Two designs side by side: synchronised animation, a table of the key numbers and overlaid charts.</summary>
    public class CompareForm : AppForm
    {
        readonly PreviewPanel left, right;
        readonly Timer timer;
        double angleA, angleB;
        int directionA = 1, directionB = 1;

        public CompareForm(Linkage a, string nameA, Linkage b, string nameB)
        {
            Font = Loc.Ui();
            Text = Loc.F("Compare: {0}  vs  {1}", nameA, nameB);
            ClientSize = new Size(1000, 720);
            MinimumSize = new Size(800, 600);
            StartPosition = FormStartPosition.CenterParent;
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };

            TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 214));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 62));

            layout.Controls.Add(Heading(Loc.F("{0}  (solid curves)", nameA)), 0, 0);
            layout.Controls.Add(Heading(Loc.F("{0}  (dashed curves)", nameB)), 1, 0);
            left = new PreviewPanel { Dock = DockStyle.Fill };
            right = new PreviewPanel { Dock = DockStyle.Fill };
            layout.Controls.Add(left, 0, 1);
            layout.Controls.Add(right, 1, 1);

            ListView table = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
            table.Columns.Add(Loc.T("Quantity"), 280);
            table.Columns.Add(nameA, 340);
            table.Columns.Add(nameB, 340);
            Summary sa = Analysis.Analyze(a, 720), sb = Analysis.Analyze(b, 720);
            Action<string, string, string> row = (q, x, y) => table.Items.Add(new ListViewItem(new[] { q, x, y }));
            row(Loc.T("Type"), Analysis.TypeText(sa), Analysis.TypeText(sb));
            row(Loc.T("Ground / crank / coupler / rocker"), Lengths(a), Lengths(b));
            row(Loc.T("Assembles over"), sa.ValidFraction.ToString("P0"), sb.ValidFraction.ToString("P0"));
            row(Loc.T("Rocker swing (deg)"), Number(sa, sa.OutMaxDeg - sa.OutMinDeg, "F1"), Number(sb, sb.OutMaxDeg - sb.OutMinDeg, "F1"));
            row(Loc.T("Min transmission angle (deg)"), Number(sa, sa.MinTrans, "F1"), Number(sb, sb.MinTrans, "F1"));
            row(Loc.T("Max |omega4 / omega2|"), Number(sa, sa.MaxVelRatio, "F2"), Number(sb, sb.MaxVelRatio, "F2"));
            row(Loc.T("Max |alpha4 / omega2^2|"), Number(sa, sa.MaxAccRatio, "F2"), Number(sb, sb.MaxAccRatio, "F2"));
            row(Loc.T("Dead points"), sa.DeadPointsDeg.Count.ToString(), sb.DeadPointsDeg.Count.ToString());
            layout.Controls.Add(table, 0, 2);
            layout.SetColumnSpan(table, 2);

            PlotPanel plots = new PlotPanel(ChartSpec.OutputAngle, ChartSpec.Transmission, ChartSpec.VelocityRatio) { Dock = DockStyle.Fill, Model = a, Other = b };
            layout.Controls.Add(plots, 0, 3);
            layout.SetColumnSpan(plots, 2);
            Controls.Add(layout);

            angleA = left.Theta2 = Motion.FirstValid(a, 0.6);
            angleB = right.Theta2 = Motion.FirstValid(b, 0.6);
            Shown += (s, e) => { left.Show(a); right.Show(b); plots.Theta2 = angleA; plots.Rebuild(); };
            timer = new Timer { Interval = 30 };
            timer.Tick += (s, e) =>
            {
                // each input turns through its own reachable range; the chart cursor follows the first design
                angleA = Motion.Next(a, angleA, 0.03, ref directionA);
                angleB = Motion.Next(b, angleB, 0.03, ref directionB);
                left.Theta2 = angleA;
                right.Theta2 = angleB;
                plots.Theta2 = angleA;
                left.Invalidate(); right.Invalidate(); plots.Invalidate();
            };
            timer.Start();
            FormClosed += (s, e) => timer.Dispose();
        }

        static Label Heading(string text)
        {
            return new Label { Text = text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Font = Loc.Ui(10, FontStyle.Bold) };
        }

        static string Lengths(Linkage m) { return string.Format("{0:F1} / {1:F1} / {2:F1} / {3:F1}", m.D, m.R2, m.R3, m.R4); }

        static string Number(Summary s, double v, string format) { return s.ValidFraction > 0 ? v.ToString(format) : "-"; }
    }
}

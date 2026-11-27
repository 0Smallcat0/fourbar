using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;

namespace FourBar
{
    /// <summary>
    /// One-page engineering report of a design: dimensions, analysis results, the mechanism drawing with its coupler
    /// curve and four charts. DrawPage works on any Graphics, so the printer, the preview and the self test share it.
    /// </summary>
    public static class ReportPrinter
    {
        /// <summary>A PrintDocument that prints the design as it is at the moment of printing.</summary>
        public static PrintDocument CreateDocument(Func<ReportData> data)
        {
            PrintDocument doc = new PrintDocument { DocumentName = Loc.T("FourBar report") };
            doc.DefaultPageSettings.Margins = new Margins(60, 60, 60, 60);      // hundredths of an inch
            doc.PrintPage += (s, e) =>
            {
                DrawPage(e.Graphics, e.MarginBounds, data());
                e.HasMorePages = false;
            };
            return doc;
        }

        /// <param name="area">Printable area in the units of the Graphics (hundredths of an inch on a printer).</param>
        public static void DrawPage(Graphics g, RectangleF area, ReportData data)
        {
            Linkage m = data.Model;
            Summary summary = Analysis.Analyze(m, 720);
            using (Font title = Loc.Ui(15, FontStyle.Bold))
            using (Font head = Loc.Ui(10, FontStyle.Bold))
            using (Font text = Loc.Mono(8.5f))
            using (Font small = Loc.Ui(7.5f))
            {
                float y = area.Top;
                g.DrawString(Loc.F("Four-bar linkage report: {0}", data.Name), title, Brushes.Black, area.Left, y);
                y += title.GetHeight(g) + 2;
                g.DrawString(Loc.F("FourBar kinematics analyzer, {0}", data.When.ToString("yyyy-MM-dd HH:mm")), small, Brushes.DimGray, area.Left, y);
                y += small.GetHeight(g) + 4;
                g.DrawLine(Pens.Black, area.Left, y, area.Right, y);
                y += 8;

                // two text columns
                float half = area.Width * 0.40f, line = text.GetHeight(g) + 1;
                g.DrawString(Loc.T("Dimensions"), head, Brushes.Black, area.Left, y);
                g.DrawString(Loc.T("Analysis"), head, Brushes.Black, area.Left + half, y);
                y += head.GetHeight(g) + 3;
                List<string> dims = new List<string>
                {
                    Loc.F("Ground  d       {0,9:F2}", m.D),
                    Loc.F("Crank   r2      {0,9:F2}", m.R2),
                    Loc.F("Coupler r3      {0,9:F2}", m.R3),
                    Loc.F("Rocker  r4      {0,9:F2}", m.R4),
                    Loc.F("Point P, p      {0,9:F2}", m.P),
                    Loc.F("Point P, angle  {0,9:F2} deg", m.Delta * 180 / Math.PI),
                    Loc.F("Assembly        {0}", m.Branch > 0 ? Loc.T("open") : Loc.T("crossed"))
                };
                List<string> results = Analysis.Describe(summary);
                for (int i = 0; i < dims.Count; i++) g.DrawString(dims[i], text, Brushes.Black, area.Left, y + i * line);
                for (int i = 0; i < results.Count; i++)
                    g.DrawString(results[i], text, Brushes.Black, new RectangleF(area.Left + half, y + i * line, area.Width - half, line + 2));
                y += Math.Max(dims.Count, results.Count) * line + 10;

                // mechanism drawing
                RectangleF drawing = new RectangleF(area.Left, y, area.Width, (area.Bottom - y) * 0.46f);
                MechanismView view = new MechanismView { Model = m, Target = data.Target, Area = drawing, LineScale = 0.6f };
                view.Rebuild();
                view.Draw(g, data.Theta2);
                g.DrawRectangle(Pens.Gray, drawing.X, drawing.Y, drawing.Width, drawing.Height);
                y = drawing.Bottom + 8;

                // charts, two by two
                ChartSpec[] charts = { ChartSpec.OutputAngle, ChartSpec.Transmission, ChartSpec.VelocityRatio, ChartSpec.AccelerationRatio };
                List<Pose> sweep = m.Sweep(360);
                float w = area.Width / 2, h = (area.Bottom - y) / 2;
                for (int i = 0; i < charts.Length; i++)
                {
                    RectangleF r = new RectangleF(area.Left + (i % 2) * w + 36, y + (i / 2) * h + 16, w - 48, h - 34);
                    ChartRenderer.Draw(g, r, charts[i], sweep, null, data.Theta2, small);
                }
            }
        }
    }

    /// <summary>Everything a report shows.</summary>
    public class ReportData
    {
        public Linkage Model;
        public string Name = Loc.T("untitled");
        public double Theta2;
        public PointF[] Target;
        public DateTime When = DateTime.Now;
    }
}

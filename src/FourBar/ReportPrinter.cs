using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.Globalization;
using System.Threading;

namespace FourBar
{
    /// <summary>
    /// The engineering report of a design, four pages: (1) the design with its units and the mechanism drawing, (2) the model assumptions and limits,
    /// the requirement table and the definitions of the path error and the straight stroke, (3) the curves over one crank revolution, (4) the table
    /// of the independent verification. DrawPage works on any Graphics, so the printer, the preview, the pictures and the self test share it.
    /// </summary>
    public static class ReportPrinter
    {
        public const int PageCount = 4;
        /// <summary>Paper size in hundredths of an inch (A4) and the margin used for pictures and the preview.</summary>
        public static readonly SizeF Paper = new SizeF(827, 1169);
        public const float Margin = 60;
        public static RectangleF PictureArea { get { return new RectangleF(Margin, Margin, Paper.Width - 2 * Margin, Paper.Height - 2 * Margin); } }

        /// <summary>A PrintDocument that prints all pages of the report.</summary>
        public static PrintDocument CreateDocument(Func<ReportData> data)
        {
            PrintDocument doc = new PrintDocument { DocumentName = Loc.T("FourBar report") };
            doc.DefaultPageSettings.Margins = new Margins((int)Margin, (int)Margin, (int)Margin, (int)Margin);      // hundredths of an inch
            int page = 0;
            doc.BeginPrint += (s, e) => page = 0;
            doc.PrintPage += (s, e) =>
            {
                DrawPage(e.Graphics, e.MarginBounds, data(), page);
                page++;
                e.HasMorePages = page < PageCount;
            };
            return doc;
        }

        /// <summary>One page as a bitmap (A4, <paramref name="dotsPerUnit"/> pixels per hundredth of an inch).</summary>
        public static Bitmap Render(ReportData data, int page, float dotsPerUnit)
        {
            Bitmap bmp = new Bitmap((int)(Paper.Width * dotsPerUnit), (int)(Paper.Height * dotsPerUnit));
            bmp.SetResolution(100, 100);       // a point size then equals the printer's hundredths of an inch
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                g.ScaleTransform(dotsPerUnit, dotsPerUnit);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                DrawPage(g, PictureArea, data, page);
            }
            return bmp;
        }

        // ------------------------------------------------------------------ helpers
        static float Heading(Graphics g, RectangleF area, float y, string text)
        {
            using (Font head = Loc.Ui(10, FontStyle.Bold))
            {
                g.DrawString(text, head, Brushes.Black, area.Left, y);
                float h = head.GetHeight(g);
                g.DrawLine(Pens.Silver, area.Left, y + h + 1, area.Right, y + h + 1);
                return y + h + 5;
            }
        }

        static float Paragraph(Graphics g, Font font, string text, float x, float y, float width, Brush brush = null)
        {
            SizeF size = g.MeasureString(text, font, (int)width);
            g.DrawString(text, font, brush ?? Brushes.Black, new RectangleF(x, y, width, size.Height + 2));
            return y + size.Height + 3;
        }

        /// <summary>A table with wrapped cells; <paramref name="fractions"/> are the widths of the columns.</summary>
        static float Table(Graphics g, RectangleF area, float y, Font font, string[] headers, float[] fractions, IList<string[]> rows, Func<string[], Brush> brush)
        {
            float gap = 5, total = 0; foreach (float f in fractions) total += f;
            float[] left = new float[fractions.Length], width = new float[fractions.Length]; float x = area.Left;
            for (int i = 0; i < fractions.Length; i++) { left[i] = x; width[i] = area.Width * fractions[i] / total; x += width[i]; }
            using (Font bold = new Font(font, FontStyle.Bold))
            {
                float header = 0;
                for (int i = 0; i < headers.Length; i++) header = Math.Max(header, g.MeasureString(headers[i], bold, (int)(width[i] - gap)).Height);
                for (int i = 0; i < headers.Length; i++) g.DrawString(headers[i], bold, Brushes.Black, new RectangleF(left[i], y, width[i] - gap, header + 2));
                y += header + 3;
                g.DrawLine(Pens.Black, area.Left, y, area.Right, y);
                y += 3;
            }
            foreach (string[] row in rows)
            {
                float h = 0;
                for (int i = 0; i < row.Length; i++) h = Math.Max(h, g.MeasureString(row[i], font, (int)(width[i] - gap)).Height);
                Brush b = brush == null ? Brushes.Black : brush(row);
                for (int i = 0; i < row.Length; i++) g.DrawString(row[i], font, b, new RectangleF(left[i], y, width[i] - gap, h + 2));
                y += h + 3;
                g.DrawLine(Pens.Gainsboro, area.Left, y - 1.5f, area.Right, y - 1.5f);
            }
            return y;
        }

        static string Fixed(double v, int decimals) { return v.ToString("F" + decimals, CultureInfo.CurrentCulture); }

        // ------------------------------------------------------------------ pages
        /// <param name="area">Printable area in the units of the Graphics (hundredths of an inch on a printer).</param>
        public static void DrawPage(Graphics g, RectangleF area, ReportData data, int page)
        {
            using (Font title = Loc.Ui(15, FontStyle.Bold))
            using (Font small = Loc.Ui(7.5f))
            {
                float y = area.Top;
                g.DrawString(Loc.F("Four-bar linkage report: {0}", data.Name), title, Brushes.Black, area.Left, y);
                y += title.GetHeight(g) + 2;
                g.DrawString(Loc.F("FourBar kinematics analyzer, {0}", data.When.ToString("yyyy-MM-dd HH:mm")), small, Brushes.DimGray, area.Left, y);
                y += small.GetHeight(g) + 4;
                g.DrawLine(Pens.Black, area.Left, y, area.Right, y);
                y += 8;
                RectangleF body = new RectangleF(area.Left, y, area.Width, area.Bottom - y - small.GetHeight(g) - 6);
                switch (page)
                {
                    case 0: DesignPage(g, body, data); break;
                    case 1: ModelPage(g, body, data); break;
                    case 2: CurvesPage(g, body, data); break;
                    default: VerificationPage(g, body, data); break;
                }
                string footer = Loc.F("Page {0} of {1}", page + 1, PageCount);
                SizeF size = g.MeasureString(footer, small);
                g.DrawString(footer, small, Brushes.DimGray, area.Right - size.Width, area.Bottom - size.Height);
            }
        }

        static void DesignPage(Graphics g, RectangleF area, ReportData data)
        {
            Linkage m = data.Model;
            Summary summary = Analysis.Analyze(m, 720);
            DynamicsParameters d = m.Dynamics;
            using (Font text = Loc.Mono(8.5f))
            using (Font small = Loc.Ui(8))
            {
                float y = area.Top;
                g.DrawString(Loc.T("Units: lengths in mm, angles in degrees, mass in kg, moment of inertia in kg·m², force in N, torque in N·m, speed in rpm. All dynamic results are SI values."), small, Brushes.DimGray, new RectangleF(area.Left, y, area.Width, 30));
                y += 28;
                float half = area.Width * 0.46f, line = text.GetHeight(g) + 1;
                float left = Heading(g, new RectangleF(area.Left, y, half - 10, 100), y, Loc.T("Dimensions"));
                float right = Heading(g, new RectangleF(area.Left + half, y, area.Width - half, 100), y, Loc.T("Analysis"));
                List<string> dims = new List<string>
                {
                    Loc.F("Ground  d       {0,9:F2} mm", m.D),
                    Loc.F("Crank   r2      {0,9:F2} mm", m.R2),
                    Loc.F("Coupler r3      {0,9:F2} mm", m.R3),
                    Loc.F("Rocker  r4      {0,9:F2} mm", m.R4),
                    Loc.F("Point P, p      {0,9:F2} mm", m.P),
                    Loc.F("Point P, angle  {0,9:F2} deg", m.Delta * 180 / Math.PI),
                    Loc.F("Assembly        {0}", m.Branch > 0 ? Loc.T("open") : Loc.T("crossed")),
                    Loc.F("Ground angle    {0,9:F2} deg", m.Phi * 180 / Math.PI),
                    "",
                    Loc.T("Masses and loads"),
                    Loc.F("Crank   m {0,6:F3} kg  c {1,6:F1} mm  J {2:0.00e+00}", d.Crank.Mass, d.Crank.Distance, d.Crank.Inertia),
                    Loc.F("Coupler m {0,6:F3} kg  c {1,6:F1} mm  J {2:0.00e+00}", d.Coupler.Mass, d.Coupler.Distance, d.Coupler.Inertia),
                    Loc.F("Rocker  m {0,6:F3} kg  c {1,6:F1} mm  J {2:0.00e+00}", d.Rocker.Mass, d.Rocker.Distance, d.Rocker.Inertia),
                    Loc.F("Payload at P    {0,9:F3} kg", d.Payload),
                    Loc.F("External force  {0:F2}, {1:F2} N", d.ForceX, d.ForceY),
                    Loc.F("Load torque     {0,9:F3} N·m", d.LoadTorque),
                    Loc.F("Loads act       {0}", d.WindowEnabled ? Loc.F("from {0:F0} to {1:F0} deg", d.WindowStartDeg, d.WindowEndDeg) : Loc.T("over the whole turn")),
                    Loc.F("Design speed    {0,9:F1} rpm", d.Rpm),
                    Loc.F("Gravity         {0}", d.Gravity ? Loc.T("on") : Loc.T("off")),
                    "",
                    Loc.T("Motor"),
                    Loc.F("Stall torque    {0,9:F3} N·m", m.Motor.StallTorque),
                    Loc.F("No-load speed   {0,9:F1} rpm", m.Motor.NoLoadRpm),
                    Loc.F("Flywheel        {0:0.000e+00} kg·m²", m.Motor.Flywheel),
                    Loc.F("Viscous friction {0:0.000e+00} N·m·s/rad", m.Motor.Friction)
                };
                List<string> results = Analysis.Describe(summary);
                for (int i = 0; i < dims.Count; i++) g.DrawString(dims[i], dims[i] == Loc.T("Masses and loads") || dims[i] == Loc.T("Motor") ? small : text, Brushes.Black, area.Left, left + i * line);
                for (int i = 0; i < results.Count; i++) g.DrawString(results[i], text, Brushes.Black, new RectangleF(area.Left + half, right + i * line, area.Width - half, line + 2));
                y = Math.Max(left + dims.Count * line, right + results.Count * line) + 8;

                RectangleF drawing = new RectangleF(area.Left, y, area.Width, area.Bottom - y);
                MechanismView view = new MechanismView { Model = m, Target = data.Target, Area = drawing, LineScale = 0.6f };
                view.Rebuild();
                view.Draw(g, data.Theta2);
                g.DrawRectangle(Pens.Gray, drawing.X, drawing.Y, drawing.Width, drawing.Height);
            }
        }

        static void ModelPage(Graphics g, RectangleF area, ReportData data)
        {
            using (Font text = Loc.Ui(8.5f))
            {
                float y = Heading(g, area, area.Top, Loc.T("Model assumptions and limits"));
                string[] assumptions =
                {
                    "All links are rigid and keep their length. Elastic deformation, vibration and stress are not analysed.",
                    "All joints are ideal planar revolute joints: no clearance, no backlash, no joint friction.",
                    "The mechanism moves in a vertical plane; gravity (9.80665 m/s²) acts along -y of the drawing plane when it is switched on.",
                    "Each link is a rigid body with its mass at a centre of mass (distance and angle from the link) and a moment of inertia about it; the payload is a point mass at P.",
                    "Joint forces and the input torque come from the Newton-Euler equations of the three moving links (9 unknowns) for the given crank motion.",
                    "Loads (force at P, torque on the rocker) act only inside the crank-angle window when one is set.",
                    "The motor has a linear torque-speed line; the only losses are viscous friction at the crank and the flywheel inertia on the crank.",
                    "The time simulation uses fixed-step 4th-order Runge-Kutta; a step that disagrees with two half steps is refused.",
                    "Requirements are checked at 360 crank positions; the path error uses 64 matched points."
                };
                for (int i = 0; i < assumptions.Length; i++) y = Paragraph(g, text, (i + 1) + ".  " + Loc.T(assumptions[i]), area.Left, y, area.Width);
                y += 6;
                y = Heading(g, area, y, Loc.T("Requirements"));
                if (data.Requirements == null) y = Paragraph(g, text, Loc.T("The requirements were not computed for this report."), area.Left, y, area.Width);
                else
                {
                    List<string[]> rows = new List<string[]>();
                    foreach (RequirementRow row in data.Requirements) if (row.Enabled) rows.Add(row.Cells());
                    y = Table(g, new RectangleF(area.Left, y, area.Width, area.Bottom - y), y, text, new[] { Loc.T("Requirement"), Loc.T("Status"), Loc.T("Value"), Loc.T("Limit"), Loc.T("Method") },
                        new[] { 22f, 12f, 14f, 22f, 30f }, rows, row => row[1] == Loc.T("FAIL") ? Brushes.Firebrick : row[1] == Loc.T("NOT CHECKED") ? Brushes.DimGray : Brushes.Black);
                    y = Paragraph(g, text, Loc.T(Requirements.Overall(data.Requirements)) + (data.SimulationUsed ? "" : "  " + Loc.T("(the speed fluctuation needs a motor simulation, which was not run for this report)")), area.Left, y + 2, area.Width);
                }
                y += 6;
                y = Heading(g, area, y, Loc.T("Definitions"));
                y = Paragraph(g, text, Loc.T("Path error: the coupler curve and the target path are each resampled at 64 points of equal arc length; the pairing that minimises the sum of squared distances over all starting points and both directions (with the phase interpolated) is used. RMS is the root mean square of the 64 distances, the maximum error is the largest of them, both in mm in the drawing plane."), area.Left, y, area.Width);
                y = Paragraph(g, text, Loc.T("Straight working stroke: the largest extent along the best-fit line of a contiguous arc of the coupler curve whose points all lie within the stated deviation (mm) of that line."), area.Left, y, area.Width);
                y = Paragraph(g, text, Loc.T("Effective transmission angle: the smaller of the angle between coupler and rocker and its supplement (deg); a dead point counts as 0 deg."), area.Left, y, area.Width);
                y = Paragraph(g, text, Loc.T("Speed fluctuation: (largest - smallest crank speed) / mean speed over the last full turn of the motor simulation."), area.Left, y, area.Width);
            }
        }

        static void CurvesPage(Graphics g, RectangleF area, ReportData data)
        {
            Linkage m = data.Model;
            using (Font small = Loc.Ui(7.5f))
            {
                float y = Heading(g, area, area.Top, Loc.T("Curves over one crank revolution (crank angle in deg)"));
                List<Pose> sweep = m.Sweep(360);
                float w = area.Width / 2, h = (area.Bottom - y) / 3;
                ChartSpec[] charts = { ChartSpec.OutputAngle, ChartSpec.Transmission, ChartSpec.VelocityRatio, ChartSpec.AccelerationRatio };
                for (int i = 0; i < 6; i++)
                {
                    RectangleF r = new RectangleF(area.Left + (i % 2) * w + 40, y + (i / 3 == 0 ? 0 : 0) + (i / 2) * h + 16, w - 52, h - 38);
                    if (i < 4) ChartRenderer.Draw(g, r, charts[i], sweep, null, data.Theta2, small);
                    else if (data.Metrics != null)
                    {
                        PlotSeries s = new PlotSeries { Name = data.Name, Color = i == 4 ? Color.Firebrick : Color.DarkCyan, Values = i == 4 ? data.Metrics.Torque : data.Metrics.Reaction };
                        ComparePlots.DrawSeries(g, r, i == 4 ? Loc.F("Input torque (N·m) at {0:F0} rpm", data.Metrics.Rpm) : Loc.F("Largest joint reaction (N) at {0:F0} rpm", data.Metrics.Rpm), new[] { s }, null, small);
                    }
                }
            }
        }

        static void VerificationPage(Graphics g, RectangleF area, ReportData data)
        {
            using (Font text = Loc.Ui(8))
            {
                float y = Heading(g, area, area.Top, Loc.T("Independent verification of this design"));
                if (data.Verification == null) { Paragraph(g, text, Loc.T("The verification was not computed for this report."), area.Left, y, area.Width); return; }
                y = Paragraph(g, text, Loc.T("Each line compares a result of the program (A) with the same quantity from a second method that shares no code with it (B), over 360 crank angles; the worst case is shown. Residual and tolerance have the unit of the quantity."), area.Left, y, area.Width);
                List<string[]> rows = new List<string[]>();
                foreach (VerificationRow row in data.Verification.Rows)
                {
                    string[] c = row.Cells();
                    rows.Add(new[] { c[0], c[2], c[3], c[4], c[5] });
                }
                y = Table(g, new RectangleF(area.Left, y + 2, area.Width, area.Bottom - y), y + 2, text, new[] { Loc.T("Check"), Loc.T("Value A (program)"), Loc.T("Value B (second method)"), Loc.T("Residual / tolerance"), Loc.T("Result") },
                    new[] { 29f, 17f, 17f, 25f, 12f }, rows, row => row[4] == Loc.T("FAIL") ? Brushes.Firebrick : row[4] == Loc.T("NOT CHECKED") ? Brushes.DimGray : Brushes.Black);
                y = Paragraph(g, text, Loc.T(data.Verification.Overall()) + (data.Verification.SpeedSubstituted ? "  " + Loc.T("(the design speed is 0 rpm, 60 rpm was used)") : ""), area.Left, y + 4, area.Width);
                foreach (VerificationRow row in data.Verification.Rows)
                    if (!row.Passed.HasValue) y = Paragraph(g, text, Loc.T(row.Name) + ": " + Loc.T(row.Reason ?? "Not run"), area.Left, y, area.Width, Brushes.DimGray);
                y += 8;
                y = Heading(g, area, y, Loc.T("How each check is made"));
                foreach (VerificationRow row in data.Verification.Rows)
                {
                    string line = Loc.T(row.Name) + ": " + Loc.F("B = {0}", Loc.T(row.Method));
                    if (!string.IsNullOrEmpty(row.Basis)) line += "; " + Loc.F("tolerance: {0}", Loc.T(row.Basis));
                    if (y + text.GetHeight(g) * 2 > area.Bottom) break;
                    y = Paragraph(g, text, line, area.Left, y, area.Width);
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
        public List<RequirementRow> Requirements;       // null: not computed
        public VerificationResult Verification;         // null: not computed
        public DesignMetrics Metrics;                   // curves of torque and reactions
        public bool SimulationUsed;

        /// <summary>Computes the requirement table, the dynamics curves and the verification (takes a few seconds: call it off the UI thread).</summary>
        public static ReportData Build(Linkage model, string name, double theta2, PointF[] target, MotorResult simulation, CancellationToken cancel, Action<string> progress = null)
        {
            Linkage m = model.Clone();
            if (progress != null) progress(Loc.T("Computing the requirement table..."));
            ReportData data = new ReportData { Model = m, Name = name, Theta2 = theta2, Target = target, SimulationUsed = simulation != null && simulation.Error == null };
            data.Requirements = FourBar.Requirements.Check(m, simulation, cancel);
            data.Metrics = DesignMetrics.Compute(name, m, cancel);
            data.Verification = FourBar.Verification.Run(m, null, cancel, progress);
            return data;
        }
    }
}


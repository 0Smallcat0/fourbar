using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace FourBar
{
    /// <summary>One quantity plotted against the input angle.</summary>
    public class ChartSpec
    {
        public string Key;                // English title, translated by Loc when drawn
        public string Title { get { return Loc.T(Key); } }
        public Func<Pose, double> Value;
        public double? Min, Max;          // fixed range; null = fit the data
        public double? Warn;              // dashed red reference line
        public Color Color;

        public static readonly ChartSpec OutputAngle = new ChartSpec
        { Key = "Output angle theta4 (deg)", Value = p => p.Theta4 * 180 / Math.PI, Color = Color.DarkOrange };

        public static readonly ChartSpec Transmission = new ChartSpec
        { Key = "Effective transmission angle (deg)", Value = p => Math.Min(p.TransmissionDeg, 180 - p.TransmissionDeg), Min = 0, Max = 90, Warn = 40, Color = Color.SeaGreen };

        public static readonly ChartSpec VelocityRatio = new ChartSpec
        { Key = "Output velocity ratio  omega4 / omega2", Value = p => p.Omega4, Color = Color.RoyalBlue };

        public static readonly ChartSpec AccelerationRatio = new ChartSpec
        { Key = "Output acceleration  alpha4 / omega2^2  (omega2 constant)", Value = p => p.Alpha4, Color = Color.MediumVioletRed };

        public static readonly ChartSpec PointSpeed = new ChartSpec
        { Key = "Speed of coupler point P per rad/s of input", Value = p => Math.Sqrt(p.VPx * p.VPx + p.VPy * p.VPy), Color = Color.DarkMagenta };

        public static readonly ChartSpec PointAcceleration = new ChartSpec
        { Key = "Acceleration of P per (rad/s)^2 of input", Value = p => Math.Sqrt(p.APx * p.APx + p.APy * p.APy), Color = Color.Sienna };
    }

    /// <summary>Draws line charts over one crank revolution. Used on screen, in the comparison window and in print.</summary>
    public static class ChartRenderer
    {
        /// <summary>Data range of one or two sweeps, ignoring the spikes right at a dead point (outer 2 % of the samples).</summary>
        public static void Range(ChartSpec spec, out double lo, out double hi, params IList<Pose>[] sweeps)
        {
            if (spec.Min.HasValue && spec.Max.HasValue) { lo = spec.Min.Value; hi = spec.Max.Value; return; }
            List<double> values = new List<double>();
            foreach (IList<Pose> sweep in sweeps)
            {
                if (sweep == null) continue;
                foreach (Pose p in sweep)
                {
                    if (!p.Valid) continue;
                    double v = spec.Value(p);
                    if (!double.IsNaN(v) && !double.IsInfinity(v)) values.Add(v);
                }
            }
            if (values.Count == 0) { lo = -1; hi = 1; return; }
            values.Sort();
            bool partial = false;
            foreach (IList<Pose> sweep in sweeps) if (sweep != null) foreach (Pose p in sweep) if (!p.Valid) { partial = true; break; }
            int cut = partial ? values.Count / 50 : 0;
            lo = values[cut]; hi = values[values.Count - 1 - cut];
            if (hi - lo < 1e-6) { lo -= 1; hi += 1; }
            double pad = (hi - lo) * 0.08;
            lo -= pad; hi += pad;
        }

        /// <param name="r">Plot rectangle; the title is written above it and the axis labels left of and below it.</param>
        /// <param name="other">Optional second sweep drawn dashed in grey, for comparison.</param>
        /// <param name="markerRad">Input angle of the vertical cursor, or NaN for none.</param>
        public static void Draw(Graphics g, RectangleF r, ChartSpec spec, IList<Pose> sweep, IList<Pose> other, double markerRad, Font font)
        {
            double lo, hi;
            Range(spec, out lo, out hi, sweep, other);
            float lineHeight = font.GetHeight(g);
            GraphicsState state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.DrawString(spec.Title, font, Brushes.Black, r.Left, r.Top - lineHeight - 2);
            g.DrawRectangle(Pens.Gray, r.X, r.Y, r.Width, r.Height);
            string format = hi - lo >= 20 ? "F0" : "F2";
            using (StringFormat right = new StringFormat { Alignment = StringAlignment.Far })
            using (Pen grid = new Pen(Color.FromArgb(230, 230, 230)))
            {
                foreach (double v in new[] { lo, (lo + hi) / 2, hi })
                {
                    float y = (float)(r.Bottom - (v - lo) / (hi - lo) * r.Height);
                    g.DrawString(v.ToString(format), font, Brushes.Gray, new RectangleF(r.Left - 60, y - lineHeight / 2, 58, lineHeight + 2), right);
                    g.DrawLine(grid, r.Left, y, r.Right, y);
                }
            }
            foreach (int a in new[] { 0, 90, 180, 270, 360 })
            {
                float x = r.Left + a / 360f * r.Width;
                SizeF size = g.MeasureString(a.ToString(), font);
                g.DrawString(a.ToString(), font, Brushes.Gray, x - size.Width / 2, r.Bottom + 1);
            }
            if (spec.Warn.HasValue)
            {
                float y = (float)(r.Bottom - (spec.Warn.Value - lo) / (hi - lo) * r.Height);
                using (Pen wp = new Pen(Color.Red) { DashStyle = DashStyle.Dash }) g.DrawLine(wp, r.Left, y, r.Right, y);
            }
            g.SetClip(r, CombineMode.Intersect);
            if (other != null)
                using (Pen op = new Pen(Color.Gray, 1.5f) { DashStyle = DashStyle.Dash }) Curve(g, op, r, spec, other, lo, hi);
            if (sweep != null)
                using (Pen cp = new Pen(spec.Color, 2)) Curve(g, cp, r, spec, sweep, lo, hi);
            if (!double.IsNaN(markerRad))
            {
                float cx = r.Left + (float)(markerRad / (2 * Math.PI)) * r.Width;
                using (Pen mp = new Pen(Color.RoyalBlue, 1.5f)) g.DrawLine(mp, cx, r.Top, cx, r.Bottom);
            }
            g.Restore(state);
        }

        /// <summary>The curve is broken at dead points and where an angle wraps from +180 to -180.</summary>
        static void Curve(Graphics g, Pen pen, RectangleF r, ChartSpec spec, IList<Pose> sweep, double lo, double hi)
        {
            List<PointF> seg = new List<PointF>();
            double previous = double.NaN;
            for (int i = 0; i < sweep.Count; i++)
            {
                double v = sweep[i].Valid ? spec.Value(sweep[i]) : double.NaN;
                bool wraps = spec == ChartSpec.OutputAngle && Math.Abs(v - previous) > 180;
                if (double.IsNaN(v) || wraps) Flush(g, pen, seg);
                previous = v;
                if (double.IsNaN(v)) continue;
                float x = r.Left + (float)i / (sweep.Count - 1) * r.Width;
                double clamped = Math.Max(lo - (hi - lo), Math.Min(hi + (hi - lo), v));
                seg.Add(new PointF(x, (float)(r.Bottom - (clamped - lo) / (hi - lo) * r.Height)));
            }
            Flush(g, pen, seg);
        }

        static void Flush(Graphics g, Pen pen, List<PointF> seg)
        {
            if (seg.Count > 1) g.DrawLines(pen, seg.ToArray());
            seg.Clear();
        }
    }
}

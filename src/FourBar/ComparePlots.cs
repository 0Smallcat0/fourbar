using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>One curve of a plot: a name, a colour and values over the crank angle (NaN where the mechanism cannot be assembled).</summary>
    public sealed class PlotSeries
    {
        public string Name;
        public Color Color;
        public double[] Values;              // one value per crank angle, 0 to 360 degrees inclusive
        public PointF[] Points;              // for the curve plot: drawing-plane positions, NaN X = not assembled
    }

    /// <summary>Line plots of several designs over one crank revolution and their coupler curves in the drawing plane.</summary>
    public static class ComparePlots
    {
        public static readonly Color[] Palette =
        {
            Color.RoyalBlue, Color.DarkOrange, Color.SeaGreen, Color.MediumVioletRed, Color.SaddleBrown, Color.Teal
        };

        /// <summary>A round step (1, 2, 5 times a power of ten) that gives about <paramref name="count"/> intervals over <paramref name="range"/>.</summary>
        public static double NiceStep(double range, int count)
        {
            if (!(range > 0)) return 1;
            double raw = range / count, power = Math.Pow(10, Math.Floor(Math.Log10(raw))), f = raw / power;
            return (f < 1.5 ? 1 : f < 3.5 ? 2 : f < 7.5 ? 5 : 10) * power;
        }

        static string Label(double v, double step)
        {
            if (Math.Abs(v) < 1e-6 * step) v = 0;      // a tick at zero computed as -1e-17 would print as "-0.0"
            return step >= 1 ? v.ToString("F0") : step >= 0.1 ? v.ToString("F1") : v.ToString("F2");
        }

        /// <summary>The names of the series in the corner of the plot frame <paramref name="r"/> that covers the fewest drawn points
        /// (<paramref name="drawn"/>, pixels), on a light box so that a curve passing under it does not hide the names.</summary>
        static void Legend(Graphics g, RectangleF r, IList<PlotSeries> series, Font font, IList<PointF> drawn)
        {
            float line = font.GetHeight(g) + 3, width = 0;
            foreach (PlotSeries s in series) width = Math.Max(width, g.MeasureString(s.Name, font).Width);
            float boxW = 28 + width + 10, boxH = line * series.Count + 4;
            RectangleF best = RectangleF.Empty; int fewest = int.MaxValue;
            foreach (PointF corner in new[] { new PointF(r.Left + 4, r.Top + 4), new PointF(r.Right - 4 - boxW, r.Top + 4),
                new PointF(r.Left + 4, r.Bottom - 4 - boxH), new PointF(r.Right - 4 - boxW, r.Bottom - 4 - boxH) })
            {
                RectangleF box = new RectangleF(corner.X, corner.Y, boxW, boxH);
                int count = 0;
                foreach (PointF p in drawn) if (box.Contains(p)) count++;
                if (count < fewest) { fewest = count; best = box; }
            }
            using (SolidBrush back = new SolidBrush(Color.FromArgb(215, Color.White))) g.FillRectangle(back, best);
            float x = best.Left + 4, y = best.Top + 2;
            foreach (PlotSeries s in series)
            {
                using (Pen p = new Pen(s.Color, 2.5f)) g.DrawLine(p, x, y + line / 2, x + 22, y + line / 2);
                g.DrawString(s.Name, font, Brushes.Black, x + 28, y);
                y += line;
            }
        }

        /// <summary>Values over the crank angle, one curve per design; <paramref name="warn"/> draws a dashed red limit line.</summary>
        public static void DrawSeries(Graphics g, RectangleF r, string title, IList<PlotSeries> series, double? warn, Font font)
        {
            GraphicsState state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            double lo = double.PositiveInfinity, hi = double.NegativeInfinity;
            foreach (PlotSeries s in series) foreach (double v in s.Values) if (double.IsFinite(v)) { lo = Math.Min(lo, v); hi = Math.Max(hi, v); }
            if (warn.HasValue && double.IsFinite(lo)) { lo = Math.Min(lo, warn.Value); hi = Math.Max(hi, warn.Value); }
            if (!double.IsFinite(lo)) { lo = 0; hi = 1; }
            if (hi - lo < 1e-9) { lo -= 1; hi += 1; }
            double step = NiceStep(hi - lo, 4);
            lo = Math.Floor(lo / step) * step; hi = Math.Ceiling(hi / step) * step;
            float lineHeight = font.GetHeight(g);
            g.DrawString(title, font, Brushes.Black, r.Left, r.Top - lineHeight - 3);
            g.FillRectangle(Brushes.White, r);
            using (StringFormat far = new StringFormat { Alignment = StringAlignment.Far })
            using (Pen grid = new Pen(Color.FromArgb(225, 225, 225)))
            {
                for (double v = lo; v <= hi + step * 1e-6; v += step)
                {
                    float y = (float)(r.Bottom - (v - lo) / (hi - lo) * r.Height);
                    g.DrawLine(grid, r.Left, y, r.Right, y);
                    g.DrawString(Label(v, step), font, Brushes.Gray, new RectangleF(r.Left - 60, y - lineHeight / 2, 56, lineHeight + 2), far);
                }
                foreach (int a in new[] { 0, 90, 180, 270, 360 })
                {
                    float x = r.Left + a / 360f * r.Width;
                    g.DrawLine(grid, x, r.Top, x, r.Bottom);
                    SizeF size = g.MeasureString(a.ToString(), font);
                    g.DrawString(a.ToString(), font, Brushes.Gray, x - size.Width / 2, r.Bottom + 1);
                }
            }
            g.DrawRectangle(Pens.Gray, r.X, r.Y, r.Width, r.Height);
            g.SetClip(r, CombineMode.Intersect);
            if (warn.HasValue)
            {
                float y = (float)(r.Bottom - (warn.Value - lo) / (hi - lo) * r.Height);
                using (Pen wp = new Pen(Color.Red) { DashStyle = DashStyle.Dash }) g.DrawLine(wp, r.Left, y, r.Right, y);
            }
            List<PointF> drawn = new List<PointF>();
            foreach (PlotSeries s in series)
                using (Pen pen = new Pen(s.Color, 2))
                {
                    List<PointF> seg = new List<PointF>();
                    for (int i = 0; i < s.Values.Length; i++)
                    {
                        double v = s.Values[i];
                        if (!double.IsFinite(v)) { if (seg.Count > 1) g.DrawLines(pen, seg.ToArray()); seg.Clear(); continue; }
                        seg.Add(new PointF(r.Left + (float)i / (s.Values.Length - 1) * r.Width, (float)(r.Bottom - (v - lo) / (hi - lo) * r.Height)));
                        drawn.Add(seg[seg.Count - 1]);
                    }
                    if (seg.Count > 1) g.DrawLines(pen, seg.ToArray());
                }
            g.ResetClip();
            Legend(g, r, series, font, drawn);
            g.Restore(state);
        }

        /// <summary>Coupler curves in the drawing plane with equal scale in x and y (millimetres).</summary>
        public static void DrawCurves(Graphics g, RectangleF r, string title, IList<PlotSeries> series, Font font)
        {
            GraphicsState state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            double minX = double.PositiveInfinity, maxX = double.NegativeInfinity, minY = double.PositiveInfinity, maxY = double.NegativeInfinity;
            foreach (PlotSeries s in series) foreach (PointF p in s.Points)
                if (float.IsFinite(p.X) && float.IsFinite(p.Y)) { minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X); minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y); }
            if (!double.IsFinite(minX)) { minX = minY = 0; maxX = maxY = 1; }
            double span = Math.Max(Math.Max(maxX - minX, maxY - minY), 1e-6);
            double padX = (span - (maxX - minX)) / 2 + span * 0.06, padY = (span - (maxY - minY)) / 2 + span * 0.06;
            minX -= padX; maxX += padX; minY -= padY; maxY += padY;
            double w = maxX - minX, h = maxY - minY;
            double scale = Math.Min(r.Width / w, r.Height / h);
            float ox = r.Left + (float)((r.Width - w * scale) / 2), oy = r.Bottom - (float)((r.Height - h * scale) / 2);
            Func<double, double, PointF> map = (x, y) => new PointF(ox + (float)((x - minX) * scale), oy - (float)((y - minY) * scale));
            float lineHeight = font.GetHeight(g);
            g.DrawString(title, font, Brushes.Black, r.Left, r.Top - lineHeight - 3);
            g.FillRectangle(Brushes.White, r);
            double step = NiceStep(Math.Max(w, h), 6);
            RectangleF frame = new RectangleF(ox, oy - (float)(h * scale), (float)(w * scale), (float)(h * scale));
            using (Pen grid = new Pen(Color.FromArgb(225, 225, 225)))
            {
                for (double x = Math.Ceiling(minX / step) * step; x <= maxX; x += step)
                {
                    PointF a = map(x, minY), b = map(x, maxY); g.DrawLine(grid, a, b);
                    g.DrawString(Label(x, step), font, Brushes.Gray, a.X - 8, frame.Bottom + 1);
                }
                for (double y = Math.Ceiling(minY / step) * step; y <= maxY; y += step)
                {
                    PointF a = map(minX, y), b = map(maxX, y); g.DrawLine(grid, a, b);
                    using (StringFormat far = new StringFormat { Alignment = StringAlignment.Far })
                        g.DrawString(Label(y, step), font, Brushes.Gray, new RectangleF(frame.Left - 52, a.Y - lineHeight / 2, 48, lineHeight + 2), far);
                }
            }
            g.DrawRectangle(Pens.Gray, frame.X, frame.Y, frame.Width, frame.Height);
            g.SetClip(frame, CombineMode.Intersect);
            List<PointF> drawn = new List<PointF>();
            foreach (PlotSeries s in series)
                using (Pen pen = new Pen(s.Color, 2))
                {
                    List<PointF> seg = new List<PointF>();
                    foreach (PointF p in s.Points)
                    {
                        if (!float.IsFinite(p.X) || !float.IsFinite(p.Y)) { if (seg.Count > 1) g.DrawLines(pen, seg.ToArray()); seg.Clear(); continue; }
                        seg.Add(map(p.X, p.Y));
                        drawn.Add(seg[seg.Count - 1]);
                    }
                    if (seg.Count > 1) g.DrawLines(pen, seg.ToArray());
                }
            g.ResetClip();
            Legend(g, frame, series, font, drawn);
            g.Restore(state);
        }
    }

    /// <summary>A control that draws one of the plots of <see cref="ComparePlots"/>.</summary>
    public class SeriesPlot : Panel
    {
        public string Title;
        public bool Curves;
        public double? Warn;
        public List<PlotSeries> Series = new List<PlotSeries>();

        public SeriesPlot() { DoubleBuffered = true; ResizeRedraw = true; BackColor = Color.White; }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Font font = Loc.Ui(8))
            {
                RectangleF r = Curves
                    ? new RectangleF(58, font.GetHeight(e.Graphics) + 8, ClientSize.Width - 70, ClientSize.Height - font.GetHeight(e.Graphics) * 2 - 18)
                    : new RectangleF(64, font.GetHeight(e.Graphics) + 8, ClientSize.Width - 76, ClientSize.Height - font.GetHeight(e.Graphics) * 2 - 18);
                if (r.Width < 40 || r.Height < 30) return;
                if (Curves) ComparePlots.DrawCurves(e.Graphics, r, Title, Series, font);
                else ComparePlots.DrawSeries(e.Graphics, r, Title, Series, Warn, font);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace FourBar
{
    /// <summary>
    /// Draws one mechanism into any rectangle of any Graphics object, so the same code paints the main canvas,
    /// the library preview, the comparison window, the exported PNG and the printed report.
    /// Coordinates: the drawing plane ("world") has y pointing up; Linkage.ToWorld places the mechanism in it.
    /// </summary>
    public class MechanismView
    {
        public Linkage Model;
        public bool ShowTrace = true, ShowGrid = true, ShowLabels = true;
        public PointF[] Target;                      // optional target path (world coordinates), drawn closed and dashed
        public PointF[] Gates;                       // optional gates of the challenge (world coordinates)
        public bool[] GateHit;                       // which gates the coupler curve passes
        public double GateRadius;                    // world units
        public double Zoom = 1, PanX, PanY;          // user view on top of the automatic fit
        public RectangleF Area;                      // screen rectangle the view is drawn into
        public float LineScale = 1;                  // thinner lines for small previews and print

        readonly List<List<PointF>> trace = new List<List<PointF>>();   // coupler curve, one list per connected piece
        readonly List<List<PointF>> otherTrace = new List<List<PointF>>();   // the curve of the other assembly (open <-> crossed), same pivots and lengths
        double minX, maxX, minY, maxY;

        /// <summary>Recompute the coupler curve and the bounds that fit the whole motion (call after the model or target changed).</summary>
        /// <param name="keepBounds">True while a joint is being dragged: refitting the view would move it away from the mouse.</param>
        public void Rebuild(bool keepBounds = false)
        {
            double oldMinX = minX, oldMaxX = maxX, oldMinY = minY, oldMaxY = maxY;
            trace.Clear(); otherTrace.Clear();
            minX = minY = double.MaxValue; maxX = maxY = double.MinValue;
            ExtendLocal(0, 0); ExtendLocal(Model.D, 0);
            List<PointF> piece = null;
            bool any = false;
            for (int i = 0; i <= 360; i++)
            {
                Pose p = Model.Solve(2 * Math.PI * i / 360);
                if (!p.Valid) { piece = null; continue; }
                any = true;
                if (piece == null) { piece = new List<PointF>(); trace.Add(piece); }
                piece.Add(World(p.Px, p.Py));
                ExtendLocal(p.Px, p.Py); ExtendLocal(p.Ax, p.Ay); ExtendLocal(p.Bx, p.By);
            }
            Linkage other = Model.Clone(); other.Branch = -Model.Branch;
            piece = null;
            for (int i = 0; i <= 360; i++)
            {
                Pose p = other.Solve(2 * Math.PI * i / 360);
                if (!p.Valid) { piece = null; continue; }
                if (piece == null) { piece = new List<PointF>(); otherTrace.Add(piece); }
                piece.Add(World(p.Px, p.Py));
                ExtendLocal(p.Px, p.Py);
            }
            if (!any) { ExtendLocal(-Model.R2, -Model.R2); ExtendLocal(Model.R2, Model.R2); }
            if (Target != null) foreach (PointF t in Target) Extend(t.X, t.Y);
            if (Gates != null) foreach (PointF t in Gates) { Extend(t.X - GateRadius, t.Y - GateRadius); Extend(t.X + GateRadius, t.Y + GateRadius); }
            if (keepBounds) { minX = oldMinX; maxX = oldMaxX; minY = oldMinY; maxY = oldMaxY; }
        }

        void ExtendLocal(double x, double y)
        {
            double wx, wy;
            Model.ToWorld(x, y, out wx, out wy);
            Extend(wx, wy);
        }

        void Extend(double x, double y)
        {
            minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
            minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
        }

        PointF World(double x, double y)
        {
            double wx, wy;
            Model.ToWorld(x, y, out wx, out wy);
            return new PointF((float)wx, (float)wy);
        }

        internal List<List<PointF>> Trace { get { return trace; } }
        internal List<List<PointF>> OtherTrace { get { return otherTrace; } }

        /// <summary>Pixels per world unit.</summary>
        public double Scale()
        {
            double w = Math.Max(1e-6, maxX - minX), h = Math.Max(1e-6, maxY - minY);
            double margin = Math.Min(60, Math.Min(Area.Width, Area.Height) * 0.16);
            double fit = Math.Min((Area.Width - margin) / w, (Area.Height - margin) / h);
            return Math.Max(1e-4, fit) * Zoom;
        }

        public PointF ToScreen(double wx, double wy)
        {
            double s = Scale();
            double cx = (minX + maxX) / 2, cy = (minY + maxY) / 2;
            return new PointF((float)(Area.X + Area.Width / 2 + PanX + (wx - cx) * s),
                              (float)(Area.Y + Area.Height / 2 + PanY - (wy - cy) * s));
        }

        public PointF ToWorld(PointF sp)
        {
            double s = Scale();
            double cx = (minX + maxX) / 2, cy = (minY + maxY) / 2;
            return new PointF((float)((sp.X - Area.X - Area.Width / 2 - PanX) / s + cx),
                              (float)(-(sp.Y - Area.Y - Area.Height / 2 - PanY) / s + cy));
        }

        /// <summary>Screen position of a point given in the linkage frame.</summary>
        public PointF LocalToScreen(double x, double y)
        {
            PointF w = World(x, y);
            return ToScreen(w.X, w.Y);
        }

        bool AssemblesAnywhere()
        {
            for (int i = 0; i < 72; i++) if (Model.Solve(i * Math.PI / 36).Valid) return true;
            return false;
        }

        public void Draw(Graphics g, double theta2)
        {
            if (Model == null) return;
            GraphicsState state = g.Save();
            g.SetClip(Area, CombineMode.Intersect);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (ShowGrid) DrawGrid(g);

            PointF o2 = LocalToScreen(0, 0), o4 = LocalToScreen(Model.D, 0);
            DrawGround(g, o2); DrawGround(g, o4);
            using (Pen gp = new Pen(Color.Gray, 2 * LineScale) { DashStyle = DashStyle.Dash }) g.DrawLine(gp, o2, o4);

            if (Target != null && Target.Length > 2)
            {
                PointF[] t = new PointF[Target.Length];
                for (int i = 0; i < t.Length; i++) t[i] = ToScreen(Target[i].X, Target[i].Y);
                using (Pen tp = new Pen(Color.FromArgb(220, 40, 40, 40), 2 * LineScale) { DashStyle = DashStyle.Dash }) g.DrawPolygon(tp, t);
            }

            if (ShowTrace)
            {
                using (Pen op = new Pen(Color.FromArgb(170, 70, 130, 200), 1.4f * LineScale) { DashStyle = DashStyle.Dash })
                    foreach (List<PointF> piece in otherTrace)
                    {
                        if (piece.Count < 2) continue;
                        PointF[] pts = new PointF[piece.Count];
                        for (int i = 0; i < pts.Length; i++) pts[i] = ToScreen(piece[i].X, piece[i].Y);
                        g.DrawLines(op, pts);
                    }
                using (Pen tp = new Pen(Color.FromArgb(200, 220, 60, 160), 1.8f * LineScale))
                {
                    foreach (List<PointF> piece in trace)
                    {
                        if (piece.Count < 2) continue;
                        PointF[] pts = new PointF[piece.Count];
                        for (int i = 0; i < pts.Length; i++) pts[i] = ToScreen(piece[i].X, piece[i].Y);
                        g.DrawLines(tp, pts);
                    }
                }
            }

            if (Gates != null) DrawGates(g);
            if (ShowTrace && ShowLabels && otherTrace.Count > 0)
                using (Font lf = Loc.Ui(8))
                    g.DrawString(Loc.T(Model.Branch > 0 ? "pink: open assembly (drawn)   blue dashed: the crossed assembly" : "pink: crossed assembly (drawn)   blue dashed: the open assembly"), lf, Brushes.SteelBlue, Area.X + 8, Area.Bottom - 20);

            Pose s = Model.Solve(theta2);
            using (Font f = Loc.Ui(9))
            {
                if (!s.Valid)
                {
                    PointF a0 = LocalToScreen(Model.R2 * Math.Cos(theta2), Model.R2 * Math.Sin(theta2));
                    using (Pen cp = new Pen(Color.Blue, 5 * LineScale)) g.DrawLine(cp, o2, a0);
                    foreach (PointF j in new[] { o2, o4, a0 }) Joint(g, j, Brushes.White);   // the pivots stay visible so O4 can be dragged back
                    if (ShowLabels)
                    {
                        g.DrawString("O2", f, Brushes.Black, o2.X - 9, o2.Y + 24 * LineScale);
                        g.DrawString("O4", f, Brushes.Black, o4.X - 9, o4.Y + 24 * LineScale);
                    }
                    g.DrawString(AssemblesAnywhere() ? Loc.T("Cannot assemble at this input angle (dead point reached)")
                                                     : Loc.T("These lengths cannot be assembled at any crank angle: change a link or drag O4 closer"),
                        f, Brushes.Firebrick, Area.X + 8, Area.Y + 8);
                }
                else
                {
                    PointF a = LocalToScreen(s.Ax, s.Ay), b = LocalToScreen(s.Bx, s.By), p = LocalToScreen(s.Px, s.Py);
                    double eff = s.EffectiveTransmissionDeg;
                    Color tc = eff >= 40 ? Color.SeaGreen : (eff >= 30 ? Color.DarkOrange : Color.Red);
                    using (Brush tri = new SolidBrush(Color.FromArgb(60, tc))) g.FillPolygon(tri, new[] { a, b, p });
                    DrawLink(g, Color.RoyalBlue, o2, a);
                    DrawLink(g, tc, a, b);
                    DrawLink(g, Color.DarkOrange, o4, b);
                    using (Pen op = new Pen(Color.Gray, LineScale) { DashStyle = DashStyle.Dot }) { g.DrawLine(op, a, p); g.DrawLine(op, b, p); }
                    foreach (PointF j in new[] { o2, o4, a, b }) Joint(g, j, Brushes.White);
                    Joint(g, p, Brushes.Magenta);
                    if (ShowLabels)
                    {
                        g.DrawString("O2", f, Brushes.Black, o2.X - 9, o2.Y + 24 * LineScale);
                        g.DrawString("O4", f, Brushes.Black, o4.X - 9, o4.Y + 24 * LineScale);
                        g.DrawString("A", f, Brushes.Black, a.X + 6, a.Y - 18);
                        g.DrawString("B", f, Brushes.Black, b.X + 6, b.Y - 18);
                        g.DrawString("P", f, Brushes.Magenta, p.X + 6, p.Y + 4);
                        g.DrawString(AngleLabel(theta2, s), f, Brushes.Black, Area.X + 8, Area.Y + 8);
                        if (eff < 30) g.DrawString(Loc.T("Transmission angle too small (near dead point)"), f, Brushes.Red, Area.X + 8, Area.Y + 26);
                    }
                }
            }
            g.Restore(state);
        }

        /// <summary>The text at the top of the drawing: crank angle and transmission angle (the effective one, as in the chart).</summary>
        internal static string AngleLabel(double theta2, Pose s)
        {
            return Loc.F("theta2 = {0:F1} deg   mu = {1:F1} deg", theta2 * 180 / Math.PI, s.EffectiveTransmissionDeg);
        }

        void DrawGates(Graphics g)
        {
            float r = (float)(GateRadius * Scale());
            using (Font f = Loc.Ui(9, FontStyle.Bold))
            using (StringFormat centre = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                for (int i = 0; i < Gates.Length; i++)
                {
                    bool hit = GateHit != null && i < GateHit.Length && GateHit[i];
                    PointF c = ToScreen(Gates[i].X, Gates[i].Y);
                    Color colour = hit ? Color.SeaGreen : Color.Firebrick;
                    using (Brush fill = new SolidBrush(Color.FromArgb(70, colour))) g.FillEllipse(fill, c.X - r, c.Y - r, 2 * r, 2 * r);
                    using (Pen edge = new Pen(colour, 2 * LineScale)) g.DrawEllipse(edge, c.X - r, c.Y - r, 2 * r, 2 * r);
                    using (Brush label = new SolidBrush(colour)) g.DrawString((i + 1).ToString(), f, label, c, centre);
                }
            }
        }

        void DrawLink(Graphics g, Color c, PointF from, PointF to)
        {
            using (Pen pen = new Pen(c, 6 * LineScale) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(pen, from, to);
        }

        void Joint(Graphics g, PointF c, Brush fill)
        {
            float r = 6 * LineScale;
            g.FillEllipse(fill, c.X - r, c.Y - r, 2 * r, 2 * r);
            g.DrawEllipse(Pens.Black, c.X - r, c.Y - r, 2 * r, 2 * r);
        }

        void DrawGround(Graphics g, PointF c)
        {
            float k = LineScale;
            g.FillPolygon(Brushes.DimGray, new[] { c, new PointF(c.X - 14 * k, c.Y + 22 * k), new PointF(c.X + 14 * k, c.Y + 22 * k) });
            g.DrawLine(Pens.DimGray, c.X - 20 * k, c.Y + 22 * k, c.X + 20 * k, c.Y + 22 * k);
        }

        void DrawGrid(Graphics g)
        {
            double s = Scale();
            double step = 10;
            while (step * s < 24) step *= 2;
            while (step * s > 120) step /= 2;
            PointF tl = ToWorld(new PointF(Area.Left, Area.Top)), br = ToWorld(new PointF(Area.Right, Area.Bottom));
            using (Pen gp = new Pen(Color.FromArgb(235, 235, 235)))
            {
                for (double x = Math.Floor(tl.X / step) * step; x <= br.X; x += step)
                { PointF a = ToScreen(x, 0); g.DrawLine(gp, a.X, Area.Top, a.X, Area.Bottom); }
                for (double y = Math.Floor(br.Y / step) * step; y <= tl.Y; y += step)
                { PointF a = ToScreen(0, y); g.DrawLine(gp, Area.Left, a.Y, Area.Right, a.Y); }
            }
        }
    }
}

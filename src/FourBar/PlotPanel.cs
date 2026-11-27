using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>A stack of charts over the input angle. Click or drag on a chart to move the crank there.</summary>
    public class PlotPanel : Panel
    {
        public Linkage Model, Other;                       // Other: second design drawn dashed (comparison)
        public double Theta2 = double.NaN;
        public event Action<double> AnglePicked;
        readonly ChartSpec[] charts;
        List<Pose> sweep, otherSweep;

        public PlotPanel(params ChartSpec[] charts)
        {
            this.charts = charts;
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.White;
        }

        public void Rebuild()
        {
            sweep = Model == null ? null : Model.Sweep(360);
            otherSweep = Other == null ? null : Other.Sweep(360);
            Invalidate();
        }

        const int LeftMargin = 62, RightMargin = 16;

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Model == null || sweep == null) return;
            using (Font font = new Font("Segoe UI", 8))
            {
                float row = (float)ClientSize.Height / charts.Length;
                for (int i = 0; i < charts.Length; i++)
                {
                    RectangleF r = new RectangleF(LeftMargin, i * row + 18, ClientSize.Width - LeftMargin - RightMargin, row - 34);
                    if (r.Width < 20 || r.Height < 16) return;
                    ChartRenderer.Draw(e.Graphics, r, charts[i], sweep, otherSweep, Theta2, font);
                }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Pick(e); }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Pick(e); }

        void Pick(MouseEventArgs e)
        {
            float width = ClientSize.Width - LeftMargin - RightMargin;
            if (e.Button != MouseButtons.Left || width <= 0 || AnglePicked == null) return;
            double fraction = Math.Max(0, Math.Min(1, (e.X - LeftMargin) / (double)width));
            AnglePicked(fraction * 2 * Math.PI * 0.99999);
        }
    }
}

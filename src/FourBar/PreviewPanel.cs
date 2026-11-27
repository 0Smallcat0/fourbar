using System.Drawing;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>Read-only picture of one mechanism, used by the library and the comparison window.</summary>
    public class PreviewPanel : Panel
    {
        public readonly MechanismView View = new MechanismView { ShowGrid = false, ShowLabels = false, LineScale = 0.7f };
        public double Theta2;

        public PreviewPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.White;
        }

        public void Show(Linkage m)
        {
            View.Model = m;
            if (m != null) { View.Area = ClientRectangle; View.Rebuild(); }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (View.Model == null) return;
            View.Area = ClientRectangle;
            View.Draw(e.Graphics, Theta2);
        }
    }
}

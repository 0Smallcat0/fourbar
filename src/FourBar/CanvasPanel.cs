using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>
    /// Interactive, double-buffered drawing surface for the mechanism.
    /// Left-drag turns the crank, or moves joint B, the coupler point P or the pivot O4 when the drag starts on it.
    /// Mouse wheel zooms, right-drag pans. Arrow keys step the crank, Space plays or pauses.
    /// </summary>
    public class CanvasPanel : Panel
    {
        enum Drag { None, Pan, Crank, JointB, PointP, PivotO4 }

        public readonly MechanismView View = new MechanismView();
        public double Theta2;                           // current input angle (rad)
        public event Action<double> AngleDragged;       // raised while the user turns the crank
        public event Action ModelDragged;               // raised after a joint was dragged and the model changed
        public event Action DragStarted;                // raised when a joint is grabbed, before the model changes (for undo)
        public event Action<int> StepKey;               // arrow keys: step in degrees
        public event Action PlayKey;                    // space bar

        Point lastMouse;
        Drag drag = Drag.None;

        /// <summary>True while the user holds a joint; the animation waits so the joint stays under the mouse.</summary>
        public bool DraggingJoint { get { return drag == Drag.JointB || drag == Drag.PointP || drag == Drag.PivotO4; } }

        public CanvasPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.White;
            TabStop = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
        }

        // set from code only; the attributes stop the WinForms designer from trying to serialise it (analyzer WFO1000)
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Linkage Model
        {
            get { return View.Model; }
            set { View.Model = value; }
        }

        /// <summary>Call after the model or the target path changed.</summary>
        public void Rebuild()
        {
            View.Area = ClientRectangle;
            View.Rebuild();
            Invalidate();
        }

        public void ResetView() { View.Zoom = 1; View.PanX = View.PanY = 0; Rebuild(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Model == null) return;
            View.Area = ClientRectangle;
            View.Draw(e.Graphics, Theta2);
        }

        static double Distance(PointF a, Point b)
        {
            return Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        }

        /// <summary>Which joint is under the mouse (within 10 pixels)? Anything else turns the crank.</summary>
        Drag HitTest(Point sp)
        {
            Pose s = Model.Solve(Theta2);
            if (Distance(View.LocalToScreen(Model.D, 0), sp) <= 10) return Drag.PivotO4;
            if (s.Valid && Distance(View.LocalToScreen(s.Px, s.Py), sp) <= 10) return Drag.PointP;
            if (s.Valid && Distance(View.LocalToScreen(s.Bx, s.By), sp) <= 10) return Drag.JointB;
            return Drag.Crank;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            lastMouse = e.Location;
            if (!Headless.Enabled) Focus();
            if (Model == null) return;
            if (e.Button == MouseButtons.Right || e.Button == MouseButtons.Middle) { drag = Drag.Pan; Cursor = Cursors.SizeAll; }
            else if (e.Button == MouseButtons.Left)
            {
                drag = HitTest(e.Location);
                if (drag == Drag.Crank) TurnCrank(e.Location);
                else { Cursor = Cursors.Hand; if (DragStarted != null) DragStarted(); }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (Model == null) return;
            switch (drag)
            {
                case Drag.Pan:
                    View.PanX += e.X - lastMouse.X; View.PanY += e.Y - lastMouse.Y;
                    lastMouse = e.Location; Invalidate();
                    break;
                case Drag.Crank: TurnCrank(e.Location); break;
                case Drag.None: Cursor = HitTest(e.Location) == Drag.Crank ? Cursors.Default : Cursors.Hand; break;
                default: DragJoint(e.Location); break;
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            bool edited = drag == Drag.JointB || drag == Drag.PointP || drag == Drag.PivotO4;
            drag = Drag.None; Cursor = Cursors.Default;
            if (edited) Rebuild();                       // refit the view once the drag is over
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (Model == null) return;
            PointF before = View.ToWorld(e.Location);
            View.Zoom = Math.Max(0.2, Math.Min(View.Zoom * Math.Pow(1.15, e.Delta / 120.0), 20));   // one notch = 120; smooth wheels send smaller steps
            PointF after = View.ToScreen(before.X, before.Y);
            View.PanX += e.X - after.X; View.PanY += e.Y - after.Y;
            Invalidate();
        }

        // Arrow keys normally move the focus between controls; tell WinForms this control wants them.
        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int step = e.Shift ? 10 : 1;
            if ((e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) && StepKey != null) { StepKey(-step); e.Handled = true; }
            else if ((e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) && StepKey != null) { StepKey(step); e.Handled = true; }
            else if (e.KeyCode == Keys.Space && PlayKey != null) { PlayKey(); e.Handled = true; }
            else if (e.KeyCode == Keys.Home) { ResetView(); e.Handled = true; }
        }

        void TurnCrank(Point sp)
        {
            PointF w = View.ToWorld(sp);
            double x, y;
            Model.ToLocal(w.X, w.Y, out x, out y);
            double ang = Math.Atan2(y, x);
            if (ang < 0) ang += 2 * Math.PI;
            if (AngleDragged != null) AngleDragged(ang);
        }

        /// <summary>Change link lengths so that the dragged joint follows the mouse. The view is not refitted during the drag.</summary>
        void DragJoint(Point sp)
        {
            PointF w = View.ToWorld(sp);
            double x, y;
            Model.ToLocal(w.X, w.Y, out x, out y);
            Pose s = Model.Solve(Theta2);
            if (drag == Drag.PivotO4)
            {
                double d = Math.Sqrt(x * x + y * y);
                if (d < Linkage.MinLength || d > Linkage.MaxLength) return;
                double turn = Math.Atan2(y, x);          // the ground line may rotate; keep the crank pointing the same way
                Model.D = d; Model.Phi += turn;
                Theta2 -= turn;
                if (AngleDragged != null) AngleDragged(Theta2);
            }
            else if (!s.Valid) return;
            else if (drag == Drag.PointP)
            {
                double px = x - s.Ax, py = y - s.Ay;
                Model.P = Math.Min(Linkage.MaxLength, Math.Sqrt(px * px + py * py));
                Model.Delta = Math.IEEERemainder(Math.Atan2(py, px) - s.Theta3, 2 * Math.PI);
            }
            else
            {
                double r3 = Math.Sqrt((x - s.Ax) * (x - s.Ax) + (y - s.Ay) * (y - s.Ay));
                double r4 = Math.Sqrt((x - Model.D) * (x - Model.D) + y * y);
                if (r3 < Linkage.MinLength || r4 < Linkage.MinLength || r3 > Linkage.MaxLength || r4 > Linkage.MaxLength) return;
                // the assembly branch is the side of line A->O4 the mouse is on
                double side = (x - Model.D) * -(s.Ay) + y * (s.Ax - Model.D);
                Model.R3 = r3; Model.R4 = r4;
                if (Math.Abs(side) > 1e-6) Model.Branch = side > 0 ? 1 : -1;
            }
            View.Rebuild(true);
            if (ModelDragged != null) ModelDragged();
            Invalidate();
        }
    }
}

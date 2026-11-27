using System;
using System.Drawing;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>
    /// Part of the self test: sends mouse and keyboard events to the real controls and checks what they did,
    /// the same way a person dragging a joint, zooming or drawing a path would.
    /// </summary>
    static class InteractionTest
    {
        public static void Run(StringBuilder log, Action<string, bool> check)
        {
            Canvas(log, check);
            Sketch(check);
            Charts(check);
        }

        internal static void Send(Control control, string handler, object args)
        {
            MethodInfo method = control.GetType().GetMethod(handler, BindingFlags.Instance | BindingFlags.NonPublic);
            method.Invoke(control, new[] { args });
        }

        internal static void Mouse(Control c, string handler, MouseButtons button, PointF at, int wheel = 0)
        {
            Send(c, handler, new MouseEventArgs(button, 1, (int)Math.Round(at.X), (int)Math.Round(at.Y), wheel));
        }

        static void Drag(Control c, MouseButtons button, PointF from, PointF to)
        {
            Mouse(c, "OnMouseDown", button, from);
            Mouse(c, "OnMouseMove", button, to);
            Mouse(c, "OnMouseUp", button, to);
        }

        static double Gap(PointF a, PointF b) { return Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)); }

        static void Canvas(StringBuilder log, Action<string, bool> check)
        {
            Linkage m = new Linkage();
            using (CanvasPanel canvas = new CanvasPanel { Size = new Size(800, 500), Model = m, Theta2 = 1.0 })
            {
                double angle = 1.0;
                canvas.AngleDragged += a => { angle = a; canvas.Theta2 = a; };
                canvas.ResetView();

                // turn the crank: press straight above the pivot O2
                PointF above = canvas.View.LocalToScreen(0, 90);
                Drag(canvas, MouseButtons.Left, above, above);
                check("dragging empty space turns the crank to the mouse (90 deg)", Math.Abs(angle - Math.PI / 2) < 0.02);

                // joint B follows the mouse and the two links take the new lengths
                canvas.Theta2 = 1.0;
                Pose s = m.Solve(1.0);
                PointF b = canvas.View.LocalToScreen(s.Bx, s.By), to = new PointF(b.X + 25, b.Y + 15);
                Mouse(canvas, "OnMouseDown", MouseButtons.Left, b);
                bool held = canvas.DraggingJoint;
                Mouse(canvas, "OnMouseMove", MouseButtons.Left, to);
                Pose moved = m.Solve(1.0);
                double gapB = moved.Valid ? Gap(canvas.View.LocalToScreen(moved.Bx, moved.By), to) : 1e9;
                Mouse(canvas, "OnMouseUp", MouseButtons.Left, to);
                log.AppendLine("joint B ends " + gapB.ToString("F2") + " px from the mouse");
                check("dragging joint B moves it to the mouse", held && !canvas.DraggingJoint && gapB < 1.5);

                // coupler point P
                canvas.ResetView();
                s = m.Solve(1.0);
                PointF p = canvas.View.LocalToScreen(s.Px, s.Py);
                to = new PointF(p.X - 30, p.Y - 20);
                Mouse(canvas, "OnMouseDown", MouseButtons.Left, p);
                Mouse(canvas, "OnMouseMove", MouseButtons.Left, to);
                moved = m.Solve(1.0);
                double gapP = Gap(canvas.View.LocalToScreen(moved.Px, moved.Py), to);
                Mouse(canvas, "OnMouseUp", MouseButtons.Left, to);
                check("dragging point P moves it to the mouse", gapP < 1.5);

                // pivot O4 changes the ground link
                canvas.ResetView();
                double before = m.D;
                PointF o4 = canvas.View.LocalToScreen(m.D, 0);
                to = new PointF(o4.X + 20, o4.Y);
                Mouse(canvas, "OnMouseDown", MouseButtons.Left, o4);
                Mouse(canvas, "OnMouseMove", MouseButtons.Left, to);
                double gapO = Gap(canvas.View.LocalToScreen(m.D, 0), to);
                Mouse(canvas, "OnMouseUp", MouseButtons.Left, to);
                check("dragging pivot O4 lengthens the ground link", m.D > before && gapO < 1.5);

                // wheel zoom keeps the point under the mouse
                canvas.ResetView();
                PointF cursor = new PointF(200, 150);
                PointF world = canvas.View.ToWorld(cursor);
                Mouse(canvas, "OnMouseWheel", MouseButtons.None, cursor, 120);
                check("the wheel zooms about the mouse position", canvas.View.Zoom > 1.1 && Gap(canvas.View.ToScreen(world.X, world.Y), cursor) < 0.1);

                double panX = canvas.View.PanX, panY = canvas.View.PanY;
                Drag(canvas, MouseButtons.Right, new PointF(300, 200), new PointF(340, 190));
                check("right-drag pans the view", Math.Abs(canvas.View.PanX - panX - 40) < 0.1 && Math.Abs(canvas.View.PanY - panY + 10) < 0.1);

                int steps = 0, plays = 0;
                canvas.StepKey += d => steps += d;
                canvas.PlayKey += () => plays++;
                Send(canvas, "OnKeyDown", new KeyEventArgs(Keys.Right));
                Send(canvas, "OnKeyDown", new KeyEventArgs(Keys.Left | Keys.Shift));
                Send(canvas, "OnKeyDown", new KeyEventArgs(Keys.Space));
                Send(canvas, "OnKeyDown", new KeyEventArgs(Keys.Home));
                check("arrow keys step 1 and 10 deg, Space plays, Home resets the view",
                    steps == -9 && plays == 1 && canvas.View.Zoom == 1 && canvas.View.PanX == 0);
            }
        }

        static void Sketch(Action<string, bool> check)
        {
            using (SketchPanel board = new SketchPanel { Size = new Size(600, 600) })
            {
                int drawn = 0;
                board.PathDrawn += () => drawn++;
                Mouse(board, "OnMouseDown", MouseButtons.Left, new PointF(400, 300));
                for (int i = 1; i <= 60; i++)
                {
                    double a = 2 * Math.PI * i / 60;
                    Mouse(board, "OnMouseMove", MouseButtons.Left, new PointF(300 + 100 * (float)Math.Cos(a), 300 + 100 * (float)Math.Sin(a)));
                }
                Mouse(board, "OnMouseUp", MouseButtons.Left, new PointF(400, 300));
                check("a loop drawn with the mouse becomes a target path", drawn == 1 && board.Target != null && board.Target.Length == PathSynthesis.Samples);

                Drag(board, MouseButtons.Left, new PointF(100, 100), new PointF(101, 100));
                check("a single click does not make a path", drawn == 1 && board.Target == null);
            }
        }

        static void Charts(Action<string, bool> check)
        {
            using (PlotPanel plot = new PlotPanel(ChartSpec.OutputAngle) { Size = new Size(478, 200) })
            {
                double picked = -1;
                plot.AnglePicked += a => picked = a;
                Mouse(plot, "OnMouseDown", MouseButtons.Left, new PointF(262, 80));     // middle of the 400 px plot
                check("a click in the middle of a chart picks 180 deg", Math.Abs(picked - Math.PI) < 0.01);
            }
        }
    }
}

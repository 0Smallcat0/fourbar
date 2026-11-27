using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>Self-test of undo and redo on a real main window: drags with the mouse events, number boxes, a slider, loading a design.</summary>
    static class UndoTest
    {
        public static void Run(StringBuilder log, Action<string, bool> check)
        {
            Func<long> savedClock = MainForm.Clock;
            long now = 0;
            MainForm.Clock = () => now;
            try
            {
                using (MainForm f = new MainForm())
                {
                    f.Show();
                    Application.DoEvents();
                    check("a new window has nothing to undo or redo", !f.CanUndo && !f.CanRedo && !f.Undo() && !f.Redo());
                    check("the Edit menu starts with both commands disabled", !f.UndoItem.Enabled && !f.RedoItem.Enabled);
                    check("Undo is Ctrl+Z and Redo is Ctrl+Y", f.UndoItem.ShortcutKeys == (Keys.Control | Keys.Z) && f.RedoItem.ShortcutKeys == (Keys.Control | Keys.Y));

                    // a run of edits in one number box (less than a second apart) is one step
                    f.CrankBox.Value = 55; now += 100; f.CrankBox.Value = 56; now += 100; f.CrankBox.Value = 57;
                    check("the number box changed the crank", f.Design.R2 == 57);
                    check("the Edit menu follows: Undo enabled, Redo disabled", f.UndoItem.Enabled && !f.RedoItem.Enabled);
                    f.Undo();
                    check("one Undo undoes the whole run of edits (crank 57 -> 40)", f.Design.R2 == 40 && !f.CanUndo && f.CanRedo);
                    f.Redo();
                    check("Redo brings the last value back (crank 57)", f.Design.R2 == 57 && f.CanUndo && !f.CanRedo);

                    // a pause of more than a second starts a new step
                    now += 5000; f.CrankBox.Value = 60;
                    f.Undo();
                    check("an edit after a pause is a step of its own (60 -> 57)", f.Design.R2 == 57);
                    f.Redo(); f.Undo();
                    f.Undo();
                    check("Undo again goes back to the start (crank 40)", f.Design.R2 == 40);

                    // a new edit after an undo empties the redo list
                    now += 5000; f.GroundBox.Value = 120;
                    check("a new edit after Undo drops what Redo would have brought back", !f.CanRedo && f.Design.D == 120);
                    f.Undo();

                    // the slider
                    now += 5000;
                    f.CrankSlider.Value = 30;
                    InteractionTest.Send(f.CrankSlider, "OnScroll", EventArgs.Empty);
                    check("a slider change is an edit (crank 30)", f.Design.R2 == 30 && f.CanUndo);
                    f.Undo();
                    check("Undo puts the slider edit back (crank 40, box and slider show 40)", f.Design.R2 == 40 && f.CrankBox.Value == 40 && f.CrankSlider.Value == 40);

                    // joint drags with the mouse events
                    CanvasPanel canvas = f.Canvas;
                    canvas.ResetView();
                    Pose s = f.Design.Solve(canvas.Theta2);
                    PointF b = canvas.View.LocalToScreen(s.Bx, s.By), to = new PointF(b.X + 40, b.Y + 25);
                    string before = DesignStore.Serialize(f.Design);
                    InteractionTest.Mouse(canvas, "OnMouseDown", MouseButtons.Left, b);
                    check("grabbing a joint without moving it is not a step", !f.CanUndo);
                    InteractionTest.Mouse(canvas, "OnMouseMove", MouseButtons.Left, new PointF(b.X + 20, b.Y + 10));
                    InteractionTest.Mouse(canvas, "OnMouseMove", MouseButtons.Left, to);
                    InteractionTest.Mouse(canvas, "OnMouseUp", MouseButtons.Left, to);
                    string dragged = DesignStore.Serialize(f.Design);
                    check("dragging joint B changed the design", dragged != before);
                    f.Undo();
                    check("one Undo undoes the whole drag, to the exact old lengths", DesignStore.Serialize(f.Design) == before && !f.CanUndo);
                    f.Redo();
                    check("Redo repeats the drag exactly", DesignStore.Serialize(f.Design) == dragged);
                    f.Undo();

                    // the crank is not part of the design: turning it is no step
                    canvas.ResetView();
                    PointF above = canvas.View.LocalToScreen(0, 90);
                    InteractionTest.Mouse(canvas, "OnMouseDown", MouseButtons.Left, above);
                    InteractionTest.Mouse(canvas, "OnMouseUp", MouseButtons.Left, above);
                    check("turning the crank is not an undo step", !f.CanUndo);

                    // loading a design
                    f.LoadModel(DesignStore.ExampleKeys()["Hoeken straight line"].Clone(), Loc.T("Hoeken straight line"), null, "Hoeken straight line");
                    check("loading a design is one step", f.CanUndo && f.DesignName == "Hoeken straight line");
                    f.Undo();
                    check("Undo brings back the design and its name", DesignStore.Serialize(f.Design) == before && f.DesignName == Loc.T("Crank-rocker (default)"));
                    f.Redo();
                    check("Redo loads the design again", f.DesignName == "Hoeken straight line" && f.Design.R2 == DesignStore.ExampleKeys()["Hoeken straight line"].R2);

                    // using a path synthesis result brings its target path; Undo takes it away again
                    PointF[] path = PathSynthesis.Prepare(PathSynthesis.Shape(PathSynthesis.ShapeNames[0]));
                    f.LoadModel(new Linkage { D = 120, R2 = 30, R3 = 100, R4 = 80 }, Loc.T("Path synthesis result"), path, "Path synthesis result");
                    check("the loaded result has its target path", f.TargetPath == path);
                    f.Undo();
                    check("Undo of a loaded result removes the target path again", f.TargetPath == null && f.DesignName == "Hoeken straight line");

                    // the menu entries do the same as the keys
                    check("the Edit menu entries are enabled when there is something to do", f.UndoItem.Enabled && f.RedoItem.Enabled);
                    f.UndoItem.PerformClick();
                    bool undone = f.DesignName == Loc.T("Crank-rocker (default)");
                    f.RedoItem.PerformClick();
                    check("the menu entries undo and redo", undone && f.DesignName == "Hoeken straight line");

                    // the language switch keeps the history and translates the names that were made up by the program
                    f.SetLanguage(true);
                    f.Undo();
                    check("the history survives a language switch and the name follows the language", f.DesignName == "曲柄搖桿機構（預設）" && f.Design.R2 == 40);
                    f.SetLanguage(false);
                    f.Close();
                }

                // the history keeps the newest 200 steps
                History h = new History();
                for (int i = 0; i < 250; i++) h.Record(new DesignState { Model = new Linkage { R2 = 10 + i % 50 } });
                check("the history holds at most " + History.Limit + " steps", h.UndoCount == History.Limit);
            }
            finally { MainForm.Clock = savedClock; }
        }
    }
}

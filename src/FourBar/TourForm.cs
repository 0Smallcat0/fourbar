using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>
    /// The demo tour (Help > Demo tour): a small window at the side of the screen that walks through the features step by
    /// step. Every step first puts the main window into a fixed state (design, angle, view) and opens the windows it talks
    /// about with fixed data, so the tour looks the same every time it is run.
    /// </summary>
    public class TourForm : Form
    {
        class Step
        {
            public string Title, Text;
            public Func<TourForm, Task> Enter;
        }

        readonly MainForm main;
        readonly Label counter, title, text;
        readonly Button back, next, close;
        readonly List<Form> opened = new List<Form>();
        readonly List<Step> steps;
        Rectangle work;
        int index = -1;
        bool busy;

        /// <summary>The mechanism the path search of the tour found (used by the next step).</summary>
        Linkage found;
        PointF[] foundTarget;

        public int StepCount { get { return steps.Count; } }

        /// <summary>The step that is shown (0 = first).</summary>
        internal int Index { get { return index; } }

        /// <summary>Press a command key in the tour window (what the keyboard does; used by the self test).</summary>
        internal bool PressKey(Keys key) { Message none = new Message(); return ProcessCmdKey(ref none, key); }

        /// <summary>The mechanism found by the path-search step, or null before that step ran.</summary>
        internal Linkage Found { get { return found; } }

        public TourForm(MainForm owner)
        {
            main = owner;
            Font = Loc.Ui();
            Text = Loc.T("Demo tour");
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(400, 330);

            counter = new Label { Left = 14, Top = 10, Width = 370, Height = 20, ForeColor = Color.DimGray };
            title = new Label { Left = 14, Top = 32, Width = 370, Height = 30, Font = Loc.Ui(13, FontStyle.Bold) };
            text = new Label { Left = 14, Top = 70, Width = 372, Height = 200 };
            back = new Button { Text = Loc.T("< Back"), Left = 14, Top = 284, Width = 100, Height = 32 };
            next = new Button { Text = Loc.T("Next >"), Left = 122, Top = 284, Width = 150, Height = 32 };
            close = new Button { Text = Loc.T("End tour"), Left = 284, Top = 284, Width = 100, Height = 32 };
            back.Click += (s, e) => Go(index - 1);
            next.Click += (s, e) => { if (index >= steps.Count - 1) Close(); else Go(index + 1); };
            close.Click += (s, e) => Close();
            Controls.AddRange(new Control[] { counter, title, text, back, next, close });
            AcceptButton = next;
            CancelButton = close;

            steps = BuildSteps();
            FormClosed += (s, e) => CloseChildren();
        }

        /// <summary>The arrow keys step through the tour (as command keys: on a button they would only move the focus to the next button).</summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Left) { if (back.Enabled) Go(index - 1); return true; }
            if (keyData == Keys.Right) { if (next.Enabled) next.PerformClick(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>Put the tour at the right edge of the screen, the main window at the left, and show the first step.</summary>
        public void Begin()
        {
            work = Screen.FromControl(main).WorkingArea;
            int tourWidth = Math.Min(Width, Math.Max(300, work.Width - 1070));
            main.WindowState = FormWindowState.Normal;
            main.Bounds = new Rectangle(work.Left, work.Top, Math.Max(main.MinimumSize.Width, Math.Min(work.Width - tourWidth, main.Width)), Math.Min(work.Height, main.Height));
            Bounds = new Rectangle(work.Right - Width, work.Top + 20, Width, Height);
            Show(main);
            Go(0);
        }

        // ------------------------------------------------------------------ moving between steps
        /// <summary>Show a step: its text first, then the work the step does (a search can take a few seconds).</summary>
        public Task Go(int i)
        {
            return GoAsync(Math.Max(0, Math.Min(steps.Count - 1, i)));
        }

        async Task GoAsync(int i)
        {
            if (busy) return;
            busy = true;
            index = i;
            Step s = steps[i];
            counter.Text = Loc.F("Step {0} of {1}", i + 1, steps.Count);
            title.Text = Loc.T(s.Title);
            text.Text = Loc.T(s.Text);
            next.Text = i == steps.Count - 1 ? Loc.T("Finish") : Loc.T("Next >");
            back.Enabled = false; next.Enabled = false;
            CloseChildren();
            try { await s.Enter(this); }
            finally
            {
                busy = false;
                if (!IsDisposed) { back.Enabled = i > 0; next.Enabled = true; next.Focus(); }
            }
        }

        void CloseChildren()
        {
            foreach (Form f in opened.ToArray()) if (!f.IsDisposed) f.Close();
            opened.Clear();
        }

        /// <summary>Show a window of the program next to the tour: top left of the screen, not blocking the main window.</summary>
        T Open<T>(T form) where T : Form
        {
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(work.Left + 8, work.Top + 8);
            opened.Add(form);
            form.Show(main);
            Activate();
            return form;
        }

        // ------------------------------------------------------------------ the steps
        static List<Step> BuildSteps()
        {
            return new List<Step>
            {
                new Step
                {
                    Title = "The main window",
                    Text = "A four-bar linkage: the blue crank r2 drives the green coupler r3, which moves the orange rocker r4. The pink curve is the path of the coupler point P. The charts below show the output angle and the transmission angle; the text on the left classifies the mechanism. This step shows the default design, paused at 40 degrees.",
                    Enter = t => { t.main.TourSetup(new Linkage(), "Crank-rocker (default)", "Crank-rocker (default)", 40, null); return Task.FromResult(0); }
                },
                new Step
                {
                    Title = "Classic mechanisms",
                    Text = "The Examples menu holds classic linkages. This is the Hoeken straight-line mechanism: the coupler point P at the end of the long coupler draws a curve whose lower side is almost a straight line. The analysis text on the left lists its numbers.",
                    Enter = t => { t.main.TourSetup(DesignStore.ExampleKeys()["Hoeken straight line"].Clone(), "Hoeken straight line", "Hoeken straight line", 95, null); return Task.FromResult(0); }
                },
                new Step
                {
                    Title = "Dead points and warnings",
                    Text = "The triple rocker has dead points: positions where the mechanism can lock or jump. The analysis text on the left gives the angles of the dead points and warns when the transmission angle falls below 40 degrees, where the force is passed on badly.",
                    Enter = t => { t.main.TourSetup(DesignStore.ExampleKeys()["Triple rocker (dead points)"].Clone(), "Triple rocker (dead points)", "Triple rocker (dead points)", 60, null); return Task.FromResult(0); }
                },
                new Step
                {
                    Title = "Path synthesis",
                    Text = "Tools > Path synthesis: draw any closed path and the program searches for a four-bar whose coupler point follows it. Here a ready-made shape is searched with the same settings every time. Wait for the result: the error is the average distance between the path and the curve that was found.",
                    Enter = async t =>
                    {
                        PathForm f = t.Open(new PathForm(t.main.Design.Clone()));
                        f.SelectShape(PathSynthesis.ShapeNames[0]);
                        await f.SearchAsync();
                        t.found = f.Result; t.foundTarget = f.Target;
                    }
                },
                new Step
                {
                    Title = "Use the result",
                    Text = "\"Use this mechanism\" copies the mechanism that was found into the main window. The dashed line is the target path, the pink curve is what the mechanism really draws.",
                    Enter = t =>
                    {
                        if (t.found != null) t.main.TourSetup(t.found.Clone(), "Path synthesis result", "Path synthesis result", 40, t.foundTarget);
                        return Task.FromResult(0);
                    }
                },
                new Step
                {
                    Title = "Function synthesis",
                    Text = "Tools > Function synthesis: give three pairs of input and output angle and the program computes the four-bar that matches all three exactly (Freudenstein's equation). The window shows the mechanism in each of the three positions.",
                    Enter = t =>
                    {
                        t.main.TourSetup(new Linkage(), "Crank-rocker (default)", "Crank-rocker (default)", 40, null);
                        SynthesisForm f = t.Open(new SynthesisForm(100));
                        f.Synthesize();
                        return Task.FromResult(0);
                    }
                },
                new Step
                {
                    Title = "Gate challenge",
                    Text = "Tools > Gate challenge is a puzzle game: drag the joints so that the coupler curve goes through all five gates. This is puzzle 7 with the hidden solution shown. The best score of every puzzle is kept in the database.",
                    Enter = t =>
                    {
                        t.main.TourSetup(new Linkage(), "Crank-rocker (default)", "Crank-rocker (default)", 40, null);
                        ChallengeForm f = t.Open(new ChallengeForm(7, DesignDb.TryDefault()));
                        f.ShowSolution();
                        return Task.FromResult(0);
                    }
                },
                new Step
                {
                    Title = "Design library",
                    Text = "File > Design library keeps your designs in a SQLite database: save the current design, rename, delete, load, compare it with another one, import and export .fbar text files.",
                    Enter = t =>
                    {
                        t.main.TourSetup(new Linkage(), "Crank-rocker (default)", "Crank-rocker (default)", 40, null);
                        DesignDb db = DesignDb.TryDefault();
                        if (db != null) t.Open(new LibraryForm(db, t.main.Design.Clone()));
                        return Task.FromResult(0);
                    }
                },
                new Step
                {
                    Title = "Print preview",
                    Text = "File > Print preview shows the one-page report with the drawing, the analysis and the charts. \"Print report\" sends the same page to the printer.",
                    Enter = t =>
                    {
                        if (t.found != null) t.main.TourSetup(t.found.Clone(), "Path synthesis result", "Path synthesis result", 40, t.foundTarget);
                        else t.main.TourSetup(new Linkage(), "Crank-rocker (default)", "Crank-rocker (default)", 40, null);
                        Rectangle area = t.work;
                        Form f = t.main.CreatePreview(new Size(Math.Min(900, area.Width - 330), area.Height - 24));
                        t.Open(f);
                        return Task.FromResult(0);
                    }
                },
                new Step
                {
                    Title = "Undo and redo",
                    Text = "Edit > Undo (Ctrl+Z) and Redo (Ctrl+Y) go back and forward through your changes. A joint drag, a run of edits in one number box, loading a design and using a synthesis result each count as one step. This step set the crank length to 60 and then pressed Undo: the crank is back at 40 and Redo would bring the 60 back.",
                    Enter = t =>
                    {
                        t.main.TourSetup(new Linkage(), "Crank-rocker (default)", "Crank-rocker (default)", 40, null);
                        t.main.TourSetup(new Linkage { R2 = 60 }, "Crank-rocker (default)", "Crank-rocker (default)", 40, null);
                        t.main.Undo();
                        return Task.FromResult(0);
                    }
                },
                new Step
                {
                    Title = "End of the tour",
                    Text = "That was the tour. Drag the joints or type numbers in the main window, switch the language in the Language menu, or run the tour again from the Help menu.",
                    Enter = t => { t.main.TourSetup(new Linkage(), "Crank-rocker (default)", "Crank-rocker (default)", 40, null); return Task.FromResult(0); }
                }
            };
        }
    }
}

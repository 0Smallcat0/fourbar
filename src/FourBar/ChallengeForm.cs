using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>The gate challenge window: drag the joints until the coupler curve goes through every gate.</summary>
    public class ChallengeForm : Form
    {
        readonly CanvasPanel canvas;
        readonly NumericUpDown number, crank;
        readonly Label score, gates, help, bestLabel;
        readonly DesignDb db;               // null when the database cannot be used: scores are then not kept
        int best = -1;                      // best score of this puzzle so far (-1: none yet)
        bool recording;                     // false while a puzzle is being set up, so its start design is not recorded
        readonly Button play, reveal;
        readonly Timer timer;
        Challenge puzzle;
        Linkage model;
        Linkage own;                 // the player's design while the solution is being shown
        double angle = 0.6;
        int direction = 1;
        bool updating;

        public ChallengeForm(int puzzleNumber, DesignDb scores = null)
        {
            db = scores;
            Font = Loc.Ui();
            Text = Loc.T("Gate challenge - make the coupler point pass every gate");
            ClientSize = new Size(1040, 660);
            MinimumSize = new Size(860, 560);
            StartPosition = FormStartPosition.CenterParent;

            canvas = new CanvasPanel { Dock = DockStyle.Fill };
            canvas.AngleDragged += a => { angle = a; ShowAngle(); };
            canvas.ModelDragged += Rescore;
            canvas.StepKey += degrees => { Pause(); Step(degrees * Math.PI / 180); };
            canvas.PlayKey += TogglePlay;

            Panel side = new Panel { Dock = DockStyle.Right, Width = 290, Padding = new Padding(8) };
            side.Controls.Add(new Label { Text = Loc.T("Puzzle number"), Left = 14, Top = 16, Width = 100 });
            number = new NumericUpDown { Left = 120, Top = 12, Width = 80, Minimum = 1, Maximum = 9999, Value = Math.Max(1, Math.Min(9999, puzzleNumber)) };
            number.ValueChanged += (s, e) => NewPuzzle((int)number.Value);
            NumberBox.Keep(number);
            Button next = new Button { Text = Loc.T("Next"), Left = 208, Top = 10, Width = 66, Height = 28 };
            next.Click += (s, e) => number.Value = number.Value >= number.Maximum ? number.Minimum : number.Value + 1;

            score = new Label { Left = 14, Top = 52, Width = 262, Height = 44, Font = Loc.Ui(18, FontStyle.Bold) };
            bestLabel = new Label { Left = 14, Top = 96, Width = 262, Height = 20 };
            gates = new Label { Left = 14, Top = 118, Width = 262, Height = 98, Font = Loc.Mono(9) };

            side.Controls.Add(new Label { Text = Loc.T("Crank r2"), Left = 14, Top = 220, Width = 100 });
            crank = new NumericUpDown { Left = 120, Top = 216, Width = 80, Minimum = 5, Maximum = 150, DecimalPlaces = 0, Value = 35 };
            crank.ValueChanged += (s, e) => { if (updating) return; model.R2 = (double)crank.Value; canvas.Rebuild(); Rescore(); };
            NumberBox.Keep(crank);

            help = new Label
            {
                Left = 14, Top = 256, Width = 262, Height = 128,
                Text = Loc.T("Drag with the left mouse button:\r\n  joint B  - coupler and rocker length\r\n  point P  - the point that draws\r\n  pivot O4 - ground link\r\nSet the crank length above.\r\nDrag empty space to turn the crank.\r\nWheel zooms, right-drag pans.")
            };
            play = new Button { Text = Loc.T("Pause"), Left = 14, Top = 392, Width = 126, Height = 30 };
            play.Click += (s, e) => TogglePlay();
            Button restart = new Button { Text = Loc.T("Start again"), Left = 148, Top = 392, Width = 126, Height = 30 };
            restart.Click += (s, e) => NewPuzzle(puzzle.Number);
            reveal = new Button { Text = Loc.T("Show a solution"), Left = 14, Top = 430, Width = 260, Height = 30 };
            reveal.Click += (s, e) => ToggleSolution();
            Button close = new Button { Text = Loc.T("Close"), Left = 14, Top = 468, Width = 260, Height = 30, DialogResult = DialogResult.Cancel };
            CancelButton = close;
            side.Controls.AddRange(new Control[] { number, next, score, bestLabel, gates, crank, help, play, restart, reveal, close });

            Controls.Add(canvas);
            Controls.Add(side);

            timer = new Timer { Interval = 30 };
            timer.Tick += (s, e) => { if (!canvas.DraggingJoint) Step(0.04 * direction); };
            FormClosed += (s, e) => timer.Dispose();
            Shown += (s, e) => { canvas.Rebuild(); canvas.Focus(); };
            NewPuzzle((int)number.Value);
            timer.Start();
        }

        void NewPuzzle(int n)
        {
            puzzle = Challenge.Create(n);
            own = null;
            recording = false;
            best = -1;
            if (db != null)
                try { int? stored = db.BestScore(n); if (stored.HasValue) best = stored.Value; }
                catch (Exception ex) when (ex is Microsoft.Data.Sqlite.SqliteException || ex is System.IO.IOException) { }
            reveal.Text = Loc.T("Show a solution");
            Use(Challenge.Start());
            recording = true;
            canvas.ResetView();
        }

        /// <summary>Put a design on the drawing board.</summary>
        void Use(Linkage m)
        {
            model = m;
            canvas.Model = model;
            canvas.View.Gates = puzzle.Gates;
            canvas.View.GateRadius = Challenge.Tolerance;
            updating = true;
            crank.Value = (decimal)Math.Max((double)crank.Minimum, Math.Min((double)crank.Maximum, m.R2));
            updating = false;
            canvas.Rebuild();
            Rescore();
        }

        /// <summary>Show the hidden solution (used by the tests and the screenshots).</summary>
        public void ShowSolution() { if (own == null) ToggleSolution(); }

        void ToggleSolution()
        {
            if (own == null)
            {
                own = model;                          // set first: the score of the solution is not the player's
                Use(puzzle.Solution.Clone());
                reveal.Text = Loc.T("Back to my design");
            }
            else
            {
                Linkage mine = own;
                own = null;
                Use(mine);
                reveal.Text = Loc.T("Show a solution");
            }
            Rescore();
        }

        void Rescore()
        {
            ChallengeScore s = puzzle.Score(model);
            canvas.View.GateHit = s.Hit;
            bool solved = s.Passed == puzzle.Gates.Length;
            score.Text = own != null ? Loc.T("Solution") : (solved ? Loc.T("Solved!  100") : Loc.F("Score  {0}", s.Points));
            score.ForeColor = solved ? Color.SeaGreen : Color.Black;
            StringBuilder text = new StringBuilder();
            for (int i = 0; i < s.Hit.Length; i++)
                text.AppendFormat(Loc.T("gate {0}  {1}") + "\r\n", i + 1,
                    s.Hit[i] ? Loc.T("passed") : (s.Distance[i] > 1e6 ? Loc.T("no motion") : Loc.F("off by {0}", (s.Distance[i] - Challenge.Tolerance).ToString("F1"))));
            gates.Text = text.ToString();
            if (recording && own == null && s.Points > best)
            {
                best = s.Points;
                if (db != null)
                    try { db.RecordScore(puzzle.Number, s.Points); }
                    catch (Exception ex) when (ex is Microsoft.Data.Sqlite.SqliteException || ex is System.IO.IOException) { }
            }
            bestLabel.Text = db == null ? Loc.T("Best score: not saved (no database)") : (best < 0 ? Loc.T("Best score: none yet") : Loc.F("Best score: {0}", best));
            if (!model.Solve(angle).Valid) FindValidAngle();
            ShowAngle();
        }

        void FindValidAngle()
        {
            for (int i = 0; i < 360; i++)
            {
                double a = angle + i * Math.PI / 180;
                if (model.Solve(a).Valid) { angle = a; return; }
            }
        }

        void ShowAngle()
        {
            canvas.Theta2 = angle;
            canvas.Invalidate();
        }

        void Step(double delta)
        {
            double a = angle + delta;
            if (model.Solve(a).Valid) { angle = a % (2 * Math.PI); ShowAngle(); }
            else direction = -direction;               // limited rocker range: swing back at the dead point
        }

        void TogglePlay()
        {
            timer.Enabled = !timer.Enabled;
            play.Text = timer.Enabled ? Loc.T("Pause") : Loc.T("Play");
        }

        void Pause() { if (timer.Enabled) TogglePlay(); }
    }
}

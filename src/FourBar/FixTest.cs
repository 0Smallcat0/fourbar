using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>Self-test of the small fixes: one transmission angle everywhere, sliders that fit the design again, the shape box of the path synthesis.</summary>
    static class FixTest
    {
        public static void Run(StringBuilder log, Action<string, bool> check)
        {
            // the transmission angle: canvas label and status bar show the effective angle (0..90) like the chart
            Linkage m = new Linkage();
            double theta = 0, degrees = 0;
            for (int i = 0; i < 360; i++) { Pose q = m.Solve(i * Math.PI / 180); if (q.Valid && q.TransmissionDeg > 95) { degrees = i; theta = i * Math.PI / 180; break; } }
            Pose p = m.Solve(theta);
            check("the sample pose has a raw transmission angle above 90 deg", p.Valid && p.TransmissionDeg > 90.5);
            check("the effective angle is the smaller of the angle and its supplement", Math.Abs(p.EffectiveTransmissionDeg - (180 - p.TransmissionDeg)) < 1e-9 && p.EffectiveTransmissionDeg <= 90);
            string eff = p.EffectiveTransmissionDeg.ToString("F1"), raw = p.TransmissionDeg.ToString("F1");
            string label = MechanismView.AngleLabel(theta, p);
            check("the canvas label shows the effective angle (" + eff + ", not " + raw + ")", label.Contains("mu = " + eff) && !label.Contains(raw));
            ChartSpec chart = ChartSpec.Transmission;
            check("the chart plots the same value as the label", Math.Abs(chart.Value(p) - p.EffectiveTransmissionDeg) < 1e-12);

            using (MainForm f = new MainForm())
            {
                f.Show();
                f.TourSetup(new Linkage(), "Crank-rocker (default)", "Crank-rocker (default)", degrees, null);
                check("the status bar shows the effective angle too", f.StatusText.Contains("mu " + eff) && !f.StatusText.Contains(raw));

                // the sliders: a large design widens them, a small one brings them back
                int usual = f.GroundSlider.Maximum;
                f.LoadModel(new Linkage { D = 2000, R2 = 400, R3 = 1500, R4 = 1200, P = 100 }, "big", null, null);
                int wide = f.GroundSlider.Maximum;
                f.LoadModel(new Linkage(), "small", null, null);
                check("a large design widens the slider (" + usual + " -> " + wide + ")", wide >= 2000);
                check("a small design brings the slider back to " + usual + " and the thumb to the value", f.GroundSlider.Maximum == usual && f.GroundSlider.Value == 100 && f.GroundBox.Value == 100);
                f.CrankBox.Value = 4000; f.CrankBox.Value = 20;
                check("typing a small number after a large one also shrinks the slider", f.CrankSlider.Maximum == usual && f.CrankSlider.Value == 20);
                f.Close();
            }

            // both assemblies in one picture: the curve of the other branch is the curve the flipped model draws as its own
            Linkage open = new Linkage(), crossed = open.Clone(); crossed.Branch = -1;
            MechanismView vOpen = new MechanismView { Model = open, Area = new RectangleF(0, 0, 600, 400) }, vCrossed = new MechanismView { Model = crossed, Area = new RectangleF(0, 0, 600, 400) };
            vOpen.Rebuild(); vCrossed.Rebuild();
            bool same = vOpen.OtherTrace.Count == vCrossed.Trace.Count && vOpen.OtherTrace.Count > 0;
            for (int k = 0; same && k < vOpen.OtherTrace.Count; k++)
            {
                same = vOpen.OtherTrace[k].Count == vCrossed.Trace[k].Count;
                for (int j = 0; same && j < vOpen.OtherTrace[k].Count; j++) same = vOpen.OtherTrace[k][j] == vCrossed.Trace[k][j];
            }
            check("the dashed curve of the open design is exactly the curve of the crossed design", same);
            check("and the two curves are different shapes", vOpen.Trace[0].Count != vOpen.OtherTrace[0].Count || vOpen.Trace[0][0] != vOpen.OtherTrace[0][0]);
            bool inside = true;
            foreach (var piece in vOpen.OtherTrace) foreach (PointF w in piece) { PointF s = vOpen.ToScreen(w.X, w.Y); inside &= vOpen.Area.Contains(s); }
            check("the view is fitted so that the other curve is fully inside the picture", inside);
            Linkage dead = new Linkage { D = 100, R2 = 10, R3 = 20, R4 = 20, P = 10 };
            MechanismView vDead = new MechanismView { Model = dead, Area = new RectangleF(0, 0, 600, 400) };
            vDead.Rebuild();
            check("a design that cannot assemble has no curves and no error", vDead.Trace.Count == 0 && vDead.OtherTrace.Count == 0);

            // gate challenge: looking at the solution is not the player's own score
            DesignDb scores = Samples.Scores();
            using (ChallengeForm f = new ChallengeForm(8, scores))
            {
                f.ShowSolution();
                check("showing the solution does not store a best score", scores.BestScore(8) == null);
            }
            Samples.RemoveTemp();

            // the shape box of the path synthesis
            using (PathForm f = new PathForm(new Linkage()))
            {
                f.Show();
                check("the shape box shows a caption instead of staying blank", f.ShapeBoxText == Loc.T("Pick a shape..."));
                f.SelectShape(PathSynthesis.ShapeNames[0]);
                check("a picked shape is shown in the box and is on the board", f.ShapeBoxText == Loc.T(PathSynthesis.ShapeNames[0]) && f.Sketch.Target != null);
                PointF[] square = { new PointF(0, 0), new PointF(100, 0), new PointF(100, 100), new PointF(0, 100), new PointF(0, 0) };
                f.Sketch.SetPath(square);
                check("a path drawn by hand puts the caption back", f.ShapeBoxText == Loc.T("Pick a shape..."));
                f.Close();
            }
        }
    }
}

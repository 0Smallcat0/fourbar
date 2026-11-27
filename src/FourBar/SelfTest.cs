using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;

namespace FourBar
{
    /// <summary>Checks of the kinematics, the synthesis, the files, the game rules and the mouse and keyboard handling;
    /// run with:  FourBar.exe --selftest result.txt</summary>
    public static class SelfTest
    {
        public static int Run(string path)
        {
            StringBuilder log = new StringBuilder();
            int fail = 0, total = 0;
            Action<string, bool> check = (name, ok) =>
            {
                log.AppendLine((ok ? "PASS " : "FAIL ") + name);
                total++;
                if (!ok) fail++;
            };

            // the checks work on their own database and settings: a run never changes the user's designs, scores or language
            DesignDb.Redirect(null);
            Loc.Redirect(null);
            string userData = Stamp(DesignDb.DefaultPath) + Stamp(Loc.SettingsFile);
            string sandbox = Path.Combine(Path.GetTempPath(), "fourbar-selftest-data-" + Guid.NewGuid().ToString("N"));
            DesignDb.Redirect(Path.Combine(sandbox, "fourbar.db"));
            Loc.Redirect(Path.Combine(sandbox, "settings.txt"));

            bool chinese = Loc.Chinese;
            Loc.Chinese = false;                       // the checks of the old sections compare English texts; the language section follows below
            Section(log, check, "position, velocity, acceleration", () =>
            {
                LoopClosure(log, check);
                Derivatives(log, check);
            });
            Section(log, check, "classification and range of motion", () => Classification(log, check));
            Section(log, check, "function synthesis", () => FunctionSynthesis(log, check));
            Section(log, check, "path synthesis", () => PathSearch(log, check));
            Section(log, check, "design files", () => Files(log, check));
            Section(log, check, "design database", () => DbTest.Run(log, check));
            Section(log, check, "printed report", () => Report(log, check));
            Section(log, check, "gate challenge", () => Game(log, check));
            Section(log, check, "mouse and keyboard", () => InteractionTest.Run(log, check));
            Section(log, check, "undo and redo", () => UndoTest.Run(log, check));
            Section(log, check, "small fixes", () => FixTest.Run(log, check));
            Section(log, check, "demo tour", () => TourTest.Run(log, check));
            Section(log, check, "languages and layout", () => LangTest.Run(log, check));
            Loc.Chinese = chinese;

            DesignDb.Redirect(null);
            Loc.Redirect(null);
            try { if (Directory.Exists(sandbox)) Directory.Delete(sandbox, true); }
            catch (IOException) { }
            Section(log, check, "the user's data", () =>
                check("the self test leaves the user's database and settings untouched", userData == Stamp(DesignDb.DefaultPath) + Stamp(Loc.SettingsFile)));

            log.AppendLine();
            log.AppendLine(fail == 0 ? "ALL PASSED (" + total + " checks)" : fail + " of " + total + " checks FAILED");
            File.WriteAllText(path, log.ToString());
            return fail == 0 ? 0 : 1;
        }

        /// <summary>Whether a file is there and when it was last written.</summary>
        static string Stamp(string file)
        {
            return File.Exists(file) ? file + "@" + File.GetLastWriteTimeUtc(file).Ticks + ";" : file + "@none;";
        }

        /// <summary>An unexpected exception fails its section and the other sections still run.</summary>
        static void Section(StringBuilder log, Action<string, bool> check, string name, Action body)
        {
            log.AppendLine();
            log.AppendLine("== " + name);
            try { body(); }
            catch (Exception ex)
            {
                log.AppendLine(ex.ToString());
                check(name + " finished without an exception", false);
            }
        }

        static Linkage Sample() { return new Linkage { D = 100, R2 = 40, R3 = 90, R4 = 70 }; }

        // loop closure and geometric link lengths on random Grashof and non-Grashof linkages
        static void LoopClosure(StringBuilder log, Action<string, bool> check)
        {
            Random rnd = new Random(12345);
            double worst = 0; int solved = 0;
            for (int n = 0; n < 2000; n++)
            {
                Linkage m = new Linkage
                {
                    D = 40 + rnd.NextDouble() * 120, R2 = 20 + rnd.NextDouble() * 80,
                    R3 = 40 + rnd.NextDouble() * 120, R4 = 30 + rnd.NextDouble() * 100,
                    Branch = rnd.Next(2) == 0 ? 1 : -1
                };
                for (int k = 0; k < 24; k++)
                {
                    Pose p = m.Solve(2 * Math.PI * k / 24);
                    if (!p.Valid) continue;
                    solved++;
                    double res = m.Residual(p);
                    double lAB = Length(p.Bx - p.Ax, p.By - p.Ay);
                    double lB4 = Length(p.Bx - m.D, p.By);
                    worst = Math.Max(worst, Math.Max(res, Math.Max(Math.Abs(lAB - m.R3), Math.Abs(lB4 - m.R4))));
                }
            }
            log.AppendLine("loop closure: " + solved + " poses, worst error " + worst.ToString("E2"));
            check("loop closure and link lengths < 1e-9", solved > 10000 && worst < 1e-9);
        }

        // every velocity and acceleration against a central difference of the quantity it is the derivative of
        static void Derivatives(StringBuilder log, Action<string, bool> check)
        {
            double velocity = 0, acceleration = 0, pointV = 0, pointA = 0;
            foreach (int branch in new[] { 1, -1 })
            {
                Linkage v = Sample(); v.Branch = branch;
                for (int k = 1; k < 360; k += 7)
                {
                    double t = k * Math.PI / 180, h = 1e-6;
                    Pose a = v.Solve(t - h), b = v.Solve(t + h), c = v.Solve(t);
                    velocity = Math.Max(velocity, Math.Abs(UnwrapDiff(b.Theta4, a.Theta4) / (2 * h) - c.Omega4));
                    velocity = Math.Max(velocity, Math.Abs(UnwrapDiff(b.Theta3, a.Theta3) / (2 * h) - c.Omega3));
                    acceleration = Math.Max(acceleration, Math.Abs((b.Omega4 - a.Omega4) / (2 * h) - c.Alpha4));
                    acceleration = Math.Max(acceleration, Math.Abs((b.Omega3 - a.Omega3) / (2 * h) - c.Alpha3));
                    pointV = Math.Max(pointV, Length((b.Px - a.Px) / (2 * h) - c.VPx, (b.Py - a.Py) / (2 * h) - c.VPy));
                    pointA = Math.Max(pointA, Length((b.VPx - a.VPx) / (2 * h) - c.APx, (b.VPy - a.VPy) / (2 * h) - c.APy));
                }
            }
            log.AppendLine("max difference from the numeric derivative: omega " + velocity.ToString("E2") + ", alpha " + acceleration.ToString("E2") +
                           ", point velocity " + pointV.ToString("E2") + ", point acceleration " + pointA.ToString("E2"));
            check("angular velocity ratios match the derivative < 1e-5", velocity < 1e-5);
            check("angular accelerations match the derivative < 1e-5", acceleration < 1e-5);
            check("velocity of point P matches the derivative < 1e-4", pointV < 1e-4);
            check("acceleration of point P matches the derivative < 1e-4", pointA < 1e-4);
        }

        static void Classification(StringBuilder log, Action<string, bool> check)
        {
            bool g;
            check("crank-rocker (shortest = crank)", Sample().Kind(out g) == LinkageKind.CrankRocker && g);
            check("double-crank (shortest = ground)", new Linkage { D = 30, R2 = 60, R3 = 70, R4 = 80 }.Kind(out g) == LinkageKind.DoubleCrank && g);
            check("rocker-crank (shortest = output)", new Linkage { D = 80, R2 = 70, R3 = 90, R4 = 30 }.Kind(out g) == LinkageKind.RockerCrank && g);
            check("double-rocker (shortest = coupler)", new Linkage { D = 70, R2 = 80, R3 = 30, R4 = 90 }.Kind(out g) == LinkageKind.DoubleRocker && g);
            check("triple-rocker (non-Grashof)", new Linkage { D = 100, R2 = 70, R3 = 60, R4 = 80 }.Kind(out g) == LinkageKind.TripleRocker && !g);
            check("change-point (s+l = p+q)", new Linkage { D = 100, R2 = 80, R3 = 90, R4 = 70 }.Kind(out g) == LinkageKind.Change);

            Summary full = Analysis.Analyze(Sample(), 720);
            check("crank-rocker assembles over 360 deg", full.ValidFraction > 0.999 && full.DeadPointsDeg.Count == 0);

            // textbook value: the transmission angle is smallest when |A - O4| = d - r2 = 60
            double expected = Math.Acos((90.0 * 90 + 70.0 * 70 - 60.0 * 60) / (2 * 90 * 70)) * 180 / Math.PI;
            log.AppendLine("minimum transmission angle " + full.MinTrans.ToString("F3") + " deg, law of cosines " + expected.ToString("F3") + " deg");
            check("minimum transmission angle matches the law of cosines (41.75 deg)", Math.Abs(full.MinTrans - expected) < 0.01 && Math.Abs(expected - 41.75) < 0.01);

            // dead points where |A - O4| = r3 + r4:  cos(theta2) = (d^2 + r2^2 - (r3 + r4)^2) / (2 d r2) = -0.665
            Summary part = Analysis.Analyze(new Linkage { D = 100, R2 = 75, R3 = 90, R4 = 70 }, 720);
            double dead = Math.Acos(-0.665) * 180 / Math.PI;
            check("triple-rocker cannot turn the full circle", part.ValidFraction < 0.999);
            check("dead points are at +-acos(-0.665)", part.DeadPointsDeg.Count == 2 &&
                  Math.Abs(part.DeadPointsDeg[0] - dead) < 0.001 && Math.Abs(part.DeadPointsDeg[1] - (360 - dead)) < 0.001);
            if (part.DeadPointsDeg.Count == 2)
                log.AppendLine("dead points " + part.DeadPointsDeg[0].ToString("F4") + " / " + part.DeadPointsDeg[1].ToString("F4") + " deg, expected " + dead.ToString("F4") + " / " + (360 - dead).ToString("F4"));

            // a design that cannot be assembled at any crank angle (|A - O4| >= 90 > r3 + r4 = 40) has no type
            Summary none = Analysis.Analyze(new Linkage { D = 100, R2 = 10, R3 = 20, R4 = 20 }, 720);
            check("a design that never assembles is not given a type name",
                  none.ValidFraction <= 0 && Analysis.TypeText(none).StartsWith("Cannot be assembled") && Analysis.TypeText(full).StartsWith("Crank-rocker"));

            // rocker range across the +-180 deg cut stays one small interval
            Linkage crossed = Sample(); crossed.Branch = -1;
            Summary s4 = Analysis.Analyze(crossed, 720);
            log.AppendLine("rocker range open " + full.OutMinDeg.ToString("F1") + ".." + full.OutMaxDeg.ToString("F1") + ", crossed " + s4.OutMinDeg.ToString("F1") + ".." + s4.OutMaxDeg.ToString("F1"));
            check("rocker output range is a narrow interval (no wrap to 360)", full.OutMaxDeg - full.OutMinDeg < 120 && s4.OutMaxDeg - s4.OutMinDeg < 120);

            // Hoeken's linkage: point P runs on a nearly straight line while the crank passes the far side
            Linkage hoeken = DesignStore.Examples()["Hoeken straight line"];
            double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
            for (int deg = 90; deg <= 270; deg++)
            {
                Pose p = hoeken.Solve(deg * Math.PI / 180);
                minX = Math.Min(minX, p.Px); maxX = Math.Max(maxX, p.Px);
                minY = Math.Min(minY, p.Py); maxY = Math.Max(maxY, p.Py);
            }
            double flat = (maxY - minY) / (maxX - minX);
            log.AppendLine("Hoeken, crank 90..270 deg: travel " + (maxX - minX).ToString("F2") + ", deviation from the line " + (maxY - minY).ToString("F3"));
            check("Hoeken coupler point is straight to 1 % of its travel", maxX - minX > 100 && flat < 0.01);

            // placing the mechanism in the drawing plane and back
            Linkage placed = Sample(); placed.Ox = 12.5; placed.Oy = -7; placed.Phi = 2.1;
            double wx, wy, x, y;
            placed.ToWorld(33, -21, out wx, out wy);
            placed.ToLocal(wx, wy, out x, out y);
            check("ToLocal undoes ToWorld", Math.Abs(x - 33) < 1e-9 && Math.Abs(y + 21) < 1e-9 && Math.Abs(Length(wx - 12.5, wy + 7) - Length(33, 21)) < 1e-9);
        }

        static void FunctionSynthesis(StringBuilder log, Action<string, bool> check)
        {
            // round trip: take three poses of a known mechanism, synthesize from them, and recover its link lengths
            Linkage known = Sample();
            double[] phi = { 30, 70, 110 }, psi = new double[3];
            for (int i = 0; i < 3; i++) psi[i] = known.Solve(phi[i] * Math.PI / 180).Theta4 * 180 / Math.PI;
            string err;
            Linkage syn = Synthesis.Freudenstein(phi, psi, 100, out err);
            log.AppendLine("synthesis: " + (syn == null ? err : "d=" + syn.D + " r2=" + syn.R2.ToString("F3") + " r3=" + syn.R3.ToString("F3") + " r4=" + syn.R4.ToString("F3")));
            check("synthesis recovers the known link lengths", syn != null && Math.Abs(syn.R2 - 40) < 1e-6 && Math.Abs(syn.R3 - 90) < 1e-6 && Math.Abs(syn.R4 - 70) < 1e-6);
            int branch = 0, met = syn == null ? 0 : Synthesis.BestBranch(syn, phi, psi, out branch);
            check("Freudenstein result meets all 3 pairs on the open assembly", met == 3 && branch == 1);

            // two pairs from the open assembly and one from the crossed one: same equations, but no single assembly meets all
            Linkage other = Sample(); other.Branch = -1;
            double[] mixed = (double[])psi.Clone();
            mixed[2] = other.Solve(phi[2] * Math.PI / 180).Theta4 * 180 / Math.PI;
            Linkage split = Synthesis.Freudenstein(phi, mixed, 100, out err);
            check("branch defect is detected (2 of 3 pairs)", split != null && Synthesis.BestBranch(split, phi, mixed, out branch) == 2 && branch == 1);

            Linkage bad = Synthesis.Freudenstein(new double[] { 0, 0, 0 }, new double[] { 0, 0, 0 }, 100, out err);
            check("degenerate synthesis input returns an error", bad == null && err != null);
        }

        static void PathSearch(StringBuilder log, Action<string, bool> check)
        {
            // the target is the coupler curve of a known mechanism that was moved, turned and enlarged
            Linkage known = new Linkage { D = 150, R2 = 60, R3 = 135, R4 = 105, P = 90, Delta = 0.6, Ox = 40, Oy = -25, Phi = 0.8 };
            PointF[] target = PathSynthesis.Prepare(PathSynthesis.CouplerCurve(known, 240));
            PathOptions options = new PathOptions { Runs = 3, Generations = 400, Seed = 1 };
            DateTime start = DateTime.Now;
            PathResult r = PathSynthesis.Run(target, options, null, CancellationToken.None);
            double seconds = (DateTime.Now - start).TotalSeconds;
            check("path synthesis returns a design", r != null);
            if (r == null) return;
            log.AppendLine("path synthesis: RMS error " + r.RmsError.ToString("F3") + " units = " + r.RelativeError.ToString("P3") + " of the path size, min transmission " +
                           r.MinTransDeg.ToString("F1") + " deg, " + seconds.ToString("F1") + " s");
            check("a known rotated and scaled curve is recovered within 0.5 % RMS", r.RelativeError < 0.005);

            // independent of the fitting formula: every target point must be near the coupler curve of the returned linkage
            List<PointF> curve = PathSynthesis.CouplerCurve(r.Model, 1440);
            double worst = 0;
            if (curve != null)
                foreach (PointF t in target)
                {
                    double nearest = double.MaxValue;
                    foreach (PointF c in curve) nearest = Math.Min(nearest, Length(c.X - t.X, c.Y - t.Y));
                    worst = Math.Max(worst, nearest);
                }
            log.AppendLine("returned linkage drawn in the plane: farthest target point is " + worst.ToString("F3") + " units from its curve");
            check("the returned linkage really draws the target (every point within 2 units)", curve != null && worst < 2);

            using (CancellationTokenSource cancelled = new CancellationTokenSource())
            {
                cancelled.Cancel();
                check("a cancelled search returns nothing", PathSynthesis.Run(target, options, null, cancelled.Token) == null);
            }
            check("a path of two points is refused", PathSynthesis.Prepare(new[] { new PointF(0, 0), new PointF(1, 1) }) == null);
        }

        static void Files(StringBuilder log, Action<string, bool> check)
        {
            string folder = Path.Combine(Path.GetTempPath(), "fourbar-selftest-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(folder);
                Linkage m = new Linkage { D = 101.25, R2 = 39.5, R3 = 90.125, R4 = 70, P = 55.5, Delta = -0.7, Branch = -1, Ox = 3, Oy = -4, Phi = 1.25 };
                string file = Path.Combine(folder, "round trip" + DesignStore.Extension);
                DesignStore.Save(file, m);
                check("save and load keeps every value", DesignStore.Serialize(DesignStore.Load(file)) == DesignStore.Serialize(m));

                check("a damaged line is refused", Refused("d=100\nr2=forty\nr3=90\nr4=70\n"));
                check("a missing length is refused", Refused("d=100\nr2=40\nr3=90\n"));
                check("a negative length is refused", Refused("d=100\nr2=-40\nr3=90\nr4=70\n"));
                check("names that cannot be file names are refused", DesignStore.CheckName("a/b") != null && DesignStore.CheckName("  ") != null && DesignStore.CheckName("My design") == null);

                string csv = MainForm.CsvText(Sample());
                string[] lines = csv.TrimEnd('\n').Split('\n');
                check("CSV has a header and 361 rows of 14 columns", lines.Length == 362 && Array.TrueForAll(lines, l => l.Split(',').Length == 14));
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        static bool Refused(string text)
        {
            try { DesignStore.Parse(text); return false; }
            catch (FormatException) { return true; }
        }

        static void Report(StringBuilder log, Action<string, bool> check)
        {
            using (Bitmap page = new Bitmap(850, 1100))
            {
                using (Graphics g = Graphics.FromImage(page))
                {
                    g.Clear(Color.White);
                    ReportPrinter.DrawPage(g, new RectangleF(60, 60, 730, 980), new ReportData { Model = Sample(), Name = "self test", Theta2 = 0.6 });
                }
                int top = Ink(page, 60, 400), bottom = Ink(page, 700, 1040), outside = Ink(page, 1060, 1100);
                log.AppendLine("report page: dark pixels upper part " + top + ", lower part " + bottom + ", below the margin " + outside);
                check("the report page is drawn from top to bottom inside the margins", top > 1000 && bottom > 1000 && outside == 0);
            }
        }

        static int Ink(Bitmap page, int fromY, int toY)
        {
            int n = 0;
            for (int y = fromY; y < toY; y++)
                for (int x = 0; x < page.Width; x++)
                    if (page.GetPixel(x, y).GetBrightness() < 0.9f) n++;
            return n;
        }

        static void Game(StringBuilder log, Action<string, bool> check)
        {
            bool solvable = true, unsolved = true, apart = true;
            for (int n = 1; n <= 30; n++)
            {
                Challenge c = Challenge.Create(n);
                ChallengeScore best = c.Score(c.Solution), start = c.Score(Challenge.Start());
                solvable &= best.Points == 100 && best.Passed == Challenge.GateCount;
                unsolved &= start.Points < 100 && start.Passed <= 1;
                apart &= c.Gates.Length == Challenge.GateCount;
            }
            check("the hidden linkage of puzzles 1..30 scores 100", solvable);
            check("no puzzle among 1..30 is solved at the start", unsolved && apart);

            Challenge first = Challenge.Create(7), again = Challenge.Create(7);
            check("the same number gives the same puzzle", DesignStore.Serialize(first.Solution) == DesignStore.Serialize(again.Solution));

            Linkage far = first.Solution.Clone(); far.Ox += 10000;
            check("a curve far from every gate scores 0", first.Score(far).Points == 0 && first.Score(far).Passed == 0);

            Linkage near = first.Solution.Clone(); near.Ox += 2 * Challenge.Tolerance;
            ChallengeScore s = first.Score(near);
            log.AppendLine("puzzle 7, solution shifted by 2 gate radii: " + s.Passed + " gates, score " + s.Points);
            check("a near miss scores between 0 and 100", s.Points > 0 && s.Points < 100);
        }

        static double Length(double x, double y) { return Math.Sqrt(x * x + y * y); }

        static double UnwrapDiff(double a, double b)
        {
            double d = a - b;
            while (d > Math.PI) d -= 2 * Math.PI;
            while (d < -Math.PI) d += 2 * Math.PI;
            return d;
        }
    }
}

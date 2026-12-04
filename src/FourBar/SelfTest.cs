using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>Checks of the kinematics, the synthesis, the files, the mouse and keyboard handling;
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

            // the checks work on their own database and settings: a run never changes the user's designs or language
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
            Section(log, check, "general vector-loop solver (--solve)", () => Mech.LoopTest.Run(log, check));
            Section(log, check, "inverse dynamics", () => DynamicsChecks(check));
            Section(log, check, "motor simulation", () => { MotorChecks(check); MotorWindowTest.Run(check); });
            Section(log, check, "verification", () => VerificationTest.Run(log, check));
            Section(log, check, "requirements", () => RequirementChecks(check));
            Section(log, check, "classification and range of motion", () => Classification(log, check));
            Section(log, check, "function synthesis", () => FunctionSynthesis(log, check));
            Section(log, check, "path synthesis", () => PathSearch(log, check));
            Section(log, check, "case study examples", () => CaseStudyExamples(log, check));
            Section(log, check, "export", () => ExportChecks(log, check));
            Section(log, check, "benchmarks", () => BenchChecks(log, check));
            Section(log, check, "design files", () => Files(log, check));
            Section(log, check, "design database", () => DbTest.Run(log, check));
            Section(log, check, "printed report", () => Report(log, check));
            Section(log, check, "mouse and keyboard", () => InteractionTest.Run(log, check));
            Section(log, check, "undo and redo", () => UndoTest.Run(log, check));
            Section(log, check, "small fixes", () => FixTest.Run(log, check));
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

        static void DynamicsChecks(Action<string, bool> check)
        {
            Linkage m = Sample(); m.Phi = 0.4;
            DynamicsParameters d = DynamicsParameters.Defaults(m);
            d.Crank.Mass = d.Coupler.Mass = d.Rocker.Mass = 0;
            d.Crank.Inertia = d.Coupler.Inertia = d.Rocker.Inertia = 0;
            d.Gravity = false; d.ForceX = 13; d.ForceY = -21;
            double q = 0.8, h = 1e-6;
            DynamicsResult r = Dynamics.Solve(m, d, q, 0);
            Pose left = m.Solve(q - h), right = m.Solve(q + h);
            double x1, y1, x2, y2;
            m.ToWorld(left.Px, left.Py, out x1, out y1);
            m.ToWorld(right.Px, right.Py, out x2, out y2);
            // Virtual work: the input torque balances F dot dP/dq, converting mm to m.
            double expected = -(d.ForceX * (x2 - x1) + d.ForceY * (y2 - y1)) / (2 * h * 1000);
            check("static torque balances external-force virtual work", r.Valid && Math.Abs(r.InputTorque - expected) < 1e-7);
            d.WindowEnabled = true;
            DynamicsResult full = Dynamics.Solve(m, d, q, 0);
            check("a 0 to 360 degree load window covers the whole cycle", full.Valid && Math.Abs(full.InputTorque - expected) < 1e-7);
            check("unassemblable positions return no dynamics result", !Dynamics.Solve(new Linkage { D = 100, R2 = 10, R3 = 20, R4 = 20 }, d, q, 0).Valid);
            m.Dynamics.Payload = 2.5; m.Dynamics.Coupler.Auto = false; m.Dynamics.Coupler.Offset = 0.7;
            Linkage copy = DesignStore.Parse(DesignStore.Serialize(m));
            check("dynamics parameters survive design serialization and cloning", copy.Dynamics.Payload == 2.5 && copy.Clone().Dynamics.Coupler.Offset == 0.7);
            Linkage old = DesignStore.Parse("d=100\nr2=40\nr3=90\nr4=70\n");
            old.R2 = 80;
            check("automatic mass properties follow edited link lengths", old.Dynamics.Crank.Distance == 40 && Math.Abs(old.Dynamics.Crank.Inertia - 0.08 * 0.08 / 12) < 1e-12);
            old.Dynamics.Crank.Offset = 1;
            check("automatic slender bar centre remains on the link", old.Dynamics.Crank.Offset == 0);
            bool rejected = false;
            try { DesignStore.Parse("d=100\nr2=40\nr3=90\nr4=70\ndynfx=1000000\n"); } catch (FormatException) { rejected = true; }
            check("out-of-range dynamics values are rejected on import", rejected);
            check("non-finite dynamics results are rejected", !Dynamics.Solve(m, m.Dynamics, q, 1e200).Valid);
            Linkage uiModel = Sample();
            int edits = 0;
            using (DynamicsForm form = new DynamicsForm(uiModel, null, source => edits++))
            {
                Control[] boxes = form.Controls.Find("Mass (kg)", true);
                NumericUpDown massBox = (NumericUpDown)boxes[0]; massBox.Value = 2;
                check("dynamics input updates mass and automatic inertia", edits == 1 && uiModel.Dynamics.Crank.Mass == 2 && Math.Abs(uiModel.Dynamics.Crank.Inertia - 2 * Math.Pow(uiModel.R2 / 1000, 2) / 12) < 1e-12);
            }
            string[] rows = DynamicsCycle.Csv(m).TrimEnd().Split('\n');
            check("dynamics CSV has a full revolution and consistent columns", rows.Length == 362 && Array.TrueForAll(rows, row => row.Split(',').Length == 14));
            string[] invalidRows = DynamicsCycle.Csv(new Linkage { D = 100, R2 = 10, R3 = 20, R4 = 20 }).TrimEnd().Split('\n');
            check("invalid dynamics CSV rows contain no fabricated forces", invalidRows[1].Split(',').Length == 14 && invalidRows[1].EndsWith(",invalid") && invalidRows[1].StartsWith("0,,,,"));
            DynamicEnergyChecks(check);
        }

        // Independent finite differences of positions and energies; no acceleration coefficients or force equations are reused.
        static void DynamicEnergyChecks(Action<string, bool> check)
        {
            Linkage m = Sample(); m.Phi = 0.6;
            DynamicsParameters d = DynamicsParameters.Defaults(m);
            d.Crank.Mass = 0.7; d.Coupler.Mass = 1.2; d.Rocker.Mass = 0.9;
            d.Crank.Auto = d.Coupler.Auto = d.Rocker.Auto = false;
            d.Crank.Offset = 0.2; d.Coupler.Offset = -0.3; d.Rocker.Offset = 0.1;
            d.Payload = 0.4; d.ForceX = 7; d.ForceY = -11; d.LoadTorque = 0.15;
            double omega = 3.2, alpha = 0.8, h = 1e-4, worstPower = 0, worstForce = 0;
            for (int i = 0; i < 36; i++)
            {
                double q = (i + 0.31) * 2 * Math.PI / 36;
                DynamicsResult r = Dynamics.Solve(m, d, q, omega, alpha);
                if (!r.Valid) { worstPower = worstForce = double.PositiveInfinity; break; }
                // q(t +/- h) includes crank acceleration. Energy uses numerical position velocities.
                double qm = q - omega * h + alpha * h * h / 2, qp = q + omega * h + alpha * h * h / 2;
                double[] mid = MassCoordinates(m, d, q), minus = MassCoordinates(m, d, qm), plus = MassCoordinates(m, d, qp);
                double[] masses = { d.Crank.Mass, d.Coupler.Mass, d.Rocker.Mass, d.Payload };
                double fx = d.ForceX, fy = d.ForceY - 9.80665 * (masses[0] + masses[1] + masses[2] + masses[3]);
                for (int j = 0; j < 4; j++)
                {
                    fx -= masses[j] * (plus[2 * j] - 2 * mid[2 * j] + minus[2 * j]) / (h * h);
                    fy -= masses[j] * (plus[2 * j + 1] - 2 * mid[2 * j + 1] + minus[2 * j + 1]) / (h * h);
                }
                worstForce = Math.Max(worstForce, Math.Max(Math.Abs(fx - r.ShakingX), Math.Abs(fy - r.ShakingY)));
                double eMinus = MechanicalEnergy(m, d, qm, omega - alpha * h), ePlus = MechanicalEnergy(m, d, qp, omega + alpha * h);
                double pPower = d.ForceX * (plus[6] - minus[6]) / (2 * h) + d.ForceY * (plus[7] - minus[7]) / (2 * h);
                double rockerRate = Math.IEEERemainder(m.Solve(qp).Theta4 - m.Solve(qm).Theta4, 2 * Math.PI) / (2 * h);
                double balance = r.InputTorque * omega + pPower + d.LoadTorque * rockerRate - (ePlus - eMinus) / (2 * h);
                worstPower = Math.Max(worstPower, Math.Abs(balance));
            }
            check("dynamic shaking force agrees with differentiated mass positions", worstForce < 0.001);
            check("dynamic power agrees with differentiated mechanical energy", worstPower < 0.001);
        }

        static void MotorChecks(Action<string, bool> check)
        {
            Linkage m = Sample(); m.Dynamics.Gravity = false;
            MotorParameters p = new MotorParameters { StallTorque = 0, NoLoadRpm = 120, Step = 0.002, Duration = 4 };
            double j, derivative, jm, jp, ignored, h = 1e-5;
            bool ok = MotorSimulation.Inertia(m, 0.7, 0, out j, out derivative)
                && MotorSimulation.Inertia(m, 0.7 - h, 0, out jm, out ignored)
                && MotorSimulation.Inertia(m, 0.7 + h, 0, out jp, out ignored);
            // Initialise to make definite assignment explicit if an earlier solve failed.
            jm = jp = 0;
            MotorSimulation.Inertia(m, 0.7 - h, 0, out jm, out ignored);
            MotorSimulation.Inertia(m, 0.7 + h, 0, out jp, out ignored);
            check("equivalent inertia derivative agrees with central difference", ok && Math.Abs(derivative - (jp - jm) / (2 * h)) < 1e-8);
            MotorResult coast = MotorSimulation.Run(m, p, 0.6, 3, CancellationToken.None);
            double firstJ, firstD, lastJ, lastD;
            MotorSample first = coast.Samples[0], last = coast.Samples[coast.Samples.Count - 1];
            MotorSimulation.Inertia(m, first.Q, 0, out firstJ, out firstD);
            MotorSimulation.Inertia(m, last.Q, 0, out lastJ, out lastD);
            double e0 = 0.5 * firstJ * first.Speed * first.Speed, e1 = 0.5 * lastJ * last.Speed * last.Speed;
            check("unpowered frictionless simulation conserves kinetic energy", coast.Error == null && Math.Abs(e1 - e0) / e0 < 1e-7);
            m.Dynamics.Gravity = true; p.StallTorque = 0.5; p.Duration = 5; p.Flywheel = 0.002;
            MotorResult driven = MotorSimulation.Run(m, p, 0, 0, CancellationToken.None);
            double worst = 0;
            foreach (MotorSample s in driven.Samples)
            {
                DynamicsResult inv = Dynamics.Solve(m, m.Dynamics, s.Q, s.Speed, s.Acceleration);
                if (!inv.Valid) { worst = double.PositiveInfinity; break; }
                worst = Math.Max(worst, Math.Abs(inv.InputTorque + p.Flywheel * s.Acceleration - s.Torque));
            }
            check("simulated speed and acceleration reproduce motor torque", driven.Error == null && worst < 1e-8);
            string[] motorRows = MotorSimulation.Csv(driven).TrimEnd().Split('\n');
            check("simulation CSV contains all time samples and units in headings", motorRows.Length == driven.Samples.Count + 1 && motorRows[0] == "time_s,q_rad,speed_rad_s,acceleration_rad_s2,motor_torque_Nm");
            p.StallTorque = 3; p.Duration = 15; p.Step = 0.001; p.Flywheel = 0;
            MotorResult noFlywheel = MotorSimulation.Run(m, p, 0, 0, CancellationToken.None);
            p.Flywheel = 0.005;
            MotorResult withFlywheel = MotorSimulation.Run(m, p, 0, 0, CancellationToken.None);
            check("flywheel reduces speed fluctuation in the tested steady case (" + noFlywheel.Fluctuation + ", " + withFlywheel.Fluctuation + "; steady " + noFlywheel.Steady + ", " + withFlywheel.Steady + "; errors " + noFlywheel.Error + ", " + withFlywheel.Error + ")", noFlywheel.Error == null && withFlywheel.Error == null && noFlywheel.Steady && withFlywheel.Steady && withFlywheel.Fluctuation < noFlywheel.Fluctuation);
            check("motor simulation rejects mechanisms without full input rotation", MotorSimulation.Run(new Linkage { D = 100, R2 = 10, R3 = 20, R4 = 20 }, p, 0, 0, CancellationToken.None).Error != null);
            Linkage stiff = Sample(); stiff.Dynamics.Gravity = false;
            stiff.Dynamics.Crank.Mass = stiff.Dynamics.Coupler.Mass = stiff.Dynamics.Rocker.Mass = 0;
            MotorParameters largeStep = new MotorParameters { StallTorque = 1, NoLoadRpm = 120, Flywheel = 0.001, Friction = 1, Step = 0.01, Duration = 1 };
            check("unstable RK4 step is rejected", MotorSimulation.Run(stiff, largeStep, 0, 0, CancellationToken.None).Error == "Time step is too large for this simulation; reduce it.");
            m.Motor.Flywheel = 0.002; m.Motor.StallTorque = 0.5;
            check("motor settings survive design files and cloning", DesignStore.Parse(DesignStore.Serialize(m)).Clone().Motor.Flywheel == 0.002);
            bool cancelled = false;
            using (CancellationTokenSource cancel = new CancellationTokenSource())
            {
                cancel.Cancel();
                try { MotorSimulation.Run(m, p, 0, 0, cancel.Token); } catch (OperationCanceledException) { cancelled = true; }
            }
            check("simulation observes cancellation", cancelled);
            Linkage ui = Sample(); ui.Motor.Duration = 0.05;
            using (MotorForm form = new MotorForm(ui, null))
            {
                form.Show(); Application.DoEvents();
                System.Threading.Tasks.Task job = form.StartForTest();
                DateTime until = DateTime.UtcNow.AddSeconds(10);
                while (!job.IsCompleted && DateTime.UtcNow < until) { Application.DoEvents(); Thread.Sleep(5); }
                check("motor window completes a background run and displays its result", job.IsCompleted && !job.IsFaulted && form.ResultForTest != null && form.ResultForTest.Error == null && form.ResultForTest.Samples.Count > 1);
                form.Close();
            }
            using (MotorForm form = new MotorForm(m, null))
            {
                form.Show(); Application.DoEvents();
                System.Threading.Tasks.Task job = form.StartForTest(); form.Close();
                DateTime until = DateTime.UtcNow.AddSeconds(5);
                while (!job.IsCompleted && DateTime.UtcNow < until) { Application.DoEvents(); Thread.Sleep(5); }
                check("closing a running simulation cancels without a crash", job.IsCompleted && !job.IsFaulted);
            }
        }

        static void RequirementChecks(Action<string, bool> check)
        {
            PointF[] straight = new PointF[10];
            for (int i = 0; i < straight.Length; i++) straight[i] = new PointF(i, 0);
            check("straight-stroke check finds the full known line", Math.Abs(Requirements.LongestStroke(straight, 0, CancellationToken.None) - 9) < 1e-6);
            PointF[] shifted = new PointF[10];
            for (int i = 0; i < shifted.Length; i++) shifted[i] = new PointF(100000 + i, 100000 + 2 * i);
            check("straight-stroke check is invariant to translation", Math.Abs(Requirements.LongestStroke(shifted, 0, CancellationToken.None) - 9 * Math.Sqrt(5)) < 1e-6);
            check("disabled checks do not prevent an overall pass", Requirements.Overall(new[] { new RequirementRow { Enabled = true, Passed = true }, new RequirementRow { Enabled = false, Passed = null } }) == "Overall: PASS");
            check("an enabled unavailable check prevents an overall pass", Requirements.Overall(new[] { new RequirementRow { Enabled = true, Passed = null } }) == "Overall: NOT CHECKED");
            Linkage m = Sample(); m.TargetPath = PathSynthesis.Resample(PathSynthesis.CouplerCurve(m, 360), 64);
            m.Requirements.Stroke = false; m.Requirements.MinStroke = 72.5; m.Requirements.MaxRms = 0.01;
            Linkage restored = DesignStore.Parse(DesignStore.Serialize(m));
            check("requirement limits and target path survive file and clone", restored.Clone().Requirements.MinStroke == 72.5 && restored.TargetPath.Length == 64 && restored.TargetPath[7] == m.TargetPath[7]);
            List<RequirementRow> rows = Requirements.Check(restored, null, CancellationToken.None);
            RequirementRow path = rows.Find(r => r.Name == "Path RMS error"), speed = rows.Find(r => r.Name == "Speed fluctuation");
            check("a design is judged against its stored target (" + path.Value + ")", path.Passed == true);
            check("speed fluctuation is not checked before a steady simulation", speed.Passed == null);
            check("a regular fully rotating mechanism has no input toggle", Requirements.DeadPoints(m) == 0);
            check("a change-point mechanism has an analytic dead point", Requirements.DeadPoints(new Linkage { D = 100, R2 = 50, R3 = 100, R4 = 50 }) > 0);
            Linkage limited = new Linkage { D = 100, R2 = 75, R3 = 90, R4 = 70 };
            List<RequirementRow> limitedRows = Requirements.Check(limited, null, CancellationToken.None);
            RequirementRow limitedStroke = limitedRows.Find(r => r.Name == "Straight working stroke");
            RequirementRow limitedTransmission = limitedRows.Find(r => r.Name == "Minimum transmission angle");
            check("limited input checks its contiguous stroke and detects its toggle", limitedStroke.Passed.HasValue && limitedTransmission.Passed == false && limitedTransmission.Value == "0.000 deg");
            Linkage impossible = new Linkage { D = 100, R2 = 10, R3 = 20, R4 = 20 };
            List<RequirementRow> impossibleRows = Requirements.Check(impossible, null, CancellationToken.None);
            check("dead points are not checked when the mechanism cannot assemble", impossibleRows.Find(r => r.Name == "Dead points").Passed == null);
            Linkage change = new Linkage { D = 100, R2 = 50, R3 = 100, R4 = 50 };
            List<RequirementRow> changeRows = Requirements.Check(change, null, CancellationToken.None);
            check("geometric full rotation and change points are reported separately", changeRows.Find(r => r.Name == "Full crank rotation").Passed == true && changeRows.Find(r => r.Name == "Dead points").Passed == false);
            check("change-point mechanism still checks its sampled stroke", changeRows.Find(r => r.Name == "Straight working stroke").Passed.HasValue);
            PointF[] square = { new PointF(0, 0), new PointF(10, 0), new PointF(10, 10), new PointF(0, 10) };
            PointF[] shiftedSquare = { new PointF(0.3125f, 0), new PointF(10, 0), new PointF(10, 10), new PointF(0, 10), new PointF(0, 0) };
            double pathRms, pathMax;
            check("path matching refines a fractional sample phase", Requirements.MatchPath(square, shiftedSquare, out pathRms, out pathMax) && pathRms < 0.15);
            PointF[] nonuniform = new PointF[64];
            for (int i = 0; i < nonuniform.Length; i++)
            {
                double t = 4.0 * i * i / (64 * 64); int edge = (int)t; float v = (float)(10 * (t - edge));
                nonuniform[i] = edge == 0 ? new PointF(v, 0) : edge == 1 ? new PointF(10, v) : edge == 2 ? new PointF(10 - v, 10) : new PointF(0, 10 - v);
            }
            check("path matching handles nonuniform 64-point targets", Requirements.MatchPath(square, nonuniform, out pathRms, out pathMax) && pathRms < 0.2);
        }

        static double[] MassCoordinates(Linkage m, DynamicsParameters d, double q)
        {
            Pose p = m.Solve(q);
            LinkMass[] links = { d.Crank, d.Coupler, d.Rocker };
            double[] x = { 0, p.Ax, m.D }, y = { 0, p.Ay, 0 }, angle = { q, p.Theta3, p.Theta4 };
            double[] result = new double[8];
            for (int i = 0; i < 3; i++)
            {
                double wx, wy;
                m.ToWorld(x[i] + links[i].Distance * Math.Cos(angle[i] + links[i].Offset), y[i] + links[i].Distance * Math.Sin(angle[i] + links[i].Offset), out wx, out wy);
                result[2 * i] = wx / 1000; result[2 * i + 1] = wy / 1000;
            }
            double px, py; m.ToWorld(p.Px, p.Py, out px, out py);
            result[6] = px / 1000; result[7] = py / 1000;
            return result;
        }

        static double MechanicalEnergy(Linkage m, DynamicsParameters d, double q, double omega)
        {
            const double h = 1e-5;
            double[] c = MassCoordinates(m, d, q), a = MassCoordinates(m, d, q - h), b = MassCoordinates(m, d, q + h);
            double[] masses = { d.Crank.Mass, d.Coupler.Mass, d.Rocker.Mass, d.Payload };
            double energy = 0;
            for (int i = 0; i < 4; i++)
            {
                double vx = (b[2 * i] - a[2 * i]) * omega / (2 * h), vy = (b[2 * i + 1] - a[2 * i + 1]) * omega / (2 * h);
                energy += masses[i] * (0.5 * (vx * vx + vy * vy) + 9.80665 * c[2 * i + 1]);
            }
            Pose left = m.Solve(q - h), right = m.Solve(q + h);
            double w3 = Math.IEEERemainder(right.Theta3 - left.Theta3, 2 * Math.PI) * omega / (2 * h);
            double w4 = Math.IEEERemainder(right.Theta4 - left.Theta4, 2 * Math.PI) * omega / (2 * h);
            return energy + 0.5 * (d.Crank.Inertia * omega * omega + d.Coupler.Inertia * w3 * w3 + d.Rocker.Inertia * w4 * w4);
        }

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
            log.AppendLine("rocker range branch +1 " + full.OutMinDeg.ToString("F1") + ".." + full.OutMaxDeg.ToString("F1") + ", branch -1 " + s4.OutMinDeg.ToString("F1") + ".." + s4.OutMaxDeg.ToString("F1"));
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
            check("Freudenstein result meets all 3 pairs on the assembly they came from (branch +1)", met == 3 && branch == 1);

            // two pairs from one assembly and one from the other: same equations, but no single assembly meets all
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
            check("recovered design satisfies the requested constraints", r.Feasible && r.MinTransDeg >= options.MinTransmissionDeg && MotorSimulation.FullRotation(r.Model) && r.MaxError >= r.RmsError);
            check("search retains distinct candidates and convergence history", r.Candidates != null && r.Candidates.Count > 1 && r.Convergence != null && r.Convergence.Count > 0);
            using (PathForm form = new PathForm(known))
            {
                form.SelectShape("Ellipse"); form.ShowResult(r, true);
                bool populated = form.CandidateCount > 0;
                form.SelectShape("Teardrop");
                check("changing target clears old candidates and accepted design", populated && form.CandidateCount == 0 && form.Result == null && form.Target == null);
            }
            PathOptions repeatOptions = new PathOptions { Runs = 1, Generations = 40, Population = 32, Seed = 123 };
            PathResult first = PathSynthesis.Run(target, repeatOptions, null, CancellationToken.None);
            PathResult second = PathSynthesis.Run(target, repeatOptions, null, CancellationToken.None);
            check("fixed seed reproduces the same constrained design", first != null && second != null && DesignStore.Serialize(first.Model) == DesignStore.Serialize(second.Model) && first.RmsError == second.RmsError);
            PathOptions impossible = new PathOptions { Runs = 1, Generations = 40, Population = 32, MaxLinkRatio = 1 };
            PathResult closest = PathSynthesis.Run(target, impossible, null, CancellationToken.None);
            check("an impossible ratio returns a marked violating candidate", closest != null && !closest.Feasible && closest.Violations.Contains("Link length ratio"));
            Linkage limited = new Linkage { D = 100, R2 = 75, R3 = 90, R4 = 70, P = 60, Delta = 0.35 };
            // Find the range boundaries independently with the production position solver, then trace both directions.
            double leftOutside = 0, leftInside = 0, rightInside = 0, rightOutside = 0;
            for (int i = 0; i < 360; i++)
            {
                double a = i * Math.PI / 180, b = (i + 1) * Math.PI / 180;
                if (!limited.Solve(a).Valid && limited.Solve(b).Valid) { leftOutside = a; leftInside = b; }
                if (limited.Solve(a).Valid && !limited.Solve(b).Valid) { rightInside = a; rightOutside = b; }
            }
            // This example's valid interval crosses zero; unwrap its right boundary after the left one.
            if (rightInside < leftInside) { rightInside += 2 * Math.PI; rightOutside += 2 * Math.PI; }
            for (int i = 0; i < 35; i++)
            {
                double mid = (leftOutside + leftInside) / 2; if (limited.Solve(mid).Valid) leftInside = mid; else leftOutside = mid;
                mid = (rightInside + rightOutside) / 2; if (limited.Solve(mid).Valid) rightInside = mid; else rightOutside = mid;
            }
            List<PointF> arc = new List<PointF>();
            for (int i = 0; i < 300; i++)
            {
                Pose pose = limited.Solve(leftInside + (rightInside - leftInside) * i / 299);
                arc.Add(new PointF((float)pose.Px, (float)pose.Py));
            }
            for (int i = 298; i > 0; i--) arc.Add(arc[i]);
            PathResult partial = PathSynthesis.EvaluateShapeForTest(limited, PathSynthesis.Resample(arc, PathSynthesis.Samples), new PathOptions { RequireFullRotation = false, MinTransmissionDeg = 0 });
            // The fitted curve uses only 120 samples, so this is an approximate comparison.
            check("limited-input fitting includes the actual travel endpoints (" + (partial == null ? "null" : partial.RelativeError + ", min=" + partial.MinTransDeg) + ")", partial != null && partial.RelativeError < 0.02 && partial.MinTransDeg == 0);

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

        /// <summary>The feeder designs of the Examples menu are what the program computes: A is the Hoeken linkage at the scale that first reaches the
        /// stroke, B and C are reproduced by rerunning the seeded synthesis to the feeder target.</summary>
        static void CaseStudyExamples(StringBuilder log, Action<string, bool> check)
        {
            double scale; Linkage a = CaseStudy.FirstDesign(out scale, System.Threading.CancellationToken.None);
            double stroke = CaseStudy.Stroke(a, System.Threading.CancellationToken.None);
            log.AppendLine("  feeder A: scale " + scale + ", stroke " + stroke + " mm");
            check("feeder A is the Hoeken linkage at the smallest scale (0.01 steps) that reaches the stroke",
                scale == CaseStudy.ScaleA && stroke >= CaseStudy.StrokeMm && CaseStudy.Stroke(CaseStudy.Scaled(CaseStudy.Hoeken(), scale - 0.01), System.Threading.CancellationToken.None) < CaseStudy.StrokeMm &&
                DesignStore.Serialize(a) == DesignStore.Serialize(CaseStudy.DesignA()));
            foreach (bool constrained in new[] { false, true })
            {
                PathResult r = CaseStudy.Synthesize(constrained ? CaseStudy.OptionsC(CaseStudy.Seed) : CaseStudy.OptionsB(CaseStudy.Seed), System.Threading.CancellationToken.None);
                Linkage stored = constrained ? CaseStudy.DesignC() : CaseStudy.DesignB();
                bool same = r != null && r.Feasible;
                if (same)
                {
                    Linkage m = r.Model;
                    double[] x = { m.D, m.R2, m.R3, m.R4, m.P, m.Delta, m.Ox, m.Oy, m.Phi }, y = { stored.D, stored.R2, stored.R3, stored.R4, stored.P, stored.Delta, stored.Ox, stored.Oy, stored.Phi };
                    for (int i = 0; i < x.Length; i++) same &= Math.Abs(x[i] - y[i]) <= 1e-9 * Math.Max(1, Math.Abs(y[i]));
                    same &= m.Branch == stored.Branch;
                }
                check("feeder " + (constrained ? "C" : "B") + " of the Examples menu is reproduced by the seeded synthesis", same);
            }
            Linkage c = CaseStudy.DesignC();
            check("the feeder examples carry the loads, the motor and the requirements of the task",
                c.Dynamics.Payload == CaseStudy.PayloadKg && c.Motor.Flywheel == CaseStudy.Flywheel && c.Requirements.Stroke && c.Requirements.MinStroke == CaseStudy.StrokeMm &&
                c.TargetPath != null && DesignStore.ExampleKeys().ContainsKey("Feeder C: constrained path synthesis"));
        }

        /// <summary>Known answers for --export (cycle rows in the drawing plane, a turned and moved frame).</summary>
        static void ExportChecks(StringBuilder log, Action<string, bool> check)
        {
            // parallelogram: the coupler translates, so theta4 = theta2 and omega3 = alpha3 = 0 in every position
            bool parallel = true;
            foreach (double deg in new[] { 20.0, 100, 200, 290 })
            {
                double q = deg * Math.PI / 180;
                Linkage par = new Linkage { D = 100, R2 = 50, R3 = 100, R4 = 50, P = 50, Delta = 0.9, Branch = Math.Sin(q) > 0 ? -1 : 1, Ox = 7, Oy = -3, Phi = 0.3 };
                double[] row = Export.Row(par, q, 6);
                parallel &= row != null && Math.Abs(Math.IEEERemainder(row[2] - row[0], 2 * Math.PI)) < 1e-12 && Math.Abs(row[20]) < 1e-9 && Math.Abs(row[23]) < 1e-9;
            }
            check("export: parallelogram rows have theta4 = theta2 and omega3 = alpha3 = 0", parallel);

            // static torque by virtual work: massless parallelogram, payload m at P, gravity, crank at rest: T = m g r2 cos(theta2 + ground angle)
            bool statics = true;
            foreach (double deg in new[] { 20.0, 100, 200, 290 })
            {
                double q = deg * Math.PI / 180;
                Linkage par = new Linkage { D = 100, R2 = 50, R3 = 100, R4 = 50, P = 50, Delta = 0.9, Branch = Math.Sin(q) > 0 ? -1 : 1, Phi = 0.3 };
                DynamicsParameters d = DynamicsParameters.Defaults(par);
                foreach (LinkMass l in new[] { d.Crank, d.Coupler, d.Rocker }) { l.Auto = false; l.Mass = 0; l.Inertia = 0; }
                d.Payload = 2; d.Gravity = true; d.Rpm = 0; par.Dynamics = d;
                double[] row = Export.Row(par, q, 0);
                double expected = 2 * 9.80665 * 0.05 * Math.Cos(q + 0.3);
                statics &= row != null && Math.Abs(row[50] - expected) < 1e-9;
            }
            check("export: static input torque of a payload on a massless parallelogram = m g r2 cos(theta2) (virtual work)", statics);

            // Newton: without gravity and loads, the shaking force is minus the sum of mass times acceleration of the centres of mass and the payload
            Linkage c = CaseStudy.DesignC(); c.Phi = 0.4; c.Ox = 12;
            c.Dynamics.Gravity = false; c.Dynamics.ForceX = c.Dynamics.ForceY = 0; c.Dynamics.LoadTorque = 0;
            double worst = 0, scale = 0;
            for (int i = 0; i < 360; i += 15)
            {
                double[] row = Export.Row(c, i * Math.PI / 180, 2 * Math.PI);
                if (row == null) { worst = double.NaN; break; }
                double[] mass = { c.Dynamics.Crank.Mass, c.Dynamics.Coupler.Mass, c.Dynamics.Rocker.Mass };
                double sx = c.Dynamics.Payload * row[33], sy = c.Dynamics.Payload * row[34];
                for (int k = 0; k < 3; k++) { sx += mass[k] * row[35 + 2 * k]; sy += mass[k] * row[36 + 2 * k]; }
                worst = Math.Max(worst, Math.Max(Math.Abs(row[51] + sx / 1000), Math.Abs(row[52] + sy / 1000)));
                scale = Math.Max(scale, Math.Abs(sx / 1000) + Math.Abs(sy / 1000));
            }
            log.AppendLine("  Newton check of the exported shaking force: worst residual " + worst + " N of " + scale + " N");
            check("export: shaking force = -(sum of m a of the centres of mass and the payload) (turned and moved frame)", worst <= 1e-9 * Math.Max(1, scale));

            Linkage design = CaseStudy.DesignC();
            string[] lines = Export.Cycle(design, 360).TrimEnd('\n').Split('\n');
            bool columns = lines.Length == 362 && lines[0] == Export.CycleHeader;
            foreach (string line in lines) columns &= line.Split(',').Length == Export.CycleColumns;
            string[] cells = lines[91].Split(',');
            DynamicsResult f90 = Dynamics.Solve(design, design.Dynamics, Math.PI / 2, design.Dynamics.Rpm * 2 * Math.PI / 60);
            columns &= cells[0] == "90" && cells[cells.Length - 1] == "ok" && double.Parse(cells[1 + 42], CultureInfo.InvariantCulture) == f90.O2X &&
                double.Parse(cells[1 + 50], CultureInfo.InvariantCulture) == f90.InputTorque;
            check("export: cycle.csv has a header with units, 361 rows of equal width and the forces of the inverse dynamics", columns);

            string folder = Path.Combine(Path.GetTempPath(), "FourBarExportTest");
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "feeder C.fbar");
            DesignStore.Save(file, design);
            int code = Export.Run(file, Path.Combine(folder, "out"));
            string outDir = Path.Combine(folder, "out");
            bool files = code == 0 && File.Exists(Path.Combine(outDir, "cycle.csv")) && File.Exists(Path.Combine(outDir, "sim.csv")) && File.Exists(Path.Combine(outDir, "params.json"));
            check("export: --export writes cycle.csv, sim.csv and params.json", files);
            if (files)
            {
                string[] sim = File.ReadAllText(Path.Combine(outDir, "sim.csv")).TrimEnd('\n').Split('\n');
                int expected = (int)Math.Round(design.Motor.Duration / design.Motor.Step) + 1;
                string[] first = sim.Length > 1 ? sim[1].Split(',') : new string[0];
                log.AppendLine("  sim.csv: " + (sim.Length - 1) + " samples (expected " + expected + ")");
                check("export: sim.csv has one row per time step from rest, starting at the stall torque",
                    sim.Length - 1 == expected && first.Length == 5 && double.Parse(first[0], CultureInfo.InvariantCulture) == 0 &&
                    double.Parse(first[4], CultureInfo.InvariantCulture) == design.Motor.StallTorque);
                bool json;
                try
                {
                    using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(outDir, "params.json"))))
                    {
                        JsonElement g = doc.RootElement.GetProperty("geometry"), mo = doc.RootElement.GetProperty("motor");
                        json = g.GetProperty("ground_mm").GetDouble() == design.D && g.GetProperty("crank_mm").GetDouble() == design.R2 &&
                            g.GetProperty("coupler_mm").GetDouble() == design.R3 && g.GetProperty("rocker_mm").GetDouble() == design.R4 &&
                            g.GetProperty("coupler_point_angle_from_AB_rad").GetDouble() == design.Delta && g.GetProperty("branch").GetInt32() == design.Branch &&
                            g.GetProperty("ground_angle_rad").GetDouble() == design.Phi && mo.GetProperty("flywheel_kg_m2").GetDouble() == design.Motor.Flywheel &&
                            doc.RootElement.GetProperty("dynamics").GetProperty("payload_at_P_kg").GetDouble() == design.Dynamics.Payload &&
                            doc.RootElement.GetProperty("conventions").EnumerateObject().Any();
                    }
                }
                catch (Exception e) when (e is JsonException || e is KeyNotFoundException || e is InvalidOperationException) { json = false; }
                check("export: params.json parses and gives back the exact parameters of the design", json);
            }
            Directory.Delete(folder, true);
        }

        /// <summary>A full --bench run.</summary>
        static void BenchChecks(StringBuilder log, Action<string, bool> check)
        {
            // --bench: every file, analytic and hand-derived rows pass, every textbook row passes or carries a note that explains it
            string bench = Path.Combine(Path.GetTempPath(), "FourBarBenchTest");
            if (Directory.Exists(bench)) Directory.Delete(bench, true);
            int benchCode = Benchmarks.Run(bench);
            string[] names = { "benchmarks.csv", "convergence.csv", "seeds.csv", "feeder.csv", "verification.csv", "target.csv",
                "design_A.json", "design_B.json", "design_C.json", "path_C.csv", "angle_C.csv", "speed_C.csv" };
            bool all = benchCode == 0;
            foreach (string n in names) all &= File.Exists(Path.Combine(bench, n));
            check("bench: --bench writes every result file", all);
            List<Benchmarks.Row> rows = Benchmarks.Cases(File.ReadAllText(Benchmarks.TextbookFile()));
            int analytic = rows.Count(r => r.Analytic), textbook = rows.Count(r => !r.Analytic && r.Verdict != null && !r.Verdict.StartsWith("COMPUTED"));
            int analyticPass = rows.Count(r => r.Analytic && r.Verdict == "PASS");
            int textbookOk = rows.Count(r => !r.Analytic && !r.Verdict.StartsWith("COMPUTED") && (r.Verdict == "PASS" || r.Source.Contains("; note: ")));
            log.AppendLine("  bench: " + analyticPass + " of " + analytic + " analytic and hand-derived rows pass; " +
                rows.Count(r => !r.Analytic && r.Verdict == "PASS") + " of " + textbook + " textbook rows pass");
            check("bench: every analytic and hand-derived row passes", analytic > 100 && analyticPass == analytic);
            check("bench: every textbook row (Norton) passes or carries its explanation", textbook >= 30 && textbookOk == textbook);
            if (all)
            {
                string verification = File.ReadAllText(Path.Combine(bench, "verification.csv"));
                check("bench: the 13 checks of the verification window run on design C and pass", verification.Contains("all checks PASS") &&
                    verification.TrimEnd('\n').Split('\n').Length == 15);
                check("bench: every result file starts with a header line", names.Where(n => n.EndsWith(".csv")).All(n => File.ReadLines(Path.Combine(bench, n)).First().Contains(",")));
            }
            Directory.Delete(bench, true);
        }

        static bool Refused(string text)
        {
            try { DesignStore.Parse(text); return false; }
            catch (FormatException) { return true; }
        }

        static void Report(StringBuilder log, Action<string, bool> check)
        {
            ReportData data = ReportData.Build(Sample(), "self test", 0.6, null, null, System.Threading.CancellationToken.None);
            check("the report data holds the requirement table, the curves and the verification",
                data.Requirements != null && data.Requirements.Count > 0 && data.Metrics != null && data.Verification != null && data.Verification.Rows.Count == 13);
            for (int p = 0; p < ReportPrinter.PageCount; p++)
                using (Bitmap page = ReportPrinter.Render(data, p, 1))
                {
                    int top = Ink(page, 60, 400), bottom = Ink(page, 700, 1100), above = Ink(page, 0, 55), below = Ink(page, 1115, page.Height), sides = InkColumns(page, 0, 55) + InkColumns(page, page.Width - 55, page.Width);
                    log.AppendLine("report page " + (p + 1) + ": dark pixels upper part " + top + ", lower part " + bottom + ", in the margins " + (above + below + sides));
                    check("report page " + (p + 1) + " has content in the upper and the lower part and nothing in the margins", top > 400 && bottom > 150 && above + below + sides == 0);
                }
        }

        static int InkColumns(Bitmap page, int fromX, int toX)
        {
            int n = 0;
            for (int x = fromX; x < toX; x++)
                for (int y = 0; y < page.Height; y++)
                    if (page.GetPixel(x, y).GetBrightness() < 0.9f) n++;
            return n;
        }

        static int Ink(Bitmap page, int fromY, int toY)
        {
            int n = 0;
            for (int y = fromY; y < toY; y++)
                for (int x = 0; x < page.Width; x++)
                    if (page.GetPixel(x, y).GetBrightness() < 0.9f) n++;
            return n;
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

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>Self test of the verification: every row passes on correct code and the matching rows fail when an error is injected
    /// into one of the routines the verification calls (the injection exists only here; the program has no such switch).</summary>
    static class VerificationTest
    {
        static Linkage Design(int kind)
        {
            Linkage m = kind == 0 ? new Linkage { D = 100, R2 = 40, R3 = 90, R4 = 70 } : new Linkage { D = 80, R2 = 40, R3 = 100, R4 = 100, P = 200, Delta = 0 };
            m.Phi = 0.3 * kind;
            DynamicsParameters d = m.Dynamics;
            d.Crank.Mass = 0.7; d.Coupler.Mass = 1.2; d.Rocker.Mass = 0.9;
            d.Crank.Auto = d.Coupler.Auto = d.Rocker.Auto = false;
            d.Crank.Offset = 0.2; d.Coupler.Offset = -0.3; d.Rocker.Offset = 0.1;
            d.Crank.Distance = m.R2 * 0.45; d.Coupler.Distance = m.R3 * 0.55; d.Rocker.Distance = m.R4 * 0.4;
            d.Crank.Inertia = 0.7 * Math.Pow(m.R2 / 1000, 2) / 12; d.Coupler.Inertia = 1.2 * Math.Pow(m.R3 / 1000, 2) / 12; d.Rocker.Inertia = 0.9 * Math.Pow(m.R4 / 1000, 2) / 12;
            d.Payload = 0.4; d.ForceX = 7; d.ForceY = -11; d.LoadTorque = 0.15; d.Rpm = 90; d.Gravity = true;
            if (kind == 1) { d.WindowEnabled = true; d.WindowStartDeg = 30; d.WindowEndDeg = 200; }
            m.Motor.StallTorque = 2; m.Motor.NoLoadRpm = 300; m.Motor.Flywheel = 0.004; m.Motor.Friction = 0.01; m.Motor.Step = kind == 0 ? 0.001 : 0.00005; m.Motor.Duration = kind == 0 ? 3 : 1;
            return m;
        }

        static VerificationRow Find(VerificationResult r, string name) { return r.Rows.Find(x => x.Name == name); }
        static bool Fails(VerificationResult r, params string[] names)
        {
            foreach (string n in names) { VerificationRow row = Find(r, n); if (row == null || row.Passed != false) return false; }
            return true;
        }

        sealed class Fault
        {
            public string Name; public VerificationSources Sources; public string[] MustFail;
        }

        static VerificationSources Pose(Func<Pose, Pose> change) { return new VerificationSources { Pose = (m, q) => change(m.Solve(q)) }; }
        static VerificationSources Solve(Func<DynamicsResult, DynamicsResult> change) { return new VerificationSources { Solve = (m, d, q, w, a) => change(Dynamics.Solve(m, d, q, w, a)) }; }
        static VerificationSources Simulate(Action<MotorParameters, MotorResult> change)
        {
            return new VerificationSources { Simulate = (m, p, q, w, c) => { MotorResult r = MotorSimulation.Run(m, p, q, w, c); change(p, r); return r; } };
        }

        const string Loop = "Loop closure and link lengths", Omega = "Angular velocity ratios", Alpha = "Angular acceleration ratios",
            VelP = "Velocity of point P", AccP = "Acceleration of point P", Steady = "Joint forces and input torque (constant speed)",
            Accel = "Joint forces and input torque (crank accelerating)", Power = "Power balance", ShakeF = "Shaking force", ShakeM = "Shaking moment about O2",
            Static = "Static input torque", Energy = "Time simulation: energy conservation", Torque = "Time simulation: motor torque from inverse dynamics";

        public static void Run(StringBuilder log, Action<string, bool> check)
        {
            Stopwatch clock = Stopwatch.StartNew();
            string[] all = { Loop, Omega, Alpha, VelP, AccP, Steady, Accel, Power, ShakeF, ShakeM, Static, Energy, Torque };
            for (int kind = 0; kind < 2; kind++)
            {
                VerificationResult r = Verification.Run(Design(kind), null, CancellationToken.None);
                bool every = r.Rows.Count == all.Length;
                foreach (string name in all) { VerificationRow row = Find(r, name); every &= row != null && row.Passed == true; }
                foreach (VerificationRow row in r.Rows)
                    log.AppendLine("   design " + kind + ": " + row.Name + " | " + (row.Passed.HasValue ? row.Passed.Value ? "PASS" : "FAIL" : "NOT RUN " + row.Reason) + " | worst " + row.Component + " A=" + row.A + " B=" + row.B + " residual=" + row.Residual + " tolerance=" + row.Tolerance + " at " + row.AngleDeg + " (" + row.Positions + " evaluated, " + row.Skipped + " skipped)");
                check(kind == 0 ? "verification: all 13 checks pass on a design with masses, payload, loads, flywheel and friction"
                    : "verification: all 13 checks pass on the Hoeken design with a rotated frame and a load window", every);
                VerificationRow first = Find(r, Loop), sim = Find(r, Torque);
                check(kind == 0 ? "verification: every crank position is evaluated and none skipped" : "verification: the simulation row includes flywheel and viscous friction torque",
                    kind == 0 ? first.Positions == 360 && first.Skipped == 0 : sim.Passed == true && Design(1).Motor.Flywheel > 0 && Design(1).Motor.Friction > 0);
                check(kind == 0 ? "verification: the overall verdict reads all checks PASS" : "verification: every row of the table shows residual, tolerance and unit", kind == 0 ? r.Overall() == "Verification: all checks PASS" : r.Rows.TrueForAll(x => x.Cells().Length == 7 && x.Residual < x.Tolerance && (x.Unit == "" ? x.Name == Omega || x.Name == Alpha : x.Cells()[2].EndsWith(" " + x.Unit))));
            }

            // deliberate errors in one routine at a time: the rows that depend on it must fail
            Linkage design = Design(0);
            List<Fault> faults = new List<Fault>
            {
                new Fault { Name = "joint B is displaced by 1e-5 mm", Sources = Pose(p => { p.Bx += 1e-5; return p; }), MustFail = new[] { Loop } },
                new Fault { Name = "omega3 is 0.01 % too large", Sources = Pose(p => { p.Omega3 *= 1.0001; return p; }), MustFail = new[] { Omega } },
                new Fault { Name = "alpha4 has an offset of 0.001", Sources = Pose(p => { p.Alpha4 += 0.001; return p; }), MustFail = new[] { Alpha } },
                new Fault { Name = "the x velocity of P is 0.01 % too large", Sources = Pose(p => { p.VPx *= 1.0001; return p; }), MustFail = new[] { VelP } },
                new Fault { Name = "the y acceleration of P has an offset of 0.001", Sources = Pose(p => { p.APy += 0.001; return p; }), MustFail = new[] { AccP } },
                new Fault { Name = "input torque is 0.01 % too large", Sources = Solve(r => { r.InputTorque *= 1.0001; return r; }), MustFail = new[] { Steady, Accel, Power, Static, Torque } },
                new Fault { Name = "force at B has an offset of 0.001 N", Sources = Solve(r => { r.BX += 0.001; return r; }), MustFail = new[] { Steady, Accel } },
                new Fault { Name = "shaking force has an offset of 0.001 N", Sources = Solve(r => { r.ShakingX += 0.001; return r; }), MustFail = new[] { ShakeF, Steady } },
                new Fault { Name = "shaking moment has an offset of 1e-4 N·m", Sources = Solve(r => { r.ShakingMoment += 1e-4; return r; }), MustFail = new[] { ShakeM, Steady } },
                new Fault { Name = "the payload is ignored", Sources = new VerificationSources { Solve = (m, d, q, w, a) => { DynamicsParameters c = d.Clone(); c.Payload = 0; return Dynamics.Solve(m, c, q, w, a); } }, MustFail = new[] { Steady, Power, ShakeF, Static } },
                new Fault { Name = "gravity is ignored", Sources = new VerificationSources { Solve = (m, d, q, w, a) => { DynamicsParameters c = d.Clone(); c.Gravity = false; return Dynamics.Solve(m, c, q, w, a); } }, MustFail = new[] { Steady, Power, ShakeF, Static } },
                new Fault { Name = "the flywheel torque is forgotten", Sources = Simulate((p, r) => { for (int i = 0; i < r.Samples.Count; i++) { MotorSample s = r.Samples[i]; s.Torque -= p.Flywheel * s.Acceleration; r.Samples[i] = s; } }), MustFail = new[] { Torque } },
                new Fault { Name = "the viscous friction torque is forgotten", Sources = Simulate((p, r) => { for (int i = 0; i < r.Samples.Count; i++) { MotorSample s = r.Samples[i]; s.Torque -= p.Friction * s.Speed; r.Samples[i] = s; } }), MustFail = new[] { Torque } },
                new Fault { Name = "the speed gains 0.1 % energy during the free motion", Sources = Simulate((p, r) => { if (p.StallTorque == 0) for (int i = 0; i < r.Samples.Count; i++) { MotorSample s = r.Samples[i]; s.Speed *= 1 + 0.001 * i / r.Samples.Count; r.Samples[i] = s; } }), MustFail = new[] { Energy } },
            };
            foreach (Fault f in faults)
            {
                VerificationResult r = Verification.Run(design, f.Sources, CancellationToken.None, null, 72);
                bool detected = Fails(r, f.MustFail);
                string got = "";
                foreach (VerificationRow row in r.Rows) if (row.Passed == false) got += row.Name + "; ";
                log.AppendLine("   injected: " + f.Name + " -> fails: " + got);
                check("verification detects an injected error: " + f.Name, detected && r.Overall() == "Verification: FAIL");
            }
            VerificationResult clean = Verification.Run(design, null, CancellationToken.None, null, 72);
            check("verification with fewer positions passes the same design", clean.Overall() == "Verification: all checks PASS");

            // checks that cannot run say why
            Linkage rocker = new Linkage { D = 100, R2 = 60, R3 = 45, R4 = 45 };
            VerificationResult limited = Verification.Run(rocker, null, CancellationToken.None);
            foreach (VerificationRow row in limited.Rows)
                log.AppendLine("   limited crank: " + row.Name + " | " + (row.Passed.HasValue ? row.Passed.Value ? "PASS" : "FAIL" : "NOT RUN " + row.Reason) + " | worst " + row.Component + " A=" + row.A + " B=" + row.B + " residual=" + row.Residual + " tolerance=" + row.Tolerance + " at " + row.AngleDeg + " (" + row.Positions + " evaluated, " + row.Skipped + " skipped)");
            VerificationRow simRow = Find(limited, Energy);
            check("a design whose crank cannot turn fully: the simulation checks say why they did not run", simRow.Passed == null && !string.IsNullOrEmpty(simRow.Reason) && Find(limited, Torque).Passed == null
                && limited.Rows.TrueForAll(x => x.Passed != false) && Find(limited, Loop).Skipped > 0 && limited.Overall() == "Verification: some checks could not run");
            VerificationResult none = Verification.Run(new Linkage { D = 100, R2 = 10, R3 = 20, R4 = 20 }, null, CancellationToken.None);
            check("a design that cannot be assembled: every check says so instead of passing", none.Rows.Count == all.Length && none.Rows.TrueForAll(x => x.Passed == null && !string.IsNullOrEmpty(x.Reason)));
            Linkage still = Design(0); still.Dynamics.Rpm = 0;
            VerificationResult substituted = Verification.Run(still, null, CancellationToken.None, null, 72);
            check("a design speed of 0 rpm is checked at 60 rpm and says so", substituted.SpeedSubstituted && substituted.SpeedRpm == 60 && substituted.Overall() == "Verification: all checks PASS");
            bool cancelled = false;
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                source.Cancel();
                try { Verification.Run(design, null, source.Token); } catch (OperationCanceledException) { cancelled = true; }
            }
            check("verification observes cancellation", cancelled);

            // the window
            Linkage ui = Design(0); ui.Motor.Duration = 0.2;
            using (VerificationForm form = new VerificationForm(ui))
            {
                form.Show(); Application.DoEvents();
                Task job = form.RunAsync();
                DateTime until = DateTime.UtcNow.AddSeconds(120);
                while (!job.IsCompleted && DateTime.UtcNow < until) { Application.DoEvents(); Thread.Sleep(5); }
                check("verification window runs in the background and lists every check", job.IsCompleted && !job.IsFaulted && form.RowCount == all.Length && form.ResultForTest != null && form.ResultForTest.Overall() == "Verification: all checks PASS");
                form.Close();
            }
            using (VerificationForm form = new VerificationForm(Design(0)))
            {
                form.Show(); Application.DoEvents();
                Task job = form.RunAsync(); form.Close();
                DateTime until = DateTime.UtcNow.AddSeconds(60);
                while (!job.IsCompleted && DateTime.UtcNow < until) { Application.DoEvents(); Thread.Sleep(5); }
                check("closing the verification window while it computes does not crash", job.IsCompleted && !job.IsFaulted);
            }
            log.AppendLine("   verification section took " + clock.Elapsed.TotalSeconds.ToString("F1") + " s");
        }
    }
}

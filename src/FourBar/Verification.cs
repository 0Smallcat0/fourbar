using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

namespace FourBar
{
    /// <summary>One line of the verification table: a quantity computed by the program, the same quantity from a second method
    /// that shares no code with it, and the residual between the two over many crank angles (the worst one is shown).</summary>
    public sealed class VerificationRow
    {
        public string Name, Method, Basis;          // English texts, translated when shown
        public string Reason;                       // English text: why the check could not run
        public bool? Passed;                        // null: not run
        public string Component, Unit;              // quantity of the worst case
        public double A, B, Residual, Tolerance, AngleDeg;
        public int Positions, Skipped;
        public bool AtTime;                         // the worst case is given as a time (time simulation) instead of a crank angle
        public double RelativeTolerance;

        public string[] Cells()
        {
            if (!Passed.HasValue)
                return new[] { Loc.T(Name), Loc.T(Method), "—", "—", "—", Loc.T("NOT CHECKED"), Loc.T(Reason ?? "Not run") };
            string unit = string.IsNullOrEmpty(Unit) ? "" : " " + Unit;
            return new[]
            {
                Loc.T(Name), Loc.T(Method),
                Number(A) + unit, Number(B) + unit,
                Residual.ToString("0.0e+00", CultureInfo.InvariantCulture) + " / " + Tolerance.ToString("0.0e+00", CultureInfo.InvariantCulture) + unit,
                Loc.T(Passed.Value ? "PASS" : "FAIL"),
                AtTime ? Loc.F("{0}: t = {1:F3} s; {2} samples, {3} skipped", Loc.T(Component), AngleDeg, Positions, Skipped)
                    : Loc.F("{0}: crank angle = {1:F0} deg; {2} positions, {3} skipped", Loc.T(Component), AngleDeg, Positions, Skipped)
            };
        }

        public static string Number(double v) { return v.ToString("G8", CultureInfo.InvariantCulture); }
    }

    /// <summary>The routines the verification calls. The self test replaces one of them with a deliberately wrong version to show that
    /// the check which depends on it fails; the window always uses the program's own routines.</summary>
    public sealed class VerificationSources
    {
        public Func<Linkage, double, Pose> Pose = (m, q) => m.Solve(q);
        public Func<Linkage, DynamicsParameters, double, double, double, DynamicsResult> Solve = (m, d, q, w, a) => Dynamics.Solve(m, d, q, w, a);
        public Func<Linkage, MotorParameters, double, double, CancellationToken, MotorResult> Simulate = (m, p, q, w, c) => MotorSimulation.Run(m, p, q, w, c);
    }

    public sealed class VerificationResult
    {
        public readonly List<VerificationRow> Rows = new List<VerificationRow>();
        public double SpeedRpm;
        public bool SpeedSubstituted;
        public string Overall()
        {
            bool failed = false, notRun = false;
            foreach (VerificationRow r in Rows) { if (!r.Passed.HasValue) notRun = true; else if (!r.Passed.Value) failed = true; }
            return failed ? "Verification: FAIL" : notRun ? "Verification: some checks could not run" : "Verification: all checks PASS";
        }
    }

    /// <summary>
    /// Independent checks of the kinematics and the dynamics of the CURRENT design. Every check compares the program's result with a
    /// second result that is computed differently: loop closure and link lengths from the geometry alone; velocities, accelerations,
    /// energy, momentum and virtual work from five-point finite differences of positions; the joint forces from a separately coded
    /// two-link-group (dyad) solution with moment equations about the joints (no 9x9 matrix).
    /// Finite differences use a step of 0.004 rad of crank angle: their truncation error is below 1e-8 of the quantity, far below the
    /// tolerances, which are 1e-6 of the largest value found in the cycle (1e-9 mm for positions) unless a row says otherwise.
    /// </summary>
    public static class Verification
    {
        const double G = 9.80665, Step = 0.004;
        const int Count = 360;
        // indices of the state vector (SI: m, rad)
        const int Cx = 0, Px = 6, Th = 8, Ax = 11, Bx = 13, StateSize = 15;

        sealed class Sample { public double Angle, A, B, Floor; public string Component, Unit; }

        sealed class Collector
        {
            public readonly string Name, Method, Basis; readonly double rel;
            readonly List<Sample> samples = new List<Sample>(); public int Skipped; readonly HashSet<double> angles = new HashSet<double>();
            public Collector(string name, string method, string basis, double relativeTolerance) { Name = name; Method = method; Basis = basis; rel = relativeTolerance; }
            public void Add(double angle, string component, string unit, double a, double b, double floor)
            { samples.Add(new Sample { Angle = angle, Component = component, Unit = unit, A = a, B = b, Floor = floor }); angles.Add(angle); }

            public VerificationRow Finish(string emptyReason)
            {
                VerificationRow row = new VerificationRow { Name = Name, Method = Method, Basis = Basis, RelativeTolerance = rel, Skipped = Skipped, Positions = angles.Count };
                if (samples.Count == 0) { row.Reason = emptyReason; return row; }
                Dictionary<string, double> scale = new Dictionary<string, double>();
                foreach (Sample s in samples)
                {
                    double v = Math.Max(Math.Abs(s.A), Math.Abs(s.B)); double old;
                    if (!scale.TryGetValue(s.Component, out old)) old = s.Floor;
                    if (v > old && double.IsFinite(v)) old = v;
                    scale[s.Component] = old;
                }
                double worstRatio = -1; Sample worst = null; double worstTol = 0; bool pass = true;
                foreach (Sample s in samples)
                {
                    double tol = rel * scale[s.Component], residual = Math.Abs(s.A - s.B), ratio = double.IsFinite(residual) ? residual / tol : double.PositiveInfinity;
                    if (!(ratio <= 1)) pass = false;
                    if (ratio > worstRatio) { worstRatio = ratio; worst = s; worstTol = tol; }
                }
                row.Passed = pass; row.A = worst.A; row.B = worst.B; row.Residual = Math.Abs(worst.A - worst.B); row.Tolerance = worstTol;
                row.AngleDeg = worst.Angle; row.Component = worst.Component; row.Unit = worst.Unit;
                return row;
            }
        }

        static void Rotate(double phi, double x, double y, out double wx, out double wy)
        { wx = Math.Cos(phi) * x - Math.Sin(phi) * y; wy = Math.Sin(phi) * x + Math.Cos(phi) * y; }

        /// <summary>The state of the mechanism at crank angle q, in SI units and in the world frame: centres of mass, P, link angles, joints A and B.</summary>
        sealed class Probe
        {
            readonly VerificationSources src; readonly Linkage m; readonly DynamicsParameters d;
            readonly double q0, omega, alpha, h, ref3, ref4;
            readonly Dictionary<int, double[]> cache = new Dictionary<int, double[]>();
            public bool Failed;

            public Probe(VerificationSources src, Linkage m, DynamicsParameters d, double q0, double omega, double alpha, double h, Pose p0)
            { this.src = src; this.m = m; this.d = d; this.q0 = q0; this.omega = omega; this.alpha = alpha; this.h = h; ref3 = p0.Theta3; ref4 = p0.Theta4; }

            public double Step { get { return h; } }

            public double[] S(int k)
            {
                double[] s;
                if (cache.TryGetValue(k, out s)) return s;
                double t = k * h, q = q0 + omega * t + 0.5 * alpha * t * t;
                Pose p = src.Pose(m, q);
                if (!p.Valid || !double.IsFinite(p.Theta3) || !double.IsFinite(p.Theta4)) { Failed = true; cache[k] = null; return null; }
                s = new double[StateSize];
                double t3 = ref3 + Math.IEEERemainder(p.Theta3 - ref3, 2 * Math.PI), t4 = ref4 + Math.IEEERemainder(p.Theta4 - ref4, 2 * Math.PI);
                double[] angle = { q, t3, t4 }, jx = { 0, p.Ax, m.D }, jy = { 0, p.Ay, 0 };
                LinkMass[] links = { d.Crank, d.Coupler, d.Rocker };
                for (int i = 0; i < 3; i++)
                {
                    double r = links[i].Distance, a = angle[i] + links[i].Offset;
                    Rotate(m.Phi, (jx[i] + r * Math.Cos(a)) / 1000, (jy[i] + r * Math.Sin(a)) / 1000, out s[Cx + 2 * i], out s[Cx + 2 * i + 1]);
                    s[Th + i] = angle[i];
                }
                Rotate(m.Phi, p.Px / 1000, p.Py / 1000, out s[Px], out s[Px + 1]);
                Rotate(m.Phi, p.Ax / 1000, p.Ay / 1000, out s[Ax], out s[Ax + 1]);
                Rotate(m.Phi, p.Bx / 1000, p.By / 1000, out s[Bx], out s[Bx + 1]);
                cache[k] = s;
                return s;
            }

            /// <summary>Five-point first derivative with respect to time at step index k.</summary>
            public double[] Velocity(int k)
            {
                double[] a = S(k - 2), b = S(k - 1), c = S(k + 1), e = S(k + 2);
                if (a == null || b == null || c == null || e == null) return null;
                double[] v = new double[StateSize];
                for (int i = 0; i < v.Length; i++) v[i] = (-e[i] + 8 * c[i] - 8 * b[i] + a[i]) / (12 * h);
                return v;
            }

            public double[] Acceleration(int k)
            {
                double[] a = S(k - 2), b = S(k - 1), c0 = S(k), c = S(k + 1), e = S(k + 2);
                if (a == null || b == null || c0 == null || c == null || e == null) return null;
                double[] v = new double[StateSize];
                for (int i = 0; i < v.Length; i++) v[i] = (-e[i] + 16 * c[i] - 30 * c0[i] + 16 * b[i] - a[i]) / (12 * h * h);
                return v;
            }
        }

        /// <summary>Loads act only inside the crank-angle window.</summary>
        static bool LoadActive(DynamicsParameters d, double qRad)
        {
            double angle = qRad * 180 / Math.PI % 360; if (angle < 0) angle += 360;
            double start = d.WindowStartDeg % 360; if (start < 0) start += 360;
            double end = d.WindowEndDeg % 360; if (end < 0) end += 360;
            if (!d.WindowEnabled || Math.Abs(d.WindowEndDeg - d.WindowStartDeg) >= 360) return true;
            return start <= end ? angle >= start && angle <= end : angle >= start || angle <= end;
        }

        static double Cross(double ax, double ay, double bx, double by) { return ax * by - ay * bx; }

        /// <summary>Two-link-group solution: the force at B follows from the moment of the rocker about O4 and the moment of the coupler about A
        /// (a 2x2 system); the other joint forces and the input torque follow from the force balances of the links.</summary>
        static DynamicsResult Dyad(Linkage mdl, DynamicsParameters d, bool active, double[] s, double[] acc)
        {
            double g = d.Gravity ? G : 0, gx = 0, gy = -g;
            double[] m = { d.Crank.Mass, d.Coupler.Mass, d.Rocker.Mass }, inertia = { d.Crank.Inertia, d.Coupler.Inertia, d.Rocker.Inertia };
            double fx = active ? d.ForceX : 0, fy = active ? d.ForceY : 0, tau = active ? d.LoadTorque : 0;
            double o4x, o4y; Rotate(mdl.Phi, mdl.D / 1000, 0, out o4x, out o4y);
            double ax = s[Ax], ay = s[Ax + 1], bx = s[Bx], by = s[Bx + 1], pX = s[Px], pY = s[Px + 1];
            double c2x = s[Cx], c2y = s[Cx + 1], c3x = s[Cx + 2], c3y = s[Cx + 3], c4x = s[Cx + 4], c4y = s[Cx + 5];
            double a2x = acc[Cx], a2y = acc[Cx + 1], a3x = acc[Cx + 2], a3y = acc[Cx + 3], a4x = acc[Cx + 4], a4y = acc[Cx + 5];
            // the force the coupler passes to the payload at P is m (a_P - g) - F_ext; the coupler feels the opposite
            double fpx = fx + d.Payload * gx - d.Payload * acc[Px], fpy = fy + d.Payload * gy - d.Payload * acc[Px + 1];
            double ux = bx - o4x, uy = by - o4y, vx = bx - ax, vy = by - ay;
            double rr = inertia[2] * acc[Th + 2] + Cross(c4x - o4x, c4y - o4y, m[2] * (a4x - gx), m[2] * (a4y - gy)) - tau;
            double rc = Cross(c3x - ax, c3y - ay, m[1] * (gx - a3x), m[1] * (gy - a3y)) + Cross(pX - ax, pY - ay, fpx, fpy) - inertia[1] * acc[Th + 1];
            double det = ux * vy - uy * vx;
            DynamicsResult r = new DynamicsResult();
            if (Math.Abs(det) < 1e-12) { r.Reason = "Singular"; return r; }
            double fbx = (rr * vx - ux * rc) / det, fby = (vy * rr - uy * rc) / det;
            double fax = m[1] * (a3x - gx) - fpx + fbx, fay = m[1] * (a3y - gy) - fpy + fby;
            double f4x = m[2] * (a4x - gx) - fbx, f4y = m[2] * (a4y - gy) - fby;
            double f2x = m[0] * (a2x - gx) + fax, f2y = m[0] * (a2y - gy) + fay;
            double torque = inertia[0] * acc[Th] + Cross(c2x, c2y, m[0] * (a2x - gx), m[0] * (a2y - gy)) + Cross(ax, ay, fax, fay);
            r.O2X = f2x; r.O2Y = f2y; r.AX = fax; r.AY = fay; r.BX = fbx; r.BY = fby; r.O4X = f4x; r.O4Y = f4y; r.InputTorque = torque;
            r.ShakingX = -f2x - f4x; r.ShakingY = -f2y - f4y; r.ShakingMoment = -Cross(o4x, o4y, f4x, f4y) - torque;
            r.Valid = true;
            return r;
        }

        static double Energy(DynamicsParameters d, double[] s, double[] v)
        {
            double[] m = { d.Crank.Mass, d.Coupler.Mass, d.Rocker.Mass }, inertia = { d.Crank.Inertia, d.Coupler.Inertia, d.Rocker.Inertia };
            double e = 0, g = d.Gravity ? G : 0;
            for (int i = 0; i < 3; i++)
                e += 0.5 * m[i] * (v[Cx + 2 * i] * v[Cx + 2 * i] + v[Cx + 2 * i + 1] * v[Cx + 2 * i + 1]) + 0.5 * inertia[i] * v[Th + i] * v[Th + i] + m[i] * g * s[Cx + 2 * i + 1];
            return e + 0.5 * d.Payload * (v[Px] * v[Px] + v[Px + 1] * v[Px + 1]) + d.Payload * g * s[Px + 1];
        }

        static void Momentum(DynamicsParameters d, double[] s, double[] v, out double px, out double py, out double h)
        {
            double[] m = { d.Crank.Mass, d.Coupler.Mass, d.Rocker.Mass }, inertia = { d.Crank.Inertia, d.Coupler.Inertia, d.Rocker.Inertia };
            px = py = h = 0;
            for (int i = 0; i < 3; i++)
            {
                px += m[i] * v[Cx + 2 * i]; py += m[i] * v[Cx + 2 * i + 1];
                h += m[i] * Cross(s[Cx + 2 * i], s[Cx + 2 * i + 1], v[Cx + 2 * i], v[Cx + 2 * i + 1]) + inertia[i] * v[Th + i];
            }
            px += d.Payload * v[Px]; py += d.Payload * v[Px + 1];
            h += d.Payload * Cross(s[Px], s[Px + 1], v[Px], v[Px + 1]);
        }

        static Pose PoseAt(VerificationSources src, Linkage m, double q) { return src.Pose(m, q); }

        public static VerificationResult Run(Linkage source, VerificationSources sources, CancellationToken cancel, Action<string> progress = null, int positions = Count)
        {
            VerificationSources src = sources ?? new VerificationSources();
            Linkage m = source.Clone();
            DynamicsParameters d = m.Dynamics;
            VerificationResult result = new VerificationResult();
            double rpm = d.Rpm; result.SpeedSubstituted = Math.Abs(rpm) < 1e-9; if (result.SpeedSubstituted) rpm = 60;
            result.SpeedRpm = rpm;
            double omega = rpm * 2 * Math.PI / 60, hTime = Step / Math.Max(Math.Abs(omega), 1), alphaCrank = 0.5 * omega * omega + 5;

            Collector loop = new Collector("Loop closure and link lengths", "loop equation and circle intersection from the lengths only", "1e-9 of the link size", 1e-9);
            Collector velocity = new Collector("Angular velocity ratios", "central difference of the link angles over the crank angle", "1e-6: the five-point difference error is about 1e-9", 1e-6);
            Collector acceleration = new Collector("Angular acceleration ratios", "second central difference of the link angles", "1e-6: the five-point difference error is about 1e-9", 1e-6);
            Collector pointVelocity = new Collector("Velocity of point P", "central difference of the position of P", "1e-6: the five-point difference error is about 1e-9", 1e-6);
            Collector pointAcceleration = new Collector("Acceleration of point P", "second central difference of the position of P", "1e-6: the five-point difference error is about 1e-9", 1e-6);
            Collector forces = new Collector("Joint forces and input torque (constant speed)", "dyad solution: moments about the joints, 2x2 system", "1e-6 of the largest value of the cycle", 1e-6);
            Collector forcesAccelerated = new Collector("Joint forces and input torque (crank accelerating)", "dyad solution with a crank angular acceleration", "1e-6 of the largest value of the cycle", 1e-6);
            Collector power = new Collector("Power balance", "input power + load power = d(kinetic + potential energy)/dt from positions", "1e-6 of the largest power of the cycle", 1e-6);
            Collector shakingForce = new Collector("Shaking force", "gravity + external force - d(linear momentum)/dt from positions", "1e-6 of the largest force of the cycle", 1e-6);
            Collector shakingMoment = new Collector("Shaking moment about O2", "moments of gravity and loads - d(angular momentum)/dt from positions", "1e-6 of the largest moment of the cycle", 1e-6);
            Collector statics = new Collector("Static input torque", "virtual work from finite differences of positions", "1e-6 of the largest torque of the cycle", 1e-6);
            Collector[] all = { loop, velocity, acceleration, pointVelocity, pointAcceleration, forces, forcesAccelerated, power, shakingForce, shakingMoment, statics };

            double mass = d.Crank.Mass + d.Coupler.Mass + d.Rocker.Mass + d.Payload, gravity = d.Gravity ? G : 0;
            for (int i = 0; i < positions; i++)
            {
                cancel.ThrowIfCancellationRequested();
                if (progress != null && i % Math.Max(1, positions / 10) == 0) progress(Loc.F("Checking position {0} of {1}...", i + 1, positions));
                double deg = 360.0 * i / positions, q = deg * Math.PI / 180;
                Pose p0 = PoseAt(src, m, q);
                if (!p0.Valid) { foreach (Collector c in all) c.Skipped++; continue; }
                bool active = LoadActive(d, q);
                double fx = active ? d.ForceX : 0, fy = active ? d.ForceY : 0, tau = active ? d.LoadTorque : 0;

                // geometry only
                double axx = m.R2 * Math.Cos(q), ayy = m.R2 * Math.Sin(q);
                double dx = axx - m.D, dy = ayy, dist = Math.Sqrt(dx * dx + dy * dy);
                double along = (dist * dist + m.R4 * m.R4 - m.R3 * m.R3) / (2 * dist), height = Math.Sqrt(Math.Max(0, m.R4 * m.R4 - along * along));
                double e1x = m.D + along * dx / dist - height * dy / dist, e1y = along * dy / dist + height * dx / dist;
                double e2x = m.D + along * dx / dist + height * dy / dist, e2y = along * dy / dist - height * dx / dist;
                bool first = Math.Pow(e1x - p0.Bx, 2) + Math.Pow(e1y - p0.By, 2) <= Math.Pow(e2x - p0.Bx, 2) + Math.Pow(e2y - p0.By, 2);
                double bx = first ? e1x : e2x, by = first ? e1y : e2y;
                double t3 = Math.Atan2(by - ayy, bx - axx), pxx = axx + m.P * Math.Cos(t3 + m.Delta), pyy = ayy + m.P * Math.Sin(t3 + m.Delta);
                loop.Add(deg, "B x", "mm", p0.Bx, bx, 1); loop.Add(deg, "B y", "mm", p0.By, by, 1);
                loop.Add(deg, "P x", "mm", p0.Px, pxx, 1); loop.Add(deg, "P y", "mm", p0.Py, pyy, 1);
                loop.Add(deg, "A x", "mm", p0.Ax, axx, 1); loop.Add(deg, "A y", "mm", p0.Ay, ayy, 1);
                double closure = Math.Sqrt(Math.Pow(m.R2 * Math.Cos(q) + m.R3 * Math.Cos(p0.Theta3) - m.R4 * Math.Cos(p0.Theta4) - m.D, 2) + Math.Pow(m.R2 * Math.Sin(q) + m.R3 * Math.Sin(p0.Theta3) - m.R4 * Math.Sin(p0.Theta4), 2));
                loop.Add(deg, "loop closure residual", "mm", closure, 0, 1);
                loop.Add(deg, "length of the coupler", "mm", Math.Sqrt(Math.Pow(p0.Bx - p0.Ax, 2) + Math.Pow(p0.By - p0.Ay, 2)), m.R3, m.R3);
                loop.Add(deg, "length of the rocker", "mm", Math.Sqrt(Math.Pow(p0.Bx - m.D, 2) + p0.By * p0.By), m.R4, m.R4);

                // Near a dead point (coupler and rocker almost in line) the angles change so fast that a finite difference is inaccurate.
                // Such positions are not compared but counted as skipped: the second derivative of the link angles must give the same result
                // with the step and with half the step (a difference of 1e-7 of the value or less), otherwise the finite difference has not converged.
                Probe dq = new Probe(src, m, d, q, 1, 0, Step, p0), fine = new Probe(src, m, d, q, 1, 0, Step / 2, p0);
                double[] coarseAcceleration = dq.Acceleration(0), fineAcceleration = fine.Acceleration(0);
                bool converged = coarseAcceleration != null && fineAcceleration != null && double.IsFinite(p0.Omega3) && double.IsFinite(p0.Alpha3);
                if (converged)
                    foreach (int k in new[] { Th + 1, Th + 2, Px, Px + 1 })
                        if (Math.Abs(coarseAcceleration[k] - fineAcceleration[k]) > 1e-7 * (1 + Math.Abs(fineAcceleration[k]))) converged = false;
                if (!converged) { foreach (Collector c in all) if (c != loop) c.Skipped++; continue; }

                // derivatives with respect to the crank angle
                double[] s0 = dq.S(0), v = dq.Velocity(0), a = dq.Acceleration(0);
                if (v == null || a == null) { foreach (Collector c in new[] { velocity, acceleration, pointVelocity, pointAcceleration, statics }) c.Skipped++; }
                else
                {
                    velocity.Add(deg, "omega3 / omega2", "", p0.Omega3, v[Th + 1], 1); velocity.Add(deg, "omega4 / omega2", "", p0.Omega4, v[Th + 2], 1);
                    acceleration.Add(deg, "alpha3 / omega2 squared", "", p0.Alpha3, a[Th + 1], 1); acceleration.Add(deg, "alpha4 / omega2 squared", "", p0.Alpha4, a[Th + 2], 1);
                    double vx, vy, aX, aY; Rotate(m.Phi, p0.VPx, p0.VPy, out vx, out vy); Rotate(m.Phi, p0.APx, p0.APy, out aX, out aY);
                    pointVelocity.Add(deg, "P velocity x", "mm/rad", vx, v[Px] * 1000, 1); pointVelocity.Add(deg, "P velocity y", "mm/rad", vy, v[Px + 1] * 1000, 1);
                    pointAcceleration.Add(deg, "P acceleration x", "mm/rad²", aX, a[Px] * 1000, 1); pointAcceleration.Add(deg, "P acceleration y", "mm/rad²", aY, a[Px + 1] * 1000, 1);
                    // virtual work: T dq + F . dP + tau dtheta4 + sum m g . dc = 0
                    double work = fx * v[Px] + fy * v[Px + 1] + tau * v[Th + 2] - gravity * (d.Crank.Mass * v[Cx + 1] + d.Coupler.Mass * v[Cx + 3] + d.Rocker.Mass * v[Cx + 5] + d.Payload * v[Px + 1]);
                    DynamicsResult staticSolution = src.Solve(m, d, q, 0, 0);
                    if (staticSolution.Valid) statics.Add(deg, "input torque", "N·m", staticSolution.InputTorque, -work, 1e-3); else statics.Skipped++;
                }

                // time derivatives at the design speed, constant speed and accelerating
                for (int variant = 0; variant < 2; variant++)
                {
                    double alpha = variant == 0 ? 0 : alphaCrank;
                    Collector target = variant == 0 ? forces : forcesAccelerated;
                    Probe pr = new Probe(src, m, d, q, omega, alpha, hTime, p0);
                    double[] st = pr.S(0), acc = pr.Acceleration(0);
                    DynamicsResult solved = src.Solve(m, d, q, omega, alpha);
                    if (st == null || acc == null || !solved.Valid) { target.Skipped++; if (variant == 0) { power.Skipped++; shakingForce.Skipped++; shakingMoment.Skipped++; } continue; }
                    DynamicsResult dyad = Dyad(m, d, active, st, acc);
                    if (!dyad.Valid) { target.Skipped++; continue; }
                    target.Add(deg, "force O2 x", "N", solved.O2X, dyad.O2X, 1); target.Add(deg, "force O2 y", "N", solved.O2Y, dyad.O2Y, 1);
                    target.Add(deg, "force A x", "N", solved.AX, dyad.AX, 1); target.Add(deg, "force A y", "N", solved.AY, dyad.AY, 1);
                    target.Add(deg, "force B x", "N", solved.BX, dyad.BX, 1); target.Add(deg, "force B y", "N", solved.BY, dyad.BY, 1);
                    target.Add(deg, "force O4 x", "N", solved.O4X, dyad.O4X, 1); target.Add(deg, "force O4 y", "N", solved.O4Y, dyad.O4Y, 1);
                    target.Add(deg, "input torque", "N·m", solved.InputTorque, dyad.InputTorque, 1e-3);
                    target.Add(deg, "shaking force x", "N", solved.ShakingX, dyad.ShakingX, 1); target.Add(deg, "shaking force y", "N", solved.ShakingY, dyad.ShakingY, 1);
                    target.Add(deg, "shaking moment", "N·m", solved.ShakingMoment, dyad.ShakingMoment, 1e-3);
                    if (variant != 0) continue;

                    // energy, momentum and angular momentum from positions
                    double[] e = new double[5], px = new double[5], py = new double[5], hh = new double[5]; bool ok = true;
                    for (int k = -2; k <= 2; k++)
                    {
                        double[] sk = pr.S(k), vk = pr.Velocity(k);
                        if (sk == null || vk == null) { ok = false; break; }
                        e[k + 2] = Energy(d, sk, vk); Momentum(d, sk, vk, out px[k + 2], out py[k + 2], out hh[k + 2]);
                    }
                    double[] v0 = ok ? pr.Velocity(0) : null;
                    if (!ok || v0 == null) { power.Skipped++; shakingForce.Skipped++; shakingMoment.Skipped++; continue; }
                    Func<double[], double> derivative = f => (-f[4] + 8 * f[3] - 8 * f[1] + f[0]) / (12 * hTime);
                    double loadPower = fx * v0[Px] + fy * v0[Px + 1] + tau * v0[Th + 2];
                    power.Add(deg, "power", "W", solved.InputTorque * omega + loadPower, derivative(e), 1e-3);
                    shakingForce.Add(deg, "shaking force x", "N", solved.ShakingX, fx - derivative(px), 1);
                    shakingForce.Add(deg, "shaking force y", "N", solved.ShakingY, fy - mass * gravity - derivative(py), 1);
                    double gravityMoment = -gravity * (d.Crank.Mass * st[Cx] + d.Coupler.Mass * st[Cx + 2] + d.Rocker.Mass * st[Cx + 4] + d.Payload * st[Px]);
                    double loadMoment = Cross(st[Px], st[Px + 1], fx, fy) + tau;
                    shakingMoment.Add(deg, "shaking moment", "N·m", solved.ShakingMoment, -derivative(hh) + gravityMoment + loadMoment, 1e-3);
                }
            }

            const string none = "No crank angle could be evaluated (the mechanism cannot be assembled there or is singular).";
            foreach (Collector c in all) result.Rows.Add(c.Finish(none));
            progress?.Invoke(Loc.T("Simulating the motor-driven motion..."));
            SimulationRows(src, m, cancel, result);
            return result;
        }

        static void SimulationRows(VerificationSources src, Linkage m, CancellationToken cancel, VerificationResult result)
        {
            const string nameEnergy = "Time simulation: energy conservation", nameTorque = "Time simulation: motor torque from inverse dynamics";
            const string methodEnergy = "kinetic energy from finite differences of positions; motor, loads and friction off";
            const string methodTorque = "inverse dynamics of the simulated speed and acceleration + flywheel and friction torque";
            if (!MotorSimulation.FullRotation(m))
            {
                string why = "The input link cannot turn a full circle without a singularity, so the time simulation does not run.";
                result.Rows.Add(new VerificationRow { Name = nameEnergy, Method = methodEnergy, Reason = why });
                result.Rows.Add(new VerificationRow { Name = nameTorque, Method = methodTorque, Reason = why });
                return;
            }
            DynamicsParameters d0 = m.Dynamics;
            double omega0 = result.SpeedRpm * 2 * Math.PI / 60;
            // (g1) free coasting: no motor, no loads, no gravity, no friction
            Linkage free = m.Clone();
            DynamicsParameters fd = free.Dynamics; fd.Gravity = false; fd.ForceX = fd.ForceY = fd.LoadTorque = 0;
            MotorParameters coast = free.Motor.Clone(); coast.StallTorque = 0; coast.Friction = 0; coast.Step = Math.Min(Math.Max(coast.Step, 1e-5), 0.002); coast.Duration = 3;
            Collector energy = new Collector(nameEnergy, methodEnergy, "relative drift of 1e-6 (RK4, step of the motor window)", 1e-6);
            MotorResult free1 = src.Simulate(free, coast, 0, omega0, cancel);
            if (free1.Error != null || free1.Samples.Count < 2)
                result.Rows.Add(new VerificationRow { Name = nameEnergy, Method = methodEnergy, Reason = free1.Error ?? "The simulation produced no samples." });
            else
            {
                double e0 = double.NaN; int stride = Math.Max(1, free1.Samples.Count / 300);
                for (int i = 0; i < free1.Samples.Count; i += stride)
                {
                    cancel.ThrowIfCancellationRequested();
                    MotorSample s = free1.Samples[i];
                    Pose p = src.Pose(free, s.Q);
                    Probe pr = new Probe(src, free, fd, s.Q, 1, 0, Step, p);
                    double[] st = pr.S(0), v = pr.Velocity(0);
                    if (st == null || v == null) { energy.Skipped++; continue; }
                    // v is d/dq; scale by the speed of the sample
                    double[] scaled = new double[v.Length]; for (int k = 0; k < v.Length; k++) scaled[k] = v[k] * s.Speed;
                    double e = Energy(fd, st, scaled) + 0.5 * free.Motor.Flywheel * s.Speed * s.Speed;
                    if (double.IsNaN(e0)) e0 = e;
                    energy.Add(s.Time, "kinetic energy", "J", e, e0, Math.Abs(e0));
                }
                VerificationRow row = energy.Finish("No sample could be evaluated.");
                row.AtTime = true;
                result.Rows.Add(row);
            }
            // (g2) the user's own motor, loads and friction
            Linkage real = m.Clone();
            MotorParameters mp = real.Motor.Clone();
            mp.Duration = Math.Min(mp.Duration, mp.Step * 20000);
            Collector torque = new Collector(nameTorque, methodTorque, "1e-6 of the largest motor torque", 1e-6);
            MotorResult run = src.Simulate(real, mp, 0, 0, cancel);
            if (run.Error != null || run.Samples.Count < 2)
                result.Rows.Add(new VerificationRow { Name = nameTorque, Method = methodTorque, Reason = run.Error ?? "The simulation produced no samples." });
            else
            {
                int stride = Math.Max(1, run.Samples.Count / 1000);
                for (int i = 0; i < run.Samples.Count; i += stride)
                {
                    cancel.ThrowIfCancellationRequested();
                    MotorSample s = run.Samples[i];
                    DynamicsResult r = src.Solve(real, real.Dynamics, s.Q, s.Speed, s.Acceleration);
                    if (!r.Valid) { torque.Skipped++; continue; }
                    torque.Add(s.Time, "motor torque", "N·m", r.InputTorque + mp.Flywheel * s.Acceleration + mp.Friction * s.Speed, s.Torque, 1e-3);
                }
                VerificationRow row = torque.Finish("No sample could be evaluated.");
                row.AtTime = true;
                result.Rows.Add(row);
            }
        }
    }
}

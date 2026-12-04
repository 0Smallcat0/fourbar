using System;
using System.Collections.Generic;
using System.Drawing;

namespace FourBar
{
    /// <summary>One solved configuration of the four-bar for a given input angle.</summary>
    public struct Pose
    {
        public bool Valid;
        public double Theta2, Theta3, Theta4;   // rad, measured from the ground line O2->O4
        public double Ax, Ay, Bx, By;           // joint A (crank end) and B (rocker end)
        public double Px, Py;                   // coupler point
        public double Omega3, Omega4;           // for omega2 = 1 rad/s
        public double Alpha3, Alpha4;           // angular acceleration for omega2 = 1 rad/s, alpha2 = 0
        public double VPx, VPy, APx, APy;       // velocity and acceleration of P for the same input
        public double TransmissionDeg;          // angle between coupler and rocker, 0..180
        /// <summary>The transmission angle as it is judged and shown everywhere: the smaller of the angle and its supplement, 0..90.</summary>
        public double EffectiveTransmissionDeg { get { return Math.Min(TransmissionDeg, 180 - TransmissionDeg); } }
    }

    public enum LinkageKind { CrankRocker, DoubleCrank, RockerCrank, DoubleRocker, TripleRocker, Change }

    /// <summary>Planar four-bar: ground O2-O4 (d), crank r2, coupler r3, rocker r4, coupler point (p, delta).</summary>
    public class Linkage
    {
        public const double MinLength = 0.1, MaxLength = 5000;   // limits shared by the editor, the file loader and the mouse
        public double D = 100, R2 = 40, R3 = 90, R4 = 70;   // ground, crank, coupler, rocker
        public double P = 60, Delta = 0.35;                  // coupler point distance from A and angle from AB (rad)
        public int Branch = 1;                               // -1 open / +1 crossed assembly (textbook circuits, e.g. Norton Ex. 4-1); B is on the left (+1) or right (-1) of the line O4->A
        public double Ox, Oy, Phi;                          // where O2 sits in the drawing plane and the angle (rad) of the ground line
        DynamicsParameters dynamics;
        MotorParameters motor;
        RequirementLimits requirements;
        public PointF[] TargetPath;
        public RequirementLimits Requirements { get { return requirements ?? (requirements = new RequirementLimits()); } set { requirements = value; } }
        public MotorParameters Motor { get { return motor ?? (motor = new MotorParameters()); } set { motor = value; } }
        public DynamicsParameters Dynamics
        {
            get
            {
                if (dynamics == null) dynamics = DynamicsParameters.Defaults(this);
                dynamics.Crank.UpdateAuto(R2); dynamics.Coupler.UpdateAuto(R3); dynamics.Rocker.UpdateAuto(R4);
                return dynamics;
            }
            set { dynamics = value; }
        }

        /// <summary>Linkage frame (O2 at the origin, O4 on the x axis) to the drawing plane.</summary>
        public void ToWorld(double x, double y, out double wx, out double wy)
        {
            double c = Math.Cos(Phi), s = Math.Sin(Phi);
            wx = Ox + c * x - s * y; wy = Oy + s * x + c * y;
        }

        /// <summary>Drawing plane back to the linkage frame.</summary>
        public void ToLocal(double wx, double wy, out double x, out double y)
        {
            double c = Math.Cos(Phi), s = Math.Sin(Phi), dx = wx - Ox, dy = wy - Oy;
            x = c * dx + s * dy; y = -s * dx + c * dy;
        }

        public Linkage Clone()
        {
            return new Linkage { D = D, R2 = R2, R3 = R3, R4 = R4, P = P, Delta = Delta, Branch = Branch, Ox = Ox, Oy = Oy, Phi = Phi, dynamics = dynamics == null ? null : dynamics.Clone(), motor = motor == null ? null : motor.Clone(), requirements = requirements == null ? null : requirements.Clone(), TargetPath = TargetPath == null ? null : (PointF[])TargetPath.Clone() };
        }

        /// <summary>Grashof classification (which link is the shortest decides the type).</summary>
        public LinkageKind Kind(out bool grashof)
        {
            double[] l = { D, R2, R3, R4 };
            double s = double.MaxValue, L = 0, sum = 0;
            int si = 0;
            for (int i = 0; i < 4; i++)
            {
                sum += l[i];
                if (l[i] < s) { s = l[i]; si = i; }
                if (l[i] > L) L = l[i];
            }
            double pq = sum - s - L;
            double diff = (s + L) - pq;
            grashof = diff <= 1e-9;
            if (Math.Abs(diff) <= 1e-9) return LinkageKind.Change;
            if (!grashof) return LinkageKind.TripleRocker;
            if (si == 0) return LinkageKind.DoubleCrank;   // ground is shortest
            if (si == 1) return LinkageKind.CrankRocker;   // input link is shortest
            if (si == 3) return LinkageKind.RockerCrank;   // output link is shortest
            return LinkageKind.DoubleRocker;               // coupler is shortest
        }

        /// <summary>Solve the position for input angle theta2. Closed-form circle intersection gives the branch,
        /// then Newton-Raphson on the two loop equations polishes it.</summary>
        public Pose Solve(double theta2)
        {
            Pose s = new Pose();
            s.Theta2 = theta2;
            s.Ax = R2 * Math.Cos(theta2);
            s.Ay = R2 * Math.Sin(theta2);
            double dx = s.Ax - D, dy = s.Ay;
            double dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist < 1e-9 || dist > R3 + R4 + 1e-9 || dist < Math.Abs(R3 - R4) - 1e-9) { s.Valid = false; return s; }
            // B lies on circle(O4, R4) and circle(A, R3).  u points from O4 to A.
            double ux = (s.Ax - D) / dist, uy = s.Ay / dist;
            double x = (dist * dist + R4 * R4 - R3 * R3) / (2 * dist);
            double h2 = R4 * R4 - x * x;
            double h = h2 > 0 ? Math.Sqrt(h2) : 0;
            double bx = D + x * ux - Branch * h * uy;
            double by = x * uy + Branch * h * ux;
            double t4 = Math.Atan2(by, bx - D);
            double t3 = Math.Atan2(by - s.Ay, bx - s.Ax);
            // Newton-Raphson polish on F(t3,t4)=0
            for (int it = 0; it < 6; it++)
            {
                double f1 = R2 * Math.Cos(theta2) + R3 * Math.Cos(t3) - R4 * Math.Cos(t4) - D;
                double f2 = R2 * Math.Sin(theta2) + R3 * Math.Sin(t3) - R4 * Math.Sin(t4);
                if (Math.Abs(f1) + Math.Abs(f2) < 1e-12) break;
                double j11 = -R3 * Math.Sin(t3), j12 = R4 * Math.Sin(t4);
                double j21 = R3 * Math.Cos(t3), j22 = -R4 * Math.Cos(t4);
                double det = j11 * j22 - j12 * j21;
                if (Math.Abs(det) < 1e-12) break;
                t3 -= (f1 * j22 - j12 * f2) / det;
                t4 -= (j11 * f2 - j21 * f1) / det;
            }
            s.Theta3 = t3; s.Theta4 = t4;
            s.Bx = s.Ax + R3 * Math.Cos(t3);
            s.By = s.Ay + R3 * Math.Sin(t3);
            s.Px = s.Ax + P * Math.Cos(t3 + Delta);
            s.Py = s.Ay + P * Math.Sin(t3 + Delta);
            // velocity: R2*w2*(-s2,c2) + R3*w3*(-s3,c3) - R4*w4*(-s4,c4) = 0 with w2 = 1
            double a11 = -R3 * Math.Sin(t3), a12 = R4 * Math.Sin(t4);
            double a21 = R3 * Math.Cos(t3), a22 = -R4 * Math.Cos(t4);
            double r1 = R2 * Math.Sin(theta2), r2 = -R2 * Math.Cos(theta2);
            double dt = a11 * a22 - a12 * a21;
            if (Math.Abs(dt) > 1e-12)
            {
                s.Omega3 = (r1 * a22 - a12 * r2) / dt;
                s.Omega4 = (a11 * r2 - a21 * r1) / dt;
            }
            else { s.Omega3 = double.NaN; s.Omega4 = double.NaN; }
            // acceleration: differentiate the velocity equations once more; the matrix is the same, only the right side changes
            //   [a11 a12; a21 a22] [alpha3; alpha4] = [R2 c2 + R3 w3^2 c3 - R4 w4^2 c4 ; R2 s2 + R3 w3^2 s3 - R4 w4^2 s4]
            if (Math.Abs(dt) > 1e-12)
            {
                double w3 = s.Omega3 * s.Omega3, w4 = s.Omega4 * s.Omega4;
                double q1 = R2 * Math.Cos(theta2) + R3 * w3 * Math.Cos(t3) - R4 * w4 * Math.Cos(t4);
                double q2 = R2 * Math.Sin(theta2) + R3 * w3 * Math.Sin(t3) - R4 * w4 * Math.Sin(t4);
                s.Alpha3 = (q1 * a22 - a12 * q2) / dt;
                s.Alpha4 = (a11 * q2 - a21 * q1) / dt;
            }
            else { s.Alpha3 = double.NaN; s.Alpha4 = double.NaN; }
            // coupler point P = A + p e^{i(t3+delta)}
            double cp = P * Math.Cos(t3 + Delta), sp = P * Math.Sin(t3 + Delta);
            s.VPx = -R2 * Math.Sin(theta2) - s.Omega3 * sp;
            s.VPy = R2 * Math.Cos(theta2) + s.Omega3 * cp;
            s.APx = -R2 * Math.Cos(theta2) - s.Alpha3 * sp - s.Omega3 * s.Omega3 * cp;
            s.APy = -R2 * Math.Sin(theta2) + s.Alpha3 * cp - s.Omega3 * s.Omega3 * sp;
            // transmission angle at B between BA and BO4
            double v1x = s.Ax - s.Bx, v1y = s.Ay - s.By, v2x = D - s.Bx, v2y = -s.By;
            double cs = (v1x * v2x + v1y * v2y) / (R3 * R4);
            s.TransmissionDeg = Math.Acos(Math.Max(-1, Math.Min(1, cs))) * 180 / Math.PI;
            s.Valid = true;
            return s;
        }

        /// <summary>True when the input link can turn a full circle: |A-O4| runs from |d-r2| to d+r2 and every value in
        /// that range must be reachable by the coupler and rocker together.</summary>
        public static bool InputRotatesFully(double d, double r2, double r3, double r4)
        {
            return d + r2 <= r3 + r4 + 1e-9 && Math.Abs(d - r2) >= Math.Abs(r3 - r4) - 1e-9;
        }

        /// <summary>Residual of the loop-closure equation (for self test).</summary>
        public double Residual(Pose s)
        {
            double f1 = R2 * Math.Cos(s.Theta2) + R3 * Math.Cos(s.Theta3) - R4 * Math.Cos(s.Theta4) - D;
            double f2 = R2 * Math.Sin(s.Theta2) + R3 * Math.Sin(s.Theta3) - R4 * Math.Sin(s.Theta4);
            return Math.Sqrt(f1 * f1 + f2 * f2);
        }

        public List<Pose> Sweep(int steps)
        {
            List<Pose> list = new List<Pose>(steps + 1);
            for (int i = 0; i <= steps; i++) list.Add(Solve(2 * Math.PI * i / steps));
            return list;
        }
    }

    public class Summary
    {
        public LinkageKind Kind;
        public bool Grashof;
        public double ValidFraction;                 // fraction of the 360 deg input sweep that can be assembled
        public double MinTrans = 180, MaxTrans = 0;  // effective transmission angle min(mu, 180-mu)
        public double MinTransAtDeg, OutMinDeg = double.MaxValue, OutMaxDeg = double.MinValue;
        public List<double> DeadPointsDeg = new List<double>();   // input angles where the sweep enters or leaves reachability
        public double MaxVelRatio, MaxAccRatio;
    }

    public static class Analysis
    {
        public static Summary Analyze(Linkage m, int steps)
        {
            Summary r = new Summary();
            r.Kind = m.Kind(out r.Grashof);
            int valid = 0;
            bool haveOut = false; double lastOut = 0;
            bool prev = m.Solve(0).Valid;
            for (int i = 0; i <= steps; i++)
            {
                Pose p = m.Solve(2 * Math.PI * i / steps);
                double deg = 360.0 * i / steps;
                if (p.Valid != prev && i > 0) r.DeadPointsDeg.Add(Boundary(m, 360.0 * (i - 1) / steps, deg, prev));
                prev = p.Valid;
                if (!p.Valid) continue;
                if (i < steps) valid++;
                double eff = p.EffectiveTransmissionDeg;
                if (eff < r.MinTrans) { r.MinTrans = eff; r.MinTransAtDeg = deg; }
                if (eff > r.MaxTrans) r.MaxTrans = eff;
                double out4 = p.Theta4 * 180 / Math.PI;
                if (haveOut)
                {
                    while (out4 - lastOut > 180) out4 -= 360;      // unwrap so a rocker swinging across +-180 keeps a continuous range
                    while (out4 - lastOut < -180) out4 += 360;
                }
                haveOut = true; lastOut = out4;
                if (out4 < r.OutMinDeg) r.OutMinDeg = out4;
                if (out4 > r.OutMaxDeg) r.OutMaxDeg = out4;
                if (!double.IsNaN(p.Omega4) && Math.Abs(p.Omega4) > r.MaxVelRatio) r.MaxVelRatio = Math.Abs(p.Omega4);
                if (!double.IsNaN(p.Alpha4) && Math.Abs(p.Alpha4) > r.MaxAccRatio) r.MaxAccRatio = Math.Abs(p.Alpha4);
            }
            r.ValidFraction = (double)valid / steps;
            return r;
        }

        /// <summary>Bisect between two input angles (deg) where reachability changes, giving the dead-point angle.</summary>
        static double Boundary(Linkage m, double lo, double hi, bool validAtLo)
        {
            for (int i = 0; i < 40; i++)
            {
                double mid = (lo + hi) / 2;
                if (m.Solve(mid * Math.PI / 180).Valid == validAtLo) lo = mid; else hi = mid;
            }
            return (lo + hi) / 2;
        }

        /// <summary>The analysis results as text lines; shown in the main window, the library and the printed report.</summary>
        public static List<string> Describe(Summary s)
        {
            List<string> t = new List<string>();
            t.Add(TypeText(s));
            t.Add(Loc.F("Assembles over {0:P0} of 360 deg", s.ValidFraction));
            if (s.ValidFraction > 0)
            {
                t.Add(Loc.F("Rocker angle {0:F1} .. {1:F1} deg", s.OutMinDeg, s.OutMaxDeg));
                t.Add(Loc.F("Min transmission {0:F1} deg @ theta2 {1:F0}", s.MinTrans, s.MinTransAtDeg));
                t.Add(s.MinTrans < 40 ? Loc.T("WARNING: below 40 deg, poor force transmission") : Loc.T("Transmission OK (>= 40 deg)"));
                t.Add(Loc.F("Max |omega4/omega2|   = {0:F2}", s.MaxVelRatio));
                t.Add(Loc.F("Max |alpha4/omega2^2| = {0:F2}", s.MaxAccRatio));
            }
            if (s.DeadPointsDeg.Count > 0)
            {
                string d = "";
                foreach (double v in s.DeadPointsDeg) d += " " + v.ToString("F1");
                t.Add(Loc.F("Dead points at theta2 ={0} deg", d));
            }
            else t.Add(Loc.T("No dead points in the input sweep"));
            return t;
        }

        /// <summary>The type of the analysed design; a design that cannot be assembled at any crank angle has no type.</summary>
        public static string TypeText(Summary s)
        {
            return s.ValidFraction <= 0 ? Loc.T("Cannot be assembled at any crank angle") : KindName(s.Kind);
        }

        public static string KindName(LinkageKind k)
        {
            switch (k)
            {
                case LinkageKind.CrankRocker: return Loc.T("Crank-rocker (Grashof)");
                case LinkageKind.DoubleCrank: return Loc.T("Double-crank / drag link (Grashof)");
                case LinkageKind.RockerCrank: return Loc.T("Rocker-crank (Grashof)");
                case LinkageKind.DoubleRocker: return Loc.T("Double-rocker, coupler rotates (Grashof)");
                case LinkageKind.Change: return Loc.T("Change-point (s+l = p+q)");
                default: return Loc.T("Triple-rocker (non-Grashof)");
            }
        }
    }

    /// <summary>Freudenstein three-precision-point function synthesis.</summary>
    public static class Synthesis
    {
        /// <summary>On which assembly branch does the linkage meet most of the precision pairs? Returns how many it meets
        /// there; fewer than 3 means a branch defect (the pairs are split between the open and the crossed assembly).</summary>
        public static int BestBranch(Linkage m, double[] phiDeg, double[] psiDeg, out int branch)
        {
            int best = -1; branch = 1;
            Linkage t = m.Clone();
            foreach (int candidate in new[] { 1, -1 })
            {
                t.Branch = candidate;
                int hits = 0;
                for (int i = 0; i < phiDeg.Length; i++)
                {
                    Pose p = t.Solve(phiDeg[i] * Math.PI / 180);
                    if (p.Valid && Math.Abs(Math.IEEERemainder(p.Theta4 * 180 / Math.PI - psiDeg[i], 360)) < 1e-5) hits++;
                }
                if (hits > best) { best = hits; branch = candidate; }
            }
            return best;
        }

        /// <summary>Given three (input, output) angle pairs (deg, both measured from the ground line)
        /// and the ground length d, return the linkage whose output angle hits all three.</summary>
        public static Linkage Freudenstein(double[] phiDeg, double[] psiDeg, double d, out string error)
        {
            error = null;
            double[,] a = new double[3, 4];
            for (int i = 0; i < 3; i++)
            {
                double ph = phiDeg[i] * Math.PI / 180, ps = psiDeg[i] * Math.PI / 180;
                // loop closure |d + r4 e^{i psi} - r2 e^{i phi}| = r3 rearranged:
                // -K1 cos(phi) + K2 cos(psi) + K3 = cos(phi - psi)
                a[i, 0] = -Math.Cos(ph); a[i, 1] = Math.Cos(ps); a[i, 2] = 1; a[i, 3] = Math.Cos(ph - ps);
            }
            for (int c = 0; c < 3; c++)
            {
                int piv = c;
                for (int r = c + 1; r < 3; r++) if (Math.Abs(a[r, c]) > Math.Abs(a[piv, c])) piv = r;
                if (Math.Abs(a[piv, c]) < 1e-10) { error = Loc.T("The three angle pairs are degenerate (singular system)."); return null; }
                if (piv != c) for (int k = 0; k < 4; k++) { double t = a[c, k]; a[c, k] = a[piv, k]; a[piv, k] = t; }
                for (int r = c + 1; r < 3; r++)
                {
                    double f = a[r, c] / a[c, c];
                    for (int k = c; k < 4; k++) a[r, k] -= f * a[c, k];
                }
            }
            double[] K = new double[3];
            for (int r = 2; r >= 0; r--)
            {
                double s = a[r, 3];
                for (int k = r + 1; k < 3; k++) s -= a[r, k] * K[k];
                K[r] = s / a[r, r];
            }
            if (Math.Abs(K[0]) < 1e-9 || Math.Abs(K[1]) < 1e-9) { error = Loc.T("No finite link lengths (K1 or K2 is zero)."); return null; }
            // d = 1 scale:  K1 = d/r4, K2 = d/r2, K3 = (d^2 + r2^2 + r4^2 - r3^2) / (2 r2 r4)
            double r4 = 1 / K[0], r2 = 1 / K[1];
            double r3sq = 1 + r2 * r2 + r4 * r4 - 2 * r2 * r4 * K[2];
            if (r4 <= 0 || r2 <= 0 || r3sq <= 0) { error = Loc.T("Negative link length; try other angle pairs."); return null; }
            double r3 = Math.Sqrt(r3sq);
            return new Linkage { D = d, R2 = r2 * d, R3 = r3 * d, R4 = r4 * d, P = 0.6 * r3 * d, Delta = 0.35 };
        }
    }
}

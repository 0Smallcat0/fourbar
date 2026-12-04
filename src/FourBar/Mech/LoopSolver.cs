using System;
using System.Collections.Generic;
using System.Linq;

namespace FourBar.Mech
{
    /// <summary>One solved pose of a LoopModel: every variable, its first and second kinematic coefficient (derivatives with respect to the
    /// input), the Jacobian determinant and the loop residual. Angles in radians, lengths in the model's length unit.</summary>
    public sealed class LoopPose
    {
        public double Input;
        public Dictionary<string, double> Value = new Dictionary<string, double>();
        public Dictionary<string, double> H = new Dictionary<string, double>();
        public Dictionary<string, double> Hp = new Dictionary<string, double>();
        public double DetJ, Residual, Cond;
        public int Iterations;
        public bool Converged;
    }

    public static class LoopSolver
    {
        public static double Rad(double deg) { return deg * Math.PI / 180; }
        public static double Deg(double rad) { return rad * 180 / Math.PI; }

        static double Get(Slot s, Dictionary<string, double> x, bool angle)
        {
            if (s.Var == null) return angle ? Rad(s.Offset) : s.Offset;
            return s.Scale * x[s.Var] + (angle ? Rad(s.Offset) : s.Offset);
        }

        static double D(Slot s, Dictionary<string, double> d) { return s.Var == null ? 0 : s.Scale * d[s.Var]; }

        /// <summary>Position of a signed vector sum and its first and second derivatives along the motion given by the coefficients.</summary>
        public static void Sum(LoopModel m, List<Term> terms, Dictionary<string, double> x, Dictionary<string, double> h, Dictionary<string, double> hp,
            out double px, out double py, out double hx, out double hy, out double hpx, out double hpy)
        {
            px = py = hx = hy = hpx = hpy = 0;
            foreach (Term t in terms)
            {
                VectorDef v = m.ByName[t.Vector];
                double L = Get(v.Len, x, false), th = Get(v.Ang, x, true), c = Math.Cos(th), s = Math.Sin(th);
                px += t.Sign * L * c; py += t.Sign * L * s;
                if (h == null) continue;
                double L1 = D(v.Len, h), t1 = D(v.Ang, h);
                hx += t.Sign * (L1 * c - L * t1 * s); hy += t.Sign * (L1 * s + L * t1 * c);
                if (hp == null) continue;
                double L2 = D(v.Len, hp), t2 = D(v.Ang, hp);
                hpx += t.Sign * (L2 * c - 2 * L1 * t1 * s - L * t2 * s - L * t1 * t1 * c);
                hpy += t.Sign * (L2 * s + 2 * L1 * t1 * c + L * t2 * c - L * t1 * t1 * s);
            }
        }

        /// <summary>Residual vector: 2 rows per loop, 1 per relation.</summary>
        static double[] Residual(LoopModel m, Dictionary<string, double> x)
        {
            List<double> f = new List<double>();
            foreach (List<Term> loop in m.Loops)
            {
                Sum(m, loop, x, null, null, out double px, out double py, out _, out _, out _, out _);
                f.Add(px); f.Add(py);
            }
            foreach (Relation r in m.Relations)
                f.Add(r.Coef.Sum(kv => kv.Value * x[kv.Key]) - r.Rhs);
            return f.ToArray();
        }

        /// <summary>∂F/∂(variable) for every variable (unknowns and input).</summary>
        static double[] Column(LoopModel m, Dictionary<string, double> x, string var)
        {
            List<double> col = new List<double>();
            foreach (List<Term> loop in m.Loops)
            {
                double cx = 0, cy = 0;
                foreach (Term t in loop)
                {
                    VectorDef v = m.ByName[t.Vector];
                    double L = Get(v.Len, x, false), th = Get(v.Ang, x, true);
                    if (v.Len.Var == var) { cx += t.Sign * v.Len.Scale * Math.Cos(th); cy += t.Sign * v.Len.Scale * Math.Sin(th); }
                    if (v.Ang.Var == var) { cx += -t.Sign * v.Ang.Scale * L * Math.Sin(th); cy += t.Sign * v.Ang.Scale * L * Math.Cos(th); }
                }
                col.Add(cx); col.Add(cy);
            }
            foreach (Relation r in m.Relations) col.Add(r.Coef.TryGetValue(var, out double c) ? c : 0);
            return col.ToArray();
        }

        static double[,] Jacobian(LoopModel m, Dictionary<string, double> x)
        {
            int n = m.Unknowns.Count;
            double[,] J = new double[n, n];
            for (int j = 0; j < n; j++)
            {
                double[] c = Column(m, x, m.Unknowns[j]);
                for (int i = 0; i < n; i++) J[i, j] = c[i];
            }
            return J;
        }

        /// <summary>Solves A·x = b by Gaussian elimination with partial pivoting; returns the determinant (0 when singular).</summary>
        public static double SolveLinear(double[,] A0, double[] b0, out double[] x)
        {
            int n = b0.Length;
            double[,] A = (double[,])A0.Clone();
            double[] b = (double[])b0.Clone();
            double det = 1;
            for (int k = 0; k < n; k++)
            {
                int p = k;
                for (int i = k + 1; i < n; i++) if (Math.Abs(A[i, k]) > Math.Abs(A[p, k])) p = i;
                if (Math.Abs(A[p, k]) < 1e-300) { x = new double[n]; return 0; }
                if (p != k)
                {
                    for (int j = 0; j < n; j++) { double t = A[k, j]; A[k, j] = A[p, j]; A[p, j] = t; }
                    double tb = b[k]; b[k] = b[p]; b[p] = tb; det = -det;
                }
                det *= A[k, k];
                for (int i = k + 1; i < n; i++)
                {
                    double f = A[i, k] / A[k, k];
                    if (f == 0) continue;
                    for (int j = k; j < n; j++) A[i, j] -= f * A[k, j];
                    b[i] -= f * b[k];
                }
            }
            x = new double[n];
            for (int i = n - 1; i >= 0; i--)
            {
                double s = b[i];
                for (int j = i + 1; j < n; j++) s -= A[i, j] * x[j];
                x[i] = s / A[i, i];
            }
            return det;
        }

        /// <summary>1-norm condition estimate by explicit inverse (the systems here are at most a few dozen unknowns).</summary>
        static double Condition(double[,] J)
        {
            int n = J.GetLength(0);
            if (n == 0) return 1;
            double normA = 0, normInv = 0;
            for (int j = 0; j < n; j++) { double s = 0; for (int i = 0; i < n; i++) s += Math.Abs(J[i, j]); normA = Math.Max(normA, s); }
            for (int j = 0; j < n; j++)
            {
                double[] e = new double[n]; e[j] = 1;
                if (SolveLinear(J, e, out double[] col) == 0) return double.PositiveInfinity;
                normInv = Math.Max(normInv, col.Sum(Math.Abs));
            }
            return normA * normInv;
        }

        /// <summary>Newton–Raphson from the guess; the guess picks the assembly branch. Step-limited (angles ≤ 0.5 rad, lengths ≤ half the
        /// longest constant length per step). Then the kinematic coefficients.</summary>
        public static LoopPose Solve(LoopModel m, double input, Dictionary<string, double> guess, List<string> trace = null)
        {
            Dictionary<string, double> x = new Dictionary<string, double>(guess) { [m.Input] = input };
            foreach (string u in m.Unknowns) if (!x.ContainsKey(u)) x[u] = 0;
            double scale = Math.Max(1e-9, m.Vectors.Select(v => Math.Abs(v.Len.Var == null ? v.Len.Offset : x[v.Len.Var])).DefaultIfEmpty(1).Max());
            int n = m.Unknowns.Count, it = 0;
            double res = double.PositiveInfinity;
            bool ok = false;
            for (; it < 100; it++)
            {
                double[] F = Residual(m, x);
                res = F.Length == 0 ? 0 : F.Max(Math.Abs);
                trace?.Add("iteration " + it + ": max |F| = " + res.ToString("E3") + "  " + string.Join(", ", m.Unknowns.Select(u => u + "=" + Fmt(m, u, x[u]))));
                if (res < 1e-12 * scale) { ok = true; break; }
                double[,] J = Jacobian(m, x);
                if (SolveLinear(J, F.Select(f => -f).ToArray(), out double[] dx) == 0) break;
                double lim = 1;
                for (int j = 0; j < n; j++)
                {
                    double cap = m.IsAngle(m.Unknowns[j]) ? 0.5 : 0.5 * scale;
                    if (Math.Abs(dx[j]) * lim > cap) lim = cap / Math.Abs(dx[j]);
                }
                for (int j = 0; j < n; j++) x[m.Unknowns[j]] += lim * dx[j];
            }
            LoopPose pose = new LoopPose { Input = input, Iterations = it, Residual = res, Converged = ok, Value = x };
            Coefficients(m, pose);
            return pose;
        }

        static string Fmt(LoopModel m, string v, double val) { return m.IsAngle(v) ? Deg(val).ToString("F4") + "°" : val.ToString("G8"); }

        /// <summary>h = −J⁻¹ ∂F/∂input; h′ from J h′ = −(second-order remainder along (h, 1)).</summary>
        public static void Coefficients(LoopModel m, LoopPose pose)
        {
            Dictionary<string, double> x = pose.Value;
            int n = m.Unknowns.Count;
            double[,] J = Jacobian(m, x);
            double[] Fin = Column(m, x, m.Input);
            pose.DetJ = SolveLinear(J, Fin.Select(f => -f).ToArray(), out double[] h);
            pose.Cond = Condition(J);
            pose.H = new Dictionary<string, double> { [m.Input] = 1 };
            for (int j = 0; j < n; j++) pose.H[m.Unknowns[j]] = h[j];
            // remainder: the second derivative of each loop with the unknowns' h′ set to zero (relations are linear: no remainder)
            Dictionary<string, double> zero = pose.H.Keys.ToDictionary(k => k, k => 0.0);
            List<double> rem = new List<double>();
            foreach (List<Term> loop in m.Loops)
            {
                Sum(m, loop, x, pose.H, zero, out _, out _, out _, out _, out double rx, out double ry);
                rem.Add(rx); rem.Add(ry);
            }
            foreach (Relation r in m.Relations) rem.Add(0);
            SolveLinear(J, rem.Select(f => -f).ToArray(), out double[] hp);
            pose.Hp = new Dictionary<string, double> { [m.Input] = 0 };
            for (int j = 0; j < n; j++) pose.Hp[m.Unknowns[j]] = hp[j];
        }

        /// <summary>Wraps an angle difference to (−π, π].</summary>
        public static double Wrap(double a)
        {
            a = Math.IEEERemainder(a, 2 * Math.PI);
            return a <= -Math.PI ? a + 2 * Math.PI : a;
        }
    }
}

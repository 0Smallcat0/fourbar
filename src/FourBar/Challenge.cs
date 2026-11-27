using System;
using System.Collections.Generic;
using System.Drawing;

namespace FourBar
{
    /// <summary>
    /// The rules of the "gate challenge": a few round gates lie in the plane and the player has to build a four-bar whose
    /// coupler curve goes through all of them. The gates are taken from the coupler curve of a hidden mechanism, so every
    /// puzzle has at least one solution. No user interface here, so the self test can check the rules.
    /// </summary>
    public class Challenge
    {
        public const double Tolerance = 4;          // radius of a gate, world units
        public const int GateCount = 5;

        public readonly int Number;                 // the same number always gives the same puzzle
        public readonly Linkage Solution;           // the hidden mechanism
        public readonly PointF[] Gates;

        Challenge(int number, Linkage solution, PointF[] gates)
        {
            Number = number; Solution = solution; Gates = gates;
        }

        /// <summary>The design every puzzle starts from.</summary>
        public static Linkage Start() { return new Linkage { D = 100, R2 = 35, R3 = 90, R4 = 80, P = 50, Delta = 0.4 }; }

        public static Challenge Create(int number)
        {
            Random rnd = new Random(number);
            Linkage start = Start();
            while (true)
            {
                Linkage m = new Linkage
                {
                    D = Pick(rnd, 80, 140), R2 = Pick(rnd, 25, 50), R3 = Pick(rnd, 70, 140), R4 = Pick(rnd, 60, 120),
                    P = Pick(rnd, 40, 100), Delta = Math.Round(rnd.NextDouble() * 2.4 - 1.2, 2),
                    Phi = Math.Round(rnd.NextDouble() * 0.6 - 0.3, 2), Branch = 1
                };
                bool grashof;
                if (m.Kind(out grashof) != LinkageKind.CrankRocker) continue;       // the crank must turn all the way round
                if (Analysis.Analyze(m, 360).MinTrans < 35) continue;              // and the solution must move well
                List<PointF> curve = PathSynthesis.CouplerCurve(m, 360);
                if (curve == null) continue;
                PointF[] gates = PathSynthesis.Resample(curve, GateCount);
                if (gates == null || !Apart(gates, 5 * Tolerance)) continue;
                Challenge c = new Challenge(number, m, gates);
                if (c.Score(start).Passed > 1) continue;                            // not already solved at the start
                return c;
            }
        }

        static double Pick(Random rnd, int from, int to) { return rnd.Next(from, to + 1); }

        static bool Apart(PointF[] points, double least)
        {
            for (int i = 0; i < points.Length; i++)
                for (int j = i + 1; j < points.Length; j++)
                    if (Math.Sqrt(Math.Pow(points[i].X - points[j].X, 2) + Math.Pow(points[i].Y - points[j].Y, 2)) < least) return false;
            return true;
        }

        /// <summary>How close the coupler curve of a design comes to every gate. A gate is passed within its radius and
        /// still earns points that fall linearly to zero at ten radii; 100 points means every gate is passed.</summary>
        public ChallengeScore Score(Linkage m)
        {
            const int steps = 720;
            PointF[] curve = new PointF[steps + 1];
            bool[] valid = new bool[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                Pose p = m.Solve(2 * Math.PI * i / steps);
                if (!p.Valid) continue;
                double x, y;
                m.ToWorld(p.Px, p.Py, out x, out y);
                curve[i] = new PointF((float)x, (float)y); valid[i] = true;
            }
            ChallengeScore score = new ChallengeScore { Distance = new double[Gates.Length], Hit = new bool[Gates.Length] };
            double points = 0;
            for (int g = 0; g < Gates.Length; g++)
            {
                double best = double.MaxValue;
                for (int i = 0; i < steps; i++)
                {
                    if (valid[i] && valid[i + 1]) best = Math.Min(best, ToSegment(Gates[g], curve[i], curve[i + 1]));
                    else if (valid[i]) best = Math.Min(best, ToSegment(Gates[g], curve[i], curve[i]));
                }
                score.Distance[g] = best;
                score.Hit[g] = best <= Tolerance;
                if (score.Hit[g]) { score.Passed++; points += 1; }
                else points += Math.Max(0, 1 - (best - Tolerance) / (9 * Tolerance));
            }
            int rounded = (int)Math.Floor(100 * points / Gates.Length);
            score.Points = score.Passed == Gates.Length ? 100 : Math.Min(99, rounded);
            return score;
        }

        /// <summary>Distance from point p to the line segment ab.</summary>
        static double ToSegment(PointF p, PointF a, PointF b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, length = dx * dx + dy * dy;
            double t = length > 0 ? Math.Max(0, Math.Min(1, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / length)) : 0;
            double ex = a.X + t * dx - p.X, ey = a.Y + t * dy - p.Y;
            return Math.Sqrt(ex * ex + ey * ey);
        }
    }

    public class ChallengeScore
    {
        public double[] Distance;        // from each gate to the coupler curve
        public bool[] Hit;
        public int Passed, Points;
    }
}

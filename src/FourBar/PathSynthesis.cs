using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;

namespace FourBar
{
    /// <summary>Best mechanism found so far.</summary>
    public class PathResult
    {
        public Linkage Model;
        public double RmsError;          // root mean square distance between matched points, world units
        public double MaxError;
        public double RelativeError;     // RmsError / RMS radius of the target (size independent)
        public double MinTransDeg;
        public string Violations;
        public bool Feasible { get { return string.IsNullOrEmpty(Violations); } }
        public List<PathResult> Candidates;
        public List<double> Convergence;
        public int Generation, Generations, Run, Runs;
        public long Evaluations;         // candidate designs evaluated by the whole search (all runs and the polishing)
    }

    public class PathOptions
    {
        public double MinTransmissionDeg = 40;
        public double MaxLinkRatio = 8, MaxLength = 5000;
        public bool SameDirection, RequireFullRotation = true;
        public int Population = 80, Generations = 400, Runs = 3, Seed = 1;
    }

    /// <summary>
    /// Path synthesis: find a four-bar whose coupler curve follows a closed target path drawn by the user.
    ///
    /// Idea. A coupler curve keeps its shape when the whole mechanism is moved, turned or scaled. So the search only
    /// has to find the SHAPE (crank = 1; ground d, coupler r3, rocker r4, coupler point p and delta, assembly branch),
    /// and the best position, rotation and size follow from a closed formula. With both curves written as complex numbers,
    /// centred on their mean, the least-squares similarity a (a complex number: |a| = scale, arg a = rotation) is
    ///         a = sum conj(z_k) w_k / sum |z_k|^2
    /// and the remaining error is  sum |w|^2 - |sum conj(z) w|^2 / sum |z|^2.
    /// Which point of the curve matches which point of the target is unknown, so every cyclic shift and both
    /// running directions are tried. The five shape numbers are searched with differential evolution and polished
    /// with the Nelder-Mead simplex method.
    /// </summary>
    public static class PathSynthesis
    {
        public const int Samples = 64;          // points compared on each curve
        const int CrankSteps = 120;             // crank positions used to trace a candidate coupler curve
        const int Dim = 5;                      // d, r3, r4, u, v   (u, v = coupler point in the coupler's own frame)
        static readonly double[] Low = { 1.05, 1.05, 1.05, -6, -6 };
        static readonly double[] High = { 8, 8, 8, 6, 6 };

        // ------------------------------------------------------------ curves

        /// <summary>Resample a closed polyline into n points equally spaced along its length.</summary>
        public static PointF[] Resample(IList<PointF> closed, int n)
        {
            double[] x = new double[closed.Count], y = new double[closed.Count];
            for (int i = 0; i < closed.Count; i++) { x[i] = closed[i].X; y[i] = closed[i].Y; }
            double[] rx = new double[n], ry = new double[n];
            if (!Resample(x, y, closed.Count, rx, ry)) return null;
            PointF[] result = new PointF[n];
            for (int i = 0; i < n; i++) result[i] = new PointF((float)rx[i], (float)ry[i]);
            return result;
        }

        static bool Resample(double[] x, double[] y, int count, double[] rx, double[] ry)
        {
            if (count < 3) return false;
            double[] at = new double[count + 1];
            for (int i = 1; i <= count; i++)
            {
                double dx = x[i % count] - x[i - 1], dy = y[i % count] - y[i - 1];
                at[i] = at[i - 1] + Math.Sqrt(dx * dx + dy * dy);
            }
            double total = at[count];
            if (total < 1e-9) return false;
            int seg = 0, n = rx.Length;
            for (int k = 0; k < n; k++)
            {
                double s = total * k / n;
                while (seg < count - 1 && at[seg + 1] < s) seg++;
                double len = at[seg + 1] - at[seg];
                double t = len > 0 ? (s - at[seg]) / len : 0;
                rx[k] = x[seg] + t * (x[(seg + 1) % count] - x[seg]);
                ry[k] = y[seg] + t * (y[(seg + 1) % count] - y[seg]);
            }
            return true;
        }

        /// <summary>Remove the jitter of a hand-drawn path: dense resampling, circular moving average, final resampling.</summary>
        public static PointF[] Prepare(IList<PointF> drawn)
        {
            PointF[] dense = Resample(drawn, 4 * Samples);
            if (dense == null) return null;
            PointF[] smooth = new PointF[dense.Length];
            for (int i = 0; i < dense.Length; i++)
            {
                float sx = 0, sy = 0;
                for (int k = -3; k <= 3; k++)
                {
                    PointF p = dense[(i + k + dense.Length) % dense.Length];
                    sx += p.X; sy += p.Y;
                }
                smooth[i] = new PointF(sx / 7, sy / 7);
            }
            return Resample(smooth, Samples);
        }

        /// <summary>Target in the form the fitting uses: centred, with its sum of squares.</summary>
        class Target
        {
            public double[] X = new double[Samples], Y = new double[Samples];
            public double MeanX, MeanY, SumSq;
            public long Evaluations;     // counted with Interlocked: the evaluations run in parallel

            public Target(PointF[] points)
            {
                for (int i = 0; i < Samples; i++) { MeanX += points[i].X; MeanY += points[i].Y; }
                MeanX /= Samples; MeanY /= Samples;
                for (int i = 0; i < Samples; i++)
                {
                    X[i] = points[i].X - MeanX; Y[i] = points[i].Y - MeanY;
                    SumSq += X[i] * X[i] + Y[i] * Y[i];
                }
            }
        }

        struct Fit
        {
            public double Cost, Relative, MinTrans, MaxError;
            public double Ar, Ai, MeanX, MeanY;   // similarity a = Ar + i Ai, mean of the unscaled curve
            public string Violations;
        }

        /// <summary>Evaluate one shape: how well can its coupler curve be laid over the target?</summary>
        static Fit Evaluate(double[] g, int branch, Target target, PathOptions options)
        {
            Interlocked.Increment(ref target.Evaluations);
            Fit fit = new Fit { Cost = 1e9, Relative = 1e9 };
            double d = g[0], r3 = g[1], r4 = g[2], u = g[3], v = g[4];
            // the crank must turn all the way round, otherwise the curve is not closed
            double slack = Math.Min(r3 + r4 - (d + 1), Math.Abs(d - 1) - Math.Abs(r3 - r4));
            if (options.RequireFullRotation && slack < 1e-6) { fit.Cost = 1e3 - slack; return fit; }

            double[] cx = new double[CrankSteps], cy = new double[CrankSteps];
            double[] muValues = new double[CrankSteps]; bool[] valid = new bool[CrankSteps];
            for (int i = 0; i < CrankSteps; i++)
            {
                double th = 2 * Math.PI * i / CrankSteps;
                double ax = Math.Cos(th), ay = Math.Sin(th);
                double ex = ax - d, ey = ay;                       // O4 -> A
                double dist2 = ex * ex + ey * ey, dist = Math.Sqrt(dist2);
                if (dist < 1e-9 || dist >= r3 + r4 || dist <= Math.Abs(r3 - r4)) continue;
                valid[i] = true;
                double along = (dist2 + r4 * r4 - r3 * r3) / (2 * dist);
                double h = Math.Sqrt(Math.Max(0, r4 * r4 - along * along));
                double bx = d + (along * ex - branch * h * ey) / dist;
                double by = (along * ey + branch * h * ex) / dist;
                double tx = (bx - ax) / r3, ty = (by - ay) / r3;   // unit vector along the coupler
                cx[i] = ax + u * tx - v * ty;
                cy[i] = ay + u * ty + v * tx;
                double cos = (r3 * r3 + r4 * r4 - dist2) / (2 * r3 * r4);
                double mu = Math.Acos(Math.Max(-1, Math.Min(1, cos))) * 180 / Math.PI;
                muValues[i] = Math.Min(mu, 180 - mu);
            }

            int start = 0, count = CrankSteps;
            if (Array.Exists(valid, x => !x))
            {
                if (options.RequireFullRotation) return fit;
                int current = 0, bestCount = 0, bestStart = 0;
                for (int i = 0; i < CrankSteps * 2; i++)
                {
                    if (valid[i % CrankSteps]) { current++; if (current > bestCount && current <= CrankSteps) { bestCount = current; bestStart = i - current + 1; } }
                    else current = 0;
                }
                start = bestStart % CrankSteps; count = bestCount;
                if (count < 3) return fit;
            }
            double minMu = 90;
            for (int i = 0; i < count; i++) minMu = Math.Min(minMu, muValues[(start + i) % CrankSteps]);
            if (count < CrankSteps) minMu = 0; // the ends of a limited input range are toggle positions
            else
                foreach (double distance in new[] { d + 1, Math.Abs(d - 1) })
                {
                    double cosine = (r3 * r3 + r4 * r4 - distance * distance) / (2 * r3 * r4);
                    double angle = Math.Acos(Math.Max(-1, Math.Min(1, cosine))) * 180 / Math.PI;
                    minMu = Math.Min(minMu, Math.Min(angle, 180 - angle));
                }
            double[] pathX = cx, pathY = cy;
            if (count < CrankSteps)
            {
                // Locate the true circle-intersection boundaries, then sample the whole forward and return arc.
                double step = 2 * Math.PI / CrankSteps;
                Func<double, bool> assembles = angle =>
                {
                    double distance = Math.Sqrt(d * d + 1 - 2 * d * Math.Cos(angle));
                    return distance <= r3 + r4 && distance >= Math.Abs(r3 - r4);
                };
                double leftOutside = (start - 1) * step, leftInside = start * step;
                double rightInside = (start + count - 1) * step, rightOutside = (start + count) * step;
                for (int i = 0; i < 40; i++)
                {
                    double mid = (leftOutside + leftInside) / 2;
                    if (assembles(mid)) leftInside = mid; else leftOutside = mid;
                    mid = (rightInside + rightOutside) / 2;
                    if (assembles(mid)) rightInside = mid; else rightOutside = mid;
                }
                pathX = new double[CrankSteps * 2 - 2]; pathY = new double[pathX.Length];
                for (int i = 0; i < CrankSteps; i++)
                {
                    double th = leftInside + (rightInside - leftInside) * i / (CrankSteps - 1);
                    double ax = Math.Cos(th), ay = Math.Sin(th), ex = ax - d, ey = ay;
                    double dist2 = ex * ex + ey * ey, dist = Math.Sqrt(dist2);
                    double along = (dist2 + r4 * r4 - r3 * r3) / (2 * dist);
                    double h = Math.Sqrt(Math.Max(0, r4 * r4 - along * along));
                    double bx = d + (along * ex - branch * h * ey) / dist;
                    double by = (along * ey + branch * h * ex) / dist;
                    double tx = (bx - ax) / r3, ty = (by - ay) / r3;
                    pathX[i] = ax + u * tx - v * ty; pathY[i] = ay + u * ty + v * tx;
                }
                for (int i = CrankSteps; i < pathX.Length; i++)
                {
                    int j = pathX.Length - i;
                    pathX[i] = pathX[j]; pathY[i] = pathY[j];
                }
            }

            double[] zx = new double[Samples], zy = new double[Samples];
            if (!Resample(pathX, pathY, pathX.Length, zx, zy)) return fit;
            double mx = 0, my = 0, zz = 0;
            for (int i = 0; i < Samples; i++) { mx += zx[i]; my += zy[i]; }
            mx /= Samples; my /= Samples;
            for (int i = 0; i < Samples; i++) { zx[i] -= mx; zy[i] -= my; zz += zx[i] * zx[i] + zy[i] * zy[i]; }
            if (zz < 1e-12) return fit;

            double best = -1, bestRe = 0, bestIm = 0; int bestShift = 0, bestDirection = 1;
            for (int direction = 1; direction >= -1; direction -= 2)
            {
                if (options.SameDirection && direction < 0) continue;
                for (int shift = 0; shift < Samples; shift++)
                {
                    double re = 0, im = 0;
                    int j = shift;
                    for (int k = 0; k < Samples; k++)
                    {
                        // conj(z_k) * w_j
                        re += zx[k] * target.X[j] + zy[k] * target.Y[j];
                        im += zx[k] * target.Y[j] - zy[k] * target.X[j];
                        j += direction;
                        if (j == Samples) j = 0; else if (j < 0) j = Samples - 1;
                    }
                    double m = re * re + im * im;
                    if (m > best) { best = m; bestRe = re; bestIm = im; bestShift = shift; bestDirection = direction; }
                }
            }
            double rest = Math.Max(0, target.SumSq - best / zz);
            fit.Relative = Math.Sqrt(rest / target.SumSq);
            fit.MinTrans = minMu;
            fit.Ar = bestRe / zz; fit.Ai = bestIm / zz;
            fit.MeanX = mx; fit.MeanY = my;
            double maxError = 0;
            for (int k = 0; k < Samples; k++)
            {
                int j = (bestShift + bestDirection * k + Samples * 2) % Samples;
                double dx = fit.Ar * zx[k] - fit.Ai * zy[k] - target.X[j];
                double dy = fit.Ai * zx[k] + fit.Ar * zy[k] - target.Y[j];
                maxError = Math.Max(maxError, Math.Sqrt(dx * dx + dy * dy));
            }
            fit.MaxError = maxError;
            double scale = Math.Sqrt(fit.Ar * fit.Ar + fit.Ai * fit.Ai);
            double maxLink = Math.Max(Math.Max(d, 1), Math.Max(r3, r4));
            double minLink = Math.Min(Math.Min(d, 1), Math.Min(r3, r4));
            List<string> violations = new List<string>(); double penalty = 0;
            if (options.SameDirection && count < CrankSteps) { violations.Add("Traversal direction"); penalty += 1; }
            if (minMu < options.MinTransmissionDeg) { violations.Add("Minimum transmission angle"); penalty += (options.MinTransmissionDeg - minMu) / Math.Max(1, options.MinTransmissionDeg); }
            if (maxLink / minLink > options.MaxLinkRatio) { violations.Add("Link length ratio"); penalty += maxLink / minLink / options.MaxLinkRatio - 1; }
            if (maxLink * scale > options.MaxLength) { violations.Add("Maximum link length"); penalty += maxLink * scale / options.MaxLength - 1; }
            if (minLink * scale < Linkage.MinLength || maxLink * scale > Linkage.MaxLength || Math.Sqrt(u * u + v * v) * scale > Linkage.MaxLength)
            { violations.Add("Editor size limits"); penalty += 1; }
            fit.Violations = string.Join(", ", violations);
            fit.Cost = violations.Count == 0 ? fit.Relative : 2 + penalty + 0.01 * fit.Relative;
            return fit;
        }

        /// <summary>Turn a normalised shape plus its fitted similarity into a real linkage in the drawing plane.</summary>
        static Linkage Build(double[] g, int branch, Fit fit, Target target)
        {
            double scale = Math.Sqrt(fit.Ar * fit.Ar + fit.Ai * fit.Ai);
            Linkage m = new Linkage
            {
                D = g[0] * scale, R2 = scale, R3 = g[1] * scale, R4 = g[2] * scale,
                P = Math.Sqrt(g[3] * g[3] + g[4] * g[4]) * scale, Delta = Math.Atan2(g[4], g[3]),
                Branch = branch, Phi = Math.Atan2(fit.Ai, fit.Ar)
            };
            // O2 is the origin of the unscaled frame: world = a * (0 - meanZ) + meanW
            m.Ox = target.MeanX - (fit.Ar * fit.MeanX - fit.Ai * fit.MeanY);
            m.Oy = target.MeanY - (fit.Ar * fit.MeanY + fit.Ai * fit.MeanX);
            return m;
        }

        // ------------------------------------------------------------ search

        /// <param name="points">Closed target path, exactly <see cref="Samples"/> points (see Prepare).</param>
        /// <param name="report">Called from the worker thread whenever there is news; may be null.</param>
        /// <returns>The best design, or null if cancelled before anything usable was found.</returns>
        public static PathResult Run(PointF[] points, PathOptions options, Action<PathResult> report, CancellationToken cancel)
        {
            if (points == null || points.Length != Samples) throw new ArgumentException(Loc.F("The target must have {0} points.", Samples));
            Target target = new Target(points);
            if (target.SumSq < 1e-9) throw new ArgumentException(Loc.T("The target path is a single point."));

            PathResult best = null;
            double bestCost = double.MaxValue;
            List<KeyValuePair<double, PathResult>> candidates = new List<KeyValuePair<double, PathResult>>();
            List<double> convergence = new List<double>();
            for (int run = 0; run < options.Runs && !cancel.IsCancellationRequested; run++)
            {
                Random rnd = new Random(options.Seed + 7919 * run);
                int n = options.Population;
                double[][] pop = new double[n][];
                int[] branch = new int[n];
                Fit[] fit = new Fit[n];
                for (int i = 0; i < n; i++)
                {
                    branch[i] = i % 2 == 0 ? 1 : -1;
                    // start from shapes whose crank can rotate fully
                    for (int attempt = 0; ; attempt++)
                    {
                        double[] g = new double[Dim];
                        for (int k = 0; k < Dim; k++) g[k] = Low[k] + rnd.NextDouble() * (High[k] - Low[k]);
                        pop[i] = g;
                        if (!options.RequireFullRotation || Linkage.InputRotatesFully(g[0], 1, g[1], g[2]) || attempt > 200) break;
                    }
                }
                Parallel.For(0, n, i => fit[i] = Evaluate(pop[i], branch[i], target, options));

                double[][] trial = new double[n][];
                int[] trialBranch = new int[n];
                Fit[] trialFit = new Fit[n];
                for (int gen = 1; gen <= options.Generations && !cancel.IsCancellationRequested; gen++)
                {
                    int leader = 0;
                    for (int i = 1; i < n; i++) if (fit[i].Cost < fit[leader].Cost) leader = i;
                    for (int i = 0; i < n; i++)          // random numbers are drawn here, on one thread: same seed, same result
                    {
                        int a, b, c;
                        do a = rnd.Next(n); while (a == i);
                        do b = rnd.Next(n); while (b == i || b == a);
                        do c = rnd.Next(n); while (c == i || c == a || c == b);
                        // half of the trials move around the current leader (faster), half around a random member (broader)
                        bool nearLeader = rnd.NextDouble() < 0.5;
                        int basis = nearLeader ? leader : a;
                        double f = 0.4 + 0.5 * rnd.NextDouble();
                        double[] g = new double[Dim];
                        int forced = rnd.Next(Dim);
                        for (int k = 0; k < Dim; k++)
                        {
                            if (k == forced || rnd.NextDouble() < 0.9)
                            {
                                double value = pop[basis][k] + f * (pop[b][k] - pop[c][k]);
                                if (value < Low[k]) value = (Low[k] + pop[i][k]) / 2;
                                if (value > High[k]) value = (High[k] + pop[i][k]) / 2;
                                g[k] = value;
                            }
                            else g[k] = pop[i][k];
                        }
                        trial[i] = g;
                        trialBranch[i] = branch[basis];
                        if (rnd.NextDouble() < 0.05) trialBranch[i] = -trialBranch[i];
                    }
                    Parallel.For(0, n, i => trialFit[i] = Evaluate(trial[i], trialBranch[i], target, options));
                    for (int i = 0; i < n; i++)
                        if (trialFit[i].Cost <= fit[i].Cost) { pop[i] = trial[i]; branch[i] = trialBranch[i]; fit[i] = trialFit[i]; }

                    if (gen % 10 == 0 || gen == options.Generations)
                    {
                        leader = 0;
                        for (int i = 1; i < n; i++) if (fit[i].Cost < fit[leader].Cost) leader = i;
                        if (fit[leader].Cost < bestCost && fit[leader].Relative < 1e8)
                        {
                            bestCost = fit[leader].Cost;
                            best = Snapshot(pop[leader], branch[leader], fit[leader], target);
                        }
                        for (int i = 0; i < n; i++) if (fit[i].Relative < 1e8) KeepCandidate(candidates, fit[i].Cost, Snapshot(pop[i], branch[i], fit[i], target));
                        if (best != null) convergence.Add(best.RmsError);
                        Publish(report, best, gen, options, run, candidates, convergence);
                    }
                }

                // local refinement of the best member of this run
                int top = 0;
                for (int i = 1; i < n; i++) if (fit[i].Cost < fit[top].Cost) top = i;
                if (fit[top].Relative < 1e8)
                {
                    double[] refined = NelderMead(pop[top], branch[top], target, options, cancel);
                    Fit f = Evaluate(refined, branch[top], target, options);
                    if (f.Cost < bestCost)
                    {
                        bestCost = f.Cost;
                        best = Snapshot(refined, branch[top], f, target);
                    }
                    if (f.Relative < 1e8) KeepCandidate(candidates, f.Cost, Snapshot(refined, branch[top], f, target));
                    if (best != null) convergence.Add(best.RmsError);
                    Publish(report, best, options.Generations, options, run, candidates, convergence);
                }
            }
            if (best != null) { best.Candidates = CandidateCopies(candidates); best.Convergence = new List<double>(convergence); best.Evaluations = Interlocked.Read(ref target.Evaluations); }
            return best;
        }

        static void KeepCandidate(List<KeyValuePair<double, PathResult>> candidates, double cost, PathResult result)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                Linkage a = candidates[i].Value.Model, b = result.Model;
                double distance = Math.Abs(a.D - b.D) / Math.Max(1, b.D) + Math.Abs(a.R2 - b.R2) / Math.Max(1, b.R2) +
                    Math.Abs(a.R3 - b.R3) / Math.Max(1, b.R3) + Math.Abs(a.R4 - b.R4) / Math.Max(1, b.R4) +
                    Math.Abs(a.P - b.P) / Math.Max(1, b.P) + Math.Abs(Math.IEEERemainder(a.Delta - b.Delta, 2 * Math.PI));
                if (a.Branch == b.Branch && distance < 0.05)
                {
                    if (cost >= candidates[i].Key) return;
                    candidates.RemoveAt(i); break;
                }
            }
            candidates.Add(new KeyValuePair<double, PathResult>(cost, result));
            candidates.Sort((a, b) => a.Key.CompareTo(b.Key));
            if (candidates.Count > 5) candidates.RemoveAt(candidates.Count - 1);
        }

        static List<PathResult> CandidateCopies(List<KeyValuePair<double, PathResult>> candidates)
        {
            List<PathResult> copy = new List<PathResult>();
            foreach (KeyValuePair<double, PathResult> c in candidates) copy.Add(c.Value);
            return copy;
        }

        static PathResult Snapshot(double[] g, int branch, Fit fit, Target target)
        {
            return new PathResult
            {
                Model = Build(g, branch, fit, target),
                RelativeError = fit.Relative,
                RmsError = fit.Relative * Math.Sqrt(target.SumSq / Samples),
                MaxError = fit.MaxError, MinTransDeg = fit.MinTrans, Violations = fit.Violations
            };
        }

        internal static PathResult EvaluateShapeForTest(Linkage m, PointF[] points, PathOptions options)
        {
            Target target = new Target(points);
            double[] shape = { m.D / m.R2, m.R3 / m.R2, m.R4 / m.R2, m.P * Math.Cos(m.Delta) / m.R2, m.P * Math.Sin(m.Delta) / m.R2 };
            Fit fit = Evaluate(shape, m.Branch, target, options);
            return fit.Relative < 1e8 ? Snapshot(shape, m.Branch, fit, target) : null;
        }

        static void Publish(Action<PathResult> report, PathResult best, int generation, PathOptions options, int run,
                            List<KeyValuePair<double, PathResult>> candidates, List<double> convergence)
        {
            if (report == null || best == null) return;
            report(new PathResult
            {
                Model = best.Model.Clone(), RmsError = best.RmsError, MaxError = best.MaxError, RelativeError = best.RelativeError, MinTransDeg = best.MinTransDeg, Violations = best.Violations,
                Generation = generation, Generations = options.Generations, Run = run + 1, Runs = options.Runs,
                Candidates = CandidateCopies(candidates), Convergence = new List<double>(convergence)
            });
        }

        /// <summary>Nelder-Mead downhill simplex: reflect the worst corner of a small simplex until it collapses on a minimum.</summary>
        static double[] NelderMead(double[] start, int branch, Target target, PathOptions options, CancellationToken cancel)
        {
            Func<double[], double> cost = g =>
            {
                for (int k = 0; k < Dim; k++) if (g[k] < Low[k] || g[k] > High[k]) return 1e9;
                return Evaluate(g, branch, target, options).Cost;
            };
            double[][] s = new double[Dim + 1][];
            double[] value = new double[Dim + 1];
            for (int i = 0; i <= Dim; i++)
            {
                s[i] = (double[])start.Clone();
                if (i > 0) s[i][i - 1] += s[i][i - 1] + 0.05 > High[i - 1] ? -0.05 : 0.05;
                value[i] = cost(s[i]);
            }
            for (int it = 0; it < 600 && !cancel.IsCancellationRequested; it++)
            {
                Array.Sort(value, s);
                if (value[Dim] - value[0] < 1e-10) break;
                double[] centre = new double[Dim];
                for (int i = 0; i < Dim; i++) for (int k = 0; k < Dim; k++) centre[k] += s[i][k] / Dim;
                double[] reflected = Along(centre, s[Dim], -1);
                double fr = cost(reflected);
                if (fr < value[0])
                {
                    double[] expanded = Along(centre, s[Dim], -2);
                    double fe = cost(expanded);
                    if (fe < fr) { s[Dim] = expanded; value[Dim] = fe; } else { s[Dim] = reflected; value[Dim] = fr; }
                }
                else if (fr < value[Dim - 1]) { s[Dim] = reflected; value[Dim] = fr; }
                else
                {
                    double[] contracted = Along(centre, s[Dim], 0.5);
                    double fc = cost(contracted);
                    if (fc < value[Dim]) { s[Dim] = contracted; value[Dim] = fc; }
                    else
                        for (int i = 1; i <= Dim; i++) { s[i] = Along(s[0], s[i], 0.5); value[i] = cost(s[i]); }
                }
            }
            Array.Sort(value, s);
            return s[0];
        }

        static double[] Along(double[] from, double[] to, double t)
        {
            double[] r = new double[from.Length];
            for (int k = 0; k < r.Length; k++) r[k] = from[k] + t * (to[k] - from[k]);
            return r;
        }

        // ------------------------------------------------------------ built-in target shapes

        public static readonly string[] ShapeNames = { "Ellipse", "Rounded rectangle", "D shape (flat bottom)", "Kidney (bean)", "Teardrop", "Figure eight" };

        /// <summary>A named closed curve around the origin, roughly 120 units wide.</summary>
        public static List<PointF> Shape(string name)
        {
            List<PointF> pts = new List<PointF>();
            for (int i = 0; i < 240; i++)
            {
                double t = 2 * Math.PI * i / 240, c = Math.Cos(t), s = Math.Sin(t), x, y;
                switch (name)
                {
                    case "Rounded rectangle":
                        x = 60 * Math.Sign(c) * Math.Pow(Math.Abs(c), 0.4); y = 35 * Math.Sign(s) * Math.Pow(Math.Abs(s), 0.4); break;
                    case "D shape (flat bottom)":
                        x = 60 * c; y = s >= 0 ? 55 * s - 15 : 6 * s - 15; break;
                    case "Kidney (bean)":
                        x = 60 * c; y = 30 * s + 22 * (c * c - 0.5); break;
                    case "Teardrop":
                        x = 60 * c; y = 38 * s * Math.Sin(t / 2); break;
                    case "Figure eight":
                        x = 60 * s; y = 30 * Math.Sin(2 * t); break;
                    default:
                        x = 60 * c; y = 32 * s; break;
                }
                pts.Add(new PointF((float)x, (float)y));
            }
            return pts;
        }

        /// <summary>The coupler curve of an existing mechanism as a target (used by the test and the "copy curve" button).</summary>
        public static List<PointF> CouplerCurve(Linkage m, int steps)
        {
            List<PointF> pts = new List<PointF>();
            for (int i = 0; i < steps; i++)
            {
                Pose p = m.Solve(2 * Math.PI * i / steps);
                if (!p.Valid) return null;          // the crank cannot turn fully: the curve is not one closed loop
                double x, y;
                m.ToWorld(p.Px, p.Py, out x, out y);
                pts.Add(new PointF((float)x, (float)y));
            }
            return pts;
        }
    }
}

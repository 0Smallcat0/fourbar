using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;

namespace FourBar
{
    public sealed class RequirementLimits
    {
        public bool FullRotation = true, Transmission = true, Path = true, Stroke = true, Torque = true, Reaction = true, Fluctuation = true, NoDeadPoints = true;
        public double MinTransmission = 40, MaxRms = 1, MaxPathError = 2, MinStroke = 60, StrokeDeviation = 1;
        public double MaxTorque = 2, MaxReaction = 100, MaxFluctuation = 0.2;
        public RequirementLimits Clone() { return (RequirementLimits)MemberwiseClone(); }
    }

    public sealed class RequirementRow
    {
        public string Name, Value, Limit, Method;
        public bool? Passed;
        public bool Enabled;

        /// <summary>The row as shown to the user: requirement, status, value, limit, method (translated).</summary>
        public string[] Cells()
        {
            string status = !Passed.HasValue ? Loc.T("NOT CHECKED") : Loc.T(Passed.Value ? "PASS" : "FAIL");
            return new[]
            {
                Loc.T(Name), status, Value == "yes" || Value == "no" ? Loc.T(Value) : Value, Limit == "required" ? Loc.T(Limit) : Limit,
                Method.StartsWith("cycle samples=") ? Loc.T("sampled at") + " " + Method.Substring(14) + " " + Loc.T("positions") : Loc.T(Method)
            };
        }
    }

    public static class Requirements
    {
        public const int Samples = 360;
        static string Number(double v) { return v.ToString("F3", System.Globalization.CultureInfo.InvariantCulture); }
        static RequirementRow Row(string name, bool enabled, bool? pass, string value, string limit, string method)
        { return new RequirementRow { Name = name, Enabled = enabled, Passed = enabled ? pass : null, Value = value, Limit = limit, Method = method }; }

        public static string Overall(IList<RequirementRow> rows)
        {
            bool any = false, missing = false;
            foreach (RequirementRow row in rows)
            {
                if (!row.Enabled) continue;
                any = true;
                if (!row.Passed.HasValue) missing = true;
                else if (!row.Passed.Value) return "Overall: FAIL";
            }
            return !any || missing ? "Overall: NOT CHECKED" : "Overall: PASS";
        }

        public static List<RequirementRow> Check(Linkage m, MotorResult simulation, CancellationToken cancel)
        {
            RequirementLimits limits = m.Requirements;
            List<RequirementRow> rows = new List<RequirementRow>();
            bool full = Linkage.InputRotatesFully(m.D, m.R2, m.R3, m.R4);
            rows.Add(Row("Full crank rotation", limits.FullRotation, full, full ? "yes" : "no", "required", "analytic"));
            int dead = DeadPoints(m);
            double minMu = 90, peakTorque = 0, peakReaction = 0;
            bool dynamicsValid = true; int valid = 0;
            PointF[] points = new PointF[Samples];
            PointF[] localPoints = new PointF[Samples];
            bool[] assembled = new bool[Samples];
            DynamicsParameters d = m.Dynamics;
            for (int i = 0; i < Samples; i++)
            {
                cancel.ThrowIfCancellationRequested();
                double q = 2 * Math.PI * i / Samples;
                Pose pose = m.Solve(q);
                if (!pose.Valid) { dynamicsValid = false; continue; }
                assembled[i] = true;
                valid++; minMu = Math.Min(minMu, pose.EffectiveTransmissionDeg);
                double x, y; m.ToWorld(pose.Px, pose.Py, out x, out y); points[i] = new PointF((float)x, (float)y);
                localPoints[i] = new PointF((float)pose.Px, (float)pose.Py);
                DynamicsResult r = Dynamics.Solve(m, d, q, d.Rpm * 2 * Math.PI / 60);
                if (!r.Valid) { dynamicsValid = false; continue; }
                peakTorque = Math.Max(peakTorque, Math.Abs(r.InputTorque));
                peakReaction = Math.Max(peakReaction, Math.Max(Math.Max(Hypot(r.O2X, r.O2Y), Hypot(r.AX, r.AY)), Math.Max(Hypot(r.BX, r.BY), Hypot(r.O4X, r.O4Y))));
            }
            string sampled = "sampled at 360 positions";
            rows.Add(Row("Dead points", limits.NoDeadPoints, valid > 0 ? dead == 0 : null, valid > 0 ? dead.ToString() : "—", "0", "analytic"));
            if (dead > 0 && valid > 0) minMu = 0;
            rows.Add(Row("Minimum transmission angle", limits.Transmission, valid > 0 ? minMu >= limits.MinTransmission : null, valid > 0 ? Number(minMu) + " deg" : "—", ">= " + Number(limits.MinTransmission) + " deg", "sampled at 360 positions plus analytic dead points"));
            double rms = double.NaN, max = double.NaN;
            PointF[] pathPoints = valid == Samples ? points : PartialCurve(points, assembled);
            bool path = pathPoints != null && m.TargetPath != null && MatchPath(pathPoints, m.TargetPath, out rms, out max);
            if (!path) { rms = max = double.NaN; }
            rows.Add(Row("Path RMS error", limits.Path, path ? rms <= limits.MaxRms : null, path ? Number(rms) + " mm" : "—", "<= " + Number(limits.MaxRms) + " mm", "sampled at 64 matched positions"));
            rows.Add(Row("Path maximum error", limits.Path, path ? max <= limits.MaxPathError : null, path ? Number(max) + " mm" : "—", "<= " + Number(limits.MaxPathError) + " mm", "sampled at 64 matched positions"));
            double stroke = double.NaN;
            if (limits.Stroke && full && valid == Samples) stroke = LongestStroke(localPoints, limits.StrokeDeviation, cancel);
            else if (limits.Stroke && valid > 1 && valid < Samples)
            {
                int firstGap = Array.FindIndex(assembled, v => !v); List<PointF> segment = new List<PointF>(); stroke = 0;
                for (int i = 1; i <= Samples; i++)
                {
                    int index = (firstGap + i) % Samples;
                    if (assembled[index]) segment.Add(localPoints[index]);
                    else { if (segment.Count > 1) stroke = Math.Max(stroke, LongestStroke(segment.ToArray(), limits.StrokeDeviation, cancel, false)); segment.Clear(); }
                }
            }
            bool haveStroke = double.IsFinite(stroke);
            rows.Add(Row("Straight working stroke", limits.Stroke, haveStroke ? stroke >= limits.MinStroke : null, haveStroke ? Number(stroke) + " mm" : "—", ">= " + Number(limits.MinStroke) + " mm; <= " + Number(limits.StrokeDeviation) + " mm", sampled));
            rows.Add(Row("Peak input torque", limits.Torque, dynamicsValid && valid == Samples ? peakTorque <= limits.MaxTorque : null, dynamicsValid && valid == Samples ? Number(peakTorque) + " N·m" : "—", "<= " + Number(limits.MaxTorque) + " N·m", sampled));
            rows.Add(Row("Peak joint reaction", limits.Reaction, dynamicsValid && valid == Samples ? peakReaction <= limits.MaxReaction : null, dynamicsValid && valid == Samples ? Number(peakReaction) + " N" : "—", "<= " + Number(limits.MaxReaction) + " N", sampled));
            bool speed = simulation != null && simulation.Error == null && simulation.HasCycle && simulation.Steady;
            rows.Add(Row("Speed fluctuation", limits.Fluctuation, speed ? simulation.Fluctuation <= limits.MaxFluctuation : null, speed ? Number(simulation.Fluctuation) : "—", "<= " + Number(limits.MaxFluctuation), speed ? "cycle samples=" + simulation.CycleSamples : "last steady cycle"));
            return rows;
        }

        static double Hypot(double x, double y) { return Math.Sqrt(x * x + y * y); }

        static PointF[] PartialCurve(PointF[] points, bool[] valid)
        {
            int firstGap = Array.FindIndex(valid, v => !v); if (firstGap < 0) return points;
            List<PointF> best = new List<PointF>(), current = new List<PointF>();
            for (int i = 1; i <= points.Length; i++)
            {
                int index = (firstGap + i) % points.Length;
                if (valid[index]) current.Add(points[index]);
                else { if (current.Count > best.Count) best = new List<PointF>(current); current.Clear(); }
            }
            if (best.Count < 3) return null;
            int count = best.Count;
            for (int i = count - 2; i > 0; i--) best.Add(best[i]);
            return best.ToArray();
        }

        public static int DeadPoints(Linkage m)
        {
            List<double> angles = new List<double>();
            foreach (double distance in new[] { m.R3 + m.R4, Math.Abs(m.R3 - m.R4) })
            {
                double c = (m.D * m.D + m.R2 * m.R2 - distance * distance) / (2 * m.D * m.R2);
                if (c < -1 - 1e-12 || c > 1 + 1e-12) continue;
                double a = Math.Acos(Math.Max(-1, Math.Min(1, c)));
                foreach (double q in new[] { a, (2 * Math.PI - a) % (2 * Math.PI) })
                {
                    bool exists = false;
                    foreach (double old in angles) if (Math.Abs(Math.IEEERemainder(q - old, 2 * Math.PI)) < 1e-8) exists = true;
                    if (!exists) angles.Add(q);
                }
            }
            return angles.Count;
        }

        public static bool MatchPath(PointF[] curve, PointF[] target, out double rms, out double maximum)
        {
            rms = maximum = double.NaN;
            PointF[] a = PathSynthesis.Resample(curve, 64), b = PathSynthesis.Resample(target, 64);
            if (a == null || b == null) return false;
            double best = double.PositiveInfinity, bestMax = 0;
            foreach (PointF[] candidate in target.Length == 64 ? new[] { b, target } : new[] { b })
            {
            b = candidate;
            foreach (int direction in new[] { 1, -1 }) for (int shift = 0; shift < 64; shift++)
            {
                double numerator = 0, denominator = 0;
                for (int i = 0; i < 64; i++)
                {
                    PointF p = a[i], q = b[(shift + direction * i + 128) % 64], next = b[(shift + direction * i + 129) % 64];
                    double dx = (double)next.X - q.X, dy = (double)next.Y - q.Y;
                    numerator += (p.X - q.X) * dx + (p.Y - q.Y) * dy; denominator += dx * dx + dy * dy;
                }
                double phase = denominator > 0 ? Math.Max(0, Math.Min(1, numerator / denominator)) : 0;
                double sum = 0, max = 0;
                for (int i = 0; i < 64; i++)
                {
                    PointF p = a[i], q = b[(shift + direction * i + 128) % 64], next = b[(shift + direction * i + 129) % 64];
                    double dist = Hypot(p.X - (q.X + phase * (next.X - q.X)), p.Y - (q.Y + phase * (next.Y - q.Y)));
                    sum += dist * dist; max = Math.Max(max, dist);
                }
                if (sum < best) { best = sum; bestMax = max; }
            }
            }
            rms = Math.Sqrt(best / 64); maximum = bestMax; return true;
        }

        /// <summary>Largest projected extent of any contiguous sampled arc whose maximum orthogonal deviation from its least-squares line is within the limit.</summary>
        public static double LongestStroke(PointF[] points, double deviation, CancellationToken cancel, bool closed = true)
        {
            int n = points.Length; double best = 0;
            for (int start = 0; start < n; start++)
            {
                cancel.ThrowIfCancellationRequested();
                double sx = 0, sy = 0, sxx = 0, syy = 0, sxy = 0;
                double originX = points[start].X, originY = points[start].Y;
                for (int count = 1; count <= (closed ? n : n - start); count++)
                {
                    PointF p = points[(start + count - 1) % n]; double px = p.X - originX, py = p.Y - originY;
                    sx += px; sy += py; sxx += px * px; syy += py * py; sxy += px * py;
                    if (count < 2) continue;
                    double mx = sx / count, my = sy / count, xx = sxx / count - mx * mx, yy = syy / count - my * my, xy = sxy / count - mx * my;
                    double angle = 0.5 * Math.Atan2(2 * xy, xx - yy), c = Math.Cos(angle), s = Math.Sin(angle);
                    double min = double.PositiveInfinity, max = double.NegativeInfinity; bool fits = true;
                    for (int k = 0; k < count; k++)
                    {
                        PointF v = points[(start + k) % n]; double dx = v.X - originX - mx, dy = v.Y - originY - my;
                        if (Math.Abs(-s * dx + c * dy) > deviation + 1e-9) { fits = false; break; }
                        double along = c * dx + s * dy; min = Math.Min(min, along); max = Math.Max(max, along);
                    }
                    if (fits) best = Math.Max(best, max - min);
                }
            }
            return best;
        }
    }
}

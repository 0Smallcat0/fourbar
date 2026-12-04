using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace FourBar
{
    /// <summary>
    /// "FourBar --bench folder": every number of the technical report, computed headless and deterministically (fixed seeds; only the wall
    /// times in seeds.csv vary). Files: benchmarks.csv (analytic, hand-derived, computed-only and textbook cases), convergence.csv, seeds.csv,
    /// feeder.csv, verification.csv and per-design curve files. The first line of each CSV names the columns with their units.
    /// </summary>
    public static class Benchmarks
    {
        static readonly CultureInfo C = CultureInfo.InvariantCulture;
        const double G = 9.80665;

        public static int Run(string folder)
        {
            Directory.CreateDirectory(folder);
            string json = TextbookFile();
            if (json == null) { Console.Error.WriteLine("benchmarks/textbook.json was not found next to the program or above it."); return 2; }
            File.WriteAllText(Path.Combine(folder, "benchmarks.csv"), BenchmarkCsv(Cases(File.ReadAllText(json))));
            File.WriteAllText(Path.Combine(folder, "convergence.csv"), Convergence(CaseStudy.DesignC()));
            File.WriteAllText(Path.Combine(folder, "seeds.csv"), Seeds(20));
            Linkage[] designs = Feeder(folder);
            if (designs[2] != null) File.WriteAllText(Path.Combine(folder, "verification.csv"), VerificationCsv(designs[2]));
            else File.WriteAllText(Path.Combine(folder, "verification.csv"), "check,status\n,no feasible design C was found: nothing to verify\n");
            return 0;
        }

        /// <summary>benchmarks/textbook.json beside the program (copied at build) or in a folder above it (the repository).</summary>
        public static string TextbookFile()
        {
            string beside = Path.Combine(AppContext.BaseDirectory, "benchmarks", "textbook.json");
            if (File.Exists(beside)) return beside;
            for (DirectoryInfo d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            {
                string f = Path.Combine(d.FullName, "benchmarks", "textbook.json");
                if (File.Exists(f)) return f;
            }
            return null;
        }

        // ---------------------------------------------------------------- benchmark rows

        public sealed class Row
        {
            public string Case, Quantity, Unit, Reference, Source, Verdict;
            public double Value, Residual = double.NaN, Tolerance = double.NaN, ReferenceValue = double.NaN;
            public bool Analytic;     // analytic or hand-derived (the self test requires these to pass)
        }

        static Row Compare(string c, string quantity, string unit, double reference, double value, double tolerance, string source, bool analytic = true)
        {
            double residual = value - reference;
            return new Row
            {
                Case = c, Quantity = quantity, Unit = unit, Reference = Num(reference), ReferenceValue = reference, Value = value, Residual = residual,
                Tolerance = tolerance, Source = source, Analytic = analytic, Verdict = Math.Abs(residual) <= tolerance ? "PASS" : "FAIL"
            };
        }

        static Row Computed(string c, string quantity, string unit, double value, string reference, string source)
        {
            return new Row { Case = c, Quantity = quantity, Unit = unit, Reference = reference, Value = value, Source = source, Verdict = "COMPUTED (no published value)" };
        }

        public static List<Row> Cases(string textbookJson)
        {
            List<Row> rows = new List<Row>();
            Parallelogram(rows);
            StaticTorque(rows);
            Hoeken(rows);
            rows.AddRange(Textbook(textbookJson));
            return rows;
        }

        public static string BenchmarkCsv(List<Row> rows)
        {
            StringBuilder sb = new StringBuilder("case,quantity,unit,reference_value,fourbar_value,residual (fourbar - reference; unit),tolerance (unit),verdict,source\n");
            foreach (Row r in rows)
                Line(sb, r.Case, r.Quantity, r.Unit, r.Reference, Num(r.Value), Num(r.Residual), Num(r.Tolerance), r.Verdict, r.Source);
            return sb.ToString();
        }

        /// <summary>
        /// Parallelogram (ground 100 = coupler 100, crank 50 = rocker 50 mm): the coupler translates, so exactly theta4 = theta2, theta3 = 0,
        /// omega3 = alpha3 = 0, omega4 = omega2, alpha4 = alpha2, and every coupler point moves like A: a circle of the crank radius about
        /// O2 + P (cos delta, sin delta), with speed r2 omega2 and acceleration r2 sqrt(omega2^4 + alpha2^2). The parallelogram is the branch on
        /// which B - O4 = A - O2; B is then right of the line O4->A while A is above the ground line (branch -1) and left of it below (branch +1).
        /// Tolerance: round-off, 1e-9 of the size of the quantity.
        /// </summary>
        static void Parallelogram(List<Row> rows)
        {
            const string source = "analytic: the coupler of a parallelogram linkage translates";
            const double omega = 10;
            foreach (double alpha2 in new[] { 0.0, 25.0 })
                foreach (double deg in new[] { 30.0, 75, 120, 165, 210, 255, 300, 345 })
                {
                    double q = deg * Math.PI / 180;
                    Linkage m = new Linkage { D = 100, R2 = 50, R3 = 100, R4 = 50, P = 50, Delta = 0.9, Branch = Math.Sin(q) > 0 ? -1 : 1 };
                    Pose p = m.Solve(q);
                    string c = "parallelogram 100/50/100/50 mm, theta2 = " + deg + " deg, omega2 = " + omega + " rad/s, alpha2 = " + alpha2 + " rad/s^2";
                    double w3 = p.Omega3 * omega, w4 = p.Omega4 * omega;
                    double a3 = p.Alpha3 * omega * omega + p.Omega3 * alpha2, a4 = p.Alpha4 * omega * omega + p.Omega4 * alpha2;
                    double t4 = Math.IEEERemainder(p.Theta4 - q, 2 * Math.PI) * 180 / Math.PI;
                    rows.Add(Compare(c, "theta4 - theta2", "deg", 0, t4, 1e-9 * 360, source));
                    rows.Add(Compare(c, "theta3", "deg", 0, Math.IEEERemainder(p.Theta3, 2 * Math.PI) * 180 / Math.PI, 1e-9 * 360, source));
                    rows.Add(Compare(c, "omega3", "rad/s", 0, w3, 1e-9 * omega, source));
                    rows.Add(Compare(c, "omega4", "rad/s", omega, w4, 1e-9 * omega, source));
                    rows.Add(Compare(c, "alpha3", "rad/s^2", 0, a3, 1e-9 * (omega * omega + alpha2), source));
                    rows.Add(Compare(c, "alpha4", "rad/s^2", alpha2, a4, 1e-9 * (omega * omega + alpha2), source));
                    double cx = m.P * Math.Cos(m.Delta), cy = m.P * Math.Sin(m.Delta);
                    rows.Add(Compare(c, "distance of P from the circle centre", "mm", m.R2, Math.Sqrt((p.Px - cx) * (p.Px - cx) + (p.Py - cy) * (p.Py - cy)), 1e-9 * m.R2, source));
                    double vx = p.VPx * omega, vy = p.VPy * omega;
                    rows.Add(Compare(c, "speed of P", "mm/s", m.R2 * omega, Math.Sqrt(vx * vx + vy * vy), 1e-9 * m.R2 * omega, source));
                    double ax = p.APx * omega * omega + p.VPx * alpha2, ay = p.APy * omega * omega + p.VPy * alpha2;
                    double aRef = m.R2 * Math.Sqrt(Math.Pow(omega, 4) + alpha2 * alpha2);
                    rows.Add(Compare(c, "acceleration of P", "mm/s^2", aRef, Math.Sqrt(ax * ax + ay * ay), 1e-9 * aRef, source));
                }
        }

        /// <summary>
        /// Static input torque (crank at rest, omega2 = alpha2 = 0) derived by hand with virtual work, T_in d(theta2) + sum F . dr = 0, where T_in
        /// is the motor torque on the crank (counter-clockwise positive):
        /// (1) parallelogram, massless links, payload m at P, gravity: P moves like A, dP = r2 (-sin q, cos q) dq, so T_in = m g r2 cos q.
        /// (2) parallelogram, massless, rocker load torque T_L: omega4 = omega2, so T_in = -T_L.
        /// (3) parallelogram, massless, horizontal force F_x at P: T_in = -F_x * (-r2 sin q) = F_x r2 sin q.
        /// (4) crank-rocker, only the crank has mass m2 with its centre at r2 / 2, gravity: T_in = m2 g (r2 / 2) cos q (the coupler and the
        ///     rocker carry no load, so the joint forces at A and B are zero).
        /// Lengths in m. Tolerance: round-off, 1e-9 of the torque scale.
        /// </summary>
        static void StaticTorque(List<Row> rows)
        {
            const string source = "hand derivation by virtual work (comment in Benchmarks.StaticTorque)";
            foreach (double deg in new[] { 30.0, 120, 210, 300 })
            {
                double q = deg * Math.PI / 180;
                Linkage par = new Linkage { D = 100, R2 = 50, R3 = 100, R4 = 50, P = 50, Delta = 0.9, Branch = Math.Sin(q) > 0 ? -1 : 1 };
                double r2 = par.R2 / 1000;
                DynamicsParameters d = Massless(par);
                d.Payload = 2; d.Gravity = true;
                rows.Add(Compare("parallelogram 100/50/100/50 mm, massless, 2 kg payload at P, gravity, theta2 = " + deg + " deg", "static input torque", "N*m",
                    2 * G * r2 * Math.Cos(q), Dynamics.Solve(par, d, q, 0).InputTorque, 1e-9 * 2 * G * r2, source));
                d = Massless(par); d.LoadTorque = 3;
                rows.Add(Compare("parallelogram, massless, rocker load torque 3 N*m, theta2 = " + deg + " deg", "static input torque", "N*m",
                    -3, Dynamics.Solve(par, d, q, 0).InputTorque, 1e-9 * 3, source));
                d = Massless(par); d.ForceX = 50;
                rows.Add(Compare("parallelogram, massless, force 50 N along +x at P, theta2 = " + deg + " deg", "static input torque", "N*m",
                    50 * r2 * Math.Sin(q), Dynamics.Solve(par, d, q, 0).InputTorque, 1e-9 * 50 * r2, source));
                Linkage cr = new Linkage();
                d = Massless(cr); d.Crank.Mass = 1.5; d.Crank.Distance = cr.R2 / 2; d.Gravity = true;
                rows.Add(Compare("crank-rocker 100/40/90/70 mm, only the crank has mass (1.5 kg at r2/2), gravity, theta2 = " + deg + " deg", "static input torque", "N*m",
                    1.5 * G * cr.R2 / 2000 * Math.Cos(q), Dynamics.Solve(cr, d, q, 0).InputTorque, 1e-9 * 1.5 * G * cr.R2 / 2000, source));
            }
        }

        static DynamicsParameters Massless(Linkage m)
        {
            DynamicsParameters d = DynamicsParameters.Defaults(m);
            foreach (LinkMass l in new[] { d.Crank, d.Coupler, d.Rocker }) { l.Auto = false; l.Mass = 0; l.Inertia = 0; }
            d.Gravity = false;
            return d;
        }

        /// <summary>Hoeken linkage 2 : 1 : 2.5 : 2.5 with P on the coupler line at 5 from A (crank 40 mm): the program's own straightness and
        /// stroke numbers. Not a row of Norton Table 3-1 (no published deviation for exactly these ratios), so nothing is compared.</summary>
        static void Hoeken(List<Row> rows)
        {
            const string reference = "geometric ratios from Hoeken; no published value for these ratios";
            const string source = "computed by FourBar (720 crank positions; straight = within 1 mm of the least-squares line)";
            Linkage h = CaseStudy.Hoeken();
            StrokeInfo s = Stroke(Curve(h, 720), 1, CancellationToken.None);
            string c = "Hoeken 80/40/100/100 mm (2 : 1 : 2.5 : 2.5), P = 200 mm from A on the coupler line";
            rows.Add(Computed(c, "straight stroke length", "mm", s.Length, reference, source));
            rows.Add(Computed(c, "straight stroke / crank length", "-", s.Length / h.R2, reference, source));
            rows.Add(Computed(c, "crank-angle range of the stroke", "deg", s.Count * 360.0 / 720, reference, source));
            rows.Add(Computed(c, "maximum deviation from the line", "mm", s.MaxDeviation, reference, source));
            rows.Add(Computed(c, "RMS deviation from the line", "mm", s.RmsDeviation, reference, source));
            rows.Add(Computed(c, "maximum deviation / stroke", "%", 100 * s.MaxDeviation / s.Length, reference, source));
        }

        // ---------------------------------------------------------------- textbook cases

        /// <summary>One textbook case built as a FourBar design (mm, kg, N) with the crank angle, speed and acceleration of the book.</summary>
        public sealed class TextbookCase
        {
            public string Id, Source;
            public Linkage Model;
            public double Theta2, Omega2, Alpha2;
            public double LengthToMm, ForceToN;
            public string Length, Force;
            public List<string[]> Expected = new List<string[]>();     // quantity, printed, unit, note (or null)
        }

        public static List<TextbookCase> LoadTextbook(string json)
        {
            List<TextbookCase> list = new List<TextbookCase>();
            using (JsonDocument doc = JsonDocument.Parse(json))
                foreach (JsonElement e in doc.RootElement.GetProperty("cases").EnumerateArray())
                {
                    JsonElement skip;
                    if (e.TryGetProperty("skip", out skip) && skip.GetBoolean()) continue;
                    TextbookCase t = new TextbookCase { Id = e.GetProperty("id").GetString(), Source = e.GetProperty("source").GetString() };
                    JsonElement u = e.GetProperty("units");
                    t.Length = u.GetProperty("length").GetString(); t.Force = u.GetProperty("force").GetString();
                    t.LengthToMm = u.GetProperty("length_to_mm").GetDouble(); t.ForceToN = u.GetProperty("force_to_N").GetDouble();
                    double l = t.LengthToMm, lm = l / 1000, f = t.ForceToN;
                    JsonElement k = e.GetProperty("linkage");
                    string circuit = k.GetProperty("circuit").GetString();
                    if (circuit != "open" && circuit != "crossed") throw new FormatException(t.Id + ": circuit must be open or crossed");
                    Linkage m = new Linkage
                    {
                        D = k.GetProperty("ground").GetDouble() * l, R2 = k.GetProperty("crank").GetDouble() * l, R3 = k.GetProperty("coupler").GetDouble() * l,
                        R4 = k.GetProperty("rocker").GetDouble() * l, P = 0, Delta = 0, Branch = circuit == "open" ? -1 : 1
                    };
                    t.Theta2 = k.GetProperty("theta2_deg").GetDouble() * Math.PI / 180; t.Omega2 = k.GetProperty("omega2").GetDouble(); t.Alpha2 = k.GetProperty("alpha2").GetDouble();
                    DynamicsParameters d = Massless(m);
                    JsonElement masses, point, force, torque, gravity;
                    double massToKg = f / (lm), inertiaToSi = f * lm;     // force * time^2 / length and force * length * time^2
                    double cgX = 0, cgY = 0;
                    if (e.TryGetProperty("masses", out masses))
                    {
                        string[] names = { "crank", "coupler", "rocker" }; LinkMass[] links = { d.Crank, d.Coupler, d.Rocker };
                        for (int i = 0; i < 3; i++)
                        {
                            JsonElement x = masses.GetProperty(names[i]);
                            links[i].Mass = x.GetProperty("mass").GetDouble() * massToKg; links[i].Distance = x.GetProperty("cg_distance").GetDouble() * l;
                            links[i].Offset = x.GetProperty("cg_angle_deg").GetDouble() * Math.PI / 180; links[i].Inertia = x.GetProperty("inertia").GetDouble() * inertiaToSi;
                        }
                        cgX = d.Coupler.Distance * Math.Cos(d.Coupler.Offset); cgY = d.Coupler.Distance * Math.Sin(d.Coupler.Offset);
                    }
                    if (e.TryGetProperty("coupler_point", out point))
                    {
                        // in the frame of the coupler (x along A->B), measured from A
                        double r = point.GetProperty("distance").GetDouble() * l, a = point.GetProperty("angle_deg").GetDouble() * Math.PI / 180;
                        bool fromCg = point.GetProperty("from").GetString() == "coupler_cg";
                        double px = (fromCg ? cgX : 0) + r * Math.Cos(a), py = (fromCg ? cgY : 0) + r * Math.Sin(a);
                        m.P = Math.Sqrt(px * px + py * py); m.Delta = Math.Atan2(py, px);
                    }
                    if (e.TryGetProperty("external_force", out force))
                    {
                        double magnitude = force.GetProperty("magnitude").GetDouble() * f, a = force.GetProperty("angle_deg").GetDouble() * Math.PI / 180;
                        d.ForceX = magnitude * Math.Cos(a); d.ForceY = magnitude * Math.Sin(a);
                    }
                    if (e.TryGetProperty("rocker_torque", out torque)) d.LoadTorque = torque.GetDouble() * f * lm;
                    d.Gravity = e.TryGetProperty("gravity", out gravity) && gravity.GetBoolean();
                    d.Rpm = t.Omega2 * 60 / (2 * Math.PI);
                    m.Dynamics = d;
                    t.Model = m;
                    foreach (JsonElement x in e.GetProperty("expected").EnumerateArray())
                    {
                        JsonElement note;
                        t.Expected.Add(new[] { x.GetProperty("quantity").GetString(), x.GetProperty("printed").GetString(), x.GetProperty("unit").GetString(),
                            x.TryGetProperty("note", out note) ? note.GetString() : null });
                    }
                    list.Add(t);
                }
            return list;
        }

        /// <summary>The factor from a printed unit to the FourBar unit of the row, and that unit's name.</summary>
        static double Factor(TextbookCase t, string unit, out string fourbarUnit)
        {
            double l = t.LengthToMm;
            switch (unit)
            {
                case "deg": fourbarUnit = "deg"; return 1;
                case "rad/s": fourbarUnit = "rad/s"; return 1;
                case "rad/s^2": fourbarUnit = "rad/s^2"; return 1;
                case "m/s^2": fourbarUnit = "mm/s^2"; return 1000;
                case "m/s": fourbarUnit = "mm/s"; return 1000;
            }
            if (unit == t.Length + "/s") { fourbarUnit = "mm/s"; return l; }
            if (unit == t.Length + "/s^2") { fourbarUnit = "mm/s^2"; return l; }
            if (unit == t.Force) { fourbarUnit = "N"; return t.ForceToN; }
            if (unit == t.Force + "-" + t.Length) { fourbarUnit = "N*m"; return t.ForceToN * l / 1000; }
            throw new FormatException(t.Id + ": unknown unit " + unit);
        }

        /// <summary>A FourBar result in FourBar units (deg, rad/s, rad/s^2, mm/s, mm/s^2, N, N*m) for a quantity name of textbook.json.</summary>
        static double Quantity(TextbookCase t, string quantity)
        {
            Linkage m = t.Model; Pose p = m.Solve(t.Theta2);
            if (!p.Valid) return double.NaN;
            double w2 = t.Omega2, a2 = t.Alpha2, w4 = p.Omega4 * w2, a4 = p.Alpha4 * w2 * w2 + p.Omega4 * a2;
            switch (quantity)
            {
                case "theta3_deg": return p.Theta3 * 180 / Math.PI;
                case "theta4_deg": return p.Theta4 * 180 / Math.PI;
                case "omega3": return p.Omega3 * w2;
                case "omega4": return w4;
                case "alpha3": return p.Alpha3 * w2 * w2 + p.Omega3 * a2;
                case "alpha4": return a4;
                case "VB_x": return -m.R4 * w4 * Math.Sin(p.Theta4);
                case "VB_y": return m.R4 * w4 * Math.Cos(p.Theta4);
                case "AB_x": return m.R4 * (-a4 * Math.Sin(p.Theta4) - w4 * w4 * Math.Cos(p.Theta4));
                case "AB_y": return m.R4 * (a4 * Math.Cos(p.Theta4) - w4 * w4 * Math.Sin(p.Theta4));
            }
            DynamicsResult f = Dynamics.Solve(m, m.Dynamics, t.Theta2, t.Omega2, t.Alpha2);
            if (!f.Valid) return double.NaN;
            // Norton F_ij = force of link i on link j: F12 = ground on crank (FourBar O2), F32 = coupler on crank = -(crank on coupler, FourBar A),
            // F43 = rocker on coupler = -(coupler on rocker, FourBar B), F14 = ground on rocker (FourBar O4), T12 = motor torque on the crank.
            switch (quantity)
            {
                case "F12_x": return f.O2X;
                case "F12_y": return f.O2Y;
                case "F32_x": return -f.AX;
                case "F32_y": return -f.AY;
                case "F43_x": return -f.BX;
                case "F43_y": return -f.BY;
                case "F14_x": return f.O4X;
                case "F14_y": return f.O4Y;
                case "T12": return f.InputTorque;
            }
            throw new FormatException(t.Id + ": unknown quantity " + quantity);
        }

        static List<Row> Textbook(string json)
        {
            List<Row> rows = new List<Row>();
            foreach (TextbookCase t in LoadTextbook(json))
                foreach (string[] x in t.Expected)
                {
                    string unit; double factor = Factor(t, x[2], out unit);
                    double printed = double.Parse(x[1], NumberStyles.Float, C);
                    int dot = x[1].IndexOf('.'), decimals = dot < 0 ? 0 : x[1].Length - dot - 1;
                    double reference = printed * factor, tolerance = 0.5 * Math.Pow(10, -decimals) * Math.Abs(factor), value = Quantity(t, x[0]);
                    Row r = Compare(t.Id, x[0], unit, reference, value, tolerance, t.Source + "; printed " + x[1] + " " + x[2] + (x[3] != null ? "; note: " + x[3] : ""), false);
                    if (unit == "deg") { r.Residual = Math.IEEERemainder(value - reference, 360); r.Verdict = Math.Abs(r.Residual) <= tolerance ? "PASS" : "FAIL"; }
                    rows.Add(r);
                }
            return rows;
        }

        // ---------------------------------------------------------------- straight stroke

        public sealed class StrokeInfo { public double Length, MaxDeviation, RmsDeviation; public int Start, Count; }

        /// <summary>Coupler point in the linkage frame at <paramref name="n"/> equal crank steps; null if a position cannot be assembled.</summary>
        public static PointF[] Curve(Linkage m, int n)
        {
            PointF[] local = new PointF[n];
            for (int i = 0; i < n; i++)
            {
                Pose p = m.Solve(2 * Math.PI * i / n);
                if (!p.Valid) return null;
                local[i] = new PointF((float)p.Px, (float)p.Py);
            }
            return local;
        }

        /// <summary>The same longest straight stroke as <see cref="Requirements.LongestStroke"/> (closed curve), with the arc it lies on and the
        /// maximum and RMS distance of that arc's points from their least-squares line.</summary>
        public static StrokeInfo Stroke(PointF[] points, double deviation, CancellationToken cancel)
        {
            StrokeInfo best = new StrokeInfo();
            if (points == null) { best.Length = best.MaxDeviation = best.RmsDeviation = double.NaN; return best; }
            int n = points.Length;
            for (int start = 0; start < n; start++)
            {
                cancel.ThrowIfCancellationRequested();
                double sx = 0, sy = 0, sxx = 0, syy = 0, sxy = 0, ox = points[start].X, oy = points[start].Y;
                for (int count = 1; count <= n; count++)
                {
                    PointF p = points[(start + count - 1) % n]; double px = p.X - ox, py = p.Y - oy;
                    sx += px; sy += py; sxx += px * px; syy += py * py; sxy += px * py;
                    if (count < 2) continue;
                    double mx = sx / count, my = sy / count, xx = sxx / count - mx * mx, yy = syy / count - my * my, xy = sxy / count - mx * my;
                    double angle = 0.5 * Math.Atan2(2 * xy, xx - yy), c = Math.Cos(angle), s = Math.Sin(angle);
                    double min = double.PositiveInfinity, max = double.NegativeInfinity, worst = 0, sum = 0; bool fits = true;
                    for (int k = 0; k < count; k++)
                    {
                        PointF v = points[(start + k) % n]; double dx = v.X - ox - mx, dy = v.Y - oy - my, off = Math.Abs(-s * dx + c * dy);
                        if (off > deviation + 1e-9) { fits = false; break; }
                        double along = c * dx + s * dy; min = Math.Min(min, along); max = Math.Max(max, along);
                        worst = Math.Max(worst, off); sum += off * off;
                    }
                    if (fits && max - min > best.Length)
                    { best.Length = max - min; best.Start = start; best.Count = count; best.MaxDeviation = worst; best.RmsDeviation = Math.Sqrt(sum / count); }
                }
            }
            return best;
        }

        // ---------------------------------------------------------------- convergence

        /// <summary>Time-step study of the motor simulation (plain RK4, no step check) and angular-sampling study of design C.</summary>
        public static string Convergence(Linkage c)
        {
            StringBuilder sb = new StringBuilder("study,parameter,parameter_unit,quantity,unit,value,reference_value,error (value - reference)\n");
            double[] steps = { 4, 2, 1, 0.5, 0.25 };
            MotorResult reference = Simulate(c, 0.0625e-3);
            MotorSample refAt2 = At(reference, 2.0);
            string refNote = "dt = 0.0625 ms";
            if (reference.Error != null) { Line(sb, "time step", "", "ms", "reference run failed: " + reference.Error, "", "", "", ""); return sb.ToString(); }
            foreach (double ms in steps)
            {
                MotorResult r = Simulate(c, ms / 1000);
                if (r.Error != null) { Line(sb, "time step (RK4)", Num(ms), "ms", "run failed: " + r.Error, "", "", "", ""); continue; }
                MotorSample s = At(r, 2.0);
                Line(sb, "time step (RK4)", Num(ms), "ms", "crank angle at t = 2 s", "rad", Num(s.Q), Num(refAt2.Q), Num(s.Q - refAt2.Q));
                Line(sb, "time step (RK4)", Num(ms), "ms", "crank speed at t = 2 s", "rad/s", Num(s.Speed), Num(refAt2.Speed), Num(s.Speed - refAt2.Speed));
                Line(sb, "time step (RK4)", Num(ms), "ms", "steady mean speed (last turn, " + Num(c.Motor.Duration) + " s run)", "rad/s",
                    r.HasCycle ? Num(r.MeanSpeed) : "", reference.HasCycle ? Num(reference.MeanSpeed) : "", r.HasCycle && reference.HasCycle ? Num(r.MeanSpeed - reference.MeanSpeed) : "");
                Line(sb, "time step (RK4)", Num(ms), "ms", "speed fluctuation (max - min) / mean, last turn", "-",
                    r.HasCycle ? Num(r.Fluctuation) : "", reference.HasCycle ? Num(reference.Fluctuation) : "", r.HasCycle && reference.HasCycle ? Num(r.Fluctuation - reference.Fluctuation) : "");
            }
            Line(sb, "time step (RK4)", "0.0625", "ms", "reference run: " + refNote + ", steady " + (reference.Steady ? "yes" : "no"), "", "", "", "");
            foreach (double ms in steps.Concat(new[] { 0.0625 }))
            {
                double drift = EnergyDrift(c, ms / 1000);
                Line(sb, "energy drift, free motion (motor, loads, gravity, friction and flywheel off; 60 rpm start; 2 s)", Num(ms), "ms",
                    "max |E(t) - E(0)| / E(0), E = J(q) q'^2 / 2", "-", Num(drift), "0", Num(drift));
            }
            int[] counts = { 90, 180, 360, 720, 1440 };
            double[][] values = new double[counts.Length][];
            for (int i = 0; i < counts.Length; i++) values[i] = Sampled(c, counts[i]);
            string[] names = { "peak |input torque| at the design speed", "peak joint reaction", "minimum transmission angle", "longest straight stroke (1 mm)" };
            string[] units = { "N*m", "N", "deg", "mm" };
            for (int q = 0; q < names.Length; q++)
                for (int i = 0; i < counts.Length; i++)
                    Line(sb, "angular sampling (reference = N = 1440)", counts[i].ToString(C), "positions per turn", names[q], units[q],
                        Num(values[i][q]), Num(values[counts.Length - 1][q]), Num(values[i][q] - values[counts.Length - 1][q]));
            return sb.ToString();
        }

        static MotorResult Simulate(Linkage c, double step)
        {
            MotorParameters p = c.Motor.Clone(); p.Step = step;
            return MotorSimulation.Run(c, p, 0, 0, CancellationToken.None, false);
        }

        static MotorSample At(MotorResult r, double t)
        {
            MotorSample best = r.Samples[0];
            foreach (MotorSample s in r.Samples) if (Math.Abs(s.Time - t) < Math.Abs(best.Time - t)) best = s;
            return best;
        }

        static double EnergyDrift(Linkage source, double step)
        {
            Linkage m = source.Clone();
            DynamicsParameters d = m.Dynamics; d.Gravity = false; d.ForceX = d.ForceY = d.LoadTorque = 0;
            MotorParameters p = m.Motor.Clone(); p.StallTorque = 0; p.Friction = 0; p.Flywheel = 0; p.Step = step; p.Duration = 2;
            MotorResult r = MotorSimulation.Run(m, p, 0, 2 * Math.PI, CancellationToken.None, false);
            if (r.Error != null) return double.NaN;
            double e0 = double.NaN, worst = 0;
            foreach (MotorSample s in r.Samples)
            {
                double j, dj; if (!MotorSimulation.Inertia(m, s.Q, 0, out j, out dj)) return double.NaN;
                double e = 0.5 * j * s.Speed * s.Speed;
                if (double.IsNaN(e0)) e0 = e;
                worst = Math.Max(worst, Math.Abs(e - e0) / e0);
            }
            return worst;
        }

        /// <summary>Peak |input torque|, peak joint reaction, minimum transmission angle and longest stroke from <paramref name="n"/> crank positions.</summary>
        static double[] Sampled(Linkage m, int n)
        {
            double omega = m.Dynamics.Rpm * 2 * Math.PI / 60, torque = 0, reaction = 0, mu = 180;
            for (int i = 0; i < n; i++)
            {
                double q = 2 * Math.PI * i / n;
                Pose p = m.Solve(q); DynamicsResult f = Dynamics.Solve(m, m.Dynamics, q, omega);
                if (!p.Valid || !f.Valid) return new[] { double.NaN, double.NaN, double.NaN, double.NaN };
                torque = Math.Max(torque, Math.Abs(f.InputTorque)); reaction = Math.Max(reaction, Reaction(f)); mu = Math.Min(mu, p.EffectiveTransmissionDeg);
            }
            return new[] { torque, reaction, mu, Requirements.LongestStroke(Curve(m, n), m.Requirements.StrokeDeviation, CancellationToken.None) };
        }

        static double Reaction(DynamicsResult f)
        {
            return Math.Max(Math.Max(Hypot(f.O2X, f.O2Y), Hypot(f.AX, f.AY)), Math.Max(Hypot(f.BX, f.BY), Hypot(f.O4X, f.O4Y)));
        }

        static double Hypot(double x, double y) { return Math.Sqrt(x * x + y * y); }

        // ---------------------------------------------------------------- seeds

        public static string Seeds(int count)
        {
            StringBuilder sb = new StringBuilder("seed,feasible,rms_error_mm,max_error_mm,min_transmission_deg,stroke_mm,ground_mm,crank_mm,coupler_mm,rocker_mm,coupler_point_mm,coupler_point_angle_deg,branch,evaluations,wall_time_s,violations\n");
            List<double[]> feasible = new List<double[]>(); double total = 0;
            for (int seed = 1; seed <= count; seed++)
            {
                Stopwatch watch = Stopwatch.StartNew();
                PathResult r = CaseStudy.Synthesize(CaseStudy.OptionsC(seed), CancellationToken.None);
                watch.Stop(); total += watch.Elapsed.TotalSeconds;
                if (r == null) { Line(sb, seed.ToString(C), "no", "", "", "", "", "", "", "", "", "", "", "", "", Num(watch.Elapsed.TotalSeconds), "no result"); continue; }
                Linkage m = CaseStudy.FromSynthesis(r.Model);
                double stroke = CaseStudy.Stroke(m, CancellationToken.None);
                Line(sb, seed.ToString(C), r.Feasible ? "yes" : "no", Num(r.RmsError), Num(r.MaxError), Num(r.MinTransDeg), Num(stroke), Num(m.D), Num(m.R2), Num(m.R3), Num(m.R4),
                    Num(m.P), Num(m.Delta * 180 / Math.PI), m.Branch.ToString(C), r.Evaluations.ToString(C), Num(watch.Elapsed.TotalSeconds), r.Violations ?? "");
                if (r.Feasible) feasible.Add(new[] { r.RmsError, r.MaxError, r.MinTransDeg, stroke, r.Evaluations });
            }
            Func<int, string> median = k => feasible.Count == 0 ? "" : Num(Median(feasible.Select(v => v[k])));
            Line(sb, "summary: median over the feasible seeds; wall time = total", feasible.Count + " of " + count + " feasible", median(0), median(1), median(2), median(3),
                "", "", "", "", "", "", "", median(4), Num(total), "budget per seed: 3 runs x 400 generations x population 80, plus polishing");
            return sb.ToString();
        }

        static double Median(IEnumerable<double> values)
        {
            double[] v = values.OrderBy(x => x).ToArray();
            return v.Length % 2 == 1 ? v[v.Length / 2] : 0.5 * (v[v.Length / 2 - 1] + v[v.Length / 2]);
        }

        // ---------------------------------------------------------------- feeder designs

        /// <summary>feeder.csv plus the curve files of each design. Returns the designs A, B, C (null where no feasible design was found).</summary>
        static Linkage[] Feeder(string folder)
        {
            double scale;
            Linkage a = CaseStudy.FirstDesign(out scale, CancellationToken.None);
            PathResult rb = CaseStudy.Synthesize(CaseStudy.OptionsB(CaseStudy.Seed), CancellationToken.None);
            PathResult rc = CaseStudy.Synthesize(CaseStudy.OptionsC(CaseStudy.Seed), CancellationToken.None);
            Linkage b = rb != null && rb.Feasible ? CaseStudy.FromSynthesis(rb.Model) : null;
            Linkage c = rc != null && rc.Feasible ? CaseStudy.FromSynthesis(rc.Model) : null;
            Linkage[] designs = { a, b, c };
            string[] names = { "A", "B", "C" };
            string[] notes =
            {
                "Hoeken 2 : 1 : 2.5 : 2.5 scaled by " + Num(scale) + " (smallest 0.01 step reaching the stroke)",
                rb == null || !rb.Feasible ? "path synthesis, assembly only: no feasible design found (seed " + CaseStudy.Seed + ")" : "path synthesis to the target, assembly only (seed " + CaseStudy.Seed + ")",
                rc == null || !rc.Feasible ? "constrained synthesis: no feasible design found (seed " + CaseStudy.Seed + ")" : "constrained synthesis: full rotation, transmission >= 40 deg, ratio <= 8, links <= 400 mm, one branch, direction (seed " + CaseStudy.Seed + ")"
            };
            List<string[]> table = new List<string[]>();
            Action<string, string, Func<int, string>> add = (metric, unit, cell) =>
            {
                string[] row = new string[5]; row[0] = metric; row[1] = unit;
                for (int i = 0; i < 3; i++) row[2 + i] = designs[i] == null ? "no feasible design" : cell(i);
                table.Add(row);
            };
            MotorResult[] with = new MotorResult[3], without = new MotorResult[3];
            DesignMetrics[] metrics = new DesignMetrics[3]; StrokeInfo[] strokes = new StrokeInfo[3];
            double[] rmsTorque = new double[3], withoutStep = new double[3];
            for (int i = 0; i < 3; i++)
            {
                if (designs[i] == null) continue;
                Linkage m = designs[i];
                metrics[i] = DesignMetrics.Compute(names[i], m, CancellationToken.None);
                strokes[i] = Stroke(Curve(m, 360), m.Requirements.StrokeDeviation, CancellationToken.None);
                with[i] = MotorSimulation.Run(m, m.Motor, 0, 0, CancellationToken.None);
                without[i] = CaseStudy.SimulateWithoutFlywheel(m, CancellationToken.None, out withoutStep[i]);
                double sum = 0; int n = 0;
                for (int k = 0; k < DesignMetrics.Samples; k++) if (double.IsFinite(metrics[i].Torque[k])) { sum += metrics[i].Torque[k] * metrics[i].Torque[k]; n++; }
                rmsTorque[i] = n == DesignMetrics.Samples ? Math.Sqrt(sum / n) : double.NaN;
                Curves(folder, names[i], m, metrics[i], with[i], without[i]);
            }
            add("design", "-", i => notes[i]);
            add("link lengths ground / crank / coupler / rocker", "mm", i => metrics[i].Lengths);
            add("straight working stroke (within " + Num(CaseStudy.DeviationMm) + " mm of a line; 360 positions)", "mm", i => Num(strokes[i].Length));
            add("maximum deviation of the working stroke from its least-squares line", "mm", i => Num(strokes[i].MaxDeviation));
            add("RMS deviation of the working stroke from its least-squares line", "mm", i => Num(strokes[i].RmsDeviation));
            add("minimum transmission angle (720 positions)", "deg", i => Num(metrics[i].MinTransmissionDeg));
            add("full crank rotation", "-", i => Linkage.InputRotatesFully(designs[i].D, designs[i].R2, designs[i].R3, designs[i].R4) ? "yes" : "no");
            add("peak |input torque| at " + Num(CaseStudy.Rpm) + " rpm", "N*m", i => Num(metrics[i].PeakTorque));
            add("RMS input torque at " + Num(CaseStudy.Rpm) + " rpm", "N*m", i => Num(rmsTorque[i]));
            add("peak joint reaction", "N", i => Num(metrics[i].PeakReaction));
            add("peak shaking force", "N", i => Num(metrics[i].PeakShaking));
            add("speed fluctuation with flywheel (" + Num(CaseStudy.Flywheel) + " kg m^2)", "-", i => Fluctuation(with[i]));
            add("speed fluctuation without flywheel", "-", i => Fluctuation(without[i]) + (without[i].Error == null ? " (time step " + Num(withoutStep[i] * 1000) + " ms)" : ""));
            add("mean speed with flywheel, last turn", "rad/s", i => with[i].Error == null && with[i].HasCycle ? Num(with[i].MeanSpeed) : "not available");
            for (int r = 0; r < 9; r++)
            {
                int row = r;
                List<RequirementRow>[] checks = new List<RequirementRow>[3];
                for (int i = 0; i < 3; i++) if (designs[i] != null) checks[i] = Requirements.Check(designs[i], with[i].Error == null ? with[i] : null, CancellationToken.None);
                RequirementRow first = checks.First(x => x != null)[row];
                if (!first.Enabled) continue;
                add("requirement: " + first.Name + " (" + first.Limit + ")", "verdict", i =>
                {
                    RequirementRow x = checks[i][row];
                    return (!x.Passed.HasValue ? "NOT CHECKED" : x.Passed.Value ? "PASS" : "FAIL") + " (" + x.Value + ")";
                });
            }
            add("requirements overall", "verdict", i => Requirements.Overall(Requirements.Check(designs[i], with[i].Error == null ? with[i] : null, CancellationToken.None)).Replace("Overall: ", ""));
            StringBuilder sb = new StringBuilder("metric,unit,design_A,design_B,design_C\n");
            foreach (string[] row in table) Line(sb, row);
            File.WriteAllText(Path.Combine(folder, "feeder.csv"), sb.ToString());
            using (StreamWriter w = new StreamWriter(Path.Combine(folder, "target.csv")))
            {
                w.Write("index,x_mm (drawing plane),y_mm (drawing plane)\n");
                PointF[] t = CaseStudy.Target();
                for (int i = 0; i < t.Length; i++) w.Write(i.ToString(C) + "," + Num(t[i].X) + "," + Num(t[i].Y) + "\n");
            }
            return designs;
        }

        static string Fluctuation(MotorResult r)
        {
            if (r.Error != null) return "not available: " + r.Error;
            if (!r.HasCycle) return "not available: no full turn";
            return Num(r.Fluctuation) + (r.Steady ? "" : " (not steady)");
        }

        /// <summary>design_X.json, path_X.csv, angle_X.csv and speed_X.csv of one design.</summary>
        static void Curves(string folder, string name, Linkage m, DesignMetrics metrics, MotorResult with, MotorResult without)
        {
            File.WriteAllText(Path.Combine(folder, "design_" + name + ".json"), Export.Parameters(m, with, null));
            StringBuilder path = new StringBuilder("crank_deg,P_x_mm (drawing plane),P_y_mm (drawing plane)\n");
            for (int i = 0; i <= DesignMetrics.Samples; i++)
                Line(path, Num(360.0 * i / DesignMetrics.Samples), Num(metrics.Curve[i].X), Num(metrics.Curve[i].Y));
            File.WriteAllText(Path.Combine(folder, "path_" + name + ".csv"), path.ToString());
            StringBuilder angle = new StringBuilder("crank_deg,transmission_deg,input_torque_Nm,F_O2_N,F_A_N,F_B_N,F_O4_N,shaking_force_N\n");
            double omega = m.Dynamics.Rpm * 2 * Math.PI / 60;
            for (int i = 0; i <= 360; i++)
            {
                double q = i * Math.PI / 180; Pose p = m.Solve(q); DynamicsResult f = Dynamics.Solve(m, m.Dynamics, q, omega);
                if (!p.Valid || !f.Valid) { Line(angle, i.ToString(C), "", "", "", "", "", "", ""); continue; }
                Line(angle, i.ToString(C), Num(p.EffectiveTransmissionDeg), Num(f.InputTorque), Num(Hypot(f.O2X, f.O2Y)), Num(Hypot(f.AX, f.AY)),
                    Num(Hypot(f.BX, f.BY)), Num(Hypot(f.O4X, f.O4Y)), Num(Hypot(f.ShakingX, f.ShakingY)));
            }
            File.WriteAllText(Path.Combine(folder, "angle_" + name + ".csv"), angle.ToString());
            StringBuilder speed = new StringBuilder("time_s,speed_with_flywheel_rad_s,speed_without_flywheel_rad_s\n");
            int count = Math.Max(with.Error == null ? with.Samples.Count : 0, without.Error == null ? without.Samples.Count : 0);
            for (int i = 0; i < count; i += 10)       // every 10th step (10 ms)
            {
                string t = with.Error == null && i < with.Samples.Count ? Num(with.Samples[i].Time) : Num(without.Samples[i].Time);
                Line(speed, t, with.Error == null && i < with.Samples.Count ? Num(with.Samples[i].Speed) : "",
                    without.Error == null && i < without.Samples.Count ? Num(without.Samples[i].Speed) : "");
            }
            File.WriteAllText(Path.Combine(folder, "speed_" + name + ".csv"), speed.ToString());
        }

        // ---------------------------------------------------------------- verification

        public static string VerificationCsv(Linkage m)
        {
            VerificationResult result = Verification.Run(m, null, CancellationToken.None);
            StringBuilder sb = new StringBuilder("check,method B,tolerance basis,worst component,unit,A,B,residual (unit),tolerance (unit),verdict,worst at,positions or samples,skipped\n");
            foreach (VerificationRow r in result.Rows)
            {
                if (!r.Passed.HasValue) { Line(sb, r.Name, r.Method, r.Basis, "", "", "", "", "", "", "NOT CHECKED", r.Reason ?? "not run", "", ""); continue; }
                Line(sb, r.Name, r.Method, r.Basis, r.Component, r.Unit, Num(r.A), Num(r.B), Num(r.Residual), Num(r.Tolerance), r.Passed.Value ? "PASS" : "FAIL",
                    (r.AtTime ? "t = " + Num(r.AngleDeg) + " s" : "crank " + Num(r.AngleDeg) + " deg"), r.Positions.ToString(C), r.Skipped.ToString(C));
            }
            Line(sb, "overall", "", "", "", "", "", "", "", "", result.Overall().Replace("Overall: ", ""), result.SpeedSubstituted ? "design speed 0 rpm: 60 rpm used" : "", "", "");
            return sb.ToString();
        }

        // ---------------------------------------------------------------- CSV

        static string Num(double v) { return double.IsFinite(v) ? v.ToString("R", C) : ""; }

        static void Line(StringBuilder sb, params string[] cells)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                if (i > 0) sb.Append(',');
                string c = cells[i] ?? "";
                if (c.IndexOfAny(new[] { ',', '"', '\n' }) >= 0) c = "\"" + c.Replace("\"", "\"\"") + "\"";
                sb.Append(c);
            }
            sb.Append('\n');
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace FourBar.Mech
{
    /// <summary>
    /// FourBar.exe --solve problem.json result.json — the AI-facing entry point. The problem file holds a LoopModel (vectors, loops,
    /// relations, points, masses, loads, motor) and tasks: "poses" (values at given inputs), "sweep" (a table over an input range with
    /// limit positions, dead positions, extremes, time ratio) and "fdp" (motor-driven forward dynamics, the course Euler scheme and RK4).
    /// Every pose returns its own cross-checks: loop residual, Jacobian determinant and condition number, and the kinematic coefficients
    /// recomputed by central finite differences of re-solved positions.
    /// </summary>
    public static class LoopRun
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static int Run(string problemPath, string resultPath)
        {
            JsonObject result = new JsonObject();
            int code = 0;
            try
            {
                using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(problemPath), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                result = Solve(doc.RootElement);
                if (!(result["ok"]?.GetValue<bool>() ?? false)) code = 2;
            }
            catch (Exception e)
            {
                result["ok"] = false;
                result["error"] = e.GetType().Name + ": " + e.Message;
                code = 1;
            }
            File.WriteAllText(resultPath, result.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
            return code;
        }

        public static JsonObject Solve(JsonElement root)
        {
            LoopModel m = LoopModel.Parse(root);
            Motor motor = root.TryGetProperty("motor", out JsonElement me) ? Motor.Parse(me) : null;
            Dictionary<string, double> guess = new Dictionary<string, double>();
            if (root.TryGetProperty("guess", out JsonElement g))
                foreach (JsonProperty p in g.EnumerateObject())
                    guess[p.Name] = m.IsAngle(p.Name) ? LoopSolver.Rad(p.Value.GetDouble()) : p.Value.GetDouble();
            JsonObject res = new JsonObject
            {
                ["ok"] = true,
                ["title"] = m.Title,
                ["units"] = "angles in degrees; angle coefficients h in rad/rad (per input unit); length values and coefficients in " + m.LengthUnit
                    + "; velocities per second; A, B in kg*m^2 (SI, per input unit squared); torques N*m, forces N",
                ["unknowns"] = new JsonArray(m.Unknowns.Select(u => (JsonNode)u).ToArray()),
                ["input"] = m.Input,
            };
            bool allOk = true;
            if (root.TryGetProperty("poses", out JsonElement poses))
            {
                double w = Speed(poses), a = poses.TryGetProperty("accel", out JsonElement ae) ? ae.GetDouble() : 0;
                JsonArray arr = new JsonArray();
                foreach (JsonElement at in poses.GetProperty("at").EnumerateArray())
                {
                    double inp = InputValue(m, at.GetDouble());
                    LoopPose pose = LoopSolver.Solve(m, inp, guess);
                    allOk &= pose.Converged;
                    arr.Add(PoseJson(m, pose, w, a, motor, true));
                }
                res["poses"] = arr;
            }
            if (root.TryGetProperty("sweep", out JsonElement sw))
            {
                JsonObject s = Sweep(m, guess, sw, motor);
                allOk &= s["ok"]!.GetValue<bool>();
                res["sweep"] = s;
            }
            if (root.TryGetProperty("fdp", out JsonElement fdp))
            {
                if (motor == null) throw new FormatException("'fdp' needs a 'motor'");
                res["fdp"] = Fdp(m, guess, fdp, motor);
            }
            res["ok"] = allOk;
            return res;
        }

        static double Speed(JsonElement e)
        {
            if (e.TryGetProperty("rpm", out JsonElement r)) return r.GetDouble() * 2 * Math.PI / 60;
            return e.TryGetProperty("speed", out JsonElement s) ? s.GetDouble() : 1;
        }

        static double InputValue(LoopModel m, double v) { return m.IsAngle(m.Input) ? LoopSolver.Rad(v) : v; }
        static double InputOut(LoopModel m, double v) { return m.IsAngle(m.Input) ? LoopSolver.Deg(v) : v; }

        // ---------------------------------------------------------------- one pose
        sealed class PointKin { public double X, Y, Hx, Hy, Hpx, Hpy; }

        static PointKin Point(LoopModel m, string name, LoopPose p)
        {
            LoopSolver.Sum(m, m.Points[name], p.Value, p.H, p.Hp, out double x, out double y, out double hx, out double hy, out double hpx, out double hpy);
            return new PointKin { X = x, Y = y, Hx = hx, Hy = hy, Hpx = hpx, Hpy = hpy };
        }

        /// <summary>SI factor of a coefficient of variable/point kind (angle: 1; length: metres per length unit) over the input's.</summary>
        static double KIn(LoopModel m) { return m.IsAngle(m.Input) ? 1 : m.ToMetre; }

        sealed class Dyn { public double SumA, SumB, Q, QFixed; public List<(string name, double A, double B)> Per = new List<(string, double, double)>(); }

        /// <summary>Equivalent inertia A = Σ m(fx² + fy²) + I h², B = Σ m(fx fx′ + fy fy′) + I h h′ (SI), the generalised force Q of the loads and
        /// gravity on the input coordinate; a load with "when" acts only when that variable's rate has the given sign (rate = h·ω).</summary>
        static Dyn Dynamics(LoopModel m, LoopPose p, double w, Motor motor)
        {
            Dyn d = new Dyn();
            double kin = KIn(m);
            foreach (MassDef md in m.Masses)
            {
                double A = 0, B = 0;
                if (md.Mass != 0)
                {
                    PointKin pk = Point(m, md.Point, p);
                    double k = m.ToMetre / kin, k2 = m.ToMetre / (kin * kin);
                    double fx = pk.Hx * k, fy = pk.Hy * k, fpx = pk.Hpx * k2, fpy = pk.Hpy * k2;
                    A += md.Mass * (fx * fx + fy * fy);
                    B += md.Mass * (fx * fpx + fy * fpy);
                    d.QFixed += -md.Mass * m.Gravity * fy;
                }
                if (md.Inertia != 0 && md.Angle != "const")
                {
                    double h = p.H[md.Angle] / kin, hp = p.Hp[md.Angle] / (kin * kin);
                    A += md.Inertia * h * h;
                    B += md.Inertia * h * hp;
                }
                d.Per.Add((md.Name, A, B));
                d.SumA += A; d.SumB += B;
            }
            if (motor != null) { double am = motor.Inertia * motor.Ratio * motor.Ratio; d.Per.Add(("motor", am, 0)); d.SumA += am; }
            d.Q = d.QFixed;
            foreach (LoadDef l in m.Loads) d.Q += LoadQ(m, l, p, w);
            return d;
        }

        static double LoadQ(LoopModel m, LoadDef l, LoopPose p, double w)
        {
            double kin = KIn(m);
            if (l.WhenVar != null)
            {
                double rate = p.H[l.WhenVar] * w;
                bool on = l.WhenOp switch { "<=0" => rate <= 0, "<0" => rate < 0, ">=0" => rate >= 0, ">0" => rate > 0, _ => true };
                if (!on) return 0;
            }
            switch (l.Kind)
            {
                case "force":
                    PointKin pk = Point(m, l.Point, p);
                    return (l.Fx * pk.Hx + l.Fy * pk.Hy) * m.ToMetre / kin;
                case "torque": return l.Value * p.H[l.Var] / kin;
                case "axial": return l.Value * p.H[l.Var] * m.ToMetre / kin;
            }
            return 0;
        }

        static JsonObject PoseJson(LoopModel m, LoopPose p, double w, double a, Motor motor, bool check)
        {
            JsonObject o = new JsonObject
            {
                ["input"] = R(InputOut(m, p.Input)),
                ["converged"] = p.Converged,
                ["iterations"] = p.Iterations,
                ["loop_residual"] = p.Residual,
                ["det_J"] = p.DetJ,
                ["condition_J"] = double.IsInfinity(p.Cond) ? -1 : p.Cond,
            };
            JsonObject vars = new JsonObject();
            foreach (string v in m.Unknowns.Prepend(m.Input))
            {
                bool ang = m.IsAngle(v);
                double val = p.Value[v], h = p.H[v], hp = p.Hp[v];
                vars[v] = new JsonObject
                {
                    ["value"] = R(ang ? Norm360(LoopSolver.Deg(val)) : val),
                    ["h"] = R(h), ["h_prime"] = R(hp),
                    ["velocity"] = R(h * w), ["acceleration"] = R(hp * w * w + h * a),
                };
            }
            o["variables"] = vars;
            if (m.Points.Count > 0)
            {
                JsonObject pts = new JsonObject();
                foreach (string n in m.Points.Keys)
                {
                    PointKin k = Point(m, n, p);
                    pts[n] = new JsonObject
                    {
                        ["x"] = R(k.X), ["y"] = R(k.Y), ["fx"] = R(k.Hx), ["fy"] = R(k.Hy), ["fx_prime"] = R(k.Hpx), ["fy_prime"] = R(k.Hpy),
                        ["vx"] = R(k.Hx * w), ["vy"] = R(k.Hy * w), ["speed"] = R(Math.Sqrt(k.Hx * k.Hx + k.Hy * k.Hy) * Math.Abs(w)),
                        ["ax"] = R(k.Hpx * w * w + k.Hx * a), ["ay"] = R(k.Hpy * w * w + k.Hy * a),
                    };
                }
                o["points"] = pts;
            }
            if (m.AnglesBetween.Count > 0)
            {
                JsonObject ab = new JsonObject();
                foreach (var kv in m.AnglesBetween)
                {
                    double t1 = AngleOf(m, kv.Value.a, p.Value), t2 = AngleOf(m, kv.Value.b, p.Value);
                    double diff = Math.Abs(LoopSolver.Deg(LoopSolver.Wrap(t1 - t2)));
                    ab[kv.Key] = new JsonObject { ["deg"] = R(diff), ["acute_deg"] = R(diff > 90 ? 180 - diff : diff) };
                }
                o["angles_between"] = ab;
            }
            if (m.Masses.Count > 0 || motor != null || m.Loads.Count > 0)
            {
                Dyn d = Dynamics(m, p, w, motor);
                JsonObject per = new JsonObject();
                foreach (var t in d.Per) per[t.name] = new JsonObject { ["A"] = R(t.A), ["B"] = R(t.B) };
                o["dynamics"] = new JsonObject
                {
                    ["per_mass"] = per, ["sum_A"] = R(d.SumA), ["sum_B"] = R(d.SumB), ["generalised_load_Q"] = R(d.Q),
                    ["required_input_torque"] = R(d.SumA * a + d.SumB * w * w - d.Q),
                    ["note"] = "required_input_torque = sum_A*accel + sum_B*speed^2 - Q (input effort on the input coordinate; a motor's gear ratio is not divided out)",
                };
            }
            if (check) o["cross_check"] = CrossCheck(m, p);
            return o;
        }

        static double AngleOf(LoopModel m, string vec, Dictionary<string, double> x)
        {
            Slot s = m.ByName[vec].Ang;
            return s.Var == null ? LoopSolver.Rad(s.Offset) : s.Scale * x[s.Var] + LoopSolver.Rad(s.Offset);
        }

        /// <summary>Re-solves at input ± δ from the same pose and compares the analytic h, h′ with central differences.</summary>
        static JsonObject CrossCheck(LoopModel m, LoopPose p)
        {
            double del = m.IsAngle(m.Input) ? 1e-4 : 1e-4 * Math.Max(1, Math.Abs(p.Input));
            Dictionary<string, double> seed = new Dictionary<string, double>(p.Value);
            LoopPose plus = LoopSolver.Solve(m, p.Input + del, seed), minus = LoopSolver.Solve(m, p.Input - del, seed);
            double worstH = 0, worstHp = 0;
            foreach (string v in m.Unknowns)
            {
                double fd = (plus.Value[v] - minus.Value[v]) / (2 * del);
                double fd2 = (plus.Value[v] - 2 * p.Value[v] + minus.Value[v]) / (del * del);
                double scaleH = Math.Max(1e-6, Math.Abs(p.H[v])), scaleHp = Math.Max(1e-3, Math.Abs(p.Hp[v]));
                worstH = Math.Max(worstH, Math.Abs(fd - p.H[v]) / Math.Max(scaleH, 1e-3));
                worstHp = Math.Max(worstHp, Math.Abs(fd2 - p.Hp[v]) / Math.Max(scaleHp, 1e-2));
            }
            bool ok = p.Converged && plus.Converged && minus.Converged && worstH < 1e-5 && worstHp < 1e-3;
            return new JsonObject
            {
                ["h_vs_finite_difference_rel"] = worstH,
                ["h_prime_vs_finite_difference_rel"] = worstHp,
                ["passed"] = ok,
            };
        }

        // ---------------------------------------------------------------- sweep
        static JsonObject Sweep(LoopModel m, Dictionary<string, double> guess, JsonElement sw, Motor motor)
        {
            double from = sw.GetProperty("from").GetDouble(), to = sw.GetProperty("to").GetDouble(), step = sw.GetProperty("step").GetDouble();
            double w = Speed(sw), a = sw.TryGetProperty("accel", out JsonElement ae) ? ae.GetDouble() : 0;
            bool table = !sw.TryGetProperty("table", out JsonElement te) || te.GetBoolean();
            int n = (int)Math.Round((to - from) / step);
            List<LoopPose> poses = new List<LoopPose>();
            List<JsonObject> rows = new List<JsonObject>();
            Dictionary<string, double> seed = new Dictionary<string, double>(guess);
            bool ok = true;
            string stopped = null;
            for (int i = 0; i <= n; i++)
            {
                double inVal = from + i * step;
                LoopPose p = LoopSolver.Solve(m, InputValue(m, inVal), seed);
                if (!p.Converged) { ok = false; stopped = "no assembly (Newton–Raphson did not converge) at input " + R(inVal); break; }
                seed = new Dictionary<string, double>(p.Value);
                poses.Add(p);
                rows.Add(PoseJson(m, p, w, a, motor, false));
            }
            JsonObject o = new JsonObject { ["ok"] = ok, ["count"] = poses.Count };
            if (stopped != null) o["stopped"] = stopped;

            // extremes of every numeric leaf of the rows
            Dictionary<string, (double max, double atMax, double min, double atMin)> ext = new Dictionary<string, (double, double, double, double)>();
            for (int i = 0; i < rows.Count; i++)
            {
                double inp = InputOut(m, poses[i].Input);
                foreach (var (path, val) in Leaves(rows[i], ""))
                {
                    if (path is "input" or "iterations" or "loop_residual" or "det_J" or "condition_J" || path.EndsWith("dynamics.note")) continue;
                    if (!ext.TryGetValue(path, out var e)) e = (double.NegativeInfinity, 0, double.PositiveInfinity, 0);
                    if (val > e.max) { e.max = val; e.atMax = inp; }
                    if (val < e.min) { e.min = val; e.atMin = inp; }
                    ext[path] = e;
                }
            }
            JsonObject ex = new JsonObject();
            foreach (var kv in ext)
                ex[kv.Key] = new JsonObject { ["max"] = R(kv.Value.max), ["at_max"] = R(kv.Value.atMax), ["min"] = R(kv.Value.min), ["at_min"] = R(kv.Value.atMin) };
            o["extremes"] = ex;

            // limit positions of each unknown (h changes sign) and dead positions (det J changes sign), refined by bisection
            JsonObject limits = new JsonObject();
            foreach (string v in m.Unknowns)
            {
                JsonArray list = new JsonArray();
                for (int i = 1; i < poses.Count; i++)
                {
                    double h0 = poses[i - 1].H[v], h1 = poses[i].H[v];
                    if (h0 == 0 || Math.Sign(h0) == Math.Sign(h1)) continue;
                    if (Math.Sign(poses[i - 1].DetJ) != Math.Sign(poses[i].DetJ)) continue;
                    LoopPose r = Bisect(m, poses[i - 1], poses[i], pp => pp.H[v]);
                    list.Add(new JsonObject
                    {
                        ["input"] = R(InputOut(m, r.Input)),
                        ["value"] = R(m.IsAngle(v) ? Norm360(LoopSolver.Deg(r.Value[v])) : r.Value[v]),
                        ["kind"] = h0 > 0 ? "maximum" : "minimum",
                    });
                }
                if (list.Count > 0) limits[v] = list;
            }
            o["limit_positions"] = limits;
            JsonArray dead = new JsonArray();
            for (int i = 1; i < poses.Count; i++)
                if (Math.Sign(poses[i - 1].DetJ) != Math.Sign(poses[i].DetJ))
                {
                    LoopPose r = Bisect(m, poses[i - 1], poses[i], pp => pp.DetJ);
                    dead.Add(R(InputOut(m, r.Input)));
                }
            o["dead_positions_input"] = dead;

            // time ratio and stroke for each unknown with exactly one max and one min over a full input turn
            if (m.IsAngle(m.Input) && Math.Abs(Math.Abs(to - from) - 360) < 1e-9)
            {
                JsonObject tr = new JsonObject();
                foreach (var kv in limits)
                {
                    JsonArray l = kv.Value!.AsArray();
                    if (l.Count != 2) continue;
                    double i1 = l[0]!["input"]!.GetValue<double>(), i2 = l[1]!["input"]!.GetValue<double>();
                    double d1 = ((i2 - i1) % 360 + 360) % 360, d2 = 360 - d1;
                    double v1 = l[0]!["value"]!.GetValue<double>(), v2 = l[1]!["value"]!.GetValue<double>();
                    double stroke = m.IsAngle(kv.Key) ? Math.Abs(LoopSolver.Deg(LoopSolver.Wrap(LoopSolver.Rad(v1 - v2)))) : Math.Abs(v1 - v2);
                    tr[kv.Key] = new JsonObject
                    {
                        ["input_interval_1"] = R(d1), ["input_interval_2"] = R(d2),
                        ["time_ratio"] = R(Math.Max(d1, d2) / Math.Min(d1, d2)),
                        ["stroke"] = R(stroke),
                    };
                }
                o["time_ratio"] = tr;
            }
            if (table) o["rows"] = new JsonArray(rows.Select(r => (JsonNode)r).ToArray());
            return o;
        }

        static LoopPose Bisect(LoopModel m, LoopPose lo, LoopPose hi, Func<LoopPose, double> f)
        {
            double flo = f(lo);
            for (int k = 0; k < 60; k++)
            {
                double mid = 0.5 * (lo.Input + hi.Input);
                LoopPose p = LoopSolver.Solve(m, mid, new Dictionary<string, double>(lo.Value));
                if (!p.Converged) return lo;
                if (Math.Sign(f(p)) == Math.Sign(flo)) { lo = p; flo = f(p); } else hi = p;
                if (Math.Abs(hi.Input - lo.Input) < 1e-12) break;
            }
            return lo;
        }

        static IEnumerable<(string, double)> Leaves(JsonNode node, string path)
        {
            if (node is JsonObject o)
            {
                foreach (var kv in o)
                    foreach (var t in Leaves(kv.Value, path.Length == 0 ? kv.Key : path + "." + kv.Key)) yield return t;
            }
            else if (node is JsonValue v && v.TryGetValue(out double d)) yield return (path, d);
        }

        // ---------------------------------------------------------------- forward dynamics
        public sealed class Motor
        {
            public double Ratio = 1, Inertia, T0, Slope, NoLoad = double.NaN;  // Tm = T0 + Slope·ω_m (linear), ω_m = Ratio·ω_input
            public double[] TableW, TableT;                                     // or a torque–speed table (linear interpolation)
            public string Text;

            public static Motor Parse(JsonElement e)
            {
                Motor mo = new Motor { Text = e.ToString() };
                if (e.TryGetProperty("ratio", out JsonElement r)) mo.Ratio = r.GetDouble();
                if (e.TryGetProperty("inertia", out JsonElement i)) mo.Inertia = i.GetDouble();
                if (e.TryGetProperty("T0", out JsonElement t0)) mo.T0 = t0.GetDouble();
                if (e.TryGetProperty("slope", out JsonElement s)) mo.Slope = s.GetDouble();
                if (e.TryGetProperty("table", out JsonElement tb))
                {
                    var pts = tb.EnumerateArray().Select(p => p.EnumerateArray().Select(x => x.GetDouble()).ToArray()).ToArray();
                    mo.TableW = pts.Select(p => p[0]).ToArray(); mo.TableT = pts.Select(p => p[1]).ToArray();
                }
                return mo;
            }

            public double Torque(double wm)
            {
                if (TableW == null) return T0 + Slope * wm;
                if (wm <= TableW[0]) return TableT[0];
                for (int k = 1; k < TableW.Length; k++)
                    if (wm <= TableW[k]) return TableT[k - 1] + (TableT[k] - TableT[k - 1]) * (wm - TableW[k - 1]) / (TableW[k] - TableW[k - 1]);
                return TableT[TableT.Length - 1];
            }
        }

        /// <summary>A(q) q̈ + B(q) q̇² = Ratio·Tm(Ratio·q̇) + Q(q, q̇). The course scheme: q̈ from the current state, q̇ += q̈ dt, q += q̇ dt + ½ q̈ dt²
        /// (with the old q̇); RK4 on the same equation as the reference. Statistics over t ≥ steady_from.</summary>
        static JsonObject Fdp(LoopModel m, Dictionary<string, double> guess, JsonElement e, Motor motor)
        {
            double q = InputValue(m, e.TryGetProperty("q0", out JsonElement q0) ? q0.GetDouble() : 0);
            double w0 = e.TryGetProperty("w0", out JsonElement we) ? we.GetDouble() : 0;
            double dt = e.GetProperty("dt").GetDouble(), tEnd = e.GetProperty("t_end").GetDouble();
            double steady = e.TryGetProperty("steady_from", out JsonElement sf) ? sf.GetDouble() : tEnd / 2;
            JsonArray samples = new JsonArray();
            List<double> sampleTimes = e.TryGetProperty("sample_times", out JsonElement st) ? st.EnumerateArray().Select(x => x.GetDouble()).ToList() : new List<double>();
            JsonObject o = new JsonObject { ["motor"] = motor.Text };
            foreach (string scheme in new[] { "course_euler", "rk4" })
            {
                Dictionary<string, double> seed = new Dictionary<string, double>(guess);
                double qq = q, w = w0;
                int steps = (int)Math.Round(tEnd / dt);
                double wMax = double.NegativeInfinity, wMin = double.PositiveInfinity, tmMax = double.NegativeInfinity, tmMin = double.PositiveInfinity, dqSum = 0;
                int dqN = 0;
                bool ok = true;
                JsonArray sm = new JsonArray();
                Func<double, double, (double acc, double tm)> accel = (qa, wa) =>
                {
                    LoopPose p = LoopSolver.Solve(m, qa, seed);
                    if (!p.Converged) throw new InvalidOperationException("no assembly at input " + R(InputOut(m, qa)));
                    seed = new Dictionary<string, double>(p.Value);
                    Dyn d = Dynamics(m, p, wa, motor);
                    double tm = motor.Torque(motor.Ratio * wa);
                    return ((motor.Ratio * tm + d.Q - d.SumB * wa * wa) / d.SumA, tm);
                };
                try
                {
                    for (int k = 0; k <= steps; k++)
                    {
                        double t = k * dt;
                        var (acc, tm) = accel(qq, w);
                        if (t >= steady - 1e-12)
                        {
                            wMax = Math.Max(wMax, w); wMin = Math.Min(wMin, w);
                            tmMax = Math.Max(tmMax, tm); tmMin = Math.Min(tmMin, tm);
                        }
                        foreach (double ts in sampleTimes)
                            if (Math.Abs(ts - t) < dt / 2)
                                sm.Add(new JsonObject { ["t"] = R(t), ["input"] = R(InputOut(m, qq)), ["speed"] = R(w), ["accel"] = R(acc), ["motor_torque"] = R(tm) });
                        if (k == steps) break;
                        double dq;
                        if (scheme == "course_euler")
                        {
                            dq = w * dt + 0.5 * acc * dt * dt;
                            w += acc * dt;
                        }
                        else
                        {
                            double k1q = w, k1w = acc;
                            double k2q = w + 0.5 * dt * k1w, k2w = accel(qq + 0.5 * dt * k1q, k2q).acc;
                            double k3q = w + 0.5 * dt * k2w, k3w = accel(qq + 0.5 * dt * k2q, k3q).acc;
                            double k4q = w + dt * k3w, k4w = accel(qq + dt * k3q, k4q).acc;
                            dq = dt / 6 * (k1q + 2 * k2q + 2 * k3q + k4q);
                            w += dt / 6 * (k1w + 2 * k2w + 2 * k3w + k4w);
                        }
                        if (t + dt >= steady - 1e-12) { dqSum += dq; dqN++; }
                        qq += dq;
                    }
                }
                catch (InvalidOperationException ex) { ok = false; o[scheme + "_error"] = ex.Message; }
                double dqAvg = dqN > 0 ? dqSum / dqN : double.NaN;
                o[scheme] = new JsonObject
                {
                    ["ok"] = ok,
                    ["steady_from"] = steady,
                    ["speed_max"] = R(wMax), ["speed_min"] = R(wMin), ["speed_mid"] = R(0.5 * (wMax + wMin)),
                    ["motor_torque_max"] = R(tmMax), ["motor_torque_min"] = R(tmMin), ["motor_torque_mid"] = R(0.5 * (tmMax + tmMin)),
                    ["average_input_step"] = R(m.IsAngle(m.Input) ? LoopSolver.Deg(dqAvg) : dqAvg),
                    ["samples"] = sm,
                };
            }
            return o;
        }

        static double Norm360(double d) { d %= 360; return d < 0 ? d + 360 : d; }

        static JsonNode R(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return null;
            return JsonValue.Create(Math.Abs(v) < 1e-13 ? 0 : double.Parse(v.ToString("G12", Inv), Inv));
        }
    }
}

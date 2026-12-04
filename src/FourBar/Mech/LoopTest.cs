using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace FourBar.Mech
{
    /// <summary>Self-test section for the general vector-loop solver behind --solve: it must reproduce the verified closed-form four-bar
    /// (Kinematics.cs) on random linkages, the closed-form offset slider-crank, and two official past-exam answers.</summary>
    static class LoopTest
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static LoopModel Model(string json) { using JsonDocument d = JsonDocument.Parse(json); return LoopModel.Parse(d.RootElement); }

        public static void Run(StringBuilder log, Action<string, bool> check)
        {
            FourBars(log, check);
            SliderCranks(log, check);
            PastExam(log, check);
        }

        static void FourBars(StringBuilder log, Action<string, bool> check)
        {
            Random rnd = new Random(777);
            double worstPos = 0, worstH = 0, worstHp = 0; int solved = 0, mismatch = 0, sameBranch = 0;
            for (int n = 0; n < 300; n++)
            {
                Linkage v = new Linkage
                {
                    D = 40 + rnd.NextDouble() * 120, R2 = 20 + rnd.NextDouble() * 80,
                    R3 = 40 + rnd.NextDouble() * 120, R4 = 30 + rnd.NextDouble() * 100,
                    Branch = rnd.Next(2) == 0 ? 1 : -1
                };
                LoopModel m = Model(string.Format(Inv,
                    "{{\"vectors\":{{\"r2\":{{\"len\":{0},\"ang\":\"t2\"}},\"r3\":{{\"len\":{1},\"ang\":\"t3\"}},\"r4\":{{\"len\":{2},\"ang\":\"t4\"}},\"r1\":{{\"len\":{3},\"ang\":0}}}}," +
                    "\"loops\":[\"r2 + r3 - r4 - r1\"],\"input\":{{\"var\":\"t2\"}}}}", v.R2, v.R3, v.R4, v.D));
                for (int k = 0; k < 12; k++)
                {
                    double t2 = 2 * Math.PI * k / 12;
                    Pose p = v.Solve(t2);
                    if (!p.Valid) continue;
                    v.Branch = -v.Branch; Pose o = v.Solve(t2); v.Branch = -v.Branch;
                    // start 0.05 rad off the closed-form answer; near a toggle (link 3 almost parallel to link 4) Newton–Raphson may
                    // legitimately land on the other assembly branch, so the result must equal one of the two closed-form branches
                    Dictionary<string, double> guess = new Dictionary<string, double> { ["t3"] = p.Theta3 + 0.05, ["t4"] = p.Theta4 - 0.05 };
                    LoopPose q = LoopSolver.Solve(m, t2, guess);
                    if (!q.Converged) continue;
                    solved++;
                    double dP = Math.Max(Math.Abs(LoopSolver.Wrap(q.Value["t3"] - p.Theta3)), Math.Abs(LoopSolver.Wrap(q.Value["t4"] - p.Theta4)));
                    double dO = o.Valid ? Math.Max(Math.Abs(LoopSolver.Wrap(q.Value["t3"] - o.Theta3)), Math.Abs(LoopSolver.Wrap(q.Value["t4"] - o.Theta4))) : double.MaxValue;
                    Pose c = dP <= dO ? p : o;
                    if (dP <= dO) sameBranch++;
                    double dPos = Math.Min(dP, dO);
                    if (dPos > 1e-6 && mismatch++ < 3) log.AppendLine(string.Format(Inv, "  mismatch d={0} r2={1} r3={2} r4={3} t2={4} v2 t3={5} t4={6} loop t3={7} t4={8} det={9}", v.D, v.R2, v.R3, v.R4, t2, p.Theta3, p.Theta4, q.Value["t3"], q.Value["t4"], q.DetJ));
                    worstPos = Math.Max(worstPos, dPos);
                    worstH = Math.Max(worstH, Math.Max(Math.Abs(q.H["t3"] - c.Omega3), Math.Abs(q.H["t4"] - c.Omega4)));
                    worstHp = Math.Max(worstHp, Math.Max(Math.Abs(q.Hp["t3"] - c.Alpha3), Math.Abs(q.Hp["t4"] - c.Alpha4)) / Math.Max(1, Math.Abs(c.Alpha4)));
                }
            }
            log.AppendLine("loop solver vs closed-form four-bar: " + solved + " poses (" + sameBranch + " on the requested branch), worst angle " + worstPos.ToString("E2") + " rad, h " + worstH.ToString("E2") + ", h' (rel) " + worstHp.ToString("E2"));
            check("loop solver reproduces the four-bar angles < 1e-9 rad", solved > 1500 && worstPos < 1e-9);
            check("loop solver stays on the requested assembly branch from a 0.05 rad guess (>= 99 %)", sameBranch >= 0.99 * solved);
            check("loop solver reproduces omega3, omega4 (h) < 1e-8", worstH < 1e-8);
            check("loop solver reproduces alpha3, alpha4 (h') < 1e-7 relative", worstHp < 1e-7);
        }

        static void SliderCranks(StringBuilder log, Action<string, bool> check)
        {
            double r2 = 15, r3 = 40, e = 5, worst = 0, worstV = 0;
            LoopModel m = Model(string.Format(Inv,
                "{{\"vectors\":{{\"r2\":{{\"len\":{0},\"ang\":\"t2\"}},\"r3\":{{\"len\":{1},\"ang\":\"t3\"}},\"r4\":{{\"len\":\"r4\",\"ang\":0}},\"r1\":{{\"len\":{2},\"ang\":90}}}}," +
                "\"loops\":[\"r2 - r4 - r1 - r3\"],\"input\":{{\"var\":\"t2\"}}}}", r2, r3, e));
            Dictionary<string, double> guess = new Dictionary<string, double> { ["t3"] = Math.PI, ["r4"] = r3 };
            for (int k = 0; k < 360; k += 5)
            {
                double t = k * Math.PI / 180, s = r2 * Math.Sin(t) - e, root = Math.Sqrt(r3 * r3 - s * s);
                // r2 e^{it2} = r4 + i e + r3 e^{it3} with t3 near 180°: the slider is right of A, x4 = r2 cos t2 + sqrt(r3^2 - (r2 sin t2 - e)^2)
                double x4 = r2 * Math.Cos(t) + root, v4 = -r2 * Math.Sin(t) - s * r2 * Math.Cos(t) / root;
                LoopPose q = LoopSolver.Solve(m, t, guess);
                guess = new Dictionary<string, double>(q.Value);
                worst = Math.Max(worst, Math.Abs(q.Value["r4"] - x4));
                worstV = Math.Max(worstV, Math.Abs(q.H["r4"] - v4));
            }
            log.AppendLine("loop solver vs closed-form offset slider-crank: worst r4 " + worst.ToString("E2") + ", worst f4 " + worstV.ToString("E2"));
            check("loop solver reproduces the offset slider-crank position < 1e-9", worst < 1e-9);
            check("loop solver reproduces the slider velocity coefficient < 1e-8", worstV < 1e-8);
        }

        /// <summary>2022S 機動學(二) exam 1 (official TA solution, 2022S_E1_sol.pdf p.1–2): offset slider-crank with a geared motor.</summary>
        static void PastExam(StringBuilder log, Action<string, bool> check)
        {
            const string json = @"{""length_unit"":""cm"",
              ""vectors"":{""r2"":{""len"":15,""ang"":""t2""},""r3"":{""len"":40,""ang"":""t3""},""r4"":{""len"":""r4"",""ang"":0},""r1"":{""len"":5,""ang"":90},
                           ""g2"":{""len"":7.5,""ang"":""t2""},""g3"":{""len"":20,""ang"":""t3""}},
              ""loops"":[""r2 - r4 - r1 - r3""],""points"":{""G2"":""g2"",""G3"":""r4 + r1 + g3"",""G4"":""r4 + r1""},
              ""masses"":[{""name"":""link2"",""point"":""G2"",""mass"":1.5,""angle"":""t2"",""inertia"":0.0035},
                          {""name"":""link3"",""point"":""G3"",""mass"":3,""angle"":""t3"",""inertia"":0.06},{""name"":""slider4"",""point"":""G4"",""mass"":3}],
              ""motor"":{""ratio"":10,""inertia"":0.008,""T0"":5,""slope"":-0.026525823848649224},
              ""loads"":[{""force"":[50,0],""at"":""G4"",""when"":{""var"":""r4"",""rate"":""<=0""}}],
              ""input"":{""var"":""t2""},""guess"":{""t3"":168,""r4"":46},""poses"":{""at"":[60],""speed"":0,""accel"":0}}";
            using JsonDocument d = JsonDocument.Parse(json);
            JsonObject r = LoopRun.Solve(d.RootElement);
            JsonNode p = r["poses"]![0]!;
            double t3 = p["variables"]!["t3"]!["value"]!.GetValue<double>(), r4 = p["variables"]!["r4"]!["value"]!.GetValue<double>();
            double f4 = p["variables"]!["r4"]!["h"]!.GetValue<double>(), h3 = p["variables"]!["t3"]!["h"]!.GetValue<double>();
            double sumA = p["dynamics"]!["sum_A"]!.GetValue<double>(), q = p["dynamics"]!["generalised_load_Q"]!.GetValue<double>();
            double alpha = (10 * 5 + q) / sumA;   // motor torque at rest: ratio * T0
            log.AppendLine(string.Format(Inv, "2022S_E1 at 60°: θ3 {0:F4}°, r4 {1:F4} cm, h3 {2:F5}, f4 {3:F4} cm, ΣA {4:F6} kg·m², initial α2 {5:F4} rad/s² (official 168.4771, 46.6938, −0.1914, −14.5197, —, 45.5476)", t3, r4, h3, f4, sumA, alpha));
            check("2022S_E1 position matches the official solution", Math.Abs(t3 - 168.4771) < 5e-4 && Math.Abs(r4 - 46.6938) < 5e-4);
            check("2022S_E1 kinematic coefficients match the official solution (0.5 %)", Math.Abs(h3 + 0.1914) < 0.005 * 0.1914 && Math.Abs(f4 + 14.5197) < 0.005 * 14.5197);
            check("2022S_E1 initial angular acceleration matches the official 45.5476 rad/s² (0.5 %)", Math.Abs(alpha - 45.5476) < 0.005 * 45.5476);
            check("2022S_E1 cross-check (finite differences) passed", p["cross_check"]!["passed"]!.GetValue<bool>());
        }
    }
}

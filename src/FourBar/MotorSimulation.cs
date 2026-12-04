using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;

namespace FourBar
{
    public sealed class MotorParameters
    {
        public double StallTorque = 1, NoLoadRpm = 120, Flywheel, Friction, Step = 0.001, Duration = 5;
        public MotorParameters Clone() { return (MotorParameters)MemberwiseClone(); }
    }

    public struct MotorSample
    {
        public double Time, Q, Speed, Acceleration, Torque;
    }

    public sealed class MotorResult
    {
        public readonly List<MotorSample> Samples = new List<MotorSample>();
        public string Error;
        public bool Stalled, HasCycle, Steady;
        public double MeanSpeed, Fluctuation;
        public int CycleSamples;
    }

    public static class MotorSimulation
    {
        /// <summary>Strict circle-intersection inequalities guarantee a regular full input revolution.</summary>
        public static bool FullRotation(Linkage m)
        {
            return m.D + m.R2 < m.R3 + m.R4 && Math.Abs(m.D - m.R2) > Math.Abs(m.R3 - m.R4);
        }

        /// <summary>Equivalent inertia and its q derivative, using velocity and acceleration coefficients in SI.</summary>
        public static bool Inertia(Linkage m, double q, double flywheel, out double j, out double derivative)
        {
            j = flywheel; derivative = 0;
            Pose p = m.Solve(q);
            if (!p.Valid || !double.IsFinite(p.Alpha3) || !double.IsFinite(p.Alpha4)) return false;
            DynamicsParameters d = m.Dynamics;
            LinkMass[] links = { d.Crank, d.Coupler, d.Rocker };
            double[] angles = { q, p.Theta3, p.Theta4 }, rates = { 1, p.Omega3, p.Omega4 }, accels = { 0, p.Alpha3, p.Alpha4 };
            double[] vx0 = { 0, -m.R2 * Math.Sin(q) / 1000, 0 }, vy0 = { 0, m.R2 * Math.Cos(q) / 1000, 0 };
            double[] ax0 = { 0, -m.R2 * Math.Cos(q) / 1000, 0 }, ay0 = { 0, -m.R2 * Math.Sin(q) / 1000, 0 };
            for (int i = 0; i < 3; i++)
            {
                double r = links[i].Distance / 1000, a = angles[i] + links[i].Offset;
                double x = r * Math.Cos(a), y = r * Math.Sin(a), w = rates[i], alpha = accels[i];
                double vx = vx0[i] - w * y, vy = vy0[i] + w * x;
                double ax = ax0[i] - w * w * x - alpha * y, ay = ay0[i] - w * w * y + alpha * x;
                j += links[i].Mass * (vx * vx + vy * vy) + links[i].Inertia * w * w;
                derivative += 2 * (links[i].Mass * (vx * ax + vy * ay) + links[i].Inertia * w * alpha);
            }
            j += d.Payload * (p.VPx * p.VPx + p.VPy * p.VPy) / 1000000;
            derivative += 2 * d.Payload * (p.VPx * p.APx + p.VPy * p.APy) / 1000000;
            return j > 1e-12 && double.IsFinite(j) && double.IsFinite(derivative);
        }

        public static bool Evaluate(Linkage model, MotorParameters motor, double q, double speed, out double acceleration, out double torque)
        {
            acceleration = torque = double.NaN;
            double j, dj;
            if (!Inertia(model, q, motor.Flywheel, out j, out dj) || motor.NoLoadRpm <= 0) return false;
            DynamicsResult statics = Dynamics.Solve(model, model.Dynamics, q, 0);
            if (!statics.Valid) return false;
            torque = motor.StallTorque * (1 - speed / (motor.NoLoadRpm * 2 * Math.PI / 60));
            acceleration = (torque - statics.InputTorque - motor.Friction * speed - 0.5 * dj * speed * speed) / j;
            return double.IsFinite(acceleration) && double.IsFinite(torque);
        }

        /// <param name="checkStep">false: plain fixed-step RK4 without the comparison against two half steps (used by the time-step convergence study).</param>
        public static MotorResult Run(Linkage source, MotorParameters motor, double initialAngle, double initialSpeed, CancellationToken cancel, bool checkStep = true)
        {
            MotorResult result = new MotorResult();
            if (!FullRotation(source)) { result.Error = "Input cannot rotate continuously without a singularity."; return result; }
            if (motor.Step <= 0 || motor.Duration <= 0 || motor.Duration / motor.Step > 1000000 || motor.StallTorque < 0 || motor.NoLoadRpm <= 0 || motor.Flywheel < 0 || motor.Friction < 0)
            { result.Error = "Invalid motor parameters or more than one million steps."; return result; }
            Linkage model = source.Clone(); double q = initialAngle, w = initialSpeed, t = 0;
            int count = (int)Math.Ceiling(motor.Duration / motor.Step);
            for (int i = 0; i <= count; i++)
            {
                cancel.ThrowIfCancellationRequested();
                double a, torque;
                if (!Evaluate(model, motor, q, w, out a, out torque)) { result.Error = "Singular or non-finite simulation state."; return result; }
                result.Samples.Add(new MotorSample { Time = t, Q = q, Speed = w, Acceleration = a, Torque = torque });
                if (i == count) break;
                double h = Math.Min(motor.Step, motor.Duration - t), nextQ, nextW, halfQ, halfW, refinedQ, refinedW;
                if (!checkStep)
                {
                    if (!Step(model, motor, q, w, h, out nextQ, out nextW)) { result.Error = "Singular or non-finite simulation state."; return result; }
                    q = nextQ; w = nextW; t += h;
                    continue;
                }
                if (!Step(model, motor, q, w, h, out nextQ, out nextW) ||
                    !Step(model, motor, q, w, h / 2, out halfQ, out halfW) ||
                    !Step(model, motor, halfQ, halfW, h / 2, out refinedQ, out refinedW))
                { result.Error = "Singular or non-finite simulation state."; return result; }
                // A load that switches on or off at a window edge makes the acceleration jump: the error of one step across the edge is
                // first order in the step and does not shrink when the step is halved, so the step comparison cannot judge such a step.
                bool edge = CrossesLoadEdge(model.Dynamics, Math.Min(Math.Min(q, nextQ), Math.Min(halfQ, refinedQ)), Math.Max(Math.Max(q, nextQ), Math.Max(halfQ, refinedQ)));
                if (!edge && (Math.Abs(nextQ - refinedQ) > 1e-5 * Math.Max(1, Math.Abs(refinedQ - q)) || Math.Abs(nextW - refinedW) > 1e-5 * Math.Max(1, Math.Abs(refinedW))))
                { result.Error = "Time step is too large for this simulation; reduce it."; return result; }
                q = nextQ; w = nextW; t += h;
            }
            cancel.ThrowIfCancellationRequested();
            Summarize(result, cancel);
            cancel.ThrowIfCancellationRequested();
            return result;
        }

        /// <summary>Whether an edge of the load window (start or end angle, modulo 360 degrees) lies in the crank-angle interval (low, high].</summary>
        internal static bool CrossesLoadEdge(DynamicsParameters d, double low, double high)
        {
            if (!d.WindowEnabled || Math.Abs(d.WindowEndDeg - d.WindowStartDeg) >= 360) return false;
            foreach (double edge in new[] { d.WindowStartDeg * Math.PI / 180, d.WindowEndDeg * Math.PI / 180 })
                if (Math.Floor((high - edge) / (2 * Math.PI)) != Math.Floor((low - edge) / (2 * Math.PI))) return true;
            return false;
        }

        static bool Step(Linkage m, MotorParameters p, double q, double w, double h, out double qNext, out double wNext)
        {
            qNext = wNext = double.NaN;
            double a1, a2, a3, a4, unused;
            if (!Evaluate(m, p, q, w, out a1, out unused) ||
                !Evaluate(m, p, q + h * w / 2, w + h * a1 / 2, out a2, out unused) ||
                !Evaluate(m, p, q + h * (w + h * a1 / 2) / 2, w + h * a2 / 2, out a3, out unused) ||
                !Evaluate(m, p, q + h * (w + h * a2 / 2), w + h * a3, out a4, out unused)) return false;
            qNext = q + h / 6 * (w + 2 * (w + h * a1 / 2) + 2 * (w + h * a2 / 2) + w + h * a3);
            wNext = w + h / 6 * (a1 + 2 * a2 + 2 * a3 + a4);
            return double.IsFinite(qNext) && double.IsFinite(wNext);
        }

        static bool CycleStart(List<MotorSample> samples, int end, double target, out int index, out double time, out double speed)
        {
            index = end; time = speed = 0;
            while (index > 0 && samples[index].Q > target)
            {
                if (samples[index].Speed <= 0 || samples[index - 1].Speed <= 0 || samples[index].Q <= samples[index - 1].Q) return false;
                index--;
            }
            if (index == end || samples[index].Q > target) return false;
            MotorSample a = samples[index], b = samples[index + 1];
            double fraction = (target - a.Q) / (b.Q - a.Q);
            time = a.Time + fraction * (b.Time - a.Time); speed = a.Speed + fraction * (b.Speed - a.Speed);
            return true;
        }

        static void Summarize(MotorResult result, CancellationToken cancel)
        {
            if (result.Samples.Count < 2) return;
            MotorSample end = result.Samples[result.Samples.Count - 1];
            int dwell = result.Samples.Count - 1;
            while (dwell > 0 && end.Time - result.Samples[dwell].Time < 0.25 && Math.Abs(result.Samples[dwell].Speed) <= 0.01) { cancel.ThrowIfCancellationRequested(); dwell--; }
            result.Stalled = end.Time - result.Samples[dwell].Time >= 0.25 && Math.Abs(result.Samples[dwell].Speed) <= 0.01;
            int start; double startTime, startSpeed;
            result.HasCycle = CycleStart(result.Samples, result.Samples.Count - 1, end.Q - 2 * Math.PI, out start, out startTime, out startSpeed);
            if (!result.HasCycle) return;
            double min = startSpeed, max = startSpeed;
            for (int i = start + 1; i < result.Samples.Count; i++)
            { cancel.ThrowIfCancellationRequested(); min = Math.Min(min, result.Samples[i].Speed); max = Math.Max(max, result.Samples[i].Speed); }
            result.MeanSpeed = 2 * Math.PI / (end.Time - startTime);
            result.Fluctuation = (max - min) / result.MeanSpeed;
            result.CycleSamples = result.Samples.Count - start;
            int previous; double previousTime, previousSpeed;
            if (CycleStart(result.Samples, start + 1, end.Q - 4 * Math.PI, out previous, out previousTime, out previousSpeed))
            {
                double previousMean = 2 * Math.PI / (startTime - previousTime);
                result.Steady = Math.Abs(result.MeanSpeed - previousMean) <= 0.01 * Math.Max(Math.Abs(result.MeanSpeed), 1e-9);
            }
        }

        public static string Csv(MotorResult result)
        {
            StringBuilder sb = new StringBuilder("time_s,q_rad,speed_rad_s,acceleration_rad_s2,motor_torque_Nm\n");
            foreach (MotorSample s in result.Samples)
                sb.AppendFormat(CultureInfo.InvariantCulture, "{0:R},{1:R},{2:R},{3:R},{4:R}\n", s.Time, s.Q, s.Speed, s.Acceleration, s.Torque);
            return sb.ToString();
        }
    }
}

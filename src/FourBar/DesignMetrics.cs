using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;

namespace FourBar
{
    /// <summary>The numbers and curves by which designs are compared (and reported): kinematics, straight stroke, dynamics at the design speed and
    /// the verdicts of the requirement check.</summary>
    public sealed class DesignMetrics
    {
        public string Name, Type, Lengths;
        public Linkage Model;
        public double ValidFraction, RockerSwingDeg, MinTransmissionDeg, MaxVelocityRatio, MaxAccelerationRatio;
        public int DeadPoints;
        public double Stroke = double.NaN, StrokeDeviation;        // mm
        public double PeakTorque = double.NaN, PeakReaction = double.NaN, PeakShaking = double.NaN, Rpm;
        public int Passed, Failed, NotChecked;
        public const int Samples = 360;
        public readonly double[] Transmission = new double[Samples + 1], Torque = new double[Samples + 1], Reaction = new double[Samples + 1];
        public readonly PointF[] Curve = new PointF[Samples + 1];     // coupler point in the drawing plane (mm); X = NaN where the mechanism cannot be assembled

        public static DesignMetrics Compute(string name, Linkage source, CancellationToken cancel)
        {
            Linkage m = source.Clone();
            DesignMetrics r = new DesignMetrics { Name = name, Model = m };
            Summary s = Analysis.Analyze(m, 720);
            r.Type = Analysis.TypeText(s);
            r.Lengths = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:F1} / {1:F1} / {2:F1} / {3:F1}", m.D, m.R2, m.R3, m.R4);
            r.ValidFraction = s.ValidFraction; r.RockerSwingDeg = s.OutMaxDeg - s.OutMinDeg; r.MinTransmissionDeg = s.MinTrans;
            r.MaxVelocityRatio = s.MaxVelRatio; r.MaxAccelerationRatio = s.MaxAccRatio; r.DeadPoints = s.DeadPointsDeg.Count;
            DynamicsParameters d = m.Dynamics;
            r.Rpm = d.Rpm;
            double omega = d.Rpm * 2 * Math.PI / 60;
            PointF[] local = new PointF[Samples];
            int valid = 0; bool dynamicsOk = true;
            double torque = 0, reaction = 0, shaking = 0;
            for (int i = 0; i <= Samples; i++)
            {
                cancel.ThrowIfCancellationRequested();
                double q = 2 * Math.PI * i / Samples;
                Pose p = m.Solve(q);
                r.Transmission[i] = r.Torque[i] = r.Reaction[i] = double.NaN; r.Curve[i] = new PointF(float.NaN, float.NaN);
                if (!p.Valid) { if (i < Samples) dynamicsOk = false; continue; }
                double x, y; m.ToWorld(p.Px, p.Py, out x, out y);
                r.Curve[i] = new PointF((float)x, (float)y);
                r.Transmission[i] = p.EffectiveTransmissionDeg;
                if (i < Samples) { local[i] = new PointF((float)p.Px, (float)p.Py); valid++; }
                DynamicsResult f = Dynamics.Solve(m, d, q, omega);
                if (!f.Valid) { if (i < Samples) dynamicsOk = false; continue; }
                r.Torque[i] = f.InputTorque;
                r.Reaction[i] = Math.Max(Math.Max(Hypot(f.O2X, f.O2Y), Hypot(f.AX, f.AY)), Math.Max(Hypot(f.BX, f.BY), Hypot(f.O4X, f.O4Y)));
                if (i < Samples)
                {
                    torque = Math.Max(torque, Math.Abs(f.InputTorque)); reaction = Math.Max(reaction, r.Reaction[i]); shaking = Math.Max(shaking, Hypot(f.ShakingX, f.ShakingY));
                }
            }
            if (valid == Samples && dynamicsOk) { r.PeakTorque = torque; r.PeakReaction = reaction; r.PeakShaking = shaking; }
            r.StrokeDeviation = m.Requirements.StrokeDeviation;
            if (valid == Samples) r.Stroke = Requirements.LongestStroke(local, r.StrokeDeviation, cancel);
            foreach (RequirementRow row in Requirements.Check(m, null, cancel))
            {
                if (!row.Enabled || !row.Passed.HasValue) r.NotChecked += row.Enabled ? 1 : 0;
                else if (row.Passed.Value) r.Passed++; else r.Failed++;
            }
            return r;
        }

        static double Hypot(double x, double y) { return Math.Sqrt(x * x + y * y); }
    }
}

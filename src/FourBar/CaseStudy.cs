using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;

namespace FourBar
{
    /// <summary>
    /// The numbers of the case study "a feeder with a straight working stroke" and the helper steps that do not need a window: the task, the first
    /// design (a scaled Hoeken mechanism), scaling a synthesized design to the stroke, and the motor with its flywheel.
    /// </summary>
    public static class CaseStudy
    {
        public const double StrokeMm = 60, DeviationMm = 1, MinTransmissionDeg = 40, PayloadKg = 0.5, Rpm = 60, TorqueLimit = 0.6, FluctuationLimit = 0.2;
        public const double StallTorque = 1.5, NoLoadRpm = 66, Friction = 0.02, Flywheel = 0.15;
        public const string Shape = "D shape (flat bottom)";
        /// <summary>Target of the synthesis: straight bottom (the working stroke) and the height of the return arc, mm.</summary>
        public const double TargetStrokeMm = 80, TargetHeightMm = 35;
        /// <summary>Limits of the constrained synthesis (design C): longest link and longest / shortest link.</summary>
        public const double MaxLinkMm = 400, MaxLinkRatio = 8;
        public const int Seed = 1;

        /// <summary>
        /// The feeder target path in mm: a straight bottom from (-40, 0) to (40, 0), run left to right, then a half ellipse of 35 mm height back to
        /// the start; 64 points equally spaced along the length (exact geometry, no smoothing).
        /// </summary>
        public static PointF[] Target()
        {
            List<PointF> points = new List<PointF>();
            double half = TargetStrokeMm / 2;
            for (int i = 0; i < 400; i++) points.Add(new PointF((float)(-half + TargetStrokeMm * i / 400), 0));
            for (int i = 0; i < 400; i++)
            {
                double t = Math.PI * i / 400;
                points.Add(new PointF((float)(half * Math.Cos(t)), (float)(TargetHeightMm * Math.Sin(t))));
            }
            return PathSynthesis.Resample(points, PathSynthesis.Samples);
        }

        /// <summary>Design B: the path synthesis with only the assembly required (no full rotation, transmission-angle, ratio or length limit; either running direction).</summary>
        public static PathOptions OptionsB(int seed)
        {
            return new PathOptions { RequireFullRotation = false, MinTransmissionDeg = 0, MaxLinkRatio = double.MaxValue, MaxLength = Linkage.MaxLength, SameDirection = false, Seed = seed };
        }

        /// <summary>Design C: full crank rotation (one assembly branch the whole turn), minimum transmission angle, link ratio and length limits, the running direction of the target.</summary>
        public static PathOptions OptionsC(int seed)
        {
            return new PathOptions { RequireFullRotation = true, MinTransmissionDeg = MinTransmissionDeg, MaxLinkRatio = MaxLinkRatio, MaxLength = MaxLinkMm, SameDirection = true, Seed = seed };
        }

        /// <summary>Runs the synthesis of design B or C (several seconds: call it off the UI thread).</summary>
        public static PathResult Synthesize(PathOptions options, CancellationToken cancel)
        {
            return PathSynthesis.Run(Target(), options, null, cancel);
        }

        /// <summary>A synthesized design with the task applied and the target path kept for the drawing.</summary>
        public static Linkage FromSynthesis(Linkage synthesized)
        {
            Linkage m = Apply(synthesized);
            m.TargetPath = Target();
            return m;
        }

        /// <summary>The loads, the motor and the requirements of the task on a design (its dynamics start from the defaults of its size).</summary>
        public static Linkage Apply(Linkage source)
        {
            Linkage m = source.Clone();
            m.Dynamics = DynamicsParameters.Defaults(m);
            m.Dynamics.Payload = PayloadKg; m.Dynamics.Rpm = Rpm;
            MotorParameters motor = m.Motor;
            motor.StallTorque = StallTorque; motor.NoLoadRpm = NoLoadRpm; motor.Friction = Friction; motor.Flywheel = Flywheel; motor.Step = 0.001; motor.Duration = 20;
            RequirementLimits r = m.Requirements;
            r.FullRotation = true; r.Transmission = true; r.MinTransmission = MinTransmissionDeg; r.Path = false;
            r.Stroke = true; r.MinStroke = StrokeMm; r.StrokeDeviation = DeviationMm;
            r.Torque = true; r.MaxTorque = TorqueLimit; r.Reaction = true; r.Fluctuation = true; r.MaxFluctuation = FluctuationLimit; r.NoDeadPoints = true;
            m.TargetPath = null;
            return m;
        }

        /// <summary>The design with every length multiplied by <paramref name="k"/> (angles stay), with the task applied.</summary>
        public static Linkage Scaled(Linkage source, double k)
        {
            Linkage c = source.Clone();
            c.D *= k; c.R2 *= k; c.R3 *= k; c.R4 *= k; c.P *= k; c.Ox *= k; c.Oy *= k;
            return Apply(c);
        }

        /// <summary>The longest straight stroke (mm, within the deviation of the task) of the coupler curve; NaN when the mechanism does not turn fully.</summary>
        public static double Stroke(Linkage m, CancellationToken cancel)
        {
            PointF[] local = new PointF[360];
            for (int i = 0; i < 360; i++)
            {
                Pose p = m.Solve(2 * Math.PI * i / 360);
                if (!p.Valid) return double.NaN;
                local[i] = new PointF((float)p.Px, (float)p.Py);
            }
            return Requirements.LongestStroke(local, DeviationMm, cancel);
        }

        /// <summary>The smallest scale (rounded up to 0.01) at which the straight stroke reaches the required length; the stroke grows with the scale.</summary>
        public static double ScaleForStroke(Linkage shape, CancellationToken cancel)
        {
            double lo = 0.05, hi = 5;
            if (!(Stroke(Scaled(shape, hi), cancel) >= StrokeMm)) return double.NaN;
            for (int i = 0; i < 40; i++)
            {
                double mid = 0.5 * (lo + hi);
                if (Stroke(Scaled(shape, mid), cancel) >= StrokeMm) hi = mid; else lo = mid;
            }
            double k = Math.Ceiling(hi * 100) / 100;
            return Stroke(Scaled(shape, k), cancel) >= StrokeMm ? k : k + 0.01;
        }

        /// <summary>The first idea: the Hoeken straight-line mechanism scaled to the stroke.</summary>
        public static Linkage FirstDesign(out double scale, CancellationToken cancel)
        {
            scale = ScaleForStroke(Hoeken(), cancel);
            return Scaled(Hoeken(), scale);
        }

        /// <summary>Scale of design A that <see cref="FirstDesign"/> computes (the self test checks that it still does).</summary>
        public const double ScaleA = 0.32;

        /// <summary>The three designs of the case study with the task applied, as the Examples menu loads them. B and C are the results of
        /// <see cref="Synthesize"/> with <see cref="Seed"/>, stored here so that the menu is instant; the self test reruns the synthesis and compares.</summary>
        public static Linkage DesignA() { return Scaled(Hoeken(), ScaleA); }

        public static Linkage DesignB()
        {
            return FromSynthesis(new Linkage
            {
                D = 49.177659751617796, R2 = 18.14414851437624, R3 = 145.15318811480114, R4 = 114.76918492448408, P = 54.206092466862835,
                Delta = 2.467753503660816, Branch = -1, Ox = 11.394589886477588, Oy = -35.255575055572905, Phi = -1.3776352487060755
            });
        }

        public static Linkage DesignC()
        {
            return FromSynthesis(new Linkage
            {
                D = 102.31502099958037, R2 = 17.458004387749885, R3 = 23.039928784023797, R4 = 101.2042841038581, P = 31.465855004601682,
                Delta = -2.83117675201094, Branch = 1, Ox = 1.394722199353172, Oy = -14.249143865089437, Phi = -0.37842041084049194
            });
        }

        /// <summary>The Hoeken straight-line linkage: ground 2, crank 1, coupler 2.5, rocker 2.5, P on the coupler line 5 from A (crank 40 mm).</summary>
        public static Linkage Hoeken() { return new Linkage { D = 80, R2 = 40, R3 = 100, R4 = 100, P = 200, Delta = 0 }; }

        /// <summary>The same design without the flywheel on the crank (for the comparison of the speed fluctuation). Without the flywheel the
        /// crank speed changes much faster, so when the step check of the simulation fails the step is divided by 4 (at most 3 times);
        /// <paramref name="step"/> is the step used (s).</summary>
        public static MotorResult SimulateWithoutFlywheel(Linkage m, CancellationToken cancel, out double step)
        {
            Linkage c = m.Clone(); c.Motor.Flywheel = 0;
            MotorResult r = null;
            for (int i = 0; i < 4; i++)
            {
                r = MotorSimulation.Run(c, c.Motor, 0, 0, cancel);
                if (r.Error == null) break;
                c.Motor.Step /= 4;
            }
            step = c.Motor.Step;
            return r;
        }
    }
}

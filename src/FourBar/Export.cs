using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace FourBar
{
    /// <summary>
    /// "FourBar --export design.fbar folder" writes the numbers of a design for an outside program to re-check: cycle.csv (one crank turn at the
    /// design speed: positions, velocities, accelerations, joint forces, input torque, shaking force and moment), sim.csv (the motor time
    /// simulation) and params.json (every parameter, the units and the sign conventions). No window is opened.
    /// </summary>
    public static class Export
    {
        static readonly CultureInfo C = CultureInfo.InvariantCulture;

        public static int Run(string designFile, string folder)
        {
            Linkage m;
            try { m = DesignStore.Load(designFile); }
            catch (Exception e) when (e is IOException || e is FormatException || e is UnauthorizedAccessException)
            { Console.Error.WriteLine("Cannot read the design file: " + e.Message); return 2; }
            Directory.CreateDirectory(folder);
            MotorResult sim = MotorSimulation.Run(m, m.Motor, 0, 0, CancellationToken.None);
            File.WriteAllText(Path.Combine(folder, "cycle.csv"), Cycle(m, 360));
            File.WriteAllText(Path.Combine(folder, "sim.csv"), sim.Error == null ? MotorSimulation.Csv(sim) : MotorSimulation.Csv(new MotorResult()));
            File.WriteAllText(Path.Combine(folder, "params.json"), Parameters(m, sim, Path.GetFileName(designFile)));
            if (sim.Error != null) Console.Error.WriteLine("Motor simulation not run: " + sim.Error + " (sim.csv has the header only)");
            return 0;
        }

        public const string CycleHeader =
            "crank_deg,theta2_rad,theta3_rad,theta4_rad," +
            "O2_x_mm,O2_y_mm,A_x_mm,A_y_mm,B_x_mm,B_y_mm,O4_x_mm,O4_y_mm,P_x_mm,P_y_mm," +
            "G2_x_mm,G2_y_mm,G3_x_mm,G3_y_mm,G4_x_mm,G4_y_mm," +
            "omega2_rad_s,omega3_rad_s,omega4_rad_s,alpha2_rad_s2,alpha3_rad_s2,alpha4_rad_s2," +
            "vP_x_mm_s,vP_y_mm_s,vG2_x_mm_s,vG2_y_mm_s,vG3_x_mm_s,vG3_y_mm_s,vG4_x_mm_s,vG4_y_mm_s," +
            "aP_x_mm_s2,aP_y_mm_s2,aG2_x_mm_s2,aG2_y_mm_s2,aG3_x_mm_s2,aG3_y_mm_s2,aG4_x_mm_s2,aG4_y_mm_s2," +
            "transmission_deg," +
            "F_O2_x_N,F_O2_y_N,F_A_x_N,F_A_y_N,F_B_x_N,F_B_y_N,F_O4_x_N,F_O4_y_N,input_torque_Nm,shaking_x_N,shaking_y_N,shaking_moment_Nm,status";

        public static int CycleColumns { get { return CycleHeader.Split(',').Length; } }

        /// <summary>The crank turn at the constant design speed (crank acceleration 0) in <paramref name="steps"/> equal steps, both ends included;
        /// drawing-plane coordinates. A position that cannot be assembled (or whose forces are singular) has empty cells and status "invalid".</summary>
        public static string Cycle(Linkage m, int steps)
        {
            StringBuilder sb = new StringBuilder(CycleHeader).Append('\n');
            DynamicsParameters d = m.Dynamics;
            double omega = d.Rpm * 2 * Math.PI / 60;
            int columns = CycleColumns;
            for (int i = 0; i <= steps; i++)
            {
                double deg = 360.0 * i / steps, q = deg * Math.PI / 180;
                sb.Append(deg.ToString("R", C));
                double[] row = Row(m, q, omega);
                if (row == null) { sb.Append(new string(',', columns - 2)).Append(",invalid\n"); continue; }
                foreach (double v in row) sb.Append(',').Append(v.ToString("R", C));
                sb.Append(",ok\n");
            }
            return sb.ToString();
        }

        /// <summary>The numeric cells of one row after crank_deg (null when the position is not valid).</summary>
        public static double[] Row(Linkage m, double q, double omega)
        {
            Pose p = m.Solve(q);
            DynamicsResult f = Dynamics.Solve(m, m.Dynamics, q, omega);
            if (!p.Valid || !f.Valid) return null;
            DynamicsParameters d = m.Dynamics;
            double[] theta = { q, p.Theta3, p.Theta4 }, w = { omega, p.Omega3 * omega, p.Omega4 * omega }, a = { 0, p.Alpha3 * omega * omega, p.Alpha4 * omega * omega };
            // joints the centres of mass are measured from: O2 (crank), A (coupler, toward B), O4 (rocker); linkage frame, mm
            double[] jx = { 0, p.Ax, m.D }, jy = { 0, p.Ay, 0 };
            double[] jvx = { 0, -m.R2 * omega * Math.Sin(q), 0 }, jvy = { 0, m.R2 * omega * Math.Cos(q), 0 };
            double[] jax = { 0, -m.R2 * omega * omega * Math.Cos(q), 0 }, jay = { 0, -m.R2 * omega * omega * Math.Sin(q), 0 };
            LinkMass[] mass = { d.Crank, d.Coupler, d.Rocker };
            double[] g = new double[6], vg = new double[6], ag = new double[6];
            for (int i = 0; i < 3; i++)
            {
                double t = theta[i] + mass[i].Offset, rx = mass[i].Distance * Math.Cos(t), ry = mass[i].Distance * Math.Sin(t);
                m.ToWorld(jx[i] + rx, jy[i] + ry, out g[2 * i], out g[2 * i + 1]);
                Turn(m, jvx[i] - w[i] * ry, jvy[i] + w[i] * rx, out vg[2 * i], out vg[2 * i + 1]);
                Turn(m, jax[i] - w[i] * w[i] * rx - a[i] * ry, jay[i] - w[i] * w[i] * ry + a[i] * rx, out ag[2 * i], out ag[2 * i + 1]);
            }
            double o2x, o2y, ax, ay, bx, by, o4x, o4y, px, py, vpx, vpy, apx, apy;
            m.ToWorld(0, 0, out o2x, out o2y); m.ToWorld(p.Ax, p.Ay, out ax, out ay); m.ToWorld(p.Bx, p.By, out bx, out by);
            m.ToWorld(m.D, 0, out o4x, out o4y); m.ToWorld(p.Px, p.Py, out px, out py);
            Turn(m, p.VPx * omega, p.VPy * omega, out vpx, out vpy);
            Turn(m, p.APx * omega * omega, p.APy * omega * omega, out apx, out apy);
            return new[]
            {
                q + m.Phi, p.Theta3 + m.Phi, p.Theta4 + m.Phi,
                o2x, o2y, ax, ay, bx, by, o4x, o4y, px, py,
                g[0], g[1], g[2], g[3], g[4], g[5],
                w[0], w[1], w[2], a[0], a[1], a[2],
                vpx, vpy, vg[0], vg[1], vg[2], vg[3], vg[4], vg[5],
                apx, apy, ag[0], ag[1], ag[2], ag[3], ag[4], ag[5],
                p.EffectiveTransmissionDeg,
                f.O2X, f.O2Y, f.AX, f.AY, f.BX, f.BY, f.O4X, f.O4Y, f.InputTorque, f.ShakingX, f.ShakingY, f.ShakingMoment
            };
        }

        /// <summary>A vector of the linkage frame turned into the drawing plane (no translation).</summary>
        static void Turn(Linkage m, double x, double y, out double wx, out double wy)
        {
            double c = Math.Cos(m.Phi), s = Math.Sin(m.Phi);
            wx = c * x - s * y; wy = s * x + c * y;
        }

        /// <summary>params.json: every parameter of the design with its unit, the sign conventions and the equations of both files.</summary>
        public static string Parameters(Linkage m, MotorResult sim, string source)
        {
            using (MemoryStream stream = new MemoryStream())
            {
                using (Utf8JsonWriter j = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
                {
                    j.WriteStartObject();
                    j.WriteString("program", "FourBar");
                    if (source != null) j.WriteString("design_file", source);
                    j.WriteStartObject("units");
                    j.WriteString("length", "mm"); j.WriteString("angle", "rad unless the name ends in _deg"); j.WriteString("time", "s");
                    j.WriteString("mass", "kg"); j.WriteString("moment_of_inertia", "kg m^2 about the centre of mass"); j.WriteString("force", "N");
                    j.WriteString("torque", "N m"); j.WriteString("speed", "rad/s or rpm as named"); j.WriteString("gravity", "9.80665 m/s^2 along -y of the drawing plane");
                    j.WriteEndObject();

                    j.WriteStartObject("geometry");
                    Num(j, "ground_mm", m.D); Num(j, "crank_mm", m.R2); Num(j, "coupler_mm", m.R3); Num(j, "rocker_mm", m.R4);
                    Num(j, "coupler_point_distance_from_A_mm", m.P); Num(j, "coupler_point_angle_from_AB_rad", m.Delta);
                    j.WriteNumber("branch", m.Branch); j.WriteString("branch_meaning", "-1 open circuit, +1 crossed circuit (textbook definition, Norton Ex. 4-1): B lies left (+1) or right (-1) of the line from O4 to A");
                    Num(j, "O2_x_mm", m.Ox); Num(j, "O2_y_mm", m.Oy); Num(j, "ground_angle_rad", m.Phi);
                    j.WriteEndObject();

                    DynamicsParameters d = m.Dynamics;
                    j.WriteStartObject("dynamics");
                    Link(j, "crank", d.Crank, "O2, angle from O2->A"); Link(j, "coupler", d.Coupler, "A, angle from A->B"); Link(j, "rocker", d.Rocker, "O4, angle from O4->B");
                    Num(j, "payload_at_P_kg", d.Payload); Num(j, "force_at_P_x_N", d.ForceX); Num(j, "force_at_P_y_N", d.ForceY);
                    Num(j, "rocker_load_torque_Nm", d.LoadTorque); Num(j, "design_speed_rpm", d.Rpm); j.WriteBoolean("gravity", d.Gravity);
                    j.WriteBoolean("load_window", d.WindowEnabled); Num(j, "load_window_start_deg", d.WindowStartDeg); Num(j, "load_window_end_deg", d.WindowEndDeg);
                    j.WriteString("load_window_meaning", "when on, the force at P and the rocker load torque act only for crank angles from start to end (inclusive, modulo 360)");
                    j.WriteEndObject();

                    MotorParameters motor = m.Motor;
                    j.WriteStartObject("motor");
                    Num(j, "stall_torque_Nm", motor.StallTorque); Num(j, "no_load_speed_rpm", motor.NoLoadRpm); Num(j, "flywheel_kg_m2", motor.Flywheel);
                    Num(j, "viscous_friction_Nm_s", motor.Friction); Num(j, "time_step_s", motor.Step); Num(j, "duration_s", motor.Duration);
                    Num(j, "initial_crank_angle_rad", 0); Num(j, "initial_speed_rad_s", 0);
                    j.WriteEndObject();

                    RequirementLimits r = m.Requirements;
                    j.WriteStartObject("requirements");
                    j.WriteBoolean("full_rotation", r.FullRotation); j.WriteBoolean("min_transmission_enabled", r.Transmission); Num(j, "min_transmission_deg", r.MinTransmission);
                    j.WriteBoolean("path_enabled", r.Path); Num(j, "max_path_rms_mm", r.MaxRms); Num(j, "max_path_error_mm", r.MaxPathError);
                    j.WriteBoolean("stroke_enabled", r.Stroke); Num(j, "min_stroke_mm", r.MinStroke); Num(j, "stroke_deviation_mm", r.StrokeDeviation);
                    j.WriteBoolean("torque_enabled", r.Torque); Num(j, "max_input_torque_Nm", r.MaxTorque);
                    j.WriteBoolean("reaction_enabled", r.Reaction); Num(j, "max_joint_reaction_N", r.MaxReaction);
                    j.WriteBoolean("fluctuation_enabled", r.Fluctuation); Num(j, "max_speed_fluctuation", r.MaxFluctuation);
                    j.WriteBoolean("no_dead_points", r.NoDeadPoints);
                    j.WriteEndObject();

                    if (m.TargetPath != null)
                    {
                        j.WriteStartArray("target_path_mm");
                        foreach (System.Drawing.PointF t in m.TargetPath) { j.WriteStartArray(); j.WriteNumberValue((double)t.X); j.WriteNumberValue((double)t.Y); j.WriteEndArray(); }
                        j.WriteEndArray();
                    }

                    j.WriteStartObject("conventions");
                    j.WriteString("frames", "Linkage frame: O2 at the origin, O4 on +x at the ground length. Drawing plane = linkage frame turned by ground_angle_rad and moved by (O2_x_mm, O2_y_mm). All positions, vectors and angles in cycle.csv are in the drawing plane.");
                    j.WriteString("angles", "Counter-clockwise positive. theta2 = crank O2->A, theta3 = coupler A->B, theta4 = rocker O4->B. crank_deg is the crank angle in the linkage frame (theta2 = crank_deg + ground angle).");
                    j.WriteString("coupler_point", "P = A + distance * (cos, sin)(theta3 + angle_from_AB).");
                    j.WriteString("centres_of_mass", "G2 = O2 + d2 (cos, sin)(theta2 + offset2); G3 = A + d3 (cos, sin)(theta3 + offset3); G4 = O4 + d4 (cos, sin)(theta4 + offset4).");
                    j.WriteString("joint_forces", "F_O2 = force of the ground on the crank at O2; F_A = force of the crank on the coupler at A; F_B = force of the coupler on the rocker at B; F_O4 = force of the ground on the rocker at O4.");
                    j.WriteString("input_torque", "Torque of the motor on the crank, counter-clockwise positive. In cycle.csv the crank turns at the constant design speed (alpha2 = 0).");
                    j.WriteString("loads", "Payload = point mass at P (inertia and gravity). External force acts at P. Rocker load torque acts on the rocker, counter-clockwise positive.");
                    j.WriteString("shaking", "Shaking force = force of the mechanism on the ground = -(F_O2 + F_O4). Shaking moment = moment of the mechanism on the ground about O2 = -(r_O4 x F_O4) - input torque.");
                    j.WriteString("cycle_equations", "Newton-Euler for the three links (9 linear equations: 8 joint force components and the input torque), kinematics from the closed-form position solution and its exact derivatives.");
                    j.WriteString("motor_model", "Motor torque T_m = stall_torque * (1 - q'/no_load_speed). Equation of motion J(q) q'' + 0.5 J'(q) q'^2 = T_m - T_static(q) - c q', with J(q) = flywheel + sum(m v_G^2 + I w^2) per unit crank speed (payload included) and T_static the input torque at zero speed from the force equations (gravity and loads).");
                    j.WriteString("integration", "Fourth-order Runge-Kutta with fixed time step; every step is checked against two half steps and the run stops with an error when they differ by more than 1e-5 (relative).");
                    j.WriteString("sim_csv", "time_s, q_rad (crank angle in the linkage frame, accumulated), speed_rad_s = q', acceleration_rad_s2 = q'', motor_torque_Nm = T_m.");
                    j.WriteEndObject();

                    if (sim != null)
                    {
                        j.WriteStartObject("simulation");
                        if (sim.Error != null) j.WriteString("error", sim.Error);
                        else
                        {
                            j.WriteNumber("samples", sim.Samples.Count); j.WriteBoolean("stalled", sim.Stalled); j.WriteBoolean("steady", sim.Steady);
                            if (sim.HasCycle) { Num(j, "mean_speed_rad_s", sim.MeanSpeed); Num(j, "speed_fluctuation", sim.Fluctuation); }
                            j.WriteString("speed_fluctuation_meaning", "(max - min) / mean speed over the last full crank turn");
                        }
                        j.WriteEndObject();
                    }
                    j.WriteEndObject();
                }
                return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
            }
        }

        static void Num(Utf8JsonWriter j, string name, double value)
        {
            if (double.IsFinite(value)) j.WriteNumber(name, value); else j.WriteNull(name);
        }

        static void Link(Utf8JsonWriter j, string name, LinkMass l, string from)
        {
            j.WriteStartObject(name);
            Num(j, "mass_kg", l.Mass); Num(j, "centre_of_mass_distance_mm", l.Distance); Num(j, "centre_of_mass_offset_rad", l.Offset);
            Num(j, "inertia_kg_m2", l.Inertia); j.WriteBoolean("slender_bar_automatic", l.Auto); j.WriteString("measured_from", from);
            j.WriteEndObject();
        }
    }
}

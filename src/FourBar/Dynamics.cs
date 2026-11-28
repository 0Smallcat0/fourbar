using System;

namespace FourBar
{
    /// <summary>Mass properties use kg, mm and kg m²; angles and angular rates use radians.</summary>
    public sealed class LinkMass
    {
        public double Mass, Distance, Offset, Inertia;
        public bool Auto = true;
        public static LinkMass Slender(double lengthMm, double mass)
        {
            return new LinkMass { Mass = mass, Distance = lengthMm / 2, Inertia = mass * Math.Pow(lengthMm / 1000, 2) / 12 };
        }
        public LinkMass Clone() { return new LinkMass { Mass = Mass, Distance = Distance, Offset = Offset, Inertia = Inertia, Auto = Auto }; }
        public void UpdateAuto(double lengthMm)
        {
            if (!Auto) return;
            Distance = lengthMm / 2;
            Offset = 0;
            Inertia = Mass * Math.Pow(lengthMm / 1000, 2) / 12;
        }
    }

    public sealed class DynamicsParameters
    {
        public LinkMass Crank, Coupler, Rocker;
        public double Payload, ForceX, ForceY, LoadTorque, Rpm;
        public bool Gravity = true, WindowEnabled;
        public double WindowStartDeg, WindowEndDeg = 360;
        public static DynamicsParameters Defaults(Linkage m)
        {
            return new DynamicsParameters { Crank = LinkMass.Slender(m.R2, 1), Coupler = LinkMass.Slender(m.R3, 1), Rocker = LinkMass.Slender(m.R4, 1), Rpm = 60 };
        }
        public DynamicsParameters Clone()
        {
            return new DynamicsParameters { Crank = Crank.Clone(), Coupler = Coupler.Clone(), Rocker = Rocker.Clone(), Payload = Payload,
                ForceX = ForceX, ForceY = ForceY, LoadTorque = LoadTorque, Rpm = Rpm, Gravity = Gravity,
                WindowEnabled = WindowEnabled, WindowStartDeg = WindowStartDeg, WindowEndDeg = WindowEndDeg };
        }
    }

    public sealed class DynamicsResult
    {
        public bool Valid;
        public string Reason;
        // Forces on crank at O2, coupler at A, rocker at B and rocker at O4, in world coordinates.
        public double O2X, O2Y, AX, AY, BX, BY, O4X, O4Y, InputTorque;
        public double ShakingX, ShakingY, ShakingMoment;
    }

    public static class Dynamics
    {
        const double G = 9.80665;
        static double Cross(double x, double y, double fx, double fy) { return x * fy - y * fx; }
        static void Rotate(double phi, double x, double y, out double X, out double Y)
        {
            X = Math.Cos(phi) * x - Math.Sin(phi) * y;
            Y = Math.Sin(phi) * x + Math.Cos(phi) * y;
        }
        static double NormDeg(double a) { a %= 360; return a < 0 ? a + 360 : a; }

        /// <summary>Counterclockwise applied rocker torque and input torque are positive. Frame moment is about O2.</summary>
        public static DynamicsResult Solve(Linkage m, DynamicsParameters d, double q, double omega, double alpha = 0)
        {
            DynamicsResult result = new DynamicsResult();
            Pose p = m.Solve(q);
            if (!p.Valid || !double.IsFinite(p.Omega3) || !double.IsFinite(p.Alpha3) || Math.Abs(Math.Sin(p.Theta3 - p.Theta4)) < 1e-8)
            { result.Reason = "Unassemblable or singular position"; return result; }

            double[] theta = { q, p.Theta3, p.Theta4 };
            double[] w = { omega, p.Omega3 * omega, p.Omega4 * omega };
            double[] a = { alpha, p.Alpha3 * omega * omega + p.Omega3 * alpha, p.Alpha4 * omega * omega + p.Omega4 * alpha };
            LinkMass[] mass = { d.Crank, d.Coupler, d.Rocker };
            double[] jx = { 0, p.Ax / 1000, m.D / 1000 }, jy = { 0, p.Ay / 1000, 0 };
            double[] jax = { 0, -m.R2 / 1000 * (omega * omega * Math.Cos(q) + alpha * Math.Sin(q)), 0 };
            double[] jay = { 0, m.R2 / 1000 * (-omega * omega * Math.Sin(q) + alpha * Math.Cos(q)), 0 };
            double[] cx = new double[3], cy = new double[3], ax = new double[3], ay = new double[3];
            for (int i = 0; i < 3; i++)
            {
                double r = mass[i].Distance / 1000, t = theta[i] + mass[i].Offset;
                double x = r * Math.Cos(t), y = r * Math.Sin(t), X, Y;
                Rotate(m.Phi, jx[i] + x, jy[i] + y, out cx[i], out cy[i]);
                Rotate(m.Phi, jax[i] - w[i] * w[i] * x - a[i] * y, jay[i] - w[i] * w[i] * y + a[i] * x, out X, out Y);
                ax[i] = X; ay[i] = Y;
            }
            double AX, AY, BX, BY, O4X, O4Y, PX, PY, pax, pay;
            Rotate(m.Phi, p.Ax / 1000, p.Ay / 1000, out AX, out AY);
            Rotate(m.Phi, p.Bx / 1000, p.By / 1000, out BX, out BY);
            Rotate(m.Phi, m.D / 1000, 0, out O4X, out O4Y);
            Rotate(m.Phi, p.Px / 1000, p.Py / 1000, out PX, out PY);
            Rotate(m.Phi, (p.APx * omega * omega + p.VPx * alpha) / 1000, (p.APy * omega * omega + p.VPy * alpha) / 1000, out pax, out pay);
            double angle = NormDeg(q * 180 / Math.PI), start = NormDeg(d.WindowStartDeg), end = NormDeg(d.WindowEndDeg);
            bool active = !d.WindowEnabled || Math.Abs(d.WindowEndDeg - d.WindowStartDeg) >= 360 ||
                (start <= end ? angle >= start && angle <= end : angle >= start || angle <= end);
            double fx = active ? d.ForceX : 0, fy = active ? d.ForceY : 0, torque = active ? d.LoadTorque : 0;
            double gravity = d.Gravity ? G : 0;
            // The payload is treated as a point mass acted on by the external force and gravity.
            double px = fx - d.Payload * pax, py = fy - d.Payload * (pay + gravity);
            double[,] b = new double[9, 10];
            // Crank: O2 force minus force on the coupler at A.
            b[0, 0] = 1; b[0, 2] = -1; b[0, 9] = mass[0].Mass * ax[0];
            b[1, 1] = 1; b[1, 3] = -1; b[1, 9] = mass[0].Mass * (ay[0] + gravity);
            b[2, 0] = cy[0]; b[2, 1] = -cx[0]; b[2, 2] = AY - cy[0]; b[2, 3] = cx[0] - AX; b[2, 8] = 1; b[2, 9] = mass[0].Inertia * a[0];
            // Coupler: A force minus force on the rocker at B, plus the effective P force.
            b[3, 2] = 1; b[3, 4] = -1; b[3, 9] = mass[1].Mass * ax[1] - px;
            b[4, 3] = 1; b[4, 5] = -1; b[4, 9] = mass[1].Mass * (ay[1] + gravity) - py;
            b[5, 2] = cy[1] - AY; b[5, 3] = AX - cx[1]; b[5, 4] = BY - cy[1]; b[5, 5] = cx[1] - BX;
            b[5, 9] = mass[1].Inertia * a[1] - Cross(PX - cx[1], PY - cy[1], px, py);
            // Rocker: B and O4 forces and the applied load torque.
            b[6, 4] = 1; b[6, 6] = 1; b[6, 9] = mass[2].Mass * ax[2];
            b[7, 5] = 1; b[7, 7] = 1; b[7, 9] = mass[2].Mass * (ay[2] + gravity);
            b[8, 4] = cy[2] - BY; b[8, 5] = BX - cx[2]; b[8, 6] = cy[2] - O4Y; b[8, 7] = O4X - cx[2]; b[8, 9] = mass[2].Inertia * a[2] - torque;
            for (int k = 0; k < 9; k++)
            {
                int pivot = k;
                for (int i = k + 1; i < 9; i++) if (Math.Abs(b[i, k]) > Math.Abs(b[pivot, k])) pivot = i;
                if (Math.Abs(b[pivot, k]) < 1e-12) { result.Reason = "Singular force system"; return result; }
                for (int j = k; j <= 9; j++) { double t = b[k, j]; b[k, j] = b[pivot, j]; b[pivot, j] = t; }
                double v = b[k, k]; for (int j = k; j <= 9; j++) b[k, j] /= v;
                for (int i = 0; i < 9; i++) if (i != k) { v = b[i, k]; for (int j = k; j <= 9; j++) b[i, j] -= v * b[k, j]; }
            }
            for (int i = 0; i < 9; i++)
                if (!double.IsFinite(b[i, 9])) { result.Reason = "Non-finite force result"; return result; }
            result.O2X = b[0, 9]; result.O2Y = b[1, 9]; result.AX = b[2, 9]; result.AY = b[3, 9];
            result.BX = b[4, 9]; result.BY = b[5, 9]; result.O4X = b[6, 9]; result.O4Y = b[7, 9]; result.InputTorque = b[8, 9];
            result.ShakingX = -result.O2X - result.O4X; result.ShakingY = -result.O2Y - result.O4Y;
            result.ShakingMoment = -Cross(O4X, O4Y, result.O4X, result.O4Y) - result.InputTorque;
            result.Valid = true;
            return result;
        }
    }
}

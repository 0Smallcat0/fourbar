using System;
using System.Globalization;
using System.Text;

namespace FourBar
{
    /// <summary>One-degree inverse-dynamics sweep. Invalid positions stay empty in exported data.</summary>
    public static class DynamicsCycle
    {
        public static DynamicsResult[] Calculate(Linkage model)
        {
            DynamicsParameters d = model.Dynamics;
            DynamicsResult[] results = new DynamicsResult[361];
            for (int i = 0; i <= 360; i++)
                results[i] = Dynamics.Solve(model, d, i * Math.PI / 180, d.Rpm * 2 * Math.PI / 60);
            return results;
        }

        public static string Csv(Linkage model)
        {
            StringBuilder sb = new StringBuilder("crank_deg,O2x_N,O2y_N,Ax_N,Ay_N,Bx_N,By_N,O4x_N,O4y_N,input_torque_Nm,shaking_x_N,shaking_y_N,shaking_moment_Nm,status\n");
            DynamicsResult[] cycle = Calculate(model);
            for (int i = 0; i < cycle.Length; i++)
            {
                DynamicsResult r = cycle[i];
                sb.Append(i.ToString(CultureInfo.InvariantCulture)).Append(',');
                if (!r.Valid) { sb.Append(",,,,,,,,,,,,invalid\n"); continue; }
                double[] values = { r.O2X, r.O2Y, r.AX, r.AY, r.BX, r.BY, r.O4X, r.O4Y, r.InputTorque, r.ShakingX, r.ShakingY, r.ShakingMoment };
                foreach (double v in values) sb.Append(v.ToString("R", CultureInfo.InvariantCulture)).Append(',');
                sb.Append("ok\n");
            }
            return sb.ToString();
        }
    }
}

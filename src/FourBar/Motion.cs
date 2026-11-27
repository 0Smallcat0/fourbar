using System;
using System.Globalization;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>A number box that was emptied (or left with text that is not a number) shows the value in use again when it loses the focus.</summary>
    public static class NumberBox
    {
        public static void Keep(NumericUpDown n)
        {
            n.Leave += (s, e) => n.Text = n.Value.ToString("F" + n.DecimalPlaces, CultureInfo.CurrentCulture);
        }
    }

    /// <summary>Input motion for the animated previews: full turns for a crank, back and forth for a rocker.</summary>
    public static class Motion
    {
        /// <summary>The preferred input angle if the linkage assembles there, otherwise the first angle after it that does.</summary>
        public static double FirstValid(Linkage m, double preferred)
        {
            for (int i = 0; i < 360; i++)
            {
                double a = preferred + i * Math.PI / 180;
                if (m.Solve(a).Valid) return a % (2 * Math.PI);
            }
            return preferred;
        }

        /// <summary>One animation step. At a dead point the direction is reversed and the angle stays where it is.</summary>
        public static double Next(Linkage m, double angle, double step, ref int direction)
        {
            double a = (angle + step * direction) % (2 * Math.PI);
            if (m.Solve(a).Valid) return a;
            direction = -direction;
            return angle;
        }
    }
}

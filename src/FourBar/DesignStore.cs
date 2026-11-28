using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace FourBar
{
    /// <summary>
    /// Reads and writes designs as small "key=value" text files (*.fbar), the format used to import designs into the
    /// library and to export them again. The library itself is the SQLite database of <see cref="DesignDb"/>.
    /// </summary>
    public static class DesignStore
    {
        public const string Extension = ".fbar";

        public static string Serialize(Linkage m)
        {
            CultureInfo c = CultureInfo.InvariantCulture;     // a decimal point on every computer
            StringBuilder sb = new StringBuilder();
            Action<string, double> add = (key, value) => sb.Append(key).Append('=').Append(value.ToString("R", c)).Append('\n');
            add("d", m.D); add("r2", m.R2); add("r3", m.R3); add("r4", m.R4);
            add("p", m.P); add("delta", m.Delta); add("branch", m.Branch);
            add("ox", m.Ox); add("oy", m.Oy); add("phi", m.Phi);
            DynamicsParameters d = m.Dynamics;
            LinkMass[] links = { d.Crank, d.Coupler, d.Rocker };
            for (int i = 0; i < links.Length; i++)
            {
                string prefix = "dyn" + (i + 2);
                add(prefix + "mass", links[i].Mass); add(prefix + "distance", links[i].Distance);
                add(prefix + "offset", links[i].Offset); add(prefix + "inertia", links[i].Inertia);
                add(prefix + "auto", links[i].Auto ? 1 : 0);
            }
            add("dynpayload", d.Payload); add("dynfx", d.ForceX); add("dynfy", d.ForceY); add("dyntorque", d.LoadTorque);
            add("dynrpm", d.Rpm); add("dyngravity", d.Gravity ? 1 : 0); add("dynwindow", d.WindowEnabled ? 1 : 0);
            add("dynstart", d.WindowStartDeg); add("dynend", d.WindowEndDeg);
            MotorParameters motor = m.Motor;
            add("motorstall", motor.StallTorque); add("motorfree", motor.NoLoadRpm); add("motorflywheel", motor.Flywheel);
            add("motorfriction", motor.Friction); add("motorstep", motor.Step); add("motorduration", motor.Duration);
            return sb.ToString();
        }

        /// <summary>Parse the text of a design file. Throws FormatException with a message the user can act on.</summary>
        public static Linkage Parse(string text)
        {
            Linkage m = new Linkage();
            HashSet<string> seen = new HashSet<string>();
            Dictionary<string, double> dynamics = new Dictionary<string, double>();
            int number = 0;
            foreach (string raw in text.Split('\n'))
            {
                number++;
                string line = raw.Trim().TrimStart('﻿');
                if (line.Length == 0 || line.StartsWith("#")) continue;
                string[] kv = line.Split('=');
                double v;
                if (kv.Length != 2 || !double.TryParse(kv[1], NumberStyles.Float, CultureInfo.InvariantCulture, out v) || double.IsNaN(v) || double.IsInfinity(v))
                    throw new FormatException(Loc.F("Line {0} is not \"name=number\": {1}", number, line));
                string key = kv[0].Trim();
                switch (key)
                {
                    case "d": m.D = v; break;
                    case "r2": m.R2 = v; break;
                    case "r3": m.R3 = v; break;
                    case "r4": m.R4 = v; break;
                    case "p": m.P = v; break;
                    case "delta": m.Delta = v; break;
                    case "branch": m.Branch = v < 0 ? -1 : 1; break;
                    case "ox": m.Ox = v; break;
                    case "oy": m.Oy = v; break;
                    case "phi": m.Phi = v; break;
                    default: if (key.StartsWith("dyn", StringComparison.Ordinal) || key.StartsWith("motor", StringComparison.Ordinal)) dynamics[key] = v; continue;
                }
                seen.Add(key);
            }
            foreach (string key in new[] { "d", "r2", "r3", "r4" })
                if (!seen.Contains(key)) throw new FormatException(Loc.F("The file has no value for {0}.", key));
            Validate(m);
            DynamicsParameters d = m.Dynamics;
            LinkMass[] links = { d.Crank, d.Coupler, d.Rocker };
            for (int i = 0; i < links.Length; i++)
            {
                string prefix = "dyn" + (i + 2); double v;
                if (dynamics.TryGetValue(prefix + "mass", out v)) links[i].Mass = v;
                if (dynamics.TryGetValue(prefix + "distance", out v)) links[i].Distance = v;
                if (dynamics.TryGetValue(prefix + "offset", out v)) links[i].Offset = v;
                if (dynamics.TryGetValue(prefix + "inertia", out v)) links[i].Inertia = v;
                // Files written before the auto flag existed stored explicit mass properties.
                if (dynamics.TryGetValue(prefix + "auto", out v)) links[i].Auto = v != 0;
                else if (dynamics.ContainsKey(prefix + "distance") || dynamics.ContainsKey(prefix + "inertia")) links[i].Auto = false;
            }
            double value;
            if (dynamics.TryGetValue("dynpayload", out value)) d.Payload = value;
            if (dynamics.TryGetValue("dynfx", out value)) d.ForceX = value;
            if (dynamics.TryGetValue("dynfy", out value)) d.ForceY = value;
            if (dynamics.TryGetValue("dyntorque", out value)) d.LoadTorque = value;
            if (dynamics.TryGetValue("dynrpm", out value)) d.Rpm = value;
            if (dynamics.TryGetValue("dyngravity", out value)) d.Gravity = value != 0;
            if (dynamics.TryGetValue("dynwindow", out value)) d.WindowEnabled = value != 0;
            if (dynamics.TryGetValue("dynstart", out value)) d.WindowStartDeg = value;
            if (dynamics.TryGetValue("dynend", out value)) d.WindowEndDeg = value;
            foreach (LinkMass link in links)
                if (link.Mass < 0 || link.Mass > 100000 || link.Distance < 0 || link.Distance > 100000 || link.Inertia < 0 || link.Inertia > 1000000 || Math.Abs(link.Offset) > 20 * Math.PI)
                    throw new FormatException(Loc.T("Dynamics parameters are outside the allowed range."));
            if (d.Payload < 0 || d.Payload > 100000 || Math.Abs(d.ForceX) > 100000 || Math.Abs(d.ForceY) > 100000 || Math.Abs(d.LoadTorque) > 100000 || Math.Abs(d.Rpm) > 100000 || Math.Abs(d.WindowStartDeg) > 3600 || Math.Abs(d.WindowEndDeg) > 3600)
                throw new FormatException(Loc.T("Dynamics parameters are outside the allowed range."));
            MotorParameters motor = m.Motor;
            if (dynamics.TryGetValue("motorstall", out value)) motor.StallTorque = value;
            if (dynamics.TryGetValue("motorfree", out value)) motor.NoLoadRpm = value;
            if (dynamics.TryGetValue("motorflywheel", out value)) motor.Flywheel = value;
            if (dynamics.TryGetValue("motorfriction", out value)) motor.Friction = value;
            if (dynamics.TryGetValue("motorstep", out value)) motor.Step = value;
            if (dynamics.TryGetValue("motorduration", out value)) motor.Duration = value;
            if (motor.StallTorque < 0 || motor.StallTorque > 100000 || motor.NoLoadRpm < 0.001 || motor.NoLoadRpm > 100000 || motor.Flywheel < 0 || motor.Flywheel > 1000000 || motor.Friction < 0 || motor.Friction > 100000 || motor.Step < 0.000001 || motor.Step > 1 || motor.Duration < 0.001 || motor.Duration > 10000)
                throw new FormatException(Loc.T("Motor parameters are outside the allowed range."));
            return m;
        }

        /// <summary>Throws FormatException when the numbers cannot be a design (used for files and for database rows).</summary>
        public static void Validate(Linkage m)
        {
            foreach (double length in new[] { m.D, m.R2, m.R3, m.R4 })
                if (double.IsNaN(length) || length < Linkage.MinLength || length > Linkage.MaxLength)
                    throw new FormatException(Loc.F("Link lengths must be between {0} and {1}.", Linkage.MinLength, Linkage.MaxLength));
            if (double.IsNaN(m.P) || m.P < 0 || m.P > Linkage.MaxLength) throw new FormatException(Loc.T("The coupler point distance p is out of range."));
        }

        public static void Save(string path, Linkage m) { File.WriteAllText(path, Serialize(m), new UTF8Encoding(false)); }

        public static Linkage Load(string path) { return Parse(File.ReadAllText(path)); }

        /// <summary>Null when the name is acceptable for a design, otherwise the reason. Names stay usable as file names
        /// because designs are exported to .fbar files under their name.</summary>
        public static string CheckName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return Loc.T("Please type a name.");
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return Loc.T("The name contains a character that file names cannot have.");
            if (name.Length > 80) return Loc.T("The name is too long (80 characters at most).");
            return null;
        }

        /// <summary>Classic mechanisms put into the database the first time the program runs.</summary>
        public static IDictionary<string, Linkage> ExampleKeys()
        {
            return new Dictionary<string, Linkage>
            {
                { "Crank-rocker (default)", new Linkage() },
                { "Hoeken straight line", new Linkage { D = 80, R2 = 40, R3 = 100, R4 = 100, P = 200, Delta = 0 } },
                { "Chebyshev straight line", new Linkage { D = 80, R2 = 100, R3 = 40, R4 = 100, P = 20, Delta = 0 } },
                { "Drag link (double crank)", new Linkage { D = 30, R2 = 60, R3 = 70, R4 = 80, P = 45, Delta = 0.5 } },
                { "Triple rocker (dead points)", new Linkage { D = 100, R2 = 75, R3 = 90, R4 = 70, P = 60, Delta = 0.35 } },
                { "Parallelogram (change point)", new Linkage { D = 100, R2 = 50, R3 = 100, R4 = 50, P = 50, Delta = 0.9 } }
            };
        }

        /// <summary>The same designs under their names in the current interface language.</summary>
        public static IDictionary<string, Linkage> Examples()
        {
            Dictionary<string, Linkage> named = new Dictionary<string, Linkage>();
            foreach (KeyValuePair<string, Linkage> e in ExampleKeys()) named[Loc.T(e.Key)] = e.Value;
            return named;
        }
    }
}

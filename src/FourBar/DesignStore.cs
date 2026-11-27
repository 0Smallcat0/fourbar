using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace FourBar
{
    /// <summary>
    /// Reads and writes designs as small "key=value" text files (*.fbar) and manages the design library,
    /// which is simply a folder of such files next to the program.
    /// </summary>
    public static class DesignStore
    {
        public const string Extension = ".fbar";

        public static string DefaultLibraryFolder
        {
            get { return Path.Combine(AppContext.BaseDirectory, "library"); }
        }

        public static string Serialize(Linkage m)
        {
            CultureInfo c = CultureInfo.InvariantCulture;     // a decimal point on every computer
            StringBuilder sb = new StringBuilder();
            Action<string, double> add = (key, value) => sb.Append(key).Append('=').Append(value.ToString("R", c)).Append('\n');
            add("d", m.D); add("r2", m.R2); add("r3", m.R3); add("r4", m.R4);
            add("p", m.P); add("delta", m.Delta); add("branch", m.Branch);
            add("ox", m.Ox); add("oy", m.Oy); add("phi", m.Phi);
            return sb.ToString();
        }

        /// <summary>Parse the text of a design file. Throws FormatException with a message the user can act on.</summary>
        public static Linkage Parse(string text)
        {
            Linkage m = new Linkage();
            HashSet<string> seen = new HashSet<string>();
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
                    default: continue;
                }
                seen.Add(key);
            }
            foreach (string key in new[] { "d", "r2", "r3", "r4" })
                if (!seen.Contains(key)) throw new FormatException(Loc.F("The file has no value for {0}.", key));
            foreach (double length in new[] { m.D, m.R2, m.R3, m.R4 })
                if (length < Linkage.MinLength || length > Linkage.MaxLength)
                    throw new FormatException(Loc.F("Link lengths must be between {0} and {1}.", Linkage.MinLength, Linkage.MaxLength));
            if (m.P < 0 || m.P > Linkage.MaxLength) throw new FormatException(Loc.T("The coupler point distance p is out of range."));
            return m;
        }

        public static void Save(string path, Linkage m) { File.WriteAllText(path, Serialize(m), new UTF8Encoding(false)); }

        public static Linkage Load(string path) { return Parse(File.ReadAllText(path)); }

        /// <summary>Names (without extension) of the designs in a library folder, sorted.</summary>
        public static List<string> List(string folder)
        {
            if (!Directory.Exists(folder)) return new List<string>();
            return Directory.GetFiles(folder, "*" + Extension).Select(f => Path.GetFileNameWithoutExtension(f))
                            .OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public static string PathOf(string folder, string name) { return Path.Combine(folder, name + Extension); }

        /// <summary>Null when the name can be used as a file name, otherwise the reason.</summary>
        public static string CheckName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return Loc.T("Please type a name.");
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return Loc.T("The name contains a character that file names cannot have.");
            if (name.Length > 80) return Loc.T("The name is too long (80 characters at most).");
            return null;
        }

        /// <summary>Classic mechanisms written into a new library so that it is never empty.</summary>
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

        /// <summary>Create the folder and the example designs the first time the library is opened.</summary>
        public static void EnsureLibrary(string folder)
        {
            if (Directory.Exists(folder)) return;
            Directory.CreateDirectory(folder);
            foreach (KeyValuePair<string, Linkage> e in Examples()) Save(PathOf(folder, e.Key), e.Value);
        }
    }
}

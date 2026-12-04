using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace FourBar.Mech
{
    /// <summary>
    /// A planar mechanism written the way the course writes it: vector loops. Each vector has a length and an angle; each of the two is a
    /// constant, a variable, or a variable plus a constant offset ("t4+180"). Every loop is a signed sum of vectors equal to zero. Extra
    /// linear relations (rolling contact, rack, gear mesh, rigid angle offsets) join the loops. One variable is the input; the others are
    /// solved. Angles in the problem file are in degrees; lengths in the problem's length unit.
    /// </summary>
    public sealed class Slot
    {
        public string Var;          // null: constant
        public double Offset;       // constant value, or the offset added to the variable (deg for angles, length unit for lengths)
        public double Scale = 1;    // -t4 gives Scale = -1

        public static Slot Parse(JsonElement e, string what)
        {
            if (e.ValueKind == JsonValueKind.Number) return new Slot { Offset = e.GetDouble() };
            if (e.ValueKind != JsonValueKind.String) throw new FormatException(what + ": expected a number or a variable name");
            string s = e.GetString().Replace(" ", "");
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double c)) return new Slot { Offset = c };
            Slot r = new Slot();
            int i = 0;
            if (s.StartsWith("-")) { r.Scale = -1; i = 1; } else if (s.StartsWith("+")) i = 1;
            int j = i;
            while (j < s.Length && (char.IsLetterOrDigit(s[j]) || s[j] == '_')) j++;
            r.Var = s.Substring(i, j - i);
            if (r.Var.Length == 0 || char.IsDigit(r.Var[0])) throw new FormatException(what + ": cannot read '" + s + "'");
            if (j < s.Length)
            {
                if (!double.TryParse(s.Substring(j), NumberStyles.Float, CultureInfo.InvariantCulture, out double off))
                    throw new FormatException(what + ": cannot read the offset in '" + s + "'");
                r.Offset = off;
            }
            return r;
        }

        public override string ToString()
        {
            if (Var == null) return Offset.ToString("G6", CultureInfo.InvariantCulture);
            string v = (Scale < 0 ? "-" : "") + Var;
            return Offset == 0 ? v : v + (Offset > 0 ? "+" : "") + Offset.ToString("G6", CultureInfo.InvariantCulture);
        }
    }

    public sealed class VectorDef
    {
        public string Name;
        public Slot Len, Ang;
    }

    public sealed class Term { public string Vector; public int Sign; }

    /// <summary>Σ coef_i · x_i = rhs; angle variables enter in radians, lengths in the length unit.</summary>
    public sealed class Relation
    {
        public Dictionary<string, double> Coef = new Dictionary<string, double>();
        public double Rhs;
        public string Text;
    }

    public sealed class MassDef
    {
        public string Name, Point, Angle;    // point: a named point (its CG); angle: the variable giving the body's orientation (for I h²)
        public double Mass, Inertia;          // kg, kg·m²
    }

    public sealed class LoadDef
    {
        public string Kind;                   // "force" at a point, "torque" on an angle variable, "force_on" a length variable
        public string Point, Var;
        public double Fx, Fy, Value;
        public string WhenVar, WhenOp;        // the load acts only while that variable's rate (h·speed) satisfies WhenOp ("<=0", "<0", ">=0", ">0")
        public string Text;
    }

    public sealed class LoopModel
    {
        public string Title = "";
        public string LengthUnit = "m";
        public double ToMetre = 1;
        public readonly List<VectorDef> Vectors = new List<VectorDef>();
        public readonly Dictionary<string, VectorDef> ByName = new Dictionary<string, VectorDef>();
        public readonly List<List<Term>> Loops = new List<List<Term>>();
        public readonly List<Relation> Relations = new List<Relation>();
        public readonly Dictionary<string, List<Term>> Points = new Dictionary<string, List<Term>>();
        public readonly Dictionary<string, (string a, string b)> AnglesBetween = new Dictionary<string, (string, string)>();
        public readonly List<MassDef> Masses = new List<MassDef>();
        public readonly List<LoadDef> Loads = new List<LoadDef>();
        public double Gravity;                // m/s², acting in -y of the problem frame; 0 = none
        public string Input;
        public readonly HashSet<string> AngleVars = new HashSet<string>(), LengthVars = new HashSet<string>();
        public List<string> Unknowns = new List<string>();

        public bool IsAngle(string v) { return AngleVars.Contains(v); }

        public static LoopModel Parse(JsonElement root)
        {
            LoopModel m = new LoopModel();
            if (root.TryGetProperty("title", out JsonElement t)) m.Title = t.GetString();
            if (root.TryGetProperty("length_unit", out JsonElement u))
            {
                m.LengthUnit = u.GetString();
                switch (m.LengthUnit)
                {
                    case "m": m.ToMetre = 1; break;
                    case "cm": m.ToMetre = 0.01; break;
                    case "mm": m.ToMetre = 0.001; break;
                    case "in": m.ToMetre = 0.0254; break;
                    default: throw new FormatException("length_unit must be m, cm, mm or in");
                }
            }
            if (!root.TryGetProperty("vectors", out JsonElement vecs) || vecs.ValueKind != JsonValueKind.Object)
                throw new FormatException("'vectors' must be an object: name -> {len, ang}");
            foreach (JsonProperty p in vecs.EnumerateObject())
            {
                if (!p.Value.TryGetProperty("len", out JsonElement l) || !p.Value.TryGetProperty("ang", out JsonElement a))
                    throw new FormatException("vector " + p.Name + " needs 'len' and 'ang'");
                VectorDef v = new VectorDef { Name = p.Name, Len = Slot.Parse(l, p.Name + ".len"), Ang = Slot.Parse(a, p.Name + ".ang") };
                m.Vectors.Add(v); m.ByName[v.Name] = v;
                if (v.Len.Var != null) m.LengthVars.Add(v.Len.Var);
                if (v.Ang.Var != null) m.AngleVars.Add(v.Ang.Var);
            }
            foreach (string both in m.AngleVars.Intersect(m.LengthVars).ToList())
                throw new FormatException("variable " + both + " is used both as a length and as an angle");
            if (root.TryGetProperty("loops", out JsonElement loops))
                foreach (JsonElement l in loops.EnumerateArray()) m.Loops.Add(m.ParseSum(l.GetString(), "loop"));
            if (root.TryGetProperty("relations", out JsonElement rels))
                foreach (JsonElement r in rels.EnumerateArray()) m.Relations.Add(m.ParseRelation(r));
            if (root.TryGetProperty("points", out JsonElement pts))
                foreach (JsonProperty p in pts.EnumerateObject()) m.Points[p.Name] = m.ParseSum(p.Value.GetString(), "point " + p.Name);
            if (root.TryGetProperty("angles_between", out JsonElement ab))
                foreach (JsonProperty p in ab.EnumerateObject())
                {
                    string[] two = p.Value.EnumerateArray().Select(x => x.GetString()).ToArray();
                    if (two.Length != 2 || !m.ByName.ContainsKey(two[0]) || !m.ByName.ContainsKey(two[1]))
                        throw new FormatException("angles_between." + p.Name + " needs two vector names");
                    m.AnglesBetween[p.Name] = (two[0], two[1]);
                }
            if (!root.TryGetProperty("input", out JsonElement inp) || !inp.TryGetProperty("var", out JsonElement iv))
                throw new FormatException("'input.var' is required");
            m.Input = iv.GetString();
            if (!m.AngleVars.Contains(m.Input) && !m.LengthVars.Contains(m.Input))
                throw new FormatException("input variable " + m.Input + " does not appear in any vector");
            if (root.TryGetProperty("masses", out JsonElement ms))
                foreach (JsonElement e in ms.EnumerateArray())
                {
                    MassDef d = new MassDef
                    {
                        Name = e.TryGetProperty("name", out JsonElement n) ? n.GetString() : "",
                        Point = e.TryGetProperty("point", out JsonElement pp) ? pp.GetString() : null,
                        Angle = e.TryGetProperty("angle", out JsonElement aa) ? aa.GetString() : null,
                        Mass = e.TryGetProperty("mass", out JsonElement mm) ? mm.GetDouble() : 0,
                        Inertia = e.TryGetProperty("inertia", out JsonElement ii) ? ii.GetDouble() : 0,
                    };
                    if (d.Mass != 0 && (d.Point == null || !m.Points.ContainsKey(d.Point))) throw new FormatException("mass " + d.Name + ": 'point' must name a point");
                    if (d.Inertia != 0 && (d.Angle == null || !m.AngleVars.Contains(d.Angle) && d.Angle != "const")) throw new FormatException("mass " + d.Name + ": 'angle' must name an angle variable");
                    m.Masses.Add(d);
                }
            if (root.TryGetProperty("gravity", out JsonElement g)) m.Gravity = g.GetDouble();
            if (root.TryGetProperty("loads", out JsonElement ls))
                foreach (JsonElement e in ls.EnumerateArray())
                {
                    LoadDef d = new LoadDef { Text = e.ToString() };
                    if (e.TryGetProperty("force", out JsonElement f))
                    {
                        double[] xy = f.EnumerateArray().Select(x => x.GetDouble()).ToArray();
                        d.Kind = "force"; d.Fx = xy[0]; d.Fy = xy[1];
                        d.Point = e.GetProperty("at").GetString();
                        if (!m.Points.ContainsKey(d.Point)) throw new FormatException("load force: unknown point " + d.Point);
                    }
                    else if (e.TryGetProperty("torque", out JsonElement tq))
                    {
                        d.Kind = "torque"; d.Value = tq.GetDouble(); d.Var = e.GetProperty("on").GetString();
                        if (!m.AngleVars.Contains(d.Var)) throw new FormatException("load torque: unknown angle variable " + d.Var);
                    }
                    else if (e.TryGetProperty("axial_force", out JsonElement af))
                    {
                        d.Kind = "axial"; d.Value = af.GetDouble(); d.Var = e.GetProperty("on").GetString();
                        if (!m.LengthVars.Contains(d.Var)) throw new FormatException("load axial_force: unknown length variable " + d.Var);
                    }
                    else throw new FormatException("a load needs 'force' + 'at', 'torque' + 'on', or 'axial_force' + 'on'");
                    if (e.TryGetProperty("when", out JsonElement wh))
                    {
                        d.WhenVar = wh.GetProperty("var").GetString(); d.WhenOp = wh.GetProperty("rate").GetString().Replace(" ", "");
                        if (!m.AngleVars.Contains(d.WhenVar) && !m.LengthVars.Contains(d.WhenVar)) throw new FormatException("load when: unknown variable " + d.WhenVar);
                        if (d.WhenOp is not ("<=0" or "<0" or ">=0" or ">0")) throw new FormatException("load when.rate must be <=0, <0, >=0 or >0");
                    }
                    m.Loads.Add(d);
                }
            m.Unknowns = m.AngleVars.Concat(m.LengthVars).Where(v => v != m.Input).OrderBy(v => v, StringComparer.Ordinal).ToList();
            int equations = 2 * m.Loops.Count + m.Relations.Count;
            if (equations != m.Unknowns.Count)
                throw new FormatException("the model has " + equations + " equations (2 per loop + relations) but " + m.Unknowns.Count + " unknowns (" + string.Join(", ", m.Unknowns) + ")");
            return m;
        }

        List<Term> ParseSum(string text, string what)
        {
            List<Term> list = new List<Term>();
            string s = text.Replace(" ", "");
            if (s.EndsWith("=0")) s = s.Substring(0, s.Length - 2);
            int i = 0;
            while (i < s.Length)
            {
                int sign = 1;
                if (s[i] == '+') i++;
                else if (s[i] == '-') { sign = -1; i++; }
                int j = i;
                while (j < s.Length && s[j] != '+' && s[j] != '-') j++;
                string name = s.Substring(i, j - i);
                if (!ByName.ContainsKey(name)) throw new FormatException(what + ": unknown vector '" + name + "' in '" + text + "'");
                list.Add(new Term { Vector = name, Sign = sign });
                i = j;
            }
            if (list.Count == 0) throw new FormatException(what + " is empty");
            return list;
        }

        Relation ParseRelation(JsonElement e)
        {
            Relation r = new Relation { Text = e.ToString() };
            string type = e.TryGetProperty("type", out JsonElement t) ? t.GetString() : "linear";
            if (type == "linear")
            {
                // {"terms": {"t2": 5, "t3": 3}, "rhs": 1.2}: angles in radians
                foreach (JsonProperty p in e.GetProperty("terms").EnumerateObject()) r.Coef[p.Name] = p.Value.GetDouble();
                r.Rhs = e.TryGetProperty("rhs", out JsonElement rhs) ? rhs.GetDouble() : 0;
            }
            else if (type == "rolling")
            {
                // ra·(a − a0) = sign·rb·(b − b0); a, b angle variables (deg in the file) or a length variable b with rb = 1 (rack)
                string a = e.GetProperty("a").GetString(), b = e.GetProperty("b").GetString();
                double ra = e.GetProperty("ra").GetDouble(), rb = e.TryGetProperty("rb", out JsonElement rbe) ? rbe.GetDouble() : 1;
                double sign = e.TryGetProperty("sign", out JsonElement se) ? se.GetDouble() : -1;
                double a0 = e.GetProperty("a0").GetDouble(), b0 = e.GetProperty("b0").GetDouble();
                double ka = AngleVars.Contains(a) ? Math.PI / 180 : 1, kb = AngleVars.Contains(b) ? Math.PI / 180 : 1;
                // ra·a − sign·rb·b = ra·a0 − sign·rb·b0  (a, b in rad / length)
                Add(r, a, ra); Add(r, b, -sign * rb);
                r.Rhs = ra * a0 * ka - sign * rb * b0 * kb;
            }
            else if (type == "angle_offset")
            {
                // b = a + offset (deg): a rigid angle between two vectors that are both variables
                string a = e.GetProperty("a").GetString(), b = e.GetProperty("b").GetString();
                Add(r, b, 1); Add(r, a, -1);
                r.Rhs = e.GetProperty("offset").GetDouble() * Math.PI / 180;
            }
            else throw new FormatException("relation type must be linear, rolling or angle_offset");
            foreach (string v in r.Coef.Keys)
                if (!AngleVars.Contains(v) && !LengthVars.Contains(v)) throw new FormatException("relation uses unknown variable " + v);
            return r;
        }

        static void Add(Relation r, string v, double c) { r.Coef[v] = (r.Coef.TryGetValue(v, out double o) ? o : 0) + c; }
    }
}

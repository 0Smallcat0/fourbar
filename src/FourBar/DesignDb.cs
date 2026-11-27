using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Microsoft.Data.Sqlite;

namespace FourBar
{
    /// <summary>
    /// The design library and the gate-challenge scores, stored in one SQLite file through ADO.NET (Microsoft.Data.Sqlite).
    /// The file lives in %APPDATA%\FourBar, so the program also works from a read-only folder. Every statement is
    /// parameterised and every connection is opened in a <c>using</c> block and closed right away (no connection pool, so
    /// the file is free again as soon as a method returns).
    /// </summary>
    public class DesignDb
    {
        public readonly string DbPath;

        public static string DefaultPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FourBar", "fourbar.db"); }
        }

        static DesignDb shared;
        static string redirected;

        /// <summary>Make <see cref="Default"/> use another file (null: the user's file again). The self test uses this.</summary>
        public static void Redirect(string path) { redirected = path; shared = null; }

        /// <summary>The database of this user, opened on first use. Throws SqliteException/IOException when it cannot be used.</summary>
        public static DesignDb Default
        {
            get { return shared ?? (shared = new DesignDb(redirected ?? DefaultPath)); }
        }

        /// <summary>The shared database, or null when it cannot be opened (the callers then work without it).</summary>
        public static DesignDb TryDefault()
        {
            try { return Default; }
            catch (Exception ex) when (ex is SqliteException || ex is IOException || ex is UnauthorizedAccessException) { return null; }
        }

        /// <summary>Open (or create) the database file; the example designs are put in on the very first run only.</summary>
        public DesignDb(string path)
        {
            DbPath = path;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            using (SqliteConnection c = Open())
            {
                Run(c, "CREATE TABLE IF NOT EXISTS designs (" +
                       "id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT NOT NULL UNIQUE COLLATE NOCASE, " +
                       "d REAL NOT NULL, r2 REAL NOT NULL, r3 REAL NOT NULL, r4 REAL NOT NULL, p REAL NOT NULL, delta REAL NOT NULL, " +
                       "branch INTEGER NOT NULL, ox REAL NOT NULL, oy REAL NOT NULL, phi REAL NOT NULL, saved TEXT NOT NULL)");
                Run(c, "CREATE TABLE IF NOT EXISTS challenge_scores (puzzle INTEGER PRIMARY KEY, best INTEGER NOT NULL, achieved TEXT NOT NULL)");
                Run(c, "CREATE TABLE IF NOT EXISTS meta (key TEXT PRIMARY KEY, value TEXT NOT NULL)");
                using (SqliteTransaction t = c.BeginTransaction())
                {
                    if (Scalar(c, t, "SELECT value FROM meta WHERE key = @k", "@k", "seeded") == null)
                    {
                        foreach (KeyValuePair<string, Linkage> e in DesignStore.Examples()) Upsert(c, t, e.Key, e.Value);
                        using (SqliteCommand cmd = c.CreateCommand())
                        {
                            cmd.Transaction = t;
                            cmd.CommandText = "INSERT INTO meta (key, value) VALUES ('seeded', @v)";
                            cmd.Parameters.AddWithValue("@v", DateTime.Now.ToString("s", CultureInfo.InvariantCulture));
                            cmd.ExecuteNonQuery();
                        }
                    }
                    t.Commit();
                }
            }
        }

        SqliteConnection Open()
        {
            SqliteConnectionStringBuilder b = new SqliteConnectionStringBuilder { DataSource = DbPath, Mode = SqliteOpenMode.ReadWriteCreate, Pooling = false };
            SqliteConnection c = new SqliteConnection(b.ToString());
            c.Open();
            return c;
        }

        static void Run(SqliteConnection c, string sql)
        {
            using (SqliteCommand cmd = c.CreateCommand()) { cmd.CommandText = sql; cmd.ExecuteNonQuery(); }
        }

        static object Scalar(SqliteConnection c, SqliteTransaction t, string sql, string name, object value)
        {
            using (SqliteCommand cmd = c.CreateCommand())
            {
                cmd.Transaction = t;
                cmd.CommandText = sql;
                cmd.Parameters.AddWithValue(name, value);
                return cmd.ExecuteScalar();
            }
        }

        // ------------------------------------------------------------------ designs
        /// <summary>Names of the stored designs, sorted.</summary>
        public List<string> Names()
        {
            List<string> names = new List<string>();
            using (SqliteConnection c = Open())
            using (SqliteCommand cmd = c.CreateCommand())
            {
                cmd.CommandText = "SELECT name FROM designs ORDER BY name COLLATE NOCASE";
                using (SqliteDataReader r = cmd.ExecuteReader())
                    while (r.Read()) names.Add(r.GetString(0));
            }
            return names;
        }

        public bool Exists(string name)
        {
            using (SqliteConnection c = Open()) return Scalar(c, null, "SELECT 1 FROM designs WHERE name = @n", "@n", name) != null;
        }

        /// <summary>The design with this name, or null. Throws FormatException if the stored numbers are not a valid design.</summary>
        public Linkage Get(string name)
        {
            using (SqliteConnection c = Open())
            using (SqliteCommand cmd = c.CreateCommand())
            {
                cmd.CommandText = "SELECT d, r2, r3, r4, p, delta, branch, ox, oy, phi FROM designs WHERE name = @n";
                cmd.Parameters.AddWithValue("@n", name);
                using (SqliteDataReader r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    Linkage m = new Linkage
                    {
                        D = r.GetDouble(0), R2 = r.GetDouble(1), R3 = r.GetDouble(2), R4 = r.GetDouble(3), P = r.GetDouble(4),
                        Delta = r.GetDouble(5), Branch = r.GetInt32(6) < 0 ? -1 : 1, Ox = r.GetDouble(7), Oy = r.GetDouble(8), Phi = r.GetDouble(9)
                    };
                    DesignStore.Validate(m);
                    return m;
                }
            }
        }

        /// <summary>Store a design under a name; a design that has this name already (any letter case) is replaced.</summary>
        public void Save(string name, Linkage m)
        {
            using (SqliteConnection c = Open()) Upsert(c, null, name, m);
        }

        static void Upsert(SqliteConnection c, SqliteTransaction t, string name, Linkage m)
        {
            using (SqliteCommand cmd = c.CreateCommand())
            {
                cmd.Transaction = t;
                cmd.CommandText = "INSERT INTO designs (name, d, r2, r3, r4, p, delta, branch, ox, oy, phi, saved) " +
                                  "VALUES (@n, @d, @r2, @r3, @r4, @p, @delta, @branch, @ox, @oy, @phi, @saved) " +
                                  "ON CONFLICT(name) DO UPDATE SET d = @d, r2 = @r2, r3 = @r3, r4 = @r4, p = @p, delta = @delta, " +
                                  "branch = @branch, ox = @ox, oy = @oy, phi = @phi, saved = @saved";
                cmd.Parameters.AddWithValue("@n", name);
                cmd.Parameters.AddWithValue("@d", m.D); cmd.Parameters.AddWithValue("@r2", m.R2);
                cmd.Parameters.AddWithValue("@r3", m.R3); cmd.Parameters.AddWithValue("@r4", m.R4);
                cmd.Parameters.AddWithValue("@p", m.P); cmd.Parameters.AddWithValue("@delta", m.Delta);
                cmd.Parameters.AddWithValue("@branch", m.Branch);
                cmd.Parameters.AddWithValue("@ox", m.Ox); cmd.Parameters.AddWithValue("@oy", m.Oy);
                cmd.Parameters.AddWithValue("@phi", m.Phi);
                cmd.Parameters.AddWithValue("@saved", DateTime.Now.ToString("s", CultureInfo.InvariantCulture));
                cmd.ExecuteNonQuery();
            }
        }

        /// <summary>Give a design a new name. False when another design already has that name (a change of letter case only is fine).</summary>
        public bool Rename(string oldName, string newName)
        {
            using (SqliteConnection c = Open())
            using (SqliteTransaction t = c.BeginTransaction())
            {
                object mine = Scalar(c, t, "SELECT id FROM designs WHERE name = @n", "@n", oldName);
                object other = Scalar(c, t, "SELECT id FROM designs WHERE name = @n", "@n", newName);
                if (mine == null || (other != null && !other.Equals(mine))) return false;
                using (SqliteCommand cmd = c.CreateCommand())
                {
                    cmd.Transaction = t;
                    cmd.CommandText = "UPDATE designs SET name = @new WHERE id = @id";
                    cmd.Parameters.AddWithValue("@new", newName);
                    cmd.Parameters.AddWithValue("@id", mine);
                    cmd.ExecuteNonQuery();
                }
                t.Commit();
                return true;
            }
        }

        public bool Delete(string name)
        {
            using (SqliteConnection c = Open())
            using (SqliteCommand cmd = c.CreateCommand())
            {
                cmd.CommandText = "DELETE FROM designs WHERE name = @n";
                cmd.Parameters.AddWithValue("@n", name);
                return cmd.ExecuteNonQuery() > 0;
            }
        }

        /// <summary>The wanted name, or "name (2)", "name (3)" ... when it is taken.</summary>
        public string UniqueName(string wanted)
        {
            string name = wanted;
            for (int i = 2; Exists(name); i++) name = wanted + " (" + i + ")";
            return name;
        }

        // ------------------------------------------------------------------ gate challenge scores
        /// <summary>The best score ever reached on a puzzle, or null when it was never played.</summary>
        public int? BestScore(int puzzle)
        {
            using (SqliteConnection c = Open())
            {
                object v = Scalar(c, null, "SELECT best FROM challenge_scores WHERE puzzle = @p", "@p", puzzle);
                return v == null ? (int?)null : Convert.ToInt32(v);
            }
        }

        /// <summary>Remember a score if it beats the stored one. Returns true when it is a new best.</summary>
        public bool RecordScore(int puzzle, int points)
        {
            using (SqliteConnection c = Open())
            using (SqliteCommand cmd = c.CreateCommand())
            {
                cmd.CommandText = "INSERT INTO challenge_scores (puzzle, best, achieved) VALUES (@p, @b, @a) " +
                                  "ON CONFLICT(puzzle) DO UPDATE SET best = @b, achieved = @a WHERE best < @b";
                cmd.Parameters.AddWithValue("@p", puzzle);
                cmd.Parameters.AddWithValue("@b", points);
                cmd.Parameters.AddWithValue("@a", DateTime.Now.ToString("s", CultureInfo.InvariantCulture));
                return cmd.ExecuteNonQuery() > 0;
            }
        }

        /// <summary>Every puzzle that was played with its best score, by puzzle number.</summary>
        public SortedDictionary<int, int> AllScores()
        {
            SortedDictionary<int, int> all = new SortedDictionary<int, int>();
            using (SqliteConnection c = Open())
            using (SqliteCommand cmd = c.CreateCommand())
            {
                cmd.CommandText = "SELECT puzzle, best FROM challenge_scores ORDER BY puzzle";
                using (SqliteDataReader r = cmd.ExecuteReader())
                    while (r.Read()) all[r.GetInt32(0)] = r.GetInt32(1);
            }
            return all;
        }
    }
}

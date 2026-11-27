using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Data.Sqlite;

namespace FourBar
{
    /// <summary>Self-test of the data layer (<see cref="DesignDb"/>) on a temporary database file.</summary>
    static class DbTest
    {
        public static void Run(StringBuilder log, Action<string, bool> check)
        {
            string folder = Path.Combine(Path.GetTempPath(), "fourbar-dbtest-" + Guid.NewGuid().ToString("N"));
            string file = Path.Combine(folder, "nested", "test.db");          // the folder does not exist yet
            try
            {
                DesignDb db = new DesignDb(file);
                check("the database file is created together with its folder", File.Exists(file));
                int examples = DesignStore.Examples().Count;
                List<string> names = db.Names();
                check("a new database holds the shipped example designs (" + examples + ")", names.Count == examples && names.Contains(Loc.T("Hoeken straight line")));
                check("the names come back sorted", names.SequenceEqual(names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase)));

                Linkage m = new Linkage { D = 101.25, R2 = 39.5, R3 = 90.125, R4 = 70, P = 55.5, Delta = -0.7, Branch = -1, Ox = 3, Oy = -4, Phi = 1.25 };
                db.Save("my design", m);
                check("a saved design comes back with every value", DesignStore.Serialize(db.Get("my design")) == DesignStore.Serialize(m));
                check("a name that does not exist gives null", db.Get("no such design") == null && !db.Exists("no such design"));

                m.R2 = 41;
                db.Save("MY DESIGN", m);
                check("saving under an existing name (any letter case) replaces the design", db.Names().Count == examples + 1 && db.Get("my design").R2 == 41);

                check("rename works", db.Rename("my design", "renamed") && db.Get("renamed") != null && db.Get("my design") == null);
                check("a rename onto another name is refused and nothing changes",
                    !db.Rename("renamed", Loc.T("Hoeken straight line")) && db.Exists("renamed") && db.Exists(Loc.T("Hoeken straight line")));
                check("a change of letter case only is allowed", db.Rename("renamed", "Renamed") && db.Names().Contains("Renamed"));
                check("renaming a design that is not there fails", !db.Rename("ghost", "other"));
                check("an unused name is kept, a used one gets a number", db.UniqueName("fresh") == "fresh" && db.UniqueName("Renamed") == "Renamed (2)");

                check("delete removes the design once", db.Delete("Renamed") && !db.Delete("Renamed") && db.Get("Renamed") == null);

                string nasty = "x'); DROP TABLE designs;--";
                db.Save(nasty, m);
                check("parameterised statements: a name full of SQL is only a name", db.Exists(nasty) && db.Names().Count == examples + 1);
                db.Delete(nasty);

                // a design that was damaged inside the database file is refused when it is read
                using (SqliteConnection c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString()))
                {
                    c.Open();
                    using (SqliteCommand cmd = c.CreateCommand())
                    {
                        cmd.CommandText = "UPDATE designs SET r2 = -5 WHERE name = @n";
                        cmd.Parameters.AddWithValue("@n", Loc.T("Hoeken straight line"));
                        cmd.ExecuteNonQuery();
                    }
                }
                bool refused = false;
                try { db.Get(Loc.T("Hoeken straight line")); } catch (FormatException) { refused = true; }
                check("a damaged row is refused when read", refused);

                // the examples are seeded once: deleting one and opening the file again must not bring it back
                db.Delete(Loc.T("Chebyshev straight line"));
                DesignDb again = new DesignDb(file);
                check("opening the file again does not seed the examples again", again.Names().Count == examples - 1 && !again.Exists(Loc.T("Chebyshev straight line")));

                // gate challenge scores
                check("a puzzle that was never played has no score", db.BestScore(7) == null);
                check("the first score is a new best", db.RecordScore(7, 40) && db.BestScore(7) == 40);
                check("a lower score does not replace the best", !db.RecordScore(7, 30) && db.BestScore(7) == 40);
                check("an equal score is not a new best", !db.RecordScore(7, 40));
                check("a higher score replaces the best", db.RecordScore(7, 100) && db.BestScore(7) == 100);
                db.RecordScore(2, 55);
                SortedDictionary<int, int> all = again.AllScores();       // read through the second object: the data is in the file
                check("every puzzle keeps its own best score, also seen after reopening", all.Count == 2 && all[2] == 55 && all[7] == 100);

                check("the program's own database lies in %APPDATA%, not in the program folder (works when that is read-only)",
                    DesignDb.DefaultPath.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), StringComparison.OrdinalIgnoreCase)
                    && !DesignDb.DefaultPath.StartsWith(AppContext.BaseDirectory, StringComparison.OrdinalIgnoreCase));
            }
            finally
            {
                // no connection stays open (using blocks, no pool): the file can be deleted at once
                bool freed = true;
                try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
                catch (IOException) { freed = false; }
                catch (UnauthorizedAccessException) { freed = false; }
                check("every connection was closed: the database file could be deleted", freed);
            }
        }
    }
}

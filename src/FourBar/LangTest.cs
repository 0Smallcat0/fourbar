using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>
    /// Part of the self test, run once in English and once in Chinese: opens every window, then checks that no text was
    /// left untranslated, that no label, button or column header is too small for its text and that no two controls
    /// overlap or stick out of their window. The widths carry a 6 % reserve because the program runs at 125 % scaling.
    /// </summary>
    static class LangTest
    {
        public static void Run(StringBuilder log, Action<string, bool> check)
        {
            bool saved = Loc.Chinese;
            try
            {
                foreach (bool chinese in new[] { false, true })
                {
                    Loc.Chinese = chinese;
                    Loc.Missing.Clear();
                    string name = chinese ? "Chinese" : "English";
                    List<string> problems = new List<string>();
                    Exercise(problems);
                    foreach (string p in problems) log.AppendLine("  " + name + ": " + p);
                    string[] missing;
                    lock (Loc.Missing) missing = Loc.Missing.ToArray();
                    foreach (string m in missing) log.AppendLine("  untranslated: " + m.Replace("\r\n", "\\n"));
                    if (chinese) check("every text of every window has a Chinese translation", missing.Length == 0);
                    check(name + " layout: no clipped text, no overlapping controls (" + FormsChecked + " windows, " + ControlsChecked + " controls)", problems.Count == 0);
                }

                // the same text in both languages must have the same number of {n} placeholders
                bool placeholders = true;
                foreach (KeyValuePair<string, string> pair in Zh.Table)
                {
                    if (Placeholders(pair.Key) != Placeholders(pair.Value)) { placeholders = false; log.AppendLine("  placeholders differ: " + pair.Key); }
                }
                check("each translation keeps the placeholders of its English text", placeholders);

                KnownAnswers(check);
                SwitchLanguage(log, check);
            }
            finally { Loc.Chinese = saved; Samples.RemoveTemp(); }
        }

        static int FormsChecked, ControlsChecked;

        static string Placeholders(string text)
        {
            System.Text.RegularExpressions.MatchCollection ms = System.Text.RegularExpressions.Regex.Matches(text, @"\{(\d+)[^}]*\}");
            return string.Join(",", ms.Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value).OrderBy(s => s));
        }

        /// <summary>Open every window with typical content in the current language and inspect it.</summary>
        static void Exercise(List<string> problems)
        {
            FormsChecked = ControlsChecked = 0;
            Linkage sample = new Linkage();
            using (DynamicsForm f = new DynamicsForm(sample, null)) Inspect(f, "inverse dynamics", problems);
            using (MotorForm f = new MotorForm(sample, null)) Inspect(f, "motor simulation", problems);
            Linkage checkSample = sample.Clone(); checkSample.Requirements.Stroke = false;
            using (RequirementsForm f = new RequirementsForm(checkSample, null))
            {
                Inspect(f, "requirement check", problems);
                f.Show(); Application.DoEvents();
                System.Threading.Tasks.Task job = f.RunAsync(); DateTime until = DateTime.UtcNow.AddSeconds(15);
                while (!job.IsCompleted && DateTime.UtcNow < until) { Application.DoEvents(); System.Threading.Thread.Sleep(5); }
                if (!job.IsCompleted || job.IsFaulted) problems.Add("requirement check did not finish");
                else Inspect(f, "requirement check (results)", problems);
            }
            Linkage verifySample = sample.Clone(); verifySample.Motor.Duration = 0.3;
            foreach (Linkage design in new[] { verifySample, new Linkage { D = 100, R2 = 10, R3 = 20, R4 = 20 } })
                using (VerificationForm f = new VerificationForm(design))
                {
                    string label = design == verifySample ? "verification" : "verification (cannot assemble)";
                    Inspect(f, label + " (empty)", problems);
                    f.Show(); Application.DoEvents();
                    System.Threading.Tasks.Task job = f.RunAsync(); DateTime until = DateTime.UtcNow.AddSeconds(60);
                    while (!job.IsCompleted && DateTime.UtcNow < until) { Application.DoEvents(); System.Threading.Thread.Sleep(5); }
                    if (!job.IsCompleted || job.IsFaulted) problems.Add(label + " did not finish");
                    else Inspect(f, label + " (results)", problems);
                }
            using (MainForm f = new MainForm()) Inspect(f, "main window", problems);
            using (MainForm f = new MainForm()) { f.LoadModel(new Linkage { D = 100, R2 = 10, R3 = 20, R4 = 20 }, "x"); Inspect(f, "main window (cannot assemble)", problems); }
            using (LibraryForm f = Samples.Library(sample)) Inspect(f, "design library", problems);
            using (PathForm f = new PathForm(sample))
            {
                Inspect(f, "path synthesis (empty)", problems);
                PointF[] target = PathSynthesis.Prepare(PathSynthesis.Shape(PathSynthesis.ShapeNames[3]));
                PathResult r = PathSynthesis.Run(target, new PathOptions { Runs = 1, Generations = 60, Seed = 1 }, null, System.Threading.CancellationToken.None);
                f.SelectShape(PathSynthesis.ShapeNames[3]);
                f.ShowResult(r, true);
                Inspect(f, "path synthesis (result)", problems);
                f.ShowResult(r, false);
                Inspect(f, "path synthesis (searching)", problems);
                f.ShowResult(new PathResult { Model = sample, RmsError = 12, MaxError = 25, MinTransDeg = 3, Violations = "Minimum transmission angle, Link length ratio, Maximum link length" }, true);
                Inspect(f, "path synthesis (no feasible design)", problems);
            }
            using (SynthesisForm f = new SynthesisForm(sample.D))
            {
                Inspect(f, "function synthesis (empty)", problems);
                f.Synthesize();
                Inspect(f, "function synthesis (solved)", problems);
            }
            using (SynthesisForm f = new SynthesisForm(sample.D))
            {
                f.SetPairs(new double[] { 30, 70, 110 }, new double[] { 10, 80, 20 });
                f.Synthesize();
                Inspect(f, "function synthesis (branch defect)", problems);
            }
            using (CompareForm f = new CompareForm(sample, Loc.T("Crank-rocker (default)"), DesignStore.Examples().Values.ElementAt(1), "x"))
            {
                Inspect(f, "comparison (computing)", problems);
                f.Show(); Application.DoEvents();
                if (!Finish(f.Ready, 60)) problems.Add("comparison did not finish");
                else Inspect(f, "comparison (results)", problems);
            }
            Linkage reportSample = sample.Clone(); reportSample.Motor.Duration = 0.3;
            using (ReportPreviewForm f = new ReportPreviewForm(reportSample, Loc.T("Crank-rocker (default)"), 0.6, null, null))
            {
                Inspect(f, "report preview (computing)", problems);
                f.Show(); Application.DoEvents();
                if (!Finish(f.Ready, 120)) problems.Add("report preview did not finish");
                else
                    for (int p = 0; p < ReportPrinter.PageCount; p++)
                    {
                        Inspect(f, "report preview, page " + (p + 1), problems);
                        using (Bitmap page = f.PageImage(p, 0.5f)) { }
                        f.Go(1);
                    }
            }
            using (NameDialog f = NameDialog.Create(Loc.T("Rename design"), Loc.T("My design"))) Inspect(f, "name prompt", problems);

            // texts that are produced by the analysis and the report
            foreach (Linkage m in new[] { sample, new Linkage { D = 100, R2 = 75, R3 = 90, R4 = 70 }, new Linkage { D = 100, R2 = 10, R3 = 20, R4 = 20 } })
            {
                Analysis.Describe(Analysis.Analyze(m, 90));
                Analysis.TypeText(Analysis.Analyze(m, 90));
            }
            foreach (LinkageKind k in Enum.GetValues(typeof(LinkageKind))) Analysis.KindName(k);
            string err;
            Synthesis.Freudenstein(new double[] { 0, 0, 0 }, new double[] { 0, 0, 0 }, 100, out err);
            foreach (string bad in new[] { "d=100\nr2=forty\n", "d=100\nr2=40\nr3=90\n", "d=100\nr2=-40\nr3=90\nr4=70\n", "d=100\nr2=40\nr3=90\nr4=70\np=-5\n" })
                try { DesignStore.Parse(bad); } catch (FormatException) { }
            DesignStore.CheckName(""); DesignStore.CheckName("a/b"); DesignStore.CheckName(new string('x', 90));
            using (Bitmap page = new Bitmap(850, 1100))
            using (Graphics g = Graphics.FromImage(page))
                for (int p = 0; p < ReportPrinter.PageCount; p++) ReportPrinter.DrawPage(g, new RectangleF(60, 60, 730, 980), new ReportData { Model = sample, Theta2 = 0.6 }, p);
            ReportTitles(problems);
        }

        /// <summary>Lets the window finish its background work (the continuation runs on this thread through the message loop).</summary>
        static bool Finish(System.Threading.Tasks.Task job, int seconds)
        {
            DateTime until = DateTime.UtcNow.AddSeconds(seconds);
            while (!job.IsCompleted && DateTime.UtcNow < until) { Application.DoEvents(); System.Threading.Thread.Sleep(5); }
            return job.IsCompleted && !job.IsFaulted;
        }

        /// <summary>A chart title of the printed report must fit above its chart (half the page width minus the margins).</summary>
        static void ReportTitles(List<string> problems)
        {
            using (Font small = Loc.Ui(7.5f))
            using (Bitmap bmp = new Bitmap(10, 10))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.PageUnit = GraphicsUnit.Pixel;
                foreach (ChartSpec s in new[] { ChartSpec.OutputAngle, ChartSpec.Transmission, ChartSpec.VelocityRatio, ChartSpec.AccelerationRatio })
                {
                    // the report page is 8.27 in wide with 0.6 in margins; a chart is (7.07 in / 2 - 0.48 in) wide
                    float available = (7.07f / 2 - 0.48f) * 96;
                    float need = TextRenderer.MeasureText(s.Title, small).Width * 1.06f;
                    if (need > available) problems.Add("report: the title \"" + s.Title + "\" is wider (" + (int)need + " px) than its chart (" + (int)available + " px)");
                }
            }
        }

        /// <summary>The detectors must find what they are meant to find: a text without translation, a button too small for its text, two overlapping controls.</summary>
        static void KnownAnswers(Action<string, bool> check)
        {
            Loc.Chinese = true; Loc.Missing.Clear();
            Loc.T("This text has no translation");
            bool seen = Loc.Missing.Contains("This text has no translation");
            Loc.Missing.Clear();
            using (Form f = new AppForm { ClientSize = new Size(300, 200) })
            {
                f.Controls.Add(new Button { Text = "A rather long caption that cannot fit", Left = 10, Top = 10, Width = 60, Height = 24 });
                f.Controls.Add(new Label { Text = "Second", Left = 10, Top = 20, Width = 80, Height = 20 });
                List<string> problems = new List<string>();
                Inspect(f, "known answer", problems);
                check("the layout test finds a button that is too small and two overlapping controls", seen && problems.Count == 2);
            }
        }

        static void SwitchLanguage(StringBuilder log, Action<string, bool> check)
        {
            Loc.Chinese = true;
            using (MainForm f = new MainForm())
            {
                f.LoadModel(new Linkage { D = 111, R2 = 33, R3 = 99, R4 = 77, P = 55 }, "My own name");
                f.Show(); Application.DoEvents();
                string zhTitle = f.Text, zhMenu = f.MainMenuStrip.Items[0].Text;
                f.SetLanguage(false);
                Application.DoEvents();
                string enTitle = f.Text, enMenu = f.MainMenuStrip.Items[0].Text;
                Linkage kept = f.Design;
                bool kept1 = kept.D == 111 && kept.R2 == 33 && kept.R3 == 99 && kept.R4 == 77 && kept.P == 55;
                bool nameKept = f.DesignName == "My own name";
                f.SetLanguage(true);
                Application.DoEvents();
                check("the language switch rebuilds the main window in the other language and keeps the design",
                      zhTitle != enTitle && enTitle.StartsWith("FourBar - four-bar") && enMenu == "&File" && zhMenu == "檔案(&F)" && f.Text == zhTitle && kept1 && nameKept);
                f.Close();
            }
        }

        // ------------------------------------------------------------------ inspection of one window
        internal static void Inspect(Form f, string name, List<string> problems)
        {
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(-30000, -30000);
            f.ShowInTaskbar = false;
            f.Show();
            for (int i = 0; i < 5; i++) Application.DoEvents();
            f.PerformLayout();
            FormsChecked++;
            foreach (Control c in Descendants(f))
            {
                ControlsChecked++;
                string where = name + " / " + c.GetType().Name + " \"" + Short(c.Text) + "\"";
                Label label = c as Label;
                if (c is ButtonBase || c is GroupBox)
                {
                    if (c.Text.Length == 0) continue;
                    string text = c.Text.Replace("&", "");
                    Size size = TextRenderer.MeasureText(text, c.Font, new Size(int.MaxValue / 2, int.MaxValue / 2), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                    int extra = c is Button ? 14 : (c is GroupBox ? 14 : 22);
                    if (size.Width * 1.06 + extra > c.Width) problems.Add(where + " needs " + (int)(size.Width * 1.06 + extra) + " px, has " + c.Width);
                    if (!(c is GroupBox) && size.Height > c.Height) problems.Add(where + " needs height " + size.Height + ", has " + c.Height);
                }
                else if (label != null && !label.AutoSize && label.Text.Length > 0)
                {
                    int width = (int)((c.Width - c.Padding.Horizontal) / 1.06);
                    Size size = TextRenderer.MeasureText(label.Text.Replace("&", ""), c.Font, new Size(Math.Max(10, width), int.MaxValue / 2), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                    if (size.Height + c.Padding.Vertical > c.Height) problems.Add(where + " needs height " + (size.Height + c.Padding.Vertical) + ", has " + c.Height);
                }
                else if (c is ListView)
                {
                    foreach (ColumnHeader h in ((ListView)c).Columns)
                    {
                        int need = (int)(TextRenderer.MeasureText(h.Text, c.Font).Width * 1.06) + 14;
                        if (need > h.Width) problems.Add(where + " column \"" + h.Text + "\" needs " + need + " px, has " + h.Width);
                    }
                    foreach (ListViewItem item in ((ListView)c).Items)
                        for (int k = 0; k < item.SubItems.Count && k < ((ListView)c).Columns.Count; k++)
                        {
                            int need = (int)(TextRenderer.MeasureText(item.SubItems[k].Text, c.Font).Width * 1.06) + 14;
                            if (need > ((ListView)c).Columns[k].Width) problems.Add(where + " cell \"" + Short(item.SubItems[k].Text) + "\" needs " + need + " px, column has " + ((ListView)c).Columns[k].Width);
                        }
                }
                if (c is Label && !((Label)c).AutoSize && c.Dock == DockStyle.None) { }
                if (c.Parent != null && c.Dock == DockStyle.None && !(c is TabPage) && !IsScrolling(c.Parent))
                {
                    Size inside = c.Parent.ClientSize;
                    if (c.Right > inside.Width + 1 || c.Bottom > inside.Height + 1 || c.Left < -1 || c.Top < -1)
                        problems.Add(where + " sticks out of its parent (" + c.Bounds + " in " + inside + ")");
                }
            }
            foreach (Control parent in Descendants(f).Concat(new[] { (Control)f }))
            {
                List<Control> kids = parent.Controls.Cast<Control>().Where(k => k.Visible && k.Dock == DockStyle.None && !(k is TabPage)).ToList();
                if (parent is FlowLayoutPanel || parent is TableLayoutPanel) continue;
                for (int i = 0; i < kids.Count; i++)
                    for (int j = i + 1; j < kids.Count; j++)
                    {
                        Rectangle r = Rectangle.Intersect(kids[i].Bounds, kids[j].Bounds);
                        if (r.Width > 2 && r.Height > 2)
                            problems.Add(name + " / " + parent.GetType().Name + ": \"" + Short(kids[i].Text) + "\" (" + kids[i].GetType().Name + ") overlaps \"" + Short(kids[j].Text) + "\" (" + kids[j].GetType().Name + ") by " + r.Width + "x" + r.Height);
                    }
            }
            f.Hide();
        }

        static bool IsScrolling(Control c) { ScrollableControl s = c as ScrollableControl; return s != null && s.AutoScroll; }

        static string Short(string s) { s = (s ?? "").Replace("\r\n", " ").Replace("\n", " "); return s.Length > 30 ? s.Substring(0, 30) + "..." : s; }

        static IEnumerable<Control> Descendants(Control root)
        {
            foreach (Control c in root.Controls)
            {
                yield return c;
                foreach (Control d in Descendants(c)) yield return d;
            }
        }
    }

    /// <summary>Windows filled with typical content, shared by the language test and the screenshot mode.</summary>
    static class Samples
    {
        public static readonly List<string> Cleanup = new List<string>();

        public static void RemoveTemp()
        {
            foreach (string f in Cleanup) { try { if (Directory.Exists(f)) Directory.Delete(f, true); } catch (IOException) { } }
            Cleanup.Clear();
        }

        public static LibraryForm Library(Linkage current)
        {
            string folder = Path.Combine(Path.GetTempPath(), "fourbar_lang_library_" + Guid.NewGuid().ToString("N"));
            LibraryForm f = new LibraryForm(new DesignDb(Path.Combine(folder, "library.db")), current);
            Cleanup.Add(folder);                       // a window that is only laid out is disposed without ever closing
            f.FormClosed += (s, e) => { try { if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch (IOException) { } };
            return f;
        }
    }
}

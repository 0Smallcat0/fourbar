using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace FourBar
{
    // Captures the real main window, off screen, at a sweep of crank angles (one picture per angle).
    static class FrameCap
    {
        [STAThread]
        static int Main(string[] args)
        {
            Headless.Enabled = true;
            Loc.Chinese = args.Length > 3 && args[3] == "zh";
            Application.SetHighDpiMode(HighDpiMode.DpiUnawareGdiScaled);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string folder = args[0]; string which = args[1]; int tab = int.Parse(args[2]);
            Directory.CreateDirectory(folder);
            if (which == "path" || which == "verify" || which == "motor") return Run(folder, which);
            Linkage m = which == "A" ? CaseStudy.DesignA() : which == "B" ? CaseStudy.DesignB() : CaseStudy.DesignC();
            string key = which == "A" ? "Feeder A: Hoeken scaled to the stroke" : which == "B" ? "Feeder B: path synthesis, assembly only" : "Feeder C: constrained path synthesis";
            using (MainForm f = new MainForm())
            {
                Headless.Prepare(f); f.Show(); Application.DoEvents();
                int n = 0;
                for (int deg = 0; deg < 360; deg += 2)
                {
                    f.ShowDesign(m.Clone(), key, key, deg, m.TargetPath);
                    if (deg == 0) f.ChartTabs.SelectedIndex = tab;
                    for (int i = 0; i < (deg == 0 ? 40 : 3); i++) { Application.DoEvents(); Thread.Sleep(5); }
                    using (Bitmap bmp = new Bitmap(f.Width, f.Height))
                    {
                        f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                        bmp.Save(Path.Combine(folder, string.Format("f{0:000}.png", n++)), ImageFormat.Png);
                    }
                }
            }
            return 0;
        }

        // Record a window while its background work runs: one picture about every 40 ms, with the elapsed time in the file name.
        static int Run(string folder, string which)
        {
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());   // progress reports must come back to this thread
            Linkage c = CaseStudy.DesignC();
            Form f; Func<System.Threading.Tasks.Task> start;
            if (which == "path")
            {
                PathForm p = new PathForm(c.Clone()); f = p; p.Height = 1069;
                start = () => { p.Preset(CaseStudy.Target(), CaseStudy.OptionsC(CaseStudy.Seed)); SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext()); return p.SearchAsync(); };
            }
            else if (which == "verify") { VerificationForm v = new VerificationForm(c.Clone()); f = v; start = () => { v.Height += 130; return v.RunAsync(); }; }
            else { MotorForm mo = new MotorForm(c.Clone(), null); f = mo; start = () => mo.StartForTest(); }
            using (f)
            {
                Headless.Prepare(f); f.Show();
                for (int i = 0; i < 30; i++) { Application.DoEvents(); Thread.Sleep(10); }
                var sw = System.Diagnostics.Stopwatch.StartNew();
                Grab(f, folder, 0);
                System.Threading.Tasks.Task t = start();
                long next = 40; long doneAt = -1;
                while (true)
                {
                    Application.DoEvents(); Thread.Sleep(2);
                    long ms = sw.ElapsedMilliseconds;
                    if (t.IsCompleted && doneAt < 0) doneAt = ms;
                    if (ms >= next) { Grab(f, folder, ms); next = ms + 40; }
                    if (doneAt >= 0 && ms > doneAt + 1500) break;
                    if (ms > 240000) break;
                }
                Console.WriteLine("done at " + doneAt + " ms, faulted " + t.IsFaulted);
            }
            return 0;
        }

        static void Grab(Form f, string folder, long ms)
        {
            using (Bitmap bmp = new Bitmap(f.Width, f.Height))
            {
                f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                bmp.Save(Path.Combine(folder, string.Format("t{0:000000}.png", ms)), ImageFormat.Png);
            }
        }
    }
}

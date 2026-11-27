using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>
    /// "FourBar --shot folder" opens every window with real data and saves a picture of each one,
    /// so the pictures in the documentation can be remade after any change.
    /// </summary>
    static class ScreenShots
    {
        public static int Run(string folder)
        {
            Directory.CreateDirectory(folder);
            using (MainForm f = new MainForm()) Save(f, folder, "main.png");

            Linkage sample = new Linkage();
            string library = Path.Combine(Path.GetTempPath(), "fourbar_shot_library");
            if (Directory.Exists(library)) Directory.Delete(library, true);
            using (LibraryForm f = new LibraryForm(library, sample)) Save(f, folder, "library.png");

            PointF[] target = PathSynthesis.Prepare(PathSynthesis.Shape(PathSynthesis.ShapeNames[0]));
            PathResult best = PathSynthesis.Run(target, new PathOptions { Runs = 3, Generations = 400, Seed = 1 }, r => { }, CancellationToken.None);
            using (PathForm f = new PathForm(sample))
                Save(f, folder, "path-synthesis.png", () => { f.SelectShape(PathSynthesis.ShapeNames[0]); f.ShowResult(best, true); });

            using (SynthesisForm f = new SynthesisForm(sample.D))
                Save(f, folder, "function-synthesis.png", f.Synthesize);

            using (ChallengeForm f = new ChallengeForm(7)) Save(f, folder, "challenge.png");

            Dictionary<string, Linkage> examples = new Dictionary<string, Linkage>(DesignStore.Examples());
            List<string> names = new List<string>(examples.Keys);
            using (CompareForm f = new CompareForm(sample, Loc.T("Crank-rocker (default)"), examples[names[1]], names[1]))
                Save(f, folder, "compare.png");

            // A4 picture, 150 pixels per inch; the page is laid out in hundredths of an inch like on a printer
            using (Bitmap page = new Bitmap(1240, 1754))
            {
                page.SetResolution(100, 100);        // point sizes then match the printer units below
                using (Graphics g = Graphics.FromImage(page))
                {
                    g.Clear(Color.White);
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.PageUnit = GraphicsUnit.Display;
                    g.ScaleTransform(1.5f, 1.5f);
                    ReportPrinter.DrawPage(g, new RectangleF(60, 60, 707, 1049), new ReportData { Model = sample, Name = Loc.T("Crank-rocker (default)"), Theta2 = 0.9 });
                }
                page.Save(Path.Combine(folder, "report.png"), ImageFormat.Png);
            }
            if (Directory.Exists(library)) Directory.Delete(library, true);
            return 0;
        }

        static void Save(Form f, string folder, string name, Action prepare = null)
        {
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(0, 0);
            f.Show();
            Application.DoEvents();
            if (prepare != null) prepare();
            // let the window lay out, paint and run a few animation frames
            for (int i = 0; i < 40; i++) { Application.DoEvents(); Thread.Sleep(20); }
            using (Bitmap bmp = new Bitmap(f.Width, f.Height))
            {
                f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                bmp.Save(Path.Combine(folder, name), ImageFormat.Png);
            }
            f.Hide();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>
    /// "FourBar --shot folder [zh|en]" opens every window with the feeder case (design C of the Examples menu) loaded and saves a picture
    /// of each one, so the pictures in the documentation can be remade after any change.
    /// </summary>
    static class ScreenShots
    {
        const string KeyC = "Feeder C: constrained path synthesis";

        public static int Run(string folder)
        {
            Directory.CreateDirectory(folder);
            Linkage c = CaseStudy.DesignC();
            const double angle = 90;
            using (MainForm f = new MainForm())
            {
                string[] tabNames = { "main-angles.png", "main-velocity.png", "main-coupler-point.png" };
                for (int i = 0; i < tabNames.Length; i++)
                {
                    int tab = i;
                    Save(f, folder, tabNames[i], () => { f.ShowDesign(c.Clone(), KeyC, KeyC, angle, c.TargetPath); f.ChartTabs.SelectedIndex = tab; });
                }
            }

            using (DynamicsForm f = new DynamicsForm(c.Clone(), null)) Save(f, folder, "dynamics.png");
            MotorResult simulation = null;
            using (MotorForm f = new MotorForm(c.Clone(), null))
                Save(f, folder, "motor.png", () => { Wait(f.StartForTest()); simulation = f.ResultForTest; });
            using (RequirementsForm f = new RequirementsForm(c.Clone(), simulation)) Save(f, folder, "requirements.png", () => Wait(f.RunAsync()));
            using (VerificationForm f = new VerificationForm(c.Clone())) Save(f, folder, "verification.png", () => { f.Height += 130; Wait(f.RunAsync()); });     // tall enough for all 13 rows
            using (LibraryForm f = Samples.Library(c.Clone())) Save(f, folder, "library.png", () => f.SelectDesign(Loc.T(KeyC)));

            PathResult best = CaseStudy.Synthesize(CaseStudy.OptionsC(CaseStudy.Seed), CancellationToken.None);
            using (PathForm f = new PathForm(c.Clone()))
                Save(f, folder, "path-synthesis.png", () => { f.ClientSize = new Size(f.ClientSize.Width, 1030); f.Preset(CaseStudy.Target(), CaseStudy.OptionsC(CaseStudy.Seed)); if (best != null) f.ShowResult(best, true); });

            using (SynthesisForm f = new SynthesisForm(c.D))
                Save(f, folder, "function-synthesis.png", f.Synthesize);

            List<KeyValuePair<string, Linkage>> feeders = new List<KeyValuePair<string, Linkage>>
            {
                new KeyValuePair<string, Linkage>(Loc.T("Feeder A: Hoeken scaled to the stroke"), CaseStudy.DesignA()),
                new KeyValuePair<string, Linkage>(Loc.T("Feeder B: path synthesis, assembly only"), CaseStudy.DesignB()),
                new KeyValuePair<string, Linkage>(Loc.T(KeyC), c.Clone())
            };
            using (CompareForm f = new CompareForm(feeders)) Save(f, folder, "compare.png", () => Wait(f.Ready));

            using (ReportPreviewForm f = new ReportPreviewForm(c.Clone(), Loc.T(KeyC), angle * Math.PI / 180, c.TargetPath, simulation))
            {
                Save(f, folder, "report-preview.png", () => Wait(f.Ready));
                for (int p = 0; p < ReportPrinter.PageCount; p++)
                    using (Bitmap page = f.PageImage(p, 1.5f))
                        page.Save(Path.Combine(folder, "report-" + (p + 1) + ".png"), ImageFormat.Png);
            }
            Samples.RemoveTemp();
            return 0;
        }

        /// <summary>Pump the message loop until a window's background work has finished (the work reports back on this thread).</summary>
        static void Wait(Task task)
        {
            while (!task.IsCompleted) { Application.DoEvents(); Thread.Sleep(10); }
            task.GetAwaiter().GetResult();
        }

        static void Save(Form f, string folder, string name, Action prepare = null)
        {
            Headless.Prepare(f);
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

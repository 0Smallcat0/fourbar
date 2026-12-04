using System;
using System.Windows.Forms;

namespace FourBar
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Headless.Enabled = args.Length > 0 && (args[0] == "--selftest" || args[0] == "--shot" || args[0] == "--export" || args[0] == "--bench" || args[0] == "--solve");
            if (Headless.Enabled)
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) => { Console.Error.WriteLine(e.Exception); Environment.Exit(1); };
            }
            // A hung automation run must terminate even if the UI thread is blocked.
            using System.Threading.Timer watchdog = Headless.Enabled
                ? new System.Threading.Timer(_ => { Console.Error.WriteLine("Headless run exceeded its 10 minute timeout."); Environment.Exit(124); }, null, TimeSpan.FromMinutes(10), System.Threading.Timeout.InfiniteTimeSpan)
                : null;
            if (args.Length >= 2 && args[0] == "--selftest")
            {
                return SelfTest.Run(args[1]);
            }
            if (args.Length >= 3 && args[0] == "--export") return Export.Run(args[1], args[2]);
            if (args.Length >= 2 && args[0] == "--bench") return Benchmarks.Run(args[1]);
            if (args.Length >= 3 && args[0] == "--solve") return Mech.LoopRun.Run(args[1], args[2]);
            Loc.Load();
            // fixed pixel layout: Windows scales the window, text stays sharp on high-DPI screens
            Application.SetHighDpiMode(HighDpiMode.DpiUnawareGdiScaled);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length >= 2 && args[0] == "--shot")
            {
                Loc.Chinese = !(args.Length >= 3 && args[2] == "en");      // the pictures do not depend on the stored choice
                return ScreenShots.Run(args[1]);
            }
            Application.Run(new MainForm());
            return 0;
        }
    }
}

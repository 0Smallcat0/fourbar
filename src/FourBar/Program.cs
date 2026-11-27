using System;
using System.Windows.Forms;

namespace FourBar
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length >= 2 && args[0] == "--selftest")
            {
                return SelfTest.Run(args[1]);
            }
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

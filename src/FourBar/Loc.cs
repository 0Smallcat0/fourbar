using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;

namespace FourBar
{
    /// <summary>
    /// Interface language. The English text of the code is the key: <c>Loc.T("Pause")</c> gives "Pause" or its Traditional
    /// Chinese translation from <see cref="Zh"/>. Traditional Chinese is the default; the choice is stored in
    /// %APPDATA%\FourBar\settings.txt. Text that has no translation is remembered in <see cref="Missing"/>, so the self test
    /// can open every window and prove that nothing was left in English.
    /// </summary>
    public static class Loc
    {
        public static bool Chinese = true;
        public static readonly HashSet<string> Missing = new HashSet<string>();

        public static string T(string english)
        {
            if (!Chinese) return english;
            string zh;
            if (Zh.Table.TryGetValue(english, out zh)) return zh;
            lock (Missing) Missing.Add(english);
            return english;
        }

        /// <summary>The translated text with its placeholders filled in.</summary>
        public static string F(string english, params object[] args)
        {
            return string.Format(CultureInfo.CurrentCulture, T(english), args);
        }

        // ------------------------------------------------------------------ fonts
        static readonly Dictionary<string, bool> installed = new Dictionary<string, bool>();

        static bool Installed(string name)
        {
            bool found;
            if (installed.TryGetValue(name, out found)) return found;
            using (System.Drawing.Text.InstalledFontCollection fonts = new System.Drawing.Text.InstalledFontCollection())
                found = fonts.Families.Any(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase));
            installed[name] = found;
            return found;
        }

        /// <summary>Family of the interface font: one with Traditional Chinese glyphs when the interface is Chinese.</summary>
        public static string UiFamily
        {
            get { return Chinese && Installed("Microsoft JhengHei UI") ? "Microsoft JhengHei UI" : "Segoe UI"; }
        }

        public static Font Ui(float size = 9, FontStyle style = FontStyle.Regular) { return new Font(UiFamily, size, style); }

        /// <summary>Family for text blocks whose columns line up (the numbers stay in Consolas, Chinese words fall back).</summary>
        public static Font Mono(float size = 9) { return new Font(Chinese && Installed("MingLiU") ? "MingLiU" : "Consolas", size); }

        // ------------------------------------------------------------------ the stored choice
        public static string SettingsFile
        {
            get { return redirected ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FourBar", "settings.txt"); }
        }

        static string redirected;

        /// <summary>Store the choice in another file (null: the user's file again). The self test uses this.</summary>
        public static void Redirect(string path) { redirected = path; }

        public static void Load()
        {
            try
            {
                if (!File.Exists(SettingsFile)) return;
                foreach (string line in File.ReadAllLines(SettingsFile))
                    if (line.Trim().StartsWith("language=")) Chinese = !line.Trim().EndsWith("en");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static void Set(bool chinese)
        {
            Chinese = chinese;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile));
                File.WriteAllText(SettingsFile, "language=" + (chinese ? "zh" : "en") + "\n");
            }
            catch (IOException) { }                    // the choice then only lasts for this run
            catch (UnauthorizedAccessException) { }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Data.Sqlite;

namespace FourBar
{
    /// <summary>
    /// The design library: the designs live in the SQLite database of <see cref="DesignDb"/>. The list on the left, an
    /// animated preview and the analysis on the right; designs can be loaded, saved, renamed, deleted, compared, and
    /// imported from / exported to .fbar text files.
    /// </summary>
    public class LibraryForm : AppForm
    {
        readonly DesignDb db;
        readonly Linkage current;               // the design open in the main window
        readonly ListBox list;
        readonly PreviewPanel preview;
        readonly Label details;
        readonly Button btnLoad, btnRename, btnDelete, btnCompare, btnExport;
        readonly Timer timer;
        Linkage selected;
        double angle;
        int direction = 1;

        /// <summary>The design chosen with "Load into editor".</summary>
        public Linkage Chosen { get; private set; }
        public string ChosenName { get; private set; }

        public LibraryForm(DesignDb database, Linkage currentDesign)
        {
            db = database;
            current = currentDesign.Clone();
            Font = Loc.Ui();
            Text = Loc.T("Design library");
            ClientSize = new Size(900, 560);
            MinimumSize = new Size(760, 480);
            StartPosition = FormStartPosition.CenterParent;

            list = new ListBox { Dock = DockStyle.Left, Width = 250, IntegralHeight = false, SelectionMode = SelectionMode.MultiExtended };
            list.SelectedIndexChanged += (s, e) => ShowSelected();
            list.DoubleClick += (s, e) => LoadSelected();
            list.KeyDown += (s, e) => { if (e.KeyCode == Keys.Delete) DeleteSelected(); else if (e.KeyCode == Keys.F2) RenameSelected(); };

            FlowLayoutPanel buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, Padding = new Padding(6) };
            btnLoad = MakeButton(Loc.T("Load into editor"), 110, (s, e) => LoadSelected());
            Button btnSave = MakeButton(Loc.T("Save current as..."), 120, (s, e) => SaveCurrent());
            btnRename = MakeButton(Loc.T("Rename..."), 80, (s, e) => RenameSelected());
            btnDelete = MakeButton(Loc.T("Delete"), 60, (s, e) => DeleteSelected());
            btnCompare = MakeButton(Loc.T("Compare with current"), 140, (s, e) => Compare());
            Button btnImport = MakeButton(Loc.T("Import file..."), 90, (s, e) => Import());
            btnExport = MakeButton(Loc.T("Export file..."), 90, (s, e) => Export());
            Button btnClose = MakeButton(Loc.T("Close"), 60, (s, e) => Close());
            CancelButton = btnClose;
            buttons.Controls.AddRange(new Control[] { btnLoad, btnSave, btnRename, btnDelete, btnCompare, btnImport, btnExport, btnClose });

            details = new Label { Dock = DockStyle.Bottom, Height = 150, Font = Loc.Mono(9), Padding = new Padding(10, 6, 6, 6) };
            preview = new PreviewPanel { Dock = DockStyle.Fill };

            Controls.Add(preview);
            Controls.Add(details);
            Controls.Add(list);
            Controls.Add(buttons);

            timer = new Timer { Interval = 30 };
            timer.Tick += (s, e) => Animate();
            timer.Start();
            FormClosed += (s, e) => timer.Dispose();

            Reload(null);
        }

        static Button MakeButton(string text, int width, EventHandler click)
        {
            Button b = new Button { Text = text, Width = width, Height = 28 };
            b.Click += click;
            return b;
        }

        /// <summary>Select a design by its name in the list (used by the screenshot mode).</summary>
        internal void SelectDesign(string name)
        {
            int i = list.Items.IndexOf(name);
            if (i < 0) return;
            list.ClearSelected(); list.SelectedIndex = i;
        }

        void Reload(string selectName)
        {
            list.Items.Clear();
            List<string> names = new List<string>();
            Try(() => names = db.Names());
            foreach (string n in names) list.Items.Add(n);
            int index = selectName == null ? -1 : names.IndexOf(selectName);
            if (names.Count > 0) list.SelectedIndex = Math.Max(0, index);
            ShowSelected();
        }

        string SelectedName { get { return list.SelectedItem as string; } }

        void ShowSelected()
        {
            selected = null;
            string name = SelectedName;
            if (name == null) details.Text = Loc.T("The library is empty. Use \"Save current as...\".");
            else
            {
                try
                {
                    selected = db.Get(name);
                    if (selected == null) throw new FormatException(Loc.T("The design is not in the database any more."));
                    details.Text = Loc.F("d = {0:F2}  r2 = {1:F2}  r3 = {2:F2}  r4 = {3:F2}  p = {4:F2}\r\n",
                        selected.D, selected.R2, selected.R3, selected.R4, selected.P) +
                        string.Join("\r\n", Analysis.Describe(Analysis.Analyze(selected, 720)));
                }
                catch (Exception ex) when (ex is IOException || ex is FormatException || ex is UnauthorizedAccessException || ex is SqliteException)
                {
                    details.Text = Loc.T("This design cannot be read:") + "\r\n" + ex.Message;
                }
            }
            angle = selected == null ? 0 : Motion.FirstValid(selected, 0.6);
            direction = 1;
            preview.Theta2 = angle;
            preview.Show(selected);
            bool one = list.SelectedItems.Count == 1;            // several selected designs can only be compared
            btnLoad.Enabled = selected != null && one; btnCompare.Enabled = selected != null;
            btnRename.Enabled = btnDelete.Enabled = btnExport.Enabled = name != null && one;
        }

        void Animate()
        {
            if (selected == null) return;
            angle = Motion.Next(selected, angle, 0.03, ref direction);
            preview.Theta2 = angle;
            preview.Invalidate();
        }

        void LoadSelected()
        {
            if (selected == null) return;
            Chosen = selected; ChosenName = SelectedName;
            DialogResult = DialogResult.OK;
            Close();
        }

        void SaveCurrent()
        {
            string name = NameDialog.Ask(this, Loc.T("Save the current design"), Loc.T("My design"));
            if (name == null) return;
            bool exists = false;
            Try(() => exists = db.Exists(name));
            if (exists && Headless.Message(this, Loc.F("\"{0}\" already exists. Replace it?", name), Loc.T("Library"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Try(() => { db.Save(name, current); Reload(name); });
        }

        void RenameSelected()
        {
            string old = SelectedName;
            if (old == null) return;
            string name = NameDialog.Ask(this, Loc.T("Rename design"), old);
            if (name == null || name == old) return;
            Try(() =>
            {
                if (!db.Rename(old, name))
                {
                    Headless.Message(this, Loc.F("A design called \"{0}\" already exists.", name), Loc.T("Library"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Reload(name);
            });
        }

        void DeleteSelected()
        {
            string name = SelectedName;
            if (name == null) return;
            if (Headless.Message(this, Loc.F("Delete \"{0}\" from the library?", name), Loc.T("Library"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            Try(() => { db.Delete(name); Reload(null); });
        }

        void Import()
        {
            using (OpenFileDialog dlg = new OpenFileDialog { Filter = Loc.T("FourBar design (*.fbar)|*.fbar"), Multiselect = true })
            {
                if (Headless.Dialog(dlg, this) != DialogResult.OK) return;
                string last = null;
                foreach (string file in dlg.FileNames)
                {
                    Try(() =>
                    {
                        Linkage m = DesignStore.Load(file);             // refuses damaged files before they enter the library
                        string unique = db.UniqueName(Path.GetFileNameWithoutExtension(file));
                        db.Save(unique, m);
                        last = unique;
                    });
                }
                Reload(last);
            }
        }

        void Export()
        {
            if (selected == null) return;
            using (SaveFileDialog dlg = new SaveFileDialog { Filter = Loc.T("FourBar design (*.fbar)|*.fbar"), FileName = SelectedName + DesignStore.Extension })
            {
                if (Headless.Dialog(dlg, this) != DialogResult.OK) return;
                Try(() => DesignStore.Save(dlg.FileName, selected));
            }
        }

        /// <summary>The current design and every selected library design (up to <see cref="CompareForm.MaxDesigns"/>) in one comparison window.</summary>
        void Compare()
        {
            if (selected == null) return;
            List<KeyValuePair<string, Linkage>> designs = new List<KeyValuePair<string, Linkage>> { new KeyValuePair<string, Linkage>(Loc.T("Current design"), current) };
            foreach (object item in list.SelectedItems)
            {
                string name = (string)item; Linkage design = null;
                Try(() => design = db.Get(name));
                if (design != null && designs.Count < CompareForm.MaxDesigns) designs.Add(new KeyValuePair<string, Linkage>(name, design));
            }
            using (CompareForm f = new CompareForm(designs)) Headless.Dialog(f, this);
        }

        void Try(Action action)
        {
            try { action(); }
            catch (Exception ex) when (ex is IOException || ex is FormatException || ex is UnauthorizedAccessException || ex is SqliteException)
            {
                Headless.Message(this, ex.Message, Loc.T("Library"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }

    /// <summary>A one-line name prompt that only accepts names usable as file names.</summary>
    public class NameDialog : AppForm
    {
        readonly TextBox box;

        NameDialog(string title, string initial)
        {
            Font = Loc.Ui();
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(380, 110);
            Controls.Add(new Label { Text = Loc.T("Name"), Left = 14, Top = 20, Width = 50 });
            box = new TextBox { Left = 70, Top = 16, Width = 294, Text = initial };
            Button ok = new Button { Text = Loc.T("OK"), Left = 184, Top = 66, Width = 86 };
            Button cancel = new Button { Text = Loc.T("Cancel"), Left = 278, Top = 66, Width = 86, DialogResult = DialogResult.Cancel };
            ok.Click += (s, e) =>
            {
                string problem = DesignStore.CheckName(box.Text.Trim());
                if (problem != null) Headless.Message(this, problem, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                else DialogResult = DialogResult.OK;
            };
            Controls.AddRange(new Control[] { box, ok, cancel });
            AcceptButton = ok; CancelButton = cancel;
        }

        internal static NameDialog Create(string title, string initial) { return new NameDialog(title, initial); }

        /// <returns>The trimmed name, or null if the user cancelled.</returns>
        public static string Ask(IWin32Window owner, string title, string initial)
        {
            using (NameDialog d = new NameDialog(title, initial))
                return Headless.Dialog(d, owner) == DialogResult.OK ? d.box.Text.Trim() : null;
        }
    }
}

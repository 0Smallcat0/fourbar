using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>Runs the independent checks of the current design and lists value A (the program), value B (the second method),
    /// the residual, the tolerance and the verdict of each.</summary>
    public class VerificationForm : AppForm
    {
        readonly Linkage model;
        readonly DataGridView table;
        readonly Label overall, basis, progress;
        readonly Button run, stop;
        CancellationTokenSource cancellation;
        bool closed;
        VerificationResult last;

        public VerificationForm(Linkage model)
        {
            this.model = model;
            Text = Loc.T("Verification"); Font = Loc.Ui(); ClientSize = new Size(1480, 640);
            MinimumSize = new Size(1200, 520); StartPosition = FormStartPosition.CenterParent;
            Panel top = new Panel { Dock = DockStyle.Top, Height = 92 };
            run = new Button { Left = 10, Top = 10, Width = 180, Height = 30, Text = Loc.T("Run verification") };
            stop = new Button { Left = 200, Top = 10, Width = 120, Height = 30, Text = Loc.T("Stop"), Enabled = false };
            progress = new Label { Left = 335, Top = 16, Width = 1100, Height = 22, Text = "" };
            overall = new Label { Left = 10, Top = 48, Width = 1440, Height = 38, Text = Loc.T("Not checked"), Font = new Font(Font, FontStyle.Bold) };
            top.Controls.AddRange(new Control[] { run, stop, progress, overall });
            table = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, BackgroundColor = SystemColors.Window, BorderStyle = BorderStyle.None,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize, EnableHeadersVisualStyles = true
            };
            table.DefaultCellStyle.WrapMode = DataGridViewTriState.True; table.DefaultCellStyle.Padding = new Padding(3);
            table.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
            string[] headers = { "Check", "Compared against", "Value A (program)", "Value B (second method)", "Residual / tolerance", "Result", "Worst case" };
            float[] weights = { 17, 25, 10, 10, 15, 7, 16 };
            for (int i = 0; i < headers.Length; i++)
                table.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = Loc.T(headers[i]), SortMode = DataGridViewColumnSortMode.NotSortable, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = weights[i], MinimumWidth = 70 });
            basis = new Label { Dock = DockStyle.Bottom, Height = 66, Padding = new Padding(8, 6, 8, 6), Text = Loc.T("Select a row to see how its tolerance is justified.") };
            Controls.Add(table); Controls.Add(basis); Controls.Add(top);
            run.Click += async (s, e) => await RunAsync();
            stop.Click += (s, e) => { if (cancellation != null) cancellation.Cancel(); };
            table.SelectionChanged += (s, e) => ShowBasis();
            FormClosing += (s, e) => { closed = true; if (cancellation != null) cancellation.Cancel(); };
        }

        internal VerificationResult ResultForTest { get { return last; } }
        internal int RowCount { get { return table.Rows.Count; } }

        void ShowBasis()
        {
            if (last == null || table.SelectedRows.Count == 0 || table.SelectedRows[0].Index >= last.Rows.Count) return;
            VerificationRow row = last.Rows[table.SelectedRows[0].Index];
            basis.Text = row.Passed.HasValue
                ? Loc.F("Tolerance: {0}. Units of the worst case: {1}.", Loc.T(row.Basis), string.IsNullOrEmpty(row.Unit) ? "—" : row.Unit)
                : Loc.T(row.Reason);
        }

        internal async Task RunAsync()
        {
            Linkage snapshot = model.Clone(); cancellation = new CancellationTokenSource(); CancellationToken token = cancellation.Token;
            run.Enabled = false; stop.Enabled = true; table.Rows.Clear(); last = null; overall.Text = Loc.T("Checking...");
            Action<string> report = text => { if (!closed && IsHandleCreated) BeginInvoke(new Action(() => { if (!closed) progress.Text = text; })); };
            try
            {
                VerificationResult result = await Task.Run(() => Verification.Run(snapshot, null, token, report), token);
                token.ThrowIfCancellationRequested(); if (closed) return;
                last = result;
                foreach (VerificationRow row in result.Rows)
                {
                    int index = table.Rows.Add(row.Cells());
                    if (row.Passed == false) table.Rows[index].DefaultCellStyle.ForeColor = Color.Firebrick;
                    else if (!row.Passed.HasValue) table.Rows[index].DefaultCellStyle.ForeColor = Color.DimGray;
                }
                table.ClearSelection();
                overall.Text = Loc.T(result.Overall()) + (result.SpeedSubstituted ? "  " + Loc.T("(the design speed is 0 rpm, 60 rpm was used)") : "");
                progress.Text = "";
            }
            catch (OperationCanceledException) { if (!closed) { overall.Text = Loc.T("Check cancelled."); progress.Text = ""; } }
            finally
            {
                cancellation.Dispose(); cancellation = null;
                if (!closed) { run.Enabled = true; stop.Enabled = false; }
            }
        }
    }
}

using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>
    /// The print preview of the report (own window, so it works without a printer and can be photographed): the data of the report are computed in the
    /// background, then the four pages are shown one at a time and can be printed. The pages are the same bitmaps that the report pictures use.
    /// </summary>
    public class ReportPreviewForm : AppForm
    {
        readonly Linkage model;
        readonly string name;
        readonly double theta2;
        readonly PointF[] target;
        readonly MotorResult simulation;
        readonly PrintDocument document;
        readonly CancellationTokenSource cancellation = new CancellationTokenSource();
        readonly Panel paper;
        readonly Label info;
        readonly Button previous, next, print, setup;
        bool closed;
        ReportData data;
        int page;
        Bitmap cache; int cachePage = -1; float cacheScale;

        internal Task Ready { get; private set; }
        internal ReportData Data { get { return data; } }
        internal int Page { get { return page; } }

        public ReportPreviewForm(Linkage model, string name, double theta2, PointF[] target, MotorResult simulation)
        {
            this.model = model.Clone(); this.name = name; this.theta2 = theta2; this.target = target; this.simulation = simulation;
            document = ReportPrinter.CreateDocument(() => data);
            Font = Loc.Ui();
            Text = Loc.T("Report preview");
            ClientSize = new Size(900, 940);
            MinimumSize = new Size(640, 560);
            StartPosition = FormStartPosition.CenterParent;
            KeyPreview = true;
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) Close();
                else if (e.KeyCode == Keys.PageDown || e.KeyCode == Keys.Right) Go(1);
                else if (e.KeyCode == Keys.PageUp || e.KeyCode == Keys.Left) Go(-1);
            };

            FlowLayoutPanel bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(6, 5, 6, 3), WrapContents = false };
            print = new Button { Text = Loc.T("Print..."), AutoSize = true, Enabled = false };
            setup = new Button { Text = Loc.T("Page setup..."), AutoSize = true, Enabled = false };
            previous = new Button { Text = Loc.T("< Previous page"), AutoSize = true, Enabled = false };
            next = new Button { Text = Loc.T("Next page >"), AutoSize = true, Enabled = false };
            info = new Label { AutoSize = true, Margin = new Padding(12, 7, 0, 0), Text = Loc.T("Computing the report (requirements, curves, verification)...") };
            print.Click += (s, e) => PrintNow();
            setup.Click += (s, e) => PageSetup();
            previous.Click += (s, e) => Go(-1);
            next.Click += (s, e) => Go(1);
            bar.Controls.AddRange(new Control[] { print, setup, previous, next, info });
            paper = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(120, 124, 130) };
            typeof(Panel).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(paper, true);
            paper.Paint += PaintPage;
            paper.Resize += (s, e) => paper.Invalidate();
            Controls.Add(paper);
            Controls.Add(bar);
            FormClosing += (s, e) => { closed = true; cancellation.Cancel(); };
            FormClosed += (s, e) => { cancellation.Dispose(); if (cache != null) cache.Dispose(); };
            Ready = BuildAsync();
        }

        async Task BuildAsync()
        {
            CancellationToken token = cancellation.Token;
            try
            {
                ReportData result = await Task.Run(() => ReportData.Build(model, name, theta2, target, simulation, token, text => Progress(text)), token);
                if (closed) return;
                data = result;
                print.Enabled = setup.Enabled = true;
                Go(0);
            }
            catch (OperationCanceledException) { }
        }

        void Progress(string text)
        {
            if (closed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(() => { if (!closed && data == null) info.Text = text; })); } catch (InvalidOperationException) { }
        }

        internal void Go(int delta)
        {
            if (data == null) return;
            page = Math.Max(0, Math.Min(ReportPrinter.PageCount - 1, page + delta));
            previous.Enabled = page > 0; next.Enabled = page < ReportPrinter.PageCount - 1;
            info.Text = Loc.F("Page {0} of {1}", page + 1, ReportPrinter.PageCount);
            paper.Invalidate();
        }

        RectangleF PaperRect(out float scale)
        {
            float w = paper.ClientSize.Width - 24, h = paper.ClientSize.Height - 24;
            scale = Math.Max(0.2f, Math.Min(w / ReportPrinter.Paper.Width, h / ReportPrinter.Paper.Height));
            float pw = ReportPrinter.Paper.Width * scale, ph = ReportPrinter.Paper.Height * scale;
            return new RectangleF((paper.ClientSize.Width - pw) / 2, (paper.ClientSize.Height - ph) / 2, pw, ph);
        }

        void PaintPage(object sender, PaintEventArgs e)
        {
            if (data == null) return;
            float scale; RectangleF r = PaperRect(out scale);
            if (cache == null || cachePage != page || Math.Abs(cacheScale - scale) > 1e-4f)
            {
                if (cache != null) cache.Dispose();
                cache = ReportPrinter.Render(data, page, scale); cachePage = page; cacheScale = scale;
            }
            e.Graphics.FillRectangle(Brushes.Black, r.X + 4, r.Y + 4, r.Width, r.Height);
            e.Graphics.DrawImage(cache, r.X, r.Y, cache.Width, cache.Height);
        }

        /// <summary>The page as the window shows it (for the self test and the pictures).</summary>
        internal Bitmap PageImage(int index, float dotsPerUnit) { return ReportPrinter.Render(data, index, dotsPerUnit); }

        void PrintNow()
        {
            try
            {
                using (PrintDialog dlg = new PrintDialog { Document = document, UseEXDialog = true })
                    if (Headless.Dialog(dlg, this) == DialogResult.OK) document.Print();
            }
            catch (Exception ex) when (ex is InvalidPrinterException || ex is System.ComponentModel.Win32Exception)
            {
                Headless.Message(this, Loc.F("Printing is not possible: {0}", ex.Message), Loc.T("Print"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void PageSetup()
        {
            try { using (PageSetupDialog dlg = new PageSetupDialog { Document = document, EnableMetric = true }) Headless.Dialog(dlg, this); }
            catch (Exception ex) when (ex is InvalidPrinterException || ex is System.ComponentModel.Win32Exception)
            {
                Headless.Message(this, Loc.F("Printing is not possible: {0}", ex.Message), Loc.T("Page setup"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>Opens the print dialog as soon as the report is ready (the "Print report" command).</summary>
        internal async void PrintWhenReady()
        {
            await Ready;
            if (!closed && data != null) PrintNow();
        }
    }
}

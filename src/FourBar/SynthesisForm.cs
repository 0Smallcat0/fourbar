using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace FourBar
{
    /// <summary>
    /// Dialog for Freudenstein three-precision-point synthesis. The user types three (input, output) angle pairs;
    /// the dialog solves for the link lengths, picks the assembly branch that meets the most pairs, shows the error of
    /// every pair and draws the mechanism in each of the three poses.
    /// </summary>
    public class SynthesisForm : AppForm
    {
        readonly NumericUpDown[] phi = new NumericUpDown[3], psi = new NumericUpDown[3];
        readonly Label[] error = new Label[3];
        readonly RadioButton[] pose = new RadioButton[3];
        readonly NumericUpDown nudD;
        readonly Label result, verdict;
        readonly Button ok;
        readonly PreviewPanel preview;

        /// <summary>The synthesized linkage (with its branch set), or null.</summary>
        public Linkage Result { get; private set; }

        public SynthesisForm(double groundLength)
        {
            Font = Loc.Ui();
            Text = Loc.T("Function synthesis - three precision points");
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(880, 440);

            Controls.Add(new Label { Text = Loc.T("Angles are measured from the ground line O2 -> O4, counter-clockwise."), Left = 14, Top = 12, Width = 450 });
            Controls.Add(new Label { Text = Loc.T("Pair"), Left = 14, Top = 44, Width = 40 });
            Controls.Add(new Label { Text = Loc.T("Input (deg)"), Left = 62, Top = 44, Width = 100 });
            Controls.Add(new Label { Text = Loc.T("Output (deg)"), Left = 172, Top = 44, Width = 100 });
            Controls.Add(new Label { Text = Loc.T("Output error"), Left = 282, Top = 44, Width = 180 });

            // the defaults are three poses of the default linkage, rounded to 0.1 degree
            double[] inputs = { 30, 70, 110 };
            Linkage sample = new Linkage();
            for (int i = 0; i < 3; i++)
            {
                double output = Math.Round(sample.Solve(inputs[i] * Math.PI / 180).Theta4 * 180 / Math.PI, 1);
                int top = 70 + i * 34;
                Controls.Add(new Label { Text = (i + 1).ToString(), Left = 18, Top = top + 4, Width = 30 });
                phi[i] = Angle(62, top, inputs[i]);
                psi[i] = Angle(172, top, output);
                error[i] = new Label { Text = "-", Left = 282, Top = top + 4, Width = 180 };
                Controls.AddRange(new Control[] { phi[i], psi[i], error[i] });
            }

            Controls.Add(new Label { Text = Loc.T("Ground length d"), Left = 14, Top = 184, Width = 110 });
            nudD = new NumericUpDown
            {
                Left = 130, Top = 180, Width = 90, Minimum = 1, Maximum = 2000, DecimalPlaces = 1,
                Value = (decimal)Math.Max(1, Math.Min(2000, groundLength))
            };
            nudD.ValueChanged += (s, e) => InputsChanged();
            NumberBox.Keep(nudD);
            Controls.Add(nudD);
            Button calc = new Button { Text = Loc.T("Synthesize"), Left = 282, Top = 178, Width = 120, Height = 28 };
            calc.Click += (s, e) => Synthesize();
            Controls.Add(calc);

            result = new Label { Left = 14, Top = 222, Width = 450, Height = 90, Font = Loc.Mono(9), Text = Loc.T("Press \"Synthesize\".") };
            verdict = new Label { Left = 14, Top = 318, Width = 450, Height = 56 };
            Controls.Add(result); Controls.Add(verdict);

            Controls.Add(new Label { Text = Loc.T("Show the pose of pair"), Left = 480, Top = 12, Width = 150 });
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                pose[i] = new RadioButton { Text = (i + 1).ToString(), Left = 640 + i * 50, Top = 8, Width = 44, Checked = i == 0 };
                pose[i].CheckedChanged += (s, e) => { if (pose[index].Checked) ShowPose(index); };
                Controls.Add(pose[i]);
            }
            preview = new PreviewPanel { Left = 480, Top = 40, Width = 386, Height = 334, BorderStyle = BorderStyle.FixedSingle };
            preview.View.ShowLabels = true;
            Controls.Add(preview);

            ok = new Button { Text = Loc.T("Use this linkage"), Left = 622, Top = 392, Width = 140, Height = 30, Enabled = false, DialogResult = DialogResult.OK };
            Button cancel = new Button { Text = Loc.T("Cancel"), Left = 772, Top = 392, Width = 94, Height = 30, DialogResult = DialogResult.Cancel };
            Controls.Add(ok); Controls.Add(cancel);
            AcceptButton = calc; CancelButton = cancel;
        }

        /// <summary>Set the three angle pairs (used by the tests).</summary>
        public void SetPairs(double[] input, double[] output)
        {
            for (int i = 0; i < 3; i++) { phi[i].Value = (decimal)input[i]; psi[i].Value = (decimal)output[i]; }
        }

        NumericUpDown Angle(int left, int top, double value)
        {
            NumericUpDown n = new NumericUpDown { Left = left, Top = top, Width = 100, Minimum = -360, Maximum = 360, DecimalPlaces = 1, Value = (decimal)value };
            n.ValueChanged += (s, e) => InputsChanged();
            NumberBox.Keep(n);
            return n;
        }

        /// <summary>A number changed: the shown result no longer belongs to the inputs.</summary>
        void InputsChanged()
        {
            if (Result == null) return;
            Clear(Loc.T("The inputs changed. Press \"Synthesize\"."));
        }

        void Clear(string message)
        {
            Result = null; ok.Enabled = false;
            result.Text = message; verdict.Text = "";
            foreach (Label l in error) l.Text = "-";
            preview.Show((Linkage)null);
        }

        /// <summary>Solve for the linkage with the numbers now in the boxes.</summary>
        public void Synthesize()
        {
            double[] a = new double[3], b = new double[3];
            for (int i = 0; i < 3; i++) { a[i] = (double)phi[i].Value; b[i] = (double)psi[i].Value; }
            for (int i = 0; i < 3; i++)
                if (Math.Abs(Math.IEEERemainder(a[i] - a[(i + 1) % 3], 360)) < 1e-9)
                {
                    Clear(Loc.T("The three input angles must be different."));
                    return;
                }
            string reason;
            Linkage m = Synthesis.Freudenstein(a, b, (double)nudD.Value, out reason);
            if (m == null) { Clear(Loc.F("No solution: {0}", reason)); return; }
            foreach (double length in new[] { m.D, m.R2, m.R3, m.R4 })
                if (length < Linkage.MinLength || length > Linkage.MaxLength)
                {
                    Clear(Loc.F("A link would be {0:G4} units long, outside {1} .. {2}.\r\nTry other angle pairs or another ground length.", length, Linkage.MinLength, Linkage.MaxLength));
                    return;
                }

            int branch;
            int met = Synthesis.BestBranch(m, a, b, out branch);
            m.Branch = branch;
            for (int i = 0; i < 3; i++)
            {
                Pose p = m.Solve(a[i] * Math.PI / 180);
                if (!p.Valid) error[i].Text = Loc.T("cannot assemble");
                else
                {
                    double e = Math.IEEERemainder(p.Theta4 * 180 / Math.PI - b[i], 360);
                    error[i].Text = Math.Abs(e) < 1e-5 ? Loc.T("met (< 0.00001 deg)") : Loc.F("{0} deg", e.ToString("F3"));
                }
            }
            bool grashof;
            LinkageKind kind = m.Kind(out grashof);
            result.Text = Loc.F("d  = {0,9:F2}\r\nr2 = {1,9:F2}  (crank)\r\nr3 = {2,9:F2}  (coupler)\r\nr4 = {3,9:F2}  (rocker)\r\n{4}",
                m.D, m.R2, m.R3, m.R4, Analysis.KindName(kind));
            if (met == 3)
            {
                verdict.ForeColor = Color.SeaGreen;
                verdict.Text = Loc.F("All three pairs are met on the {0} assembly.", branch > 0 ? Loc.T("open") : Loc.T("crossed"));
            }
            else
            {
                verdict.ForeColor = Color.Firebrick;
                verdict.Text = Loc.F("Branch defect: only {0} of 3 pairs are met on one assembly. The link lengths solve the equations, but the real mechanism cannot reach all three without being taken apart. Try other pairs.", met);
            }
            Result = m; ok.Enabled = true;
            preview.Show(m);
            for (int i = 0; i < 3; i++) if (pose[i].Checked) ShowPose(i);
        }

        void ShowPose(int index)
        {
            if (Result == null) return;
            preview.Theta2 = (double)phi[index].Value * Math.PI / 180;
            preview.Invalidate();
        }
    }
}

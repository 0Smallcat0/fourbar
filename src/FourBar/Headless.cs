using System;
using System.Drawing;
using System.Windows.Forms;

namespace FourBar
{
    static class Headless
    {
        public static bool Enabled;

        public static void Prepare(Form form)
        {
            if (!Enabled) return;
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-30000, -30000);
            form.ShowInTaskbar = false;
            form.TopMost = false;
        }

        public static DialogResult Dialog(Form form, IWin32Window owner)
        {
            if (Enabled) throw new InvalidOperationException("A modal dialog was requested in headless mode.");
            return form.ShowDialog(owner);
        }

        public static DialogResult Dialog(CommonDialog dialog, IWin32Window owner)
        {
            if (Enabled) throw new InvalidOperationException("A modal dialog was requested in headless mode.");
            return dialog.ShowDialog(owner);
        }

        public static DialogResult Message(IWin32Window owner, string text, string caption,
            MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None,
            MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button1)
        {
            if (Enabled) throw new InvalidOperationException("A message box was requested in headless mode: " + text);
            return MessageBox.Show(owner, text, caption, buttons, icon, defaultButton);
        }
    }

    public class AppForm : Form
    {
        protected override bool ShowWithoutActivation { get { return Headless.Enabled || base.ShowWithoutActivation; } }
        protected override void SetVisibleCore(bool value)
        {
            if (value) Headless.Prepare(this);
            base.SetVisibleCore(value);
        }
    }

    class AppPreviewDialog : PrintPreviewDialog
    {
        protected override bool ShowWithoutActivation { get { return Headless.Enabled || base.ShowWithoutActivation; } }
        protected override void SetVisibleCore(bool value)
        {
            if (value) Headless.Prepare(this);
            base.SetVisibleCore(value);
        }
    }
}

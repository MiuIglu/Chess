using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Chess
{
    // Message box in the app's style with English buttons (Yes / No / Cancel / OK),
    // independent of the Windows language. Same calls as MessageBox.Show.
    static class Msg
    {
        public static DialogResult Show(IWin32Window owner, string text, string caption)
        {
            return Show(owner, text, caption, MessageBoxButtons.OK, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1);
        }

        public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            return Show(owner, text, caption, buttons, icon, MessageBoxDefaultButton.Button1);
        }

        public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons,
                                        MessageBoxIcon icon, MessageBoxDefaultButton defaultButton)
        {
            bool unused;
            return Show(owner, text, caption, buttons, icon, defaultButton, null, out unused);
        }

        // Info box with a check box underneath (e.g. "Don't show this again")
        public static void ShowWithCheck(IWin32Window owner, string text, string caption, string checkText, out bool isChecked)
        {
            Show(owner, text, caption, MessageBoxButtons.OK, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1, checkText, out isChecked);
        }

        static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons,
                                 MessageBoxIcon icon, MessageBoxDefaultButton defaultButton, string checkText, out bool isChecked)
        {
            List<KeyValuePair<string, DialogResult>> list = new List<KeyValuePair<string, DialogResult>>();
            switch (buttons)
            {
                case MessageBoxButtons.YesNo:
                    list.Add(new KeyValuePair<string, DialogResult>("Yes", DialogResult.Yes));
                    list.Add(new KeyValuePair<string, DialogResult>("No", DialogResult.No));
                    break;
                case MessageBoxButtons.YesNoCancel:
                    list.Add(new KeyValuePair<string, DialogResult>("Yes", DialogResult.Yes));
                    list.Add(new KeyValuePair<string, DialogResult>("No", DialogResult.No));
                    list.Add(new KeyValuePair<string, DialogResult>("Cancel", DialogResult.Cancel));
                    break;
                case MessageBoxButtons.OKCancel:
                    list.Add(new KeyValuePair<string, DialogResult>("OK", DialogResult.OK));
                    list.Add(new KeyValuePair<string, DialogResult>("Cancel", DialogResult.Cancel));
                    break;
                default:
                    list.Add(new KeyValuePair<string, DialogResult>("OK", DialogResult.OK));
                    break;
            }
            int def = defaultButton == MessageBoxDefaultButton.Button2 ? 1 : defaultButton == MessageBoxDefaultButton.Button3 ? 2 : 0;
            def = Math.Min(def, list.Count - 1);
            text = L.T(text); caption = L.T(caption);
            if (checkText != null) checkText = L.T(checkText);
            for (int i = 0; i < list.Count; i++) list[i] = new KeyValuePair<string, DialogResult>(L.T(list[i].Key), list[i].Value);

            using (Form f = new Form())
            using (Font font = new Font("Segoe UI", 11f))
            {
                f.Text = caption;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.StartPosition = owner != null ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
                f.MaximizeBox = false; f.MinimizeBox = false; f.ShowInTaskbar = false;
                f.BackColor = Gfx.Background;
                f.ForeColor = Pal.Text;
                f.Font = font;

                const int W = 480, IconSize = 44, Pad = 22;
                int textW = W - Pad * 3 - IconSize;
                Size ts = TextRenderer.MeasureText(text, font, new Size(textW, 2000), TextFormatFlags.WordBreak);
                int textH = Math.Max(IconSize, ts.Height + 6);
                int btnY = Pad + textH + 20 + (checkText != null ? 36 : 0);
                f.ClientSize = new Size(W, btnY + 46 + Pad);

                Color iconColor = icon == MessageBoxIcon.Warning ? Color.FromArgb(232, 160, 40)
                                : icon == MessageBoxIcon.Error ? Color.FromArgb(205, 60, 50)
                                : icon == MessageBoxIcon.Question ? Color.FromArgb(70, 130, 210)
                                : Color.FromArgb(27, 160, 150);
                string iconChar = icon == MessageBoxIcon.Warning ? "!" : icon == MessageBoxIcon.Error ? "×"
                                : icon == MessageBoxIcon.Question ? "?" : "i";
                Panel ic = new Panel();
                ic.Bounds = new Rectangle(Pad, Pad, IconSize, IconSize);
                ic.Paint += delegate(object s, PaintEventArgs e)
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (Brush b = new SolidBrush(iconColor)) e.Graphics.FillEllipse(b, 1, 1, IconSize - 3, IconSize - 3);
                    using (Font fi = new Font("Segoe UI", 20f, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (StringFormat sf = new StringFormat())
                    {
                        sf.Alignment = StringAlignment.Center;
                        sf.LineAlignment = StringAlignment.Center;
                        e.Graphics.DrawString(iconChar, fi, Brushes.White, new RectangleF(0, 0, IconSize - 1, IconSize - 1), sf);
                    }
                };
                f.Controls.Add(ic);

                Label l = new Label();
                l.Text = text;
                l.Bounds = new Rectangle(Pad * 2 + IconSize, Pad, textW, textH);
                l.ForeColor = Pal.Text;
                f.Controls.Add(l);

                CheckBox chk = null;
                if (checkText != null)
                {
                    chk = new CheckBox();
                    chk.Text = checkText;
                    chk.Bounds = new Rectangle(Pad * 2 + IconSize, Pad + textH + 12, textW, 28);
                    chk.ForeColor = Pal.TextDim;
                    chk.Font = new Font("Segoe UI", 10f);
                    chk.Cursor = Cursors.Hand;
                    f.Controls.Add(chk);
                }

                int bw = 120, gap = 10;
                int x = W - Pad - list.Count * bw - (list.Count - 1) * gap;
                for (int i = 0; i < list.Count; i++)
                {
                    Color back = i == def ? Pal.Green : Pal.Btn;
                    if (list[i].Value == DialogResult.Cancel) back = i == def ? Pal.Green : Pal.Btn;
                    Button b = Dialogs.FlatButton(list[i].Key, back);
                    b.Bounds = new Rectangle(x + i * (bw + gap), btnY, bw, 42);
                    b.DialogResult = list[i].Value;
                    f.Controls.Add(b);
                    if (i == def) { f.AcceptButton = b; f.ActiveControl = b; }
                    if (list[i].Value == DialogResult.Cancel || list[i].Value == DialogResult.No || list.Count == 1)
                        f.CancelButton = b;
                }
                // closing the window with the X counts as Cancel (or No when there is no Cancel)
                DialogResult closed = list.Exists(delegate(KeyValuePair<string, DialogResult> k) { return k.Value == DialogResult.Cancel; })
                    ? DialogResult.Cancel : list[list.Count - 1].Value;
                DialogResult r = owner != null ? f.ShowDialog(owner) : f.ShowDialog();
                isChecked = chk != null && chk.Checked;
                return r == DialogResult.None ? closed : (r == DialogResult.Cancel && !list.Exists(delegate(KeyValuePair<string, DialogResult> k) { return k.Value == DialogResult.Cancel; }) ? closed : r);
            }
        }
    }
}

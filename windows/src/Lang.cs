using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Chess
{
    // Languages. All texts in the code are English; L.T() looks up the translation.
    // Translations are in lang\*.txt (embedded in the exe): one line per text, columns separated by ¦
    //   English¦Deutsch¦Français¦Español¦Italiano¦Türkçe¦Русский      ("\n" = new line)
    // Numbers in a text are matched as placeholders, so "Trainer 812 Elo" finds the line "Trainer 800 Elo".
    static class L
    {
        public static readonly string[] Codes = { "en", "de", "fr", "es", "it", "tr", "ru" };
        public static readonly string[] Names = { "English", "Deutsch", "Français", "Español", "Italiano", "Türkçe", "Русский" };

        public static string Code = "en";
        public static event Action Changed;

        static Dictionary<string, string> exact = new Dictionary<string, string>();
        static Dictionary<string, string> pattern = new Dictionary<string, string>();
        static readonly Regex Digits = new Regex(@"\d+");
        const char Slot = '\u0001';

        // ---------- Saving the choice (%APPDATA%\Chess\language.txt) ----------

        static string FilePath
        {
            get
            {
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Chess");
                Directory.CreateDirectory(d);
                return Path.Combine(d, "language.txt");
            }
        }

        public static bool IsChosen { get { try { return File.Exists(FilePath); } catch { return true; } } }

        public static void Load()
        {
            string c = "en";
            try { if (File.Exists(FilePath)) c = File.ReadAllText(FilePath, Encoding.UTF8).Trim(); } catch { }
            Apply(c);
        }

        public static void Set(string code)
        {
            Apply(code);
            try { File.WriteAllText(FilePath, Code, Encoding.UTF8); } catch { }
            Retranslate();
            if (Changed != null) Changed();
        }

        // Switch the language without saving the choice (used by the tests)
        public static void Use(string code) { Apply(code); }

        static void Apply(string code)
        {
            int col = Array.IndexOf(Codes, code);
            if (col < 0) { col = 0; code = "en"; }
            Code = code;
            exact = new Dictionary<string, string>();
            pattern = new Dictionary<string, string>();
            if (col == 0) return;
            foreach (string line in TableLines())
            {
                if (line.Length == 0 || line[0] == '#') continue;
                string[] p = line.Split('¦');
                if (p.Length <= col || p[col].Length == 0) continue;
                string en = Unescape(p[0]), tr = Unescape(p[col]);
                exact[en] = tr;
                List<string> a, b;
                string ne = Normalize(en, out a), nt = Normalize(tr, out b);
                if (a.Count > 0 && a.Count == b.Count) pattern[ne] = nt;
            }
        }

        public static IEnumerable<string> TableLines()
        {
            Assembly asm = typeof(L).Assembly;
            List<string> names = new List<string>(asm.GetManifestResourceNames());
            names.Sort();
            foreach (string n in names)
            {
                if (!n.StartsWith("Chess.lang.")) continue;
                using (Stream s = asm.GetManifestResourceStream(n))
                using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                {
                    string line;
                    while ((line = r.ReadLine()) != null) yield return line.TrimEnd('\r');
                }
            }
        }

        static string Unescape(string s) { return s.Replace("\\n", "\n"); }

        static string Normalize(string s, out List<string> nums)
        {
            List<string> found = new List<string>();
            string r = Digits.Replace(s, delegate(Match m)
            {
                // keep {0} placeholders of format strings
                if (m.Index > 0 && s[m.Index - 1] == '{' && m.Index + m.Length < s.Length && s[m.Index + m.Length] == '}') return m.Value;
                found.Add(m.Value);
                return Slot.ToString();
            });
            nums = found;
            return r;
        }

        // Translate a text (unknown texts stay English)
        public static string T(string s)
        {
            if (string.IsNullOrEmpty(s) || Code == "en") return s;
            string r;
            if (exact.TryGetValue(s, out r)) return r;
            List<string> nums;
            string k = Normalize(s, out nums);
            if (nums.Count > 0 && pattern.TryGetValue(k, out r))
            {
                StringBuilder sb = new StringBuilder();
                int n = 0;
                foreach (char ch in r)
                    if (ch == Slot) sb.Append(n < nums.Count ? nums[n++] : "");
                    else sb.Append(ch);
                return sb.ToString();
            }
            return s;
        }

        // Translate a format string, then fill in the values
        public static string F(string format, params object[] args) { return string.Format(T(format), args); }

        // ---------- Automatic translation of controls ----------
        // Every tracked control (and every child added later) shows its text translated,
        // also when the code changes the text later. On a language switch all texts are translated again.

        static readonly Dictionary<Control, string> original = new Dictionary<Control, string>();
        static bool setting;

        public static void Track(Control c)
        {
            if (c is TextBoxBase || c is ComboBox || c is ListBox || c is NumericUpDown) return;
            if (!original.ContainsKey(c))
            {
                original[c] = c.Text;
                c.TextChanged += OnTextChanged;
                c.ControlAdded += OnControlAdded;
                c.Disposed += OnDisposed;
                Show(c, c.Text);
            }
            foreach (Control child in c.Controls) Track(child);
        }

        static void OnControlAdded(object sender, ControlEventArgs e) { Track(e.Control); }
        static void OnDisposed(object sender, EventArgs e) { original.Remove((Control)sender); }

        static void OnTextChanged(object sender, EventArgs e)
        {
            if (setting) return;
            Control c = (Control)sender;
            original[c] = c.Text;
            Show(c, c.Text);
        }

        static void Show(Control c, string text)
        {
            string t = T(text);
            if (t == c.Text) return;
            setting = true;
            try { c.Text = t; } finally { setting = false; }
        }

        static void Retranslate()
        {
            foreach (KeyValuePair<Control, string> kv in new List<KeyValuePair<Control, string>>(original))
                if (!kv.Key.IsDisposed) Show(kv.Key, kv.Value);
        }

        // ---------- Flags ----------

        public static void DrawFlag(Graphics g, string code, RectangleF r)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            switch (code)
            {
                case "de": Stripes(g, r, false, Color.Black, Color.FromArgb(221, 0, 0), Color.FromArgb(255, 206, 0)); break;
                case "fr": Stripes(g, r, true, Color.FromArgb(0, 35, 149), Color.White, Color.FromArgb(237, 41, 57)); break;
                case "it": Stripes(g, r, true, Color.FromArgb(0, 146, 70), Color.White, Color.FromArgb(206, 43, 55)); break;
                case "ru": Stripes(g, r, false, Color.White, Color.FromArgb(0, 57, 166), Color.FromArgb(213, 43, 30)); break;
                case "es":
                    {
                        Color red = Color.FromArgb(198, 11, 30), yellow = Color.FromArgb(255, 196, 0);
                        using (Brush b = new SolidBrush(red)) g.FillRectangle(b, r);
                        using (Brush b = new SolidBrush(yellow)) g.FillRectangle(b, r.X, r.Y + r.Height / 4, r.Width, r.Height / 2);
                        break;
                    }
                case "tr":
                    {
                        using (Brush b = new SolidBrush(Color.FromArgb(227, 10, 23))) g.FillRectangle(b, r);
                        float h = r.Height, cx = r.X + r.Width * 0.38f, cy = r.Y + h / 2;
                        using (GraphicsPath moon = new GraphicsPath())
                        using (Region reg = new Region())
                        {
                            float R1 = h * 0.25f, R2 = h * 0.2f;
                            moon.AddEllipse(cx - R1, cy - R1, 2 * R1, 2 * R1);
                            using (Region m = new Region(moon))
                            using (GraphicsPath cut = new GraphicsPath())
                            {
                                cut.AddEllipse(cx - R2 + h * 0.06f, cy - R2, 2 * R2, 2 * R2);
                                m.Exclude(cut);
                                g.FillRegion(Brushes.White, m);
                            }
                        }
                        Star(g, cx + h * 0.27f, cy, h * 0.12f);
                        break;
                    }
                default: UnionJack(g, r); break;
            }
        }

        static void Stripes(Graphics g, RectangleF r, bool vertical, Color a, Color b, Color c)
        {
            Color[] cs = { a, b, c };
            for (int i = 0; i < 3; i++)
                using (Brush br = new SolidBrush(cs[i]))
                {
                    if (vertical) g.FillRectangle(br, r.X + r.Width * i / 3f, r.Y, r.Width / 3f + 0.5f, r.Height);
                    else g.FillRectangle(br, r.X, r.Y + r.Height * i / 3f, r.Width, r.Height / 3f + 0.5f);
                }
        }

        static void Star(Graphics g, float cx, float cy, float rad)
        {
            PointF[] pts = new PointF[10];
            for (int i = 0; i < 10; i++)
            {
                double a = Math.PI * i / 5 + Math.PI; // one tip points left, like the Turkish flag
                float rr = i % 2 == 0 ? rad : rad * 0.4f;
                pts[i] = new PointF(cx + (float)(Math.Cos(a) * rr), cy + (float)(Math.Sin(a) * rr));
            }
            g.FillPolygon(Brushes.White, pts);
        }

        static void UnionJack(Graphics g, RectangleF r)
        {
            Color blue = Color.FromArgb(1, 33, 105), red = Color.FromArgb(200, 16, 46);
            using (Brush b = new SolidBrush(blue)) g.FillRectangle(b, r);
            GraphicsState st = g.Save();
            g.IntersectClip(r);
            float t = r.Height / 30f;
            using (Pen w = new Pen(Color.White, 6 * t))
            {
                g.DrawLine(w, r.Left, r.Top, r.Right, r.Bottom);
                g.DrawLine(w, r.Right, r.Top, r.Left, r.Bottom);
            }
            using (Pen rp = new Pen(red, 2 * t))
            {
                g.DrawLine(rp, r.Left, r.Top, r.Right, r.Bottom);
                g.DrawLine(rp, r.Right, r.Top, r.Left, r.Bottom);
            }
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            g.FillRectangle(Brushes.White, cx - 5 * t, r.Top, 10 * t, r.Height);
            g.FillRectangle(Brushes.White, r.Left, cy - 5 * t, r.Width, 10 * t);
            using (Brush rb = new SolidBrush(red))
            {
                g.FillRectangle(rb, cx - 3 * t, r.Top, 6 * t, r.Height);
                g.FillRectangle(rb, r.Left, cy - 3 * t, r.Width, 6 * t);
            }
            g.Restore(st);
        }

        // ---------- Choosing the language ----------

        // Dropdown with flag + name of each language in its own language. Returns false if cancelled.
        public static bool Choose(IWin32Window owner, bool firstStart)
        {
            using (Form f = new Form())
            {
                f.Text = "Language";
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
                f.MaximizeBox = false; f.MinimizeBox = false;
                f.ShowInTaskbar = firstStart;
                f.ClientSize = new Size(440, 230);
                f.BackColor = Gfx.Background;
                f.ForeColor = Pal.Text;
                f.Font = new Font("Segoe UI", 11f);
                if (firstStart) using (Bitmap bmp = Gfx.IconBitmap(32)) f.Icon = Icon.FromHandle(bmp.GetHicon());

                Label title = new Label();
                title.Text = "Language";
                title.Font = new Font("Segoe UI", 20f, FontStyle.Bold);
                title.ForeColor = Pal.Text;
                title.Bounds = new Rectangle(24, 16, 392, 44);
                Label sub = new Label();
                sub.Text = "Choose the language of the game.";
                sub.ForeColor = Pal.TextDim;
                sub.Bounds = new Rectangle(24, 62, 392, 26);

                ComboBox box = new ComboBox();
                box.DropDownStyle = ComboBoxStyle.DropDownList;
                box.DrawMode = DrawMode.OwnerDrawFixed;
                box.ItemHeight = 38;
                box.Font = new Font("Segoe UI", 13f);
                box.BackColor = Pal.Panel;
                box.ForeColor = Pal.Text;
                box.FlatStyle = FlatStyle.Flat;
                box.Bounds = new Rectangle(24, 98, 392, 44);
                box.MaxDropDownItems = Codes.Length;
                foreach (string n in Names) box.Items.Add(n);
                box.DrawItem += delegate(object s, DrawItemEventArgs e)
                {
                    if (e.Index < 0) return;
                    bool sel = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
                    using (Brush bg = new SolidBrush(sel ? Pal.View : Pal.Panel)) e.Graphics.FillRectangle(bg, e.Bounds);
                    RectangleF fr = new RectangleF(e.Bounds.X + 10, e.Bounds.Y + (e.Bounds.Height - 22) / 2f, 33, 22);
                    DrawFlag(e.Graphics, Codes[e.Index], fr);
                    using (Pen p = new Pen(Color.FromArgb(90, 128, 128, 128))) e.Graphics.DrawRectangle(p, fr.X, fr.Y, fr.Width, fr.Height);
                    TextRenderer.DrawText(e.Graphics, Names[e.Index], box.Font,
                        new Rectangle(e.Bounds.X + 54, e.Bounds.Y, e.Bounds.Width - 54, e.Bounds.Height),
                        sel ? Pal.TextOn(Pal.View) : Pal.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
                };
                string before = Code;
                box.SelectedIndex = Math.Max(0, Array.IndexOf(Codes, Code));
                Button ok = Dialogs.FlatButton("OK", Pal.Green);
                ok.Bounds = new Rectangle(firstStart ? 276 : 128, 164, 140, 44);
                ok.DialogResult = DialogResult.OK;
                Button cancel = Dialogs.FlatButton("Cancel", Pal.Btn);
                cancel.Bounds = new Rectangle(276, 164, 140, 44);
                cancel.DialogResult = DialogResult.Cancel;
                f.Controls.Add(title); f.Controls.Add(sub); f.Controls.Add(box); f.Controls.Add(ok);
                if (!firstStart) f.Controls.Add(cancel);
                f.AcceptButton = ok;
                if (!firstStart) f.CancelButton = cancel;
                Track(f);
                // the window itself switches language right away, as a preview
                box.SelectedIndexChanged += delegate { Apply(Codes[box.SelectedIndex]); Retranslate(); };
                bool done = f.ShowDialog(owner) == DialogResult.OK || firstStart;
                if (done) Set(Codes[Math.Max(0, box.SelectedIndex)]);
                else { Apply(before); Retranslate(); }
                return done && Code != before;
            }
        }
    }

    // Round flag of the current language (top-right corner, next to the knight); click to change the language
    class LanguageBadge : Control
    {
        bool hover;

        public LanguageBadge()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Size = new Size(46, 46);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float pad = hover ? 0 : 2, d = Width - 2 * pad;
            RectangleF r = new RectangleF(pad, pad, d * 0.94f, d * 0.94f);
            using (Brush shadow = new SolidBrush(Color.FromArgb(90, 0, 0, 0)))
                g.FillEllipse(shadow, r.X + d * 0.04f, r.Y + d * 0.06f, r.Width, r.Height);
            // Draw the flag into a picture and fill a smooth circle with it (round edge, no square corners)
            int size = Math.Max(1, (int)Math.Ceiling(r.Width));
            using (Bitmap bmp = new Bitmap(size, size))
            {
                using (Graphics bg = Graphics.FromImage(bmp))
                {
                    float fw = size * 1.5f; // flag 3:2, centered, the middle part fills the circle
                    L.DrawFlag(bg, L.Code, new RectangleF((size - fw) / 2, 0, fw, size));
                }
                using (TextureBrush tb = new TextureBrush(bmp))
                {
                    tb.TranslateTransform(r.X, r.Y);
                    g.FillEllipse(tb, r);
                }
            }
            using (Pen pen = new Pen(Color.White, Math.Max(1.5f, d / 14f)))
                g.DrawEllipse(pen, r);
        }
    }
}

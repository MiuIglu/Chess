using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;

namespace Chess
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--save-icon")
            {
                Gfx.SaveIcon(args[1]);
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Theme.Load();
            Application.Run(new MainForm());
        }
    }

    // Window colors for dark and light mode (the board itself comes from Theme)
    static class Pal
    {
        public static bool Dark = true;

        static Color P(int r, int g, int b, int lr, int lg, int lb) { return Dark ? Color.FromArgb(r, g, b) : Color.FromArgb(lr, lg, lb); }

        public static Color Background { get { return P(8, 8, 8, 250, 250, 248); } }
        public static Color Panel { get { return P(30, 30, 30, 236, 236, 233); } }
        public static Color Frame { get { return P(45, 45, 45, 140, 140, 136); } }
        public static Color Text { get { return P(255, 255, 255, 25, 25, 25); } }
        public static Color TextSoft { get { return P(225, 220, 212, 50, 50, 48); } }
        public static Color TextDim { get { return P(175, 170, 162, 95, 95, 92); } }
        public static Color TextFaint { get { return P(120, 116, 110, 145, 145, 140); } }
        public static Color ButtonText { get { return P(255, 255, 255, 25, 25, 25); } }

        // buttons
        public static Color Btn { get { return P(58, 58, 60, 212, 212, 208); } }
        public static Color BtnOff { get { return P(30, 30, 32, 234, 234, 232); } }
        public static Color Green { get { return P(22, 76, 40, 160, 216, 160); } }
        public static Color GreenOff { get { return P(16, 32, 22, 218, 236, 218); } }
        public static Color View { get { return P(22, 52, 92, 165, 200, 240); } }
        public static Color ViewOff { get { return P(16, 22, 34, 222, 232, 244); } }
        public static Color Danger { get { return P(140, 50, 44, 242, 172, 162); } }
        public static Color MenuBlue { get { return P(22, 56, 106, 162, 202, 246); } }
        public static Color MenuPurple { get { return P(110, 64, 140, 206, 176, 232); } }
        public static Color MenuPurpleDim { get { return P(84, 52, 110, 222, 202, 240); } }
        public static Color MenuBrown { get { return P(104, 76, 36, 234, 208, 158); } }
        public static Color Locked { get { return P(36, 32, 42, 230, 226, 234); } }
        public static Color LockedText { get { return P(150, 140, 162, 150, 145, 160); } }

        // status line accents (darker in light mode so they stay readable on white)
        public static Color AccentYellow { get { return P(255, 210, 90, 176, 120, 0); } }
        public static Color AccentRed { get { return P(255, 120, 110, 200, 50, 40); } }
        public static Color AccentBlue { get { return P(150, 200, 255, 30, 100, 200); } }
        public static Color AccentGreen { get { return P(140, 220, 120, 40, 140, 50); } }
        public static Color AccentPurple { get { return P(220, 180, 255, 130, 60, 170); } }
        public static Color AccentOrange { get { return P(255, 170, 110, 210, 110, 30); } }
    }

    static class Gfx
    {
        // Square colors of the chosen board theme (see Theme.cs)
        public static Color Light { get { return Theme.Board.Light; } }
        public static Color Dark { get { return Theme.Board.Dark; } }
        public static Color Background { get { return Pal.Background; } }
        public static readonly Color Brilliant = Color.FromArgb(27, 173, 166);
        public static readonly FontFamily PieceFont = PickFont();

        // Round teal "!!" badge used for brilliant moves
        public static void DrawBrilliantBadge(Graphics g, RectangleF r)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            float d = Math.Min(r.Width, r.Height);
            using (Brush shadow = new SolidBrush(Color.FromArgb(90, 0, 0, 0)))
                g.FillEllipse(shadow, r.X + d * 0.04f, r.Y + d * 0.06f, d * 0.94f, d * 0.94f);
            using (Brush b = new SolidBrush(Brilliant))
                g.FillEllipse(b, r.X, r.Y, d * 0.94f, d * 0.94f);
            using (Pen pen = new Pen(Color.White, Math.Max(1.5f, d / 14f)))
                g.DrawEllipse(pen, r.X, r.Y, d * 0.94f, d * 0.94f);
            using (Font f = new Font("Segoe UI", d * 0.5f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString("!!", f, Brushes.White, new RectangleF(r.X, r.Y + d * 0.02f, d * 0.94f, d * 0.94f), sf);
            }
        }

        static FontFamily PickFont()
        {
            string[] wanted = { "Segoe UI Symbol", "Arial Unicode MS", "DejaVu Sans" };
            using (InstalledFontCollection fc = new InstalledFontCollection())
            {
                foreach (string w in wanted)
                    foreach (FontFamily f in fc.Families)
                        if (f.Name == w) return new FontFamily(w);
            }
            return FontFamily.GenericSansSerif;
        }

        // Unicode chess glyphs: king, queen, rook, bishop, knight, pawn
        public const string Solid = "♚♛♜♝♞♟";
        public const string Outline = "♔♕♖♗♘♙";

        internal static GraphicsPath GlyphPath(char ch, RectangleF rect, FillMode mode)
        {
            GraphicsPath gp = new GraphicsPath(mode);
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                gp.AddString(ch.ToString(), PieceFont, 0, rect.Height * 0.80f, rect, sf);
            }
            return gp;
        }

        public static void DrawPiece(Graphics g, sbyte v, RectangleF rect)
        {
            DrawPiece(g, v, rect, false);
        }

        // strongOutline: fill black pieces completely (for small icons)
        public static void DrawPiece(Graphics g, sbyte v, RectangleF rect, bool strongOutline)
        {
            if (v == 0) return;
            // small icons (captured pieces, promotion choice) stay visible even with the "Invisible" set
            bool forceClassic = strongOutline && Theme.Set.Look == PieceLook.Invisible;
            if (Theme.PieceIndex != 0 && !forceClassic) { Theme.DrawStyledPiece(g, v, rect); return; }
            int idx = 6 - Math.Abs((int)v);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (v > 0)
            {
                using (GraphicsPath body = GlyphPath(Solid[idx], rect, FillMode.Winding))
                using (GraphicsPath lines = GlyphPath(Outline[idx], rect, FillMode.Alternate))
                using (Brush w = new SolidBrush(Color.White))
                using (Brush b = new SolidBrush(Color.FromArgb(25, 25, 25)))
                {
                    g.FillPath(w, body);
                    g.FillPath(b, lines);
                }
            }
            else
            {
                if (strongOutline)
                {
                    // Fill each contour separately -> solid dark silhouette, details as grey lines
                    using (GraphicsPath body = GlyphPath(Solid[idx], rect, FillMode.Alternate))
                    using (GraphicsPathIterator iter = new GraphicsPathIterator(body))
                    using (GraphicsPath sub = new GraphicsPath())
                    using (Brush b = new SolidBrush(Color.FromArgb(25, 25, 25)))
                    using (Pen detail = new Pen(Color.FromArgb(150, 150, 150), Math.Max(1f, rect.Height / 40f)))
                    {
                        bool closed;
                        while (iter.NextSubpath(sub, out closed) > 0)
                        {
                            g.FillPath(b, sub);
                            sub.Reset();
                        }
                        g.DrawPath(detail, body);
                    }
                    return;
                }
                using (GraphicsPath body = GlyphPath(Solid[idx], rect, FillMode.Alternate))
                using (Brush b = new SolidBrush(Color.FromArgb(25, 25, 25)))
                using (Pen pen = new Pen(Color.FromArgb(120, 255, 255, 255), Math.Max(1f, rect.Height / 70f)))
                {
                    g.FillPath(b, body);
                    g.DrawPath(pen, body);
                }
            }
        }

        public static Bitmap IconBitmap(int size)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                float r = size * 0.18f;
                using (GraphicsPath bg = new GraphicsPath())
                {
                    float d = r * 2, w = size - 1;
                    bg.AddArc(0, 0, d, d, 180, 90);
                    bg.AddArc(w - d, 0, d, d, 270, 90);
                    bg.AddArc(w - d, w - d, d, d, 0, 90);
                    bg.AddArc(0, w - d, d, d, 90, 90);
                    bg.CloseFigure();
                    using (Brush br = new LinearGradientBrush(new Rectangle(0, 0, size, size), Light, Dark, 45f))
                        g.FillPath(br, bg);
                }
                DrawPiece(g, Rules.N, new RectangleF(0, size * 0.02f, size, size));
            }
            return bmp;
        }

        // Write an .ico file with PNG entries (used as the .exe icon)
        public static void SaveIcon(string path)
        {
            int[] sizes = { 16, 24, 32, 48, 64, 256 };
            List<byte[]> pngs = new List<byte[]>();
            foreach (int s in sizes)
                using (Bitmap b = IconBitmap(s))
                using (MemoryStream ms = new MemoryStream())
                {
                    b.Save(ms, ImageFormat.Png);
                    pngs.Add(ms.ToArray());
                }
            using (BinaryWriter w = new BinaryWriter(File.Create(path)))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    w.Write((byte)0); w.Write((byte)0);
                    w.Write((short)1); w.Write((short)32);
                    w.Write(pngs[i].Length);
                    w.Write(offset);
                    offset += pngs[i].Length;
                }
                foreach (byte[] p in pngs) w.Write(p);
            }
        }
    }

    // Small clickable "!!" badge (top-left corner) that explains brilliant moves
    class BrilliantBadge : Control
    {
        bool hover;

        public BrilliantBadge()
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
            float pad = hover ? 0 : 2;
            Gfx.DrawBrilliantBadge(e.Graphics, new RectangleF(pad, pad, Width - 2 * pad, Height - 2 * pad));
        }
    }

    // Round "design" button (paint brush) to change board and pieces
    class DesignBadge : Control
    {
        bool hover;

        public DesignBadge()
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
            using (Brush b = new SolidBrush(Color.FromArgb(130, 80, 150)))
                g.FillEllipse(b, r);
            using (Pen pen = new Pen(Color.White, Math.Max(1.5f, d / 14f)))
                g.DrawEllipse(pen, r);

            // paint brush, drawn diagonally: wooden handle, metal ferrule, bristles with paint
            Func<float, float, PointF> P = delegate(float x, float y) { return new PointF(r.X + r.Width * x, r.Y + r.Height * y); };
            using (Pen handle = new Pen(Color.FromArgb(235, 190, 120), r.Width * 0.13f))
            {
                handle.StartCap = LineCap.Round; handle.EndCap = LineCap.Flat;
                g.DrawLine(handle, P(0.78f, 0.2f), P(0.53f, 0.45f));
            }
            using (Pen ferrule = new Pen(Color.FromArgb(205, 210, 218), r.Width * 0.16f))
                g.DrawLine(ferrule, P(0.55f, 0.43f), P(0.45f, 0.53f));
            using (GraphicsPath tip = new GraphicsPath())
            {
                tip.AddBezier(P(0.4f, 0.48f), P(0.32f, 0.55f), P(0.24f, 0.7f), P(0.2f, 0.8f));
                tip.AddBezier(P(0.2f, 0.8f), P(0.3f, 0.76f), P(0.45f, 0.68f), P(0.5f, 0.58f));
                tip.CloseFigure();
                using (Brush paint = new SolidBrush(Color.FromArgb(255, 205, 60))) g.FillPath(paint, tip);
            }
            using (Pen stroke = new Pen(Color.FromArgb(255, 205, 60), r.Width * 0.07f))
            {
                stroke.StartCap = LineCap.Round; stroke.EndCap = LineCap.Round;
                g.DrawBezier(stroke, P(0.2f, 0.84f), P(0.35f, 0.9f), P(0.55f, 0.78f), P(0.7f, 0.82f));
            }
        }
    }

    // Round "settings" button (gear)
    class SettingsBadge : Control
    {
        bool hover;

        public SettingsBadge()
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
            using (Brush b = new SolidBrush(Color.FromArgb(96, 104, 118)))
                g.FillEllipse(b, r);
            using (Pen pen = new Pen(Color.White, Math.Max(1.5f, d / 14f)))
                g.DrawEllipse(pen, r);
            // gear: 8 teeth around a ring with a hole
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            float outer = r.Width * 0.34f, inner = r.Width * 0.25f, hole = r.Width * 0.1f;
            using (GraphicsPath gear = new GraphicsPath())
            {
                const int teeth = 8;
                PointF[] pts = new PointF[teeth * 4];
                for (int i = 0; i < teeth; i++)
                {
                    double a = i * 2 * Math.PI / teeth;
                    double w = Math.PI / teeth * 0.55;
                    pts[i * 4] = new PointF(cx + (float)Math.Cos(a - w * 1.25) * inner, cy + (float)Math.Sin(a - w * 1.25) * inner);
                    pts[i * 4 + 1] = new PointF(cx + (float)Math.Cos(a - w * 0.8) * outer, cy + (float)Math.Sin(a - w * 0.8) * outer);
                    pts[i * 4 + 2] = new PointF(cx + (float)Math.Cos(a + w * 0.8) * outer, cy + (float)Math.Sin(a + w * 0.8) * outer);
                    pts[i * 4 + 3] = new PointF(cx + (float)Math.Cos(a + w * 1.25) * inner, cy + (float)Math.Sin(a + w * 1.25) * inner);
                }
                gear.AddPolygon(pts);
                gear.AddEllipse(cx - hole, cy - hole, hole * 2, hole * 2); // hole (alternate fill)
                using (Brush b = new SolidBrush(Color.White)) g.FillPath(b, gear);
            }
        }
    }

    class BoardView : Panel
    {
        public BoardView()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
    }
}

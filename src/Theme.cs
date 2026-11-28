using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

namespace Chess
{
    public enum BoardTexture { None, Wood, Marble, Image }

    public class BoardTheme
    {
        public string Name;
        public Color Light, Dark;
        public BoardTexture Texture;
        public Bitmap Image;   // custom board picture (whole 8x8 board), for BoardTexture.Image
        public BoardTheme(string name, Color light, Color dark, BoardTexture tex)
        { Name = name; Light = light; Dark = dark; Texture = tex; }
    }

    public enum PieceLook { Classic, Flat, Shaded3D, Metal, Glass, Neon, Bold, Glossy, Real3D, Invisible, Custom }

    public class PieceSet
    {
        public string Name;
        public PieceLook Look;
        public Color White1, White2, WhiteLine; // fill (light part, dark part) and line color of the white pieces
        public Color Black1, Black2, BlackLine;
        public Dictionary<sbyte, Bitmap> Images;   // custom piece pictures, for PieceLook.Custom
        public PieceSet(string name, PieceLook look, Color w1, Color w2, Color wl, Color b1, Color b2, Color bl)
        { Name = name; Look = look; White1 = w1; White2 = w2; WhiteLine = wl; Black1 = b1; Black2 = b2; BlackLine = bl; }
    }

    // Board and piece designs. Everything is drawn by the program itself (no image files):
    // colors, gradients, shadows and generated wood/marble textures.
    public static class Theme
    {
        static Color C(int r, int g, int b) { return Color.FromArgb(r, g, b); }

        public static readonly BoardTheme[] BaseBoards =
        {
            new BoardTheme("Brown",  C(240, 217, 181), C(181, 136, 99),  BoardTexture.None),
            new BoardTheme("Green",  C(238, 238, 210), C(118, 150, 86),  BoardTexture.None),
            new BoardTheme("Blue",   C(222, 227, 230), C(140, 162, 173), BoardTexture.None),
            new BoardTheme("Ice",    C(236, 244, 250), C(122, 166, 200), BoardTexture.None),
            new BoardTheme("Gray",   C(222, 222, 222), C(140, 140, 140), BoardTexture.None),
            new BoardTheme("Purple", C(239, 234, 248), C(137, 118, 184), BoardTexture.None),
            new BoardTheme("Pink",   C(252, 232, 236), C(226, 140, 160), BoardTexture.None),
            new BoardTheme("Coral",  C(246, 230, 214), C(201, 106, 82),  BoardTexture.None),
            new BoardTheme("Wood",   C(226, 190, 140), C(150, 98, 56),   BoardTexture.Wood),
            new BoardTheme("Marble", C(232, 232, 228), C(112, 118, 124), BoardTexture.Marble),
            new BoardTheme("Night",  C(108, 114, 126), C(58, 62, 72),    BoardTexture.None),
            new BoardTheme("Sand",   C(250, 240, 210), C(214, 178, 110), BoardTexture.None),

        };

        public static readonly PieceSet[] BasePieces =
        {
            new PieceSet("Classic", PieceLook.Classic, Color.White, Color.White, C(25, 25, 25), C(25, 25, 25), C(25, 25, 25), C(200, 200, 200)),
            new PieceSet("3D", PieceLook.Shaded3D, C(255, 250, 238), C(196, 182, 156), C(70, 58, 44), C(92, 88, 86), C(18, 16, 16), C(170, 165, 160)),
            new PieceSet("3D Gold & Silver", PieceLook.Metal, C(255, 226, 120), C(168, 116, 24), C(96, 62, 10), C(226, 230, 236), C(92, 98, 110), C(40, 44, 52)),
            new PieceSet("Blue & Red", PieceLook.Shaded3D, C(120, 180, 255), C(30, 90, 200), C(10, 30, 80), C(255, 120, 110), C(176, 28, 28), C(70, 8, 8)),
            new PieceSet("Wood", PieceLook.Shaded3D, C(246, 216, 166), C(196, 148, 92), C(92, 58, 24), C(150, 96, 54), C(74, 42, 18), C(232, 196, 150)),
            new PieceSet("Glass", PieceLook.Glass, C(220, 240, 255), C(150, 200, 240), C(40, 80, 120), C(80, 90, 110), C(20, 26, 40), C(170, 200, 230)),
            new PieceSet("Neon", PieceLook.Neon, C(60, 240, 255), C(0, 160, 200), C(200, 255, 255), C(255, 70, 220), C(170, 0, 140), C(255, 200, 250)),
            new PieceSet("Stone", PieceLook.Shaded3D, C(236, 236, 230), C(160, 160, 152), C(60, 60, 58), C(120, 124, 128), C(48, 50, 54), C(200, 204, 208)),
            new PieceSet("Green & Cream", PieceLook.Flat, C(250, 246, 226), C(250, 246, 226), C(40, 60, 30), C(52, 110, 64), C(52, 110, 64), C(220, 240, 200)),
            new PieceSet("Bold", PieceLook.Bold, Color.White, Color.White, C(0, 0, 0), C(0, 0, 0), C(0, 0, 0), C(255, 255, 255)),
            new PieceSet("3D Glossy", PieceLook.Glossy, C(255, 222, 130), C(190, 122, 34), C(110, 66, 10), C(212, 124, 66), C(86, 36, 12), C(50, 20, 6)),
            new PieceSet("3D Real", PieceLook.Real3D, C(236, 178, 66), C(236, 178, 66), C(0, 0, 0), C(140, 78, 34), C(140, 78, 34), C(0, 0, 0)),
            new PieceSet("Invisible", PieceLook.Invisible, Color.White, Color.White, Color.White, Color.Black, Color.Black, Color.Black),

        };

        // Built-in designs followed by your uploaded ones (see CustomArt)
        public static BoardTheme[] Boards = BaseBoards;
        public static PieceSet[] Pieces = BasePieces;

        public static int BoardIndex, PieceIndex;

        // General settings (gear button)
        public static bool SoundCheck = true, SoundCapture = true, HighlightLastMove = true, ShowInvisibleInfo = true;
        // Evaluation bar, switched on or off separately for each mode
        public static readonly string[] EvalModes = { "Friend", "Computer", "Openings", "Trainer", "Middlegame", "Endgame" };
        static readonly HashSet<string> evalBarOn = new HashSet<string>();
        public static bool EvalBar(string mode) { return mode != null && evalBarOn.Contains(mode); }
        public static void SetEvalBar(string mode, bool on) { if (on) evalBarOn.Add(mode); else evalBarOn.Remove(mode); }
        public static BoardTheme Board { get { BoardTheme b = Boards[BoardIndex]; return b.Texture == BoardTexture.Image && b.Image == null ? Boards[0] : b; } }
        public static PieceSet Set { get { PieceSet s = Pieces[PieceIndex]; return s.Look == PieceLook.Custom && s.Images == null ? Pieces[0] : s; } }

        // ---------- Saving the choice (%APPDATA%\Chess\settings.txt) ----------

        static string FilePath
        {
            get
            {
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Chess");
                Directory.CreateDirectory(d);
                return Path.Combine(d, "settings.txt");
            }
        }

        public static void Load()
        {
            CustomArt.Load();
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (string line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    string[] kv = line.Split(new[] { ':' }, 2);
                    if (kv.Length != 2) continue;
                    string k = kv[0].Trim(), v = kv[1].Trim();
                    if (k == "Board") BoardIndex = Find(Boards, v, BoardIndex);
                    if (k == "Pieces") PieceIndex = Find(Pieces, v, PieceIndex);
                    if (k == "SoundCheck") SoundCheck = v != "off";
                    if (k == "SoundCapture") SoundCapture = v != "off";
                    if (k == "HighlightLastMove") HighlightLastMove = v != "off";
                    if (k == "Mode") Pal.Dark = v != "light";
                    if (k == "InvisibleInfo") ShowInvisibleInfo = v != "off";
                    if (k.StartsWith("EvalBar ")) SetEvalBar(k.Substring(8), v == "on");
                    if (k == "BackgroundColor") Pal.CustomBackground = Pal.FromText(v);
                    if (k == "ColorGreen") Pal.CustomGreen = Pal.FromText(v);
                    if (k == "ColorBlue") Pal.CustomBlue = Pal.FromText(v);
                    if (k == "ColorPurple") Pal.CustomPurple = Pal.FromText(v);
                    if (k == "ColorBrown") Pal.CustomBrown = Pal.FromText(v);
                    if (k == "ColorGray") Pal.CustomGray = Pal.FromText(v);
                }
            }
            catch { }
            if (Set.Look == PieceLook.Real3D) Render3D.Warmup(Set.White1, Set.Black1);
        }

        static int Find(BoardTheme[] list, string name, int def)
        { if (name == "Custom") name = "Custom 1"; // first version had a single upload
            for (int i = 0; i < list.Length; i++) if (list[i].Name == name) return i;
            return def;
        }

        static int Find(PieceSet[] list, string name, int def)
        { if (name == "Custom") name = "Custom 1"; // first version had a single upload
            for (int i = 0; i < list.Length; i++) if (list[i].Name == name) return i;
            return def;
        }

        public static void Save()
        {
            try
            {
                StringBuilder evalBars = new StringBuilder();
                foreach (string m in EvalModes) evalBars.Append("EvalBar " + m + ": " + (EvalBar(m) ? "on" : "off") + "\r\n");
                File.WriteAllText(FilePath, evalBars.ToString() +
                    "Board: " + Board.Name + "\r\nPieces: " + Set.Name +
                    "\r\nSoundCheck: " + (SoundCheck ? "on" : "off") +
                    "\r\nSoundCapture: " + (SoundCapture ? "on" : "off") +
                    "\r\nHighlightLastMove: " + (HighlightLastMove ? "on" : "off") +
                    "\r\nMode: " + (Pal.Dark ? "dark" : "light") +
                    "\r\nInvisibleInfo: " + (ShowInvisibleInfo ? "on" : "off") +
                    "\r\nBackgroundColor: " + Pal.ToText(Pal.CustomBackground) +
                    "\r\nColorGreen: " + Pal.ToText(Pal.CustomGreen) +
                    "\r\nColorBlue: " + Pal.ToText(Pal.CustomBlue) +
                    "\r\nColorPurple: " + Pal.ToText(Pal.CustomPurple) +
                    "\r\nColorBrown: " + Pal.ToText(Pal.CustomBrown) +
                    "\r\nColorGray: " + Pal.ToText(Pal.CustomGray) + "\r\n", Encoding.UTF8);
            }
            catch { }
        }

        // ---------- Board squares ----------

        static readonly Dictionary<string, TextureBrush> textures = new Dictionary<string, TextureBrush>();

        public static void FillSquare(Graphics g, RectangleF r, bool light)
        {
            FillSquare(g, r, light, Board);
        }

        public static void FillSquare(Graphics g, RectangleF r, bool light, BoardTheme t)
        {
            if (t.Texture == BoardTexture.Image)
            {
                if (t.Image == null) { using (Brush b = new SolidBrush(light ? t.Light : t.Dark)) g.FillRectangle(b, r); return; }
                // light square = a8 (top-left), dark square = b8 of the uploaded board
                int cw = t.Image.Width / 8, ch = t.Image.Height / 8;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(t.Image, r, new RectangleF(light ? 0 : cw, 0, cw, ch), GraphicsUnit.Pixel);
                if (CustomArt.IsPicture(t)) CustomArt.SquareOverlay(g, r, light);
                return;
            }
            if (t.Texture == BoardTexture.None)
            {
                using (Brush b = new SolidBrush(light ? t.Light : t.Dark)) g.FillRectangle(b, r);
                return;
            }
            string key = t.Name + (light ? "L" : "D");
            TextureBrush tb;
            if (!textures.TryGetValue(key, out tb))
            {
                tb = new TextureBrush(MakeTexture(t.Texture, light ? t.Light : t.Dark, key.GetHashCode()), WrapMode.Tile);
                textures[key] = tb;
            }
            // shift the texture per square so neighbouring squares don't look identical
            tb.ResetTransform();
            tb.TranslateTransform(r.X * 0.7f + r.Y * 1.3f, r.Y * 0.9f);
            g.FillRectangle(tb, r);
        }

        // Smooth random noise for the textures
        static float[,] NoiseGrid(int n, Random rnd)
        {
            float[,] a = new float[n + 1, n + 1];
            for (int i = 0; i <= n; i++) for (int j = 0; j <= n; j++) a[i, j] = (float)rnd.NextDouble();
            for (int i = 0; i <= n; i++) { a[i, n] = a[i, 0]; a[n, i] = a[0, i]; } // tileable
            return a;
        }

        static float Noise(float[,] grid, int n, float x, float y)
        {
            int x0 = (int)Math.Floor(x) % n, y0 = (int)Math.Floor(y) % n;
            if (x0 < 0) x0 += n; if (y0 < 0) y0 += n;
            float fx = x - (float)Math.Floor(x), fy = y - (float)Math.Floor(y);
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            float a = grid[x0, y0], b = grid[x0 + 1, y0], c = grid[x0, y0 + 1], d = grid[x0 + 1, y0 + 1];
            return (a + (b - a) * fx) + ((c + (d - c) * fx) - (a + (b - a) * fx)) * fy;
        }

        static Bitmap MakeTexture(BoardTexture kind, Color baseColor, int seed)
        {
            const int S = 256, N = 8;
            Random rnd = new Random(seed);
            float[,] g1 = NoiseGrid(N, rnd), g2 = NoiseGrid(N * 2, rnd), g3 = NoiseGrid(4, rnd);
            Bitmap bmp = new Bitmap(S, S, PixelFormat.Format32bppArgb);
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, S, S), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            int[] px = new int[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = x / (float)S, v = y / (float)S;
                    float turb = Noise(g1, N, u * N, v * N) * 0.65f + Noise(g2, N * 2, u * N * 2, v * N * 2) * 0.35f;
                    float shade;
                    if (kind == BoardTexture.Wood)
                    {
                        // straight grain lines along x, gently bent by low-frequency noise
                        float bend = Noise(g3, 4, u * 4, v * 4);
                        float ring = (float)Math.Sin((v * 12 + bend * 1.3f) * Math.PI * 2);
                        float fine = Noise(g2, N * 2, u * N * 2, v * N * 2);
                        shade = 0.92f + ring * 0.055f + (fine - 0.5f) * 0.05f + (float)(rnd.NextDouble() - 0.5) * 0.025f;
                    }
                    else
                    {
                        // soft cloudy stone with thin dark veins
                        float vein = (float)Math.Abs(Math.Sin((u * 2 + v + turb * 1.6f) * Math.PI));
                        shade = 0.97f + (turb - 0.5f) * 0.1f - 0.16f * (float)Math.Exp(-(vein * vein) / 0.0025f);
                    }
                    int r = Clamp(baseColor.R * shade), gg = Clamp(baseColor.G * shade), b = Clamp(baseColor.B * shade);
                    px[y * S + x] = (255 << 24) | (r << 16) | (gg << 8) | b;
                }
            System.Runtime.InteropServices.Marshal.Copy(px, 0, data.Scan0, px.Length);
            bmp.UnlockBits(data);
            return bmp;
        }

        static int Clamp(float v) { return Math.Max(0, Math.Min(255, (int)v)); }

        // ---------- Pieces ----------

        public static void DrawStyledPiece(Graphics g, sbyte v, RectangleF rect)
        {
            DrawStyledPiece(g, v, rect, Set);
        }

        // Draws a piece in the given set. The silhouette is filled (with gradients/shine for 3D looks),
        // then the outline glyph adds the contour and inner detail lines.
        public static void DrawStyledPiece(Graphics g, sbyte v, RectangleF rect, PieceSet s)
        {
            if (v == 0 || s.Look == PieceLook.Invisible) return; // invisible pieces: nothing on the board
            if (s.Look == PieceLook.Custom) { CustomArt.DrawPiece(g, v, rect, s); return; }
            if (s.Look == PieceLook.Real3D) { Render3D.Draw(g, v, rect, s.White1, s.Black1); return; }
            if (s.Look == PieceLook.Classic)
            {
                int saved = PieceIndex;
                PieceIndex = 0;
                Gfx.DrawPiece(g, v, rect);
                PieceIndex = saved;
                return;
            }
            bool white = v > 0;
            int idx = 6 - Math.Abs((int)v);
            Color c1 = white ? s.White1 : s.Black1, c2 = white ? s.White2 : s.Black2, line = white ? s.WhiteLine : s.BlackLine;
            float h = rect.Height;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (GraphicsPath solid = Gfx.GlyphPath(Gfx.Solid[idx], rect, FillMode.Alternate))
            using (GraphicsPath lines = Gfx.GlyphPath(Gfx.Outline[idx], rect, FillMode.Alternate))
            using (Region body = Silhouette(solid))
            {
                RectangleF bounds = solid.GetBounds();
                if (bounds.Width <= 0) return;

                // drop shadow for the 3D looks
                if (s.Look == PieceLook.Shaded3D || s.Look == PieceLook.Metal || s.Look == PieceLook.Glass)
                {
                    using (Region shadow = body.Clone())
                    using (Brush sb = new SolidBrush(Color.FromArgb(s.Look == PieceLook.Glass ? 45 : 70, 0, 0, 0)))
                    {
                        shadow.Translate(h * 0.035f, h * 0.05f);
                        g.FillRegion(sb, shadow);
                    }
                }

                // glossy 3D: soft round shadow on the "floor" below the piece
                if (s.Look == PieceLook.Glossy)
                {
                    RectangleF floor = new RectangleF(bounds.X - bounds.Width * 0.02f, bounds.Bottom - h * 0.05f,
                                                      bounds.Width * 1.08f, h * 0.11f);
                    using (GraphicsPath e = new GraphicsPath())
                    {
                        e.AddEllipse(floor);
                        using (PathGradientBrush pg = new PathGradientBrush(e))
                        {
                            pg.CenterColor = Color.FromArgb(110, 0, 0, 0);
                            pg.SurroundColors = new[] { Color.FromArgb(0, 0, 0, 0) };
                            g.FillPath(pg, e);
                        }
                    }
                }

                switch (s.Look)
                {
                    case PieceLook.Glossy:
                        // round, turned-wood look: dark at both sides, bright band left of the middle
                        using (LinearGradientBrush b = new LinearGradientBrush(Grow(bounds), c1, c2, 0f))
                        {
                            ColorBlend cb = new ColorBlend();
                            cb.Colors = new[] { Darken(c2, 0.25f), c2, c1, Lighten(c1, 0.55f), c1, c2, Darken(c2, 0.35f) };
                            cb.Positions = new[] { 0f, 0.12f, 0.3f, 0.4f, 0.55f, 0.82f, 1f };
                            b.InterpolationColors = cb;
                            g.FillRegion(b, body);
                        }
                        // darker towards the base, lighter at the top
                        using (LinearGradientBrush b = new LinearGradientBrush(Grow(bounds), Color.FromArgb(25, 255, 255, 255), Color.FromArgb(110, 0, 0, 0), 90f))
                            g.FillRegion(b, body);
                        Shine(g, body, bounds, 170);
                        // thin bright rim on the right edge
                        using (Region rim = body.Clone())
                        using (Region inner = body.Clone())
                        using (Brush rb = new SolidBrush(Color.FromArgb(70, 255, 255, 255)))
                        {
                            inner.Translate(-h * 0.02f, 0);
                            rim.Exclude(inner);
                            g.FillRegion(rb, rim);
                        }
                        break;

                    case PieceLook.Flat:
                    case PieceLook.Bold:
                        using (Brush b = new SolidBrush(c1)) g.FillRegion(b, body);
                        break;

                    case PieceLook.Shaded3D:
                        // light from the upper left, darker towards the bottom right
                        using (LinearGradientBrush b = new LinearGradientBrush(Grow(bounds), c1, c2, 65f))
                            g.FillRegion(b, body);
                        Shine(g, body, bounds, 150);
                        break;

                    case PieceLook.Metal:
                        using (LinearGradientBrush b = new LinearGradientBrush(Grow(bounds), c1, c2, 0f))
                        {
                            ColorBlend cb = new ColorBlend();
                            cb.Colors = new[] { c2, c1, Lighten(c1, 0.6f), c1, c2, Lighten(c2, 0.2f) };
                            cb.Positions = new[] { 0f, 0.25f, 0.42f, 0.6f, 0.85f, 1f };
                            b.InterpolationColors = cb;
                            g.FillRegion(b, body);
                        }
                        Shine(g, body, bounds, 110);
                        break;

                    case PieceLook.Glass:
                        using (LinearGradientBrush b = new LinearGradientBrush(Grow(bounds), Color.FromArgb(170, c1), Color.FromArgb(215, c2), 80f))
                            g.FillRegion(b, body);
                        Shine(g, body, bounds, 200);
                        break;

                    case PieceLook.Neon:
                        using (Brush b = new SolidBrush(Color.FromArgb(235, 18, 16, 28))) g.FillRegion(b, body);
                        // glow: wide transparent strokes, then a bright thin one
                        for (int i = 3; i >= 1; i--)
                            using (Pen p = new Pen(Color.FromArgb(40 + (3 - i) * 30, c1), h * 0.025f * i))
                            {
                                p.LineJoin = LineJoin.Round;
                                g.DrawPath(p, lines);
                            }
                        break;
                }

                // contour and inner detail lines
                if (s.Look == PieceLook.Neon)
                {
                    using (Brush b = new SolidBrush(line)) g.FillPath(b, lines);
                }
                else
                {
                    int alpha = s.Look == PieceLook.Flat || s.Look == PieceLook.Bold ? 255 : s.Look == PieceLook.Glossy ? 150 : 215;
                    using (Brush b = new SolidBrush(Color.FromArgb(alpha, line))) g.FillPath(b, lines);
                    if (s.Look == PieceLook.Bold)
                        using (Pen p = new Pen(line, Math.Max(1.2f, h * 0.022f))) { p.LineJoin = LineJoin.Round; g.DrawPath(p, lines); }
                }
            }
        }

        static RectangleF Grow(RectangleF r) { r.Inflate(1, 1); return r; }

        static Color Darken(Color c, float t)
        {
            return Color.FromArgb(c.A, (int)(c.R * (1 - t)), (int)(c.G * (1 - t)), (int)(c.B * (1 - t)));
        }

        static Color Lighten(Color c, float t)
        {
            return Color.FromArgb(c.A, (int)(c.R + (255 - c.R) * t), (int)(c.G + (255 - c.G) * t), (int)(c.B + (255 - c.B) * t));
        }

        // Region covering the whole piece (holes of the glyph filled in)
        static Region Silhouette(GraphicsPath solid)
        {
            Region r = new Region();
            r.MakeEmpty();
            using (GraphicsPathIterator it = new GraphicsPathIterator(solid))
            using (GraphicsPath sub = new GraphicsPath())
            {
                bool closed;
                while (it.NextSubpath(sub, out closed) > 0)
                {
                    using (GraphicsPath one = (GraphicsPath)sub.Clone()) r.Union(one);
                    sub.Reset();
                }
            }
            return r;
        }

        // Soft highlight in the upper left, clipped to the piece
        static void Shine(Graphics g, Region body, RectangleF b, int alpha)
        {
            Region old = g.Clip;
            g.SetClip(body, CombineMode.Intersect);
            using (GraphicsPath e = new GraphicsPath())
            {
                RectangleF hl = new RectangleF(b.X - b.Width * 0.15f, b.Y - b.Height * 0.2f, b.Width * 0.85f, b.Height * 0.7f);
                e.AddEllipse(hl);
                using (PathGradientBrush pg = new PathGradientBrush(e))
                {
                    pg.CenterPoint = new PointF(hl.X + hl.Width * 0.45f, hl.Y + hl.Height * 0.45f);
                    pg.CenterColor = Color.FromArgb(alpha, 255, 255, 255);
                    pg.SurroundColors = new[] { Color.FromArgb(0, 255, 255, 255) };
                    g.FillPath(pg, e);
                }
            }
            g.Clip = old;
        }
    }
}

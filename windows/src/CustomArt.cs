using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace Chess
{
    // Your own boards and piece sets from image files, stored in %APPDATA%\Chess\custom.
    //   Board:  one picture of the whole 8x8 board (PNG, JPG or BMP), a8 = light square top-left
    //           → custom\boards\<n>.png
    //   Pieces: 12 PNG pictures with transparent background, named wK wQ wR wB wN wP bK bQ bR bB bN bP
    //           (also accepted: white_king.png, black-pawn.png …)  → custom\pieces\<n>\wK.png …
    // Every upload becomes its own design ("Custom 1", "Custom 2", …) and can be deleted again.
    public static class CustomArt
    {
        public const string BoardFormats = "Images (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp";
        public const string PieceFormats = "PNG images (*.png)|*.png";
        public const string Prefix = "Custom ";
        static readonly string[] Codes = { "", "P", "N", "B", "R", "Q", "K" };
        static readonly string[] Names = { "", "pawn", "knight", "bishop", "rook", "queen", "king" };

        static readonly List<BoardTheme> boards = new List<BoardTheme>();
        static readonly List<PieceSet> pieceSets = new List<PieceSet>();

        static string Dir
        {
            get
            {
                string d = Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Chess"), "custom");
                Directory.CreateDirectory(d);
                return d;
            }
        }
        static string BoardDir { get { string d = Path.Combine(Dir, "boards"); Directory.CreateDirectory(d); return d; } }
        static string PieceDir { get { string d = Path.Combine(Dir, "pieces"); Directory.CreateDirectory(d); return d; } }

        public static bool IsCustom(BoardTheme b) { return b.Texture == BoardTexture.Image; }
        public static bool IsCustom(PieceSet s) { return s.Look == PieceLook.Custom; }
        static int Number(string name) { int n; return name.StartsWith(Prefix) && int.TryParse(name.Substring(Prefix.Length), out n) ? n : 0; }

        // Reads an image without keeping the file locked
        static Bitmap LoadImage(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            using (MemoryStream ms = new MemoryStream(bytes))
            using (Image img = Image.FromStream(ms))
                return new Bitmap(img);
        }

        static void Publish()
        {
            List<BoardTheme> b = new List<BoardTheme>(Theme.BaseBoards); b.AddRange(boards);
            List<PieceSet> p = new List<PieceSet>(Theme.BasePieces); p.AddRange(pieceSets);
            Theme.Boards = b.ToArray();
            Theme.Pieces = p.ToArray();
        }

        public static void Load()
        {
            boards.Clear(); pieceSets.Clear();
            try
            {
                // files from the first version (one board / one set) become design no. 1
                string oldBoard = Path.Combine(Dir, "board.png");
                if (File.Exists(oldBoard) && !File.Exists(Path.Combine(BoardDir, "1.png"))) File.Move(oldBoard, Path.Combine(BoardDir, "1.png"));
                string[] oldPieces = Directory.GetFiles(PieceDir, "*.png");
                if (oldPieces.Length > 0)
                {
                    string d1 = Path.Combine(PieceDir, "1");
                    Directory.CreateDirectory(d1);
                    foreach (string f in oldPieces) File.Move(f, Path.Combine(d1, Path.GetFileName(f)));
                }
            }
            catch { }
            try
            {
                List<string> files = new List<string>(Directory.GetFiles(BoardDir, "*.png"));
                files.Sort(delegate(string a, string b) { return FileNumber(a).CompareTo(FileNumber(b)); });
                foreach (string f in files)
                {
                    int n = FileNumber(f);
                    if (n <= 0) continue;
                    try { boards.Add(MakeBoard(n, LoadImage(f))); } catch { }
                }
            }
            catch { }
            try
            {
                List<string> dirs = new List<string>(Directory.GetDirectories(PieceDir));
                dirs.Sort(delegate(string a, string b) { return FileNumber(a).CompareTo(FileNumber(b)); });
                foreach (string d in dirs)
                {
                    int n = FileNumber(d);
                    if (n <= 0) continue;
                    Dictionary<sbyte, Bitmap> imgs = new Dictionary<sbyte, Bitmap>();
                    for (int t = 1; t <= 6; t++)
                        foreach (bool white in new[] { true, false })
                        {
                            string f = Path.Combine(d, (white ? "w" : "b") + Codes[t] + ".png");
                            if (File.Exists(f)) try { imgs[(sbyte)(white ? t : -t)] = LoadImage(f); } catch { }
                        }
                    if (imgs.Count == 12) pieceSets.Add(MakePieces(n, imgs));
                }
            }
            catch { }
            Publish();
        }

        static int FileNumber(string path) { int n; return int.TryParse(Path.GetFileNameWithoutExtension(path), out n) ? n : 0; }

        static BoardTheme MakeBoard(int n, Bitmap img)
        {
            // average colors of a8 / b8, used for the coordinates
            Color light = Average(img, new Rectangle(0, 0, img.Width / 8, img.Height / 8));
            Color dark = Average(img, new Rectangle(img.Width / 8, 0, img.Width / 8, img.Height / 8));
            BoardTheme b = new BoardTheme(Prefix + n, light, dark, BoardTexture.Image);
            b.Image = img;
            return b;
        }

        static PieceSet MakePieces(int n, Dictionary<sbyte, Bitmap> imgs)
        {
            PieceSet s = new PieceSet(Prefix + n, PieceLook.Custom, Color.White, Color.White, Color.Black, Color.Black, Color.Black, Color.White);
            s.Images = imgs;
            return s;
        }

        static int NextBoardNumber() { int m = 0; foreach (BoardTheme b in boards) m = Math.Max(m, Number(b.Name)); return m + 1; }
        static int NextPieceNumber() { int m = 0; foreach (PieceSet s in pieceSets) m = Math.Max(m, Number(s.Name)); return m + 1; }

        static Color Average(Bitmap img, Rectangle r)
        {
            long rr = 0, gg = 0, bb = 0, n = 0;
            int step = Math.Max(1, r.Width / 12);
            for (int y = r.Top; y < r.Bottom; y += step)
                for (int x = r.Left; x < r.Right; x += step)
                {
                    Color c = img.GetPixel(x, y);
                    rr += c.R; gg += c.G; bb += c.B; n++;
                }
            return n == 0 ? Color.Gray : Color.FromArgb((int)(rr / n), (int)(gg / n), (int)(bb / n));
        }

        // Adds a board; returns null on success (added = the new design), otherwise a message for the player
        public static string ImportBoard(string path, out BoardTheme added)
        {
            added = null;
            Bitmap img;
            try { img = LoadImage(path); }
            catch { return "This file could not be read as an image.\nPlease use a PNG, JPG or BMP file."; }
            if (img.Width < 64 || img.Height < 64)
                return "The picture is too small (" + img.Width + " × " + img.Height + "). It should be at least 64 × 64 pixels, better 512 × 512 or more.";
            double ratio = (double)img.Width / img.Height;
            if (ratio < 0.9 || ratio > 1.1)
            {
                // not square: use the square in the middle of the picture
                int s = Math.Min(img.Width, img.Height);
                Bitmap sq = img.Clone(new Rectangle((img.Width - s) / 2, (img.Height - s) / 2, s, s), img.PixelFormat);
                img.Dispose();
                img = sq;
            }
            int n = NextBoardNumber();
            try { img.Save(Path.Combine(BoardDir, n + ".png"), ImageFormat.Png); }
            catch (Exception ex) { return "Could not save the board: " + ex.Message; }
            added = MakeBoard(n, img);
            boards.Add(added);
            Publish();
            return null;
        }

        // Which piece a file name stands for (0 = none): "wK", "bp", "white_king", "Black-Pawn" …
        public static sbyte PieceFromName(string path)
        {
            string n = Path.GetFileNameWithoutExtension(path).ToLowerInvariant().Trim();
            if (n.Length == 2 && (n[0] == 'w' || n[0] == 'b'))
            {
                int t = "?pnbrqk".IndexOf(n[1]);
                if (t > 0) return (sbyte)(n[0] == 'w' ? t : -t);
            }
            bool white = n.Contains("white"), black = n.Contains("black");
            if (white == black) return 0;
            for (int t = 1; t <= 6; t++)
                if (n.Contains(Names[t])) return (sbyte)(white ? t : -t);
            return 0;
        }

        public static string ImportPieces(string[] paths, out PieceSet added)
        {
            added = null;
            Dictionary<sbyte, Bitmap> imgs = new Dictionary<sbyte, Bitmap>();
            foreach (string p in paths)
            {
                sbyte v = PieceFromName(p);
                if (v == 0) continue;
                try { imgs[v] = LoadImage(p); }
                catch { return "\"" + Path.GetFileName(p) + "\" could not be read as a PNG image."; }
            }
            List<string> missing = new List<string>();
            for (int t = 6; t >= 1; t--)
                foreach (bool white in new[] { true, false })
                    if (!imgs.ContainsKey((sbyte)(white ? t : -t))) missing.Add((white ? "w" : "b") + Codes[t] + ".png");
            if (missing.Count > 0)
                return "Please select all 12 piece pictures at once (hold Ctrl).\n\nMissing: " + string.Join(", ", missing.ToArray()) +
                       "\n\nThe files must be named wK, wQ, wR, wB, wN, wP, bK, bQ, bR, bB, bN, bP (.png) – " +
                       "or like white_king.png, black_pawn.png.";
            int n = NextPieceNumber();
            try
            {
                string d = Path.Combine(PieceDir, n.ToString());
                Directory.CreateDirectory(d);
                foreach (KeyValuePair<sbyte, Bitmap> e in imgs)
                    e.Value.Save(Path.Combine(d, (e.Key > 0 ? "w" : "b") + Codes[Math.Abs((int)e.Key)] + ".png"), ImageFormat.Png);
            }
            catch (Exception ex) { return "Could not save the pieces: " + ex.Message; }
            added = MakePieces(n, imgs);
            pieceSets.Add(added);
            Publish();
            return null;
        }

        // Deletes an uploaded design (its files too). The current choice stays the same if it still exists.
        public static void Delete(BoardTheme b)
        {
            string current = Theme.Board.Name;
            try { File.Delete(Path.Combine(BoardDir, Number(b.Name) + ".png")); } catch { }
            boards.Remove(b);
            Publish();
            Theme.BoardIndex = Math.Max(0, IndexOf(Theme.Boards, current));
        }

        public static void Delete(PieceSet s)
        {
            string current = Theme.Set.Name;
            try { Directory.Delete(Path.Combine(PieceDir, Number(s.Name).ToString()), true); } catch { }
            pieceSets.Remove(s);
            Publish();
            Theme.PieceIndex = Math.Max(0, IndexOf(Theme.Pieces, current));
        }

        static int IndexOf(BoardTheme[] list, string name) { for (int i = 0; i < list.Length; i++) if (list[i].Name == name) return i; return -1; }
        static int IndexOf(PieceSet[] list, string name) { for (int i = 0; i < list.Length; i++) if (list[i].Name == name) return i; return -1; }

        public static void DrawPiece(Graphics g, sbyte v, RectangleF rect, PieceSet s)
        {
            Bitmap img;
            if (s.Images == null || !s.Images.TryGetValue(v, out img)) return;
            // keep the aspect ratio, centered in the square
            float scale = Math.Min(rect.Width / img.Width, rect.Height / img.Height);
            float w = img.Width * scale, h = img.Height * scale;
            InterpolationMode old = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(img, rect.X + (rect.Width - w) / 2, rect.Y + (rect.Height - h) / 2, w, h);
            g.InterpolationMode = old;
        }

        // Main board: with a custom board picture each square shows its own part of the picture
        public static void FillBoardSquare(Graphics g, Rectangle rc, bool light, int screenRow, int screenCol)
        {
            BoardTheme b = Theme.Board;
            if (b.Texture != BoardTexture.Image || b.Image == null) { Theme.FillSquare(g, rc, light); return; }
            float cw = b.Image.Width / 8f, ch = b.Image.Height / 8f;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(b.Image, rc, new RectangleF(screenCol * cw, screenRow * ch, cw, ch), GraphicsUnit.Pixel);
            g.PixelOffsetMode = PixelOffsetMode.Default;
            if (IsPicture(b)) SquareOverlay(g, rc, light);
        }

        // An uploaded picture that is not a chessboard itself (a8 and b8 look alike):
        // the squares are laid over it half see-through, so the pattern stays visible.
        public static bool IsPicture(BoardTheme b)
        {
            return b.Texture == BoardTexture.Image && Math.Abs(Pal.Luminance(b.Light) - Pal.Luminance(b.Dark)) < 0.12f;
        }

        public static void SquareOverlay(Graphics g, RectangleF rc, bool light)
        {
            using (Brush br = new SolidBrush(light ? Color.FromArgb(70, 255, 255, 255) : Color.FromArgb(110, 30, 30, 40)))
                g.FillRectangle(br, rc);
        }
    }
}

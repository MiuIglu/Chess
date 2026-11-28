using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace Chess
{
    // Round button with a knight (top-right corner): opens "Learn Chess"
    class LearnBadge : Control
    {
        bool hover;

        public LearnBadge()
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
            using (Brush b = new SolidBrush(Color.FromArgb(214, 128, 30)))
                g.FillEllipse(b, r);
            using (Pen pen = new Pen(Color.White, Math.Max(1.5f, d / 14f)))
                g.DrawEllipse(pen, r);
            RectangleF pr = new RectangleF(r.X + r.Width * 0.12f, r.Y + r.Height * 0.12f, r.Width * 0.76f, r.Height * 0.76f);
            using (GraphicsPath knight = Gfx.GlyphPath(Gfx.Solid[4], pr, FillMode.Winding))
            using (Brush w = new SolidBrush(Color.White))
                g.FillPath(w, knight);
        }
    }

    // Exercise generators for "Learn Chess". Every exercise is random, but always checked to be solvable.
    static class LearnPuzzles
    {
        static readonly int[] KnightD = { -2, -1, -2, 1, -1, -2, -1, 2, 1, -2, 1, 2, 2, -1, 2, 1 };
        static readonly int[] AllD = { -1, -1, -1, 0, -1, 1, 0, -1, 0, 1, 1, -1, 1, 0, 1, 1 };
        static readonly int[] DiagD = { -1, -1, -1, 1, 1, -1, 1, 1 };
        static readonly int[] OrthD = { -1, 0, 1, 0, 0, -1, 0, 1 };

        // Squares the white piece on sq can go to (empty or black piece). No kings, no check – just movement.
        public static List<int> PieceTargets(sbyte[] b, int sq)
        {
            List<int> res = new List<int>();
            int t = Math.Abs((int)b[sq]), r = sq / 8, c = sq % 8;
            if (t == Rules.P)
            {
                if (r > 0 && b[sq - 8] == 0)
                {
                    res.Add(sq - 8);
                    if (r == 6 && b[sq - 16] == 0) res.Add(sq - 16);
                }
                for (int dc = -1; dc <= 1; dc += 2)
                {
                    int cc = c + dc;
                    if (r > 0 && cc >= 0 && cc < 8 && b[(r - 1) * 8 + cc] < 0) res.Add((r - 1) * 8 + cc);
                }
                return res;
            }
            int[] d = t == Rules.N ? KnightD : t == Rules.B ? DiagD : t == Rules.R ? OrthD : AllD;
            bool slide = t == Rules.B || t == Rules.R || t == Rules.Q;
            for (int i = 0; i < d.Length; i += 2)
            {
                int rr = r + d[i], cc = c + d[i + 1];
                while (rr >= 0 && rr < 8 && cc >= 0 && cc < 8)
                {
                    int s = rr * 8 + cc;
                    if (b[s] > 0) break;
                    res.Add(s);
                    if (b[s] < 0 || !slide) break;
                    rr += d[i]; cc += d[i + 1];
                }
            }
            return res;
        }

        // Can the piece on sq capture all black pieces, capturing with every move?
        public static bool CanClear(sbyte[] b, int sq)
        {
            bool any = false;
            foreach (sbyte v in b) if (v < 0) { any = true; break; }
            if (!any) return true;
            foreach (int t in PieceTargets(b, sq))
            {
                if (b[t] >= 0) continue;
                sbyte[] n = (sbyte[])b.Clone();
                n[t] = n[sq]; n[sq] = 0;
                if (CanClear(n, t)) return true;
            }
            return false;
        }

        // A white piece and some black pieces; every black piece can be captured in a chain of captures
        public static Position CapturePuzzle(sbyte type, Random rng)
        {
            sbyte[] kinds = { Rules.P, Rules.N, Rules.B, Rules.R, Rules.Q };
            for (int attempt = 0; attempt < 5000; attempt++)
            {
                int n = type == Rules.P ? rng.Next(3, 6) : type == Rules.K ? rng.Next(5, 9) : rng.Next(4, 8);
                int start = type == Rules.P ? 48 + rng.Next(8) : rng.Next(64);
                List<int> chain = new List<int>();
                int cur = start;
                for (int i = 0; i < n; i++)
                {
                    List<int> cand = new List<int>();
                    if (type == Rules.P)
                    {
                        int r = cur / 8, c = cur % 8;
                        if (r - 1 >= 1)
                            for (int dc = -1; dc <= 1; dc += 2)
                                if (c + dc >= 0 && c + dc < 8) cand.Add((r - 1) * 8 + c + dc);
                    }
                    else
                    {
                        sbyte[] e = new sbyte[64];
                        e[cur] = type;
                        cand = PieceTargets(e, cur);
                    }
                    cand.RemoveAll(s => s == start || chain.Contains(s));
                    if (cand.Count == 0) break;
                    cur = cand[rng.Next(cand.Count)];
                    chain.Add(cur);
                }
                if (chain.Count < n) continue;
                sbyte[] b = new sbyte[64];
                b[start] = type;
                foreach (int s in chain)
                {
                    sbyte k = kinds[rng.Next(kinds.Length)];
                    if (k == Rules.P && (s / 8 == 0 || s / 8 == 7)) k = Rules.N;
                    b[s] = (sbyte)(-k);
                }
                if (!CanClear(b, start)) continue;
                Position p = new Position();
                p.B = b;
                return p;
            }
            Position fallback = new Position();
            fallback.B[36] = type; fallback.B[28] = -Rules.P;
            return fallback;
        }

        public static string MirrorFen(string fen)
        {
            string[] parts = fen.Split(' ');
            string[] ranks = parts[0].Split('/');
            for (int i = 0; i < ranks.Length; i++)
            {
                char[] a = ranks[i].ToCharArray();
                Array.Reverse(a);
                ranks[i] = new string(a);
            }
            parts[0] = string.Join("/", ranks);
            if (parts.Length > 3 && parts[3] != "-")
                parts[3] = ((char)('h' - (parts[3][0] - 'a'))).ToString() + parts[3][1];
            return string.Join(" ", parts);
        }

        static Position FromPool(string[] pool, Random rng)
        {
            string fen = pool[rng.Next(pool.Length)];
            string[] parts = fen.Split(' ');
            if ((parts.Length < 3 || parts[2] == "-") && rng.Next(2) == 0) fen = MirrorFen(fen);
            return Position.FromFen(fen);
        }

        // White to move and mate in one
        public static readonly string[] MateFens =
        {
            "6k1/5ppp/8/8/8/8/8/R5K1 w - -",
            "7k/8/6K1/8/8/8/8/5Q2 w - -",
            "k7/8/1K6/8/8/8/8/7R w - -",
            "6rk/6pp/8/6N1/8/8/8/6K1 w - -",
            "6k1/8/6K1/8/8/8/8/Q7 w - -",
            "4k3/8/4K3/8/8/8/8/7R w - -",
            "r1bqkbnr/pppp1ppp/2n5/4p3/2B1P3/5Q2/PPPP1PPP/RNB1K1NR w KQkq -",
        };

        // White to move; one move puts Black in stalemate
        public static readonly string[] StaleFens =
        {
            "7k/5Q2/8/8/8/8/8/6K1 w - -",
            "k7/8/2K5/8/8/8/8/1Q6 w - -",
            "7k/8/8/6Q1/8/8/8/K7 w - -",
            "8/8/8/8/8/5K2/7p/7k w - -",
        };

        public static Position MatePuzzle(Random rng) { return FromPool(MateFens, rng); }
        public static Position StalematePuzzle(Random rng) { return FromPool(StaleFens, rng); }

        static int Sq(string s) { return (s[0] - 'a') + (8 - (s[1] - '0')) * 8; }
        static int Mir(int sq, bool m) { return m ? sq / 8 * 8 + 7 - sq % 8 : sq; }

        static bool TryMove(ref Position p, int from, int to)
        {
            foreach (Move m in Rules.LegalMoves(p))
                if (m.From == from && m.To == to) { p = Rules.Apply(p, m); return true; }
            return false;
        }

        // Black has lots of extra material, but White can force a draw with checks (Qe8+ Kh7 Qh5+ Kg8 ...)
        public static Position PerpetualPuzzle(Random rng)
        {
            sbyte[] extras = { -Rules.Q, -Rules.R, -Rules.R, -Rules.P, -Rules.P };
            for (int attempt = 0; attempt < 5000; attempt++)
            {
                bool mir = rng.Next(2) == 0;
                string fen = "6k1/6p1/8/8/8/8/4Q3/7K w - -";
                Position p = Position.FromFen(mir ? MirrorFen(fen) : fen);
                bool ok = true;
                foreach (sbyte v in extras)
                {
                    int s = rng.Next(64);
                    if (p.B[s] != 0 || (v == -Rules.P && (s / 8 == 0 || s / 8 == 7))) { ok = false; break; }
                    p.B[s] = v;
                }
                if (!ok) continue;
                p.InferCaptured();
                if (Rules.InCheck(p) || Rules.IsAttacked(p, Rules.KingSquare(p, false), true)) continue;
                if (VerifyPerpetual(p, mir)) return p;
            }
            return Position.FromFen("6k1/6p1/8/8/8/8/4Q3/7K w - -");
        }

        static bool VerifyPerpetual(Position p, bool mir)
        {
            int e2 = Mir(Sq("e2"), mir), e8 = Mir(Sq("e8"), mir), h5 = Mir(Sq("h5"), mir), h7 = Mir(Sq("h7"), mir), g8 = Mir(Sq("g8"), mir);
            int[][] seq = { new[] { e2, e8, h7 }, new[] { e8, h5, g8 }, new[] { h5, e8, h7 } };
            foreach (int[] st in seq)
            {
                if (!TryMove(ref p, st[0], st[1]) || !Rules.InCheck(p)) return false;
                List<Move> replies = Rules.LegalMoves(p);
                if (replies.Count != 1 || replies[0].To != st[2]) return false;
                p = Rules.Apply(p, replies[0]);
            }
            return true;
        }

        // before: Black to move, then Black plays a pawn two squares next to the white pawn; after: White can take en passant
        public static Position EnPassantPuzzle(Random rng, out Position before)
        {
            for (int attempt = 0; attempt < 5000; attempt++)
            {
                int f = rng.Next(8), bf = f + (rng.Next(2) == 0 ? -1 : 1);
                if (bf < 0 || bf > 7) continue;
                Position p = new Position();
                p.B[24 + f] = Rules.P;
                p.B[8 + bf] = -Rules.P;
                int wk = 32 + rng.Next(32), bk = rng.Next(24);
                if (p.B[wk] != 0 || p.B[bk] != 0) continue;
                p.B[wk] = Rules.K; p.B[bk] = -Rules.K;
                for (int i = 0; i < 2; i++)
                {
                    int w = 48 + rng.Next(8), bl = 8 + rng.Next(8);
                    if (p.B[w] == 0) p.B[w] = Rules.P;
                    if (p.B[bl] == 0 && bl % 8 != f) p.B[bl] = -Rules.P;
                }
                p.WhiteToMove = false;
                p.InferCaptured();
                if (Rules.InCheck(p) || Rules.IsAttacked(p, wk, false)) continue;
                Position after = p;
                if (!TryMove(ref after, 8 + bf, 24 + bf)) continue;
                if (Rules.InCheck(after) || after.Ep != 16 + bf) continue;
                bool epLegal = false;
                foreach (Move m in Rules.LegalMoves(after)) if (m.From == 24 + f && m.To == 16 + bf) epLegal = true;
                if (!epLegal) continue;
                before = p;
                return after;
            }
            before = Position.FromFen("4k3/3p4/8/4P3/8/8/8/4K3 b - -");
            Position a = before;
            TryMove(ref a, Sq("d7"), Sq("d5"));
            return a;
        }

        // White can castle on exactly one side (the other side passes through an attacked square)
        public static Position CastlePuzzle(Random rng)
        {
            sbyte[] attackers = { -Rules.B, -Rules.R, -Rules.N, -Rules.Q };
            for (int attempt = 0; attempt < 5000; attempt++)
            {
                Position p = new Position();
                p.B[60] = Rules.K; p.B[56] = Rules.R; p.B[63] = Rules.R;
                for (int c = 0; c < 8; c++) if (rng.Next(10) < 6) p.B[48 + c] = Rules.P;
                int bk = rng.Next(16);
                p.B[bk] = -Rules.K;
                for (int i = 0; i < 3; i++)
                {
                    int s = 8 + rng.Next(8);
                    if (p.B[s] == 0) p.B[s] = -Rules.P;
                }
                int a = rng.Next(40);
                if (p.B[a] != 0) continue;
                p.B[a] = attackers[rng.Next(attackers.Length)];
                p.WK = true; p.WQ = true;
                p.InferCaptured();
                if (Rules.InCheck(p) || Rules.IsAttacked(p, bk, true)) continue;
                int castles = 0;
                foreach (Move m in Rules.LegalMoves(p))
                    if (m.From == 60 && (m.To == 62 || m.To == 58)) castles++;
                if (castles == 1) return p;
            }
            return Position.FromFen("4k3/8/8/8/8/8/PPPPPPPP/R3K2R w KQ -");
        }

        public static bool KnightHits(int a, int b)
        {
            int dr = Math.Abs(a / 8 - b / 8), dc = Math.Abs(a % 8 - b % 8);
            return (dr == 1 && dc == 2) || (dr == 2 && dc == 1);
        }

        // White king + knight against black king + queen/rook; one knight jump forks king and piece
        public static Position ForkPuzzle(Random rng, out int target)
        {
            for (int attempt = 0; attempt < 20000; attempt++)
            {
                Position p = new Position();
                int wk = rng.Next(64), wn = rng.Next(64), bk = rng.Next(64), t = rng.Next(64);
                if (wk == wn || wk == bk || wk == t || wn == bk || wn == t || bk == t) continue;
                p.B[wk] = Rules.K; p.B[wn] = Rules.N; p.B[bk] = -Rules.K;
                p.B[t] = (sbyte)(rng.Next(10) < 6 ? -Rules.Q : -Rules.R);
                p.InferCaptured();
                if (Rules.InCheck(p) || Rules.IsAttacked(p, bk, true)) continue;
                if (Rules.IsAttacked(p, wn, false) || Rules.IsAttacked(p, t, true)) continue;
                bool fork = false;
                foreach (Move m in Rules.LegalMoves(p))
                {
                    if (m.From != wn || !KnightHits(m.To, t)) continue;
                    Position a = Rules.Apply(p, m);
                    if (Rules.InCheck(a) && !Rules.IsAttacked(a, m.To, false)) { fork = true; break; }
                }
                if (!fork) continue;
                target = t;
                return p;
            }
            target = Sq("e8");
            return Position.FromFen("4q3/8/8/2k5/8/8/3N4/K7 w - -");
        }
    }

    // Chess board used inside "Learn Chess"
    class LearnBoard : Control
    {
        public Position Pos = new Position();
        public int Selected = -1, Red = -1, Green = -1;
        public List<int> Dots = new List<int>();
        public event Action<int> SquareClicked;

        public LearnBoard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
        }

        float Cell { get { return Math.Min(Width, Height) / 8f; } }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int c = (int)(e.X / Cell), r = (int)(e.Y / Cell);
            if (c < 0 || c > 7 || r < 0 || r > 7) return;
            if (SquareClicked != null) SquareClicked(r * 8 + c);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            float s = Cell;
            bool force = Theme.Set.Look == PieceLook.Invisible;
            using (Font coord = new Font("Segoe UI", Math.Max(7f, s * 0.13f), FontStyle.Bold))
                for (int sq = 0; sq < 64; sq++)
                {
                    int r = sq / 8, c = sq % 8;
                    RectangleF rc = new RectangleF(c * s, r * s, s, s);
                    bool light = (r + c) % 2 == 0;
                    using (Brush b = new SolidBrush(light ? Gfx.Light : Gfx.Dark)) g.FillRectangle(b, rc);
                    Color? over = null;
                    if (sq == Pos.LastFrom || sq == Pos.LastTo) over = Color.FromArgb(95, 255, 225, 60);
                    if (sq == Selected) over = Color.FromArgb(130, 255, 215, 40);
                    if (sq == Green) over = Color.FromArgb(140, 60, 200, 80);
                    if (sq == Red) over = Color.FromArgb(150, 230, 50, 40);
                    if (over.HasValue) using (Brush b = new SolidBrush(over.Value)) g.FillRectangle(b, rc);
                    using (Brush t = new SolidBrush(light ? Gfx.Dark : Gfx.Light))
                    {
                        if (c == 0) g.DrawString(((char)('8' - r)).ToString(), coord, t, rc.X + 2, rc.Y + 1);
                        if (r == 7) g.DrawString(((char)('a' + c)).ToString(), coord, t, rc.Right - s * 0.2f, rc.Bottom - s * 0.24f);
                    }
                    if (Pos.B[sq] != 0) Gfx.DrawPiece(g, Pos.B[sq], new RectangleF(rc.X + s * 0.04f, rc.Y + s * 0.04f, s * 0.92f, s * 0.92f), force);
                }
            foreach (int d in Dots)
            {
                RectangleF rc = new RectangleF(d % 8 * s, d / 8 * s, s, s);
                if (Pos.B[d] == 0)
                    using (Brush b = new SolidBrush(Color.FromArgb(80, 0, 0, 0)))
                        g.FillEllipse(b, rc.X + s * 0.34f, rc.Y + s * 0.34f, s * 0.32f, s * 0.32f);
                else
                    using (Pen p = new Pen(Color.FromArgb(110, 0, 0, 0), s * 0.08f))
                        g.DrawEllipse(p, rc.X + s * 0.06f, rc.Y + s * 0.06f, s * 0.88f, s * 0.88f);
            }
        }
    }

    // Big tile on the "Learn Chess" overview: piece or rule, with a small (i) for a text explanation
    class LearnTile : Control
    {
        public string Title, IconText;
        public sbyte Piece;
        public Action Open, Info;
        bool hover;

        public LearnTile()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
        }

        Rectangle InfoRect { get { return new Rectangle(Width - 44, 8, 36, 36); } }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            Rectangle ir = InfoRect;
            ir.Inflate(4, 4);
            if (ir.Contains(e.Location)) { if (Info != null) Info(); }
            else if (Open != null) Open();
        }

        internal static GraphicsPath Rounded(RectangleF r, float rad)
        {
            GraphicsPath gp = new GraphicsPath();
            float d = rad * 2;
            gp.AddArc(r.X, r.Y, d, d, 180, 90);
            gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            gp.CloseFigure();
            return gp;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Pal.Background);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            Color back = hover ? Pal.Blend(Pal.Panel, Pal.Text, 0.10f) : Pal.Panel;
            using (GraphicsPath gp = Rounded(new RectangleF(1, 1, Width - 3, Height - 3), 18))
            using (Brush b = new SolidBrush(back))
            using (Pen p = new Pen(hover ? Color.FromArgb(214, 128, 30) : Pal.Frame, 2f))
            {
                g.FillPath(b, gp);
                g.DrawPath(p, gp);
            }
            float iconSize = Math.Min(Width - 40, Height - 64);
            RectangleF icon = new RectangleF((Width - iconSize) / 2, 14, iconSize, iconSize);
            if (Piece != 0)
            {
                // light square behind the piece so every piece style is easy to see
                using (GraphicsPath sq = Rounded(icon, 14))
                using (Brush b = new SolidBrush(Gfx.Light)) g.FillPath(b, sq);
                Gfx.DrawPiece(g, Piece, new RectangleF(icon.X + iconSize * 0.06f, icon.Y + iconSize * 0.06f, iconSize * 0.88f, iconSize * 0.88f),
                    Theme.Set.Look == PieceLook.Invisible);
            }
            else if (IconText != null)
            {
                using (GraphicsPath sq = Rounded(icon, 14))
                using (Brush b = new SolidBrush(Color.FromArgb(214, 128, 30))) g.FillPath(b, sq);
                using (Font f = new Font("Segoe UI", iconSize * 0.36f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(IconText, f, Brushes.White, icon, sf);
            }
            using (Font f = new Font("Segoe UI", 14f, FontStyle.Bold))
            using (Brush t = new SolidBrush(Pal.Text))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(L.T(Title), f, t, new RectangleF(4, icon.Bottom + 4, Width - 8, Height - icon.Bottom - 8), sf);
            // (i) info button
            Rectangle ir = InfoRect;
            using (Brush b = new SolidBrush(Color.FromArgb(40, 110, 205))) g.FillEllipse(b, ir);
            using (Pen p = new Pen(Color.White, 2f)) g.DrawEllipse(p, ir);
            using (Font f = new Font("Georgia", 15f, FontStyle.Bold | FontStyle.Italic, GraphicsUnit.Pixel))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString("i", f, Brushes.White, new RectangleF(ir.X, ir.Y + 1, ir.Width, ir.Height), sf);
        }
    }

    // The big "Learn Chess" window: overview of pieces and rules, lessons with exercises
    class LearnForm : Form
    {
        enum Mode { Explore, Capture, Rule }
        enum Kind { None, EnPassant, Castle, Mate, Stalemate, Perpetual, Fork }

        readonly Random rng = new Random();
        readonly Timer timer = new Timer();
        Action timerAction;

        Panel home, lesson;
        LearnBoard board;
        Label lTitle, lText, lTask, lFeedback;
        Button btnNew, btnBack;
        readonly List<Button> modeButtons = new List<Button>();
        int panelX, panelW;

        Mode mode;
        Kind kind;
        sbyte piece;
        Position pos, start;
        readonly List<Position> hist = new List<Position>();
        int selected = -1, forkTarget = -1, forkStage;
        bool locked;

        static readonly string[] PieceNames = { "", "Pawn", "Knight", "Bishop", "Rook", "Queen", "King" };

        static string PieceInfo(sbyte t)
        {
            switch (t)
            {
                case Rules.K: return "The king moves one square in any direction: forward, backward, sideways or diagonally.\n\n" +
                    "He is the most important piece: if your king is attacked (\"check\") you must get him out of danger at once. " +
                    "The king may never move to a square that is attacked. If he cannot escape, it is checkmate and the game is lost.\n\n" +
                    "Special move: castling, together with a rook.";
                case Rules.Q: return "The queen moves any number of squares in a straight line: forward, backward, sideways or diagonally.\n\n" +
                    "She combines the rook and the bishop and is the strongest piece (worth about 9 pawns). " +
                    "She cannot jump over other pieces.";
                case Rules.R: return "The rook moves any number of squares in a straight line: forward, backward or sideways – but never diagonally.\n\n" +
                    "It is worth about 5 pawns and is very strong on open lines. It cannot jump over other pieces. " +
                    "Together with the king it can castle.";
                case Rules.B: return "The bishop moves any number of squares diagonally.\n\n" +
                    "Because of that it always stays on squares of the same colour – each side has a light-squared and a dark-squared bishop. " +
                    "It is worth about 3 pawns and cannot jump over other pieces.";
                case Rules.N: return "The knight moves in an \"L\": two squares in one direction and then one square to the side.\n\n" +
                    "It is the only piece that can jump over other pieces. With every move it changes the colour of its square. " +
                    "It is worth about 3 pawns.\n\nKnights are masters of the fork: attacking two pieces at once.";
                default: return "The pawn moves one square straight forward. From its starting square it may also move two squares.\n\n" +
                    "It captures differently: one square diagonally forward. Pawns never move backward.\n\n" +
                    "When a pawn reaches the last row it is promoted – usually to a queen. Special capture: en passant.";
            }
        }

        static string RuleTitle(Kind k)
        {
            switch (k)
            {
                case Kind.EnPassant: return "En passant";
                case Kind.Castle: return "Castling";
                case Kind.Mate: return "Checkmate";
                case Kind.Stalemate: return "Stalemate";
                case Kind.Perpetual: return "Perpetual check";
                default: return "Fork";
            }
        }

        static string RuleInfo(Kind k)
        {
            switch (k)
            {
                case Kind.EnPassant: return "When a pawn moves two squares from its starting square and lands right next to an enemy pawn, " +
                    "the enemy pawn may capture it as if it had moved only one square.\n\n" +
                    "The capturing pawn moves diagonally to the square the other pawn jumped over. " +
                    "This is only allowed immediately on the very next move – later it is too late.";
                case Kind.Castle: return "Castling moves the king two squares towards a rook, and the rook jumps over to the other side of the king.\n\n" +
                    "Allowed only if:\n• neither the king nor that rook has moved yet\n• all squares between them are empty\n" +
                    "• the king is not in check, and does not pass through or land on an attacked square.";
                case Kind.Mate: return "Checkmate: the king is attacked (check) and there is no way to save him – he cannot move away, " +
                    "the attacker cannot be captured, and nothing can be put in between.\n\nWhoever is checkmated loses the game.";
                case Kind.Stalemate: return "Stalemate: the side to move is NOT in check, but has no legal move at all.\n\n" +
                    "Then the game ends immediately in a draw (\"Remis\"). So be careful when you are winning: " +
                    "always leave the opponent's king a move – unless it is checkmate!";
                case Kind.Perpetual: return "If the same position appears three times (with the same player to move), the game is a draw by threefold repetition.\n\n" +
                    "Perpetual check uses this: the weaker side keeps giving check again and again, the other king cannot escape, " +
                    "and the positions repeat. A great rescue when you are behind!";
                default: return "A fork is one move that attacks two (or more) pieces at the same time. The opponent can only save one of them.\n\n" +
                    "The knight is famous for forks, because it attacks in a way the other pieces cannot block.";
            }
        }

        const string DrawInfo = "A game of chess ends in a draw (\"Remis\") when:\n\n" +
            "• Stalemate – the side to move is not in check but has no legal move.\n" +
            "• Threefold repetition – the same position appears three times (for example by perpetual check).\n" +
            "• 50-move rule – for 50 moves in a row by each side no pawn has moved and nothing has been captured. " +
            "Then either player can claim a draw (in this app the game is drawn automatically).\n" +
            "• Insufficient material – nobody can checkmate any more, e.g. king against king, or king and bishop against king.\n" +
            "• Agreement – both players agree to a draw.";

        public LearnForm()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int w = Math.Min(1240, wa.Width - 40), h = Math.Min(880, wa.Height - 40);
            Text = "Learn Chess";
            L.Track(this);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            ClientSize = new Size(w, h);
            BackColor = Gfx.Background;
            ForeColor = Pal.Text;
            Font = new Font("Segoe UI", 11f);
            timer.Tick += delegate
            {
                timer.Stop();
                Action a = timerAction;
                timerAction = null;
                if (a != null) a();
            };
            BuildHome(w, h);
            BuildLesson(w, h);
            Controls.Add(home);
            Controls.Add(lesson);
            lesson.Visible = false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }

        void After(int ms, Action a)
        {
            timer.Stop();
            timerAction = a;
            timer.Interval = ms;
            timer.Start();
        }

        void CancelTimer() { timer.Stop(); timerAction = null; }

        static Label MakeLabel(float size, FontStyle style, Color color)
        {
            Label l = new Label();
            l.Font = new Font("Segoe UI", size, style);
            l.ForeColor = color;
            l.BackColor = Color.Transparent;
            return l;
        }

        void BuildHome(int w, int h)
        {
            home = new Panel();
            home.Bounds = new Rectangle(0, 0, w, h);
            home.BackColor = Gfx.Background;

            Label title = MakeLabel(30f, FontStyle.Bold, Pal.Text);
            title.Text = "Learn Chess";
            title.TextAlign = ContentAlignment.MiddleCenter;
            title.Bounds = new Rectangle(0, 14, w, 60);
            home.Controls.Add(title);
            Label sub = MakeLabel(12f, FontStyle.Regular, Pal.TextDim);
            sub.Text = "Click a piece or a rule to start a lesson with exercises.  Click (i) for a short explanation.";
            sub.TextAlign = ContentAlignment.MiddleCenter;
            sub.Bounds = new Rectangle(0, 74, w, 30);
            home.Controls.Add(sub);

            int margin = 36, gap = 16;
            int tileW = (w - 2 * margin - 5 * gap) / 6;
            int avail = h - 120 - 80 - 2 * 40;
            int pieceH = Math.Min(tileW + 50, avail * 55 / 100), ruleH = Math.Min(tileW + 30, avail - pieceH);

            int y = 112;
            Label s1 = MakeLabel(15f, FontStyle.Bold, Pal.TextSoft);
            s1.Text = "The pieces";
            s1.Bounds = new Rectangle(margin, y, 400, 34);
            home.Controls.Add(s1);
            y += 40;
            sbyte[] order = { Rules.K, Rules.Q, Rules.R, Rules.B, Rules.N, Rules.P };
            for (int i = 0; i < order.Length; i++)
            {
                sbyte t = order[i];
                LearnTile tile = new LearnTile();
                tile.Title = PieceNames[t];
                tile.Piece = t;
                tile.Bounds = new Rectangle(margin + i * (tileW + gap), y, tileW, pieceH);
                tile.Open = delegate { OpenPiece(t); };
                tile.Info = delegate { ShowInfo(PieceNames[t], PieceInfo(t)); };
                home.Controls.Add(tile);
            }
            y += pieceH + 20;
            Label s2 = MakeLabel(15f, FontStyle.Bold, Pal.TextSoft);
            s2.Text = "Special rules";
            s2.Bounds = new Rectangle(margin, y, 400, 34);
            home.Controls.Add(s2);
            y += 40;
            Kind[] rules = { Kind.EnPassant, Kind.Castle, Kind.Mate, Kind.Stalemate, Kind.Perpetual };
            sbyte[] icons = { Rules.P, Rules.R, Rules.K, 0, Rules.Q };
            for (int i = 0; i < 6; i++)
            {
                LearnTile tile = new LearnTile();
                tile.Bounds = new Rectangle(margin + i * (tileW + gap), y, tileW, ruleH);
                if (i < rules.Length)
                {
                    Kind k = rules[i];
                    tile.Title = RuleTitle(k);
                    tile.Piece = icons[i];
                    if (k == Kind.Mate) tile.Piece = -Rules.K;
                    if (k == Kind.Stalemate) tile.IconText = "½";
                    if (k == Kind.Perpetual) tile.IconText = "+ + +";
                    tile.Piece = k == Kind.Perpetual ? (sbyte)0 : tile.Piece;
                    tile.Open = delegate { OpenRule(k); };
                    tile.Info = delegate { ShowInfo(RuleTitle(k), RuleInfo(k)); };
                }
                else
                {
                    tile.Title = "Draws & 50 moves";
                    tile.IconText = "50";
                    tile.Open = delegate { ShowInfo("Draws & the 50-move rule", DrawInfo); };
                    tile.Info = tile.Open;
                }
                home.Controls.Add(tile);
            }

            Button close = Dialogs.FlatButton("Close", Pal.Btn);
            close.Bounds = new Rectangle(w - margin - 160, h - 62, 160, 44);
            close.Click += delegate { Close(); };
            home.Controls.Add(close);
        }

        void BuildLesson(int w, int h)
        {
            lesson = new Panel();
            lesson.Bounds = new Rectangle(0, 0, w, h);
            lesson.BackColor = Gfx.Background;

            int bs = h - 40;
            if (w - bs - 70 < 360) bs = w - 430;
            bs = bs / 8 * 8;
            board = new LearnBoard();
            board.Bounds = new Rectangle(20, (h - bs) / 2, bs, bs);
            board.BackColor = Gfx.Background;
            board.SquareClicked += OnSquare;
            lesson.Controls.Add(board);

            panelX = bs + 50;
            panelW = w - panelX - 24;
            lTitle = MakeLabel(26f, FontStyle.Bold, Pal.Text);
            lText = MakeLabel(11.5f, FontStyle.Regular, Pal.TextSoft);
            lTask = MakeLabel(13f, FontStyle.Bold, Pal.AccentBlue);
            lFeedback = MakeLabel(13f, FontStyle.Bold, Pal.AccentGreen);
            foreach (Label l in new[] { lTitle, lText, lTask, lFeedback }) lesson.Controls.Add(l);

            btnBack = Dialogs.FlatButton("← All lessons", Pal.Btn);
            btnBack.Bounds = new Rectangle(panelX, h - 66, panelW, 46);
            btnBack.Click += delegate { CancelTimer(); lesson.Visible = false; home.Visible = true; };
            btnNew = Dialogs.FlatButton("New exercise", Color.FromArgb(214, 128, 30));
            btnNew.ForeColor = Color.White;
            btnNew.Bounds = new Rectangle(panelX, h - 122, panelW, 46);
            btnNew.Click += delegate { NewExercise(); };
            lesson.Controls.Add(btnBack);
            lesson.Controls.Add(btnNew);
        }

        void Relayout()
        {
            int y = 24;
            foreach (Label l in new[] { lTitle, lText, lTask, lFeedback })
            {
                Size sz = TextRenderer.MeasureText(l.Text.Length == 0 ? " " : l.Text, l.Font, new Size(panelW, 2000), TextFormatFlags.WordBreak);
                l.Bounds = new Rectangle(panelX, y, panelW, sz.Height + 6);
                y += sz.Height + (l == lTitle ? 10 : 18);
            }
        }

        void SetTexts(string task, string feedback, bool good)
        {
            lTask.Text = task;
            lFeedback.Text = feedback;
            lFeedback.ForeColor = good ? Pal.AccentGreen : Pal.AccentRed;
            Relayout();
        }

        void SetModeButtons(params KeyValuePair<string, Action>[] buttons)
        {
            foreach (Button b in modeButtons) { lesson.Controls.Remove(b); b.Dispose(); }
            modeButtons.Clear();
            int y = btnNew.Top - 56;
            for (int i = buttons.Length - 1; i >= 0; i--)
            {
                Action a = buttons[i].Value;
                Button b = Dialogs.FlatButton(buttons[i].Key, Pal.View);
                b.Bounds = new Rectangle(panelX, y, panelW, 46);
                b.Click += delegate { a(); };
                lesson.Controls.Add(b);
                modeButtons.Add(b);
                y -= 56;
            }
        }

        static KeyValuePair<string, Action> Btn(string text, Action a) { return new KeyValuePair<string, Action>(text, a); }

        void ShowLesson(string title, string text)
        {
            home.Visible = false;
            lesson.Visible = true;
            lTitle.Text = title;
            lText.Text = text;
        }

        void OpenPiece(sbyte t)
        {
            piece = t;
            ShowLesson(PieceNames[t], PieceInfo(t));
            List<KeyValuePair<string, Action>> b = new List<KeyValuePair<string, Action>>();
            b.Add(Btn("Try it out", StartExplore));
            b.Add(Btn("Exercise: capture them all", StartCapture));
            if (t == Rules.N) b.Add(Btn("Exercise: fork", delegate { StartRule(Kind.Fork); }));
            SetModeButtons(b.ToArray());
            StartExplore();
        }

        void OpenRule(Kind k)
        {
            ShowLesson(RuleTitle(k), RuleInfo(k));
            SetModeButtons();
            StartRule(k);
        }

        void NewExercise()
        {
            if (mode == Mode.Explore) StartCapture();
            else if (mode == Mode.Capture) StartCapture();
            else StartRule(kind);
        }

        void Show(Position p)
        {
            pos = p;
            board.Pos = p;
            board.Selected = selected;
            board.Dots = Dots();
            board.Invalidate();
        }

        void ResetMarks() { selected = -1; board.Red = -1; board.Green = -1; locked = false; }

        void StartExplore()
        {
            CancelTimer();
            mode = Mode.Explore; kind = Kind.None;
            ResetMarks();
            Position p = new Position();
            if (piece == Rules.P)
            {
                p.B[52] = Rules.P;      // e2
                p.B[43] = -Rules.P;     // d3 – something to capture
            }
            else p.B[35] = piece;       // d4
            btnNew.Text = "Start the exercise";
            SetTexts(L.T("Click the piece and then one of the marked squares. Move it around and see where it can go.") +
                     (piece == Rules.P ? " " + L.T("Try capturing the black pawn!") : ""), "", true);
            Show(p);
        }

        void StartCapture()
        {
            CancelTimer();
            mode = Mode.Capture; kind = Kind.None;
            ResetMarks();
            start = LearnPuzzles.CapturePuzzle(piece, rng);
            btnNew.Text = "New exercise";
            SetTexts("Capture ALL the black pieces!\n" +
                     "Every move must capture a piece – you may not move to an empty square!", Remaining(start) + " pieces left", true);
            Show(start.Clone());
        }

        static int Remaining(Position p)
        {
            int n = 0;
            foreach (sbyte v in p.B) if (v < 0) n++;
            return n;
        }

        void StartRule(Kind k)
        {
            CancelTimer();
            mode = Mode.Rule; kind = k;
            ResetMarks();
            hist.Clear();
            forkStage = 0;
            btnNew.Text = "New exercise";
            switch (k)
            {
                case Kind.EnPassant:
                    Position before;
                    Position after = LearnPuzzles.EnPassantPuzzle(rng, out before);
                    start = after;
                    locked = true;
                    SetTexts("Watch Black's next move …", "", true);
                    Show(before);
                    After(1100, delegate
                    {
                        locked = false;
                        SetTexts("Black's pawn just jumped two squares and landed next to your pawn. Capture it en passant!", "", true);
                        Show(start.Clone());
                    });
                    return;
                case Kind.Castle:
                    start = LearnPuzzles.CastlePuzzle(rng);
                    SetTexts("Castle! But careful: on one side the king would pass through an attacked square. " +
                             "Click the king, then the square two steps to the left or right.", "", true);
                    break;
                case Kind.Mate:
                    start = LearnPuzzles.MatePuzzle(rng);
                    SetTexts("Checkmate the black king in one move!", "", true);
                    break;
                case Kind.Stalemate:
                    start = LearnPuzzles.StalematePuzzle(rng);
                    SetTexts("Put Black in stalemate with one move: Black must NOT be in check, but must have no legal move left.", "", true);
                    break;
                case Kind.Perpetual:
                    start = LearnPuzzles.PerpetualPuzzle(rng);
                    hist.Add(start);
                    SetTexts("Black has much more material and would win. Save the game: give check with EVERY move " +
                             "until the same position has appeared three times!", "", true);
                    break;
                case Kind.Fork:
                    start = LearnPuzzles.ForkPuzzle(rng, out forkTarget);
                    SetTexts(Q("Find a knight fork: jump to a square where the knight gives check AND attacks the black queen at the same time.",
                             "Find a knight fork: jump to a square where the knight gives check AND attacks the black rook at the same time."), "", true);
                    break;
            }
            Show(start.Clone());
        }

        // Translated sentence for a queen or a rook as fork target
        string Q(string queen, string rook) { return L.T(TargetName() == "queen" ? queen : rook); }

        string TargetName()
        {
            int v = forkTarget >= 0 ? Math.Abs((int)start.B[forkTarget]) : Rules.Q;
            return PieceNames[v].ToLower();
        }

        void Retry()
        {
            ResetMarks();
            hist.Clear();
            if (kind == Kind.Perpetual) hist.Add(start);
            forkStage = 0;
            Show(start.Clone());
        }

        bool ShowDots { get { return !(mode == Mode.Rule && kind == Kind.Castle); } }

        List<int> Dots()
        {
            List<int> d = new List<int>();
            if (selected < 0 || !ShowDots) return d;
            if (mode == Mode.Rule)
            {
                foreach (Move m in Rules.LegalMoves(pos)) if (m.From == selected && !d.Contains(m.To)) d.Add(m.To);
            }
            else d = LearnPuzzles.PieceTargets(pos.B, selected);
            return d;
        }

        bool CanMoveFrom(int sq)
        {
            if (pos.B[sq] <= 0) return false;
            if (mode != Mode.Rule) return true;
            foreach (Move m in Rules.LegalMoves(pos)) if (m.From == sq) return true;
            return true;
        }

        void OnSquare(int sq)
        {
            if (locked) return;
            if (mode == Mode.Rule && !pos.WhiteToMove) return;
            if (selected < 0 || pos.B[sq] > 0)
            {
                selected = (sq == selected || !CanMoveFrom(sq)) ? -1 : sq;
                Show(pos);
                return;
            }
            int from = selected;
            selected = -1;
            if (mode == Mode.Rule)
            {
                foreach (Move m in Rules.LegalMoves(pos))
                    if (m.From == from && m.To == sq) { RuleMove(new Move(from, sq, m.Promo == 0 ? (sbyte)0 : Rules.Q)); return; }
                if (kind == Kind.Castle && pos.B[from] == Rules.K && (sq == 58 || sq == 62))
                    SetTexts(lTask.Text, "Not allowed! On this side the king would pass through (or land on) a square attacked by Black.", false);
                else if (!ShowDots)
                    SetTexts(lTask.Text, "That move is not possible.", false);
                Show(pos);
                return;
            }
            if (!LearnPuzzles.PieceTargets(pos.B, from).Contains(sq)) { Show(pos); return; }
            Position n = pos.Clone();
            bool capture = n.B[sq] < 0;
            n.B[sq] = n.B[from]; n.B[from] = 0;
            n.LastFrom = from; n.LastTo = sq;
            if (mode == Mode.Explore)
            {
                if (n.B[sq] == Rules.P && sq / 8 == 0)
                {
                    n.B[sq] = Rules.Q;
                    SetTexts(lTask.Text, "Promotion! The pawn reached the last row and became a queen.", true);
                }
                else if (capture) SetTexts(lTask.Text, "Captured!", true);
                Show(n);
                return;
            }
            // Capture exercise
            if (!capture)
            {
                Show(n);
                board.Red = sq;
                Fail("Oops – that square was empty. Every move must capture a piece!");
                return;
            }
            Sounds.Capture();
            Show(n);
            int left = Remaining(n);
            if (left == 0) { Success("Excellent! You captured all the pieces."); return; }
            bool more = false;
            foreach (int t in LearnPuzzles.PieceTargets(n.B, sq)) if (n.B[t] < 0) more = true;
            if (!more) { board.Red = sq; Fail("No piece can be captured from here any more – try a different order!"); return; }
            SetTexts(lTask.Text, left + (left == 1 ? " piece left" : " pieces left"), true);
        }

        void RuleMove(Move m)
        {
            Position before = pos;
            Position after = Rules.Apply(pos, m);
            bool pawn = Math.Abs((int)before.B[m.From]) == Rules.P;
            Show(after);
            switch (kind)
            {
                case Kind.EnPassant:
                    if (pawn && m.To == before.Ep) Success("Perfect – that's en passant! Your pawn captured the black pawn as if it had moved only one square.");
                    else { board.Red = m.To; Fail("That was not the en passant capture. Move your pawn diagonally behind the black pawn."); }
                    break;
                case Kind.Castle:
                    if (before.B[m.From] == Rules.K && Math.Abs(m.To - m.From) == 2)
                        Success("Well done! You castled: the king moved two squares and the rook jumped over him.");
                    else { board.Red = m.To; Fail("That's not castling. Click the king and then the square two steps to the side."); }
                    break;
                case Kind.Mate:
                    {
                        GameResult r = Rules.Result(after);
                        if (r == GameResult.Checkmate) { board.Green = m.To; Success("Checkmate! The black king cannot escape."); }
                        else if (Rules.InCheck(after)) { board.Red = m.To; Fail("Check – but not mate. The king can still escape or capture."); }
                        else if (r == GameResult.Stalemate) { board.Red = m.To; Fail("Oh no – that's stalemate, which is only a draw!"); }
                        else { board.Red = m.To; Fail("That's not checkmate. Try again!"); }
                    }
                    break;
                case Kind.Stalemate:
                    {
                        GameResult r = Rules.Result(after);
                        if (r == GameResult.Stalemate) { board.Green = m.To; Success("Stalemate! Black is not in check but cannot move – the game is a draw."); }
                        else if (r == GameResult.Checkmate) { board.Red = m.To; Fail("That's checkmate, not stalemate! In stalemate the king must NOT be in check."); }
                        else if (Rules.InCheck(after)) { board.Red = m.To; Fail("That's check. In stalemate the king must NOT be in check."); }
                        else { board.Red = m.To; Fail("Black can still move. Take away every move without giving check."); }
                    }
                    break;
                case Kind.Perpetual:
                    if (!Rules.InCheck(after))
                    {
                        board.Red = m.To;
                        Fail("No check! Now Black would use the extra material and win. Every move must be check.");
                        return;
                    }
                    hist.Add(after);
                    if (CheckRepetition()) return;
                    locked = true;
                    SetTexts(lTask.Text, L.T("Check!") + " " + L.T(RepeatText()), true);
                    After(650, delegate
                    {
                        List<Move> replies = Rules.LegalMoves(pos);
                        if (replies.Count == 0) { Success("Checkmate – even better than a draw!"); return; }
                        Position n = Rules.Apply(pos, replies[rng.Next(replies.Count)]);
                        hist.Add(n);
                        Show(n);
                        if (CheckRepetition()) return;
                        locked = false;
                        SetTexts(lTask.Text, L.T("The king escaped.") + " " + L.T(RepeatText()) + " " + L.T("Give check again!"), true);
                    });
                    break;
                case Kind.Fork:
                    if (forkStage == 0)
                    {
                        bool fork = before.B[m.From] == Rules.N && Rules.InCheck(after) && LearnPuzzles.KnightHits(m.To, forkTarget);
                        if (!fork)
                        {
                            board.Red = m.To;
                            Fail(Q("That's not a fork. Look for a knight jump that checks the king AND attacks the queen.", "That's not a fork. Look for a knight jump that checks the king AND attacks the rook."));
                            return;
                        }
                        board.Green = m.To;
                        locked = true;
                        SetTexts(lTask.Text, Q("Fork! The knight attacks the king and the queen. Black has to save the king …", "Fork! The knight attacks the king and the rook. Black has to save the king …"), true);
                        After(1000, delegate
                        {
                            List<Move> replies = Rules.LegalMoves(pos);
                            if (replies.Count == 0) { Success("That's even checkmate!"); return; }
                            board.Green = -1;
                            Show(Rules.Apply(pos, replies[rng.Next(replies.Count)]));
                            forkStage = 1;
                            locked = false;
                            SetTexts(Q("Now take the queen!", "Now take the rook!"), "", true);
                        });
                    }
                    else
                    {
                        if (m.To == forkTarget) { board.Green = m.To; Success(Q("You won the queen with a fork. Great job!", "You won the rook with a fork. Great job!")); }
                        else { board.Red = m.To; Fail(Q("You missed the queen! Try again.", "You missed the rook! Try again.")); }
                    }
                    break;
            }
        }

        int RepeatCount()
        {
            string key = Rules.RepetitionKey(hist[hist.Count - 1]);
            int n = 0;
            foreach (Position p in hist) if (Rules.RepetitionKey(p) == key) n++;
            return n;
        }

        string RepeatText()
        {
            int n = RepeatCount();
            return n <= 1 ? "" : "This position has now appeared " + n + " times.";
        }

        bool CheckRepetition()
        {
            if (Rules.Result(hist, hist.Count - 1) != GameResult.Repetition) return false;
            Success("Draw by threefold repetition! The same position appeared three times – you saved the game with perpetual check.");
            return true;
        }

        void Success(string msg)
        {
            CancelTimer();
            locked = true;
            btnNew.Text = "Next exercise";
            Sounds.Check();
            SetTexts(lTask.Text, msg, true);
            board.Invalidate();
        }

        void Fail(string msg)
        {
            locked = true;
            SetTexts(lTask.Text, L.T(msg) + "\n" + L.T("The exercise starts again …"), false);
            board.Invalidate();
            After(1900, Retry);
        }

        void ShowInfo(string title, string text)
        {
            using (Form f = new Form())
            {
                f.Text = title;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.StartPosition = FormStartPosition.CenterParent;
                f.MaximizeBox = false; f.MinimizeBox = false; f.ShowInTaskbar = false;
                f.BackColor = Gfx.Background;
                f.ForeColor = Pal.Text;
                int w = 620;
                Label t = MakeLabel(20f, FontStyle.Bold, Pal.Text);
                t.Text = title;
                t.Bounds = new Rectangle(24, 18, w - 48, 44);
                Label body = MakeLabel(12f, FontStyle.Regular, Pal.TextSoft);
                body.Text = text;
                Size sz = TextRenderer.MeasureText(text, body.Font, new Size(w - 48, 3000), TextFormatFlags.WordBreak);
                body.Bounds = new Rectangle(24, 70, w - 48, sz.Height + 10);
                Button ok = Dialogs.FlatButton("OK", Pal.Green);
                ok.Bounds = new Rectangle(w - 24 - 140, body.Bottom + 16, 140, 44);
                ok.Click += delegate { f.Close(); };
                f.ClientSize = new Size(w, ok.Bottom + 20);
                L.Track(f);
                body.Text = L.T(text);
                t.Text = L.T(title);
                f.Text = L.T(title);
                sz = TextRenderer.MeasureText(body.Text, body.Font, new Size(w - 48, 3000), TextFormatFlags.WordBreak);
                body.Bounds = new Rectangle(24, 70, w - 48, sz.Height + 10);
                ok.Top = body.Bottom + 16;
                f.ClientSize = new Size(w, ok.Bottom + 20);
                f.Controls.Add(t); f.Controls.Add(body); f.Controls.Add(ok);
                f.AcceptButton = ok;
                f.ShowDialog(this);
            }
        }
    }
}

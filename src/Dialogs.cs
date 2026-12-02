using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Chess
{
    static class Dialogs
    {
        static Form NewDialog(string title, int w, int h)
        {
            Form f = new Form();
            f.Text = title;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.MaximizeBox = false; f.MinimizeBox = false; f.ShowInTaskbar = false;
            f.ClientSize = new Size(w, h);
            f.BackColor = Gfx.Background;
            f.ForeColor = Pal.Text;
            f.Font = new Font("Segoe UI", 11f);
            L.Track(f);
            return f;
        }

        // Toggle buttons: the selected one gets a text color that is readable on its highlight color
        static void ReadableWhenChecked(RadioButton rb)
        {
            EventHandler fix = delegate { rb.ForeColor = rb.Checked ? Pal.TextOn(Pal.View) : Pal.Text; };
            fix(null, EventArgs.Empty);
            rb.CheckedChanged += fix;
        }

        public static Button FlatButton(string text, Color back)
        {
            Button b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = back;
            b.ForeColor = Pal.TextOn(back);
            b.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            b.Cursor = Cursors.Hand;
            return b;
        }

        static Label MakeLabel(string text, int x, int y, int w, int h, float size, FontStyle style)
        {
            Label l = new Label();
            l.Text = text;
            l.Bounds = new Rectangle(x, y, w, h);
            l.Font = new Font("Segoe UI", size, style);
            l.ForeColor = Pal.Text;
            return l;
        }

        public static sbyte AskPromotion(IWin32Window owner, bool white)
        {
            sbyte result = Rules.Q;
            using (Form f = NewDialog("Promotion – choose a piece", 4 * 100 + 10, 110))
            {
                sbyte[] opts = { Rules.Q, Rules.R, Rules.B, Rules.N };
                for (int i = 0; i < opts.Length; i++)
                {
                    sbyte o = opts[i];
                    Button b = new Button();
                    b.Bounds = new Rectangle(5 + i * 100, 5, 95, 100);
                    b.FlatStyle = FlatStyle.Flat;
                    b.BackColor = (i % 2 == 0) ? Gfx.Light : Gfx.Dark;
                    b.Cursor = Cursors.Hand;
                    b.Paint += delegate(object s, PaintEventArgs e)
                    {
                        Gfx.DrawPiece(e.Graphics, (sbyte)(white ? o : -o), new RectangleF(0, 0, b.Width, b.Height), true);
                    };
                    b.Click += delegate { result = o; f.DialogResult = DialogResult.OK; f.Close(); };
                    f.Controls.Add(b);
                }
                f.ShowDialog(owner);
            }
            return result;
        }

        // Returns the entered name, or null if cancelled
        public static string AskName(IWin32Window owner, string defaultName)
        {
            using (Form f = NewDialog("Save game", 440, 160))
            {
                f.Controls.Add(MakeLabel("Name of the game:", 16, 14, 400, 26, 11f, FontStyle.Bold));
                TextBox tb = new TextBox();
                tb.Bounds = new Rectangle(16, 46, 408, 30);
                tb.Font = new Font("Segoe UI", 12f);
                tb.Text = defaultName;
                tb.MaxLength = 80;
                f.Controls.Add(tb);
                Button ok = FlatButton("Save", Pal.Green);
                ok.Bounds = new Rectangle(16, 104, 200, 42);
                ok.DialogResult = DialogResult.OK;
                Button cancel = FlatButton("Cancel", Pal.Btn);
                cancel.Bounds = new Rectangle(224, 104, 200, 42);
                cancel.DialogResult = DialogResult.Cancel;
                f.Controls.Add(ok); f.Controls.Add(cancel);
                f.AcceptButton = ok; f.CancelButton = cancel;
                f.Shown += delegate { tb.Focus(); tb.SelectAll(); };
                if (f.ShowDialog(owner) != DialogResult.OK) return null;
                string name = tb.Text.Trim();
                return name.Length == 0 ? defaultName : name;
            }
        }

        static readonly string[] TrainerColors = { "White", "Black", "Random", "Alternate" };

        // "Your color" row with four toggle buttons (0 White, 1 Black, 2 Random, 3 Alternate)
        static RadioButton[] AddColorChoice(Form f, int y, int current)
        {
            f.Controls.Add(MakeLabel("Your color", 24, y, 472, 26, 12f, FontStyle.Bold));
            RadioButton[] rbs = new RadioButton[TrainerColors.Length];
            for (int i = 0; i < rbs.Length; i++)
            {
                RadioButton rb = new RadioButton();
                rb.Appearance = Appearance.Button;
                rb.FlatStyle = FlatStyle.Flat;
                rb.FlatAppearance.BorderSize = 0;
                rb.FlatAppearance.CheckedBackColor = Pal.View;
                rb.BackColor = Pal.Btn;
                rb.ForeColor = Pal.Text;
                rb.TextAlign = ContentAlignment.MiddleCenter;
                rb.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
                rb.Text = TrainerColors[i];
                rb.Bounds = new Rectangle(24 + i * 120, y + 28, 112, 38);
                rb.Checked = i == current;
                ReadableWhenChecked(rb);
                rb.Cursor = Cursors.Hand;
                rbs[i] = rb;
                f.Controls.Add(rb);
            }
            return rbs;
        }

        static int CheckedIndex(RadioButton[] rbs, int fallback)
        {
            for (int i = 0; i < rbs.Length; i++) if (rbs[i].Checked) return i;
            return fallback;
        }

        // Short color picker shown before a trainer game when the intro is switched off
        public static bool AskTrainerColor(IWin32Window owner, ref int color)
        {
            using (Form f = NewDialog("Personal Trainer", 520, 160))
            {
                RadioButton[] rbs = AddColorChoice(f, 14, color);
                Button ok = FlatButton("Start training", Pal.MenuPurple);
                ok.Bounds = new Rectangle(24, 96, 230, 46);
                ok.DialogResult = DialogResult.OK;
                Button cancel = FlatButton("Cancel", Pal.Btn);
                cancel.Bounds = new Rectangle(266, 96, 230, 46);
                cancel.DialogResult = DialogResult.Cancel;
                f.Controls.Add(ok); f.Controls.Add(cancel);
                f.AcceptButton = ok; f.CancelButton = cancel;
                if (f.ShowDialog(owner) != DialogResult.OK) return false;
                color = CheckedIndex(rbs, color);
                return true;
            }
        }

        // Explains the Personal Trainer before a game. Returns false if the player cancels.
        public static bool ShowTrainerIntro(IWin32Window owner, int currentElo, ref int color, out bool dontShowAgain)
        {
            using (Form f = NewDialog("Personal Trainer", 520, 540))
            {
                Label title = MakeLabel("Personal Trainer", 24, 18, 472, 40, 18f, FontStyle.Bold);
                title.ForeColor = Pal.AccentPurple;
                f.Controls.Add(title);

                Label text = MakeLabel(
                    "The trainer is an opponent that adapts to the way you play.\n\n" +
                    "•  It starts at 800 Elo.\n" +
                    "•  After each of your moves, Stockfish checks how good it was:\n" +
                    "     Excellent +6   ·   Good +3   ·   Inaccuracy −1\n" +
                    "     Mistake −5   ·   Blunder −10\n" +
                    "•  Win a game: +40   ·   Lose: −40   ·   Draw: +5\n" +
                    "•  Its rating is saved, so it keeps adapting game after game.\n" +
                    "•  Choose your color below. No take-backs!\n\n" +
                    "Play your best moves and the trainer grows with you.",
                    24, 66, 472, 250, 11f, FontStyle.Regular);
                text.ForeColor = Pal.TextSoft;
                f.Controls.Add(text);

                Label rating = MakeLabel("Current trainer rating:  " + currentElo + " Elo", 24, 322, 472, 30, 13f, FontStyle.Bold);
                rating.ForeColor = Pal.AccentYellow;
                f.Controls.Add(rating);

                RadioButton[] colorBtns = AddColorChoice(f, 360, color);

                CheckBox dont = new CheckBox();
                dont.Text = "Don't show this again";
                dont.Bounds = new Rectangle(24, 430, 300, 28);
                dont.ForeColor = Pal.TextDim;
                dont.Font = new Font("Segoe UI", 10f);
                f.Controls.Add(dont);

                Button ok = FlatButton("Start training", Pal.MenuPurple);
                ok.Bounds = new Rectangle(24, 474, 230, 48);
                ok.DialogResult = DialogResult.OK;
                Button cancel = FlatButton("Cancel", Pal.Btn);
                cancel.Bounds = new Rectangle(266, 474, 230, 48);
                cancel.DialogResult = DialogResult.Cancel;
                f.Controls.Add(ok); f.Controls.Add(cancel);
                f.AcceptButton = ok; f.CancelButton = cancel;

                bool start = f.ShowDialog(owner) == DialogResult.OK;
                dontShowAgain = start && dont.Checked;
                if (start) color = CheckedIndex(colorBtns, color);
                return start;
            }
        }

        // Explains middlegame / endgame training before it starts. Returns false if the player cancels.
        public static bool ShowTrainingIntro(IWin32Window owner, TrainerKind kind, int currentElo, ref int color, out bool dontShowAgain)
        {
            bool middle = kind == TrainerKind.Middlegame;
            using (Form f = NewDialog(middle ? "Middlegame Training" : "Endgame Training", 520, 540))
            {
                Label title = MakeLabel(middle ? "Middlegame Training" : "Endgame Training", 24, 18, 472, 40, 18f, FontStyle.Bold);
                title.ForeColor = Pal.AccentPurple;
                f.Controls.Add(title);

                string body = middle
                    ? "Skip the opening and jump straight into the middlegame.\n\n" +
                      "•  You start in a random middlegame position – the opening is over, " +
                      "and maybe some pieces have already been traded.\n" +
                      "•  Every position is new: none is ever given to you twice.\n" +
                      "•  Your opponent is your Personal Trainer at its current Elo. This training doesn't change your rating.\n" +
                      "•  When only a few pieces are left (for example just rooks, or a knight each), " +
                      "you can choose to finish the training or play on until the end."
                    : "Practise the most important phase for winning games: the endgame.\n\n" +
                      "•  You start in a random endgame with little material – for example " +
                      "rook vs rook, knight vs bishop or two rooks each, plus some pawns.\n" +
                      "•  Positions are roughly balanced, and none is ever given to you twice.\n" +
                      "•  Your opponent is your Personal Trainer at its current Elo. This training doesn't change your rating.\n" +
                      "•  Play until checkmate or a draw (stalemate, repetition, 50-move rule).";
                Label text = MakeLabel(body, 24, 66, 472, 250, 11f, FontStyle.Regular);
                text.ForeColor = Pal.TextSoft;
                f.Controls.Add(text);

                Label rating = MakeLabel("Current trainer rating:  " + currentElo + " Elo", 24, 322, 472, 30, 13f, FontStyle.Bold);
                rating.ForeColor = Pal.AccentYellow;
                f.Controls.Add(rating);

                RadioButton[] colorBtns = AddColorChoice(f, 360, color);

                CheckBox dont = new CheckBox();
                dont.Text = "Don't show this again";
                dont.Bounds = new Rectangle(24, 430, 300, 28);
                dont.ForeColor = Pal.TextDim;
                dont.Font = new Font("Segoe UI", 10f);
                f.Controls.Add(dont);

                Button ok = FlatButton("Start training", Pal.MenuPurple);
                ok.Bounds = new Rectangle(24, 474, 230, 48);
                ok.DialogResult = DialogResult.OK;
                Button cancel = FlatButton("Cancel", Pal.Btn);
                cancel.Bounds = new Rectangle(266, 474, 230, 48);
                cancel.DialogResult = DialogResult.Cancel;
                f.Controls.Add(ok); f.Controls.Add(cancel);
                f.AcceptButton = ok; f.CancelButton = cancel;

                bool start = f.ShowDialog(owner) == DialogResult.OK;
                dontShowAgain = start && dont.Checked;
                if (start) color = CheckedIndex(colorBtns, color);
                return start;
            }
        }

        // A clickable tile in the design dialog
        class Tile : Control
        {
            public bool Selected;
            public bool Deletable;   // own uploaded design: shows a red × to delete it
            public Action<Graphics, Rectangle> Draw;
            public Rectangle DeleteBox { get { int d = Math.Max(18, Width / 4); return new Rectangle(Width - d - 4, Height - d - 4, d, d); } }

            public Tile()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
                Cursor = Cursors.Hand;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(Gfx.Background);
                Rectangle inner = new Rectangle(4, 4, Width - 8, Height - 8);
                Draw(g, inner);
                if (Deletable)
                {
                    Rectangle x = DeleteBox;
                    using (Brush b = new SolidBrush(Color.FromArgb(210, 60, 50))) g.FillEllipse(b, x);
                    using (Pen w = new Pen(Color.White, Math.Max(2f, x.Width / 8f)))
                    {
                        int m = x.Width / 3;
                        g.DrawLine(w, x.Left + m, x.Top + m, x.Right - m, x.Bottom - m);
                        g.DrawLine(w, x.Right - m, x.Top + m, x.Left + m, x.Bottom - m);
                    }
                }
                if (Selected)
                {
                    using (Pen p = new Pen(Color.FromArgb(129, 182, 76), 4)) g.DrawRectangle(p, 2, 2, Width - 5, Height - 5);
                    float d = Width * 0.3f, x = Width - d - 7, y = 7;
                    using (Brush b = new SolidBrush(Color.FromArgb(129, 182, 76))) g.FillEllipse(b, x, y, d, d);
                    using (Pen p = new Pen(Pal.Text, Math.Max(2f, d / 7f)))
                        g.DrawLines(p, new[] { new PointF(x + d * 0.25f, y + d * 0.52f), new PointF(x + d * 0.43f, y + d * 0.7f), new PointF(x + d * 0.76f, y + d * 0.32f) });
                }
            }
        }

        // Lets the player pick a board and a piece set; returns true if something was changed and saved.
        // Uploading or deleting an own design rebuilds the window (it is opened again).
        public static bool ShowDesign(IWin32Window owner)
        {
            string oldBoard = Theme.Board.Name, oldPieces = Theme.Set.Name;
            bool filesChanged = false;
            while (true)
            {
                DialogResult r = DesignWindow(owner);
                if (r == DialogResult.Retry) { filesChanged = true; continue; }
                if (r == DialogResult.OK) { Theme.Save(); return true; }
                // cancelled: back to the old choice (if it still exists)
                Theme.BoardIndex = 0; Theme.PieceIndex = 0;
                for (int i = 0; i < Theme.Boards.Length; i++) if (Theme.Boards[i].Name == oldBoard) Theme.BoardIndex = i;
                for (int i = 0; i < Theme.Pieces.Length; i++) if (Theme.Pieces[i].Name == oldPieces) Theme.PieceIndex = i;
                if (filesChanged) Theme.Save();
                return filesChanged;
            }
        }

        static DialogResult DesignWindow(IWin32Window owner)
        {
            const int T = 84, G = 8, Cols = 6;
            int boardTiles0 = Theme.Boards.Length + 1, pieceTiles0 = Theme.Pieces.Length + 1;   // + the "Upload" tile
            int boardRows = (boardTiles0 + Cols - 1) / Cols;
            int pieceRows = (pieceTiles0 + Cols - 1) / Cols;
            using (Form f = NewDialog("Design", 24 + Cols * (T + G) + 24 + 300, Math.Max(560, 24 + boardRows * (T + G) + 76 + pieceRows * (T + G) + 16)))
            {
                f.Controls.Add(MakeLabel("Board", 24, 14, 300, 30, 14f, FontStyle.Bold));
                f.Controls.Add(MakeLabel("Pieces", 24, 24 + boardRows * (T + G) + 40, 300, 30, 14f, FontStyle.Bold));

                Panel preview = new Panel();
                preview.Bounds = new Rectangle(24 + Cols * (T + G) + 20, 50, 280, 280);
                preview.BackColor = Gfx.Background;
                typeof(Panel).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .SetValue(preview, true, null);
                sbyte[,] demo =
                {
                    { -4, -2, -6, -5 },
                    { -1, -1, 0, -3 },
                    { 0, 3, 1, 0 },
                    { 4, 5, 6, 2 }
                };
                preview.Paint += delegate(object s, PaintEventArgs e)
                {
                    int sq = preview.Width / 4;
                    for (int r = 0; r < 4; r++)
                        for (int c = 0; c < 4; c++)
                        {
                            Rectangle rc = new Rectangle(c * sq, r * sq, sq, sq);
                            Theme.FillSquare(e.Graphics, rc, (r + c) % 2 == 0);
                            Gfx.DrawPiece(e.Graphics, demo[r, c], rc);
                        }
                };
                f.Controls.Add(preview);
                Label names = MakeLabel("", preview.Left, preview.Bottom + 10, 280, 50, 10.5f, FontStyle.Regular);
                names.ForeColor = Pal.TextSoft;
                f.Controls.Add(names);

                List<Tile> boardTiles = new List<Tile>(), pieceTiles = new List<Tile>();
                Action refresh = delegate
                {
                    for (int i = 0; i < boardTiles.Count; i++) { boardTiles[i].Selected = i == Theme.BoardIndex; boardTiles[i].Invalidate(); }
                    for (int i = 0; i < pieceTiles.Count; i++) { pieceTiles[i].Selected = i == Theme.PieceIndex; pieceTiles[i].Invalidate(); }
                    names.Text = L.T("Board:") + "  " + L.T(Theme.Board.Name) + "\n" + L.T("Pieces:") + "  " + L.T(Theme.Set.Name);
                    preview.Invalidate();
                };
                Action reopen = delegate { f.DialogResult = DialogResult.Retry; f.Close(); };
                Action uploadBoard = delegate
                {
                    BoardTheme added = UploadBoard(f);
                    if (added == null) return;
                    Theme.BoardIndex = Array.IndexOf(Theme.Boards, added);
                    reopen();
                };
                Action uploadPieces = delegate
                {
                    PieceSet added = UploadPieces(f);
                    if (added == null) return;
                    Theme.PieceIndex = Array.IndexOf(Theme.Pieces, added);
                    reopen();
                };
                ToolTip tips = new ToolTip();

                // ----- Boards (built-in, then your own), then the Upload tile -----
                for (int i = 0; i <= Theme.Boards.Length; i++)
                {
                    int k = i;
                    Tile t = new Tile();
                    t.Bounds = new Rectangle(24 + (i % Cols) * (T + G), 50 + (i / Cols) * (T + G), T, T);
                    if (k == Theme.Boards.Length)
                    {
                        t.Draw = DrawUploadTile;
                        t.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) uploadBoard(); };
                        tips.SetToolTip(t, L.T("Upload your own board (one square picture: PNG, JPG or BMP)"));
                        f.Controls.Add(t);
                        continue;
                    }
                    BoardTheme bt = Theme.Boards[k];
                    t.Deletable = CustomArt.IsCustom(bt);
                    t.Draw = delegate(Graphics g, Rectangle r)
                    {
                        int h = r.Width / 2;
                        for (int q = 0; q < 4; q++)
                            Theme.FillSquare(g, new Rectangle(r.X + (q % 2) * h, r.Y + (q / 2) * h, h, h), (q == 0 || q == 3), bt);
                    };
                    t.MouseClick += delegate(object s, MouseEventArgs e)
                    {
                        if (e.Button != MouseButtons.Left) return;
                        if (t.Deletable && t.DeleteBox.Contains(e.Location))
                        {
                            if (Msg.Show(f, L.F("Delete your board \"{0}\"?\n\nThe picture is removed from the app. This can't be undone.", L.T(bt.Name)),
                                         "Delete board", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                            CustomArt.Delete(bt);
                            reopen();
                            return;
                        }
                        Theme.BoardIndex = k; refresh();
                    };
                    tips.SetToolTip(t, L.T(bt.Name) + (t.Deletable ? "  " + L.T("(click × to delete)") : ""));
                    boardTiles.Add(t);
                    f.Controls.Add(t);
                }

                // ----- Piece sets, then the Upload tile -----
                int py = 24 + boardRows * (T + G) + 76;
                for (int i = 0; i <= Theme.Pieces.Length; i++)
                {
                    int k = i;
                    Tile t = new Tile();
                    t.Bounds = new Rectangle(24 + (i % Cols) * (T + G), py + (i / Cols) * (T + G), T, T);
                    if (k == Theme.Pieces.Length)
                    {
                        t.Draw = DrawUploadTile;
                        t.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) uploadPieces(); };
                        tips.SetToolTip(t, L.T("Upload your own pieces (12 PNG files: wK wQ wR wB wN wP bK bQ bR bB bN bP)"));
                        f.Controls.Add(t);
                        continue;
                    }
                    PieceSet ps = Theme.Pieces[k];
                    t.Deletable = CustomArt.IsCustom(ps);
                    t.Draw = delegate(Graphics g, Rectangle r)
                    {
                        Theme.FillSquare(g, r, true);
                        int h = r.Width / 2;
                        if (ps.Look == PieceLook.Invisible)
                        {
                            using (System.Drawing.Drawing2D.GraphicsPath ghost = Gfx.GlyphPath(Gfx.Outline[4], new RectangleF(r.X + 4, r.Y + 2, r.Width - 8, r.Height - 8), System.Drawing.Drawing2D.FillMode.Alternate))
                            using (Pen dash = new Pen(Color.FromArgb(150, 90, 90, 90), 1.5f))
                            {
                                dash.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;
                                g.DrawPath(dash, ghost);
                            }
                            return;
                        }
                        Theme.DrawStyledPiece(g, Rules.N, new RectangleF(r.X - 8, r.Y + h * 0.2f, h + 18, h + 18), ps);
                        Theme.DrawStyledPiece(g, (sbyte)-Rules.N, new RectangleF(r.X + h - 10, r.Y + h * 0.2f, h + 18, h + 18), ps);
                    };
                    t.MouseClick += delegate(object s, MouseEventArgs e)
                    {
                        if (e.Button != MouseButtons.Left) return;
                        if (t.Deletable && t.DeleteBox.Contains(e.Location))
                        {
                            if (Msg.Show(f, L.F("Delete your pieces \"{0}\"?\n\nThe pictures are removed from the app. This can't be undone.", L.T(ps.Name)),
                                         "Delete pieces", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                            CustomArt.Delete(ps);
                            reopen();
                            return;
                        }
                        bool wasInvisible = Theme.Set.Look == PieceLook.Invisible;
                        Theme.PieceIndex = k;
                        if (Theme.Set.Look == PieceLook.Real3D) Render3D.Warmup(Theme.Set.White1, Theme.Set.Black1);
                        refresh();
                        if (Theme.Set.Look == PieceLook.Invisible && !wasInvisible && Theme.ShowInvisibleInfo)
                        {
                            bool dontShow;
                            Msg.ShowWithCheck(f,
                                "Invisible pieces\n\n" +
                                "With this set the pieces are NOT shown on the board – the squares stay empty. " +
                                "You have to remember where every piece is, like playing blindfold.\n\n" +
                                "You still play normally: click the square of one of your pieces, and its legal moves are shown. " +
                                "Captured pieces and the promotion choice stay visible.\n\n" +
                                "Choose another piece set at any time to see the pieces again.",
                                "Invisible pieces", "Don't show this again", out dontShow);
                            if (dontShow) { Theme.ShowInvisibleInfo = false; Theme.Save(); }
                        }
                    };
                    tips.SetToolTip(t, L.T(ps.Name) + (t.Deletable ? "  " + L.T("(click × to delete)") : ""));
                    pieceTiles.Add(t);
                    f.Controls.Add(t);
                }

                Button ok = FlatButton("Save", Pal.Green);
                ok.Bounds = new Rectangle(preview.Left, f.ClientSize.Height - 66, 135, 46);
                ok.DialogResult = DialogResult.OK;
                Button cancel = FlatButton("Cancel", Pal.Btn);
                cancel.Bounds = new Rectangle(preview.Left + 145, f.ClientSize.Height - 66, 135, 46);
                cancel.DialogResult = DialogResult.Cancel;
                f.Controls.Add(ok); f.Controls.Add(cancel);
                f.AcceptButton = ok; f.CancelButton = cancel;

                // Upload buttons: your own board / pieces as image files
                int uploadX = 24 + Cols * (T + G) - G - 150;
                Button upBoard = FlatButton("Upload board…", Pal.Btn);
                upBoard.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                upBoard.Bounds = new Rectangle(uploadX, 14, 150, 30);
                upBoard.Click += delegate { uploadBoard(); };
                Button upPieces = FlatButton("Upload pieces…", Pal.Btn);
                upPieces.Font = upBoard.Font;
                upPieces.Bounds = new Rectangle(uploadX, 24 + boardRows * (T + G) + 40, 150, 30);
                upPieces.Click += delegate { uploadPieces(); };
                f.Controls.Add(upBoard); f.Controls.Add(upPieces);
                tips.SetToolTip(upBoard, L.T("One square picture of the whole 8x8 board (PNG, JPG or BMP), light square top-left"));
                tips.SetToolTip(upPieces, L.T("12 PNG pictures with transparent background, named wK wQ wR wB wN wP bK bQ bR bB bN bP"));
                Label fmt = MakeLabel("Own designs:\nBoard = 1 square picture of the whole board (PNG, JPG or BMP).\n" +
                                      "Pieces = 12 PNG files named wK, wQ, wR, wB, wN, wP, bK, bQ, bR, bB, bN, bP.\n" +
                                      "Click the red × on your own design to delete it.",
                                      preview.Left, preview.Bottom + 64, 280, 110, 9f, FontStyle.Regular);
                fmt.ForeColor = Pal.TextDim;
                f.Controls.Add(fmt);

                refresh();
                return f.ShowDialog(owner);
            }
        }

        // The "Upload" tile: dashed frame with a plus sign
        static void DrawUploadTile(Graphics g, Rectangle r)
        {
            using (Pen dash = new Pen(Pal.TextDim, 2f))
            using (Font f = new Font("Segoe UI", 9f, FontStyle.Bold))
            using (Font plus = new Font("Segoe UI", 20f, FontStyle.Bold))
            using (Brush b = new SolidBrush(Pal.TextDim))
            using (StringFormat sf = new StringFormat())
            {
                dash.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;
                g.DrawRectangle(dash, r.X + 2, r.Y + 2, r.Width - 5, r.Height - 5);
                sf.Alignment = StringAlignment.Center;
                g.DrawString("+", plus, b, new RectangleF(r.X, r.Y + 4, r.Width, r.Height / 2f + 6), sf);
                g.DrawString(L.T("Upload"), f, b, new RectangleF(r.X, r.Y + r.Height * 0.58f, r.Width, 20), sf);
            }
        }

        static BoardTheme UploadBoard(IWin32Window owner)
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = "Upload your board – one square picture of the whole board (PNG, JPG, BMP)";
                d.Filter = CustomArt.BoardFormats;
                if (d.ShowDialog(owner) != DialogResult.OK) return null;
                BoardTheme added;
                string err = CustomArt.ImportBoard(d.FileName, out added);
                if (err != null) { Msg.Show(owner, err, "Upload board", MessageBoxButtons.OK, MessageBoxIcon.Warning); return null; }
                return added;
            }
        }

        static PieceSet UploadPieces(IWin32Window owner)
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = "Upload your pieces – select all 12 PNG files (wK, wQ, … bP)";
                d.Filter = CustomArt.PieceFormats;
                d.Multiselect = true;
                if (d.ShowDialog(owner) != DialogResult.OK) return null;
                PieceSet added;
                string err = CustomArt.ImportPieces(d.FileNames, out added);
                if (err != null) { Msg.Show(owner, err, "Upload pieces", MessageBoxButtons.OK, MessageBoxIcon.Warning); return null; }
                return added;
            }
        }

        // Shows all color themes as small previews; returns the chosen one or null
        static ColorTheme PickTheme(IWin32Window owner, ColorTheme current)
        {
            const int W = 220, H = 120, G = 14, Cols = 3;
            int rows = (ColorTheme.All.Length + Cols - 1) / Cols;
            ColorTheme result = null;
            using (Form f = NewDialog("Color theme", 24 * 2 + Cols * (W + G) - G, 70 + rows * (H + G) + 70))
            {
                f.Controls.Add(MakeLabel("Color theme", 24, 14, 400, 36, 16f, FontStyle.Bold));
                for (int i = 0; i < ColorTheme.All.Length; i++)
                {
                    ColorTheme t = ColorTheme.All[i];
                    Panel p = new Panel();
                    p.Bounds = new Rectangle(24 + (i % Cols) * (W + G), 60 + (i / Cols) * (H + G), W, H);
                    p.Cursor = Cursors.Hand;
                    p.Paint += delegate(object s, PaintEventArgs e)
                    {
                        Graphics g = e.Graphics;
                        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        Color back = t.BackgroundOrDefault;
                        using (Brush b = new SolidBrush(back)) g.FillRectangle(b, 0, 0, W, H);
                        // the five button colors as small bars
                        Color[] cs = t.ButtonsOrDefault;
                        int bw = (W - 24 - 4 * 6) / 5;
                        for (int k = 0; k < 5; k++)
                            using (Brush b = new SolidBrush(cs[k])) g.FillRectangle(b, 12 + k * (bw + 6), 52, bw, 34);
                        using (Font fn = new Font("Segoe UI", 12f, FontStyle.Bold))
                        using (Brush tb = new SolidBrush(Pal.TextOn(back)))
                            g.DrawString(L.T(t.Name), fn, tb, 10, 12);
                        bool sel = current != null && current.Name == t.Name;
                        using (Pen pen = new Pen(sel ? Color.FromArgb(129, 182, 76) : Color.FromArgb(90, 128, 128, 128), sel ? 5 : 1))
                            g.DrawRectangle(pen, sel ? 2 : 0, sel ? 2 : 0, W - (sel ? 5 : 1), H - (sel ? 5 : 1));
                    };
                    p.Click += delegate { result = t; f.DialogResult = DialogResult.OK; f.Close(); };
                    new ToolTip().SetToolTip(p, L.T(t.Name));
                    f.Controls.Add(p);
                }
                Button cancel = FlatButton("Cancel", Pal.Btn);
                cancel.Bounds = new Rectangle(f.ClientSize.Width - 24 - 150, f.ClientSize.Height - 62, 150, 44);
                cancel.DialogResult = DialogResult.Cancel;
                f.Controls.Add(cancel);
                f.CancelButton = cancel;
                return f.ShowDialog(owner) == DialogResult.OK ? result : null;
            }
        }

        // Converts hue (0-360), saturation and lightness (0-1) to a color
        static Color Hsl(double h, double s, double l)
        {
            double c = (1 - Math.Abs(2 * l - 1)) * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = l - c / 2;
            double r = 0, g = 0, b = 0;
            if (h < 60) { r = c; g = x; } else if (h < 120) { r = x; g = c; } else if (h < 180) { g = c; b = x; }
            else if (h < 240) { g = x; b = c; } else if (h < 300) { r = x; b = c; } else { r = c; b = x; }
            return Color.FromArgb((int)((r + m) * 255), (int)((g + m) * 255), (int)((b + m) * 255));
        }

        // Large color palette (18 hues x 8 shades + 18 grays). result = null means "Default".
        // Returns false if cancelled.
        public static bool PickColor(IWin32Window owner, string title, Color? current, Color defaultColor, out Color? result)
        {
            const int Cols = 18, Rows = 9, S = 28, G = 4;
            Color? chosen = current;
            using (Form f = NewDialog(title, 24 * 2 + Cols * (S + G) - G, 24 + Rows * (S + G) + 150))
            {
                Panel preview = new Panel();
                preview.Bounds = new Rectangle(24, 24 + Rows * (S + G) + 10, 70, 44);
                f.Controls.Add(preview);
                Label name = MakeLabel("", 104, preview.Top + 10, 300, 26, 11f, FontStyle.Regular);
                f.Controls.Add(name);
                Action show = delegate
                {
                    preview.BackColor = chosen ?? defaultColor;
                    name.Text = chosen.HasValue ? Pal.ToText(chosen) : "Default";
                };

                List<Panel> swatches = new List<Panel>();
                for (int r = 0; r < Rows; r++)
                    for (int c = 0; c < Cols; c++)
                    {
                        Color col;
                        if (r == Rows - 1) { int v = (int)(c * 255.0 / (Cols - 1)); col = Color.FromArgb(v, v, v); } // grays
                        else
                        {
                            double l = new[] { 0.12, 0.2, 0.3, 0.4, 0.52, 0.64, 0.76, 0.88 }[r];
                            double sat = r == 0 || r == 7 ? 0.55 : 0.7;
                            col = Hsl(c * 360.0 / Cols, sat, l);
                        }
                        Panel p = new Panel();
                        p.Bounds = new Rectangle(24 + c * (S + G), 20 + r * (S + G), S, S);
                        p.BackColor = col;
                        p.Cursor = Cursors.Hand;
                        Color picked = col;
                        p.Click += delegate { chosen = picked; show(); foreach (Panel q in swatches) q.Invalidate(); };
                        p.Paint += delegate(object s, PaintEventArgs e)
                        {
                            if (chosen.HasValue && chosen.Value.ToArgb() == picked.ToArgb())
                                using (Pen pen = new Pen(Pal.TextOn(picked), 3)) e.Graphics.DrawRectangle(pen, 1, 1, S - 3, S - 3);
                        };
                        swatches.Add(p);
                        f.Controls.Add(p);
                    }

                int by = f.ClientSize.Height - 66;
                Button def = FlatButton("Default", Pal.Btn);
                def.Bounds = new Rectangle(24, by, 150, 46);
                def.Click += delegate { chosen = null; show(); foreach (Panel q in swatches) q.Invalidate(); };
                Button ok = FlatButton("OK", Pal.Green);
                ok.Bounds = new Rectangle(f.ClientSize.Width - 24 - 310, by, 150, 46);
                ok.DialogResult = DialogResult.OK;
                Button cancel = FlatButton("Cancel", Pal.Btn);
                cancel.Bounds = new Rectangle(f.ClientSize.Width - 24 - 150, by, 150, 46);
                cancel.DialogResult = DialogResult.Cancel;
                f.Controls.Add(def); f.Controls.Add(ok); f.Controls.Add(cancel);
                f.AcceptButton = ok; f.CancelButton = cancel;
                show();

                bool accepted = f.ShowDialog(owner) == DialogResult.OK;
                result = accepted ? chosen : current;
                return accepted;
            }
        }

        // One color per group of buttons; colors[] = green, blue, purple, brown, gray (null = default)
        static void ShowButtonColors(IWin32Window owner, Color?[] colors)
        {
            string[] names = { "Play a Friend, Save, Open", "Play the Computer, Review", "Personal Trainer, Middlegame, Endgame",
                               "Saved Games", "All other buttons" };
            Color[] defaults = { Pal.Green, Pal.MenuBlue, Pal.MenuPurple, Pal.MenuBrown, Pal.Btn };
            // the defaults above already include custom colors; work out the real defaults by temporarily clearing them
            Color?[] saved = { Pal.CustomGreen, Pal.CustomBlue, Pal.CustomPurple, Pal.CustomBrown, Pal.CustomGray };
            Pal.CustomGreen = Pal.CustomBlue = Pal.CustomPurple = Pal.CustomBrown = Pal.CustomGray = null;
            defaults = new[] { Pal.Green, Pal.MenuBlue, Pal.MenuPurple, Pal.MenuBrown, Pal.Btn };
            Pal.CustomGreen = saved[0]; Pal.CustomBlue = saved[1]; Pal.CustomPurple = saved[2]; Pal.CustomBrown = saved[3]; Pal.CustomGray = saved[4];

            Color?[] work = (Color?[])colors.Clone();
            using (Form f = NewDialog("Button colors", 520, 110 + names.Length * 62 + 70))
            {
                f.Controls.Add(MakeLabel("Button colors", 24, 16, 472, 36, 16f, FontStyle.Bold));
                Label hint = MakeLabel("Click a button to choose its color.", 24, 54, 472, 24, 10f, FontStyle.Regular);
                hint.ForeColor = Pal.TextDim;
                f.Controls.Add(hint);
                for (int i = 0; i < names.Length; i++)
                {
                    int k = i;
                    Button b = FlatButton(names[i], work[i] ?? defaults[i]);
                    b.Bounds = new Rectangle(24, 90 + i * 62, 472, 52);
                    b.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
                    b.Click += delegate
                    {
                        Color? picked;
                        if (PickColor(f, names[k], work[k], defaults[k], out picked))
                        {
                            work[k] = picked;
                            b.BackColor = picked ?? defaults[k];
                            b.ForeColor = Pal.TextOn(b.BackColor);
                        }
                    };
                    f.Controls.Add(b);
                }
                int by = f.ClientSize.Height - 66;
                Button reset = FlatButton("Reset all", Pal.Btn);
                reset.Bounds = new Rectangle(24, by, 150, 46);
                reset.Click += delegate
                {
                    for (int i = 0; i < work.Length; i++) work[i] = null;
                    int n = 0;
                    foreach (Control c in f.Controls)
                        if (c is Button && c.Top >= 90 && c.Top < 90 + names.Length * 62)
                        { c.BackColor = defaults[n]; c.ForeColor = Pal.TextOn(defaults[n]); n++; }
                };
                Button ok = FlatButton("OK", Pal.Green);
                ok.Bounds = new Rectangle(186, by, 150, 46);
                ok.DialogResult = DialogResult.OK;
                Button cancel = FlatButton("Cancel", Pal.Btn);
                cancel.Bounds = new Rectangle(346, by, 150, 46);
                cancel.DialogResult = DialogResult.Cancel;
                f.Controls.Add(reset); f.Controls.Add(ok); f.Controls.Add(cancel);
                f.AcceptButton = ok; f.CancelButton = cancel;
                if (f.ShowDialog(owner) == DialogResult.OK)
                    for (int i = 0; i < work.Length; i++) colors[i] = work[i];
            }
        }

        // General settings (gear button). Returns true if something was saved.
        public static bool ShowSettings(IWin32Window owner)
        {
            using (Form f = NewDialog("Settings", 520, 560))
            {
                f.Controls.Add(MakeLabel("Settings", 24, 16, 250, 40, 18f, FontStyle.Bold));

                // one button switches between dark and light mode
                bool dark = Pal.Dark;
                Button mode = FlatButton("", Pal.Btn);
                mode.Bounds = new Rectangle(296, 18, 200, 38);
                Action showMode = delegate
                {
                    mode.Text = dark ? "☾  Dark mode" : "☀  Light mode";
                    mode.BackColor = dark ? Color.FromArgb(28, 28, 34) : Color.FromArgb(250, 236, 180);
                    mode.ForeColor = dark ? Color.White : Color.FromArgb(60, 45, 0);
                };
                mode.Click += delegate { dark = !dark; showMode(); };
                showMode();
                new ToolTip().SetToolTip(mode, L.T("Click to switch between dark and light mode"));
                f.Controls.Add(mode);

                Func<string, string, bool, int, CheckBox> option = delegate(string title, string hint, bool on, int y)
                {
                    CheckBox cb = new CheckBox();
                    cb.Text = title;
                    cb.Checked = on;
                    cb.Bounds = new Rectangle(24, y, 380, 30);
                    cb.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
                    cb.ForeColor = Pal.Text;
                    cb.Cursor = Cursors.Hand;
                    f.Controls.Add(cb);
                    Label h = MakeLabel(hint, 46, y + 30, 450, 22, 9.5f, FontStyle.Regular);
                    h.ForeColor = Pal.TextDim;
                    f.Controls.Add(h);
                    return cb;
                };

                CheckBox check = option("Sound when a king is in check", "Plays a short chime after every move that gives check.", Theme.SoundCheck, 70);
                CheckBox capture = option("Sound when a piece is captured", "Plays a short \"clack\" when a piece is taken.", Theme.SoundCapture, 130);
                CheckBox last = option("Highlight the last move", "Marks the square the opponent's piece just moved to.", Theme.HighlightLastMove, 190);

                Button testCheck = FlatButton("▶ Test", Pal.Btn);
                testCheck.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                testCheck.Bounds = new Rectangle(410, 70, 86, 30);
                testCheck.Click += delegate { Sounds.PreviewCheck(); };
                Button testCapture = FlatButton("▶ Test", Pal.Btn);
                testCapture.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                testCapture.Bounds = new Rectangle(410, 130, 86, 30);
                testCapture.Click += delegate { Sounds.PreviewCapture(); };
                f.Controls.Add(testCheck); f.Controls.Add(testCapture);

                // ----- Colors: own background color and button colors -----
                f.Controls.Add(MakeLabel("Colors", 24, 252, 300, 30, 13f, FontStyle.Bold));
                Color? bg = Pal.CustomBackground;
                Color?[] btnColors = { Pal.CustomGreen, Pal.CustomBlue, Pal.CustomPurple, Pal.CustomBrown, Pal.CustomGray };

                Button bgButton = FlatButton("Background color", Pal.Btn);
                bgButton.Bounds = new Rectangle(24, 288, 472, 44);
                bgButton.Paint += delegate(object s, PaintEventArgs e)
                {
                    Color c = bg ?? (dark ? Color.FromArgb(8, 8, 8) : Color.FromArgb(250, 250, 248));
                    using (Brush b = new SolidBrush(c)) e.Graphics.FillRectangle(b, 10, 11, 22, 22);
                    using (Pen p = new Pen(Pal.TextOn(bgButton.BackColor))) e.Graphics.DrawRectangle(p, 10, 11, 22, 22);
                };
                bgButton.Click += delegate
                {
                    Color? picked;
                    if (PickColor(f, "Background color", bg, dark ? Color.FromArgb(8, 8, 8) : Color.FromArgb(250, 250, 248), out picked))
                    { bg = picked; bgButton.Invalidate(); }
                };
                Button colorsButton = FlatButton("Button colors…", Pal.Btn);
                colorsButton.Bounds = new Rectangle(24, 340, 472, 44);
                colorsButton.Click += delegate { ShowButtonColors(f, btnColors); };
                f.Controls.Add(bgButton); f.Controls.Add(colorsButton);

                // ----- Color theme: ready-made palettes -----
                Button themeButton = FlatButton("", Pal.Btn);
                themeButton.Bounds = new Rectangle(24, 392, 472, 44);
                Action showTheme = delegate
                {
                    ColorTheme current = ColorTheme.Find(dark, bg, btnColors);
                    themeButton.Text = L.T("Color theme:") + "  " + L.T(current != null ? current.Name : "Custom");
                };
                themeButton.Click += delegate
                {
                    ColorTheme picked = PickTheme(f, ColorTheme.Find(dark, bg, btnColors));
                    if (picked == null) return;
                    dark = picked.Dark;
                    bg = picked.Background;
                    for (int i = 0; i < 5; i++) btnColors[i] = picked.Buttons[i];
                    showMode();
                    showTheme();
                    bgButton.Invalidate();
                };
                mode.Click += delegate { showTheme(); };
                colorsButton.Click += delegate { showTheme(); };
                bgButton.Click += delegate { showTheme(); };
                showTheme();
                new ToolTip().SetToolTip(themeButton, L.T("Choose a ready-made color palette"));
                f.Controls.Add(themeButton);
                Label colorHint = MakeLabel("\"Default\" in the color window brings back the normal dark / light colors.", 24, 442, 472, 22, 9.5f, FontStyle.Regular);
                colorHint.ForeColor = Pal.TextDim;
                f.Controls.Add(colorHint);

                Button ok = FlatButton("Save", Pal.Green);
                ok.Bounds = new Rectangle(24, 490, 230, 48);
                ok.DialogResult = DialogResult.OK;
                Button cancel = FlatButton("Cancel", Pal.Btn);
                cancel.Bounds = new Rectangle(266, 490, 230, 48);
                cancel.DialogResult = DialogResult.Cancel;
                f.Controls.Add(ok); f.Controls.Add(cancel);
                f.AcceptButton = ok; f.CancelButton = cancel;

                if (f.ShowDialog(owner) != DialogResult.OK) return false;
                Theme.SoundCheck = check.Checked;
                Theme.SoundCapture = capture.Checked;
                Theme.HighlightLastMove = last.Checked;
                Pal.Dark = dark;
                Pal.CustomBackground = bg;
                Pal.CustomGreen = btnColors[0];
                Pal.CustomBlue = btnColors[1];
                Pal.CustomPurple = btnColors[2];
                Pal.CustomBrown = btnColors[3];
                Pal.CustomGray = btnColors[4];
                Theme.Save();
                return true;
            }
        }

        // Explains what the "!!" badge means
        public static void ShowBrilliantInfo(IWin32Window owner)
        {
            using (Form f = NewDialog("Brilliant moves", 520, 440))
            {
                BrilliantBadge badge = new BrilliantBadge();
                badge.Bounds = new Rectangle(24, 18, 44, 44);
                badge.Cursor = Cursors.Default;
                f.Controls.Add(badge);
                Label title = MakeLabel("Brilliant moves", 78, 22, 400, 40, 18f, FontStyle.Bold);
                title.ForeColor = Gfx.Brilliant;
                f.Controls.Add(title);

                Label text = MakeLabel(
                    "When you play a move that Stockfish rates as brilliant, it gets this badge " +
                    "on the board and \"Brilliant move!!\" appears at the top.\n\n" +
                    "A move is brilliant when:\n" +
                    "•  you sacrifice material (at least about a knight or bishop),\n" +
                    "•  Stockfish confirms it is the best move and you are not worse afterwards,\n" +
                    "•  and you weren't already winning easily anyway – unless the sacrifice " +
                    "forces mate faster than any other move.\n\n" +
                    "It works in every mode: Play a Friend, Play the Computer and Personal Trainer. " +
                    "Only moves played by people are rated, and the badge stays in saved games.",
                    24, 74, 472, 290, 11f, FontStyle.Regular);
                text.ForeColor = Pal.TextSoft;
                f.Controls.Add(text);

                if (!Stockfish.Available)
                {
                    Label warn = MakeLabel("Stockfish was not found, so moves can't be rated right now.", 24, 340, 472, 26, 10f, FontStyle.Italic);
                    warn.ForeColor = Pal.AccentOrange;
                    f.Controls.Add(warn);
                }

                Button ok = FlatButton("Got it", Gfx.Brilliant);
                ok.Bounds = new Rectangle(145, 378, 230, 46);
                ok.DialogResult = DialogResult.OK;
                f.Controls.Add(ok);
                f.AcceptButton = ok; f.CancelButton = ok;
                f.ShowDialog(owner);
            }
        }

        // Your statistics. Games against a friend are not counted.
        public static void ShowStats(IWin32Window owner, PlayerStats s, int rating)
        {
            using (Form f = NewDialog("Stats", 460, 590))
            {
                f.Controls.Add(MakeLabel("Your stats", 24, 16, 400, 40, 18f, FontStyle.Bold));
                string[] names = { "Your rating", "Brilliant", "Wins vs Computer", "Losses vs Computer",
                                   "Wins vs Personal Trainer", "Losses vs Personal Trainer",
                                   "Middlegame finished as win", "Endgame finished as win", "Favorite color" };
                string[] values = { rating + " Elo", s.Brilliant.ToString(), s.TotalCpuWins.ToString(),
                                    s.TotalCpuLosses.ToString(), s.TrainerWins.ToString(), s.TrainerLosses.ToString(),
                                    s.MiddleWins.ToString(), s.EndWins.ToString(), s.FavoriteColor };
                Color[] colors = { Pal.AccentYellow, Gfx.Brilliant, Pal.AccentGreen, Pal.AccentRed,
                                   Pal.AccentGreen, Pal.AccentRed, Pal.Text, Pal.Text, Pal.AccentBlue };
                for (int i = 0; i < names.Length; i++)
                {
                    int y = 68 + i * 42;
                    Label n = MakeLabel(names[i] + ":", 24, y, 290, 34, 12f, FontStyle.Regular);
                    n.ForeColor = Pal.TextSoft;
                    Label v = MakeLabel(values[i], 300, y, 136, 34, 13f, FontStyle.Bold);
                    v.TextAlign = ContentAlignment.TopRight;
                    v.ForeColor = colors[i];
                    f.Controls.Add(n); f.Controls.Add(v);
                }
                Label games = MakeLabel(s.WhiteGames + " games as White  ·  " + s.BlackGames + " games as Black",
                                        24, 68 + names.Length * 42 - 8, 412, 22, 9.5f, FontStyle.Regular);
                games.TextAlign = ContentAlignment.TopRight;
                games.ForeColor = Pal.TextFaint;
                f.Controls.Add(games);

                Label note = MakeLabel("Your rating is the Elo of your Personal Trainer – it adapts to how you play. " +
                                       "Games against a friend are not counted.", 24, 470, 412, 44, 9.5f, FontStyle.Italic);
                note.ForeColor = Pal.TextFaint;
                f.Controls.Add(note);

                Button ok = FlatButton("Close", Pal.Btn);
                ok.Bounds = new Rectangle(115, 524, 230, 46);
                ok.DialogResult = DialogResult.OK;
                f.Controls.Add(ok);
                f.AcceptButton = ok; f.CancelButton = ok;
                f.ShowDialog(owner);
            }
        }

        // Pop-up after a game that changed your rating: "Elo increase +40" in big yellow letters
        public static void ShowEloChange(IWin32Window owner, int before, int after, string reason)
        {
            int d = after - before;
            using (Form f = NewDialog("Your Elo", 420, 290))
            {
                Label title = MakeLabel(d > 0 ? "Elo increase" : d < 0 ? "Elo decrease" : "Elo unchanged", 20, 18, 380, 36, 16f, FontStyle.Bold);
                title.TextAlign = ContentAlignment.MiddleCenter;
                f.Controls.Add(title);
                Label big = MakeLabel(d > 0 ? "+" + d : d < 0 ? "−" + (-d) : "±0", 20, 56, 380, 76, 40f, FontStyle.Bold);
                big.TextAlign = ContentAlignment.MiddleCenter;
                big.ForeColor = d > 0 ? Pal.AccentYellow : d < 0 ? Pal.AccentRed : Pal.TextSoft;
                f.Controls.Add(big);
                Label line = MakeLabel(before + " → " + after + " Elo", 20, 136, 380, 30, 14f, FontStyle.Bold);
                line.TextAlign = ContentAlignment.MiddleCenter;
                f.Controls.Add(line);
                Label why = MakeLabel(reason, 20, 170, 380, 44, 10f, FontStyle.Regular);
                why.TextAlign = ContentAlignment.TopCenter;
                why.ForeColor = Pal.TextSoft;
                f.Controls.Add(why);
                Button ok = FlatButton("OK", d >= 0 ? Pal.Green : Pal.Btn);
                ok.Bounds = new Rectangle(110, 224, 200, 46);
                ok.DialogResult = DialogResult.OK;
                f.Controls.Add(ok);
                f.AcceptButton = ok; f.CancelButton = ok;
                f.ShowDialog(owner);
            }
        }

        // Small gear in the game screen: settings that apply only to the current mode
        public static bool ShowModeSettings(IWin32Window owner, string modeKey, string modeTitle)
        {
            using (Form f = NewDialog(L.T(modeTitle) + " – " + L.T("settings"), 460, 250))
            {
                f.Controls.Add(MakeLabel(L.T(modeTitle), 24, 16, 412, 36, 16f, FontStyle.Bold));
                CheckBox bar = new CheckBox();
                bar.Text = "Show the evaluation bar";
                bar.Checked = Theme.EvalBar(modeKey);
                bar.Bounds = new Rectangle(24, 66, 412, 30);
                bar.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
                bar.ForeColor = Pal.Text;
                bar.Cursor = Cursors.Hand;
                f.Controls.Add(bar);
                Label hint = MakeLabel("A bar next to the board shows who is better according to Stockfish, " +
                                       "e.g. +1.5 (White is better) or M3 (mate in 3). Only for this mode.",
                                       46, 98, 390, 60, 9.5f, FontStyle.Regular);
                hint.ForeColor = Pal.TextDim;
                f.Controls.Add(hint);
                if (!Stockfish.Available)
                {
                    Label warn = MakeLabel("Stockfish was not found – the built-in engine estimates instead.", 24, 158, 412, 22, 9.5f, FontStyle.Italic);
                    warn.ForeColor = Pal.AccentOrange;
                    f.Controls.Add(warn);
                }
                Button ok = FlatButton("OK", Pal.Green);
                ok.Bounds = new Rectangle(24, 188, 200, 44);
                ok.DialogResult = DialogResult.OK;
                Button cancel = FlatButton("Cancel", Pal.Btn);
                cancel.Bounds = new Rectangle(236, 188, 200, 44);
                cancel.DialogResult = DialogResult.Cancel;
                f.Controls.Add(ok); f.Controls.Add(cancel);
                f.AcceptButton = ok; f.CancelButton = cancel;
                if (f.ShowDialog(owner) != DialogResult.OK) return false;
                Theme.SetEvalBar(modeKey, bar.Checked);
                Theme.Save();
                return true;
            }
        }

        // Pick the opening the computer should play. Returns null if cancelled.
        public static Opening AskOpening(IWin32Window owner, Opening last)
        {
            using (Form f = NewDialog("Openings", 760, 600))
            {
                f.Controls.Add(MakeLabel("Which opening should the computer play?", 24, 14, 712, 36, 16f, FontStyle.Bold));
                Label sub = MakeLabel("The computer always plays the standard lines of the opening and sticks to its ideas for the " +
                                      "first 12 moves. After that it plays like your Personal Trainer (" +
                                      TrainerProfile.Load().Elo + " Elo).", 24, 50, 712, 40, 10f, FontStyle.Regular);
                sub.ForeColor = Pal.TextSoft;
                f.Controls.Add(sub);

                Opening[][] groups = { Openings.Black, Openings.White };
                string[] heads = { "Computer plays Black – you play White", "Computer plays White – you play Black" };
                ListBox[] boxes = new ListBox[2];
                Opening chosen = null;
                Label info = MakeLabel("", 24, 420, 712, 96, 10f, FontStyle.Regular);
                info.ForeColor = Pal.TextSoft;
                Button ok = FlatButton("Start game", Pal.MenuTeal);
                ok.Enabled = false;

                for (int g = 0; g < 2; g++)
                {
                    f.Controls.Add(MakeLabel(heads[g], 24 + g * 364, 96, 348, 24, 10.5f, FontStyle.Bold));
                    ListBox lb = new ListBox();
                    lb.Bounds = new Rectangle(24 + g * 364, 122, 348, 290);
                    lb.BackColor = Pal.Btn;
                    lb.ForeColor = Pal.Text;
                    lb.BorderStyle = BorderStyle.None;
                    lb.Font = new Font("Segoe UI", 11f);
                    lb.IntegralHeight = false;
                    foreach (Opening o in groups[g]) lb.Items.Add(o.Name);
                    boxes[g] = lb;
                    f.Controls.Add(lb);
                }
                for (int g = 0; g < 2; g++)
                {
                    int gi = g;
                    boxes[g].SelectedIndexChanged += delegate
                    {
                        if (boxes[gi].SelectedIndex < 0) return;
                        boxes[1 - gi].ClearSelected();
                        chosen = groups[gi][boxes[gi].SelectedIndex];
                        List<string> names = new List<string>();
                        foreach (string l in chosen.Lines) names.Add(Opening.VariationName(l));
                        info.Text = chosen.Name + " – " + (chosen.ComputerWhite ? L.T("you play Black") : L.F("you play White, start with {0}", chosen.YourFirstMove)) +
                                    "\n" + L.T("Lines:") + " " + string.Join(", ", names.ToArray());
                        ok.Enabled = true;
                    };
                    boxes[g].DoubleClick += delegate { if (chosen != null) { f.DialogResult = DialogResult.OK; f.Close(); } };
                }
                f.Controls.Add(info);

                ok.Bounds = new Rectangle(24, 526, 350, 50);
                ok.DialogResult = DialogResult.OK;
                Button cancel = FlatButton("Cancel", Pal.Btn);
                cancel.Bounds = new Rectangle(386, 526, 350, 50);
                cancel.DialogResult = DialogResult.Cancel;
                f.Controls.Add(ok); f.Controls.Add(cancel);
                f.AcceptButton = ok; f.CancelButton = cancel;

                if (last != null)
                    for (int g = 0; g < 2; g++)
                    {
                        int i = Array.IndexOf(groups[g], last);
                        if (i >= 0) boxes[g].SelectedIndex = i;
                    }

                if (f.ShowDialog(owner) != DialogResult.OK) return null;
                return chosen;
            }
        }

        public static string EloDescription(int elo)
        {
            if (elo >= 3200) return "Stockfish – maximum strength";
            if (elo >= 2800) return "World class";
            if (elo >= 2400) return "International Master / Grandmaster";
            if (elo >= 2000) return "Expert / master level";
            if (elo >= 1600) return "Strong club player";
            if (elo >= 1200) return "Intermediate";
            if (elo >= 800) return "Casual player";
            return "Beginner";
        }

        // color: 0 = White, 1 = Black, 2 = random
        public static bool AskComputerSetup(IWin32Window owner, ref int elo, ref int color)
        {
            using (Form f = NewDialog("Play the computer", 480, 412))
            {
                f.Controls.Add(MakeLabel("Your color", 20, 14, 440, 28, 12f, FontStyle.Bold));
                string[] colors = { "White", "Black", "Random" };
                RadioButton[] rbs = new RadioButton[3];
                for (int i = 0; i < 3; i++)
                {
                    RadioButton rb = new RadioButton();
                    rb.Appearance = Appearance.Button;
                    rb.FlatStyle = FlatStyle.Flat;
                    rb.FlatAppearance.BorderSize = 0;
                    rb.FlatAppearance.CheckedBackColor = Pal.View;
                    rb.BackColor = Pal.Btn;
                    rb.ForeColor = Pal.Text;
                    rb.TextAlign = ContentAlignment.MiddleCenter;
                    rb.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
                    rb.Text = colors[i];
                    rb.Bounds = new Rectangle(20 + i * 148, 48, 140, 42);
                    rb.Checked = i == color;
                    ReadableWhenChecked(rb);
                    rb.Cursor = Cursors.Hand;
                    rbs[i] = rb;
                    f.Controls.Add(rb);
                }

                f.Controls.Add(MakeLabel("Computer strength", 20, 112, 440, 28, 12f, FontStyle.Bold));
                TrackBar tr = new TrackBar();
                tr.Minimum = 0; tr.Maximum = 14; tr.TickFrequency = 1; tr.LargeChange = 1;
                tr.Bounds = new Rectangle(14, 146, 452, 45);
                tr.Value = Math.Max(0, Math.Min(14, (elo - 400) / 200));
                tr.BackColor = Gfx.Background;
                f.Controls.Add(tr);

                Label minL = MakeLabel("400", 20, 190, 60, 20, 9f, FontStyle.Regular);
                minL.ForeColor = Pal.TextFaint;
                Label maxL = MakeLabel("3200", 410, 190, 56, 20, 9f, FontStyle.Regular);
                maxL.ForeColor = Pal.TextFaint; maxL.TextAlign = ContentAlignment.TopRight;
                f.Controls.Add(minL); f.Controls.Add(maxL);

                Label eloL = MakeLabel("", 20, 214, 440, 40, 20f, FontStyle.Bold);
                eloL.TextAlign = ContentAlignment.MiddleCenter;
                eloL.ForeColor = Pal.AccentYellow;
                Label descL = MakeLabel("", 20, 256, 440, 48, 10.5f, FontStyle.Regular);
                descL.TextAlign = ContentAlignment.TopCenter;
                descL.ForeColor = Pal.TextSoft;
                Label recL = MakeLabel("", 20, 306, 440, 26, 11f, FontStyle.Bold);
                recL.TextAlign = ContentAlignment.TopCenter;
                f.Controls.Add(eloL); f.Controls.Add(descL); f.Controls.Add(recL);
                PlayerStats stats = PlayerStats.Current;
                int rating = TrainerProfile.Load().Elo;

                EventHandler update = delegate
                {
                    int e = 400 + tr.Value * 200;
                    eloL.Text = e + " Elo";
                    string engine;
                    if (e <= 1200) engine = "built-in engine";
                    else if (Stockfish.Available) engine = e >= 3200 ? "Stockfish at full strength" : "Stockfish limited to " + e + " Elo";
                    else engine = "Stockfish not found – built-in engine (full strength)";
                    descL.Text = L.T(EloDescription(e)) + "\n" + L.T(engine);
                    int w = stats.WinsAt(e), l = stats.LossesAt(e);
                    recL.Text = L.F("Your record at {0} Elo:", e) + "  " + L.T(w + (w == 1 ? " win" : " wins")) +
                                "  ·  " + L.T(l + (l == 1 ? " loss" : " losses"));
                    recL.ForeColor = w > l ? Pal.AccentGreen : l > w ? Pal.AccentOrange : Pal.TextSoft;
                    int bonus = MainForm.ComputerWinBonus(e, rating);
                    if (bonus > 0) descL.Text += "  ·  " + L.F("Win: +{0} Elo for you", bonus);
                };
                tr.ValueChanged += update;
                update(null, EventArgs.Empty);

                Button ok = FlatButton("Start game", Pal.Green);
                ok.Bounds = new Rectangle(20, 346, 216, 46);
                ok.DialogResult = DialogResult.OK;
                Button cancel = FlatButton("Cancel", Pal.Btn);
                cancel.Bounds = new Rectangle(244, 346, 216, 46);
                cancel.DialogResult = DialogResult.Cancel;
                f.Controls.Add(ok); f.Controls.Add(cancel);
                f.AcceptButton = ok; f.CancelButton = cancel;

                if (f.ShowDialog(owner) != DialogResult.OK) return false;
                elo = 400 + tr.Value * 200;
                for (int i = 0; i < 3; i++) if (rbs[i].Checked) color = i;
                return true;
            }
        }
    }
}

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
            return f;
        }

        public static Button FlatButton(string text, Color back)
        {
            Button b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = back;
            b.ForeColor = Pal.ButtonText;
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

        // Explains the Personal Trainer before a game. Returns false if the player cancels.
        public static bool ShowTrainerIntro(IWin32Window owner, int currentElo, out bool dontShowAgain)
        {
            using (Form f = NewDialog("Personal Trainer", 520, 470))
            {
                Label title = MakeLabel("Personal Trainer", 24, 18, 472, 40, 18f, FontStyle.Bold);
                title.ForeColor = Pal.AccentPurple;
                f.Controls.Add(title);

                Label text = MakeLabel(
                    "The trainer is an opponent that adapts to the way you play.\n\n" +
                    "•  It starts at 800 Elo.\n" +
                    "•  After each of your moves, Stockfish checks how good it was:\n" +
                    "     Excellent +12   ·   Good +6   ·   Inaccuracy −3\n" +
                    "     Mistake −10   ·   Blunder −20\n" +
                    "•  Win a game: +40   ·   Lose: −40   ·   Draw: +5\n" +
                    "•  Its rating is saved, so it keeps adapting game after game.\n" +
                    "•  You play White and Black in turns. No take-backs!\n\n" +
                    "Play your best moves and the trainer grows with you.",
                    24, 66, 472, 250, 11f, FontStyle.Regular);
                text.ForeColor = Pal.TextSoft;
                f.Controls.Add(text);

                Label rating = MakeLabel("Current trainer rating:  " + currentElo + " Elo", 24, 322, 472, 30, 13f, FontStyle.Bold);
                rating.ForeColor = Pal.AccentYellow;
                f.Controls.Add(rating);

                CheckBox dont = new CheckBox();
                dont.Text = "Don't show this again";
                dont.Bounds = new Rectangle(24, 360, 300, 28);
                dont.ForeColor = Pal.TextDim;
                dont.Font = new Font("Segoe UI", 10f);
                f.Controls.Add(dont);

                Button ok = FlatButton("Start training", Pal.MenuPurple);
                ok.Bounds = new Rectangle(24, 404, 230, 48);
                ok.DialogResult = DialogResult.OK;
                Button cancel = FlatButton("Cancel", Pal.Btn);
                cancel.Bounds = new Rectangle(266, 404, 230, 48);
                cancel.DialogResult = DialogResult.Cancel;
                f.Controls.Add(ok); f.Controls.Add(cancel);
                f.AcceptButton = ok; f.CancelButton = cancel;

                bool start = f.ShowDialog(owner) == DialogResult.OK;
                dontShowAgain = start && dont.Checked;
                return start;
            }
        }

        // Explains middlegame / endgame training before it starts. Returns false if the player cancels.
        public static bool ShowTrainingIntro(IWin32Window owner, TrainerKind kind, int currentElo, out bool dontShowAgain)
        {
            bool middle = kind == TrainerKind.Middlegame;
            using (Form f = NewDialog(middle ? "Middlegame Training" : "Endgame Training", 520, 470))
            {
                Label title = MakeLabel(middle ? "Middlegame Training" : "Endgame Training", 24, 18, 472, 40, 18f, FontStyle.Bold);
                title.ForeColor = Pal.AccentPurple;
                f.Controls.Add(title);

                string body = middle
                    ? "Skip the opening and jump straight into the middlegame.\n\n" +
                      "•  You start in a random middlegame position – the opening is over, " +
                      "and maybe some pieces have already been traded.\n" +
                      "•  Every position is new: none is ever given to you twice.\n" +
                      "•  Your opponent is your Personal Trainer, and it keeps adapting to you.\n" +
                      "•  When only a few pieces are left (for example just rooks, or a knight each), " +
                      "you can choose to finish the training or play on until the end."
                    : "Practise the most important phase for winning games: the endgame.\n\n" +
                      "•  You start in a random endgame with little material – for example " +
                      "rook vs rook, knight vs bishop or two rooks each, plus some pawns.\n" +
                      "•  Positions are roughly balanced, and none is ever given to you twice.\n" +
                      "•  Your opponent is your Personal Trainer, and it keeps adapting to you.\n" +
                      "•  Play until checkmate or a draw (stalemate, repetition, 50-move rule).";
                Label text = MakeLabel(body, 24, 66, 472, 250, 11f, FontStyle.Regular);
                text.ForeColor = Pal.TextSoft;
                f.Controls.Add(text);

                Label rating = MakeLabel("Current trainer rating:  " + currentElo + " Elo", 24, 322, 472, 30, 13f, FontStyle.Bold);
                rating.ForeColor = Pal.AccentYellow;
                f.Controls.Add(rating);

                CheckBox dont = new CheckBox();
                dont.Text = "Don't show this again";
                dont.Bounds = new Rectangle(24, 360, 300, 28);
                dont.ForeColor = Pal.TextDim;
                dont.Font = new Font("Segoe UI", 10f);
                f.Controls.Add(dont);

                Button ok = FlatButton("Start training", Pal.MenuPurple);
                ok.Bounds = new Rectangle(24, 404, 230, 48);
                ok.DialogResult = DialogResult.OK;
                Button cancel = FlatButton("Cancel", Pal.Btn);
                cancel.Bounds = new Rectangle(266, 404, 230, 48);
                cancel.DialogResult = DialogResult.Cancel;
                f.Controls.Add(ok); f.Controls.Add(cancel);
                f.AcceptButton = ok; f.CancelButton = cancel;

                bool start = f.ShowDialog(owner) == DialogResult.OK;
                dontShowAgain = start && dont.Checked;
                return start;
            }
        }

        // A clickable tile in the design dialog
        class Tile : Control
        {
            public bool Selected;
            public Action<Graphics, Rectangle> Draw;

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

        // Lets the player pick a board and a piece set; returns true if something was changed and saved
        public static bool ShowDesign(IWin32Window owner)
        {
            int oldBoard = Theme.BoardIndex, oldPieces = Theme.PieceIndex;
            const int T = 84, G = 8, Cols = 6;
            int pieceRows = (Theme.Pieces.Length + Cols - 1) / Cols;
            using (Form f = NewDialog("Design", 24 + Cols * (T + G) + 24 + 300, Math.Max(495, 24 + 2 * (T + G) + 76 + pieceRows * (T + G) + 16)))
            {
                f.Controls.Add(MakeLabel("Board", 24, 14, 300, 30, 14f, FontStyle.Bold));
                f.Controls.Add(MakeLabel("Pieces", 24, 24 + 2 * (T + G) + 40, 300, 30, 14f, FontStyle.Bold));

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
                    names.Text = "Board:  " + Theme.Board.Name + "\nPieces:  " + Theme.Set.Name;
                    preview.Invalidate();
                };

                for (int i = 0; i < Theme.Boards.Length; i++)
                {
                    int k = i;
                    Tile t = new Tile();
                    t.Bounds = new Rectangle(24 + (i % Cols) * (T + G), 50 + (i / Cols) * (T + G), T, T);
                    t.Draw = delegate(Graphics g, Rectangle r)
                    {
                        int h = r.Width / 2;
                        for (int q = 0; q < 4; q++)
                            Theme.FillSquare(g, new Rectangle(r.X + (q % 2) * h, r.Y + (q / 2) * h, h, h), (q == 0 || q == 3), Theme.Boards[k]);
                    };
                    t.Click += delegate { Theme.BoardIndex = k; refresh(); };
                    new ToolTip().SetToolTip(t, Theme.Boards[k].Name);
                    boardTiles.Add(t);
                    f.Controls.Add(t);
                }

                int py = 24 + 2 * (T + G) + 76;
                for (int i = 0; i < Theme.Pieces.Length; i++)
                {
                    int k = i;
                    Tile t = new Tile();
                    t.Bounds = new Rectangle(24 + (i % Cols) * (T + G), py + (i / Cols) * (T + G), T, T);
                    t.Draw = delegate(Graphics g, Rectangle r)
                    {
                        Theme.FillSquare(g, r, true);
                        int h = r.Width / 2;
                        if (Theme.Pieces[k].Look == PieceLook.Invisible)
                        {
                            using (System.Drawing.Drawing2D.GraphicsPath ghost = Gfx.GlyphPath(Gfx.Outline[4], new RectangleF(r.X + 4, r.Y + 2, r.Width - 8, r.Height - 8), System.Drawing.Drawing2D.FillMode.Alternate))
                            using (Pen dash = new Pen(Color.FromArgb(150, 90, 90, 90), 1.5f))
                            {
                                dash.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;
                                g.DrawPath(dash, ghost);
                            }
                            return;
                        }
                        Theme.DrawStyledPiece(g, Rules.N, new RectangleF(r.X - 8, r.Y + h * 0.2f, h + 18, h + 18), Theme.Pieces[k]);
                        Theme.DrawStyledPiece(g, (sbyte)-Rules.N, new RectangleF(r.X + h - 10, r.Y + h * 0.2f, h + 18, h + 18), Theme.Pieces[k]);
                    };
                    t.Click += delegate
                    {
                        bool wasInvisible = Theme.Set.Look == PieceLook.Invisible;
                        Theme.PieceIndex = k;
                        if (Theme.Set.Look == PieceLook.Real3D) Render3D.Warmup(Theme.Set.White1, Theme.Set.Black1);
                        refresh();
                        if (Theme.Set.Look == PieceLook.Invisible && !wasInvisible)
                            Msg.Show(f,
                                "Invisible pieces\n\n" +
                                "With this set the pieces are NOT shown on the board – the squares stay empty. " +
                                "You have to remember where every piece is, like playing blindfold.\n\n" +
                                "You still play normally: click the square of one of your pieces, and its legal moves are shown. " +
                                "Captured pieces and the promotion choice stay visible.\n\n" +
                                "Choose another piece set at any time to see the pieces again.",
                                "Invisible pieces", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    };
                    new ToolTip().SetToolTip(t, Theme.Pieces[k].Name);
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

                refresh();
                if (f.ShowDialog(owner) == DialogResult.OK)
                {
                    Theme.Save();
                    return true;
                }
                Theme.BoardIndex = oldBoard;
                Theme.PieceIndex = oldPieces;
                return false;
            }
        }

        // General settings (gear button). Returns true if something was saved.
        public static bool ShowSettings(IWin32Window owner)
        {
            using (Form f = NewDialog("Settings", 520, 360))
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
                new ToolTip().SetToolTip(mode, "Click to switch between dark and light mode");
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

                Button ok = FlatButton("Save", Pal.Green);
                ok.Bounds = new Rectangle(24, 290, 230, 48);
                ok.DialogResult = DialogResult.OK;
                Button cancel = FlatButton("Cancel", Pal.Btn);
                cancel.Bounds = new Rectangle(266, 290, 230, 48);
                cancel.DialogResult = DialogResult.Cancel;
                f.Controls.Add(ok); f.Controls.Add(cancel);
                f.AcceptButton = ok; f.CancelButton = cancel;

                if (f.ShowDialog(owner) != DialogResult.OK) return false;
                Theme.SoundCheck = check.Checked;
                Theme.SoundCapture = capture.Checked;
                Theme.HighlightLastMove = last.Checked;
                Pal.Dark = dark;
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
            using (Form f = NewDialog("Play the computer", 480, 380))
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
                f.Controls.Add(eloL); f.Controls.Add(descL);

                EventHandler update = delegate
                {
                    int e = 400 + tr.Value * 200;
                    eloL.Text = e + " Elo";
                    string engine;
                    if (e <= 1200) engine = "built-in engine";
                    else if (Stockfish.Available) engine = e >= 3200 ? "Stockfish at full strength" : "Stockfish limited to " + e + " Elo";
                    else engine = "Stockfish not found – built-in engine (full strength)";
                    descL.Text = EloDescription(e) + "\n" + engine;
                };
                tr.ValueChanged += update;
                update(null, EventArgs.Empty);

                Button ok = FlatButton("Start game", Pal.Green);
                ok.Bounds = new Rectangle(20, 318, 216, 46);
                ok.DialogResult = DialogResult.OK;
                Button cancel = FlatButton("Cancel", Pal.Btn);
                cancel.Bounds = new Rectangle(244, 318, 216, 46);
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

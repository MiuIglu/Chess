using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace Chess
{
    enum GameMode { Friend, Computer, Trainer, Replay }

    class MainForm : Form
    {
        // ---------- Screens ----------
        readonly BoardView menuPanel;
        readonly Panel gamePanel, listPanel;
        Rectangle menuIconRect;
        int menuTitleY;
        readonly Button btnMenuFriend, btnMenuCpu, btnMenuOpenings, btnMenuTrainer, btnMenuMiddle, btnMenuEnd, btnMenuSaved;
        readonly Bitmap menuIcon = Gfx.IconBitmap(128);

        // ---------- Game state ----------
        readonly List<Position> history = new List<Position>();
        int idx;      // actual game position
        int viewIdx;  // position currently shown (for reviewing)
        GameMode mode;
        bool humanWhite = true;
        bool flipped;
        int elo = 1200;
        static int lastElo = 1200, lastColor = 0;
        volatile int searchGen;
        bool thinking;
        readonly Random rnd = new Random();
        SavedGame currentSave;
        bool dirty;
        SavedGame replayGame;
        string flash;
        Color flashColor;
        TrainerProfile trainer;
        bool trainerScored;
        bool statsScored;         // this game's result was already added to the stats
        int keptElo;              // trainer Elo saved on disk (middle/endgame training doesn't change it)
        bool assisted;            // Play the Computer: a hint or take-back was used (no Elo bonus)
        Opening opening;          // Openings mode: the computer plays this opening (mode is Computer)
        bool inBook;              // the computer's last move came from the opening book
        static Opening lastOpening;
        readonly SettingsBadge modeGear;  // per-mode settings (evaluation bar)
        readonly LampBadge hintLamp;      // hint: best move (Play the Computer only)
        Position hintFor;                 // the position the hint belongs to
        Move hintMove;
        bool hintRunning;
        // Evaluation bar: Stockfish score from White's point of view, per position
        readonly Dictionary<Position, int> evalCache = new Dictionary<Position, int>();
        int evalGen;
        bool evalRunning;
        TrainerKind trainerKind = TrainerKind.FullGame;
        bool generating;          // a training position is being created
        bool endgamePromptShown;  // middlegame training: "keep playing?" was asked
        bool trainingFinished;    // middlegame training was ended early
        readonly System.Windows.Forms.Timer flashTimer = new System.Windows.Forms.Timer();

        readonly BoardView view, caps;
        readonly Label status;
        readonly TableLayoutPanel bar;
        readonly Button btnViewBack, btnLive, btnViewFwd, btnSave, btnBack, btnFwd, btnNew, btnMenu;
        readonly Button btnFirst, btnLast, btnToList;

        int selected = -1;
        List<Move> selMoves = new List<Move>();
        bool dragging, dragMoved;
        Point dragPt, downPt;

        // ---------- Saved games list ----------
        readonly ListView list;
        readonly Label listEmpty;
        readonly Button btnOpen, btnDelete, btnListMenu;

        static Color BtnColor { get { return Pal.Btn; } }
        static Color BtnOff { get { return Pal.BtnOff; } }
        static Color ViewColor { get { return Pal.View; } }
        static Color ViewOff { get { return Pal.ViewOff; } }
        static Color GreenColor { get { return Pal.Green; } }
        static Color GreenOff { get { return Pal.GreenOff; } }

        Position Cur { get { return history[viewIdx]; } }
        bool Viewing { get { return viewIdx != idx; } }

        public MainForm()
        {
            L.Track(this);
            L.Changed += delegate
            {
                foreach (ColumnHeader ch in list.Columns) ch.Text = L.T((string)ch.Tag);
                UpdateTitle();
                if (menuPanel.Visible) ShowMenuColors();
                if (gamePanel.Visible && history.Count > 0) RefreshUI(false);
                Invalidate(true);
            };
            Text = "Chess";
            ClientSize = new Size(700, 900);
            MinimumSize = new Size(540, 680);
            StartPosition = FormStartPosition.CenterScreen;
            WindowState = FormWindowState.Maximized; // fills the screen but keeps the title bar (minimize / close)
            BackColor = Gfx.Background;
            Font = new Font("Segoe UI", 11f);
            KeyPreview = true;
            try { Icon = Icon.FromHandle(Gfx.IconBitmap(64).GetHicon()); } catch { }

            flashTimer.Interval = 3500;
            flashTimer.Tick += delegate { flashTimer.Stop(); flash = null; RefreshUI(false); };

            // ===== Start screen =====
            menuPanel = new BoardView();
            menuPanel.Dock = DockStyle.Fill;
            menuPanel.BackColor = Gfx.Background;
            menuPanel.Paint += OnPaintMenu;
            btnMenuFriend = MenuButton("Play a Friend  (1 vs 1)", Pal.Green);
            btnMenuCpu = MenuButton("Play the Computer", Pal.MenuBlue);
            btnMenuOpenings = MenuButton("Openings", Pal.MenuTeal);
            btnMenuTrainer = MenuButton("Personal Trainer", Pal.MenuPurple);
            btnMenuMiddle = MenuButton("Middlegame\nTraining", Pal.MenuPurpleDim);
            btnMenuEnd = MenuButton("Endgame\nTraining", Pal.MenuPurpleDim);
            btnMenuSaved = MenuButton("Saved Games", Pal.MenuBrown);
            foreach (Button b in new[] { btnMenuTrainer, btnMenuMiddle, btnMenuEnd })
                b.Font = new Font("Segoe UI", 12.5f, FontStyle.Bold);
            btnMenuTrainer.Click += delegate { StartTrainer(TrainerKind.FullGame); };
            btnMenuMiddle.Click += delegate { StartTrainer(TrainerKind.Middlegame); };
            btnMenuEnd.Click += delegate { StartTrainer(TrainerKind.Endgame); };
            btnMenuFriend.Click += delegate { StartFriend(); };
            btnMenuCpu.Click += delegate { StartComputer(); };
            btnMenuOpenings.Click += delegate { StartOpenings(); };
            btnMenuSaved.Click += delegate { ShowSavedList(); };
            menuPanel.Controls.Add(btnMenuFriend);
            menuPanel.Controls.Add(btnMenuCpu);
            menuPanel.Controls.Add(btnMenuOpenings);
            menuPanel.Controls.Add(btnMenuTrainer);
            menuPanel.Controls.Add(btnMenuMiddle);
            menuPanel.Controls.Add(btnMenuEnd);
            menuPanel.Controls.Add(btnMenuSaved);
            menuPanel.Resize += delegate { LayoutMenu(); };
            menuPanel.Controls.Add(MakeInfoBadge(new Point(14, 12)));
            menuPanel.Controls.Add(MakeDesignBadge(new Point(70, 12)));
            menuPanel.Controls.Add(MakeSettingsBadge(new Point(126, 12)));
            menuPanel.Controls.Add(MakeStatsBadge(new Point(182, 12)));
            learnMenu = MakeLearnBadge();
            menuPanel.Controls.Add(learnMenu);
            langMenu = MakeLanguageBadge();
            menuPanel.Controls.Add(langMenu);
            fullMenu = new FullscreenBadge();
            fullMenu.Click += delegate { ToggleFullscreen(); };
            tips.SetToolTip(fullMenu, L.T("Fullscreen on / off (F11)"));
            L.Changed += delegate { tips.SetToolTip(fullMenu, L.T("Fullscreen on / off (F11)")); };
            menuPanel.Controls.Add(fullMenu);

            // ===== Game screen =====
            gamePanel = new Panel();
            gamePanel.Dock = DockStyle.Fill;

            view = new BoardView();
            view.Dock = DockStyle.Fill;
            view.BackColor = Gfx.Background;
            view.Paint += OnPaintBoard;
            view.MouseDown += OnMouseDown;
            view.MouseMove += OnMouseMove;
            view.MouseUp += OnMouseUp;

            status = new Label();
            status.Dock = DockStyle.Top;
            status.Height = 56;
            status.TextAlign = ContentAlignment.MiddleCenter;
            status.ForeColor = Pal.Text;
            status.Font = new Font("Segoe UI", 16f, FontStyle.Bold);
            status.Padding = new Padding(240, 0, 240, 0); // keep the text clear of the four round buttons
            status.AutoEllipsis = true;
            status.Controls.Add(MakeInfoBadge(new Point(14, 5)));
            status.Controls.Add(MakeDesignBadge(new Point(70, 5)));
            status.Controls.Add(MakeSettingsBadge(new Point(126, 5)));
            status.Controls.Add(MakeStatsBadge(new Point(182, 5)));
            modeGear = new SettingsBadge();
            modeGear.Size = new Size(40, 40);
            modeGear.Click += delegate
            {
                if (ModeKey != null && Dialogs.ShowModeSettings(this, ModeKey, ModeTitle)) { RequestEval(); view.Invalidate(); }
            };
            tips.SetToolTip(modeGear, L.T("Settings for this mode (evaluation bar)"));
            status.Controls.Add(modeGear);
            hintLamp = new LampBadge();
            hintLamp.Click += delegate { RequestHint(); };
            tips.SetToolTip(hintLamp, L.T("Hint – show the best move (Play the Computer only)"));
            status.Controls.Add(hintLamp);
            Control learnGame = MakeLearnBadge();
            status.Controls.Add(learnGame);
            Control langGame = MakeLanguageBadge();
            status.Controls.Add(langGame);
            status.Resize += delegate
            {
                learnGame.Location = new Point(status.ClientSize.Width - 154, 5);
                langGame.Location = new Point(status.ClientSize.Width - 204, 5);
                modeGear.Location = new Point(status.ClientSize.Width - 54, 8);
                hintLamp.Location = new Point(status.ClientSize.Width - 102, 8);
            };

            caps = new BoardView();
            caps.Dock = DockStyle.Top;
            caps.Height = 80;
            caps.BackColor = Gfx.Background;
            caps.Paint += OnPaintCaptures;

            bar = new TableLayoutPanel();
            bar.Dock = DockStyle.Bottom;
            bar.Height = 124;
            bar.ColumnCount = 4;
            bar.RowCount = 2;
            bar.Padding = new Padding(10, 6, 10, 10);
            for (int i = 0; i < 4; i++) bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            bar.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            bar.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

            btnViewBack = BarButton("◀  Review");
            btnLive = BarButton("Current");
            btnViewFwd = BarButton("Review  ▶");
            btnSave = BarButton("Save");
            btnBack = BarButton("↶  Undo");
            btnFwd = BarButton("Redo  ↷");
            btnNew = BarButton("New Game");
            btnMenu = BarButton("Menu");
            btnFirst = BarButton("|◀  Start");
            btnLast = BarButton("End  ▶|");
            btnToList = BarButton("Back to List");

            btnViewBack.Click += delegate { ViewTo(viewIdx - 1); };
            btnViewFwd.Click += delegate { ViewTo(viewIdx + 1); };
            btnLive.Click += delegate { ViewTo(idx); };
            btnFirst.Click += delegate { ViewTo(0); };
            btnLast.Click += delegate { ViewTo(idx); };
            btnSave.Click += delegate { SaveGame(); };
            btnBack.Click += delegate { Undo(); };
            btnFwd.Click += delegate { Redo(); };
            btnNew.Click += delegate { AskNewGame(); };
            btnMenu.Click += delegate { if (ConfirmLeave()) { CancelThinking(); ShowMenu(); } };
            btnToList.Click += delegate { ShowSavedList(); };

            gamePanel.Controls.Add(view);
            gamePanel.Controls.Add(bar);
            gamePanel.Controls.Add(caps);
            gamePanel.Controls.Add(status);

            // ===== Saved games screen =====
            listPanel = new Panel();
            listPanel.Dock = DockStyle.Fill;

            Label listTitle = new Label();
            listTitle.Text = "Saved Games";
            listTitle.Dock = DockStyle.Top;
            listTitle.Height = 70;
            listTitle.TextAlign = ContentAlignment.MiddleCenter;
            listTitle.ForeColor = Pal.Text;
            listTitle.Font = new Font("Segoe UI", 20f, FontStyle.Bold);

            Panel listHolder = new Panel();
            listHolder.Dock = DockStyle.Fill;
            listHolder.Padding = new Padding(16, 0, 16, 0);

            list = new ListView();
            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.FullRowSelect = true;
            list.MultiSelect = false;
            list.HideSelection = false;
            list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            list.BorderStyle = BorderStyle.None;
            list.BackColor = Pal.Panel;
            list.ForeColor = Pal.Text;
            list.Font = new Font("Segoe UI", 11f);
            list.Columns.Add("Name", 190);
            list.Columns.Add("Opponent", 140);
            list.Columns.Add("Date", 125);
            list.Columns.Add("Moves", 60, HorizontalAlignment.Right);
            list.Columns.Add("Result", 140);
            foreach (ColumnHeader ch in list.Columns) { ch.Tag = ch.Text; ch.Text = L.T(ch.Text); }
            list.DoubleClick += delegate { OpenSelected(); };
            list.SelectedIndexChanged += delegate { UpdateListButtons(); };
            list.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) OpenSelected();
                if (e.KeyCode == Keys.Delete) DeleteSelected();
            };

            listEmpty = new Label();
            listEmpty.Text = "No saved games yet.\n\nStart a game and click \"Save\".";
            listEmpty.Dock = DockStyle.Fill;
            listEmpty.TextAlign = ContentAlignment.MiddleCenter;
            listEmpty.ForeColor = Pal.TextDim;
            listEmpty.Font = new Font("Segoe UI", 13f);

            listHolder.Controls.Add(list);
            listHolder.Controls.Add(listEmpty);

            TableLayoutPanel listBar = new TableLayoutPanel();
            listBar.Dock = DockStyle.Bottom;
            listBar.Height = 72;
            listBar.ColumnCount = 3;
            listBar.RowCount = 1;
            listBar.Padding = new Padding(10, 10, 10, 10);
            for (int i = 0; i < 3; i++) listBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            listBar.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            btnOpen = BarButton("Open  ▶");
            btnDelete = BarButton("Delete");
            btnListMenu = BarButton("Menu");
            btnOpen.Click += delegate { OpenSelected(); };
            btnDelete.Click += delegate { DeleteSelected(); };
            btnListMenu.Click += delegate { ShowMenu(); };
            listBar.Controls.Add(btnOpen, 0, 0);
            listBar.Controls.Add(btnDelete, 1, 0);
            listBar.Controls.Add(btnListMenu, 2, 0);

            listPanel.Controls.Add(listHolder);
            listPanel.Controls.Add(listBar);
            listPanel.Controls.Add(listTitle);

            Controls.Add(menuPanel);
            Controls.Add(gamePanel);
            Controls.Add(listPanel);

            history.Add(Position.Start());
            ShowMenu();
        }

        readonly ToolTip tips = new ToolTip();

        // Small "!!" badge in the top-left corner; click it to learn about brilliant moves
        Control MakeInfoBadge(Point at)
        {
            BrilliantBadge b = new BrilliantBadge();
            b.Location = at;
            b.Click += delegate { Dialogs.ShowBrilliantInfo(this); };
            tips.SetToolTip(b, L.T("Brilliant moves – what does !! mean?"));
            return b;
        }

        // Small palette button next to the !! badge; opens the board / piece design dialog
        Control MakeDesignBadge(Point at)
        {
            DesignBadge b = new DesignBadge();
            b.Location = at;
            b.Click += delegate
            {
                if (Dialogs.ShowDesign(this)) { view.Invalidate(); caps.Invalidate(); menuPanel.Invalidate(); }
            };
            tips.SetToolTip(b, L.T("Design – change the board and the pieces"));
            return b;
        }

        // Gear button: general settings (sounds, last-move highlight)
        Control MakeSettingsBadge(Point at)
        {
            SettingsBadge b = new SettingsBadge();
            b.Location = at;
            b.Click += delegate
            {
                if (Dialogs.ShowSettings(this)) ApplyColors();
            };
            tips.SetToolTip(b, L.T("Settings"));
            return b;
        }

        // Bar-chart button: your statistics
        Control MakeStatsBadge(Point at)
        {
            StatsBadge b = new StatsBadge();
            b.Location = at;
            b.Click += delegate
            {
                int rating = TrainerProfile.Load().Elo;
                Dialogs.ShowStats(this, PlayerStats.Current, rating);
            };
            tips.SetToolTip(b, L.T("Stats"));
            return b;
        }

        Control learnMenu, langMenu;
        FullscreenBadge fullMenu;

        // ---------- Fullscreen (F11 or the button in the menu; Esc leaves it) ----------
        bool fullscreen;
        FormWindowState stateBefore;
        Rectangle boundsBefore;

        void ToggleFullscreen()
        {
            if (!fullscreen)
            {
                stateBefore = WindowState;
                boundsBefore = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                WindowState = FormWindowState.Normal;
                FormBorderStyle = FormBorderStyle.None;
                Bounds = Screen.FromControl(this).Bounds; // covers the taskbar too
                fullscreen = true;
            }
            else
            {
                FormBorderStyle = FormBorderStyle.Sizable;
                Bounds = boundsBefore;
                WindowState = stateBefore;
                fullscreen = false;
            }
            if (fullMenu != null) { fullMenu.IsFull = fullscreen; fullMenu.Invalidate(); }
        }

        // Round flag of the current language: click to choose another language
        Control MakeLanguageBadge()
        {
            LanguageBadge b = new LanguageBadge();
            b.Click += delegate { L.Choose(this, false); };
            L.Changed += delegate { b.Invalidate(); tips.SetToolTip(b, L.T("Language")); };
            tips.SetToolTip(b, L.T("Language"));
            return b;
        }

        // Round knight button (top-right corner): Learn Chess – how the pieces move, rules, exercises
        Control MakeLearnBadge()
        {
            LearnBadge b = new LearnBadge();
            b.Click += delegate
            {
                using (LearnForm f = new LearnForm()) f.ShowDialog(this);
            };
            tips.SetToolTip(b, L.T("Learn Chess – how the pieces move, rules and exercises"));
            return b;
        }

        // Check chime has priority over the capture sound
        static void PlayMoveSound(Position before, Position after)
        {
            if (Rules.InCheck(after)) { Sounds.Check(); return; }
            int b = 0, a = 0;
            for (int t = 1; t <= 5; t++)
            {
                b += before.CapturedByWhite[t] + before.CapturedByBlack[t];
                a += after.CapturedByWhite[t] + after.CapturedByBlack[t];
            }
            if (a > b) Sounds.Capture();
        }

        // Re-colors the whole window after switching between dark and light mode
        public void ApplyColors()
        {
            BackColor = Gfx.Background;
            menuPanel.BackColor = view.BackColor = caps.BackColor = Gfx.Background;
            list.BackColor = Pal.Panel;
            list.ForeColor = Pal.Text;
            listEmpty.ForeColor = Pal.TextDim;
            btnMenuFriend.BackColor = Pal.Green;
            btnMenuCpu.BackColor = Pal.MenuBlue;
            btnMenuOpenings.BackColor = Pal.MenuTeal;
            btnMenuTrainer.BackColor = Pal.MenuPurple;
            btnMenuSaved.BackColor = Pal.MenuBrown;
            UpdateListButtons();
            RefreshUI(false);
            Recolor(this);        // text colors last, so they fit the new button colors
            ShowMenuColors();
            Invalidate(true);
        }

        void Recolor(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                if (c is Button) c.ForeColor = Pal.TextOn(c.BackColor);
                else if (c is Label && c != listEmpty && c != status) c.ForeColor = Pal.Text;
                Recolor(c);
            }
        }

        Button MenuButton(string text, Color back)
        {
            Button b = Dialogs.FlatButton(text, back);
            b.Font = new Font("Segoe UI", 16f, FontStyle.Bold);
            b.Size = new Size(400, 70);
            return b;
        }

        Button BarButton(string text)
        {
            Button b = Dialogs.FlatButton(text, BtnColor);
            b.Dock = DockStyle.Fill;
            b.Margin = new Padding(5, 4, 5, 4);
            b.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            b.TabStop = false;
            return b;
        }

        // ================= Switching screens =================

        void ShowScreen(Control screen)
        {
            flash = null;
            flashTimer.Stop();
            menuPanel.Visible = screen == menuPanel;
            gamePanel.Visible = screen == gamePanel;
            listPanel.Visible = screen == listPanel;
            UpdateTitle();
        }

        void UpdateTitle()
        {
            if (!gamePanel.Visible) { Text = "Chess"; return; }
            if (mode == GameMode.Friend) Text = "Chess – playing a friend";
            else if (mode == GameMode.Computer && opening != null) Text = "Chess – " + opening.Name + " (" + elo + " Elo)";
            else if (mode == GameMode.Computer) Text = "Chess – playing the computer (" + elo + " Elo)";
            else if (mode == GameMode.Trainer) Text = L.T("Chess") + " – " + L.T(TrainerTitle) + " (" + elo + " Elo)";
            else Text = L.T("Chess") + " – " + (replayGame != null ? replayGame.Name : L.T("replay"));
        }

        void ShowMenu()
        {
            ShowMenuColors();
            ShowScreen(menuPanel);
            LayoutMenu();
        }

        // Trainer button text and the locked / unlocked look of the training buttons
        void ShowMenuColors()
        {
            TrainerProfile profile = TrainerProfile.Load();
            btnMenuTrainer.Text = "Personal Trainer\n" + profile.Elo + " Elo";
            // Middlegame / endgame training unlock after the first finished game against the trainer
            bool unlocked = TrainingUnlocked(profile);
            btnMenuMiddle.Text = unlocked ? "Middlegame\nTraining" : "Middlegame\n(locked)";
            btnMenuEnd.Text = unlocked ? "Endgame\nTraining" : "Endgame\n(locked)";
            Color c = unlocked ? Pal.MenuPurple : Pal.Locked; // same color as Personal Trainer once unlocked
            btnMenuMiddle.BackColor = c;
            btnMenuEnd.BackColor = c;
            btnMenuMiddle.ForeColor = btnMenuEnd.ForeColor = unlocked ? Pal.TextOn(c) : Pal.LockedText;
            tips.SetToolTip(btnMenuMiddle, unlocked ? "" : L.T("Finish one game against your Personal Trainer to unlock"));
            tips.SetToolTip(btnMenuEnd, unlocked ? "" : L.T("Finish one game against your Personal Trainer to unlock"));
        }

        void LayoutMenu()
        {
            int w = menuPanel.ClientSize.Width, h = menuPanel.ClientSize.Height;
            // Big buttons; the trainer row is split into three: Middlegame | Personal Trainer | Endgame
            int bw = Math.Min(560, w - 40), gap = 18, small = 10;
            int bh = Math.Max(56, Math.Min(86, (h - 266 - 20 - 4 * gap) / 5));
            int block = 120 + 16 + 56 + 34 + 40 + 5 * bh + 4 * gap;
            int top = Math.Max(10, (h - block) / 2);
            menuIconRect = new Rectangle((w - 120) / 2, top, 120, 120);
            menuTitleY = top + 136;
            int y = menuTitleY + 56 + 34 + 40;
            int x0 = (w - bw) / 2;
            btnMenuFriend.Bounds = new Rectangle(x0, y, bw, bh); y += bh + gap;
            btnMenuCpu.Bounds = new Rectangle(x0, y, bw, bh); y += bh + gap;
            btnMenuOpenings.Bounds = new Rectangle(x0, y, bw, bh); y += bh + gap;
            int third = (bw - 2 * small) / 3;
            btnMenuMiddle.Bounds = new Rectangle(x0, y, third, bh);
            btnMenuTrainer.Bounds = new Rectangle(x0 + third + small, y, bw - 2 * third - 2 * small, bh);
            btnMenuEnd.Bounds = new Rectangle(x0 + bw - third, y, third, bh);
            y += bh + gap;
            btnMenuSaved.Bounds = new Rectangle(x0, y, bw, bh);
            if (learnMenu != null) learnMenu.Location = new Point(w - 60, 12);
            if (langMenu != null) langMenu.Location = new Point(w - 116, 12);
            if (fullMenu != null) fullMenu.Location = new Point(w - 172, 12);
            menuPanel.Invalidate();
        }

        void OnPaintMenu(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.DrawImage(menuIcon, menuIconRect);
            int w = menuPanel.ClientSize.Width;
            using (StringFormat sf = new StringFormat())
            using (Font title = new Font("Segoe UI", 34f, FontStyle.Bold))
            using (Font sub = new Font("Segoe UI", 13f))
            using (Brush white = new SolidBrush(Pal.Text))
            using (Brush gray = new SolidBrush(Pal.TextDim))
            {
                sf.Alignment = StringAlignment.Center;
                g.DrawString(L.T("Chess"), title, white, new RectangleF(0, menuTitleY, w, 60), sf);
                g.DrawString(L.T("Choose how you want to play"), sub, gray, new RectangleF(0, menuTitleY + 60, w, 30), sf);
            }
        }

        void StartFriend()
        {
            mode = GameMode.Friend;
            flipped = false;
            NewGame();
            SetupBar();
            ShowScreen(gamePanel);
        }

        void StartComputer()
        {
            int e = lastElo, c = lastColor;
            if (!Dialogs.AskComputerSetup(this, ref e, ref c)) return;
            opening = null;
            lastElo = e; lastColor = c;
            elo = e;
            humanWhite = c == 0 || (c == 2 && rnd.Next(2) == 0);
            flipped = !humanWhite;
            mode = GameMode.Computer;
            NewGame();
            SetupBar();
            ShowScreen(gamePanel);
            MaybeComputerMove();
        }

        // Openings: the computer plays a chosen opening's well-known lines at your trainer's Elo
        void StartOpenings()
        {
            Opening op = Dialogs.AskOpening(this, lastOpening);
            if (op == null) return;
            lastOpening = opening = op;
            inBook = false;
            elo = TrainerProfile.Load().Elo;
            humanWhite = !op.ComputerWhite;
            flipped = !humanWhite;
            mode = GameMode.Computer;
            NewGame();
            SetupBar();
            ShowScreen(gamePanel);
            Flash(op.Name + " – " + (humanWhite ? (op.YourFirstMove != null ? L.F("you play White, start with {0}", op.YourFirstMove) : L.T("you play White")) : L.T("you play Black")),
                  Pal.MenuTeal);
            MaybeComputerMove();
        }

        const int OpeningPhasePlies = 24;   // first 12 moves each: stay true to the opening

        const int OpeningBlunderCp = 250;   // only skip an opening move if it simply loses material

        // Out of book in the opening: always play a typical move of the opening (in the order
        // of its lines), no matter whether it's the engine's top move. Only a move that would
        // throw away material is skipped. Without any such move, the engine's best move.
        // Runs on the search thread.
        static Move OpeningStyleMove(Opening op, List<Position> snap, int at, Func<bool> stop)
        {
            List<Move> plan = op.PlanMoves(snap[at]);
            if (Stockfish.Available)
            {
                try
                {
                    int best = Stockfish.Evaluate(snap, at, (List<Move>)null, 10);
                    for (int i = 0; i < plan.Count && i < 8; i++)
                        if (Stockfish.Evaluate(snap, at, plan[i], 10) >= best - OpeningBlunderCp) return plan[i];
                    return Stockfish.BestMove(snap, at, 3200, 600);
                }
                catch { }
            }
            // Built-in engine: same idea at a shallow depth
            int bestScore = Engine.Analyze(snap[at], null, 2);
            foreach (Move pm in plan)
                if (Engine.Analyze(snap[at], pm, 2) >= bestScore - OpeningBlunderCp) return pm;
            return Engine.BestMove(snap[at], 1400, stop, new Random());
        }

        bool IsCpu { get { return mode == GameMode.Computer || mode == GameMode.Trainer; } }
        string CpuName { get { return mode == GameMode.Trainer ? "trainer" : "computer"; } }

        string TrainerTitle
        {
            get
            {
                if (trainerKind == TrainerKind.Middlegame) return "Middlegame Training";
                if (trainerKind == TrainerKind.Endgame) return "Endgame Training";
                return "Personal Trainer";
            }
        }

        static Color TrainerColor { get { return Pal.AccentPurple; } }

        static bool TrainingUnlocked(TrainerProfile p) { return p.Games >= 1; }

        void StartTrainer(TrainerKind kind)
        {
            TrainerProfile profile = TrainerProfile.Load();
            if (kind != TrainerKind.FullGame && !TrainingUnlocked(profile))
            {
                Msg.Show(this,
                    (kind == TrainerKind.Middlegame ? "Middlegame" : "Endgame") + " Training is locked.\n\n" +
                    "Play at least one full game against your Personal Trainer first – " +
                    "to the end (checkmate or a draw). Then Middlegame and Endgame Training are unlocked.",
                    "Locked", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            bool show = kind == TrainerKind.FullGame ? profile.ShowIntro
                      : kind == TrainerKind.Middlegame ? profile.ShowMiddleIntro : profile.ShowEndIntro;
            int color = profile.ColorChoice;
            if (show)
            {
                bool dontShowAgain;
                bool start = kind == TrainerKind.FullGame
                    ? Dialogs.ShowTrainerIntro(this, profile.Elo, ref color, out dontShowAgain)
                    : Dialogs.ShowTrainingIntro(this, kind, profile.Elo, ref color, out dontShowAgain);
                if (!start) return;
                if (dontShowAgain)
                {
                    if (kind == TrainerKind.FullGame) profile.ShowIntro = false;
                    else if (kind == TrainerKind.Middlegame) profile.ShowMiddleIntro = false;
                    else profile.ShowEndIntro = false;
                }
            }
            else if (!Dialogs.AskTrainerColor(this, ref color)) return;
            profile.ColorChoice = color;
            profile.Save();
            mode = GameMode.Trainer;
            trainerKind = kind;
            SetupBar();
            ShowScreen(gamePanel);
            NewTrainerGame();
        }

        // Colors alternate from game to game; the trainer starts at its saved Elo.
        // Middlegame/endgame training first creates a fresh random position in the background.
        void NewTrainerGame()
        {
            trainer = TrainerProfile.Load();
            humanWhite = trainer.TakeNextColor(rnd);
            trainer.Save();
            keptElo = trainer.Elo;
            elo = trainer.Elo;
            flipped = !humanWhite;
            string youPlay = "You play " + (humanWhite ? "White" : "Black") + " – Trainer: " + elo + " Elo";
            if (trainerKind == TrainerKind.FullGame)
            {
                NewGame(null);
                Flash(youPlay, TrainerColor);
                MaybeComputerMove();
                return;
            }

            NewGame(null);
            generating = true;
            int gen = ++searchGen;
            TrainerKind kind = trainerKind;
            RefreshUI(false);
            Thread t = new Thread(delegate()
            {
                Random r = new Random(Guid.NewGuid().GetHashCode());
                Position pos;
                try { pos = kind == TrainerKind.Middlegame ? Training.Middlegame(r) : Training.Endgame(r); }
                catch { pos = null; }
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        if (gen != searchGen || mode != GameMode.Trainer || trainerKind != kind) return;
                        generating = false;
                        NewGame(pos);
                        Flash(youPlay, TrainerColor);
                        MaybeComputerMove();
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        // Applies a rating change to the trainer. The new Elo is only written to disk when
        // a full game is finished (final) – quitting a game halfway keeps the old rating.
        void ChangeTrainerElo(int delta, bool final = false)
        {
            if (trainer == null) return;
            trainer.Elo = TrainerProfile.Clamp(trainer.Elo + delta);
            SaveTrainer(final);
            elo = trainer.Elo;
        }

        // Middlegame / endgame training: the trainer adapts during the game, but your rating
        // (the saved trainer Elo) only changes in full games against the trainer.
        bool PracticeTraining { get { return mode == GameMode.Trainer && trainerKind != TrainerKind.FullGame; } }

        void SaveTrainer(bool final = false)
        {
            if (final && !PracticeTraining) { trainer.Save(); return; }
            int live = trainer.Elo;
            trainer.Elo = keptElo;
            trainer.Save();
            trainer.Elo = live;
        }

        // Play the Computer: beating a computer at least 400 Elo above your trainer gives
        // +40 Elo for every full 400 Elo of difference. Losing costs nothing.
        public static int ComputerWinBonus(int computerElo, int rating)
        {
            int steps = (computerElo - rating) / 400;
            return steps >= 1 ? 40 * steps : 0;
        }

        void ShowSavedList()
        {
            list.Items.Clear();
            List<SavedGame> games = new List<SavedGame>();
            try { games = Storage.All(); }
            catch (Exception ex) { Msg.Show(this, L.T("Could not load saved games:") + "\n" + ex.Message, "Error"); }
            foreach (SavedGame g in games)
            {
                ListViewItem it = new ListViewItem(g.Name);
                it.SubItems.Add(g.Opponent);
                it.SubItems.Add(g.Date.ToString("yyyy-MM-dd HH:mm"));
                it.SubItems.Add(g.Moves.Count.ToString());
                it.SubItems.Add(L.T(g.Result));
                it.Tag = g;
                list.Items.Add(it);
            }
            list.Visible = games.Count > 0;
            listEmpty.Visible = games.Count == 0;
            if (list.Items.Count > 0) list.Items[0].Selected = true;
            UpdateListButtons();
            ShowScreen(listPanel);
            if (list.Visible) list.Focus();
        }

        SavedGame SelectedGame
        {
            get { return list.SelectedItems.Count > 0 ? (SavedGame)list.SelectedItems[0].Tag : null; }
        }

        void UpdateListButtons()
        {
            bool sel = SelectedGame != null;
            SetEnabled(btnOpen, sel, GreenColor, GreenOff);
            SetEnabled(btnDelete, sel, Pal.Danger, BtnOff);
        }

        void OpenSelected()
        {
            SavedGame g = SelectedGame;
            if (g == null) return;
            mode = GameMode.Replay;
            replayGame = g;
            flipped = g.BlackAtBottom;
            CancelThinking();
            history.Clear();
            history.AddRange(Storage.Replay(g));
            idx = history.Count - 1;
            viewIdx = 0;
            ClearSelection();
            SetupBar();
            ShowScreen(gamePanel);
            RefreshUI(false);
        }

        void DeleteSelected()
        {
            SavedGame g = SelectedGame;
            if (g == null) return;
            if (Msg.Show(this, L.F("Really delete \"{0}\"?\nThis cannot be undone.", g.Name),
                                "Delete game", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                                MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            try { File.Delete(g.FilePath); }
            catch (Exception ex) { Msg.Show(this, L.T("Could not delete the game:") + "\n" + ex.Message, "Error"); }
            ShowSavedList();
        }

        void SetupBar()
        {
            bar.SuspendLayout();
            bar.Controls.Clear();
            if (mode == GameMode.Replay)
            {
                btnViewBack.Text = "◀  Back";
                btnViewFwd.Text = "Next  ▶";
                bar.Controls.Add(btnFirst, 0, 0);
                bar.Controls.Add(btnViewBack, 1, 0);
                bar.Controls.Add(btnViewFwd, 2, 0);
                bar.Controls.Add(btnLast, 3, 0);
                bar.Controls.Add(btnToList, 0, 1);
                bar.Controls.Add(btnMenu, 3, 1);
            }
            else
            {
                btnViewBack.Text = "◀  Review";
                btnViewFwd.Text = "Review  ▶";
                bar.Controls.Add(btnViewBack, 0, 0);
                bar.Controls.Add(btnLive, 1, 0);
                bar.Controls.Add(btnViewFwd, 2, 0);
                bar.Controls.Add(btnSave, 3, 0);
                bar.Controls.Add(btnBack, 0, 1);
                bar.Controls.Add(btnFwd, 1, 1);
                bar.Controls.Add(btnNew, 2, 1);
                bar.Controls.Add(btnMenu, 3, 1);
            }
            bar.ResumeLayout();
        }

        // ================= Game flow =================

        void NewGame()
        {
            NewGame(null);
        }

        // start = null: normal starting position
        void NewGame(Position start)
        {
            CancelThinking();
            history.Clear();
            history.Add(start ?? Position.Start());
            idx = 0;
            viewIdx = 0;
            dirty = false;
            currentSave = null;
            trainerScored = false;
            statsScored = false;
            assisted = false;
            inBook = false;
            evalCache.Clear();
            evalGen++;
            generating = false;
            endgamePromptShown = false;
            trainingFinished = false;
            ClearSelection();
            RefreshUI(false);
        }

        GameResult ResultAt(int i) { return Rules.Result(history, i); }

        // Middlegame training: once only a few pieces are left, ask whether to play on
        // Returns true if the player chose to finish here.
        bool CheckMiddlegameOver()
        {
            if (mode != GameMode.Trainer || trainerKind != TrainerKind.Middlegame) return false;
            if (endgamePromptShown || trainingFinished || generating) return false;
            if (ResultAt(idx) != GameResult.Ongoing || !Training.IsEndgame(history[idx])) return false;
            endgamePromptShown = true;
            Update();
            view.Update();
            DialogResult r = Msg.Show(this,
                "You've reached the endgame – the middlegame training is complete!\n\n" +
                "Do you want to keep playing until the end?",
                "Middlegame complete", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r == DialogResult.Yes) return false;
            FinishTraining();
            return true;
        }

        void FinishTraining()
        {
            CancelThinking();
            trainingFinished = true;
            string evalText = "";
            if (Stockfish.Available)
            {
                try
                {
                    int s = Stockfish.Evaluate(history, idx, (List<Move>)null, 12);
                    int you = history[idx].WhiteToMove == humanWhite ? s : -s;
                    string verdict = you > 60 ? "you are better" : you < -60 ? "the trainer is better" : "about equal";
                    evalText = "\n\n" + L.T("Final evaluation:") + " " + FormatEval(you) + "  (" + L.T(verdict) + ")";
                }
                catch { }
            }
            RefreshUI(false);
            Msg.Show(this, L.T("Training finished.") + evalText + "\n\n" + L.F("Trainer rating: {0} Elo", elo) + "\n\n" + L.T("Click \"New Game\" for a fresh middlegame position."),
                            
                            "Middlegame training", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // e.g. "+1.3" or "mate" (from the player's point of view)
        static string FormatEval(int cp)
        {
            if (cp > 9000) return L.T("you have a forced mate");
            if (cp < -9000) return L.T("the trainer has a forced mate");
            return (cp / 100.0).ToString("+0.0;-0.0;0.0", System.Globalization.CultureInfo.InvariantCulture);
        }

        void AskNewGame()
        {
            if (!ConfirmLeave()) return;
            if (mode == GameMode.Trainer) { NewTrainerGame(); return; }
            NewGame();
            MaybeComputerMove();
        }

        // Offers to save before a game with unsaved moves is left or replaced
        bool ConfirmLeave()
        {
            if (!gamePanel.Visible || mode == GameMode.Replay) return true;
            if (dirty && idx > 0)
            {
                DialogResult r = Msg.Show(this, "Do you want to save the game first?", "Save game",
                                                 MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question,
                                                 MessageBoxDefaultButton.Button2); // "No" is preselected
                if (r == DialogResult.Cancel) return false;
                if (r == DialogResult.Yes) return SaveGame();
            }
            return true;
        }

        string ResultText(int i)
        {
            Position p = history[i];
            switch (ResultAt(i))
            {
                case GameResult.Checkmate: return "Checkmate – " + (p.WhiteToMove ? "Black" : "White") + " wins";
                case GameResult.Stalemate: return "Draw – stalemate";
                case GameResult.InsufficientMaterial: return "Draw – insufficient material";
                case GameResult.FiftyMoves: return "Draw – 50-move rule";
                case GameResult.Repetition: return "Draw – threefold repetition";
                default: return trainingFinished && i == idx ? "training finished" : "unfinished";
            }
        }

        bool SaveGame()
        {
            if (mode == GameMode.Replay || idx == 0) return true;
            string date = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            if (currentSave == null)
            {
                string suggestion = mode == GameMode.Computer && opening != null ? opening.Name + " (" + elo + " Elo), " + date
                    : mode == GameMode.Computer ? "vs Computer (" + elo + " Elo), " + date
                    : mode == GameMode.Trainer ? TrainerTitle + " vs Trainer (" + elo + " Elo), " + date
                    : "Game from " + date;
                string name = Dialogs.AskName(this, suggestion);
                if (name == null) return false;
                currentSave = new SavedGame();
                currentSave.Name = name;
            }
            currentSave.Opponent = IsCpu
                ? (mode == GameMode.Trainer ? "Trainer " : "Computer ") + elo + " (you: " + (humanWhite ? "White" : "Black") + ")"
                : "Friend";
            if (mode == GameMode.Trainer && trainerKind != TrainerKind.FullGame)
                currentSave.Opponent = (trainerKind == TrainerKind.Middlegame ? "Middlegame: " : "Endgame: ") + currentSave.Opponent;
            currentSave.BlackAtBottom = flipped;
            currentSave.StartFen = Rules.RepetitionKey(history[0]) == Rules.RepetitionKey(Position.Start())
                ? null : history[0].ToFen();
            currentSave.Date = DateTime.Now;
            currentSave.Moves = new List<Move>();
            for (int i = 1; i <= idx; i++)
                currentSave.Moves.Add(new Move(history[i].LastFrom, history[i].LastTo, history[i].LastPromo));
            currentSave.Result = ResultText(idx);
            currentSave.Brilliant = new List<int>();
            for (int i = 1; i <= idx; i++)
                if (history[i].Brilliant) currentSave.Brilliant.Add(i);
            try { Storage.Save(currentSave); }
            catch (Exception ex)
            {
                Msg.Show(this, L.T("Could not save the game:") + "\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
            dirty = false;
            Flash("Game saved ✓", Pal.AccentGreen);
            return true;
        }

        void Flash(string msg, Color color)
        {
            SetFlash(msg, color);
            RefreshUI(false);
        }

        // Shows a message in the status line for a few seconds
        void SetFlash(string msg, Color color)
        {
            flash = msg;
            flashColor = color;
            flashTimer.Stop();
            flashTimer.Start();
        }

        void ViewTo(int v)
        {
            v = Math.Max(0, Math.Min(idx, v));
            if (v == viewIdx) return;
            viewIdx = v;
            ClearSelection();
            RefreshUI(false);
        }

        bool CanUndo()
        {
            if (mode == GameMode.Replay || mode == GameMode.Trainer) return false; // no take-backs against the trainer
            if (mode == GameMode.Friend) return idx > 0;
            for (int j = idx - 1; j >= 0; j--)
                if (history[j].WhiteToMove == humanWhite) return true;
            return false;
        }

        void Undo()
        {
            if (!CanUndo()) return;
            if (mode == GameMode.Computer) assisted = true;
            CancelThinking();
            idx--;
            if (mode == GameMode.Computer)
                while (idx > 0 && history[idx].WhiteToMove != humanWhite) idx--;
            viewIdx = idx;
            dirty = true;
            ClearSelection();
            RefreshUI(false);
            MaybeComputerMove();
        }

        void Redo()
        {
            if (mode == GameMode.Replay || mode == GameMode.Trainer || idx >= history.Count - 1) return;
            CancelThinking();
            idx++;
            if (mode == GameMode.Computer)
                while (idx < history.Count - 1 && history[idx].WhiteToMove != humanWhite) idx++;
            viewIdx = idx;
            dirty = true;
            ClearSelection();
            RefreshUI(false);
            MaybeComputerMove();
        }

        void ClearSelection()
        {
            selected = -1;
            selMoves = new List<Move>();
            dragging = false;
        }

        bool CanInteract
        {
            get
            {
                if (mode == GameMode.Replay || Viewing || thinking || generating || trainingFinished) return false;
                if (IsCpu && Cur.WhiteToMove != humanWhite) return false;
                return ResultAt(viewIdx) == GameResult.Ongoing;
            }
        }

        void Select(int sq)
        {
            selected = sq;
            selMoves = new List<Move>();
            foreach (Move m in Rules.LegalMoves(Cur))
                if (m.From == sq) selMoves.Add(m);
        }

        bool IsTarget(int sq)
        {
            foreach (Move m in selMoves) if (m.To == sq) return true;
            return false;
        }

        void Push(Position next, bool follow)
        {
            PlayMoveSound(history[idx], next);
            if (idx < history.Count - 1) history.RemoveRange(idx + 1, history.Count - idx - 1);
            history.Add(next);
            idx++;
            if (follow) viewIdx = idx;
            dirty = true;
        }

        void MakeMove(int to)
        {
            List<Move> cands = new List<Move>();
            foreach (Move m in selMoves) if (m.To == to) cands.Add(m);
            if (cands.Count == 0) return;
            Move mv = cands[0];
            if (cands.Count > 1)
            {
                dragging = false;
                view.Invalidate();
                sbyte promo = Dialogs.AskPromotion(this, Cur.WhiteToMove);
                foreach (Move m in cands) if (m.Promo == promo) mv = m;
            }
            Push(Rules.Apply(Cur, mv), true);
            ClearSelection();
            CheckBrilliant(idx);
            RefreshUI(true);
            if (CheckMiddlegameOver()) return;
            MaybeComputerMove();
        }


        // Checks a move you played in the background; marks it with !! if Stockfish rates it brilliant
        void CheckBrilliant(int i)
        {
            if (!Stockfish.Available || i < 1) return;
            Position target = history[i];
            // quick check first: only real sacrifices need the expensive Stockfish analysis
            if (Brilliance.SacrificeSize(history[i - 1], target) < 200) return;
            List<Position> snap = history.GetRange(0, i + 1);
            Thread t = new Thread(delegate()
            {
                bool brilliant = false;
                try { brilliant = Brilliance.IsBrilliant(snap, i); }
                catch { }
                if (!brilliant) return;
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        if (i >= history.Count || history[i] != target) return; // move was taken back meanwhile
                        target.Brilliant = true;
                        if (currentSave != null) dirty = true;
                        if (mode == GameMode.Computer || mode == GameMode.Trainer)
                        {
                            PlayerStats.Current.Brilliant++;
                            PlayerStats.Current.Save();
                        }
                        SetFlash("Brilliant move!!", Gfx.Brilliant);
                        RefreshUI(false);
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        // ================= Computer opponent =================

        void CancelThinking()
        {
            searchGen++;
            thinking = false;
        }

        void MaybeComputerMove()
        {
            if (!IsCpu || thinking || generating || trainingFinished || !gamePanel.Visible) return;
            Position p = history[idx];
            if (p.WhiteToMove == humanWhite || ResultAt(idx) != GameResult.Ongoing) return;

            thinking = true;
            int gen = ++searchGen;
            List<Position> snap = history.GetRange(0, idx + 1);
            int at = idx;
            int e = elo;
            Move book = new Move(-1, -1, 0); string variation = null;
            bool fromBook = mode == GameMode.Computer && opening != null && opening.BookMove(snap[at], rnd, out book, out variation);
            if (opening != null && mode == GameMode.Computer)
            {
                if (fromBook) SetFlash(opening.Name + (variation.Length > 0 ? " – " + variation : ""), Pal.MenuTeal);
                else if (inBook) SetFlash((at < OpeningPhasePlies ? "Left the known lines – the computer keeps to the ideas of the opening"
                                                         : "End of the known lines – the computer plays on by itself"), Pal.AccentOrange);
                inBook = fromBook;
            }
            Opening op = mode == GameMode.Computer ? opening : null;
            bool openingPhase = op != null && !fromBook && at < OpeningPhasePlies;
            // Trainer: judge the move you just played before answering it
            bool judge = mode == GameMode.Trainer && at > 0 && snap[at - 1].WhiteToMove == humanWhite;
            bool practice = PracticeTraining;   // middlegame / endgame training: no Elo changes
            RefreshUI(false);

            Thread t = new Thread(delegate()
            {
                Stopwatch sw = Stopwatch.StartNew();
                Func<bool> stop = delegate { return gen != searchGen; };
                int loss = -1;
                if (judge)
                {
                    try { loss = TrainerProfile.MoveLoss(snap, at - 1); }
                    catch { loss = -1; }
                    if (loss >= 0 && !practice) e = TrainerProfile.Clamp(e + TrainerProfile.DeltaForMove(loss));
                }
                Move m;
                try
                {
                    if (fromBook)
                        m = book;
                    else if (openingPhase)
                        m = OpeningStyleMove(op, snap, at, stop);
                    else if (e >= 1320 && Stockfish.Available)
                        m = Stockfish.BestMove(snap, at, e, e >= 3200 ? 1500 : 800);
                    else
                        m = Engine.BestMove(snap[at], e, stop, rnd);
                }
                catch
                {
                    m = Engine.BestMove(snap[at], 1400, stop, rnd);
                }
                int wait = 600 - (int)sw.ElapsedMilliseconds;
                if (wait > 0) Thread.Sleep(wait);
                try { BeginInvoke((Action)delegate { OnComputerMove(gen, at, m, loss); }); }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void OnComputerMove(int gen, int at, Move m, int loss)
        {
            if (gen != searchGen || at != idx || !IsCpu || trainingFinished) return;
            thinking = false;
            if (loss >= 0 && PracticeTraining)
                SetFlash(L.T(TrainerProfile.QualityName(loss)), loss <= 50 ? Pal.AccentGreen : Pal.AccentOrange);
            else if (loss >= 0 && mode == GameMode.Trainer)
            {
                int delta = TrainerProfile.DeltaForMove(loss);
                ChangeTrainerElo(delta);
                SetFlash(L.T(TrainerProfile.QualityName(loss)) + "   " + L.T("Trainer") + " " + (delta > 0 ? "+" : "") + delta + " → " + elo + " Elo",
                         delta > 0 ? Pal.AccentGreen : Pal.AccentOrange);
            }
            if (m.From < 0) { RefreshUI(false); return; }
            Position next = Rules.Apply(history[idx], m);
            bool follow = viewIdx == idx || Rules.Result(next) != GameResult.Ongoing;
            Push(next, follow);
            RefreshUI(follow);
            CheckMiddlegameOver();
        }

        // ================= Status and buttons =================

        void RefreshUI(bool announce)
        {
            if (history.Count == 0) return;
            Position p = Cur;
            GameResult res = ResultAt(viewIdx);
            string msg;
            Color col = Pal.Text;
            Color blue = Pal.AccentBlue;

            if (mode == GameMode.Replay)
            {
                msg = L.F("Move {0} of {1}", viewIdx, idx);
                if (viewIdx == idx && res != GameResult.Ongoing) msg += "  –  " + L.T(ResultText(viewIdx));
                col = blue;
            }
            else
            {
                string side = p.WhiteToMove ? "White" : "Black";
string cpuWins = L.T("Checkmate! The " + CpuName + " wins.");
                bool humanToMove = p.WhiteToMove == humanWhite;
                switch (res)
                {
                    case GameResult.Checkmate:
                        if (IsCpu)
                            msg = humanToMove ? cpuWins : L.T("Checkmate! You win!");
                        else
                            msg = L.T("Checkmate! " + (p.WhiteToMove ? "Black" : "White") + " wins.");
                        col = Pal.AccentYellow;
                        break;
                    case GameResult.Stalemate:
                        msg = L.T("Draw – stalemate."); col = blue; break;
                    case GameResult.InsufficientMaterial:
                        msg = L.T("Draw – insufficient material."); col = blue; break;
                    case GameResult.FiftyMoves:
                        msg = L.T("Draw – 50-move rule."); col = blue; break;
                    case GameResult.Repetition:
                        msg = L.T("Draw – threefold repetition."); col = blue; break;
                    default:
                        if (IsCpu)
                            msg = L.T(humanToMove ? "Your move" : (mode == GameMode.Trainer ? "Trainer" : "Computer") + " is thinking …");
                        else
                            msg = L.T(side + " to move");
                        if (mode == GameMode.Trainer) msg += "   ·   " + L.F("Trainer {0} Elo", elo);
                        if (Rules.InCheck(p)) { msg += " – " + L.T("Check!"); col = Pal.AccentRed; }
                        break;
                }
                if (trainingFinished && res == GameResult.Ongoing)
                {
                    msg = L.T("Training finished – click New Game for a new position");
                    col = TrainerColor;
                }
                if (Viewing)
                {
                    msg = L.F("Reviewing: move {0} of {1}", viewIdx, idx);
                    col = blue;
                }
            }
            if (flash != null) { msg = flash; col = flashColor; }
            if (generating)
            {
                msg = L.T("Setting up a new " + (trainerKind == TrainerKind.Middlegame ? "middlegame" : "endgame") + " position …");
                col = TrainerColor;
            }
            status.Text = msg;
            status.ForeColor = col;

            SetEnabled(btnViewBack, viewIdx > 0, ViewColor, ViewOff);
            SetEnabled(btnViewFwd, viewIdx < idx, ViewColor, ViewOff);
            SetEnabled(btnFirst, viewIdx > 0, ViewColor, ViewOff);
            SetEnabled(btnLast, viewIdx < idx, ViewColor, ViewOff);
            SetEnabled(btnLive, Viewing, ViewColor, ViewOff);
            SetEnabled(btnBack, CanUndo(), BtnColor, BtnOff);
            SetEnabled(btnFwd, mode != GameMode.Replay && idx < history.Count - 1, BtnColor, BtnOff);
            SetEnabled(btnSave, mode != GameMode.Replay && idx > 0, GreenColor, GreenOff);
            SetEnabled(btnNew, true, BtnColor, BtnOff);
            SetEnabled(btnMenu, true, BtnColor, BtnOff);
            SetEnabled(btnToList, true, BtnColor, BtnOff);
            UpdateTitle();
            modeGear.Visible = ModeKey != null;
            hintLamp.Visible = HintsAllowed;
            RequestEval();
            view.Invalidate();
            caps.Invalidate();

            if (announce && res != GameResult.Ongoing && mode != GameMode.Replay)
            {
                string boxMsg = msg;
                int eloBefore = 0, eloAfter = 0;   // shown in the Elo pop-up after the game
                string eloReason = null;
                int you = res == GameResult.Checkmate ? (p.WhiteToMove == humanWhite ? -1 : 1) : 0;
                if (!statsScored && (mode == GameMode.Computer || mode == GameMode.Trainer))
                {
                    statsScored = true;
                    PlayerStats st = PlayerStats.Current;
                    if (humanWhite) st.WhiteGames++; else st.BlackGames++;
                    if (mode == GameMode.Computer && opening == null)
                    {
                        st.AddComputerGame(elo, you);
                        TrainerProfile tp = TrainerProfile.Load();
                        int bonus = you > 0 ? ComputerWinBonus(elo, tp.Elo) : 0;
                        if (bonus > 0 && assisted)
                            boxMsg += "\n\n" + L.T("No Elo bonus this time – you used a hint or took back a move.");
                        else if (bonus > 0)
                        {
                            int before = tp.Elo;
                            tp.Elo = TrainerProfile.Clamp(tp.Elo + bonus);
                            tp.Save();
                            eloBefore = before; eloAfter = tp.Elo;
                            eloReason = "You beat a computer " + (elo - before) + " Elo stronger than you!";
                        }
                    }
                    else if (trainerKind == TrainerKind.FullGame)
                    {
                        if (you > 0) st.TrainerWins++; else if (you < 0) st.TrainerLosses++;
                    }
                    else if (you > 0 && trainerKind == TrainerKind.Middlegame) st.MiddleWins++;
                    else if (you > 0 && trainerKind == TrainerKind.Endgame) st.EndWins++;
                    st.Save();
                }
                if (mode == GameMode.Trainer && !trainerScored && trainer != null)
                {
                    // Rate the finished game once: win = trainer gets stronger, loss = weaker
                    trainerScored = true;
                    int outcome = res == GameResult.Checkmate ? (p.WhiteToMove == humanWhite ? -1 : 1) : 0;
                    int before = trainer.Elo;
                    string head = L.T(outcome > 0 ? "Checkmate! You win!" : outcome < 0 ? "Checkmate! The trainer wins." : ResultText(viewIdx) + ".");
                    if (PracticeTraining)
                    {
                        // middlegame / endgame training doesn't count: no Elo, no record
                        boxMsg = head + "\n\n" + L.F("Your rating stays at {0} Elo – only full games against the Personal Trainer change it.", keptElo);
                    }
                    else
                    {
                        trainer.Games++;
                        if (outcome > 0) trainer.Wins++; else if (outcome < 0) trainer.Losses++; else trainer.Draws++;
                        ChangeTrainerElo(TrainerProfile.DeltaForResult(outcome), true);
                        int moves = before - keptElo, result = trainer.Elo - before;
                        eloBefore = keptElo; eloAfter = trainer.Elo;
                        keptElo = trainer.Elo;   // the finished game's rating is now the saved one
                        eloReason = "Your moves: " + (moves >= 0 ? "+" : "−") + Math.Abs(moves) + "   ·   " +
                                    (outcome > 0 ? "Win" : outcome < 0 ? "Loss" : "Draw") + ": " + (result >= 0 ? "+" : "−") + Math.Abs(result);
                        boxMsg = head + "\n\n" + L.F("Trainer rating: {0} → {1} Elo", before, trainer.Elo) +
                                 "\n" + L.F("Your record: {0} wins, {1} draws, {2} losses", trainer.Wins, trainer.Draws, trainer.Losses);
                    }
                    UpdateTitle();
                }
                Update();
                view.Update();
                Msg.Show(this, boxMsg, "Game over", MessageBoxButtons.OK, MessageBoxIcon.Information);
                if (eloReason != null) Dialogs.ShowEloChange(this, eloBefore, eloAfter, eloReason);
            }
        }

        static void SetEnabled(Button b, bool on, Color onColor, Color offColor)
        {
            b.Enabled = on;
            b.BackColor = on ? onColor : offColor;
            b.ForeColor = Pal.TextOn(onColor);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F11 || (keyData == Keys.Escape && fullscreen && (!gamePanel.Visible || viewIdx == idx)))
            {
                ToggleFullscreen();
                return true;
            }
            if (gamePanel.Visible)
            {
                if (keyData == Keys.Left) { ViewTo(viewIdx - 1); return true; }
                if (keyData == Keys.Right) { ViewTo(viewIdx + 1); return true; }
                if (keyData == Keys.Home) { ViewTo(0); return true; }
                if (keyData == Keys.End || keyData == Keys.Escape) { ViewTo(idx); return true; }
                if (keyData == (Keys.Control | Keys.Z)) { Undo(); return true; }
                if (keyData == (Keys.Control | Keys.Y)) { Redo(); return true; }
                if (keyData == (Keys.Control | Keys.S)) { SaveGame(); return true; }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (gamePanel.Visible && !ConfirmLeave()) { e.Cancel = true; return; }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            CancelThinking();
            Stockfish.Shutdown();
            base.OnFormClosed(e);
        }

        // ================= Mouse input =================

        void Geometry(out int sz, out int ox, out int oy)
        {
            int w = view.ClientSize.Width, h = view.ClientSize.Height;
            int bar = EvalBarOn ? Math.Max(22, Math.Min(w, h) / 24) + 10 : 0;   // room for the evaluation bar
            sz = Math.Max(8, (Math.Min(w - bar, h) - 16) / 8);
            ox = (w - sz * 8 - bar) / 2 + bar;
            oy = (h - sz * 8) / 2;
        }

        // ================= Evaluation bar =================

        // ================= Hints =================

        // Only in "Play the Computer" – not against the trainer, in training or in Openings
        bool HintsAllowed { get { return mode == GameMode.Computer && opening == null; } }

        void RequestHint()
        {
            if (!HintsAllowed || hintRunning || Viewing || thinking) return;
            if (Cur.WhiteToMove != humanWhite || ResultAt(idx) != GameResult.Ongoing) return;
            if (hintFor == Cur) return;   // already shown
            hintRunning = true;
            Flash("Looking for the best move …", Pal.AccentYellow);
            List<Position> snap = history.GetRange(0, idx + 1);
            int at = idx;
            Position target = history[idx];
            Thread t = new Thread(delegate()
            {
                Move m;
                try
                {
                    m = Stockfish.Available ? Stockfish.BestMove(snap, at, 3200, 1000)
                                            : Engine.BestMove(snap[at], 3200, delegate { return false; }, new Random());
                }
                catch { m = new Move(-1, -1, 0); }
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        hintRunning = false;
                        if (m.From < 0 || idx >= history.Count || history[idx] != target) { RefreshUI(false); return; }
                        hintFor = target;
                        hintMove = m;
                        assisted = true;
                        Flash(L.T("Hint:") + " " + Stockfish.SquareName(m.From) + " → " + Stockfish.SquareName(m.To), Pal.AccentYellow);
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        // Yellow squares and an arrow for the hint move
        void DrawHint(Graphics g, int sz, int ox, int oy)
        {
            if (hintFor == null || hintFor != Cur || viewIdx != idx) return;
            int fr, fc, tr, tc;
            ToScreen(hintMove.From, out fr, out fc);
            ToScreen(hintMove.To, out tr, out tc);
            using (Brush b = new SolidBrush(Color.FromArgb(110, 255, 200, 40)))
            {
                g.FillRectangle(b, ox + fc * sz, oy + fr * sz, sz, sz);
                g.FillRectangle(b, ox + tc * sz, oy + tr * sz, sz, sz);
            }
            using (Pen arrow = new Pen(Color.FromArgb(200, 240, 160, 20), Math.Max(3f, sz * 0.14f)))
            {
                arrow.CustomEndCap = new AdjustableArrowCap(3f, 3f, true);
                arrow.StartCap = LineCap.Round;
                g.DrawLine(arrow, ox + fc * sz + sz / 2f, oy + fr * sz + sz / 2f, ox + tc * sz + sz / 2f, oy + tr * sz + sz / 2f);
            }
        }

        // Which mode's settings apply right now (null in replays)
        string ModeKey
        {
            get
            {
                if (mode == GameMode.Friend) return "Friend";
                if (mode == GameMode.Computer) return opening != null ? "Openings" : "Computer";
                if (mode == GameMode.Trainer)
                    return trainerKind == TrainerKind.Middlegame ? "Middlegame" : trainerKind == TrainerKind.Endgame ? "Endgame" : "Trainer";
                return null;
            }
        }

        string ModeTitle
        {
            get
            {
                switch (ModeKey)
                {
                    case "Friend": return "Play a Friend";
                    case "Computer": return "Play the Computer";
                    case "Openings": return "Openings";
                    case "Trainer": return "Personal Trainer";
                    case "Middlegame": return "Middlegame Training";
                    case "Endgame": return "Endgame Training";
                }
                return "Game";
            }
        }

        bool EvalBarOn { get { return gamePanel != null && gamePanel.Visible && Theme.EvalBar(ModeKey) && !generating; } }

        // Evaluates the shown position in the background (once per position)
        void RequestEval()
        {
            if (!EvalBarOn || history.Count == 0 || evalRunning) return;
            Position p = history[viewIdx];
            if (evalCache.ContainsKey(p) || ResultAt(viewIdx) != GameResult.Ongoing) return;
            evalRunning = true;
            int gen = evalGen;
            List<Position> snap = history.GetRange(0, viewIdx + 1);
            int at = viewIdx;
            Thread t = new Thread(delegate()
            {
                int s = 0;
                bool ok = true;
                try
                {
                    s = Stockfish.Available ? Stockfish.Evaluate(snap, at, (List<Move>)null, 13) : Engine.Analyze(snap[at], null, 3);
                }
                catch { ok = false; }
                if (!snap[at].WhiteToMove) s = -s;
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        evalRunning = false;
                        if (ok && gen == evalGen) evalCache[snap[at]] = s;
                        view.Invalidate();
                        RequestEval();   // the shown position may have changed meanwhile
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        // Draws the bar left of the board: white part = White's share, with the score at the leader's end
        void DrawEvalBar(Graphics g, int sz, int ox, int oy)
        {
            int bw = Math.Max(22, Math.Min(view.ClientSize.Width, view.ClientSize.Height) / 24);
            Rectangle r = new Rectangle(ox - bw - 10, oy, bw, sz * 8);
            GameResult res = ResultAt(viewIdx);
            Position p = history[viewIdx];
            double white;   // 0..1 share of White
            string label;
            bool known = true;
            int s;
            if (res == GameResult.Checkmate) { white = p.WhiteToMove ? 0 : 1; label = p.WhiteToMove ? "0-1" : "1-0"; }
            else if (res != GameResult.Ongoing) { white = 0.5; label = "½"; }
            else if (evalCache.TryGetValue(p, out s))
            {
                if (Math.Abs(s) > 9000)
                {
                    white = s > 0 ? 1 : 0;
                    label = "M" + (10000 - Math.Abs(s));
                }
                else
                {
                    white = 1 / (1 + Math.Exp(-s / 250.0));
                    white = Math.Max(0.04, Math.Min(0.96, white));
                    double pawns = Math.Abs(s) / 100.0;
                    label = pawns >= 10 ? ((int)pawns).ToString() : pawns.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
                    if (s != 0) label = (s > 0 ? "+" : "−") + label;
                }
            }
            else { white = 0.5; label = "…"; known = false; }

            int wh = (int)Math.Round(r.Height * white);
            Rectangle top = new Rectangle(r.X, r.Y, r.Width, r.Height - wh);      // Black's side unless flipped
            Rectangle bottom = new Rectangle(r.X, r.Bottom - wh, r.Width, wh);
            if (flipped) { top = new Rectangle(r.X, r.Y, r.Width, wh); bottom = new Rectangle(r.X, r.Y + wh, r.Width, r.Height - wh); }
            Color whiteC = Color.FromArgb(240, 240, 236), blackC = Color.FromArgb(52, 52, 56);
            using (Brush wb = new SolidBrush(whiteC))
            using (Brush bb = new SolidBrush(blackC))
            {
                g.FillRectangle(flipped ? wb : bb, top);
                g.FillRectangle(flipped ? bb : wb, bottom);
            }
            using (Pen frame = new Pen(Color.FromArgb(110, 128, 128, 128))) g.DrawRectangle(frame, r);

            // Score at the end of the side that is better (White's end when equal or unknown)
            bool whiteLeads = white >= 0.5;
            bool atBottom = whiteLeads != flipped;
            using (Font f = new Font("Segoe UI", Math.Max(7f, bw * 0.36f), FontStyle.Bold, GraphicsUnit.Pixel))
            using (StringFormat sf = new StringFormat())
            using (Brush tb = new SolidBrush(known && !whiteLeads ? whiteC : blackC))
            {
                sf.Alignment = StringAlignment.Center;
                float th = f.GetHeight(g);
                float y = atBottom ? r.Bottom - th - 3 : r.Y + 3;
                g.DrawString(label, f, tb, new RectangleF(r.X - 6, y, r.Width + 12, th), sf);
            }
        }

        // Square -> screen row/column (takes a flipped board into account)
        void ToScreen(int sq, out int sr, out int sc)
        {
            sr = sq / 8; sc = sq % 8;
            if (flipped) { sr = 7 - sr; sc = 7 - sc; }
        }

        int Hit(Point pt)
        {
            int sz, ox, oy;
            Geometry(out sz, out ox, out oy);
            if (pt.X < ox || pt.Y < oy) return -1;
            int c = (pt.X - ox) / sz, r = (pt.Y - oy) / sz;
            if (c > 7 || r > 7) return -1;
            if (flipped) { r = 7 - r; c = 7 - c; }
            return r * 8 + c;
        }

        bool OwnPiece(int sq)
        {
            if (sq < 0 || !CanInteract) return false;
            sbyte v = Cur.B[sq];
            return Cur.WhiteToMove ? v > 0 : v < 0;
        }

        void OnMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) { ClearSelection(); view.Invalidate(); return; }
            int sq = Hit(e.Location);
            if (selected >= 0 && IsTarget(sq)) { MakeMove(sq); return; }
            if (OwnPiece(sq))
            {
                Select(sq);
                dragging = true;
                dragMoved = false;
                downPt = e.Location;
                dragPt = e.Location;
            }
            else ClearSelection();
            view.Invalidate();
        }

        void OnMouseMove(object sender, MouseEventArgs e)
        {
            int sq = Hit(e.Location);
            view.Cursor = OwnPiece(sq) || IsTarget(sq) ? Cursors.Hand : Cursors.Default;
            if (!dragging) return;
            if (Math.Abs(e.X - downPt.X) + Math.Abs(e.Y - downPt.Y) > 4) dragMoved = true;
            dragPt = e.Location;
            view.Invalidate();
        }

        void OnMouseUp(object sender, MouseEventArgs e)
        {
            if (!dragging) return;
            dragging = false;
            int sq = Hit(e.Location);
            if (dragMoved && sq != selected)
            {
                if (IsTarget(sq)) { MakeMove(sq); return; }
                ClearSelection();
            }
            view.Invalidate();
        }

        // ================= Drawing =================

        void OnPaintCaptures(object sender, PaintEventArgs e)
        {
            if (history.Count == 0) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            Position p = Cur;
            int balance = Rules.MaterialBalance(p);
            int rowH = caps.ClientSize.Height / 2;
            string wName = L.T("White"), bName = L.T("Black");
            if (IsCpu)
            {
                string cpu = " (" + L.T(mode == GameMode.Trainer ? "Trainer" : "CPU") + ")";
                wName += humanWhite ? " (" + L.T("You") + ")" : cpu;
                bName += humanWhite ? cpu : " (" + L.T("You") + ")";
            }
            DrawCaptureRow(g, wName, bName, p.CapturedByWhite, false, balance > 0 ? balance : 0, 0, rowH);
            DrawCaptureRow(g, bName, wName, p.CapturedByBlack, true, balance < 0 ? -balance : 0, rowH, rowH);
        }

        // One row: player name, the pieces this player has captured, and "+N" for a material lead
        void DrawCaptureRow(Graphics g, string name, string otherName, int[] captured, bool piecesAreWhite, int lead, int y, int h)
        {
            int sz, ox, oy;
            Geometry(out sz, out ox, out oy);
            float x = Math.Max(10, ox);
            using (Font nameFont = new Font("Segoe UI", h * 0.42f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (Brush nameBrush = new SolidBrush(Pal.TextDim))
            {
                SizeF n1 = g.MeasureString(name + ":", nameFont);
                SizeF n2 = g.MeasureString(otherName + ":", nameFont);
                g.DrawString(name + ":", nameFont, nameBrush, x, y + (h - n1.Height) / 2);
                x += Math.Max(n1.Width, n2.Width) + 8;
            }

            float ps = h * 0.9f;
            float py = y + (h - ps) / 2;
            sbyte[] order = { Rules.Q, Rules.R, Rules.B, Rules.N, Rules.P };
            List<KeyValuePair<float, sbyte>> items = new List<KeyValuePair<float, sbyte>>();
            float cx = x + 6;
            foreach (sbyte t in order)
            {
                int count = captured[t];
                if (count == 0) continue;
                for (int k = 0; k < count; k++)
                {
                    items.Add(new KeyValuePair<float, sbyte>(cx, t));
                    cx += ps * 0.5f;
                }
                cx += ps * 0.3f;
            }
            bool any = items.Count > 0;
            if (any)
            {
                float right = items[items.Count - 1].Key + ps + 6;
                RectangleF tray = new RectangleF(x, y + 3, right - x, h - 6);
                using (GraphicsPath gp = new GraphicsPath())
                {
                    float d = Math.Min(tray.Height, 14f);
                    gp.AddArc(tray.X, tray.Y, d, d, 180, 90);
                    gp.AddArc(tray.Right - d, tray.Y, d, d, 270, 90);
                    gp.AddArc(tray.Right - d, tray.Bottom - d, d, d, 0, 90);
                    gp.AddArc(tray.X, tray.Bottom - d, d, d, 90, 90);
                    gp.CloseFigure();
                    using (Brush b = new SolidBrush(Gfx.Light)) g.FillPath(b, gp);
                }
                foreach (KeyValuePair<float, sbyte> it in items)
                    Gfx.DrawPiece(g, (sbyte)(piecesAreWhite ? it.Value : -it.Value), new RectangleF(it.Key, py, ps, ps), true);
                x = right + 4;
            }
            else
            {
                using (Font f = new Font("Segoe UI", h * 0.36f, FontStyle.Italic, GraphicsUnit.Pixel))
                using (Brush b = new SolidBrush(Pal.TextFaint))
                {
                    SizeF s = g.MeasureString("nothing captured yet", f);
                    g.DrawString(L.T("nothing captured yet"), f, b, x, y + (h - s.Height) / 2);
                    x += s.Width;
                }
            }
            if (lead > 0)
            {
                using (Font f = new Font("Segoe UI", h * 0.48f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (Brush b = new SolidBrush(Pal.AccentGreen))
                {
                    string txt = "+" + lead;
                    SizeF s = g.MeasureString(txt, f);
                    g.DrawString(txt, f, b, x + (any ? 4 : 10), y + (h - s.Height) / 2);
                }
            }
        }

        // Round "!!" badge in the top-right corner of a square
        void DrawBrilliantBadge(Graphics g, int sq, int sz, int ox, int oy)
        {
            int sr, sc;
            ToScreen(sq, out sr, out sc);
            float d = sz * 0.5f;
            float x = ox + (sc + 1) * sz - d * 0.75f, y = oy + sr * sz - d * 0.25f;
            Gfx.DrawBrilliantBadge(g, new RectangleF(x, y, d, d));
        }

        void OnPaintBoard(object sender, PaintEventArgs e)
        {
            if (history.Count == 0) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            int sz, ox, oy;
            Geometry(out sz, out ox, out oy);
            Position p = Cur;
            if (EvalBarOn) DrawEvalBar(g, sz, ox, oy);

            int checkSq = Rules.InCheck(p) ? Rules.KingSquare(p, p.WhiteToMove) : -1;

            using (Font coord = new Font("Segoe UI", Math.Max(7f, sz / 6.5f), FontStyle.Bold, GraphicsUnit.Pixel))
            using (Brush lastMove = new SolidBrush(Color.FromArgb(120, 255, 235, 60)))
            using (Brush selBrush = new SolidBrush(Color.FromArgb(150, 120, 200, 80)))
            using (Brush dot = new SolidBrush(Color.FromArgb(90, 20, 60, 20)))
            {
                for (int sq = 0; sq < 64; sq++)
                {
                    int r = sq / 8, c = sq % 8, sr, sc;
                    ToScreen(sq, out sr, out sc);
                    Rectangle rc = new Rectangle(ox + sc * sz, oy + sr * sz, sz, sz);
                    bool light = (r + c) % 2 == 0;
                    CustomArt.FillBoardSquare(g, rc, light, sr, sc);
                    if (Theme.HighlightLastMove && sq == p.LastTo) g.FillRectangle(lastMove, rc); // only where the piece now stands
                    if (sq == selected) g.FillRectangle(selBrush, rc);
                    if (sq == checkSq)
                    {
                        using (GraphicsPath gp = new GraphicsPath())
                        {
                            gp.AddEllipse(rc.X - sz * 0.15f, rc.Y - sz * 0.15f, sz * 1.3f, sz * 1.3f);
                            using (PathGradientBrush pg = new PathGradientBrush(gp))
                            {
                                pg.CenterColor = Color.FromArgb(230, 255, 0, 0);
                                pg.SurroundColors = new Color[] { Color.FromArgb(0, 255, 0, 0) };
                                g.SetClip(rc);
                                g.FillPath(pg, gp);
                                g.ResetClip();
                            }
                        }
                    }

                    using (Brush cb = new SolidBrush(light ? Gfx.Dark : Gfx.Light))
                    {
                        if (sc == 0) g.DrawString((8 - r).ToString(), coord, cb, rc.X + 2, rc.Y + 1);
                        if (sr == 7)
                        {
                            string f = ((char)('a' + c)).ToString();
                            SizeF fs = g.MeasureString(f, coord);
                            g.DrawString(f, coord, cb, rc.Right - fs.Width - 1, rc.Bottom - fs.Height);
                        }
                    }

                    bool hideForDrag = dragging && dragMoved && sq == selected;
                    if (!hideForDrag) Gfx.DrawPiece(g, p.B[sq], rc);
                }

                foreach (Move m in selMoves)
                {
                    if (m.Promo != 0 && m.Promo != Rules.Q) continue;
                    int sr, sc;
                    ToScreen(m.To, out sr, out sc);
                    float x = ox + sc * sz, y = oy + sr * sz;
                    bool capture = p.B[m.To] != 0 || (Math.Abs((int)p.B[m.From]) == Rules.P && m.To == p.Ep);
                    if (capture)
                    {
                        using (Pen ring = new Pen(Color.FromArgb(110, 20, 60, 20), sz * 0.08f))
                            g.DrawEllipse(ring, x + sz * 0.06f, y + sz * 0.06f, sz * 0.88f, sz * 0.88f);
                    }
                    else
                    {
                        float d = sz * 0.3f;
                        g.FillEllipse(dot, x + (sz - d) / 2, y + (sz - d) / 2, d, d);
                    }
                }

                DrawHint(g, sz, ox, oy);
                if (p.Brilliant && p.LastTo >= 0) DrawBrilliantBadge(g, p.LastTo, sz, ox, oy);

                if (dragging && dragMoved && selected >= 0)
                {
                    RectangleF rf = new RectangleF(dragPt.X - sz * 0.55f, dragPt.Y - sz * 0.55f, sz * 1.1f, sz * 1.1f);
                    Gfx.DrawPiece(g, p.B[selected], rf);
                }
            }

            using (Pen frame = new Pen(Pal.Frame, 2))
                g.DrawRectangle(frame, ox - 1, oy - 1, sz * 8 + 1, sz * 8 + 1);
        }
    }
}

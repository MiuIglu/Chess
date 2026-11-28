using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Chess
{
    // "Welcome to Chess Offline": shown once at the first start, then a short tour of every button
    static class Welcome
    {
        // Link to the project on GitHub – fill in once it is uploaded (empty = the line is hidden)
        public const string GitHubUrl = "https://github.com/MiuIglu/Chess";

        static string FlagPath
        {
            get
            {
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Chess");
                Directory.CreateDirectory(d);
                return Path.Combine(d, "welcome-shown.txt");
            }
        }

        public static bool AlreadyShown { get { try { return File.Exists(FlagPath); } catch { return true; } } }

        public static void Show(IWin32Window owner)
        {
            using (WelcomeForm f = new WelcomeForm()) f.ShowDialog(owner);
            try { File.WriteAllText(FlagPath, DateTime.Now.ToString("yyyy-MM-dd"), Encoding.UTF8); } catch { }
        }
    }

    // Small colored square with a symbol – stands for one of the big menu buttons
    class TourIcon : Control
    {
        readonly Color color;
        readonly string symbol;

        public TourIcon(Color color, string symbol)
        {
            this.color = color; this.symbol = symbol;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(46, 46);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (GraphicsPath gp = LearnTile.Rounded(new RectangleF(2, 2, Width - 5, Height - 5), 10))
            using (Brush b = new SolidBrush(color))
                g.FillPath(b, gp);
            using (Font f = new Font("Segoe UI Symbol", symbol.Length > 2 ? 11f : 17f, FontStyle.Bold))
            using (Brush t = new SolidBrush(Pal.TextOn(color)))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(symbol, f, t, new RectangleF(0, 0, Width, Height), sf);
        }
    }

    class WelcomeForm : Form
    {
        readonly List<Panel> pages = new List<Panel>();
        int page;
        Button btnBack, btnNext;
        Control dots;
        const int W = 880, H = 680;

        public WelcomeForm()
        {
            Text = "Welcome to Chess Offline";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false; MinimizeBox = false;
            ShowInTaskbar = true;
            ClientSize = new Size(W, H);
            BackColor = Gfx.Background;
            ForeColor = Pal.Text;
            Font = new Font("Segoe UI", 11f);
            using (Bitmap bmp = Gfx.IconBitmap(32)) Icon = Icon.FromHandle(bmp.GetHicon());
            L.Track(this);

            pages.Add(WelcomePage());
            pages.Add(ListPage("Ways to play", new[]
            {
                Row(new TourIcon(Pal.Green, "1v1"), "Play a Friend  (1 vs 1)", "Two players on one computer – you take turns making your moves."),
                Row(new TourIcon(Pal.MenuBlue, "♚"), "Play the Computer", "Choose how strong the computer is: from beginner up to Stockfish at full strength."),
                Row(new TourIcon(Pal.MenuTeal, "♜"), "Openings", "Practise famous openings: the computer plays the real lines, so you learn them by playing."),
                Row(new TourIcon(Pal.MenuPurple, "Elo"), "Personal Trainer", "An opponent that adapts to you. Good moves make it stronger – its Elo is your rating."),
                Row(new TourIcon(Pal.MenuPurpleDim, "♛"), "Middlegame & Endgame Training", "Start right in the middle or at the end of a game. Unlocked after your first full game against the trainer."),
                Row(new TourIcon(Pal.MenuBrown, "▤"), "Saved Games", "Save any game with the Save button and watch it again later, move by move."),
            }, null));
            pages.Add(ListPage("The round buttons at the top", new[]
            {
                Row(new LearnBadge(), "Learn Chess", "How every piece moves, special rules like en passant and castling – with exercises."),
                Row(new LanguageBadge(), "Language", "Change the language of the game at any time."),
                Row(new BrilliantBadge(), "Brilliant moves", "Find out what a brilliant move (!!) is and when you get one."),
                Row(new DesignBadge(), "Design", "Change the board and the pieces – or upload your own pictures."),
                Row(new SettingsBadge(), "Settings", "Sounds, dark or light mode and the colors of the buttons."),
                Row(new StatsBadge(), "Stats", "Your rating, your wins and losses and your brilliant moves."),
                Row(new FullscreenBadge(), "Fullscreen", "Play in fullscreen – also with the F11 key. Esc leaves fullscreen."),
            }, "During a game you can also save it, take back moves and look at earlier moves."));
            pages.Add(ReadyPage());
            foreach (Panel p in pages) Controls.Add(p);

            btnBack = Dialogs.FlatButton("◀  Back", Pal.Btn);
            btnBack.Bounds = new Rectangle(36, H - 70, 150, 46);
            btnBack.Click += delegate { Go(page - 1); };
            btnNext = Dialogs.FlatButton("Continue  ▶", Pal.Green);
            btnNext.Bounds = new Rectangle(W - 36 - 190, H - 70, 190, 46);
            btnNext.Click += delegate { if (page == pages.Count - 1) Close(); else Go(page + 1); };
            dots = new Panel();
            dots.Bounds = new Rectangle(W / 2 - 60, H - 56, 120, 20);
            dots.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                for (int i = 0; i < pages.Count; i++)
                    using (Brush b = new SolidBrush(i == page ? Pal.Text : Pal.TextFaint))
                        e.Graphics.FillEllipse(b, 60 - pages.Count * 12 + i * 24 + 6, 5, 11, 11);
            };
            Controls.Add(btnBack); Controls.Add(btnNext); Controls.Add(dots);
            AcceptButton = btnNext;
            Go(0);
        }

        void Go(int p)
        {
            page = Math.Max(0, Math.Min(pages.Count - 1, p));
            for (int i = 0; i < pages.Count; i++) pages[i].Visible = i == page;
            btnBack.Visible = page > 0;
            btnNext.Text = page == pages.Count - 1 ? "Let's play!" : "Continue  ▶";
            dots.Invalidate();
        }

        static Label MakeLabel(string text, Rectangle r, float size, FontStyle style, Color color, ContentAlignment align)
        {
            Label l = new Label();
            l.Text = text;
            l.Bounds = r;
            l.Font = new Font("Segoe UI", size, style);
            l.ForeColor = color;
            l.BackColor = Color.Transparent;
            l.TextAlign = align;
            return l;
        }

        static Panel NewPage()
        {
            Panel p = new Panel();
            p.Bounds = new Rectangle(0, 0, W, H - 86);
            p.BackColor = Gfx.Background;
            return p;
        }

        Panel WelcomePage()
        {
            Panel p = NewPage();
            PictureBox icon = new PictureBox();
            icon.Image = Gfx.IconBitmap(150);
            icon.SizeMode = PictureBoxSizeMode.Zoom;
            icon.Bounds = new Rectangle((W - 150) / 2, 70, 150, 150);
            p.Controls.Add(icon);
            p.Controls.Add(MakeLabel("Welcome to Chess Offline", new Rectangle(0, 250, W, 70), 30f, FontStyle.Bold, Pal.Text, ContentAlignment.MiddleCenter));
            p.Controls.Add(MakeLabel("Play chess on your computer – no internet, no account, no ads.",
                new Rectangle(40, 330, W - 80, 34), 14f, FontStyle.Regular, Pal.TextSoft, ContentAlignment.MiddleCenter));
            p.Controls.Add(MakeLabel("Click Continue for a short tour: it shows you everything the game can do.",
                new Rectangle(40, 380, W - 80, 60), 12f, FontStyle.Regular, Pal.TextDim, ContentAlignment.TopCenter));
            p.Controls.Add(MakeLabel("Free and open source – the whole code is on GitHub.",
                new Rectangle(40, 440, W - 80, 28), 11.5f, FontStyle.Bold, Pal.AccentGreen, ContentAlignment.MiddleCenter));
            AddCredits(p, 476);
            return p;
        }

        // "Created by @MiuIglu", made with Claude, and the GitHub link
        void AddCredits(Panel p, int y)
        {
            p.Controls.Add(MakeLabel("Created by @MiuIglu", new Rectangle(40, y, W - 80, 30), 13f, FontStyle.Bold, Pal.Text, ContentAlignment.MiddleCenter));
            p.Controls.Add(MakeLabel("Made with the help of Claude (AI by Anthropic)", new Rectangle(40, y + 30, W - 80, 26), 10.5f, FontStyle.Regular, Pal.TextDim, ContentAlignment.MiddleCenter));
            LinkLabel link = new LinkLabel();
            link.Text = Welcome.GitHubUrl;
            link.Font = new Font("Segoe UI", 11.5f, FontStyle.Bold);
            link.LinkColor = Pal.AccentBlue;
            link.ActiveLinkColor = Pal.AccentBlue;
            link.BackColor = Color.Transparent;
            link.TextAlign = ContentAlignment.MiddleCenter;
            link.Bounds = new Rectangle(40, y + 60, W - 80, 28);
            link.LinkClicked += delegate { try { System.Diagnostics.Process.Start(Welcome.GitHubUrl); } catch { } };
            p.Controls.Add(link);
        }

        static KeyValuePair<Control, string[]> Row(Control icon, string title, string text)
        {
            return new KeyValuePair<Control, string[]>(icon, new[] { title, text });
        }

        Panel ListPage(string title, KeyValuePair<Control, string[]>[] rows, string footer)
        {
            Panel p = NewPage();
            p.Controls.Add(MakeLabel(title, new Rectangle(36, 22, W - 72, 50), 22f, FontStyle.Bold, Pal.Text, ContentAlignment.MiddleLeft));
            int y = 88, step = Math.Min(76, (H - 86 - y - (footer != null ? 40 : 0)) / rows.Length);
            foreach (KeyValuePair<Control, string[]> r in rows)
            {
                Control icon = r.Key;
                icon.Location = new Point(40, y + 4);
                icon.Cursor = Cursors.Default;
                icon.Enabled = false; // only a picture here, not a button
                p.Controls.Add(icon);
                p.Controls.Add(MakeLabel(r.Value[0], new Rectangle(104, y, W - 150, 26), 13f, FontStyle.Bold, Pal.Text, ContentAlignment.TopLeft));
                p.Controls.Add(MakeLabel(r.Value[1], new Rectangle(104, y + 27, W - 150, 44), 10.5f, FontStyle.Regular, Pal.TextSoft, ContentAlignment.TopLeft));
                y += step;
            }
            if (footer != null)
                p.Controls.Add(MakeLabel(footer, new Rectangle(40, y + 4, W - 80, 30), 11f, FontStyle.Italic, Pal.TextDim, ContentAlignment.TopLeft));
            return p;
        }

        Panel ReadyPage()
        {
            Panel p = NewPage();
            p.Controls.Add(MakeLabel("Ready to play?", new Rectangle(0, 60, W, 60), 28f, FontStyle.Bold, Pal.Text, ContentAlignment.MiddleCenter));
            p.Controls.Add(MakeLabel("New to chess? No problem: learn how every piece moves and try it out with exercises.",
                new Rectangle(80, 140, W - 160, 60), 13f, FontStyle.Regular, Pal.TextSoft, ContentAlignment.TopCenter));
            Button learn = Dialogs.FlatButton("♞  I don't know how to play chess", Color.FromArgb(214, 128, 30));
            learn.ForeColor = Color.White;
            learn.Font = new Font("Segoe UI", 14f, FontStyle.Bold);
            learn.Bounds = new Rectangle((W - 460) / 2, 220, 460, 64);
            learn.Click += delegate { using (LearnForm f = new LearnForm()) f.ShowDialog(this); };
            p.Controls.Add(learn);
            p.Controls.Add(MakeLabel("You can open this any time with the round knight button at the top right.",
                new Rectangle(80, 300, W - 160, 50), 11f, FontStyle.Regular, Pal.TextDim, ContentAlignment.TopCenter));
            if (Welcome.GitHubUrl.Length > 0)
            {
                p.Controls.Add(MakeLabel("Source code, updates and help on GitHub:",
                    new Rectangle(80, 390, W - 160, 28), 11f, FontStyle.Regular, Pal.TextDim, ContentAlignment.TopCenter));
                LinkLabel link = new LinkLabel();
                link.Text = Welcome.GitHubUrl;
                link.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
                link.LinkColor = Pal.AccentBlue;
                link.ActiveLinkColor = Pal.AccentBlue;
                link.TextAlign = ContentAlignment.TopCenter;
                link.Bounds = new Rectangle(80, 420, W - 160, 30);
                link.LinkClicked += delegate { try { System.Diagnostics.Process.Start(Welcome.GitHubUrl); } catch { } };
                p.Controls.Add(link);
            }
            return p;
        }
    }
}

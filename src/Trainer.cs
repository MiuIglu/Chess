using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Chess
{
    // The Personal Trainer: an opponent whose Elo adapts to how well you play.
    // Every one of your moves is judged by how much worse it is than the best move
    // (centipawn loss). Good moves make the trainer stronger, mistakes make it weaker.
    // Winning or losing a game moves the rating further. The rating is saved between games.
    public class TrainerProfile
    {
        public const int StartElo = 800, MinElo = 400, MaxElo = 3200;

        public int Elo = StartElo;
        public int Games;
        public int Wins, Draws, Losses;
        public bool NextGameWhite = true;
        // Your color against the trainer: 0 = White, 1 = Black, 2 = random, 3 = alternate
        public int ColorChoice = 3;
        static readonly string[] ColorKeys = { "white", "black", "random", "alternate" };

        // Picks your color for the next game (and remembers whose turn it is when alternating)
        public bool TakeNextColor(Random rnd)
        {
            if (ColorChoice == 0) return true;
            if (ColorChoice == 1) return false;
            if (ColorChoice == 2) return rnd.Next(2) == 0;
            bool white = NextGameWhite;
            NextGameWhite = !white;
            return white;
        }
        public bool ShowIntro = true;
        public bool ShowMiddleIntro = true, ShowEndIntro = true;

        static string FilePath
        {
            get
            {
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Chess");
                Directory.CreateDirectory(d);
                return Path.Combine(d, "trainer.txt");
            }
        }

        public static TrainerProfile Load()
        {
            TrainerProfile t = new TrainerProfile();
            try
            {
                if (!File.Exists(FilePath)) return t;
                foreach (string raw in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    string[] kv = raw.Split(new[] { ':' }, 2);
                    if (kv.Length != 2) continue;
                    string k = kv[0].Trim(), v = kv[1].Trim();
                    int n;
                    if (k == "NextColor") t.NextGameWhite = v != "black";
                    else if (k == "Color") { int c = Array.IndexOf(ColorKeys, v); if (c >= 0) t.ColorChoice = c; }
                    else if (k == "ShowIntro") t.ShowIntro = v != "no";
                    else if (k == "ShowMiddlegameIntro") t.ShowMiddleIntro = v != "no";
                    else if (k == "ShowEndgameIntro") t.ShowEndIntro = v != "no";
                    else if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n))
                    {
                        if (k == "Elo") t.Elo = Clamp(n);
                        else if (k == "Games") t.Games = n;
                        else if (k == "Wins") t.Wins = n;
                        else if (k == "Draws") t.Draws = n;
                        else if (k == "Losses") t.Losses = n;
                    }
                }
            }
            catch { }
            return t;
        }

        public void Save()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Elo: " + Elo);
                sb.AppendLine("Games: " + Games);
                sb.AppendLine("Wins: " + Wins);
                sb.AppendLine("Draws: " + Draws);
                sb.AppendLine("Losses: " + Losses);
                sb.AppendLine("NextColor: " + (NextGameWhite ? "white" : "black"));
                sb.AppendLine("Color: " + ColorKeys[ColorChoice]);
                sb.AppendLine("ShowIntro: " + (ShowIntro ? "yes" : "no"));
                sb.AppendLine("ShowMiddlegameIntro: " + (ShowMiddleIntro ? "yes" : "no"));
                sb.AppendLine("ShowEndgameIntro: " + (ShowEndIntro ? "yes" : "no"));
                File.WriteAllText(FilePath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        public static int Clamp(int elo) { return Math.Max(MinElo, Math.Min(MaxElo, elo)); }

        // ----- Rating rules -----

        // How the trainer's Elo changes after one of your moves, given its centipawn loss
        public static int DeltaForMove(int loss)
        {
            if (loss <= 20) return 12;    // excellent / best move
            if (loss <= 50) return 6;     // good
            if (loss <= 100) return -3;   // inaccuracy
            if (loss <= 250) return -10;  // mistake
            return -20;                   // blunder
        }

        public static string QualityName(int loss)
        {
            if (loss <= 20) return "Excellent move!";
            if (loss <= 50) return "Good move";
            if (loss <= 100) return "Inaccuracy";
            if (loss <= 250) return "Mistake";
            return "Blunder";
        }

        // Change at the end of a game, from your point of view: +1 win, 0 draw, -1 loss
        public static int DeltaForResult(int outcome)
        {
            if (outcome > 0) return 40;
            if (outcome < 0) return -40;
            return 5;
        }

        // Centipawn loss of the move that led from history[idx] to history[idx + 1]
        public static int MoveLoss(List<Position> history, int idx)
        {
            Position next = history[idx + 1];
            Move played = new Move(next.LastFrom, next.LastTo, next.LastPromo);
            int best, mine;
            if (Stockfish.Available)
            {
                try
                {
                    best = Stockfish.Evaluate(history, idx, (List<Move>)null, 10);
                    mine = Stockfish.Evaluate(history, idx, played, 10);
                    return Loss(best, mine);
                }
                catch { }
            }
            best = Engine.Analyze(history[idx], null, 2);
            mine = Engine.Analyze(history[idx], played, 2);
            return Loss(best, mine);
        }

        static int Loss(int best, int mine)
        {
            // Cap scores so that "winning by a lot" vs "winning by even more" doesn't count as a blunder
            best = Math.Max(-1000, Math.Min(1000, best));
            mine = Math.Max(-1000, Math.Min(1000, mine));
            return Math.Max(0, best - mine);
        }
    }
}

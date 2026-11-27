using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Chess
{
    public enum TrainerKind { FullGame, Middlegame, Endgame }

    // Creates random, roughly balanced middlegame and endgame positions for training.
    // Every position that has been handed out is remembered, so none is ever given twice.
    public static class Training
    {
        public static string FileOverride; // tests only

        static string UsedFile
        {
            get
            {
                if (FileOverride != null) return FileOverride;
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Chess");
                Directory.CreateDirectory(d);
                return Path.Combine(d, "training-positions.txt");
            }
        }

        // At most this many positions per type are remembered. When a new one is added beyond that,
        // the oldest one is forgotten (and could, very unlikely, come up again some day).
        public const int RememberPerType = 1000;

        // File format: one line per position, "M|<position>" (middlegame) or "E|<position>" (endgame), oldest first
        static List<string> ReadLines()
        {
            try { if (File.Exists(UsedFile)) return new List<string>(File.ReadAllLines(UsedFile, Encoding.UTF8)); }
            catch { }
            return new List<string>();
        }

        static string KeyOf(string line)
        {
            int bar = line.IndexOf('|');
            return (bar >= 0 ? line.Substring(bar + 1) : line).Trim();
        }

        static HashSet<string> LoadUsed()
        {
            HashSet<string> s = new HashSet<string>();
            foreach (string l in ReadLines()) if (l.Trim().Length > 0) s.Add(KeyOf(l));
            return s;
        }

        public static void MarkUsed(Position p, TrainerKind kind)
        {
            try
            {
                string prefix = kind == TrainerKind.Middlegame ? "M|" : "E|";
                List<string> lines = ReadLines();
                lines.RemoveAll(delegate(string l) { return l.Trim().Length == 0; });
                lines.Add(prefix + Rules.RepetitionKey(p));
                // forget the oldest positions of this type beyond the limit (old lines without a type count too)
                int count = 0;
                foreach (string l in lines) if (l.StartsWith(prefix) || l.IndexOf('|') < 0) count++;
                for (int i = 0; i < lines.Count && count > RememberPerType; )
                {
                    if (lines[i].StartsWith(prefix) || lines[i].IndexOf('|') < 0) { lines.RemoveAt(i); count--; }
                    else i++;
                }
                File.WriteAllLines(UsedFile, lines.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        public static int RememberedCount(TrainerKind kind)
        {
            string prefix = kind == TrainerKind.Middlegame ? "M|" : "E|";
            int n = 0;
            foreach (string l in ReadLines()) if (l.StartsWith(prefix)) n++;
            return n;
        }

        public static bool IsRemembered(Position p) { return LoadUsed().Contains(Rules.RepetitionKey(p)); }

        // Score (centipawns, side to move) of the position
        static int Eval(Position p)
        {
            if (Stockfish.Available)
            {
                try
                {
                    List<Position> h = new List<Position>();
                    h.Add(p);
                    return Stockfish.Evaluate(h, 0, (List<Move>)null, 12);
                }
                catch { }
            }
            return Engine.Analyze(p, null, 2);
        }

        // Candidate moves with scores, best first
        static List<KeyValuePair<Move, int>> Candidates(List<Position> h)
        {
            if (Stockfish.Available)
            {
                try { return Stockfish.TopMoves(h, h.Count - 1, 5, 9); }
                catch { }
            }
            List<KeyValuePair<Move, int>> list = new List<KeyValuePair<Move, int>>();
            Position p = h[h.Count - 1];
            foreach (Move m in Rules.LegalMoves(p))
                list.Add(new KeyValuePair<Move, int>(m, Engine.Analyze(p, m, 2)));
            list.Sort(delegate(KeyValuePair<Move, int> a, KeyValuePair<Move, int> b) { return b.Value.CompareTo(a.Value); });
            if (list.Count > 6) list.RemoveRange(6, list.Count - 6);
            return list;
        }

        static Position Clean(Position p)
        {
            Position c = p.Clone();
            c.LastFrom = -1; c.LastTo = -1; c.LastPromo = 0;
            c.HalfMoves = 0;
            return c;
        }

        // A middlegame: an opening played by strong but randomly varied moves, 16-28 half-moves deep
        public static Position Middlegame(Random rnd)
        {
            HashSet<string> used = LoadUsed();
            Position fallback = null;
            for (int attempt = 0; attempt < 25; attempt++)
            {
                List<Position> h = new List<Position>();
                h.Add(Position.Start());
                int plies = 16 + rnd.Next(13);
                bool ok = true;
                for (int i = 0; i < plies && ok; i++)
                {
                    List<KeyValuePair<Move, int>> c = Candidates(h);
                    if (c.Count == 0) { ok = false; break; }
                    int margin = i < 6 ? 70 : 45; // more variety in the opening
                    List<Move> good = new List<Move>();
                    foreach (KeyValuePair<Move, int> kv in c)
                        if (kv.Value >= c[0].Value - margin) good.Add(kv.Key);
                    h.Add(Rules.Apply(h[h.Count - 1], good[rnd.Next(good.Count)]));
                    if (Rules.Result(h, h.Count - 1) != GameResult.Ongoing) ok = false;
                }
                if (!ok) continue;
                Position p = h[h.Count - 1];
                if (Rules.InCheck(p)) continue;
                // still a middlegame: enough pieces left on both sides
                if (Rules.PieceMaterial(p, true) < 13 || Rules.PieceMaterial(p, false) < 13) continue;
                if (used.Contains(Rules.RepetitionKey(p))) continue;
                if (fallback == null) fallback = p;
                if (Math.Abs(Eval(p)) > 150) continue; // roughly balanced
                MarkUsed(p, TrainerKind.Middlegame);
                return Clean(p);
            }
            if (fallback != null) { MarkUsed(fallback, TrainerKind.Middlegame); return Clean(fallback); }
            return Position.Start();
        }

        // Endgame material sets (white | black), always balanced. Pawns are added separately.
        static readonly string[][] EndgameTypes =
        {
            new[] { "R", "R" }, new[] { "R", "R" }, new[] { "RR", "RR" }, new[] { "N", "N" },
            new[] { "B", "B" }, new[] { "B", "N" }, new[] { "N", "B" }, new[] { "RN", "RB" },
            new[] { "RB", "RN" }, new[] { "RN", "RN" }, new[] { "RB", "RB" }, new[] { "Q", "Q" },
            new[] { "BN", "BN" }, new[] { "BB", "BN" }, new[] { "BN", "BB" }, new[] { "", "" },
            new[] { "NN", "BN" }, new[] { "R", "BN" }
        };

        public static Position Endgame(Random rnd)
        {
            HashSet<string> used = LoadUsed();
            Position fallback = null;
            for (int attempt = 0; attempt < 80; attempt++)
            {
                string[] type = EndgameTypes[rnd.Next(EndgameTypes.Length)];
                int wp = 2 + rnd.Next(4);                                   // 2-5 pawns
                int bp = Math.Max(1, Math.Min(6, wp + rnd.Next(3) - 1));    // about the same for the other side
                if (type[0] == "" && wp != bp) bp = wp; // pure pawn endings: equal pawns
                Position p = Place(rnd, type[0], type[1], wp, bp);
                if (p == null) continue;
                if (Rules.InCheck(p) || Rules.Result(p) != GameResult.Ongoing) continue;
                // the side that is not to move must not be in check either
                Position other = p.Clone();
                other.WhiteToMove = !p.WhiteToMove;
                if (Rules.InCheck(other)) continue;
                if (used.Contains(Rules.RepetitionKey(p))) continue;
                if (fallback == null) fallback = p;
                if (Math.Abs(Eval(p)) > 150) continue; // roughly balanced, not already decided
                MarkUsed(p, TrainerKind.Endgame);
                return Clean(p);
            }
            if (fallback != null) { MarkUsed(fallback, TrainerKind.Endgame); return Clean(fallback); }
            return Position.FromFen("8/5pk1/6p1/8/8/6P1/5PK1/8 w - -");
        }

        static Position Place(Random rnd, string white, string black, int wp, int bp)
        {
            Position p = new Position();
            p.WhiteToMove = rnd.Next(2) == 0;
            p.Ep = -1;
            List<int> free = new List<int>();
            for (int i = 0; i < 64; i++) free.Add(i);

            int wk = Take(rnd, free, 0, 7);
            int bk;
            int guard = 0;
            do { bk = free[rnd.Next(free.Count)]; }
            while ((Math.Abs(bk / 8 - wk / 8) <= 1 && Math.Abs(bk % 8 - wk % 8) <= 1) && ++guard < 100);
            free.Remove(bk);
            p.B[wk] = Rules.K;
            p.B[bk] = -Rules.K;

            // pawns: white on ranks 2-6 (rows 6..2), black on ranks 7-3 (rows 1..5), at most one per file each
            if (!PlacePawns(rnd, p, free, wp, true) || !PlacePawns(rnd, p, free, bp, false)) return null;
            if (!PlacePieces(rnd, p, free, white, true) || !PlacePieces(rnd, p, free, black, false)) return null;
            p.InferCaptured();
            return p;
        }

        static int Take(Random rnd, List<int> free, int minRow, int maxRow)
        {
            List<int> ok = free.FindAll(delegate(int s) { return s / 8 >= minRow && s / 8 <= maxRow; });
            int sq = ok[rnd.Next(ok.Count)];
            free.Remove(sq);
            return sq;
        }

        static bool PlacePawns(Random rnd, Position p, List<int> free, int count, bool white)
        {
            List<int> files = new List<int>();
            for (int f = 0; f < 8; f++) files.Add(f);
            for (int n = 0; n < count; n++)
            {
                if (files.Count == 0) return false;
                int file = files[rnd.Next(files.Count)];
                files.Remove(file);
                List<int> squares = free.FindAll(delegate(int s)
                {
                    int r = s / 8;
                    return s % 8 == file && (white ? r >= 2 && r <= 6 : r >= 1 && r <= 5);
                });
                if (squares.Count == 0) return false;
                // prefer less advanced pawns, so nothing promotes immediately: pick two, keep the less advanced
                int sq = squares[rnd.Next(squares.Count)];
                int sq2 = squares[rnd.Next(squares.Count)];
                if (white ? sq2 / 8 > sq / 8 : sq2 / 8 < sq / 8) sq = sq2;
                free.Remove(sq);
                p.B[sq] = (sbyte)(white ? Rules.P : -Rules.P);
            }
            return true;
        }

        static bool PlacePieces(Random rnd, Position p, List<int> free, string pieces, bool white)
        {
            int lastBishopColor = -1;
            foreach (char ch in pieces)
            {
                sbyte t = ch == 'N' ? Rules.N : ch == 'B' ? Rules.B : ch == 'R' ? Rules.R : Rules.Q;
                int sq = -1;
                for (int tries = 0; tries < 40; tries++)
                {
                    int s = free[rnd.Next(free.Count)];
                    // two bishops of one side stand on different colors
                    if (t == Rules.B && lastBishopColor >= 0 && (s / 8 + s % 8) % 2 == lastBishopColor) continue;
                    sq = s;
                    break;
                }
                if (sq < 0) return false;
                if (t == Rules.B) lastBishopColor = (sq / 8 + sq % 8) % 2;
                free.Remove(sq);
                p.B[sq] = (sbyte)(white ? t : -t);
            }
            return true;
        }

        // Has a middlegame turned into an endgame? (e.g. only rooks, or a knight each, are left)
        public static bool IsEndgame(Position p)
        {
            return Rules.PieceMaterial(p, true) <= 10 && Rules.PieceMaterial(p, false) <= 10;
        }
    }
}

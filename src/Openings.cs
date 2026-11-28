using System;
using System.Collections.Generic;

namespace Chess
{
    // One opening the computer plays from a small book of well-known lines.
    // After the book runs out (or you leave it) the computer plays on by itself.
    public class Opening
    {
        public string Name;
        public bool ComputerWhite;   // true: the computer plays White, you play Black
        public string[] Lines;       // "Variation name: e4 c6 d4 d5 ..."

        Dictionary<string, List<KeyValuePair<Move, string>>> book;

        public string Side { get { return ComputerWhite ? "Computer plays White" : "Computer plays Black"; } }

        public static string VariationName(string line)
        {
            int c = line.IndexOf(':');
            return c < 0 ? "" : line.Substring(0, c).Trim();
        }

        public static string LineMoves(string line)
        {
            int c = line.IndexOf(':');
            return (c < 0 ? line : line.Substring(c + 1)).Trim();
        }

        // Position (FEN key) → book moves for the computer, with the variation's name
        Dictionary<string, List<KeyValuePair<Move, string>>> Book
        {
            get
            {
                if (book != null) return book;
                book = new Dictionary<string, List<KeyValuePair<Move, string>>>();
                foreach (string line in Lines)
                {
                    Position p = Position.Start();
                    string variation = VariationName(line);
                    foreach (string san in LineMoves(line).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        Move m;
                        if (!Openings.TryParseSan(p, san, out m)) break;
                        if (p.WhiteToMove == ComputerWhite)
                        {
                            string key = Rules.RepetitionKey(p);
                            List<KeyValuePair<Move, string>> l;
                            if (!book.TryGetValue(key, out l)) book[key] = l = new List<KeyValuePair<Move, string>>();
                            bool known = false;
                            foreach (KeyValuePair<Move, string> e in l) known |= e.Key.From == m.From && e.Key.To == m.To;
                            if (!known) l.Add(new KeyValuePair<Move, string>(m, variation));
                        }
                        p = Rules.Apply(p, m);
                    }
                }
                return book;
            }
        }

        // A book move for this position, or false if the position is not in the book
        public bool BookMove(Position p, Random rnd, out Move m, out string variation)
        {
            m = new Move(-1, -1, 0);
            variation = null;
            List<KeyValuePair<Move, string>> l;
            if (p.WhiteToMove != ComputerWhite || !Book.TryGetValue(Rules.RepetitionKey(p), out l) || l.Count == 0) return false;
            KeyValuePair<Move, string> pick = l[rnd.Next(l.Count)];
            m = pick.Key;
            variation = pick.Value;
            return true;
        }

        // Typical moves of this opening (e.g. c6, d5, Bf5 in the Caro-Kann) that are legal here,
        // in the order they appear in the lines. Used when you leave the book early, so the
        // computer still plays in the style of the opening.
        public List<Move> PlanMoves(Position p)
        {
            if (plan == null)
            {
                plan = new List<KeyValuePair<Move, sbyte>>();
                foreach (string line in Lines)
                {
                    Position q = Position.Start();
                    foreach (string san in LineMoves(line).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        Move m;
                        if (!Openings.TryParseSan(q, san, out m)) break;
                        if (q.WhiteToMove == ComputerWhite)
                        {
                            bool known = false;
                            foreach (KeyValuePair<Move, sbyte> e in plan) known |= e.Key.From == m.From && e.Key.To == m.To && e.Value == q.B[m.From];
                            if (!known) plan.Add(new KeyValuePair<Move, sbyte>(m, q.B[m.From]));
                        }
                        q = Rules.Apply(q, m);
                    }
                }
            }
            List<Move> legal = Rules.LegalMoves(p), result = new List<Move>();
            foreach (KeyValuePair<Move, sbyte> e in plan)
                foreach (Move m in legal)
                    if (m.From == e.Key.From && m.To == e.Key.To && p.B[m.From] == e.Value) { result.Add(m); break; }
            return result;
        }
        List<KeyValuePair<Move, sbyte>> plan;

        // Your first move(s) to get into the opening, e.g. "e4" when the computer plays Black
        public string YourFirstMove
        {
            get
            {
                if (ComputerWhite) return null;
                HashSet<string> firsts = new HashSet<string>();
                List<string> order = new List<string>();
                foreach (string line in Lines)
                {
                    string[] mv = LineMoves(line).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (mv.Length > 0 && firsts.Add(mv[0])) order.Add(mv[0]);
                }
                return string.Join(" or ", order.ToArray());
            }
        }
    }

    public static class Openings
    {
        static Opening O(string name, bool computerWhite, params string[] lines)
        {
            Opening o = new Opening();
            o.Name = name; o.ComputerWhite = computerWhite; o.Lines = lines;
            return o;
        }

        // ----- Openings where the computer plays Black (you play White) -----
        public static readonly Opening[] Black =
        {
            O("Caro-Kann Defense", false,
              "Advance Variation: e4 c6 d4 d5 e5 Bf5 Nf3 e6 Be2 c5 Be3 Nd7 O-O Ne7",
              "Classical Variation: e4 c6 d4 d5 Nc3 dxe4 Nxe4 Bf5 Ng3 Bg6 h4 h6 Nf3 Nd7 h5 Bh7",
              "Exchange Variation: e4 c6 d4 d5 exd5 cxd5 Bd3 Nc6 c3 Nf6 Bf4 Bg4 Qb3 Qd7",
              "Panov Attack: e4 c6 d4 d5 exd5 cxd5 c4 Nf6 Nc3 e6 Nf3 Be7 cxd5 Nxd5",
              "Two Knights: e4 c6 Nc3 d5 Nf3 Bg4 h3 Bxf3 Qxf3 e6 d4 Nf6 Bd3 dxe4",
              "Fantasy Variation: e4 c6 d4 d5 f3 e6 Nc3 Bb4 Bf4 Nf6 Qd3 c5"),
            O("Sicilian Najdorf", false,
              "English Attack: e4 c5 Nf3 d6 d4 cxd4 Nxd4 Nf6 Nc3 a6 Be3 e5 Nb3 Be6 f3 Be7 Qd2 O-O",
              "Main Line Bg5: e4 c5 Nf3 d6 d4 cxd4 Nxd4 Nf6 Nc3 a6 Bg5 e6 f4 Be7 Qf3 Qc7 O-O-O Nbd7",
              "Opocensky Be2: e4 c5 Nf3 d6 d4 cxd4 Nxd4 Nf6 Nc3 a6 Be2 e5 Nb3 Be7 O-O O-O",
              "Moscow Bb5+: e4 c5 Nf3 d6 Bb5+ Bd7 Bxd7+ Qxd7 O-O Nc6 c3 Nf6",
              "Alapin c3: e4 c5 c3 d5 exd5 Qxd5 d4 Nf6 Nf3 e6 Be2 Nc6",
              "Closed Sicilian: e4 c5 Nc3 Nc6 g3 g6 Bg2 Bg7 d3 d6 f4 e6"),
            O("Sicilian Dragon", false,
              "Yugoslav Attack: e4 c5 Nf3 d6 d4 cxd4 Nxd4 Nf6 Nc3 g6 Be3 Bg7 f3 O-O Qd2 Nc6 Bc4 Bd7 O-O-O Rc8",
              "Classical: e4 c5 Nf3 d6 d4 cxd4 Nxd4 Nf6 Nc3 g6 Be2 Bg7 O-O O-O Be3 Nc6 Nb3 Be6",
              "Levenfish: e4 c5 Nf3 d6 d4 cxd4 Nxd4 Nf6 Nc3 g6 f4 Nbd7 Nf3 Bg7"),
            O("Sicilian Accelerated Dragon", false,
              "Main Line: e4 c5 Nf3 Nc6 d4 cxd4 Nxd4 g6 Nc3 Bg7 Be3 Nf6 Bc4 O-O Bb3 d6 f3 Bd7",
              "Maroczy Bind: e4 c5 Nf3 Nc6 d4 cxd4 Nxd4 g6 c4 Nf6 Nc3 d6 Be2 Nxd4 Qxd4 Bg7",
              "Exchange: e4 c5 Nf3 Nc6 d4 cxd4 Nxd4 g6 Nxc6 bxc6 Qd4 Nf6 e5 Nd5"),
            O("Sicilian Sveshnikov", false,
              "Main Line: e4 c5 Nf3 Nc6 d4 cxd4 Nxd4 Nf6 Nc3 e5 Ndb5 d6 Bg5 a6 Na3 b5 Bxf6 gxf6 Nd5 f5",
              "Nd5 Line: e4 c5 Nf3 Nc6 d4 cxd4 Nxd4 Nf6 Nc3 e5 Ndb5 d6 Nd5 Nxd5 exd5 Nb8",
              "Rossolimo: e4 c5 Nf3 Nc6 Bb5 g6 O-O Bg7 Re1 Nf6 c3 O-O"),
            O("Sicilian Taimanov", false,
              "Main Line: e4 c5 Nf3 e6 d4 cxd4 Nxd4 Nc6 Nc3 Qc7 Be3 a6 Be2 Nf6 O-O Bb4",
              "English Attack: e4 c5 Nf3 e6 d4 cxd4 Nxd4 Nc6 Nc3 Qc7 Be3 a6 Qd2 Nf6 O-O-O Bb4 f3 Ne5",
              "Nb5 Line: e4 c5 Nf3 e6 d4 cxd4 Nxd4 Nc6 Nb5 d6 c4 Nf6 N1c3 a6 Na3 Be7"),
            O("Sicilian Kan", false,
              "Main Line: e4 c5 Nf3 e6 d4 cxd4 Nxd4 a6 Bd3 Bc5 Nb3 Ba7 Qe2 Nc6 Be3 Bxe3 Qxe3 d6",
              "Maroczy Setup: e4 c5 Nf3 e6 d4 cxd4 Nxd4 a6 c4 Nf6 Nc3 Bb4 Bd3 Nc6",
              "Nc3 Line: e4 c5 Nf3 e6 d4 cxd4 Nxd4 a6 Nc3 Qc7 Bd3 Nf6 O-O Bc5"),
            O("French Defense", false,
              "Winawer: e4 e6 d4 d5 Nc3 Bb4 e5 c5 a3 Bxc3+ bxc3 Ne7 Qg4 Qc7 Qxg7 Rg8 Qxh7 cxd4",
              "Classical: e4 e6 d4 d5 Nc3 Nf6 Bg5 Be7 e5 Nfd7 Bxe7 Qxe7 f4 O-O Nf3 c5",
              "Advance: e4 e6 d4 d5 e5 c5 c3 Nc6 Nf3 Qb6 a3 c4 Nbd2 Na5",
              "Tarrasch: e4 e6 d4 d5 Nd2 c5 exd5 exd5 Ngf3 Nc6 Bb5 Bd6 O-O Ne7",
              "Exchange: e4 e6 d4 d5 exd5 exd5 Nf3 Nf6 Bd3 Bd6 O-O O-O Bg5 Bg4"),
            O("Scandinavian Defense", false,
              "Main Line Qa5: e4 d5 exd5 Qxd5 Nc3 Qa5 d4 Nf6 Nf3 c6 Bc4 Bf5 Bd2 e6 Qe2 Bb4",
              "Modern Qd6: e4 d5 exd5 Qxd5 Nc3 Qd6 d4 Nf6 Nf3 a6 Be2 Nc6",
              "Qd8 Retreat: e4 d5 exd5 Qxd5 Nc3 Qd8 d4 Nf6 Nf3 Bg4 h3 Bxf3 Qxf3 c6",
              "Marshall Nf6: e4 d5 exd5 Nf6 d4 Nxd5 Nf3 g6 c4 Nb6 Nc3 Bg7"),
            O("Pirc Defense", false,
              "150 Attack: e4 d6 d4 Nf6 Nc3 g6 Be3 c6 Qd2 b5 f3 Nbd7 Bd3 Bg7",
              "Classical: e4 d6 d4 Nf6 Nc3 g6 Nf3 Bg7 Be2 O-O O-O c6 a4 Nbd7",
              "Austrian Attack: e4 d6 d4 Nf6 Nc3 g6 f4 Bg7 Nf3 O-O Bd3 Na6 O-O c5"),
            O("Modern Defense", false,
              "Main Line: e4 g6 d4 Bg7 Nc3 d6 Be3 a6 Qd2 Nd7 f4 b5 Nf3 Bb7",
              "Classical: e4 g6 d4 Bg7 Nf3 d6 Be2 Nf6 O-O O-O c4 Bg4",
              "c3 Line: e4 g6 d4 Bg7 c3 d6 f4 Nf6 Bd3 O-O Nf3 c5"),
            O("Alekhine's Defense", false,
              "Modern Variation: e4 Nf6 e5 Nd5 d4 d6 Nf3 Bg4 Be2 e6 O-O Be7 c4 Nb6 h3 Bh5",
              "Exchange Variation: e4 Nf6 e5 Nd5 d4 d6 c4 Nb6 exd6 cxd6 Nc3 g6 Be3 Bg7 Rc1 O-O",
              "Four Pawns Attack: e4 Nf6 e5 Nd5 d4 d6 c4 Nb6 f4 dxe5 fxe5 Nc6 Be3 Bf5 Nc3 e6",
              "Two Knights: e4 Nf6 Nc3 d5 e5 Nfd7 d4 e6 Nf3 c5"),
            O("Petrov Defense", false,
              "Classical: e4 e5 Nf3 Nf6 Nxe5 d6 Nf3 Nxe4 d4 d5 Bd3 Nc6 O-O Be7 c4 Nb4",
              "Three Knights: e4 e5 Nf3 Nf6 Nc3 Bb4 Nxe5 O-O Be2 Re8",
              "Steinitz d4: e4 e5 Nf3 Nf6 d4 Nxe4 Bd3 d5 Nxe5 Nd7 Nxd7 Bxd7 O-O Bd6"),
            O("Philidor Defense", false,
              "Hanham: e4 e5 Nf3 d6 d4 Nf6 Nc3 Nbd7 Bc4 Be7 O-O O-O Re1 c6 a4 b6",
              "Exchange: e4 e5 Nf3 d6 d4 exd4 Nxd4 Nf6 Nc3 Be7 Bf4 O-O Qd2 a6",
              "Bc4 Line: e4 e5 Nf3 d6 Bc4 Be7 d4 exd4 Nxd4 Nf6 Nc3 O-O O-O"),
            O("Two Knights Defense", false,
              "Knight Attack Ng5: e4 e5 Nf3 Nc6 Bc4 Nf6 Ng5 d5 exd5 Na5 Bb5+ c6 dxc6 bxc6 Be2 h6 Nf3 e4 Ne5 Bd6",
              "Quiet d3: e4 e5 Nf3 Nc6 Bc4 Nf6 d3 Be7 O-O O-O Re1 d6 c3 Na5 Bb5 a6",
              "Modern Attack d4: e4 e5 Nf3 Nc6 Bc4 Nf6 d4 exd4 O-O Nxe4 Re1 d5 Bxd5 Qxd5 Nc3 Qa5 Nxe4 Be6",
              "Scotch Line: e4 e5 Nf3 Nc6 d4 exd4 Nxd4 Nf6 Nxc6 bxc6 e5 Qe7 Qe2 Nd5"),
            O("Berlin Defense", false,
              "Berlin Endgame: e4 e5 Nf3 Nc6 Bb5 Nf6 O-O Nxe4 d4 Nd6 Bxc6 dxc6 dxe5 Nf5 Qxd8+ Kxd8 Nc3 Ke8",
              "Anti-Berlin d3: e4 e5 Nf3 Nc6 Bb5 Nf6 d3 Bc5 c3 O-O O-O d6 h3 Ne7",
              "Rio Gambit: e4 e5 Nf3 Nc6 Bb5 Nf6 O-O Nxe4 Re1 Nd6 Nxe5 Be7 Bf1 Nxe5 Rxe5 O-O",
              "Italian Line: e4 e5 Nf3 Nc6 Bc4 Nf6 d3 Bc5 c3 d6 O-O O-O"),
            O("King's Indian Defense", false,
              "Classical: d4 Nf6 c4 g6 Nc3 Bg7 e4 d6 Nf3 O-O Be2 e5 O-O Nc6 d5 Ne7 Ne1 Nd7",
              "Saemisch: d4 Nf6 c4 g6 Nc3 Bg7 e4 d6 f3 O-O Be3 e5 d5 Nh5 Qd2 f5",
              "Four Pawns: d4 Nf6 c4 g6 Nc3 Bg7 e4 d6 f4 O-O Nf3 c5 d5 e6 Be2 exd5",
              "Fianchetto: d4 Nf6 c4 g6 Nf3 Bg7 g3 O-O Bg2 d6 O-O Nc6 Nc3 a6",
              "London Setup: d4 Nf6 Bf4 g6 e3 Bg7 Nf3 O-O Be2 d6 h3 c5"),
            O("Grünfeld Defense", false,
              "Exchange: d4 Nf6 c4 g6 Nc3 d5 cxd5 Nxd5 e4 Nxc3 bxc3 Bg7 Nf3 c5 Be3 Qa5 Qd2 O-O",
              "Exchange Bc4: d4 Nf6 c4 g6 Nc3 d5 cxd5 Nxd5 e4 Nxc3 bxc3 Bg7 Bc4 c5 Ne2 Nc6 Be3 O-O",
              "Russian System: d4 Nf6 c4 g6 Nc3 d5 Nf3 Bg7 Qb3 dxc4 Qxc4 O-O e4 a6",
              "Bf4 Line: d4 Nf6 c4 g6 Nc3 d5 Bf4 Bg7 e3 c5 dxc5 Qa5"),
            O("Nimzo-Indian Defense", false,
              "Rubinstein e3: d4 Nf6 c4 e6 Nc3 Bb4 e3 O-O Bd3 d5 Nf3 c5 O-O Nc6 a3 Bxc3 bxc3 dxc4",
              "Classical Qc2: d4 Nf6 c4 e6 Nc3 Bb4 Qc2 O-O a3 Bxc3+ Qxc3 b6 Bg5 Bb7",
              "Saemisch: d4 Nf6 c4 e6 Nc3 Bb4 a3 Bxc3+ bxc3 c5 f3 d5 cxd5 Nxd5",
              "Kasparov Nf3: d4 Nf6 c4 e6 Nc3 Bb4 Nf3 c5 g3 cxd4 Nxd4 O-O Bg2 d5"),
            O("Queen's Indian Defense", false,
              "Main Line: d4 Nf6 c4 e6 Nf3 b6 g3 Ba6 b3 Bb4+ Bd2 Be7 Bg2 c6 Bc3 d5",
              "Petrosian a3: d4 Nf6 c4 e6 Nf3 b6 a3 Bb7 Nc3 d5 cxd5 Nxd5 Qc2 Nxc3",
              "e3 Line: d4 Nf6 c4 e6 Nf3 b6 e3 Bb7 Bd3 Be7 O-O O-O Nc3 d5"),
            O("Bogo-Indian Defense", false,
              "Bd2 Qe7: d4 Nf6 c4 e6 Nf3 Bb4+ Bd2 Qe7 g3 Nc6 Bg2 Bxd2+ Nbxd2 d6 O-O O-O",
              "Nbd2: d4 Nf6 c4 e6 Nf3 Bb4+ Nbd2 b6 a3 Bxd2+ Qxd2 Bb7 e3 O-O",
              "Bd2 a5: d4 Nf6 c4 e6 Nf3 Bb4+ Bd2 a5 g3 d5 Qc2 Nc6"),
            O("Queen's Gambit Declined", false,
              "Orthodox: d4 d5 c4 e6 Nc3 Nf6 Bg5 Be7 e3 O-O Nf3 h6 Bh4 b6 Be2 Bb7",
              "Exchange: d4 d5 c4 e6 Nc3 Nf6 cxd5 exd5 Bg5 c6 e3 Be7 Bd3 Nbd7 Qc2 O-O",
              "Bf4 Line: d4 d5 c4 e6 Nc3 Nf6 Nf3 Be7 Bf4 O-O e3 c5 dxc5 Bxc5",
              "Catalan Setup: d4 d5 c4 e6 Nf3 Nf6 g3 Be7 Bg2 O-O O-O dxc4"),
            O("Queen's Gambit Accepted", false,
              "Classical: d4 d5 c4 dxc4 Nf3 Nf6 e3 e6 Bxc4 c5 O-O a6 dxc5 Qxd1 Rxd1 Bxc5",
              "Central e4: d4 d5 c4 dxc4 e4 e5 Nf3 exd4 Bxc4 Bb4+ Nbd2 Nc6 O-O Nf6",
              "e3 Line: d4 d5 c4 dxc4 e3 e5 Bxc4 exd4 exd4 Nf6 Nf3 Be7"),
            O("Slav Defense", false,
              "Main Line: d4 d5 c4 c6 Nf3 Nf6 Nc3 dxc4 a4 Bf5 e3 e6 Bxc4 Bb4 O-O O-O Qe2 Nbd7",
              "Exchange: d4 d5 c4 c6 cxd5 cxd5 Nc3 Nf6 Bf4 Nc6 e3 Bf5 Nf3 e6",
              "e3 Line: d4 d5 c4 c6 Nf3 Nf6 e3 Bf5 Nc3 e6 Nh4 Bg6 Nxg6 hxg6",
              "Quiet Nc3: d4 d5 c4 c6 Nc3 Nf6 e3 a6 Nf3 b5 b3 Bg4"),
            O("Semi-Slav Defense", false,
              "Meran: d4 d5 c4 c6 Nf3 Nf6 Nc3 e6 e3 Nbd7 Bd3 dxc4 Bxc4 b5 Bd3 Bb7 O-O a6",
              "Moscow: d4 d5 c4 c6 Nf3 Nf6 Nc3 e6 Bg5 h6 Bxf6 Qxf6 e3 Nd7 Bd3 dxc4 Bxc4 g6",
              "Anti-Meran Qc2: d4 d5 c4 c6 Nf3 Nf6 Nc3 e6 Qc2 Bd6 Bg5 h6 Bh4 dxc4"),
            O("Tarrasch Defense", false,
              "Main Line: d4 d5 c4 e6 Nc3 c5 cxd5 exd5 Nf3 Nc6 g3 Nf6 Bg2 Be7 O-O O-O Bg5 cxd4",
              "e3 Line: d4 d5 c4 e6 Nc3 c5 e3 Nf6 Nf3 Nc6 a3 cxd4 exd4 Be7",
              "dxc5 Line: d4 d5 c4 e6 Nc3 c5 cxd5 exd5 dxc5 d4 Na4 b5"),
            O("Dutch Defense", false,
              "Classical: d4 f5 g3 Nf6 Bg2 e6 Nf3 Be7 O-O O-O c4 d6 Nc3 Qe8 b3 a5",
              "Leningrad: d4 f5 g3 Nf6 Bg2 g6 Nf3 Bg7 O-O O-O c4 d6 Nc3 Qe8 d5 a5",
              "Stonewall: d4 f5 c4 Nf6 Nc3 e6 Nf3 d5 e3 c6 Bd3 Bd6 O-O O-O",
              "Anti-Dutch Bg5: d4 f5 Bg5 h6 Bh4 g5 Bg3 Nf6 e3 d6"),
            O("Benoni Defense", false,
              "Modern Main Line: d4 Nf6 c4 c5 d5 e6 Nc3 exd5 cxd5 d6 e4 g6 Nf3 Bg7 Be2 O-O O-O Re8",
              "Taimanov Attack: d4 Nf6 c4 c5 d5 e6 Nc3 exd5 cxd5 d6 e4 g6 f4 Bg7 Bb5+ Nfd7",
              "Fianchetto: d4 Nf6 c4 c5 d5 e6 Nc3 exd5 cxd5 d6 Nf3 g6 g3 Bg7 Bg2 O-O O-O a6"),
            O("Benko Gambit", false,
              "Accepted: d4 Nf6 c4 c5 d5 b5 cxb5 a6 bxa6 Bxa6 Nc3 d6 e4 Bxf1 Kxf1 g6 g3 Bg7 Kg2 O-O",
              "Fianchetto: d4 Nf6 c4 c5 d5 b5 cxb5 a6 bxa6 Bxa6 Nc3 d6 Nf3 g6 g3 Bg7 Bg2 O-O",
              "Declined: d4 Nf6 c4 c5 d5 b5 Nf3 g6 cxb5 a6 b6 d6"),
            O("Budapest Gambit", false,
              "Main Line Bf4: d4 Nf6 c4 e5 dxe5 Ng4 Bf4 Nc6 Nf3 Bb4+ Nbd2 Qe7 e3 Ngxe5 Nxe5 Nxe5",
              "Nf3 Line: d4 Nf6 c4 e5 dxe5 Ng4 Nf3 Bc5 e3 Nc6 Be2 Ngxe5 Nxe5 Nxe5",
              "e4 Line: d4 Nf6 c4 e5 dxe5 Ng4 e4 Nxe5 f4 Ng6 Be3 Bb4+"),
            O("Albin Countergambit", false,
              "Main Line: d4 d5 c4 e5 dxe5 d4 Nf3 Nc6 g3 Be6 Nbd2 Qd7 Bg2 O-O-O O-O Nge7",
              "a3 Line: d4 d5 c4 e5 dxe5 d4 Nf3 Nc6 a3 Be6 Nbd2 Qd7",
              "e3 Trap: d4 d5 c4 e5 dxe5 d4 e3 Bb4+ Bd2 dxe3"),
            O("Chigorin Defense", false,
              "Main Line: d4 d5 c4 Nc6 Nc3 dxc4 Nf3 Nf6 e4 Bg4 Be3 e6 Bxc4 Bb4",
              "Exchange: d4 d5 c4 Nc6 cxd5 Qxd5 e3 e5 Nc3 Bb4 Bd2 Bxc3 bxc3",
              "Nf3 Line: d4 d5 c4 Nc6 Nf3 Bg4 cxd5 Bxf3 gxf3 Qxd5 e3 e5"),
        };

        // ----- Openings where the computer plays White (you play Black) -----
        public static readonly Opening[] White =
        {
            O("Italian Game", true,
              "Giuoco Pianissimo: e4 e5 Nf3 Nc6 Bc4 Bc5 c3 Nf6 d3 d6 O-O O-O Re1 a6 Bb3 Ba7 h3 h6",
              "Two Knights d3: e4 e5 Nf3 Nc6 Bc4 Nf6 d3 Be7 O-O O-O Re1 d6 c3 Na5 Bb5 a6 Ba4 c5",
              "Hungarian: e4 e5 Nf3 Nc6 Bc4 Be7 d4 d6 d5 Nb8",
              "vs Philidor: e4 e5 Nf3 d6 d4 exd4 Nxd4 Nf6 Nc3 Be7 Be2 O-O O-O",
              "vs Petrov: e4 e5 Nf3 Nf6 Nxe5 d6 Nf3 Nxe4 d4 d5 Bd3 Nc6 O-O"),
            O("Ruy Lopez", true,
              "Closed: e4 e5 Nf3 Nc6 Bb5 a6 Ba4 Nf6 O-O Be7 Re1 b5 Bb3 d6 c3 O-O h3 Na5 Bc2 c5",
              "Marshall Attack: e4 e5 Nf3 Nc6 Bb5 a6 Ba4 Nf6 O-O Be7 Re1 b5 Bb3 O-O c3 d5 exd5 Nxd5 Nxe5 Nxe5 Rxe5 c6",
              "Exchange: e4 e5 Nf3 Nc6 Bb5 a6 Bxc6 dxc6 O-O f6 d4 exd4 Nxd4 c5 Nb3 Qxd1 Rxd1",
              "Berlin: e4 e5 Nf3 Nc6 Bb5 Nf6 O-O Nxe4 d4 Nd6 Bxc6 dxc6 dxe5 Nf5 Qxd8+ Kxd8",
              "Open: e4 e5 Nf3 Nc6 Bb5 a6 Ba4 Nf6 O-O Nxe4 d4 b5 Bb3 d5 dxe5 Be6",
              "Classical Bc5: e4 e5 Nf3 Nc6 Bb5 Bc5 c3 Nf6 O-O O-O d4 Bb6",
              "Steinitz d6: e4 e5 Nf3 Nc6 Bb5 d6 d4 Bd7 Nc3 Nf6 O-O Be7"),
            O("Scotch Game", true,
              "Mieses: e4 e5 Nf3 Nc6 d4 exd4 Nxd4 Nf6 Nxc6 bxc6 e5 Qe7 Qe2 Nd5 c4 Ba6 b3 g6",
              "Classical Bc5: e4 e5 Nf3 Nc6 d4 exd4 Nxd4 Bc5 Be3 Qf6 c3 Nge7 Bc4 O-O O-O",
              "Bc5 Nxc6: e4 e5 Nf3 Nc6 d4 exd4 Nxd4 Bc5 Nxc6 Qf6 Qd2 dxc6 Nc3",
              "Steinitz Qh4: e4 e5 Nf3 Nc6 d4 exd4 Nxd4 Qh4 Nc3 Bb4 Be2 Qxe4"),
            O("King's Gambit", true,
              "Kieseritzky: e4 e5 f4 exf4 Nf3 g5 h4 g4 Ne5 Nf6 Bc4 d5 exd5 Bd6 d4 Nh5",
              "Modern Defense: e4 e5 f4 exf4 Nf3 d5 exd5 Nf6 Bb5+ c6 dxc6 Nxc6 d4 Bd6",
              "Fischer Defense: e4 e5 f4 exf4 Nf3 d6 d4 g5 h4 g4 Ng1",
              "Declined Bc5: e4 e5 f4 Bc5 Nf3 d6 c3 Nf6 d4 exd4 cxd4 Bb4+",
              "Falkbeer: e4 e5 f4 d5 exd5 exf4 Nf3 Nf6 c4 c6 d4"),
            O("Vienna Game", true,
              "Vienna Gambit: e4 e5 Nc3 Nf6 f4 d5 fxe5 Nxe4 Nf3 Be7 d4 O-O Bd3 f5",
              "Frankenstein-Dracula: e4 e5 Nc3 Nf6 Bc4 Nxe4 Qh5 Nd6 Bb3 Nc6 Nb5 g6 Qf3 f5 Qd5 Qe7 Nxc7+ Kd8 Nxa8 b6",
              "Vienna Bc4: e4 e5 Nc3 Nc6 Bc4 Bc5 Qg4 Qf6 Nd5 Qxf2+ Kd1",
              "Max Lange: e4 e5 Nc3 Nc6 Bc4 Nf6 d3 Bb4 Bg5 h6 Bxf6 Bxc3+ bxc3 Qxf6"),
            O("Evans Gambit", true,
              "Accepted Ba5: e4 e5 Nf3 Nc6 Bc4 Bc5 b4 Bxb4 c3 Ba5 d4 exd4 O-O Nge7 cxd4 d5",
              "Accepted Be7: e4 e5 Nf3 Nc6 Bc4 Bc5 b4 Bxb4 c3 Be7 d4 Na5 Be2 exd4 Qxd4",
              "Declined: e4 e5 Nf3 Nc6 Bc4 Bc5 b4 Bb6 a4 a6 Nc3 Nf6 Nd5 Nxd5 exd5"),
            O("Fried Liver Attack", true,
              "Fried Liver: e4 e5 Nf3 Nc6 Bc4 Nf6 Ng5 d5 exd5 Nxd5 Nxf7 Kxf7 Qf3+ Ke6 Nc3 Ncb4 a3 Nxc2+ Kd1 Nxa1",
              "Main Line Na5: e4 e5 Nf3 Nc6 Bc4 Nf6 Ng5 d5 exd5 Na5 Bb5+ c6 dxc6 bxc6 Be2 h6 Nf3 e4 Ne5 Bd6",
              "Traxler: e4 e5 Nf3 Nc6 Bc4 Nf6 Ng5 Bc5 Nxf7 Bxf2+ Kxf2 Nxe4+ Kg1"),
            O("London System", true,
              "vs d5: d4 d5 Bf4 Nf6 e3 c5 c3 Nc6 Nd2 e6 Ngf3 Bd6 Bg3 O-O Bd3 b6",
              "vs King's Indian: d4 Nf6 Bf4 g6 e3 Bg7 Nf3 O-O Be2 d6 h3 c5 c3 b6",
              "vs e6: d4 Nf6 Bf4 e6 e3 c5 c3 Nc6 Nd2 d5 Ngf3 Bd6 Bg3 O-O",
              "vs Qb6: d4 d5 Bf4 c5 e3 Nc6 Nf3 Qb6 Nc3 c4 Rb1",
              "vs Modern: d4 g6 Bf4 Bg7 e3 d6 Nf3 Nf6 h3 O-O Be2"),
            O("Colle System", true,
              "Colle-Koltanowski: d4 d5 Nf3 Nf6 e3 e6 Bd3 c5 c3 Nc6 Nbd2 Bd6 O-O O-O dxc5 Bxc5 e4",
              "vs King's Indian: d4 Nf6 Nf3 g6 e3 Bg7 Bd3 O-O O-O d6 c3 Nbd7",
              "Colle-Zukertort: d4 d5 Nf3 Nf6 e3 e6 Bd3 Bd6 b3 O-O Bb2 b6 O-O Bb7"),
            O("Queen's Gambit", true,
              "QGD Orthodox: d4 d5 c4 e6 Nc3 Nf6 Bg5 Be7 e3 O-O Nf3 h6 Bh4 b6 Be2 Bb7",
              "QGA Central: d4 d5 c4 dxc4 e4 e5 Nf3 exd4 Bxc4 Nc6 O-O Be6",
              "Slav: d4 d5 c4 c6 Nf3 Nf6 Nc3 dxc4 a4 Bf5 e3 e6 Bxc4 Bb4",
              "vs Albin: d4 d5 c4 e5 dxe5 d4 Nf3 Nc6 g3 Be6 Nbd2",
              "vs Nimzo: d4 Nf6 c4 e6 Nc3 Bb4 Qc2 O-O a3 Bxc3+ Qxc3 b6",
              "vs King's Indian: d4 Nf6 c4 g6 Nc3 Bg7 e4 d6 Nf3 O-O Be2 e5 O-O"),
            O("Catalan Opening", true,
              "Open Catalan: d4 Nf6 c4 e6 g3 d5 Bg2 Be7 Nf3 O-O O-O dxc4 Qc2 a6 Qxc4 b5 Qc2 Bb7",
              "Qa4 Line: d4 Nf6 c4 e6 g3 d5 Bg2 dxc4 Nf3 Nc6 Qa4 Bb4+ Bd2 Nd5",
              "Bogo Line: d4 Nf6 c4 e6 g3 Bb4+ Bd2 Be7 Bg2 d5 Nf3 O-O O-O c6",
              "Closed: d4 Nf6 c4 e6 g3 d5 Bg2 Be7 Nf3 O-O O-O c6 Qc2 Nbd7 Nbd2 b6"),
            O("English Opening", true,
              "Reversed Sicilian: c4 e5 Nc3 Nf6 Nf3 Nc6 g3 d5 cxd5 Nxd5 Bg2 Nb6 O-O Be7 d3 O-O",
              "Closed: c4 e5 Nc3 Nc6 g3 g6 Bg2 Bg7 d3 d6 e4 Nge7 Nge2 O-O",
              "Symmetrical: c4 c5 Nc3 Nc6 g3 g6 Bg2 Bg7 Nf3 e6 O-O Nge7 d3 O-O",
              "Mikenas: c4 Nf6 Nc3 e6 e4 d5 e5 d4",
              "vs King's Indian: c4 Nf6 Nc3 g6 e4 d6 d4 Bg7 Be2 O-O Nf3 e5 O-O",
              "vs QGD: c4 e6 Nc3 d5 d4 Nf6 cxd5 exd5 Bg5 Be7"),
            O("Réti Opening", true,
              "Advance d4: Nf3 d5 c4 d4 e3 Nc6 exd4 Nxd4 Nxd4 Qxd4 Nc3",
              "Catalan-style: Nf3 d5 c4 e6 g3 Nf6 Bg2 Be7 O-O O-O b3 c5 Bb2 Nc6",
              "vs Slav: Nf3 d5 c4 c6 b3 Nf6 g3 Bf5 Bg2 e6 Bb2 Nbd7 O-O h6",
              "vs King's Indian: Nf3 Nf6 c4 g6 g3 Bg7 Bg2 O-O O-O d6 Nc3 e5 d3"),
            O("King's Indian Attack", true,
              "vs d5: Nf3 d5 g3 Nf6 Bg2 c5 O-O Nc6 d3 e6 Nbd2 Be7 e4 O-O Re1 b5",
              "vs French: e4 e6 d3 d5 Nd2 Nf6 Ngf3 c5 g3 Nc6 Bg2 Be7 O-O O-O Re1 b5",
              "vs Sicilian: e4 c5 Nf3 e6 d3 Nc6 g3 d5 Nbd2 Nf6 Bg2 Be7 O-O O-O",
              "vs Caro-Kann: e4 c6 d3 d5 Nd2 e5 Ngf3 Bd6 g3 Nf6 Bg2 O-O O-O"),
            O("Bird Opening", true,
              "Main Line: f4 d5 Nf3 Nf6 e3 g6 b3 Bg7 Bb2 O-O Be2 c5 O-O Nc6",
              "From's Gambit: f4 e5 fxe5 d6 exd6 Bxd6 Nf3 g5 d4 g4 Ne5 Bxe5 dxe5 Qxd1+ Kxd1",
              "vs King's Indian: f4 Nf6 Nf3 g6 e3 Bg7 Be2 O-O O-O d6 d3 c5",
              "Dutch Reversed: f4 d5 Nf3 g6 g3 Bg7 Bg2 Nf6 O-O O-O d3 c5"),
            O("Larsen's Opening", true,
              "vs e5: b3 e5 Bb2 Nc6 e3 d5 Bb5 Bd6 Nf3 Qe7 c4 Nf6",
              "vs d5: b3 d5 Bb2 Nf6 e3 e6 Nf3 c5 Be2 Nc6 O-O Be7",
              "vs King's Indian: b3 Nf6 Bb2 g6 e4 d6 d4 Bg7 Nc3 O-O"),
            O("Danish Gambit", true,
              "Accepted: e4 e5 d4 exd4 c3 dxc3 Bc4 cxb2 Bxb2 d5 Bxd5 Nf6 Bxf7+ Kxf7 Qxd8 Bb4+ Qd2 Bxd2+ Nxd2",
              "Declined d5: e4 e5 d4 exd4 c3 d5 exd5 Qxd5 cxd4 Nc6 Nf3 Bg4 Be2 Bb4+",
              "Declined Nf6: e4 e5 d4 exd4 c3 Nf6 e5 Ne4 Qe2 Ng5",
              "Center Game: e4 e5 d4 exd4 Qxd4 Nc6 Qe3 Nf6 Nc3 Bb4 Bd2 O-O O-O-O Re8"),
            O("Smith-Morra Gambit", true,
              "Main Line: e4 c5 d4 cxd4 c3 dxc3 Nxc3 Nc6 Nf3 d6 Bc4 e6 O-O Nf6 Qe2 Be7 Rd1 e5",
              "Siberian Trap Line: e4 c5 d4 cxd4 c3 dxc3 Nxc3 Nc6 Nf3 e6 Bc4 Qc7 O-O Nf6 Qe2 Ng4",
              "Declined Nf6: e4 c5 d4 cxd4 c3 Nf6 e5 Nd5 cxd4 d6 Nf3 Nc6",
              "Declined d5: e4 c5 d4 cxd4 c3 d5 exd5 Qxd5 cxd4 Nc6 Nf3 Bg4 Nc3"),
            O("Alapin Sicilian", true,
              "Qxd5 Line: e4 c5 c3 d5 exd5 Qxd5 d4 Nf6 Nf3 Bg4 Be2 e6 O-O Nc6 Be3 cxd4",
              "Nf6 Line: e4 c5 c3 Nf6 e5 Nd5 d4 cxd4 Nf3 Nc6 cxd4 d6 Bc4 Nb6 Bb5",
              "e6 Line: e4 c5 c3 e6 d4 d5 e5 Nc6 Nf3 Qb6 a3 c4",
              "d6 Line: e4 c5 c3 d6 d4 Nf6 Bd3 cxd4 cxd4 g6 Nc3 Bg7"),
            O("Open Sicilian", true,
              "vs Najdorf: e4 c5 Nf3 d6 d4 cxd4 Nxd4 Nf6 Nc3 a6 Be3 e5 Nb3 Be6 f3 Be7 Qd2",
              "vs Dragon: e4 c5 Nf3 d6 d4 cxd4 Nxd4 Nf6 Nc3 g6 Be3 Bg7 f3 O-O Qd2 Nc6 Bc4",
              "vs Sveshnikov: e4 c5 Nf3 Nc6 d4 cxd4 Nxd4 Nf6 Nc3 e5 Ndb5 d6 Bg5 a6 Na3 b5 Bxf6",
              "vs Taimanov: e4 c5 Nf3 e6 d4 cxd4 Nxd4 Nc6 Nc3 Qc7 Be3 a6 Qd2 Nf6 O-O-O",
              "vs Accelerated Dragon: e4 c5 Nf3 g6 d4 cxd4 Nxd4 Nc6 c4 Bg7 Be3 Nf6 Nc3"),
            O("Four Knights Game", true,
              "Spanish: e4 e5 Nf3 Nc6 Nc3 Nf6 Bb5 Bb4 O-O O-O d3 d6 Bg5 Bxc3 bxc3 Qe7",
              "Scotch Four Knights: e4 e5 Nf3 Nc6 Nc3 Nf6 d4 exd4 Nxd4 Bb4 Nxc6 bxc6 Bd3 d5 exd5 cxd5 O-O O-O Bg5 c6",
              "Rubinstein: e4 e5 Nf3 Nc6 Nc3 Nf6 Bb5 Nd4 Ba4 Bc5 Nxe5 O-O Nd3 Bb6",
              "Halloween Gambit: e4 e5 Nf3 Nc6 Nc3 Nf6 Nxe5 Nxe5 d4 Ng6 e5 Ng8"),
            O("Stonewall Attack", true,
              "Main Line: d4 d5 e3 Nf6 Bd3 c5 c3 Nc6 f4 Bg4 Nf3 e6 Nbd2 Bd6 O-O O-O",
              "Ne5 Line: d4 d5 e3 Nf6 Bd3 e6 f4 c5 c3 Nc6 Nf3 Bd6 O-O O-O Ne5 Qc7",
              "vs King's Indian: d4 Nf6 e3 g6 f4 Bg7 Nf3 O-O Bd3 d6 O-O c5"),
            O("Trompowsky Attack", true,
              "Ne4 Line: d4 Nf6 Bg5 Ne4 Bf4 c5 f3 Qa5+ c3 Nf6 d5 Qb6 b3",
              "e6 Line: d4 Nf6 Bg5 e6 e4 h6 Bxf6 Qxf6 Nc3 d6 Qd2 g5",
              "d5 Line: d4 Nf6 Bg5 d5 Bxf6 exf6 e3 c6 c4 dxc4 Bxc4 Bd6 Nc3",
              "c5 Line: d4 Nf6 Bg5 c5 d5 Qb6 Nc3 Qxb2 Bd2 Qb6 e4 d6"),
            O("Blackmar-Diemer Gambit", true,
              "Teichmann: d4 d5 e4 dxe4 Nc3 Nf6 f3 exf3 Nxf3 Bg4 h3 Bxf3 Qxf3 c6 Be3 e6 Bd3 Nbd7 O-O",
              "Euwe: d4 d5 e4 dxe4 Nc3 Nf6 f3 exf3 Nxf3 e6 Bg5 Be7 Bd3 c5 O-O",
              "Bogoljubov: d4 d5 e4 dxe4 Nc3 Nf6 f3 exf3 Nxf3 g6 Bc4 Bg7 O-O O-O",
              "vs Caro-Kann: e4 c6 d4 d5 Nc3 dxe4 f3 exf3 Nxf3 Nf6 Bd3"),
            O("Bishop's Opening", true,
              "vs Nf6: e4 e5 Bc4 Nf6 d3 c6 Nf3 d5 Bb3 Bd6 Nc3 dxe4 Ng5 O-O Ngxe4",
              "vs Bc5: e4 e5 Bc4 Bc5 Nf3 d6 c3 Nf6 d4 exd4 cxd4 Bb4+ Bd2 Bxd2+ Nbxd2",
              "Urusov Gambit: e4 e5 Bc4 Nf6 d4 exd4 Nf3 Nxe4 Qxd4 Nf6 Nc3 Nc6 Qh4 Be7"),
        };

        public static IEnumerable<Opening> All
        {
            get { foreach (Opening o in Black) yield return o; foreach (Opening o in White) yield return o; }
        }

        static int Sq(char file, char rank) { return (8 - (rank - '0')) * 8 + (file - 'a'); }

        // Reads a move in standard notation ("Nf3", "exd5", "O-O", "e8=Q+") for the given position
        public static bool TryParseSan(Position p, string san, out Move result)
        {
            result = new Move(-1, -1, 0);
            string s = san.TrimEnd('+', '#', '!', '?');
            List<Move> legal = Rules.LegalMoves(p);
            if (s == "O-O" || s == "O-O-O")
            {
                foreach (Move m in legal)
                    if (Math.Abs((int)p.B[m.From]) == Rules.K && m.To - m.From == (s == "O-O" ? 2 : -2))
                    { result = m; return true; }
                return false;
            }
            sbyte promo = 0;
            int eq = s.IndexOf('=');
            if (eq >= 0)
            {
                promo = (sbyte)("  NBRQ".IndexOf(s[eq + 1]));
                s = s.Substring(0, eq);
            }
            int piece = Rules.P;
            if (s.Length > 0 && "NBRQK".IndexOf(s[0]) >= 0) { piece = "  NBRQK".IndexOf(s[0]); s = s.Substring(1); }
            s = s.Replace("x", "");
            if (s.Length < 2) return false;
            int to = Sq(s[s.Length - 2], s[s.Length - 1]);
            string dis = s.Substring(0, s.Length - 2);
            int found = 0;
            foreach (Move m in legal)
            {
                if (m.To != to || Math.Abs((int)p.B[m.From]) != piece) continue;
                if (promo != 0 && m.Promo != promo) continue;
                bool ok = true;
                foreach (char c in dis)
                {
                    if (c >= 'a' && c <= 'h' && m.From % 8 != c - 'a') ok = false;
                    if (c >= '1' && c <= '8' && m.From / 8 != 8 - (c - '0')) ok = false;
                }
                if (!ok) continue;
                result = m;
                found++;
            }
            return found == 1;
        }
    }
}

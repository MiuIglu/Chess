using System;
using System.Collections.Generic;

namespace Chess
{
    // Detects "brilliant" moves (!!): a real sacrifice that Stockfish confirms is (one of) the best moves,
    // played in a position that was not already won anyway.
    public static class Brilliance
    {
        static readonly int[] Val = { 0, 100, 300, 300, 500, 900, 0 };

        const int MinSacrifice = 200;   // at least about a minor piece for a pawn
        const int MaxLoss = 15;         // centipawns worse than the best alternative
        const int MinScoreAfter = 30;   // you must stand better after the sacrifice (not just equal)
        const int MaxAlternative = 500; // if another move already wins easily, it's not brilliant
        const int Depth = 14;

        // Static exchange evaluation: material the side to move wins by capturing on sq (>= 0)
        public static int See(Position p, int sq)
        {
            int target = Val[Math.Abs((int)p.B[sq])];
            if (target == 0) return 0;
            Move best = new Move(-1, -1, 0);
            int lowest = int.MaxValue;
            foreach (Move m in Rules.LegalMoves(p))
            {
                if (m.To != sq || (m.Promo != 0 && m.Promo != Rules.Q)) continue;
                int t = Math.Abs((int)p.B[m.From]);
                int v = t == Rules.K ? 10000 : Val[t];
                if (v < lowest) { lowest = v; best = m; }
            }
            if (best.From < 0) return 0;
            return Math.Max(0, target - See(Rules.Apply(p, best), sq));
        }

        // Material the mover gives away with the move before -> after (positive = sacrifice)
        public static int SacrificeSize(Position before, Position after)
        {
            int to = after.LastTo;
            int captured = Val[Math.Abs((int)before.B[to])];
            if (captured == 0 && Math.Abs((int)before.B[after.LastFrom]) == Rules.P && to == before.Ep) captured = 100;
            return See(after, to) - captured;
        }

        // Is the move that led from history[i - 1] to history[i] brilliant? Needs Stockfish.
        public static bool IsBrilliant(List<Position> history, int i)
        {
            if (i < 1 || !Stockfish.Available) return false;
            Position before = history[i - 1], after = history[i];
            if (Rules.Result(history, i) != GameResult.Ongoing) return false; // a move that ends the game is no sacrifice
            if (SacrificeSize(before, after) < MinSacrifice) return false;

            Move played = new Move(after.LastFrom, after.LastTo, after.LastPromo);
            List<Move> others = new List<Move>();
            foreach (Move m in Rules.LegalMoves(before))
                if (!(m.From == played.From && m.To == played.To && m.Promo == played.Promo)) others.Add(m);
            if (others.Count == 0) return false; // forced move

            int mineRaw = Stockfish.Evaluate(history, i - 1, new List<Move> { played }, Depth);
            int altRaw = Stockfish.Evaluate(history, i - 1, others, Depth);
            // A sacrifice that forces mate faster than any other move is always brilliant
            if (mineRaw > 9000 && mineRaw > altRaw) return true;
            int mine = Cap(mineRaw), alt = Cap(altRaw);
            return mine >= MinScoreAfter && alt - mine <= MaxLoss && alt <= MaxAlternative;
        }

        static int Cap(int s) { return Math.Max(-1000, Math.Min(1000, s)); }
    }
}

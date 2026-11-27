using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Chess
{
    // Simple built-in chess engine: alpha-beta search with quiescence search and piece-square tables
    public static class Engine
    {
        const int Mate = 100000;
        const int Inf = 1000000;

        static readonly int[] Val = { 0, 100, 320, 330, 500, 900, 0 };

        // Tables from White's point of view, first row = 8th rank
        static readonly int[] PawnT = {
              0,  0,  0,  0,  0,  0,  0,  0,
             50, 50, 50, 50, 50, 50, 50, 50,
             10, 10, 20, 30, 30, 20, 10, 10,
              5,  5, 10, 25, 25, 10,  5,  5,
              0,  0,  0, 20, 20,  0,  0,  0,
              5, -5,-10,  0,  0,-10, -5,  5,
              5, 10, 10,-20,-20, 10, 10,  5,
              0,  0,  0,  0,  0,  0,  0,  0 };
        static readonly int[] KnightT = {
            -50,-40,-30,-30,-30,-30,-40,-50,
            -40,-20,  0,  0,  0,  0,-20,-40,
            -30,  0, 10, 15, 15, 10,  0,-30,
            -30,  5, 15, 20, 20, 15,  5,-30,
            -30,  0, 15, 20, 20, 15,  0,-30,
            -30,  5, 10, 15, 15, 10,  5,-30,
            -40,-20,  0,  5,  5,  0,-20,-40,
            -50,-40,-30,-30,-30,-30,-40,-50 };
        static readonly int[] BishopT = {
            -20,-10,-10,-10,-10,-10,-10,-20,
            -10,  0,  0,  0,  0,  0,  0,-10,
            -10,  0,  5, 10, 10,  5,  0,-10,
            -10,  5,  5, 10, 10,  5,  5,-10,
            -10,  0, 10, 10, 10, 10,  0,-10,
            -10, 10, 10, 10, 10, 10, 10,-10,
            -10,  5,  0,  0,  0,  0,  5,-10,
            -20,-10,-10,-10,-10,-10,-10,-20 };
        static readonly int[] RookT = {
              0,  0,  0,  0,  0,  0,  0,  0,
              5, 10, 10, 10, 10, 10, 10,  5,
             -5,  0,  0,  0,  0,  0,  0, -5,
             -5,  0,  0,  0,  0,  0,  0, -5,
             -5,  0,  0,  0,  0,  0,  0, -5,
             -5,  0,  0,  0,  0,  0,  0, -5,
             -5,  0,  0,  0,  0,  0,  0, -5,
              0,  0,  0,  5,  5,  0,  0,  0 };
        static readonly int[] QueenT = {
            -20,-10,-10, -5, -5,-10,-10,-20,
            -10,  0,  0,  0,  0,  0,  0,-10,
            -10,  0,  5,  5,  5,  5,  0,-10,
             -5,  0,  5,  5,  5,  5,  0, -5,
              0,  0,  5,  5,  5,  5,  0, -5,
            -10,  5,  5,  5,  5,  5,  0,-10,
            -10,  0,  5,  0,  0,  0,  0,-10,
            -20,-10,-10, -5, -5,-10,-10,-20 };
        static readonly int[] KingMidT = {
            -30,-40,-40,-50,-50,-40,-40,-30,
            -30,-40,-40,-50,-50,-40,-40,-30,
            -30,-40,-40,-50,-50,-40,-40,-30,
            -30,-40,-40,-50,-50,-40,-40,-30,
            -20,-30,-30,-40,-40,-30,-30,-20,
            -10,-20,-20,-20,-20,-20,-20,-10,
             20, 20,  0,  0,  0,  0, 20, 20,
             20, 30, 10,  0,  0, 10, 30, 20 };
        static readonly int[] KingEndT = {
            -50,-40,-30,-20,-20,-30,-40,-50,
            -30,-20,-10,  0,  0,-10,-20,-30,
            -30,-10, 20, 30, 30, 20,-10,-30,
            -30,-10, 30, 40, 40, 30,-10,-30,
            -30,-10, 30, 40, 40, 30,-10,-30,
            -30,-10, 20, 30, 30, 20,-10,-30,
            -30,-30,  0,  0,  0,  0,-30,-30,
            -50,-30,-30,-30,-30,-30,-30,-50 };

        static readonly int[][] Tables = { null, PawnT, KnightT, BishopT, RookT, QueenT, null };

        // Evaluation from the point of view of the side to move
        public static int Evaluate(Position p)
        {
            int phase = 0;
            for (int i = 0; i < 64; i++)
            {
                int t = Math.Abs((int)p.B[i]);
                if (t >= 2 && t <= 5) phase += Val[t];
            }
            int[] kingT = phase <= 2600 ? KingEndT : KingMidT;

            int score = 0;
            for (int sq = 0; sq < 64; sq++)
            {
                int v = p.B[sq];
                if (v == 0) continue;
                int t = Math.Abs(v);
                int idx = v > 0 ? sq : (7 - sq / 8) * 8 + sq % 8;
                int[] table = t == 6 ? kingT : Tables[t];
                int s = Val[t] + table[idx];
                score += v > 0 ? s : -s;
            }
            return p.WhiteToMove ? score : -score;
        }

        class Ctx
        {
            public Stopwatch Watch;
            public long LimitMs;
            public Func<bool> Stop;
            public bool Aborted;
            public long Nodes;
            public bool Quiescence;
        }

        static bool IsCapture(Position p, Move m)
        {
            return p.B[m.To] != 0 || m.Promo != 0 ||
                   (Math.Abs((int)p.B[m.From]) == Rules.P && m.To == p.Ep);
        }

        static void Order(Position p, List<Move> ms)
        {
            int[] keys = new int[ms.Count];
            for (int i = 0; i < ms.Count; i++)
            {
                Move m = ms[i];
                int k = 0;
                int victim = Math.Abs((int)p.B[m.To]);
                int attacker = Math.Abs((int)p.B[m.From]);
                if (victim != 0) k += 1000 + victim * 10 - attacker;
                if (m.Promo == Rules.Q) k += 900;
                keys[i] = k;
            }
            Move[] arr = ms.ToArray();
            Array.Sort(keys, arr);
            ms.Clear();
            for (int i = arr.Length - 1; i >= 0; i--) ms.Add(arr[i]);
        }

        static bool Check(Ctx c)
        {
            if ((++c.Nodes & 511) == 0 && (c.Watch.ElapsedMilliseconds > c.LimitMs || c.Stop()))
                c.Aborted = true;
            return c.Aborted;
        }

        static int Search(Position p, int depth, int alpha, int beta, int ply, Ctx c)
        {
            if (Check(c)) return 0;
            if (depth <= 0)
                return c.Quiescence ? Quiesce(p, alpha, beta, ply, 0, c) : Evaluate(p);

            List<Move> ms = Rules.LegalMoves(p);
            if (ms.Count == 0) return Rules.InCheck(p) ? -Mate + ply : 0;
            if (Rules.InsufficientMaterial(p)) return 0;
            Order(p, ms);
            foreach (Move m in ms)
            {
                int s = -Search(Rules.Apply(p, m), depth - 1, -beta, -alpha, ply + 1, c);
                if (c.Aborted) return 0;
                if (s >= beta) return s;
                if (s > alpha) alpha = s;
            }
            return alpha;
        }

        static int Quiesce(Position p, int alpha, int beta, int ply, int qd, Ctx c)
        {
            if (Check(c)) return 0;
            List<Move> ms = Rules.LegalMoves(p);
            if (ms.Count == 0) return Rules.InCheck(p) ? -Mate + ply : 0;
            int stand = Evaluate(p);
            if (stand >= beta) return stand;
            if (stand > alpha) alpha = stand;
            if (qd >= 6) return alpha;

            List<Move> caps = new List<Move>();
            foreach (Move m in ms) if (IsCapture(p, m)) caps.Add(m);
            Order(p, caps);
            foreach (Move m in caps)
            {
                int s = -Quiesce(Rules.Apply(p, m), -beta, -alpha, ply + 1, qd + 1, c);
                if (c.Aborted) return 0;
                if (s >= beta) return s;
                if (s > alpha) alpha = s;
            }
            return alpha;
        }

        // Random evaluation noise (in centipawns) by Elo; linear between these points
        static readonly int[] NoiseElo = { 400, 600, 800, 1000, 1200, 1400 };
        static readonly int[] NoiseCp = { 400, 200, 80, 45, 20, 0 };

        public static int NoiseFor(int elo)
        {
            if (elo <= NoiseElo[0]) return NoiseCp[0];
            for (int i = 1; i < NoiseElo.Length; i++)
                if (elo <= NoiseElo[i])
                {
                    double t = (double)(elo - NoiseElo[i - 1]) / (NoiseElo[i] - NoiseElo[i - 1]);
                    return (int)Math.Round(NoiseCp[i - 1] + t * (NoiseCp[i] - NoiseCp[i - 1]));
                }
            return 0;
        }

        // elo: target strength. Below ~1400 the engine is weakened smoothly (any value, e.g. 912);
        // above that it plays at its full (modest) strength.
        public static Move BestMove(Position p, int elo, Func<bool> stop, Random rnd)
        {
            List<Move> ms = Rules.LegalMoves(p);
            if (ms.Count == 0) return new Move(-1, -1, 0);

            long limit = 2500;
            int noise = NoiseFor(elo);
            int maxDepth;
            bool quiescence;
            if (elo < 850) { maxDepth = 1; quiescence = false; }
            else if (elo < 1100) { maxDepth = 2; quiescence = true; }
            else if (elo < 1320) { maxDepth = 3; quiescence = true; }
            else { maxDepth = 6; quiescence = true; }

            Ctx c = new Ctx();
            c.Watch = Stopwatch.StartNew();
            c.LimitMs = limit;
            c.Stop = stop;
            c.Quiescence = quiescence;

            Order(p, ms);
            Move best = ms[0];
            for (int depth = 1; depth <= maxDepth; depth++)
            {
                int alpha = -Inf;
                Move cur = best;
                bool first = true;
                // search the best move of the previous iteration first
                ms.Remove(best);
                ms.Insert(0, best);
                foreach (Move m in ms)
                {
                    int a = noise > 0 ? -Inf : alpha;
                    int s = -Search(Rules.Apply(p, m), depth - 1, -Inf, -a, 1, c);
                    if (c.Aborted) break;
                    if (noise > 0) s += rnd.Next(-noise, noise + 1);
                    if (first || s > alpha) { alpha = s; cur = m; first = false; }
                }
                if (c.Aborted)
                {
                    if (depth == 1 && !first) best = cur;
                    break;
                }
                best = cur;
                if (alpha > Mate - 1000) break; // mate found
            }
            return best;
        }

        // Score (centipawns, side to move) of the best move, or of only the given move.
        // Used to judge move quality when Stockfish is not available.
        public static int Analyze(Position p, Move? only, int depth)
        {
            Ctx c = new Ctx();
            c.Watch = Stopwatch.StartNew();
            c.LimitMs = 3000;
            c.Stop = delegate { return false; };
            c.Quiescence = true;
            List<Move> ms = Rules.LegalMoves(p);
            if (ms.Count == 0) return Rules.InCheck(p) ? -Mate : 0;
            int best = -Inf;
            foreach (Move m in ms)
            {
                if (only.HasValue && !(m.From == only.Value.From && m.To == only.Value.To && m.Promo == only.Value.Promo))
                    continue;
                int s = -Search(Rules.Apply(p, m), depth - 1, -Inf, -best, 1, c);
                if (s > best) best = s;
            }
            return best == -Inf ? 0 : best;
        }
    }
}

using System;
using System.Collections.Generic;

namespace Chess
{
    public struct Move
    {
        public int From, To;
        public sbyte Promo;
        public Move(int from, int to, sbyte promo) { From = from; To = to; Promo = promo; }
    }

    // Board: index = row*8 + column, row 0 = 8th rank (top), column 0 = a-file.
    // Values: positive = White, negative = Black. 1 pawn, 2 knight, 3 bishop, 4 rook, 5 queen, 6 king.
    public class Position
    {
        public sbyte[] B = new sbyte[64];
        public bool WhiteToMove = true;
        public bool WK, WQ, BK, BQ;
        public int Ep = -1;
        public int LastFrom = -1, LastTo = -1;
        public sbyte LastPromo;
        public int HalfMoves; // moves since the last capture or pawn move (50-move rule)
        // Captured pieces, counted by piece type (index 1..5)
        public int[] CapturedByWhite = new int[7];
        public int[] CapturedByBlack = new int[7];
        // Set when the move that led to this position was rated brilliant (!!)
        public bool Brilliant;

        public Position Clone()
        {
            Position p = (Position)MemberwiseClone();
            p.B = (sbyte[])B.Clone();
            p.CapturedByWhite = (int[])CapturedByWhite.Clone();
            p.CapturedByBlack = (int[])CapturedByBlack.Clone();
            p.Brilliant = false;
            return p;
        }

        // For positions set up from FEN: count pieces missing from the normal starting set as captured
        public void InferCaptured()
        {
            int[] start = { 0, 8, 2, 2, 2, 1, 1 };
            int[] w = new int[7], b = new int[7];
            foreach (sbyte v in B)
            {
                if (v > 0) w[v]++;
                else if (v < 0) b[-v]++;
            }
            for (int t = 1; t <= 5; t++)
            {
                CapturedByWhite[t] = Math.Max(0, start[t] - b[t]);
                CapturedByBlack[t] = Math.Max(0, start[t] - w[t]);
            }
        }

        public static Position Start()
        {
            return FromFen("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq -");
        }

        // Board, side to move, castling rights and en passant square in FEN notation
        public string ToFen()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int r = 0; r < 8; r++)
            {
                int empty = 0;
                for (int c = 0; c < 8; c++)
                {
                    int v = B[r * 8 + c];
                    if (v == 0) { empty++; continue; }
                    if (empty > 0) { sb.Append(empty); empty = 0; }
                    char ch = " pnbrqk"[Math.Abs(v)];
                    sb.Append(v > 0 ? char.ToUpper(ch) : ch);
                }
                if (empty > 0) sb.Append(empty);
                if (r < 7) sb.Append('/');
            }
            sb.Append(WhiteToMove ? " w " : " b ");
            string castle = (WK ? "K" : "") + (WQ ? "Q" : "") + (BK ? "k" : "") + (BQ ? "q" : "");
            sb.Append(castle.Length > 0 ? castle : "-");
            sb.Append(' ');
            sb.Append(Ep >= 0 ? ((char)('a' + Ep % 8)).ToString() + (8 - Ep / 8) : "-");
            sb.Append(" " + HalfMoves + " 1");
            return sb.ToString();
        }

        public static Position FromFen(string fen)
        {
            Position p = new Position();
            string[] parts = fen.Split(' ');
            int sq = 0;
            foreach (char ch in parts[0])
            {
                if (ch == '/') continue;
                if (char.IsDigit(ch)) { sq += ch - '0'; continue; }
                sbyte v = 0;
                switch (char.ToLower(ch))
                {
                    case 'p': v = 1; break;
                    case 'n': v = 2; break;
                    case 'b': v = 3; break;
                    case 'r': v = 4; break;
                    case 'q': v = 5; break;
                    case 'k': v = 6; break;
                }
                p.B[sq++] = char.IsUpper(ch) ? v : (sbyte)(-v);
            }
            p.WhiteToMove = parts.Length < 2 || parts[1] == "w";
            string c = parts.Length > 2 ? parts[2] : "-";
            p.WK = c.Contains("K"); p.WQ = c.Contains("Q");
            p.BK = c.Contains("k"); p.BQ = c.Contains("q");
            if (parts.Length > 3 && parts[3] != "-")
                p.Ep = (parts[3][0] - 'a') + (8 - (parts[3][1] - '0')) * 8;
            int hm;
            if (parts.Length > 4 && int.TryParse(parts[4], out hm)) p.HalfMoves = hm;
            p.InferCaptured();
            return p;
        }
    }

    public enum GameResult { Ongoing, Checkmate, Stalemate, InsufficientMaterial, FiftyMoves, Repetition }

    public static class Rules
    {
        public const sbyte P = 1, N = 2, B = 3, R = 4, Q = 5, K = 6;

        static readonly int[] KnightD = { -2, -1, -2, 1, -1, -2, -1, 2, 1, -2, 1, 2, 2, -1, 2, 1 };
        static readonly int[] KingD = { -1, -1, -1, 0, -1, 1, 0, -1, 0, 1, 1, -1, 1, 0, 1, 1 };
        static readonly int[] DiagD = { -1, -1, -1, 1, 1, -1, 1, 1 };
        static readonly int[] OrthD = { -1, 0, 1, 0, 0, -1, 0, 1 };

        static bool On(int r, int c) { return r >= 0 && r < 8 && c >= 0 && c < 8; }

        public static bool IsAttacked(Position p, int sq, bool byWhite)
        {
            int r = sq / 8, c = sq % 8;
            int s = byWhite ? 1 : -1;

            int pr = byWhite ? r + 1 : r - 1;
            for (int dc = -1; dc <= 1; dc += 2)
                if (On(pr, c + dc) && p.B[pr * 8 + c + dc] == s * P) return true;

            for (int i = 0; i < 16; i += 2)
            {
                int rr = r + KnightD[i], cc = c + KnightD[i + 1];
                if (On(rr, cc) && p.B[rr * 8 + cc] == s * N) return true;
            }
            for (int i = 0; i < 16; i += 2)
            {
                int rr = r + KingD[i], cc = c + KingD[i + 1];
                if (On(rr, cc) && p.B[rr * 8 + cc] == s * K) return true;
            }
            if (RayHits(p, r, c, DiagD, s * B, s * Q)) return true;
            if (RayHits(p, r, c, OrthD, s * R, s * Q)) return true;
            return false;
        }

        static bool RayHits(Position p, int r, int c, int[] d, int a, int b)
        {
            for (int i = 0; i < d.Length; i += 2)
            {
                int rr = r + d[i], cc = c + d[i + 1];
                while (On(rr, cc))
                {
                    int v = p.B[rr * 8 + cc];
                    if (v != 0)
                    {
                        if (v == a || v == b) return true;
                        break;
                    }
                    rr += d[i]; cc += d[i + 1];
                }
            }
            return false;
        }

        public static int KingSquare(Position p, bool white)
        {
            sbyte k = white ? K : (sbyte)(-K);
            for (int i = 0; i < 64; i++) if (p.B[i] == k) return i;
            return -1;
        }

        public static bool InCheck(Position p)
        {
            int k = KingSquare(p, p.WhiteToMove);
            return k >= 0 && IsAttacked(p, k, !p.WhiteToMove);
        }

        static void AddPawn(List<Move> ms, int from, int to, bool promo)
        {
            if (promo)
            {
                ms.Add(new Move(from, to, Q));
                ms.Add(new Move(from, to, R));
                ms.Add(new Move(from, to, B));
                ms.Add(new Move(from, to, N));
            }
            else ms.Add(new Move(from, to, 0));
        }

        static void Steps(Position p, List<Move> ms, int sq, int s, int[] d)
        {
            int r = sq / 8, c = sq % 8;
            for (int i = 0; i < d.Length; i += 2)
            {
                int rr = r + d[i], cc = c + d[i + 1];
                if (!On(rr, cc)) continue;
                int t = rr * 8 + cc;
                if (p.B[t] * s <= 0) ms.Add(new Move(sq, t, 0));
            }
        }

        static void Slides(Position p, List<Move> ms, int sq, int s, int[] d)
        {
            int r = sq / 8, c = sq % 8;
            for (int i = 0; i < d.Length; i += 2)
            {
                int rr = r + d[i], cc = c + d[i + 1];
                while (On(rr, cc))
                {
                    int t = rr * 8 + cc;
                    int v = p.B[t] * s;
                    if (v > 0) break;
                    ms.Add(new Move(sq, t, 0));
                    if (v < 0) break;
                    rr += d[i]; cc += d[i + 1];
                }
            }
        }

        static void Pseudo(Position p, List<Move> ms)
        {
            int s = p.WhiteToMove ? 1 : -1;
            for (int sq = 0; sq < 64; sq++)
            {
                int v = p.B[sq] * s;
                if (v <= 0) continue;
                int r = sq / 8, c = sq % 8;
                switch (v)
                {
                    case P:
                        {
                            int dir = -s;
                            int startRow = s == 1 ? 6 : 1;
                            int lastRow = s == 1 ? 0 : 7;
                            int r1 = r + dir;
                            if (On(r1, c) && p.B[r1 * 8 + c] == 0)
                            {
                                AddPawn(ms, sq, r1 * 8 + c, r1 == lastRow);
                                if (r == startRow && p.B[(r1 + dir) * 8 + c] == 0)
                                    ms.Add(new Move(sq, (r1 + dir) * 8 + c, 0));
                            }
                            for (int dc = -1; dc <= 1; dc += 2)
                            {
                                int cc = c + dc;
                                if (!On(r1, cc)) continue;
                                int t = r1 * 8 + cc;
                                if (p.B[t] * s < 0 || t == p.Ep) AddPawn(ms, sq, t, r1 == lastRow);
                            }
                            break;
                        }
                    case N: Steps(p, ms, sq, s, KnightD); break;
                    case B: Slides(p, ms, sq, s, DiagD); break;
                    case R: Slides(p, ms, sq, s, OrthD); break;
                    case Q: Slides(p, ms, sq, s, DiagD); Slides(p, ms, sq, s, OrthD); break;
                    case K:
                        Steps(p, ms, sq, s, KingD);
                        if (s == 1 && sq == 60)
                        {
                            if (p.WK && p.B[61] == 0 && p.B[62] == 0 && p.B[63] == R &&
                                !IsAttacked(p, 60, false) && !IsAttacked(p, 61, false) && !IsAttacked(p, 62, false))
                                ms.Add(new Move(60, 62, 0));
                            if (p.WQ && p.B[59] == 0 && p.B[58] == 0 && p.B[57] == 0 && p.B[56] == R &&
                                !IsAttacked(p, 60, false) && !IsAttacked(p, 59, false) && !IsAttacked(p, 58, false))
                                ms.Add(new Move(60, 58, 0));
                        }
                        if (s == -1 && sq == 4)
                        {
                            if (p.BK && p.B[5] == 0 && p.B[6] == 0 && p.B[7] == -R &&
                                !IsAttacked(p, 4, true) && !IsAttacked(p, 5, true) && !IsAttacked(p, 6, true))
                                ms.Add(new Move(4, 6, 0));
                            if (p.BQ && p.B[3] == 0 && p.B[2] == 0 && p.B[1] == 0 && p.B[0] == -R &&
                                !IsAttacked(p, 4, true) && !IsAttacked(p, 3, true) && !IsAttacked(p, 2, true))
                                ms.Add(new Move(4, 2, 0));
                        }
                        break;
                }
            }
        }

        public static Position Apply(Position p, Move m)
        {
            Position n = p.Clone();
            sbyte pc = n.B[m.From];
            int s = pc > 0 ? 1 : -1;
            int t = Math.Abs((int)pc);

            sbyte captured = n.B[m.To];
            // En passant: the captured pawn stands next to the target square
            if (t == P && m.To == p.Ep && captured == 0)
            {
                int epSq = m.To + (s == 1 ? 8 : -8);
                captured = n.B[epSq];
                n.B[epSq] = 0;
            }
            if (captured != 0)
            {
                if (s == 1) n.CapturedByWhite[Math.Abs((int)captured)]++;
                else n.CapturedByBlack[Math.Abs((int)captured)]++;
            }

            n.B[m.To] = pc;
            n.B[m.From] = 0;

            n.LastPromo = 0;
            if (t == P && (m.To / 8 == 0 || m.To / 8 == 7))
            {
                n.LastPromo = m.Promo == 0 ? Q : m.Promo;
                n.B[m.To] = (sbyte)(s * n.LastPromo);
            }

            // Castling: move the rook too
            if (t == K && Math.Abs(m.To - m.From) == 2)
            {
                if (m.To > m.From) { n.B[m.From + 1] = n.B[m.From + 3]; n.B[m.From + 3] = 0; }
                else { n.B[m.From - 1] = n.B[m.From - 4]; n.B[m.From - 4] = 0; }
            }

            if (t == K)
            {
                if (s == 1) { n.WK = false; n.WQ = false; }
                else { n.BK = false; n.BQ = false; }
            }
            if (m.From == 63 || m.To == 63) n.WK = false;
            if (m.From == 56 || m.To == 56) n.WQ = false;
            if (m.From == 7 || m.To == 7) n.BK = false;
            if (m.From == 0 || m.To == 0) n.BQ = false;

            n.Ep = (t == P && Math.Abs(m.To - m.From) == 16) ? (m.From + m.To) / 2 : -1;
            n.HalfMoves = (t == P || captured != 0) ? 0 : p.HalfMoves + 1;
            n.WhiteToMove = !p.WhiteToMove;
            n.LastFrom = m.From;
            n.LastTo = m.To;
            return n;
        }

        public static List<Move> LegalMoves(Position p)
        {
            List<Move> pseudo = new List<Move>();
            Pseudo(p, pseudo);
            List<Move> legal = new List<Move>();
            foreach (Move m in pseudo)
            {
                Position n = Apply(p, m);
                int k = KingSquare(n, p.WhiteToMove);
                if (!IsAttacked(n, k, n.WhiteToMove)) legal.Add(m);
            }
            return legal;
        }

        public static bool InsufficientMaterial(Position p)
        {
            int minors = 0;
            for (int i = 0; i < 64; i++)
            {
                int t = Math.Abs((int)p.B[i]);
                if (t == P || t == R || t == Q) return false;
                if (t == N || t == B) minors++;
            }
            return minors <= 1;
        }

        static readonly int[] Value = { 0, 1, 3, 3, 5, 9, 0 };

        // Material lead of White (positive) or Black (negative) using piece values
        public static int MaterialBalance(Position p)
        {
            int sum = 0;
            for (int i = 0; i < 64; i++)
            {
                int v = p.B[i];
                sum += v > 0 ? Value[v] : -Value[-v];
            }
            return sum;
        }

        public static GameResult Result(Position p)
        {
            if (LegalMoves(p).Count == 0)
                return InCheck(p) ? GameResult.Checkmate : GameResult.Stalemate;
            if (InsufficientMaterial(p)) return GameResult.InsufficientMaterial;
            if (p.HalfMoves >= 100) return GameResult.FiftyMoves;
            return GameResult.Ongoing;
        }

        // Result including threefold repetition, which needs the game history
        public static GameResult Result(List<Position> history, int i)
        {
            GameResult r = Result(history[i]);
            if (r != GameResult.Ongoing) return r;
            string key = RepetitionKey(history[i]);
            int count = 1;
            for (int j = i - 2; j >= 0 && j >= i - history[i].HalfMoves; j -= 2)
                if (RepetitionKey(history[j]) == key && ++count >= 3) return GameResult.Repetition;
            return GameResult.Ongoing;
        }

        // Board, side to move, castling rights and en passant square (FEN without move counters)
        public static string RepetitionKey(Position p)
        {
            string[] f = p.ToFen().Split(' ');
            return f[0] + " " + f[1] + " " + f[2] + " " + f[3];
        }

        // Non-pawn material of one side in pawn units (N/B 3, R 5, Q 9)
        public static int PieceMaterial(Position p, bool white)
        {
            int sum = 0;
            for (int i = 0; i < 64; i++)
            {
                int v = white ? p.B[i] : -p.B[i];
                if (v >= N && v <= Q) sum += v == N || v == B ? 3 : v == R ? 5 : 9;
            }
            return sum;
        }

        public static long Perft(Position p, int depth)
        {
            if (depth == 0) return 1;
            List<Move> ms = LegalMoves(p);
            if (depth == 1) return ms.Count;
            long n = 0;
            foreach (Move m in ms) n += Perft(Apply(p, m), depth - 1);
            return n;
        }
    }
}

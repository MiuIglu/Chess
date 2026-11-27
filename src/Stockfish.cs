using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace Chess
{
    // Drives stockfish.exe (in the "engine" subfolder) via the UCI protocol
    public static class Stockfish
    {
        static Process proc;
        static readonly object sync = new object();

        public static string ExePath
        {
            get { return Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "engine"), "stockfish.exe"); }
        }

        public static bool Available { get { return File.Exists(ExePath); } }

        static void Send(string cmd) { proc.StandardInput.WriteLine(cmd); proc.StandardInput.Flush(); }

        static string WaitFor(string prefix)
        {
            while (true)
            {
                string line = proc.StandardOutput.ReadLine();
                if (line == null) throw new IOException("Stockfish has exited");
                if (line.StartsWith(prefix)) return line;
            }
        }

        static void EnsureStarted()
        {
            if (proc != null && !proc.HasExited) return;
            ProcessStartInfo si = new ProcessStartInfo(ExePath);
            si.UseShellExecute = false;
            si.RedirectStandardInput = true;
            si.RedirectStandardOutput = true;
            si.CreateNoWindow = true;
            proc = Process.Start(si);
            Send("");          // swallows a possible leading byte order mark
            Send("uci");
            WaitFor("uciok");
            Send("setoption name Threads value 2");
            Send("setoption name Hash value 64");
        }

        public static string SquareName(int sq)
        {
            return ((char)('a' + sq % 8)).ToString() + (8 - sq / 8);
        }

        public static string MoveName(Move m)
        {
            string s = SquareName(m.From) + SquareName(m.To);
            if (m.Promo != 0) s += "  nbrq"[m.Promo]; // 2=n, 3=b, 4=r, 5=q
            return s;
        }

        // elo >= 3200 -> full strength, otherwise UCI_Elo (1320..3190)
        public static Move BestMove(List<Position> history, int idx, int elo, int moveTimeMs)
        {
            lock (sync)
            {
                EnsureStarted();
                bool limit = elo < 3200;
                Send("setoption name UCI_LimitStrength value " + (limit ? "true" : "false"));
                if (limit) Send("setoption name UCI_Elo value " + Math.Max(1320, Math.Min(3190, elo)));

                Send(PositionCommand(history, idx));
                Send("isready");
                WaitFor("readyok");
                Send("go movetime " + moveTimeMs);
                string best = WaitFor("bestmove").Split(' ')[1];

                Position cur = history[idx];
                foreach (Move m in Rules.LegalMoves(cur))
                    if (MoveName(m) == best) return m;
                throw new InvalidOperationException("Unknown move from Stockfish: " + best);
            }
        }

        static string PositionCommand(List<Position> history, int idx)
        {
            StringBuilder sb = new StringBuilder("position fen " + history[0].ToFen());
            if (idx > 0)
            {
                sb.Append(" moves");
                for (int i = 1; i <= idx; i++)
                {
                    Position p = history[i];
                    sb.Append(' ').Append(MoveName(new Move(p.LastFrom, p.LastTo, p.LastPromo)));
                }
            }
            return sb.ToString();
        }

        // Full-strength evaluation in centipawns from the side to move at history[idx].
        // With "only" set, the score of that single move is returned (searchmoves).
        // Mate scores are returned as +/-(10000 - moves to mate).
        public static int Evaluate(List<Position> history, int idx, Move? only, int depth)
        {
            List<Move> moves = null;
            if (only.HasValue) { moves = new List<Move>(); moves.Add(only.Value); }
            return Evaluate(history, idx, moves, depth);
        }

        // Same, restricted to a list of moves (null = all moves)
        public static int Evaluate(List<Position> history, int idx, List<Move> searchMoves, int depth)
        {
            lock (sync)
            {
                EnsureStarted();
                Send("setoption name UCI_LimitStrength value false");
                Send(PositionCommand(history, idx));
                Send("isready");
                WaitFor("readyok");
                StringBuilder go = new StringBuilder("go depth " + depth);
                if (searchMoves != null && searchMoves.Count > 0)
                {
                    go.Append(" searchmoves");
                    foreach (Move m in searchMoves) go.Append(' ').Append(MoveName(m));
                }
                Send(go.ToString());
                int score = 0;
                while (true)
                {
                    string line = proc.StandardOutput.ReadLine();
                    if (line == null) throw new IOException("Stockfish has exited");
                    if (line.StartsWith("bestmove")) break;
                    string[] t = line.Split(' ');
                    for (int i = 0; i + 2 < t.Length; i++)
                    {
                        if (t[i] != "score") continue;
                        int v;
                        if (!int.TryParse(t[i + 2], out v)) break;
                        if (t[i + 1] == "cp") score = v;
                        else if (t[i + 1] == "mate") score = v > 0 ? 10000 - v : -10000 - v; // faster mates score higher
                        break;
                    }
                }
                return score;
            }
        }

        // The best few moves with their scores (centipawns, side to move), using MultiPV
        public static List<KeyValuePair<Move, int>> TopMoves(List<Position> history, int idx, int count, int depth)
        {
            lock (sync)
            {
                EnsureStarted();
                Send("setoption name UCI_LimitStrength value false");
                Send("setoption name MultiPV value " + count);
                Send(PositionCommand(history, idx));
                Send("isready");
                WaitFor("readyok");
                Send("go depth " + depth);
                Dictionary<int, KeyValuePair<string, int>> lines = new Dictionary<int, KeyValuePair<string, int>>();
                while (true)
                {
                    string line = proc.StandardOutput.ReadLine();
                    if (line == null) throw new IOException("Stockfish has exited");
                    if (line.StartsWith("bestmove")) break;
                    if (!line.StartsWith("info") || line.Contains("bound")) continue;
                    string[] t = line.Split(' ');
                    int pv = 1, score = 0, at = Array.IndexOf(t, "pv");
                    bool hasScore = false;
                    for (int i = 0; i + 1 < t.Length; i++)
                    {
                        int v;
                        if (t[i] == "multipv" && int.TryParse(t[i + 1], out v)) pv = v;
                        if (t[i] == "score" && i + 2 < t.Length && int.TryParse(t[i + 2], out v))
                        {
                            score = t[i + 1] == "mate" ? (v > 0 ? 10000 - v : -10000 - v) : v;
                            hasScore = true;
                        }
                    }
                    if (hasScore && at > 0 && at + 1 < t.Length)
                        lines[pv] = new KeyValuePair<string, int>(t[at + 1], score);
                }
                Send("setoption name MultiPV value 1");

                List<KeyValuePair<Move, int>> result = new List<KeyValuePair<Move, int>>();
                List<Move> legal = Rules.LegalMoves(history[idx]);
                foreach (KeyValuePair<string, int> l in lines.Values)
                    foreach (Move m in legal)
                        if (MoveName(m) == l.Key) { result.Add(new KeyValuePair<Move, int>(m, l.Value)); break; }
                result.Sort(delegate(KeyValuePair<Move, int> a, KeyValuePair<Move, int> b) { return b.Value.CompareTo(a.Value); });
                return result;
            }
        }

        public static void Shutdown()
        {
            try
            {
                if (proc != null && !proc.HasExited)
                {
                    Send("quit");
                    if (!proc.WaitForExit(500)) proc.Kill();
                }
            }
            catch { }
        }
    }
}

using System;
using System.Collections.Generic;

namespace Chess
{
    // Command-line tests: move generation (perft), game results, captures, engines, save/load.
    // Run with:  .\build.ps1 -Test
    static class Tests
    {
        static int fails;

        static void Ok(string name, bool ok)
        {
            if (!ok) fails++;
            Console.WriteLine((ok ? "OK    " : "FAIL  ") + "  " + name);
        }

        static void Perft(string name, string fen, int depth, long expected)
        {
            long got = Rules.Perft(Position.FromFen(fen), depth);
            Ok(name + " depth " + depth + ": " + got + " (expected " + expected + ")", got == expected);
        }

        static void Result(string name, string fen, GameResult expected)
        {
            GameResult got = Rules.Result(Position.FromFen(fen));
            Ok(name + ": " + got, got == expected);
        }

        static int Main()
        {
            string start = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq -";
            string kiwi = "r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq -";
            string pos3 = "8/2p5/3p4/KP5r/1R3p1k/8/4P1P1/8 w - -";
            string pos4 = "r3k2r/Pppp1ppp/1b3nbN/nP6/BBP1P3/q4N2/Pp1P2PP/R2Q1RK1 w kq -";
            Perft("Start position", start, 1, 20);
            Perft("Start position", start, 2, 400);
            Perft("Start position", start, 3, 8902);
            Perft("Start position", start, 4, 197281);
            Perft("Kiwipete", kiwi, 1, 48);
            Perft("Kiwipete", kiwi, 2, 2039);
            Perft("Kiwipete", kiwi, 3, 97862);
            Perft("Position 3", pos3, 4, 43238);
            Perft("Position 4", pos4, 3, 9467);
            Result("Fool's mate", "rnb1kbnr/pppp1ppp/8/4p3/6Pq/5P2/PPPPP2P/RNBQKBNR w KQkq -", GameResult.Checkmate);
            Result("Stalemate", "7k/5Q2/6K1/8/8/8/8/8 b - -", GameResult.Stalemate);
            Result("K vs K+B", "7k/8/6K1/8/8/8/8/5B2 w - -", GameResult.InsufficientMaterial);
            Result("Normal", start, GameResult.Ongoing);

            // Captured pieces and material: 1.e4 d5 2.exd5 Qxd5
            Position p = Position.Start();
            p = Rules.Apply(p, new Move(52, 36, 0)); p = Rules.Apply(p, new Move(11, 27, 0));
            p = Rules.Apply(p, new Move(36, 27, 0));
            bool ok1 = p.CapturedByWhite[1] == 1 && Rules.MaterialBalance(p) == 1;
            p = Rules.Apply(p, new Move(3, 27, 0));
            bool ok2 = p.CapturedByBlack[1] == 1 && Rules.MaterialBalance(p) == 0;
            Position q = Position.FromFen("4k3/8/8/3pP3/8/8/8/4K3 w - d6");
            int capBefore = q.CapturedByWhite[1];
            q = Rules.Apply(q, new Move(28, 19, 0));
            bool ok3 = q.CapturedByWhite[1] == capBefore + 1 && Rules.MaterialBalance(q) == 1;
            Ok("Captured pieces / material balance (incl. en passant)", ok1 && ok2 && ok3);

            // Built-in engine
            Move em = Engine.BestMove(Position.FromFen("6k1/5ppp/8/8/8/8/8/R5K1 w - -"), 1400, delegate { return false; }, new Random(1));
            Ok("Built-in engine finds mate in 1", em.From == 56 && em.To == 0);
            Move hm = Engine.BestMove(Position.FromFen("4k3/8/8/3q4/8/8/3R4/4K3 w - -"), 1200, delegate { return false; }, new Random(1));
            Ok("Built-in engine takes a free queen", hm.From == 51 && hm.To == 27);

            // Stockfish (only if engine\stockfish.exe exists)
            if (Stockfish.Available)
            {
                List<Position> h = new List<Position>();
                h.Add(Position.Start());
                int[][] seq = { new[] { 53, 45 }, new[] { 12, 28 }, new[] { 54, 38 } }; // 1.f3 e5 2.g4
                foreach (int[] s in seq) h.Add(Rules.Apply(h[h.Count - 1], new Move(s[0], s[1], 0)));
                Ok("Stockfish finds Qh4#", Stockfish.MoveName(Stockfish.BestMove(h, h.Count - 1, 3200, 300)) == "d8h4");
                Ok("Stockfish at 1400 Elo returns a legal move", Stockfish.BestMove(h, h.Count - 1, 1400, 200).From >= 0);
                Stockfish.Shutdown();
            }
            else Console.WriteLine("(Stockfish not found – skipped)");
            Ok("UCI move names incl. promotion", Stockfish.MoveName(new Move(8, 0, Rules.Q)) == "a7a8q" &&
                                                 Stockfish.MoveName(new Move(8, 0, Rules.N)) == "a7a8n");

            // Personal Trainer
            int n900 = Engine.NoiseFor(900), n800 = Engine.NoiseFor(800), n1000 = Engine.NoiseFor(1000);
            Ok("Engine strength is continuous (noise 800/900/1000: " + n800 + "/" + n900 + "/" + n1000 + ")",
               n800 > n900 && n900 > n1000);
            Ok("Trainer rating rules", TrainerProfile.DeltaForMove(0) > 0 && TrainerProfile.DeltaForMove(400) < 0 &&
                                       TrainerProfile.DeltaForResult(1) > 0 && TrainerProfile.DeltaForResult(-1) < 0 &&
                                       TrainerProfile.Clamp(100) == 400 && TrainerProfile.Clamp(5000) == 3200);
            {
                // White queen on d1 can take the undefended black queen on d5 (Qxd5) or blunder it (Qh5?? / Qd2?)
                List<Position> h = new List<Position>();
                h.Add(Position.FromFen("4k3/8/8/3q4/8/8/8/3QK3 w - -"));
                h.Add(Rules.Apply(h[0], new Move(59, 27, 0)));          // Qxd5: best
                int good = TrainerProfile.MoveLoss(h, 0);
                h[1] = Rules.Apply(h[0], new Move(59, 51, 0));          // Qd2: misses the free queen
                int bad = TrainerProfile.MoveLoss(h, 0);
                Ok("Trainer judges moves (best: loss " + good + ", missed queen: loss " + bad + ")", good <= 20 && bad >= 250);
                Stockfish.Shutdown();
            }

            // Save and load (to a temp file)
            SavedGame sg = new SavedGame();
            sg.Name = "Test game äöü";
            sg.Opponent = "Computer 1600 (you: Black)";
            sg.BlackAtBottom = true;
            sg.FilePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "chess_test_game.txt");
            sg.Moves.Add(new Move(52, 36, 0)); sg.Moves.Add(new Move(12, 28, 0));
            sg.Result = "unfinished";
            Storage.Save(sg);
            SavedGame lg = Storage.Load(sg.FilePath);
            List<Position> rp = Storage.Replay(lg);
            // Brilliant moves
            {
                List<Position> b1 = new List<Position>();
                b1.Add(Position.FromFen("r6k/1p4pp/7N/3Q4/8/8/8/6K1 w - -"));   // Philidor's legacy
                b1.Add(Rules.Apply(b1[0], new Move(27, 6, 0)));                 // Qg8+!! Rxg8 Nf7#
                List<Position> b2 = new List<Position>();
                b2.Add(Position.Start());
                b2.Add(Rules.Apply(b2[0], new Move(52, 36, 0)));                // 1.e4 (no sacrifice)
                List<Position> b3 = new List<Position>();
                b3.Add(Position.FromFen("4k3/8/8/3q4/8/8/3Q4/4K3 w - -"));
                b3.Add(Rules.Apply(b3[0], new Move(51, 35, 0)));                // Qd4?? just hangs the queen
                Ok("Sacrifice size (Qg8+: " + Brilliance.SacrificeSize(b1[0], b1[1]) + ", Qd4??: " +
                   Brilliance.SacrificeSize(b3[0], b3[1]) + ", e4: " + Brilliance.SacrificeSize(b2[0], b2[1]) + ")",
                   Brilliance.SacrificeSize(b1[0], b1[1]) >= 200 && Brilliance.SacrificeSize(b3[0], b3[1]) == 900 &&
                   Brilliance.SacrificeSize(b2[0], b2[1]) <= 0);
                if (Stockfish.Available)
                {
                    Ok("Qg8+!! is brilliant", Brilliance.IsBrilliant(b1, 1));
                    Ok("1.e4 is not brilliant", !Brilliance.IsBrilliant(b2, 1));
                    Ok("Hanging the queen is not brilliant", !Brilliance.IsBrilliant(b3, 1));
                    List<Position> b4 = new List<Position>();
                    b4.Add(Position.FromFen("8/8/8/4k3/3p4/2B5/8/4K3 w - -"));
                    b4.Add(Rules.Apply(b4[0], new Move(42, 35, 0)));                // Bxd4+ Kxd4 is just a draw
                    Ok("A capture into a dead draw is not brilliant", !Brilliance.IsBrilliant(b4, 1));
                    List<Position> b5 = new List<Position>();
                    b5.Add(Position.Start());
                    foreach (string mv in "e2e4 e7e5 g1f3 d7d6 f1c4 c8g4 b1c3 g7g6".Split(' '))
                        foreach (Move lm in Rules.LegalMoves(b5[b5.Count - 1]))
                            if (Stockfish.MoveName(lm) == mv) { b5.Add(Rules.Apply(b5[b5.Count - 1], lm)); break; }
                    b5.Add(Rules.Apply(b5[b5.Count - 1], new Move(45, 28, 0)));     // Légal: 5.Nxe5!!
                    Ok("Légal's 5.Nxe5!! is brilliant", Brilliance.IsBrilliant(b5, b5.Count - 1));
                    Stockfish.Shutdown();
                }
            }

            // Draw rules
            {
                List<Position> h = new List<Position>();
                h.Add(Position.Start());
                int[][] shuffle = { new[] { 62, 45 }, new[] { 6, 21 }, new[] { 45, 62 }, new[] { 21, 6 } }; // Nf3 Nf6 Ng1 Ng8
                for (int k = 0; k < 2; k++)
                    foreach (int[] s in shuffle) h.Add(Rules.Apply(h[h.Count - 1], new Move(s[0], s[1], 0)));
                Ok("Threefold repetition is a draw", Rules.Result(h, h.Count - 1) == GameResult.Repetition &&
                                                     Rules.Result(h, h.Count - 5) == GameResult.Ongoing);
                Position r = Position.FromFen("8/8/4k3/8/8/4K3/8/R7 w - -");
                r.HalfMoves = 99;
                r = Rules.Apply(r, new Move(56, 57, 0)); // Rb1: a quiet move reaches 100 half-moves
                Ok("50-move rule is a draw (half-moves: " + r.HalfMoves + ")", r.HalfMoves >= 100 && Rules.Result(r) == GameResult.FiftyMoves);
            }

            // Remembered training positions: at most 1000 per type, oldest forgotten first
            // (tests use a temporary file, never the player's real list)
            Training.FileOverride = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "chess_test_used.txt");
            {
                System.IO.File.Delete(Training.FileOverride);
                Position first = null, second = null;
                for (int k = 0; k <= Training.RememberPerType; k++)
                {
                    Position pos = Position.FromFen("4k3/8/8/8/8/8/8/4K3 w - -");
                    for (int bit = 0; bit < 11; bit++)                    // encode k in pawns -> every board differs
                        if (((k >> bit) & 1) != 0) pos.B[8 + bit + (bit >= 8 ? 8 : 0)] = Rules.P;
                    if (k == 0) first = pos;
                    if (k == 1) second = pos;
                    Training.MarkUsed(pos, TrainerKind.Middlegame);
                }
                Position eg = Position.FromFen("8/8/4k3/8/8/4K3/8/R7 w - -");
                Training.MarkUsed(eg, TrainerKind.Endgame);
                Ok("Keeps at most " + Training.RememberPerType + " middlegames (" + Training.RememberedCount(TrainerKind.Middlegame) +
                   "), the 1001st makes it forget the 1st, endgames counted separately",
                   Training.RememberedCount(TrainerKind.Middlegame) == Training.RememberPerType &&
                   !Training.IsRemembered(first) && Training.IsRemembered(second) && Training.IsRemembered(eg) &&
                   Training.RememberedCount(TrainerKind.Endgame) == 1);
                System.IO.File.Delete(Training.FileOverride);
            }

            // Training positions
            {
                Random rnd = new Random(7);
                Position mg = Training.Middlegame(rnd);
                bool mgOk = Rules.Result(mg) == GameResult.Ongoing && !Training.IsEndgame(mg) &&
                            Rules.PieceMaterial(mg, true) >= 13 && Rules.PieceMaterial(mg, false) >= 13 &&
                            Rules.RepetitionKey(mg) != Rules.RepetitionKey(Position.Start());
                Ok("Random middlegame position: " + mg.ToFen(), mgOk);
                HashSet<string> seen = new HashSet<string>();
                bool egOk = true;
                for (int k = 0; k < 5; k++)
                {
                    Position eg = Training.Endgame(rnd);
                    egOk &= Rules.Result(eg) == GameResult.Ongoing && Training.IsEndgame(eg) && !Rules.InCheck(eg) &&
                            seen.Add(Rules.RepetitionKey(eg));
                    if (k < 2) Console.WriteLine("        endgame: " + eg.ToFen());
                }
                Ok("5 random endgame positions, all different and valid", egOk);
                Stockfish.Shutdown();
            }

            if (Training.FileOverride != null) System.IO.File.Delete(Training.FileOverride);
            Training.FileOverride = null;

            Ok("FEN round trip", Position.FromFen(kiwi).ToFen() == kiwi + " 0 1" &&
                                 Position.Start().ToFen() == start + " 0 1");
            Ok("Save / load / replay", lg.Name == sg.Name && lg.Opponent == sg.Opponent && lg.BlackAtBottom &&
                                       lg.Moves.Count == 2 && rp.Count == 3 && rp[2].B[28] == -1);
            System.IO.File.Delete(sg.FilePath);

            Console.WriteLine(fails == 0 ? "All tests passed." : fails + " test(s) failed.");
            return fails;
        }
    }
}

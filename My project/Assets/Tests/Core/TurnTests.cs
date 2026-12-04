using NUnit.Framework;

namespace ChessRogue.Core.Tests
{
    // 턴 끝 처리 (폭탄 · 증원) · 승패 · 반복 판정
    public class TurnTests
    {
        private static BattleRules Bombs(params BombEvent[] events) => new BattleRules(events, 0, new Sq[0]);

        [Test]
        public void Bomb_PlacedThenExplodesAfterTwoMorePlayerMoves()
        {
            GameState s = Fen.Load("4k3/8/2p5/8/3N4/8/8/4K3 w - - 0 1");
            TestUtil.WithRules(s, Bombs(new BombEvent(1, Sq.Parse("d5"), 2)));
            int d5 = Sq.Parse("d5").Index;

            s = TestUtil.Play(s, "e1", "f1");
            s = TestUtil.Play(s, "e8", "f8");
            Assert.AreEqual(ObjKind.Bomb, s.Objs[d5].Kind);
            Assert.AreEqual(2, s.Objs[d5].Timer);

            s = TestUtil.Play(s, "f1", "e1");
            s = TestUtil.Play(s, "f8", "e8");
            Assert.AreEqual(1, s.Objs[d5].Timer);

            s = TestUtil.Play(s, "e1", "f1");
            s = TestUtil.Play(s, "e8", "f8");
            Assert.AreEqual(ObjKind.None, s.Objs[d5].Kind, "exploded bomb is gone");
            Assert.IsTrue(s.At(Sq.Parse("d4")).IsEmpty, "white knight removed");
            Assert.IsTrue(s.At(Sq.Parse("c6")).IsEmpty, "black pawn removed");
            Assert.AreEqual(0, s.HalfmoveClock, "explosion removal resets the clock");
        }

        [Test]
        public void Bomb_OnEnPassantSquare_IsPushedNotEntered()
        {
            GameState s = Fen.Load("4k3/3p4/8/4P3/8/8/8/4K3 b - - 0 1");
            TestUtil.WithRules(s, Bombs(new BombEvent(1, Sq.Parse("d6"), 2)));
            s = TestUtil.Play(s, "d7", "d5");
            Assert.AreEqual(ObjKind.Bomb, s.Objs[Sq.Parse("d6").Index].Kind);

            Move m = TestUtil.Find(s, "e5", "d6");
            Assert.AreEqual(MoveFlags.PushBomb, m.Flags);
        }

        [Test]
        public void Bomb_KeepsWalls()
        {
            GameState s = Fen.Load("4k3/7p/8/8/8/8/8/4K3 b - - 0 1");
            TestUtil.PutBomb(s, "d4", 1);
            TestUtil.PutWall(s, "d5");
            GameState next = TestUtil.Play(s, "h7", "h6");
            Assert.AreEqual(ObjKind.Wall, next.Objs[Sq.Parse("d5").Index].Kind);
        }

        [Test]
        public void Bomb_KillsKing()
        {
            GameState s = Fen.Load("8/7p/8/3k4/8/8/8/4K3 b - - 0 1");
            TestUtil.PutBomb(s, "d4", 1);
            TestUtil.Play(s, "h7", "h6", out StepResult r);
            Assert.AreEqual(StepResult.WhiteWin, r);
        }

        [Test]
        public void Bomb_KillsBothKings_PlayerLoses()
        {
            GameState s = Fen.Load("8/7p/8/3k4/8/4K3/8/8 b - - 0 1");
            TestUtil.PutBomb(s, "d4", 1);
            TestUtil.Play(s, "h7", "h6", out StepResult r);
            Assert.AreEqual(StepResult.BlackWin, r);
        }

        [Test]
        public void Bomb_ExposedKingCanBeCaptured()
        {
            GameState s = Fen.Load("4k3/4r2p/8/8/8/8/8/K3R3 b - - 0 1");
            TestUtil.PutBomb(s, "d6", 1);
            s = TestUtil.Play(s, "h7", "h6");
            Assert.IsTrue(s.At(Sq.Parse("e7")).IsEmpty);

            Move kill = TestUtil.Find(s, "e1", "e8");
            Assert.IsTrue((kill.Flags & MoveFlags.KingCapture) != 0);
            var next = new GameState();
            Assert.AreEqual(StepResult.WhiteWin, Transition.Apply(s, kill, next));
        }

        [Test]
        public void Bomb_DoesNotLegalizeSelfCheck()
        {
            // e7 비숍은 e6 룩에 묶여 있다. 턴 끝 폭발이 룩을 지우더라도 묶인 비숍을 빼는 수는 불법.
            GameState s = Fen.Load("4k3/4b3/4R3/8/8/8/8/K7 b - - 0 1");
            TestUtil.PutBomb(s, "d6", 1);
            Assert.IsFalse(TestUtil.Has(s, "e7", "f6"));
        }

        [Test]
        public void Bomb_ScheduleSkippedWhileBombOnBoard()
        {
            GameState s = Fen.Load("4k3/8/8/8/8/8/8/4K3 w - - 0 1");
            TestUtil.WithRules(s, Bombs(new BombEvent(1, Sq.Parse("d5"), 2), new BombEvent(2, Sq.Parse("e4"), 2)));
            s = TestUtil.Play(s, "e1", "f1");
            s = TestUtil.Play(s, "e8", "f8");
            s = TestUtil.Play(s, "f1", "e1");
            s = TestUtil.Play(s, "f8", "e8");
            Assert.AreEqual(ObjKind.None, s.Objs[Sq.Parse("e4").Index].Kind);
            Assert.AreEqual(2, s.NextBombEvent, "skipped event is consumed");
        }

        [Test]
        public void Reinforce_BackRankInOrder_ThenSkip()
        {
            GameState s = Fen.Load("4k3/8/8/8/8/8/8/4K3 w - - 0 1");
            TestUtil.WithRules(s, new BattleRules(new BombEvent[0], 1, new[] { Sq.Parse("b8"), Sq.Parse("c8"), Sq.Parse("g8") }));

            string[] white = { "e1f1", "f1e1", "e1f1", "f1e1" };
            string[] black = { "e8d8", "d8e8", "e8d8", "d8e8" };
            string[][] expect = { new[] { "b8" }, new[] { "b8", "c8" }, new[] { "b8", "c8", "g8" }, new[] { "b8", "c8", "g8" } };
            for (int t = 0; t < 4; t++)
            {
                s = TestUtil.Play(s, white[t].Substring(0, 2), white[t].Substring(2));
                s = TestUtil.Play(s, black[t].Substring(0, 2), black[t].Substring(2));
                int pawns = 0;
                for (int i = 0; i < 64; i++)
                {
                    if (s.Cells[i].Kind == PieceKind.Pawn)
                        pawns++;
                }

                Assert.AreEqual(expect[t].Length, pawns, $"turn {t + 1}");
                foreach (string sq in expect[t])
                {
                    Piece p = s.At(Sq.Parse(sq));
                    Assert.AreEqual(PieceKind.Pawn, p.Kind);
                    Assert.AreEqual(Side.Black, p.Side);
                }
            }
        }

        [Test]
        public void Reinforce_PawnHasNoDoubleStep()
        {
            GameState s = Fen.Load("4k3/8/8/8/8/8/8/4K3 b - - 0 1");
            s.Cells[Sq.Parse("b7").Index] = new Piece(PieceKind.Pawn, Side.Black, hasMoved: true);
            s.RecomputeHash();
            var moves = TestUtil.From(s, "b7");
            Assert.AreEqual(1, moves.Count);
            Assert.AreEqual(Sq.Parse("b6"), moves[0].To);
        }

        [Test]
        public void Castellan_Setup()
        {
            GameState s = BattleSetup.Create(BattleDefs.Castellan, new RunState(1));
            Assert.AreEqual(PieceKind.King, s.At(Sq.Parse("e8")).Kind);
            Assert.AreEqual(PieceKind.Rook, s.At(Sq.Parse("a8")).Kind);
            Assert.AreEqual(PieceKind.Rook, s.At(Sq.Parse("h8")).Kind);
            foreach (string w in new[] { "d8", "f8", "d7", "f7" })
                Assert.AreEqual(ObjKind.Wall, s.Objs[Sq.Parse(w).Index].Kind);
            Assert.IsTrue(s.IsVacant(Sq.Parse("e7").Index));
        }

        // ---- 승패 ----

        private static BattleOutcome Judge(GameState s, RepetitionHistory h = null)
        {
            if (h == null)
            {
                h = new RepetitionHistory();
                h.Push(s.Hash);
            }

            var legal = new MoveList();
            MoveGen.GenerateLegal(s, new GameState(), new MoveList(), legal);
            return Outcome.Evaluate(s, h, legal);
        }

        [Test]
        public void Outcome_Mates()
        {
            Assert.AreEqual(BattleOutcome.BlackWin, Judge(Fen.Load("4k3/8/8/8/8/8/5PPP/3r2K1 w - - 0 1")));
            Assert.AreEqual(BattleOutcome.WhiteWin, Judge(Fen.Load("3R2k1/5ppp/8/8/8/8/8/6K1 b - - 0 1")));
        }

        [Test]
        public void Outcome_StalemateIsPlayerLoss()
        {
            Assert.AreEqual(BattleOutcome.BlackWin, Judge(Fen.Load("7k/5Q2/6K1/8/8/8/8/8 b - - 0 1")));
            Assert.AreEqual(BattleOutcome.BlackWin, Judge(Fen.Load("8/8/8/8/8/1q6/2k5/K7 w - - 0 1")));
        }

        [Test]
        public void Outcome_FiftyMoveIsPlayerLoss()
        {
            Assert.AreEqual(BattleOutcome.BlackWin, Judge(Fen.Load("4k3/8/8/8/8/8/8/4K2R w - - 100 1")));
            Assert.AreEqual(BattleOutcome.Ongoing, Judge(Fen.Load("4k3/8/8/8/8/8/8/4K2R w - - 99 1")));
        }

        [Test]
        public void Outcome_ExposedKingCaptureBeatsFiftyMove()
        {
            // 폭탄이 줄을 막고 있다가 터지며 사라진다 (지워지는 말 없음 → 시계 그대로)
            GameState s = Fen.Load("1n2k3/8/8/8/8/8/8/K3R3 b - - 99 1");
            TestUtil.PutBomb(s, "e4", 1);
            s = TestUtil.Play(s, "b8", "c6");
            Assert.GreaterOrEqual(s.HalfmoveClock, 100);
            Assert.AreEqual(BattleOutcome.Ongoing, Judge(s));
        }

        [Test]
        public void Outcome_ThreefoldIsPlayerLoss()
        {
            GameState s = Fen.Load("4k1n1/8/8/8/8/8/8/4K1N1 w - - 0 1");
            var h = new RepetitionHistory();
            h.Push(s.Hash);
            string[] cycle = { "g1f3", "g8f6", "f3g1", "f6g8" };
            BattleOutcome last = BattleOutcome.Ongoing;
            for (int round = 0; round < 2; round++)
            {
                foreach (string mv in cycle)
                {
                    Assert.AreEqual(BattleOutcome.Ongoing, last);
                    s = TestUtil.Play(s, mv.Substring(0, 2), mv.Substring(2));
                    h.Push(s.Hash);
                    last = Judge(s, h);
                }
            }

            Assert.AreEqual(BattleOutcome.BlackWin, last);
        }

        [Test]
        public void Repetition_DistinguishesBombTimerAndReinforcePhase()
        {
            GameState a = Fen.Load("4k3/8/8/8/8/8/8/4K3 w - - 0 1");
            GameState b = a.Clone();
            TestUtil.PutBomb(a, "d4", 2);
            TestUtil.PutBomb(b, "d4", 1);
            Assert.AreNotEqual(a.Hash, b.Hash);

            var rules = new BattleRules(new BombEvent[0], 3, new[] { Sq.Parse("b8") });
            GameState c = TestUtil.WithRules(Fen.Load("4k3/8/8/8/8/8/8/4K3 w - - 0 1"), rules);
            GameState d = c.Clone();
            GameState e = c.Clone();
            c.CompletedTurns = 1;
            d.CompletedTurns = 2;
            e.CompletedTurns = 4;
            c.RecomputeHash();
            d.RecomputeHash();
            e.RecomputeHash();
            Assert.AreNotEqual(c.Hash, d.Hash);
            Assert.AreEqual(c.Hash, e.Hash, "same phase → same position");
        }

        [Test]
        public void Repetition_ScheduleDelayMatters_UntilExhausted()
        {
            var rules = Bombs(new BombEvent(5, Sq.Parse("d5"), 2));
            GameState a = TestUtil.WithRules(Fen.Load("4k3/8/8/8/8/8/8/4K3 w - - 0 1"), rules);
            GameState b = a.Clone();
            b.CompletedTurns = 1;
            b.RecomputeHash();
            Assert.AreNotEqual(a.Hash, b.Hash);

            a.NextBombEvent = 1;
            b.NextBombEvent = 1;
            a.RecomputeHash();
            b.RecomputeHash();
            Assert.AreEqual(a.Hash, b.Hash, "after the schedule ends, turn number is ignored");
        }
    }
}

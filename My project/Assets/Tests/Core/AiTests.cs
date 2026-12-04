using System;
using System.Diagnostics;
using System.Threading;
using ChessRogue.Core.Ai;
using NUnit.Framework;

namespace ChessRogue.Core.Tests
{
    public class AiTests
    {
        private static readonly AiPersonality NoBlunder = AiPersonality.Castellan;

        private static SearchResult Think(GameState s, AiPersonality p, int budgetMs = 1000, CancellationToken token = default)
        {
            var h = new RepetitionHistory();
            h.Push(s.Hash);
            return new Search().Run(s, h, p, budgetMs, 123, token);
        }

        [Test]
        public void FindsMateInOne()
        {
            GameState s = Fen.Load("6k1/5ppp/8/8/8/8/5PPP/R5K1 w - - 0 1");
            SearchResult r = Think(s, NoBlunder);
            Assert.AreEqual(Sq.Parse("a1"), r.Chosen.From);
            Assert.AreEqual(Sq.Parse("a8"), r.Chosen.To);
        }

        [Test]
        public void TakesExposedKing()
        {
            GameState s = Fen.Load("4k3/4r2p/8/8/8/8/8/K3R3 b - - 0 1");
            TestUtil.PutBomb(s, "d6", 1);
            s = TestUtil.Play(s, "h7", "h6");
            SearchResult r = Think(s, NoBlunder);
            Assert.IsTrue((r.Chosen.Flags & MoveFlags.KingCapture) != 0);
        }

        [Test]
        public void EvadesCheckWithQuietMove()
        {
            // 흑은 체크, 잡을 수 없고 킹이 피하는 수만 있다
            GameState s = Fen.Load("k7/8/8/8/8/8/8/R5K1 b - - 0 1");
            SearchResult r = Think(s, NoBlunder);
            Assert.IsTrue(TestUtil.Legal(s).Contains(r.Chosen));
            Assert.AreEqual(1, r.Chosen.To.X, "king leaves the a-file");
        }

        [Test]
        public void SearchDoesNotTouchInput()
        {
            GameState s = BattleSetup.Create(BattleDefs.PawnHorde, new RunState(3));
            GameState before = s.Clone();
            Think(s, AiPersonality.PawnHorde, 300);
            Assert.AreEqual(before.Hash, s.Hash);
            for (int i = 0; i < 64; i++)
            {
                Assert.AreEqual(before.Cells[i].Kind, s.Cells[i].Kind);
                Assert.AreEqual(before.Objs[i].Kind, s.Objs[i].Kind);
            }
        }

        [Test]
        public void ZeroBudget_StillReturnsLegalMove()
        {
            GameState s = Fen.Load(Fen.Start);
            SearchResult r = Think(s, NoBlunder, 0);
            Assert.IsTrue(TestUtil.Legal(s).Contains(r.Chosen));
        }

        [Test]
        public void BudgetIsRespected()
        {
            GameState s = BattleSetup.Create(BattleDefs.PawnHorde, new RunState(3));
            var watch = Stopwatch.StartNew();
            SearchResult r = Think(s, NoBlunder, 1000);
            watch.Stop();
            TestContext.WriteLine($"depth {r.CompletedDepth}, {watch.ElapsedMilliseconds} ms, status {r.Status}");
            Assert.Less(watch.ElapsedMilliseconds, 1500);
            Assert.GreaterOrEqual(r.CompletedDepth, 1);
        }

        [Test]
        public void CancelledToken_Throws()
        {
            GameState s = Fen.Load(Fen.Start);
            var cts = new CancellationTokenSource();
            cts.Cancel();
            Assert.Throws<OperationCanceledException>(() => Think(s, NoBlunder, 1000, cts.Token));
        }

        [Test]
        public void Blunder_PicksSecondBest()
        {
            var always = new AiPersonality("test", 0, 0, 0, 100, 1.0);
            GameState s = Fen.Load("6k1/5ppp/8/8/8/8/5PPP/R5K1 w - - 0 1");
            SearchResult r = Think(s, always, 300);
            Assert.IsTrue(r.HasSecond);
            Assert.AreEqual(r.Second, r.Chosen);
            Assert.AreNotEqual(r.Best, r.Chosen);

            SearchResult never = Think(s, NoBlunder, 300);
            Assert.AreEqual(never.Best, never.Chosen);
        }

        [Test]
        public void Search_KingCaptureBeatsFiftyMoveLikeOutcome()
        {
            // 흑이 둔 뒤 50수 시계가 100이 되고, 폭탄이 사라지며 e줄이 열린다.
            // 킹을 e줄에 두면 백이 잡아 이긴다 (무승부 규칙보다 먼저) — 흑은 킹을 e줄에서 빼야 한다.
            GameState s = Fen.Load("1n2k3/8/8/8/8/8/8/K3R3 b - - 99 1");
            TestUtil.PutBomb(s, "e4", 1);
            SearchResult r = Think(s, NoBlunder);

            var next = new GameState();
            Assert.AreEqual(StepResult.Continue, Transition.Apply(s, r.Chosen, next));
            foreach (Move m in TestUtil.Legal(next))
                Assert.AreEqual(0, (int)(m.Flags & MoveFlags.KingCapture), $"{r.Chosen} lets white take the king");
        }

        [Test]
        public void MoveList_GrowsPast256()
        {
            var list = new MoveList();
            for (int i = 0; i < 300; i++)
                list.Add(new Move(Sq.FromIndex(i % 64), Sq.FromIndex((i + 1) % 64), MoveFlags.None));
            Assert.AreEqual(300, list.Count);
            Assert.AreEqual(Sq.FromIndex(299 % 64), list[299].From);
        }

        [Test]
        public void BlackAvoidsLosingQueenToBomb()
        {
            // 흑 퀸이 이번 턴 끝에 터질 폭탄 옆에 있다
            GameState s = Fen.Load("4k3/8/8/3q4/8/8/8/4K3 b - - 0 1");
            TestUtil.PutBomb(s, "d4", 1);
            SearchResult r = Think(s, NoBlunder);
            var next = new GameState();
            Assert.AreEqual(StepResult.Continue, Transition.Apply(s, r.Chosen, next));
            bool queenAlive = false;
            for (int i = 0; i < 64; i++)
            {
                if (next.Cells[i].Kind == PieceKind.Queen && next.Cells[i].Side == Side.Black)
                    queenAlive = true;
            }

            Assert.IsTrue(queenAlive, $"queen survives the explosion ({r.Chosen})");
        }
    }
}

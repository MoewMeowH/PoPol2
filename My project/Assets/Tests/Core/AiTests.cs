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

        // ---- 1막 성격 · 킹 거리 항 ----

        private static readonly AiPersonality[] NewPersonalities =
        {
            AiPersonality.Cavalry, AiPersonality.Fortress, AiPersonality.Assassins, AiPersonality.EliteHorde
        };

        private static AiPersonality KingTerms(int attack, int defense) =>
            new AiPersonality("king_terms", 0, 0, 0, 100, 0.0, attack, defense);

        // 백 관점 기대값: 폰 · 킹 아닌 말마다 (7 - 상대 킹 거리) × attack + (7 - 내 킹 거리) × defense
        private static int ExpectedKingTerms(GameState s, int attack, int defense)
        {
            int wk = s.FindKing(Side.White), bk = s.FindKing(Side.Black), sum = 0;
            for (int i = 0; i < 64; i++)
            {
                Piece p = s.Cells[i];
                if (p.IsEmpty || p.Kind == PieceKind.Pawn || p.Kind == PieceKind.King)
                    continue;
                bool white = p.Side == Side.White;
                int enemy = white ? bk : wk, own = white ? wk : bk;
                int v = 0;
                if (enemy >= 0)
                    v += (7 - Dist(i, enemy)) * attack;
                if (own >= 0)
                    v += (7 - Dist(i, own)) * defense;
                sum += white ? v : -v;
            }

            return s.ToMove == Side.White ? sum : -sum;
        }

        private static int Dist(int a, int b) => Math.Max(Math.Abs((a & 7) - (b & 7)), Math.Abs((a >> 3) - (b >> 3)));

        [TestCase("r3k3/8/2n5/8/8/5N2/8/R3K3 w - - 0 1")]
        [TestCase("4k3/3q4/8/1b6/8/8/2Q5/4K2R b - - 0 1")]
        [TestCase("8/8/3k4/8/8/2N1n3/8/4K3 w - - 0 1")]
        public void KingTerms_MatchFormula_Separately(string fen)
        {
            GameState s = Fen.Load(fen);
            int baseline = Evaluator.Evaluate(s, KingTerms(0, 0));
            Assert.AreEqual(ExpectedKingTerms(s, 5, 0), Evaluator.Evaluate(s, KingTerms(5, 0)) - baseline, "attack only");
            Assert.AreEqual(ExpectedKingTerms(s, 0, 3), Evaluator.Evaluate(s, KingTerms(0, 3)) - baseline, "defense only");
            Assert.AreEqual(ExpectedKingTerms(s, 5, 3), Evaluator.Evaluate(s, KingTerms(5, 3)) - baseline, "both");
        }

        [Test]
        public void KingTerms_AttackAndDefense_AreDifferentStatistics()
        {
            // 백 나이트가 자기 킹 곁 · 흑 킹에서 멀리: 방어 항만 크다
            GameState s = Fen.Load("7k/8/8/8/8/8/8/KN6 w - - 0 1");
            int baseline = Evaluator.Evaluate(s, KingTerms(0, 0));
            int attack = Evaluator.Evaluate(s, KingTerms(4, 0)) - baseline;
            int defense = Evaluator.Evaluate(s, KingTerms(0, 4)) - baseline;
            Assert.AreEqual((7 - 7) * 4, attack);
            Assert.AreEqual((7 - 1) * 4, defense);
        }

        [Test]
        public void KingTerms_ColorSymmetric()
        {
            // 같은 배치를 색 · 위아래로 뒤집고 차례도 바꾸면 차례 쪽 점수가 같다
            GameState a = Fen.Load("4k3/8/2n5/8/8/5B2/8/R3K3 w - - 0 1");
            GameState b = Fen.Load("r3k3/8/5b2/8/8/2N5/8/4K3 b - - 0 1");
            foreach (AiPersonality p in NewPersonalities)
                Assert.AreEqual(Evaluator.Evaluate(a, p), Evaluator.Evaluate(b, p), p.Id);
        }

        [Test]
        public void KingTerms_MissingKing_SkipsOnlyThatKing()
        {
            GameState s = Fen.Load("8/8/8/8/8/8/8/KN6 w - - 0 1");
            int baseline = Evaluator.Evaluate(s, KingTerms(0, 0));
            Assert.AreEqual(0, Evaluator.Evaluate(s, KingTerms(4, 0)) - baseline, "no black king → no attack term");
            Assert.AreEqual(6 * 4, Evaluator.Evaluate(s, KingTerms(0, 4)) - baseline);
        }

        [Test]
        public void NewPersonalities_BlackReturnsLegalMove()
        {
            BattleDef[] defs = { BattleDefs.Cavalry, BattleDefs.Fortress, BattleDefs.Assassins, BattleDefs.EliteHorde };
            for (int i = 0; i < defs.Length; i++)
            {
                GameState s = TestUtil.Play(BattleSetup.Create(defs[i], new RunState(3)), "e2", "e4");
                SearchResult r = Think(s, defs[i].Ai, 300);
                Assert.IsTrue(TestUtil.Legal(s).Contains(r.Chosen), defs[i].Id);
                Assert.GreaterOrEqual(r.CompletedDepth, 1, defs[i].Id);
            }
        }

        // 교체가 쌓인 뒤 열린 판: 예산 안에 끝나는지와 깊이 · 메인 스레드 합법 수 생성 시간을 기록한다 (기기별 기준은 미정)
        [Test]
        public void LateGame_SwappedRoster_BudgetAndDepth()
        {
            var run = new RunState(3);
            for (int i = 0; i < 16; i++)
            {
                RosterEntry e = run.Roster[i];
                if (e.Kind == PieceKind.Knight || e.Kind == PieceKind.Bishop)
                    run.Roster[i] = new RosterEntry(e.Id, PieceKind.Nightrider, e.Start);
                else if (e.Kind == PieceKind.Pawn && e.Id % 2 == 0)
                    run.Roster[i] = new RosterEntry(e.Id, PieceKind.Wazir, e.Start);
            }

            run.Upgrades = run.Upgrades.With(UpgradeId.PawnCharge).With(UpgradeId.Alekhine);

            BattleDef[] defs = { BattleDefs.Cavalry, BattleDefs.Assassins, BattleDefs.EliteHorde.WithStartBomb(BattleDefs.PowderKegBomb) };
            foreach (BattleDef def in defs)
            {
                // 정해진 규칙으로 11수를 두어 판을 연다 (합법 수 목록에서 (ply × 7) 번째) — 적(흑) 차례에서 잰다
                GameState s = BattleSetup.Create(def, run);
                var next = new GameState();
                for (int ply = 0; ply < 11; ply++)
                {
                    var legal = TestUtil.Legal(s);
                    Assert.Greater(legal.Count, 0, $"{def.Id} ply {ply}");
                    Assert.AreEqual(StepResult.Continue, Transition.Apply(s, legal[(ply * 7) % legal.Count], next), $"{def.Id} ply {ply}");
                    s = next.Clone();
                }

                Assert.AreEqual(Side.Black, s.ToMove, def.Id);
                Assert.Greater(TestUtil.Legal(s).Count, 0, def.Id);

                var pseudo = new MoveList();
                var moves = new MoveList();
                var scratch = new GameState();
                var gen = Stopwatch.StartNew();
                for (int k = 0; k < 100; k++)
                    MoveGen.GenerateLegal(s, scratch, pseudo, moves);
                gen.Stop();

                var watch = Stopwatch.StartNew();
                SearchResult r = Think(s, def.Ai, 1000);
                watch.Stop();
                TestContext.WriteLine($"{def.Id}: depth {r.CompletedDepth}, search {watch.ElapsedMilliseconds} ms, status {r.Status}, " +
                    $"legal {moves.Count}, movegen {gen.Elapsed.TotalMilliseconds / 100:F3} ms");
                Assert.Less(watch.ElapsedMilliseconds, 1500, def.Id);
                Assert.GreaterOrEqual(r.CompletedDepth, 1, def.Id);
            }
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

using NUnit.Framework;

namespace ChessRogue.Core.Tests
{
    public class RuleTests
    {
        // ---- 돌진 ----

        [Test]
        public void Charge_CapturesEnemyDirectlyAhead()
        {
            GameState s = Fen.Load("4k3/8/8/8/3p4/3P4/8/4K3 w - - 0 1");
            Assert.IsFalse(TestUtil.Has(s, "d3", "d4"));

            TestUtil.Give(s, Side.White, UpgradeId.PawnCharge);
            Assert.IsTrue(TestUtil.Has(s, "d3", "d4"));
            Assert.IsTrue(TestUtil.Find(s, "d3", "d4").IsCapture);
        }

        [Test]
        public void Charge_NotOnDoubleStep()
        {
            GameState s = Fen.Load("4k3/8/8/8/3p4/8/3P4/4K3 w - - 0 1");
            TestUtil.Give(s, Side.White, UpgradeId.PawnCharge);
            var moves = TestUtil.From(s, "d2");
            Assert.AreEqual(1, moves.Count);
            Assert.AreEqual(Sq.Parse("d3"), moves[0].To);
        }

        [Test]
        public void Charge_CaptureOnLastRankPromotes()
        {
            GameState s = Fen.Load("3r3k/3P4/8/8/8/8/8/4K3 w - - 0 1");
            TestUtil.Give(s, Side.White, UpgradeId.PawnCharge);
            GameState next = TestUtil.Play(s, "d7", "d8");
            Assert.AreEqual(PieceKind.Queen, next.At(Sq.Parse("d8")).Kind);
        }

        [Test]
        public void Charge_KeepsDiagonalCapture()
        {
            GameState s = Fen.Load("4k3/8/8/8/2p5/3P4/8/4K3 w - - 0 1");
            TestUtil.Give(s, Side.White, UpgradeId.PawnCharge);
            Assert.IsTrue(TestUtil.Has(s, "d3", "c4"));
        }

        // ---- 알레킨 ----

        private static GameState AlekhineBoard(string blackPieces)
        {
            // 백: 퀸 a1, 룩 a2 · a3 (퀸이 뒤), 킹 h1. 흑 킹 h8.
            GameState s = Fen.Load(blackPieces);
            s.Cells[Sq.Parse("a1").Index] = new Piece(PieceKind.Queen, Side.White, true);
            s.Cells[Sq.Parse("a2").Index] = new Piece(PieceKind.Rook, Side.White, true);
            s.Cells[Sq.Parse("a3").Index] = new Piece(PieceKind.Rook, Side.White, true);
            TestUtil.Give(s, Side.White, UpgradeId.Alekhine);
            return s;
        }

        [Test]
        public void Alekhine_PiercesFileAndStopsOnLastEnemy()
        {
            GameState s = AlekhineBoard("7k/n7/8/b7/8/8/8/7K w - - 0 1");
            var moves = TestUtil.From(s, "a3");
            Assert.IsTrue(moves.Exists(m => m.To == Sq.Parse("a4") && !m.IsCapture));
            Assert.IsFalse(moves.Exists(m => m.To == Sq.Parse("a5")), "must not stop on a middle enemy");
            Assert.IsFalse(moves.Exists(m => m.To == Sq.Parse("a6")), "must not stop between enemies");

            Move pierce = moves.Find(m => m.To == Sq.Parse("a7"));
            Assert.IsTrue((pierce.Flags & MoveFlags.Pierce) != 0);

            var next = new GameState();
            Assert.AreEqual(StepResult.Continue, Transition.Apply(s, pierce, next));
            Assert.IsTrue(next.At(Sq.Parse("a5")).IsEmpty);
            Assert.AreEqual(PieceKind.Rook, next.At(Sq.Parse("a7")).Kind);
        }

        [Test]
        public void Alekhine_OnlyVertical()
        {
            GameState s = AlekhineBoard("7k/8/8/8/8/2n1b3/8/7K w - - 0 1");
            var moves = TestUtil.From(s, "a3");
            Assert.IsTrue(moves.Exists(m => m.To == Sq.Parse("c3") && m.IsCapture));
            Assert.IsFalse(moves.Exists(m => m.To == Sq.Parse("e3")));
        }

        [Test]
        public void Alekhine_WithoutUpgradeStopsOnFirstEnemy()
        {
            GameState s = Fen.Load("7k/n7/8/b7/8/R7/R7/Q6K w - - 0 1");
            var moves = TestUtil.From(s, "a3");
            Assert.IsTrue(moves.Exists(m => m.To == Sq.Parse("a5")));
            Assert.IsFalse(moves.Exists(m => m.To == Sq.Parse("a7")));
        }

        [Test]
        public void Alekhine_QueenMustBeBehind()
        {
            GameState s = Fen.Load("7k/n7/8/b7/Q7/R7/R7/7K w - - 0 1");
            TestUtil.Give(s, Side.White, UpgradeId.Alekhine);
            Assert.IsFalse(Alekhine.IsMember(s, Sq.Parse("a3").Index));
        }

        [Test]
        public void Alekhine_WazirCountsAsRookFamily()
        {
            GameState s = Fen.Load("7k/8/8/8/8/R7/W7/Q6K w - - 0 1");
            TestUtil.Give(s, Side.White, UpgradeId.Alekhine);
            Assert.IsTrue(Alekhine.IsMember(s, Sq.Parse("a3").Index));
        }

        [Test]
        public void Alekhine_PierceGivesCheckThroughPieces()
        {
            GameState s = AlekhineBoard("k7/8/b7/8/8/8/8/7K b - - 0 1");
            Assert.IsTrue(Attacks.InCheck(s, Side.Black));
            // 비숍 a6은 킹을 지켜 주지 못하므로, 킹이 a줄을 벗어나는 수만 합법
            foreach (Move m in TestUtil.Legal(s))
                Assert.AreNotEqual(0, m.To.X, $"{m} leaves king on the a-file");
        }

        // ---- 폭탄 밀기 ----

        [Test]
        public void Push_PawnDiagonal_UserExample()
        {
            // b1의 폰이 c2의 폭탄을 공격하면 폭탄은 d3으로
            GameState s = Fen.Load("4k3/8/8/8/8/8/8/1P2K3 w - - 0 1");
            TestUtil.PutBomb(s, "c2", 3);
            GameState next = TestUtil.Play(s, "b1", "c2");
            Assert.AreEqual(ObjKind.None, next.Objs[Sq.Parse("c2").Index].Kind);
            Assert.AreEqual(ObjKind.Bomb, next.Objs[Sq.Parse("d3").Index].Kind);
            Assert.AreEqual(PieceKind.Pawn, next.At(Sq.Parse("b1")).Kind, "pawn stays");
        }

        [Test]
        public void Push_PawnCannotPushForwardWithoutCharge()
        {
            GameState s = Fen.Load("4k3/8/8/8/8/8/3P4/4K3 w - - 0 1");
            TestUtil.PutBomb(s, "d3", 3);
            Assert.AreEqual(0, TestUtil.From(s, "d2").Count);

            TestUtil.Give(s, Side.White, UpgradeId.PawnCharge);
            Assert.IsTrue(TestUtil.Has(s, "d2", "d3"));
        }

        [Test]
        public void Push_KnightPushesDiagonally()
        {
            GameState s = Fen.Load("4k3/8/8/8/8/8/8/1N2K3 w - - 0 1");
            TestUtil.PutBomb(s, "c3", 3);
            GameState next = TestUtil.Play(s, "b1", "c3");
            Assert.AreEqual(ObjKind.Bomb, next.Objs[Sq.Parse("d4").Index].Kind);
        }

        [Test]
        public void Push_RiderFromDistance_AndBlocked()
        {
            GameState s = Fen.Load("4k3/8/8/8/8/8/8/R3K3 w - - 0 1");
            TestUtil.PutBomb(s, "a4", 3);
            Assert.IsTrue(TestUtil.Has(s, "a1", "a4"));
            Assert.IsFalse(TestUtil.Has(s, "a1", "a5"), "bomb blocks the ray");

            s.Cells[Sq.Parse("a5").Index] = new Piece(PieceKind.Pawn, Side.Black, true);
            s.RecomputeHash();
            Assert.IsFalse(TestUtil.Has(s, "a1", "a4"), "destination occupied");
        }

        [Test]
        public void Push_DoesNotResetHalfmoveClock()
        {
            GameState s = Fen.Load("4k3/8/8/8/8/8/8/1P2K3 w - - 7 1");
            TestUtil.PutBomb(s, "c2", 3);
            GameState next = TestUtil.Play(s, "b1", "c2");
            Assert.AreEqual(8, next.HalfmoveClock);
        }

        // ---- 성벽 ----

        [Test]
        public void Wall_BlocksRidersButNotLeapers()
        {
            GameState s = Fen.Load("4k3/8/8/8/8/8/8/R1N1K3 w - - 0 1");
            TestUtil.PutWall(s, "a3");
            TestUtil.PutWall(s, "b3");
            Assert.IsTrue(TestUtil.Has(s, "a1", "a2"));
            Assert.IsFalse(TestUtil.Has(s, "a1", "a3"));
            Assert.IsFalse(TestUtil.Has(s, "a1", "a4"));
            Assert.IsTrue(TestUtil.Has(s, "c1", "a2"));
            Assert.IsFalse(TestUtil.Has(s, "c1", "b3"), "cannot land on a wall");
        }

        [Test]
        public void Wall_BlocksCastlingPath()
        {
            GameState s = Fen.Load("4k3/8/8/8/8/8/8/4K2R w K - 0 1");
            Assert.IsTrue(TestUtil.Has(s, "e1", "g1"));
            TestUtil.PutWall(s, "f1");
            Assert.IsFalse(TestUtil.Has(s, "e1", "g1"));
        }

        // ---- 요정 말 ----

        [Test]
        public void Nightrider_RepeatsKnightJumps()
        {
            GameState s = Fen.Load("4k3/8/8/8/8/8/8/H3K3 w - - 0 1");
            Assert.IsTrue(TestUtil.Has(s, "a1", "b3"));
            Assert.IsTrue(TestUtil.Has(s, "a1", "c5"));
            Assert.IsTrue(TestUtil.Has(s, "a1", "d7"));

            s.Cells[Sq.Parse("b3").Index] = new Piece(PieceKind.Pawn, Side.White, true);
            s.RecomputeHash();
            Assert.IsFalse(TestUtil.Has(s, "a1", "c5"), "blocked by own piece on b3");
        }

        [Test]
        public void Wazir_StepsOrthogonally()
        {
            GameState s = Fen.Load("4k3/8/8/8/3W4/8/8/4K3 w - - 0 1");
            Assert.AreEqual(4, TestUtil.From(s, "d4").Count);
        }

        // ---- 복사 독립 ----

        [Test]
        public void Apply_DoesNotTouchSource()
        {
            GameState s = Fen.Load(Fen.Start);
            GameState before = s.Clone();
            var next = new GameState();
            foreach (Move m in TestUtil.Legal(s))
                Transition.Apply(s, m, next);

            Assert.AreEqual(before.Hash, s.Hash);
            for (int i = 0; i < 64; i++)
                Assert.AreEqual(before.Cells[i].Kind, s.Cells[i].Kind);
        }
    }
}

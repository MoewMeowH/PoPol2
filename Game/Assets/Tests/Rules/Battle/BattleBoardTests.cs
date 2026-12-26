using System.Linq;
using ChessRogue.Rules.Battle;
using NUnit.Framework;
using static ChessRogue.Rules.Battle.PieceKind;
using static ChessRogue.Rules.Tests.Battle.BattleTestKit;

namespace ChessRogue.Rules.Tests.Battle
{
    public class BattleBoardTests
    {
        // 첫 말이 갈 수 있는 칸을 "xy" 꼴로 차례대로
        static string Moves(params UnitSetup[] units)
        {
            var board = Board(units);
            return string.Join(" ", board.GetMoves(board.Units[0]).Select(c => $"{c.X}{c.Y}").OrderBy(s => s));
        }

        static readonly UnitSetup FarEnemy = Enemy(Pawn, 7, 6);

        [TestCase(Knight, "21 23 30 34 50 54 61 63")]
        [TestCase(Bishop, "06 15 20 24 31 33 51 53 60 64 75")]
        [TestCase(Rook, "02 12 22 32 40 41 43 44 45 46 47 52 62 72")]
        [TestCase(King, "31 32 33 41 43 51 52 53")]
        public void CenterMoves(PieceKind kind, string expected) =>
            Assert.AreEqual(expected, Moves(Player(kind, 4, 2), Enemy(Pawn, 0, 5)));

        [Test]
        public void QueenMoves_AreRookAndBishopMovesTogether()
        {
            var enemy = Enemy(Pawn, 0, 5);
            var rook = Moves(Player(Rook, 4, 2), enemy).Split(' ');
            var bishop = Moves(Player(Bishop, 4, 2), enemy).Split(' ');
            Assert.AreEqual(string.Join(" ", rook.Concat(bishop).OrderBy(s => s)), Moves(Player(Queen, 4, 2), enemy));
        }

        [TestCase(Knight, "12 21")]
        [TestCase(Bishop, "11 22 33 44 55 66 77")]
        [TestCase(Rook, "01 02 03 04 05 06 07 10 20 30 40 50 60 70")]
        [TestCase(Queen, "01 02 03 04 05 06 07 10 11 20 22 30 33 40 44 50 55 60 66 70 77")]
        [TestCase(King, "01 10 11")]
        public void CornerMoves(PieceKind kind, string expected) =>
            Assert.AreEqual(expected, Moves(Player(kind, 0, 0), FarEnemy));

        [Test]
        public void Rides_StopBeforeAllyAndOnEnemy() =>
            Assert.AreEqual("01 02 10", Moves(Player(Rook, 0, 0), Player(Pawn, 2, 0), Enemy(Pawn, 0, 2)));

        [Test]
        public void Knight_JumpsOverPieces_ButNotOntoAlly() =>
            Assert.AreEqual("12", Moves(
                Player(Knight, 0, 0), Player(Pawn, 0, 1), Player(Pawn, 1, 1), Player(Pawn, 1, 0), Player(Rook, 2, 1), FarEnemy));

        [Test]
        public void King_CanStepOntoAttackedCell() =>
            Assert.That(Moves(Player(King, 0, 0), Enemy(Rook, 1, 7)), Does.Contain("10"));

        [Test]
        public void Pawn_AdvancesOneOrTwo_TowardEnemySide()
        {
            Assert.AreEqual("32 33", Moves(Player(Pawn, 3, 1), FarEnemy));
            Assert.AreEqual("34 35", Moves(Enemy(Pawn, 3, 6), Player(Pawn, 7, 1)));
        }

        [Test]
        public void Pawn_IsBlockedByAnyPieceAhead()
        {
            Assert.AreEqual("", Moves(Player(Pawn, 3, 1), Enemy(Pawn, 3, 2)));
            Assert.AreEqual("32", Moves(Player(Pawn, 3, 1), Player(Rook, 3, 3), FarEnemy));
        }

        [Test]
        public void Pawn_CapturesOnlyDiagonally() =>
            Assert.AreEqual("22 32 33", Moves(Player(Pawn, 3, 1), Enemy(Pawn, 2, 2), Player(Pawn, 4, 2)));

        [Test]
        public void GetsKingShield_OnlyForUnshieldedAlliesAroundKing()
        {
            var board = Board(
                Player(King, 3, 0), Player(Pawn, 2, 1), Player(Pawn, 4, 1, shield: true), Player(Rook, 5, 0),
                Enemy(Pawn, 3, 1), Enemy(Pawn, 7, 6));
            CollectionAssert.AreEqual(new[] { 1 }, board.Units.Where(board.GetsKingShield).Select(u => u.Id));
        }

        [Test]
        public void IsLosingAt_ComparesAttackersAndGuards()
        {
            var rook = Player(Rook, 0, 0);
            var target = new Cell(0, 3);
            bool IsLosing(params UnitSetup[] others)
            {
                var board = Board(new[] { rook }.Concat(others).ToArray());
                return board.IsLosingAt(board.Units[0], target);
            }

            Assert.IsFalse(IsLosing(Enemy(Rook, 5, 5)), "노리는 적이 없음");
            Assert.IsTrue(IsLosing(Enemy(Rook, 7, 3)), "지키는 아군이 없음");
            Assert.IsFalse(IsLosing(Enemy(Rook, 7, 3), Player(Pawn, 1, 2)), "지켜지고 같은 값");
            Assert.IsTrue(IsLosing(Enemy(Rook, 7, 3), Enemy(Pawn, 1, 4), Player(Pawn, 1, 2)), "지켜져도 더 싼 적이 노림");
        }

        [Test]
        public void IsLosingAt_IsFalseWithShield_AndIgnoresCapturedPiece()
        {
            var board = Board(Player(Rook, 0, 0, shield: true), Enemy(Rook, 7, 3));
            Assert.IsFalse(board.IsLosingAt(board.Units[0], new Cell(0, 3)));

            board = Board(Player(Rook, 0, 0), Enemy(Pawn, 0, 3));
            Assert.IsFalse(board.IsLosingAt(board.Units[0], new Cell(0, 3)));
        }

        [Test]
        public void IsLosingAt_CountsPromotingPawnAsQueen()
        {
            var board = Board(Player(Pawn, 0, 6), Player(Rook, 0, 0), Enemy(Knight, 2, 6));
            Assert.IsTrue(board.IsLosingAt(board.Units[0], new Cell(0, 7)), "나이트가 퀸보다 싸다");

            board = Board(Player(Pawn, 0, 6), Player(Rook, 0, 0), Enemy(Queen, 7, 7));
            Assert.IsFalse(board.IsLosingAt(board.Units[0], new Cell(0, 7)), "지켜지고 같은 값");
        }

        [Test]
        public void IsThreatenedAt_LooksAtTheBoardAfterTheMove()
        {
            bool IsThreatened(UnitSetup mover, Cell destination, params UnitSetup[] others)
            {
                var board = Board(new[] { mover }.Concat(others).ToArray());
                bool result = board.IsThreatenedAt(board.Units[0], destination);
                Assert.AreSame(board.Units[0], board[mover.Cell], "물어본 뒤 말이 제자리에 있다");
                Assert.AreSame(board.Units.Skip(1).FirstOrDefault(u => u.Cell == destination), board[destination], "물어본 뒤 도착 칸이 그대로다");
                return result;
            }

            var rook = Player(Rook, 0, 0);
            var target = new Cell(0, 3);
            Assert.IsTrue(IsThreatened(rook, target, Enemy(Rook, 7, 3)), "그냥 노림");
            Assert.IsTrue(IsThreatened(Player(Rook, 3, 3), new Cell(0, 3), Enemy(Rook, 7, 3)), "옮길 말이 길을 막고 있었음");
            Assert.IsFalse(IsThreatened(rook, target, Enemy(Rook, 7, 3), Player(Pawn, 4, 3)), "아군이 길을 막아 줌");
            Assert.IsFalse(IsThreatened(rook, target, Enemy(Rook, 7, 4), Player(Rook, 5, 3)), "아무도 안 노림");
            Assert.IsTrue(IsThreatened(rook, target, Enemy(Rook, 7, 3), Player(Pawn, 1, 2)), "지켜 주는 아군이 있어도 잡힐 수는 있음");
            Assert.IsFalse(IsThreatened(rook, target, Enemy(Rook, 0, 3)), "그 칸의 적은 잡힌 것으로 봄");
            Assert.IsTrue(IsThreatened(rook, target, Enemy(Pawn, 0, 3), Enemy(Pawn, 1, 4)), "폰은 대각선 앞을 노림");
            Assert.IsFalse(IsThreatened(rook, target, Enemy(Pawn, 0, 4)), "폰은 바로 앞을 노리지 않음");
        }

        [Test]
        public void ActionsToCapture_CountsActionsAroundBlockers()
        {
            var board = Board(Player(Rook, 0, 0), Player(Bishop, 0, 1), Enemy(Pawn, 5, 5), Player(Pawn, 7, 1));
            Assert.AreEqual(2, board.ActionsToCapture(board.Units[0], new Cell(0, 0)));
            Assert.AreEqual(1, board.ActionsToCapture(board.Units[0], new Cell(5, 0)));
            Assert.AreEqual(BattleBoard.Unreachable, board.ActionsToCapture(board.Units[1], new Cell(0, 1)), "다른 색 칸의 비숍");
            Assert.AreEqual(8, board.ActionsToCapture(board.Units[3], new Cell(7, 1)), "승급까지 6번 + 2번");
        }
    }
}

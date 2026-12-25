using ChessRogue.Rules.Battle;
using NUnit.Framework;
using static ChessRogue.Rules.Battle.PieceKind;
using static ChessRogue.Rules.Battle.Stance;
using static ChessRogue.Rules.Tests.Battle.BattleTestKit;

namespace ChessRogue.Rules.Tests.Battle
{
    public class UnitBrainTests
    {
        const string Hold = "hold";

        // 첫 말이 고른 칸 ("xy") 또는 Hold
        static string Choose(params UnitSetup[] units) => Choose(false, units);
        static string ChooseAllOut(params UnitSetup[] units) => Choose(true, units);

        static string Choose(bool isAllOut, UnitSetup[] units)
        {
            var board = Board(units);
            var cell = UnitBrain.Decide(board, board.Units[0], isAllOut);
            return cell.HasValue ? $"{cell.Value.X}{cell.Value.Y}" : Hold;
        }

        // ---- 잡을 상대 고르기 (공통)

        [Test]
        public void Capture_PrefersUnshieldedOverValuable() =>
            Assert.AreEqual("30", Choose(Player(Rook, 0, 0, Assault), Enemy(Queen, 0, 3, shield: true), Enemy(Pawn, 3, 0)));

        [Test]
        public void Capture_PrefersValuable() =>
            Assert.AreEqual("03", Choose(Player(Rook, 0, 0, Assault), Enemy(Queen, 0, 3), Enemy(Pawn, 3, 0)));

        [Test]
        public void Capture_PrefersSafeCell_WhenValuesAreEqual() =>
            Assert.AreEqual("03", Choose(
                Player(Rook, 0, 0, Assault), Enemy(Knight, 0, 3), Enemy(Knight, 3, 0), Enemy(Pawn, 4, 1)));

        [Test]
        public void Tie_IsBrokenFromOwnSide()
        {
            Assert.AreEqual("31", Choose(Player(Rook, 3, 3, Assault), Enemy(Knight, 3, 1), Enemy(Knight, 3, 5)));
            Assert.AreEqual("35", Choose(Enemy(Rook, 3, 3, Assault), Player(Knight, 3, 1), Player(Knight, 3, 5)));
        }

        // ---- 돌격

        [Test]
        public void Assault_CapturesEvenAtLoss() =>
            Assert.AreEqual("03", Choose(Player(Queen, 0, 0, Assault), Enemy(Pawn, 0, 3), Enemy(Rook, 7, 3)));

        [Test]
        public void Assault_AdvancesWhereFewerActionsAreNeeded() =>
            Assert.AreEqual("50", Choose(Player(Rook, 0, 0, Assault), Enemy(Pawn, 5, 5)));

        [Test]
        public void Assault_DoesNotAdvanceIntoLoss_UnlessAllOut()
        {
            var units = new[] { Player(Rook, 0, 0, Assault), Enemy(Rook, 5, 5) };
            Assert.AreEqual(Hold, Choose(units));
            Assert.AreEqual("50", ChooseAllOut(units));
        }

        [Test]
        public void Assault_ClosesDistance_WhenActionsAreEqual() =>
            Assert.AreEqual("44", Choose(Player(Bishop, 0, 0, Assault), Enemy(Pawn, 4, 5)));

        [Test]
        public void Assault_LeavesLosingCell_EvenIfNotCloser()
        {
            var bishop = Player(Bishop, 3, 3, Assault);
            Assert.AreEqual(Hold, Choose(bishop, Enemy(Pawn, 3, 4)));
            Assert.AreEqual("11", Choose(bishop, Enemy(Pawn, 3, 4), Enemy(Knight, 1, 2)), "거리는 그대로 1");
        }

        [Test]
        public void Assault_StaysOnLosingCell_WhenNoSafeCellExists()
        {
            var units = new[] { Player(King, 0, 0, Assault), Enemy(Rook, 0, 7), Enemy(Rook, 1, 7) };
            Assert.AreEqual(Hold, Choose(units));
            Assert.AreEqual("01", ChooseAllOut(units));
        }

        [Test]
        public void AssaultPawn_AdvancesWheneverSafe()
        {
            Assert.AreEqual("34", Choose(Player(Pawn, 3, 3, Assault), Player(Rook, 3, 6), Enemy(Pawn, 3, 1)));
            Assert.AreEqual(Hold, Choose(Player(Pawn, 3, 1, Assault), Enemy(Pawn, 2, 3), Enemy(Rook, 7, 3)));
        }

        // ---- 수비

        [Test]
        public void Guard_CapturesWhenSafe() =>
            Assert.AreEqual("03", Choose(Player(Rook, 0, 0, Guard), Enemy(Pawn, 0, 3)));

        [Test]
        public void Guard_CapturesAtLoss_OnlyWhenTargetIsWorthIt()
        {
            Assert.AreEqual("03", Choose(Player(Rook, 0, 0, Guard), Enemy(Rook, 0, 3), Enemy(Pawn, 1, 4)));
            Assert.AreEqual(Hold, Choose(Player(Rook, 0, 0, Guard), Enemy(Pawn, 0, 3), Enemy(Pawn, 1, 4)));
        }

        [Test]
        public void ShieldBreak_IsJudgedByCurrentCell()
        {
            Assert.AreEqual("03", Choose(
                Player(Rook, 0, 0, Guard), Enemy(Pawn, 0, 3, shield: true), Enemy(Pawn, 1, 4)), "상대 칸만 위험함");
            Assert.AreEqual("20", Choose(
                Player(Rook, 3, 0, Guard), Enemy(Pawn, 3, 5, shield: true), Enemy(Bishop, 0, 3)), "지금 자리가 위험함");
        }

        [Test]
        public void Guard_LeavesLosingCell_OtherwiseHolds()
        {
            Assert.AreEqual("20", Choose(Player(Rook, 3, 0, Guard), Enemy(Bishop, 0, 3)));
            Assert.AreEqual(Hold, Choose(Player(Rook, 3, 0, Guard), Enemy(Bishop, 0, 4)));
        }

        [Test]
        public void Guard_ReturnsTowardHome_NotToNearestCell()
        {
            // 룩이 (0, 5)의 폰을 잡고 보호막이 깨지면, 가까운 칸이 아니라 처음 자리로 돌아간다.
            var result = Run(1, Player(Rook, 0, 0, Guard, shield: true), Enemy(Pawn, 0, 5), Enemy(Bishop, 2, 7));
            StringAssert.Contains("ShieldBroken 2 0", Describe(result));
            StringAssert.Contains("Moved 0 (0, 5) (0, 0)", Describe(result));
        }

        // ---- 호위

        [Test]
        public void Escort_CapturesKingHunterFirst_EvenAtLoss()
        {
            UnitSetup[] Units(Stance stance) => new[]
            {
                Player(Rook, 3, 0, stance), Player(King, 0, 0),
                Enemy(Bishop, 3, 3), Enemy(Pawn, 4, 4), Enemy(Queen, 7, 0),
            };
            Assert.AreEqual("33", Choose(Units(Escort)));
            Assert.AreEqual("70", Choose(Units(Guard)), "수비라면 더 비싼 퀸을 잡는다");
        }

        [Test]
        public void Escort_SkipsBadTrade_AndComesToKing() =>
            Assert.AreEqual("10", Choose(
                Player(Rook, 3, 0, Escort), Player(King, 0, 0), Enemy(Pawn, 3, 3), Enemy(Pawn, 4, 4)));

        [Test]
        public void Escort_StepsInFrontOfKing()
        {
            Assert.AreEqual("33", Choose(Player(Rook, 3, 1, Escort), Player(King, 4, 2), Enemy(Pawn, 7, 7)));
            Assert.AreEqual("34", Choose(Enemy(Rook, 3, 6, Escort), Enemy(King, 4, 5), Player(Pawn, 7, 0)), "적은 아래쪽이 앞");
        }

        [Test]
        public void Escort_HoldsInFrontOfKing_UnlessLosing()
        {
            Assert.AreEqual(Hold, Choose(Player(Rook, 1, 1, Escort), Player(King, 0, 0), Enemy(Pawn, 7, 7)));
            Assert.AreEqual("01", Choose(Player(Rook, 1, 1, Escort), Player(King, 0, 0), Enemy(Bishop, 3, 3)));
        }

        [Test]
        public void Escort_HoldsBesideKing_WhenFrontIsLosingOrBlocked()
        {
            Assert.AreEqual(Hold, Choose(Player(Rook, 1, 0, Escort), Player(King, 0, 0), Enemy(Pawn, 2, 2)));
            Assert.AreEqual(Hold, Choose(Player(Rook, 1, 0, Escort), Player(King, 0, 0), Player(Pawn, 1, 1), Enemy(Pawn, 7, 7)));
        }

        [Test]
        public void EscortKing_ActsAsGuard() =>
            Assert.AreEqual(Hold, Choose(Player(King, 0, 0, Escort), Enemy(Pawn, 5, 5)));

        [Test]
        public void EscortWithoutKing_ActsAsAssault() =>
            Assert.AreEqual("50", Choose(Player(Rook, 0, 0, Escort), Enemy(Pawn, 5, 5)));

        // ---- 모두 돌격

        [TestCase(Guard)]
        [TestCase(Escort)]
        public void AllOut_TurnsEveryStanceIntoAssault(Stance stance) =>
            Assert.AreEqual("50", ChooseAllOut(Player(Rook, 0, 0, stance), Player(King, 0, 1), Enemy(Pawn, 5, 5)));
    }
}

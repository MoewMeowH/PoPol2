using System;
using System.Collections.Generic;
using ChessRogue.Rules.Battle;
using NUnit.Framework;
using static ChessRogue.Rules.Battle.PieceKind;
using static ChessRogue.Rules.Tests.Battle.BattleTestKit;

namespace ChessRogue.Rules.Tests.Battle
{
    public class BattleSetupTests
    {
        static void AssertRejected(params UnitSetup[] units) =>
            Assert.Throws<ArgumentException>(() => new BattleSetup(8, 8, units, 1));

        [Test]
        public void OverlappingCells_AreRejected() =>
            AssertRejected(Player(Pawn, 2, 2), Enemy(Pawn, 2, 2));

        [TestCase(-1, 0)]
        [TestCase(0, -1)]
        [TestCase(8, 0)]
        [TestCase(0, 8)]
        public void CellOutsideBoard_IsRejected(int x, int y) =>
            AssertRejected(Player(Pawn, x, y), Enemy(Pawn, 2, 2));

        [Test]
        public void EmptySide_IsRejected()
        {
            AssertRejected(Player(Pawn, 0, 1));
            AssertRejected(Enemy(Pawn, 0, 6));
        }

        [Test]
        public void TwoKingsOnOneSide_AreRejected()
        {
            AssertRejected(Player(King, 0, 0), Player(King, 2, 0), Enemy(Pawn, 0, 6));
            AssertRejected(Enemy(King, 0, 7), Enemy(King, 2, 7), Player(Pawn, 0, 1));
        }

        [Test]
        public void ChangingSourceList_DoesNotChangeSetup()
        {
            var units = new List<UnitSetup> { Player(Pawn, 0, 1), Enemy(Pawn, 7, 6) };
            var setup = new BattleSetup(8, 8, units, 1);
            units.Clear();
            Assert.AreEqual(2, setup.Units.Count);
        }

        [Test]
        public void OneKingOnEachSide_IsAccepted() =>
            Assert.DoesNotThrow(() => new BattleSetup(8, 8, new[] { Player(King, 0, 0), Enemy(King, 7, 7) }, 1));
    }
}

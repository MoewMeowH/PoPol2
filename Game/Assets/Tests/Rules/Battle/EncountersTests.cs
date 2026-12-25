using System.Linq;
using ChessRogue.Rules.Battle;
using NUnit.Framework;
using static ChessRogue.Rules.Battle.PieceKind;

namespace ChessRogue.Rules.Tests.Battle
{
    public class EncountersTests
    {
        static TestCaseData[] All() =>
            Encounters.All.Select((e, i) => new TestCaseData(e).SetName($"{{m}}({i + 1} {e.Name})")).ToArray();

        [TestCaseSource(nameof(All))]
        public void Enemies_StandInTheirTwoRows(Encounter encounter)
        {
            Assert.IsTrue(encounter.Enemies.All(u => u.Side == Side.Enemy && u.Cell.Y >= 6));
            Assert.AreEqual(1, encounter.Enemies.Count(u => u.Kind == King));
        }

        [TestCaseSource(nameof(All))]
        public void Army_HasOneKing_AndFiveToTenPieces(Encounter encounter)
        {
            Assert.AreEqual(1, encounter.Army.Count(k => k == King));
            Assert.That(encounter.Army.Count, Is.InRange(5, 10));
        }

        [Test]
        public void Army_NeverShrinks() =>
            Assert.That(Encounters.All.Select(e => e.Army.Count), Is.Ordered);

        [Test]
        public void EnemyMovesFirst_OnlyInBigCavalry() =>
            CollectionAssert.AreEqual(new[] { "큰 기병대" },
                Encounters.All.Where(e => BattleSimulator.FirstSide(e.Seed) == Side.Enemy).Select(e => e.Name));

        [TestCaseSource(nameof(All))]
        public void Battle_RunsToTheEnd(Encounter encounter)
        {
            var units = encounter.Army
                .Select((kind, i) => new UnitSetup(Side.Player, kind, Stance.Guard, new Cell(i % 8, i / 8)))
                .Concat(encounter.Enemies)
                .ToArray();
            var result = BattleSimulator.Run(new BattleSetup(8, 8, units, encounter.Seed));
            Assert.AreSame(result.End, result.Events[result.Events.Count - 1]);
        }
    }
}

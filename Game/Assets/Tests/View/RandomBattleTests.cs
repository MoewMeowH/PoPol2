using System.Linq;
using ChessRogue.Rules.Battle;
using NUnit.Framework;

namespace ChessRogue.View.Tests
{
    public sealed class RandomBattleTests
    {
        [Test]
        public void 같은_시드는_같은_배치다([Values] ArmySize size)
        {
            Assert.That(Describe(RandomBattle.Create(7, size)), Is.EqualTo(Describe(RandomBattle.Create(7, size))));
        }

        [Test]
        public void 시드가_다르면_배치가_달라진다([Values] ArmySize size)
        {
            int different = Enumerable.Range(1, 20).Select(seed => Placement(RandomBattle.Create((ulong)seed, size))).Distinct().Count();

            Assert.That(different, Is.GreaterThan(15));
        }

        [TestCase(ArmySize.Five, "King Knight Pawn Pawn Pawn")]
        [TestCase(ArmySize.Ten, "Bishop King Knight Pawn Pawn Pawn Pawn Pawn Queen Rook")]
        public void 양쪽_모두_정한_군대로_자기_쪽_두_줄에_선다(ArmySize size, string army)
        {
            for (ulong seed = 1; seed <= 50; seed++)
            {
                BattleSetup setup = RandomBattle.Create(seed, size);
                foreach (Side side in new[] { Side.Player, Side.Enemy })
                {
                    UnitSetup[] units = setup.Units.Where(unit => unit.Side == side).ToArray();
                    Assert.That(string.Join(" ", units.Select(unit => unit.Kind.ToString()).OrderBy(name => name)), Is.EqualTo(army));
                    foreach (UnitSetup unit in units)
                    {
                        int row = side == Side.Player ? unit.Cell.Y : setup.Height - 1 - unit.Cell.Y;
                        Assert.That(row, Is.EqualTo(unit.Kind == PieceKind.Pawn ? 1 : 0), $"시드 {seed} {side} {unit.Kind}");
                    }
                }
            }
        }

        private static string Describe(BattleSetup setup) => $"{setup.Seed}: {Placement(setup)}";

        private static string Placement(BattleSetup setup) =>
            string.Join(", ", setup.Units.Select(unit => $"{unit.Side} {unit.Kind} {unit.Stance} {unit.Cell}"));
    }
}

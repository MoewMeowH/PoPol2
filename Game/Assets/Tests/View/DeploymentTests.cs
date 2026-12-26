using System.Collections.Generic;
using System.Linq;
using ChessRogue.Rules.Battle;
using NUnit.Framework;
using static ChessRogue.Rules.Battle.PieceKind;

namespace ChessRogue.View.Tests
{
    public sealed class DeploymentTests
    {
        private static readonly UnitSetup[] Enemies = { new UnitSetup(Side.Enemy, King, Stance.Guard, new Cell(3, 7)) };

        private static readonly TestCaseData[] Armies =
        {
            Army("킹만", King),
            Army("폰 셋", Pawn, Pawn, Knight, King, Pawn),
            Army("폰 없음", King, Queen, Rook, Rook, Bishop, Bishop, Knight, Knight, Knight, Queen),
            Army("폰이 한 줄을 넘음", Enumerable.Repeat(Pawn, 9).Append(King).ToArray()),
            Army("두 줄이 꽉 참", Enumerable.Repeat(Pawn, 15).Prepend(King).ToArray()),
        };

        [TestCaseSource(nameof(Armies))]
        public void 가진_말이_모두_내_진영에_겹치지_않게_놓인다(PieceKind[] army)
        {
            Deployment deployment = Create(army);

            Assert.That(deployment.Army.Select(unit => unit.Kind), Is.EqualTo(army));
            Assert.That(deployment.Army.Select(unit => unit.Cell), Is.Unique);
            Assert.That(deployment.Army.All(unit => unit.Side == Side.Player && Deployment.IsMyZone(unit.Cell)), Is.True);
            Assert.DoesNotThrow(() => deployment.ToSetup());
        }

        [Test]
        public void 처음_성향은_말_종류로_정해진다()
        {
            Deployment deployment = Create(King, Queen, Rook, Bishop, Knight, Pawn);

            Assert.That(deployment.Army.Select(unit => unit.Stance), Is.EqualTo(new[]
            {
                Stance.Guard, Stance.Guard, Stance.Escort, Stance.Escort, Stance.Assault, Stance.Assault,
            }));
        }

        [Test]
        public void 빈_칸으로_옮기면_성향과_말_번호가_그대로다()
        {
            Deployment deployment = Create(King, Knight, Pawn);
            deployment.SetStance(2, Stance.Escort);

            Assert.That(deployment.Move(2, new Cell(7, 0)), Is.True);

            UnitSetup moved = deployment.ToSetup().Units[2];
            Assert.That((moved.Kind, moved.Stance, moved.Cell), Is.EqualTo((Pawn, Stance.Escort, new Cell(7, 0))));
        }

        [Test]
        public void 다른_내_말_위에_놓으면_자리만_바뀐다()
        {
            Deployment deployment = Create(King, Knight, Pawn);
            Cell king = deployment.Army[0].Cell;
            Cell knight = deployment.Army[1].Cell;

            Assert.That(deployment.Move(1, king), Is.True);

            Assert.That((deployment.Army[0].Cell, deployment.Army[1].Cell), Is.EqualTo((knight, king)));
            Assert.That((deployment.Army[0].Stance, deployment.Army[1].Stance), Is.EqualTo((Stance.Guard, Stance.Assault)));
        }

        [Test]
        public void 제자리에_놓으면_그대로다()
        {
            Deployment deployment = Create(King, Knight);
            Cell cell = deployment.Army[1].Cell;

            Assert.That(deployment.Move(1, cell), Is.True);
            Assert.That(deployment.Army[1].Cell, Is.EqualTo(cell));
        }

        [TestCase(3, 2)]
        [TestCase(3, 7)]
        [TestCase(-1, 0)]
        [TestCase(8, 1)]
        [TestCase(0, -1)]
        public void 내_진영_밖에는_놓을_수_없다(int x, int y)
        {
            Deployment deployment = Create(King, Knight);
            Cell cell = deployment.Army[1].Cell;

            Assert.That(deployment.Move(1, new Cell(x, y)), Is.False);
            Assert.That(deployment.Army[1].Cell, Is.EqualTo(cell));
        }

        [Test]
        public void 모든_상대와_처음_배치_그대로_싸울_수_있다()
        {
            foreach (Encounter encounter in Encounters.All)
            {
                BattleSetup setup = new Deployment(encounter).ToSetup();

                Assert.That(setup.Units.Count, Is.EqualTo(encounter.Army.Count + encounter.Enemies.Count), encounter.Name);
                Assert.That(BattleSimulator.Run(setup).End, Is.Not.Null, encounter.Name);
            }
        }

        [Test]
        public void 처음_배치_그대로는_첫_상대만_이긴다()
        {
            // 첫 상대는 연습판이고, 그 뒤로는 배치나 성향을 고쳐야 이기게 한다.
            var beaten = Encounters.All
                .Where(encounter => BattleSimulator.Run(new Deployment(encounter).ToSetup()).End.Winner == Side.Player)
                .Select(encounter => encounter.Name);

            Assert.That(beaten, Is.EqualTo(new[] { Encounters.All[0].Name }));
        }

        [Test]
        public void 넷째_상대부터는_처음_자리에서_성향만_통일해서는_못_이긴다()
        {
            // 말을 옮기거나 성향을 섞어야 이기게 한다.
            var plans = new (string Name, Stance Stance, bool ChangesKing)[]
            {
                ("모두 돌격", Stance.Assault, true),
                ("모두 수비", Stance.Guard, true),
                ("모두 호위", Stance.Escort, true),
                ("킹만 빼고 돌격", Stance.Assault, false),
            };
            var beaten = new List<string>();
            foreach (Encounter encounter in Encounters.All.Skip(3))
            {
                foreach (var plan in plans)
                {
                    var deployment = new Deployment(encounter);
                    for (int i = 0; i < deployment.Army.Count; i++)
                    {
                        if (plan.ChangesKing || deployment.Army[i].Kind != King)
                            deployment.SetStance(i, plan.Stance);
                    }
                    if (BattleSimulator.Run(deployment.ToSetup()).End.Winner == Side.Player)
                        beaten.Add($"{encounter.Name}: {plan.Name}");
                }
            }

            Assert.That(beaten, Is.Empty, "성향만 통일해 이긴 상대: " + string.Join(", ", beaten));
        }

        private static TestCaseData Army(string name, params PieceKind[] army) => new TestCaseData((object)army).SetName($"{{m}}({name})");

        private static Deployment Create(params PieceKind[] army) => new Deployment(new Encounter("시험", Enemies, army, 1));
    }
}

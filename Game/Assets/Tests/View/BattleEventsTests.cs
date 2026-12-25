using System;
using System.Collections.Generic;
using System.Linq;
using ChessRogue.Rules.Battle;
using NUnit.Framework;

namespace ChessRogue.View.Tests
{
    /// <summary>손으로 적은 예시와 시드로 계산한 전투의 사건을 판에 차례로 적용하며, 약속과 체스 이동에 맞는지 본다.</summary>
    public sealed class BattleEventsTests
    {
        private static IEnumerable<TestCaseData> Battles()
        {
            yield return new TestCaseData(SampleBattle.Create()).SetName("{m}(예시)");
            foreach (ArmySize size in new[] { ArmySize.Five, ArmySize.Ten })
            {
                for (ulong seed = 1; seed <= 20; seed++)
                    yield return Seeded(seed, size);
            }
            // 드물게 나오는 판정 끝: 무승부, 적 승, 아군 승. 규칙이나 배치 생성이 바뀌면 다른 시드로 바꾼다.
            foreach (ulong seed in new ulong[] { 165, 1320, 1416 })
                yield return Seeded(seed, ArmySize.Ten);
        }

        private static TestCaseData Seeded(ulong seed, ArmySize size) =>
            new TestCaseData(BattleSimulator.Run(RandomBattle.Create(seed, size))).SetName($"{{m}}({size}, 시드 {seed})");

        [Test]
        public void 예시에는_모든_사건_종류가_나온다()
        {
            BattleResult battle = SampleBattle.Create();
            IEnumerable<Type> all = typeof(BattleEvent).Assembly.GetTypes()
                .Where(type => type.IsSubclassOf(typeof(BattleEvent)));

            Assert.That(battle.Events.Select(e => e.GetType()).Distinct(), Is.EquivalentTo(all));
            foreach (WaitReason reason in Enum.GetValues(typeof(WaitReason)))
                Assert.That(battle.Events.OfType<Waited>().Any(e => e.Reason == reason), Is.True, reason.ToString());
        }

        [TestCaseSource(nameof(Battles))]
        public void 끝_사건은_마지막에_한_번이고_결과와_같다(BattleResult battle)
        {
            Assert.That(battle.Events.OfType<BattleEnded>().Count(), Is.EqualTo(1));
            Assert.That(battle.Events[battle.Events.Count - 1], Is.SameAs(battle.End));
            Assert.That(battle.Events.OfType<RoundStarted>().Last().Round, Is.EqualTo(battle.End.Rounds));
        }

        [TestCaseSource(nameof(Battles))]
        public void 사건마다_그때의_판에서_말이_된다(BattleResult battle)
        {
            var state = new BoardState(battle.Setup);
            var moved = new HashSet<int>();

            for (int i = 0; i < battle.Events.Count; i++)
            {
                BattleEvent current = battle.Events[i];
                string at = $"사건 {i} {current.GetType().Name} ({state.Round}라운드)";
                switch (current)
                {
                    case Moved e:
                        Assert.That(state.Units[e.UnitId].Cell, Is.EqualTo(e.From), at);
                        Assert.That(UnitAt(state, e.To), Is.EqualTo(-1), at);
                        Assert.That(CanReach(state, e.UnitId, e.To, attack: false, moved.Contains(e.UnitId)), Is.True, at);
                        moved.Add(e.UnitId);
                        break;
                    case Captured e:
                        Assert.That(state.Units[e.UnitId].Cell, Is.EqualTo(e.From), at);
                        Assert.That(state.Units[e.TargetId].HasShield, Is.False, at);
                        AssertAttack(state, e.UnitId, e.TargetId, e.To, at);
                        moved.Add(e.UnitId);
                        break;
                    case ShieldBroken e:
                        Assert.That(state.Units[e.TargetId].HasShield, Is.True, at);
                        AssertAttack(state, e.UnitId, e.TargetId, state.Units[e.TargetId].Cell, at);
                        break;
                    case Promoted e:
                        BoardState.Unit pawn = state.Units[e.UnitId];
                        Assert.That(pawn.Kind, Is.EqualTo(PieceKind.Pawn), at);
                        Assert.That(pawn.Cell.Y, Is.EqualTo(pawn.Side == Side.Player ? battle.Setup.Height - 1 : 0), at);
                        break;
                    case KingFell e:
                        Assert.That(e.LostShields, Is.EquivalentTo(LivingIds(state).Where(id => state.Units[id].Side == e.Side && state.Units[id].HasShield)), at);
                        Assert.That(e.Stunned, Is.EquivalentTo(LivingIds(state).Where(id => state.Units[id].Side == e.Side)), at);
                        break;
                    case Waited e:
                        Assert.That(state.Units[e.UnitId].Stunned, Is.EqualTo(e.Reason == WaitReason.Stunned), at);
                        break;
                }
                state.Apply(current);
            }

            if (battle.End.Reason == EndReason.Wipeout)
            {
                Assert.That(LivingIds(state).Select(id => state.Units[id].Side).Distinct(), Is.EqualTo(new[] { battle.End.Winner.Value }));
                return;
            }
            int lead = LivingIds(state).Sum(id => PieceDef.Of(state.Units[id].Kind).Value * (state.Units[id].Side == Side.Player ? 1 : -1));
            Assert.That(battle.End.Winner, Is.EqualTo(lead == 0 ? (Side?)null : lead > 0 ? Side.Player : Side.Enemy));
        }

        [TestCaseSource(nameof(Battles))]
        public void 살아_있는_말은_라운드마다_순서대로_한_번씩_행동한다(BattleResult battle)
        {
            var state = new BoardState(battle.Setup);
            var waiting = new Queue<int>();

            foreach (BattleEvent current in battle.Events)
            {
                int actor = current switch
                {
                    Moved e => e.UnitId,
                    Captured e => e.UnitId,
                    ShieldBroken e => e.UnitId,
                    Waited e => e.UnitId,
                    _ => -1,
                };
                if (actor >= 0)
                {
                    while (!state.Units[waiting.Peek()].Alive)
                        waiting.Dequeue();
                    Assert.That(actor, Is.EqualTo(waiting.Dequeue()), $"{state.Round}라운드");
                }
                // 전멸은 라운드 가운데에서도 끝나지만 판정은 마지막 라운드를 다 마친 뒤에 난다.
                if (current is RoundStarted || current is BattleEnded { Reason: EndReason.Judged })
                    Assert.That(waiting.Where(id => state.Units[id].Alive), Is.Empty, $"{state.Round}라운드에 행동하지 않은 말");
                if (current is RoundStarted round)
                {
                    Assert.That(round.Round, Is.EqualTo(state.Round + 1));
                    Assert.That(round.Order, Is.EquivalentTo(LivingIds(state)), $"{round.Round}라운드");
                    waiting = new Queue<int>(round.Order);
                }
                state.Apply(current);
            }
        }

        private static void AssertAttack(BoardState state, int attacker, int target, Cell cell, string at)
        {
            Assert.That(UnitAt(state, cell), Is.EqualTo(target), at);
            Assert.That(state.Units[target].Side, Is.Not.EqualTo(state.Units[attacker].Side), at);
            Assert.That(CanReach(state, attacker, cell, attack: true, hasMoved: true), Is.True, at);
        }

        private static IEnumerable<int> LivingIds(BoardState state) =>
            Enumerable.Range(0, state.Units.Count).Where(id => state.Units[id].Alive);

        private static int UnitAt(BoardState state, Cell cell)
        {
            foreach (int id in LivingIds(state))
            {
                if (state.Units[id].Cell == cell)
                    return id;
            }
            return -1;
        }

        private static bool CanReach(BoardState state, int id, Cell to, bool attack, bool hasMoved)
        {
            BoardState.Unit unit = state.Units[id];
            int dx = to.X - unit.Cell.X;
            int dy = to.Y - unit.Cell.Y;
            int ax = Math.Abs(dx);
            int ay = Math.Abs(dy);
            bool straight = (ax == 0) != (ay == 0);
            bool diagonal = ax == ay && ax > 0;
            switch (unit.Kind)
            {
                case PieceKind.Knight:
                    return ax + ay == 3 && ax > 0 && ay > 0;
                case PieceKind.King:
                    return Math.Max(ax, ay) == 1;
                case PieceKind.Bishop:
                    return diagonal && PathIsClear(state, unit.Cell, to);
                case PieceKind.Rook:
                    return straight && PathIsClear(state, unit.Cell, to);
                case PieceKind.Queen:
                    return (straight || diagonal) && PathIsClear(state, unit.Cell, to);
                case PieceKind.Pawn:
                    int forward = unit.Side == Side.Player ? dy : -dy;
                    if (attack)
                        return ax == 1 && forward == 1;
                    return ax == 0 && (forward == 1 || (forward == 2 && !hasMoved)) && PathIsClear(state, unit.Cell, to);
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        private static bool PathIsClear(BoardState state, Cell from, Cell to)
        {
            int stepX = Math.Sign(to.X - from.X);
            int stepY = Math.Sign(to.Y - from.Y);
            for (var cell = new Cell(from.X + stepX, from.Y + stepY); cell != to; cell = new Cell(cell.X + stepX, cell.Y + stepY))
            {
                if (UnitAt(state, cell) >= 0)
                    return false;
            }
            return true;
        }
    }
}

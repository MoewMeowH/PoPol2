using System.Collections.Generic;
using System.Linq;
using System.Text;
using ChessRogue.Rules.Battle;
using NUnit.Framework;
using static ChessRogue.Rules.Battle.PieceKind;

namespace ChessRogue.Rules.Tests.Battle
{
    static class BattleTestKit
    {
        public static UnitSetup Player(PieceKind kind, int x, int y, Stance stance = Stance.Guard, bool shield = false) =>
            new UnitSetup(Side.Player, kind, stance, new Cell(x, y), shield);

        public static UnitSetup Enemy(PieceKind kind, int x, int y, Stance stance = Stance.Guard, bool shield = false) =>
            new UnitSetup(Side.Enemy, kind, stance, new Cell(x, y), shield);

        public static BattleBoard Board(params UnitSetup[] units) => new BattleBoard(new BattleSetup(8, 8, units, 1));

        public static BattleResult Run(ulong seed, params UnitSetup[] units) =>
            BattleSimulator.Run(new BattleSetup(8, 8, units, seed));

        /// <summary>같은 속도끼리 첫 라운드에 side가 먼저 움직이는 시드. 실제 전투의 순서로 찾는다.</summary>
        public static ulong SeedWhereFirstIs(Side side)
        {
            for (ulong seed = 0; seed < 64; seed++)
            {
                var order = Orders(Run(seed, Player(Pawn, 0, 1), Enemy(Pawn, 7, 6)))[0];
                if ((order[0] == 0 ? Side.Player : Side.Enemy) == side)
                    return seed;
            }
            throw new AssertionException($"시드 64개 안에서 {side}가 먼저 움직이지 않는다.");
        }

        public static List<IReadOnlyList<int>> Orders(BattleResult result) =>
            result.Events.OfType<RoundStarted>().Select(e => e.Order).ToList();

        /// <summary>round 라운드의 사건 (RoundStarted 제외).</summary>
        public static List<BattleEvent> EventsInRound(BattleResult result, int round) =>
            result.Events
                .SkipWhile(e => !(e is RoundStarted r && r.Round == round))
                .Skip(1)
                .TakeWhile(e => !(e is RoundStarted))
                .ToList();

        /// <summary>섞은 말 · 성향 · 배치. 양쪽 뒤 두 줄에 놓는다.</summary>
        public static UnitSetup[] RandomArmies(ulong seed, params PieceKind[] kinds)
        {
            var rng = new DeterministicRng(seed);
            var units = new List<UnitSetup>();
            foreach (var side in new[] { Side.Player, Side.Enemy })
            {
                var cells = Enumerable.Range(0, 16).ToList();
                foreach (var kind in kinds)
                {
                    int pick = rng.Next(cells.Count);
                    int cell = cells[pick];
                    cells.RemoveAt(pick);
                    int y = side == Side.Player ? cell / 8 : 7 - cell / 8;
                    units.Add(new UnitSetup(side, kind, (Stance)rng.Next(3), new Cell(cell % 8, y)));
                }
            }
            return units.ToArray();
        }

        /// <summary>사건 목록을 글로. isFlipped면 양쪽과 위아래를 뒤집어 적는다.</summary>
        public static string Describe(BattleResult result, bool isFlipped = false)
        {
            var text = new StringBuilder();
            foreach (var battleEvent in result.Events)
                text.AppendLine(Describe(battleEvent));
            return text.ToString();

            string Describe(BattleEvent battleEvent)
            {
                switch (battleEvent)
                {
                    case RoundStarted e: return $"Round {e.Round} [{string.Join(" ", e.Order)}]";
                    case ShieldGranted e: return $"ShieldGranted {e.UnitId}";
                    case Moved e: return $"Moved {e.UnitId} {C(e.From)} {C(e.To)}";
                    case Captured e: return $"Captured {e.UnitId} {e.TargetId} {C(e.From)} {C(e.To)}";
                    case ShieldBroken e: return $"ShieldBroken {e.UnitId} {e.TargetId}";
                    case Promoted e: return $"Promoted {e.UnitId} {e.Kind}";
                    case Waited e: return $"Waited {e.UnitId} {e.Reason}";
                    case KingFell e:
                        return $"KingFell {S(e.Side)} [{string.Join(" ", e.LostShields)}] [{string.Join(" ", e.Stunned)}]";
                    case AllOutStarted _: return "AllOut";
                    case BattleEnded e:
                        return $"Ended {(e.Winner.HasValue ? S(e.Winner.Value).ToString() : "Draw")} {e.Reason} {e.Rounds}";
                    default: throw new System.ArgumentException(battleEvent.GetType().Name);
                }
            }

            Cell C(Cell cell) => isFlipped ? new Cell(cell.X, result.Setup.Height - 1 - cell.Y) : cell;
            Side S(Side side) => isFlipped ? Flip(side) : side;
        }

        public static UnitSetup Flip(UnitSetup unit) =>
            new UnitSetup(Flip(unit.Side), unit.Kind, unit.Stance, new Cell(unit.Cell.X, 7 - unit.Cell.Y), unit.HasShield);

        public static Side Flip(Side side) => side == Side.Player ? Side.Enemy : Side.Player;
    }
}

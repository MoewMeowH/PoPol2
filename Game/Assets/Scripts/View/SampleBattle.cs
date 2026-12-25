using System.Collections.Generic;
using ChessRogue.Rules.Battle;

namespace ChessRogue.View
{
    /// <summary>
    /// 손으로 적은 예시 전투. 모든 사건 종류가 한 번 이상 나온다.
    /// 움직임은 체스 규칙에 맞지만 말의 판단은 실제 성향 규칙과 다를 수 있다.
    /// </summary>
    public static class SampleBattle
    {
        public static BattleResult Create()
        {
            var units = new[]
            {
                new UnitSetup(Side.Player, PieceKind.King, Stance.Guard, new Cell(4, 0)),
                new UnitSetup(Side.Player, PieceKind.Knight, Stance.Assault, new Cell(5, 0)),
                new UnitSetup(Side.Player, PieceKind.Pawn, Stance.Escort, new Cell(3, 1)),
                new UnitSetup(Side.Player, PieceKind.Pawn, Stance.Guard, new Cell(6, 1)),
                new UnitSetup(Side.Player, PieceKind.Pawn, Stance.Assault, new Cell(0, 1)),
                new UnitSetup(Side.Enemy, PieceKind.King, Stance.Guard, new Cell(4, 7)),
                new UnitSetup(Side.Enemy, PieceKind.Knight, Stance.Assault, new Cell(2, 7)),
                new UnitSetup(Side.Enemy, PieceKind.Pawn, Stance.Escort, new Cell(4, 6)),
                new UnitSetup(Side.Enemy, PieceKind.Pawn, Stance.Assault, new Cell(6, 6)),
                new UnitSetup(Side.Enemy, PieceKind.Rook, Stance.Guard, new Cell(7, 7), hasShield: true),
            };

            var end = new BattleEnded(Side.Player, EndReason.Wipeout, 10);
            var events = new List<BattleEvent>
            {
                new ShieldGranted(1),
                new ShieldGranted(2),
                new ShieldGranted(7),

                new RoundStarted(1, new[] { 1, 6, 2, 3, 4, 7, 8, 9, 0, 5 }),
                Move(1, 5, 0, 6, 2),
                Move(6, 2, 7, 3, 5),
                Hold(2),
                Hold(3),
                Move(4, 0, 1, 0, 3),
                Hold(7),
                Move(8, 6, 6, 6, 5),
                Move(9, 7, 7, 7, 5),
                Hold(0),
                Hold(5),

                new RoundStarted(2, new[] { 6, 1, 7, 8, 2, 3, 4, 9, 5, 0 }),
                Hold(6),
                Hold(1),
                Hold(7),
                Hold(8),
                Move(2, 3, 1, 3, 2),
                Hold(3),
                Move(4, 0, 3, 0, 4),
                Hold(9),
                Hold(5),
                Hold(0),

                new RoundStarted(3, new[] { 1, 6, 2, 3, 4, 7, 8, 9, 0, 5 }),
                Hold(1),
                Hold(6),
                Move(2, 3, 2, 3, 3),
                Hold(3),
                Move(4, 0, 4, 0, 5),
                Move(7, 4, 6, 4, 5),
                Move(8, 6, 5, 6, 4),
                Hold(9),
                Hold(0),
                Hold(5),

                new AllOutStarted(),
                new RoundStarted(4, new[] { 6, 1, 7, 8, 2, 3, 4, 9, 5, 0 }),
                Move(6, 3, 5, 5, 4),
                Capture(1, 6, 6, 2, 5, 4),
                new ShieldBroken(7, 1),
                Move(8, 6, 4, 6, 3),
                Move(2, 3, 3, 3, 4),
                Move(3, 6, 1, 6, 2),
                Move(4, 0, 5, 0, 6),
                Move(9, 7, 5, 7, 2),
                Move(5, 4, 7, 4, 6),
                Move(0, 4, 0, 4, 1),

                new RoundStarted(5, new[] { 1, 2, 3, 4, 7, 8, 9, 0, 5 }),
                Capture(1, 5, 5, 4, 4, 6),
                new KingFell(Side.Enemy, new[] { 7, 9 }, new[] { 7, 8, 9 }),
                Capture(2, 7, 3, 4, 4, 5),
                Hold(3),
                Move(4, 0, 6, 0, 7),
                new Promoted(4, PieceKind.Queen),
                Stun(8),
                Stun(9),
                Move(0, 4, 1, 5, 2),

                new RoundStarted(6, new[] { 1, 8, 2, 3, 9, 0, 4 }),
                Move(1, 4, 6, 5, 4),
                Capture(8, 0, 6, 3, 5, 2),
                new KingFell(Side.Player, new[] { 2 }, new[] { 1, 2, 3, 4 }),
                Stun(2),
                Stun(3),
                Capture(9, 3, 7, 2, 6, 2),
                Stun(4),

                new RoundStarted(7, new[] { 1, 2, 8, 9, 4 }),
                Stun(1),
                Move(2, 4, 5, 4, 6),
                Move(8, 5, 2, 5, 1),
                Move(9, 6, 2, 6, 4),
                Move(4, 0, 7, 6, 1),

                new RoundStarted(8, new[] { 1, 8, 2, 9, 4 }),
                Move(1, 5, 4, 4, 2),
                Move(8, 5, 1, 5, 0),
                new Promoted(8, PieceKind.Queen),
                Move(2, 4, 6, 4, 7),
                new Promoted(2, PieceKind.Queen),
                Capture(9, 4, 6, 4, 6, 1),

                new RoundStarted(9, new[] { 1, 9, 2, 8 }),
                Capture(1, 8, 4, 2, 5, 0),
                Move(9, 6, 1, 6, 2),
                Move(2, 4, 7, 4, 2),

                new RoundStarted(10, new[] { 1, 9, 2 }),
                Capture(1, 9, 5, 0, 6, 2),
                end,
            };
            return new BattleResult(new BattleSetup(8, 8, units, seed: 0), events, end);
        }

        private static Moved Move(int id, int fromX, int fromY, int toX, int toY) =>
            new Moved(id, new Cell(fromX, fromY), new Cell(toX, toY));

        private static Captured Capture(int id, int targetId, int fromX, int fromY, int toX, int toY) =>
            new Captured(id, targetId, new Cell(fromX, fromY), new Cell(toX, toY));

        private static Waited Hold(int id) => new Waited(id, WaitReason.Held);

        private static Waited Stun(int id) => new Waited(id, WaitReason.Stunned);
    }
}

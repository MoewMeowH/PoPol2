using System.Collections.Generic;
using ChessRogue.Rules;
using ChessRogue.Rules.Battle;

namespace ChessRogue.View
{
    public enum ArmySize
    {
        Five,
        Ten,
    }

    /// <summary>
    /// 편성 · 배치 · 성향을 고르는 화면이 생기기 전까지 쓰는 전투 입력. 양쪽 군대는 같고 말의 가로 자리만 시드로 뽑는다.
    /// </summary>
    public static class RandomBattle
    {
        private const int BoardSize = 8;

        private static readonly PieceKind[] FiveBackRow = { PieceKind.King, PieceKind.Knight };
        private static readonly PieceKind[] TenBackRow =
        {
            PieceKind.King, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight,
        };

        public static BattleSetup Create(ulong seed, ArmySize size)
        {
            var rng = new DeterministicRng(seed);
            var units = new List<UnitSetup>();
            AddArmy(units, Side.Player, size, rng);
            AddArmy(units, Side.Enemy, size, rng);
            // 같은 시드를 그대로 넘기면 첫 배치 자리와 선공이 같은 난수로 정해져 서로 묶인다.
            return new BattleSetup(BoardSize, BoardSize, units, rng.NextUInt());
        }

        private static void AddArmy(List<UnitSetup> units, Side side, ArmySize size, DeterministicRng rng)
        {
            PieceKind[] backRow = size == ArmySize.Five ? FiveBackRow : TenBackRow;
            int pawns = size == ArmySize.Five ? 3 : 5;
            int backY = side == Side.Player ? 0 : BoardSize - 1;
            int frontY = side == Side.Player ? 1 : BoardSize - 2;

            List<int> columns = ShuffledColumns(rng);
            for (int i = 0; i < backRow.Length; i++)
                units.Add(new UnitSetup(side, backRow[i], StanceOf(backRow[i]), new Cell(columns[i], backY)));

            columns = ShuffledColumns(rng);
            for (int i = 0; i < pawns; i++)
                units.Add(new UnitSetup(side, PieceKind.Pawn, StanceOf(PieceKind.Pawn), new Cell(columns[i], frontY)));
        }

        private static Stance StanceOf(PieceKind kind) => kind switch
        {
            PieceKind.King => Stance.Guard,
            PieceKind.Queen => Stance.Guard,
            PieceKind.Rook => Stance.Escort,
            PieceKind.Bishop => Stance.Escort,
            _ => Stance.Assault,
        };

        private static List<int> ShuffledColumns(DeterministicRng rng)
        {
            var columns = new List<int>();
            for (int x = 0; x < BoardSize; x++)
                columns.Insert(rng.Next(x + 1), x);
            return columns;
        }
    }
}

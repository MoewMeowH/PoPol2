using System.Collections.Generic;

namespace ChessRogue.Rules.Battle
{
    /// <summary>전투에 나가는 말 하나.</summary>
    public sealed class UnitSetup
    {
        public Side Side { get; }
        public PieceKind Kind { get; }
        public Stance Stance { get; }
        public Cell Cell { get; }
        public bool HasShield { get; }

        public UnitSetup(Side side, PieceKind kind, Stance stance, Cell cell, bool hasShield = false)
        {
            Side = side;
            Kind = kind;
            Stance = stance;
            Cell = cell;
            HasShield = hasShield;
        }
    }

    /// <summary>전투 입력. 사건의 말 번호(UnitId)는 <see cref="Units"/>의 자리 번호다.</summary>
    public sealed class BattleSetup
    {
        public int Width { get; }
        public int Height { get; }
        public IReadOnlyList<UnitSetup> Units { get; }
        public ulong Seed { get; }

        public BattleSetup(int width, int height, IReadOnlyList<UnitSetup> units, ulong seed)
        {
            Width = width;
            Height = height;
            Units = units;
            Seed = seed;
        }
    }
}

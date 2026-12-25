using System;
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

        /// <exception cref="ArgumentException">판 밖이거나 겹친 칸, 한쪽이 빈 군대, 한쪽에 킹이 둘 이상.</exception>
        public BattleSetup(int width, int height, IReadOnlyList<UnitSetup> units, ulong seed)
        {
            // 바깥에서 목록을 바꿔도 전투 결과의 말 번호가 어긋나지 않게 복사해 둔다.
            var copy = new List<UnitSetup>(units).AsReadOnly();
            Validate(width, height, copy);
            Width = width;
            Height = height;
            Units = copy;
            Seed = seed;
        }

        static void Validate(int width, int height, IReadOnlyList<UnitSetup> units)
        {
            int players = 0, enemies = 0, playerKings = 0, enemyKings = 0;
            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (unit.Cell.X < 0 || unit.Cell.X >= width || unit.Cell.Y < 0 || unit.Cell.Y >= height)
                    throw new ArgumentException($"말 {i}의 칸 {unit.Cell}이 판({width}×{height}) 밖이다.", nameof(units));
                for (int j = 0; j < i; j++)
                {
                    if (units[j].Cell == unit.Cell)
                        throw new ArgumentException($"말 {j}와 {i}가 같은 칸 {unit.Cell}에 있다.", nameof(units));
                }

                int king = unit.Kind == PieceKind.King ? 1 : 0;
                if (unit.Side == Side.Player)
                {
                    players++;
                    playerKings += king;
                }
                else
                {
                    enemies++;
                    enemyKings += king;
                }
            }

            if (players == 0 || enemies == 0)
                throw new ArgumentException("양쪽 모두 말이 하나 이상 있어야 한다.", nameof(units));
            if (playerKings > 1 || enemyKings > 1)
                throw new ArgumentException("킹은 한쪽에 하나까지다.", nameof(units));
        }
    }
}

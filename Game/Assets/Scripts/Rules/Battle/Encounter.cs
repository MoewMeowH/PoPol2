using System.Collections.Generic;

namespace ChessRogue.Rules.Battle
{
    /// <summary>싸울 상대 하나: 적 배치, 내가 데리고 나갈 말, 시드.</summary>
    public sealed class Encounter
    {
        public string Name { get; }
        public IReadOnlyList<UnitSetup> Enemies { get; }

        /// <summary>내 말의 종류. 킹 하나를 포함하고, 모두 나간다.</summary>
        public IReadOnlyList<PieceKind> Army { get; }

        /// <summary>고정한 시드. 같은 배치면 늘 같은 전투가 된다.</summary>
        public ulong Seed { get; }

        public Encounter(string name, IReadOnlyList<UnitSetup> enemies, IReadOnlyList<PieceKind> army, ulong seed)
        {
            Name = name;
            Enemies = enemies;
            Army = army;
            Seed = seed;
        }
    }
}

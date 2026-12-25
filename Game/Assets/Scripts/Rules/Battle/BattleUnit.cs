namespace ChessRogue.Rules.Battle
{
    /// <summary>전투 중인 말의 상태.</summary>
    public sealed class BattleUnit
    {
        public int Id { get; }
        public Side Side { get; }
        public Stance Stance { get; }

        /// <summary>배치된 칸. 수비가 물러날 때 기준으로 삼는다.</summary>
        public Cell Home { get; }

        public PieceKind Kind { get; internal set; }
        public Cell Cell { get; internal set; }
        public bool IsAlive { get; internal set; } = true;
        public bool HasMoved { get; internal set; }
        public bool HasShield { get; internal set; }

        /// <summary>킹이 잡혀 다음 행동을 쉰다.</summary>
        public bool IsStunned { get; internal set; }

        public PieceDef Def => PieceDef.Of(Kind);

        internal BattleUnit(int id, UnitSetup setup)
        {
            Id = id;
            Side = setup.Side;
            Stance = setup.Stance;
            Home = setup.Cell;
            Kind = setup.Kind;
            Cell = setup.Cell;
            HasShield = setup.HasShield;
        }
    }
}

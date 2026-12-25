using System.Collections.Generic;
using ChessRogue.Rules;
using ChessRogue.Rules.Battle;

namespace ChessRogue.View
{
    /// <summary>상대 하나와 싸울 내 말의 자리와 성향. 말 번호는 전투의 말 번호와 같다 (내 말이 앞, 적이 뒤).</summary>
    public sealed class Deployment
    {
        private const int BoardSize = 8;
        private const int Rows = 2;

        // 가운데부터 바깥으로. 킹은 늘 뒷줄 첫 자리에 서서 옆 말이 보호막을 받는다.
        private static readonly int[] Columns = { 3, 4, 2, 5, 1, 6, 0, 7 };

        private readonly Encounter _encounter;
        private readonly UnitSetup[] _army;

        public IReadOnlyList<UnitSetup> Army => _army;

        public Deployment(Encounter encounter)
        {
            _encounter = encounter;
            _army = new UnitSetup[encounter.Army.Count];
            for (int i = 0; i < _army.Length; i++)
            {
                if (encounter.Army[i] == PieceKind.King)
                    PlaceNew(i, 0);
            }
            for (int i = 0; i < _army.Length; i++)
            {
                if (encounter.Army[i] != PieceKind.King)
                    PlaceNew(i, encounter.Army[i] == PieceKind.Pawn ? 1 : 0);
            }
        }

        public bool IsMine(int unit) => unit >= 0 && unit < _army.Length;

        public static bool IsMyZone(Cell cell) => cell.X >= 0 && cell.X < BoardSize && cell.Y >= 0 && cell.Y < Rows;

        /// <summary>내 말을 옮긴다. 다른 내 말이 있으면 자리를 바꾼다. 내 진영 밖이면 그대로 두고 false.</summary>
        public bool Move(int unit, Cell cell)
        {
            if (!IsMyZone(cell))
                return false;
            int other = UnitAt(cell);
            if (other >= 0)
                Set(other, _army[other].Stance, _army[unit].Cell);
            Set(unit, _army[unit].Stance, cell);
            return true;
        }

        public void SetStance(int unit, Stance stance) => Set(unit, stance, _army[unit].Cell);

        public BattleSetup ToSetup()
        {
            var units = new List<UnitSetup>(_army);
            units.AddRange(_encounter.Enemies);
            return new BattleSetup(BoardSize, BoardSize, units, _encounter.Seed);
        }

        private void PlaceNew(int unit, int preferredRow)
        {
            PieceKind kind = _encounter.Army[unit];
            for (int i = 0; i < Rows; i++)
            {
                foreach (int x in Columns)
                {
                    var cell = new Cell(x, (preferredRow + i) % Rows);
                    if (UnitAt(cell) >= 0)
                        continue;
                    _army[unit] = new UnitSetup(Side.Player, kind, DefaultStance(kind), cell);
                    return;
                }
            }
            throw new System.ArgumentException($"내 말은 {BoardSize * Rows}개까지 놓을 수 있다: {_army.Length}개");
        }

        private int UnitAt(Cell cell)
        {
            for (int i = 0; i < _army.Length; i++)
            {
                if (_army[i] != null && _army[i].Cell == cell)
                    return i;
            }
            return -1;
        }

        private void Set(int unit, Stance stance, Cell cell)
        {
            _army[unit] = new UnitSetup(Side.Player, _army[unit].Kind, stance, cell);
        }

        private static Stance DefaultStance(PieceKind kind) => kind switch
        {
            PieceKind.King => Stance.Guard,
            PieceKind.Queen => Stance.Guard,
            PieceKind.Rook => Stance.Escort,
            PieceKind.Bishop => Stance.Escort,
            _ => Stance.Assault,
        };
    }
}

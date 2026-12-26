using System;
using System.Collections.Generic;

namespace ChessRogue.Rules.Battle
{
    /// <summary>판 상태와, 말이 갈 수 있는 칸 · 손해 보는 칸 계산.</summary>
    public sealed class BattleBoard
    {
        /// <summary><see cref="ActionsToCapture"/>에서 어떤 적에게도 닿을 수 없음.</summary>
        public const int Unreachable = int.MaxValue;

        readonly BattleUnit[] _cells;
        readonly BattleUnit[] _units;
        readonly List<Cell> _attackBuffer = new List<Cell>();

        public int Width { get; }
        public int Height { get; }

        /// <summary>잡힌 말도 들어 있다. 자리 번호가 말 번호다.</summary>
        public IReadOnlyList<BattleUnit> Units => _units;

        public BattleBoard(BattleSetup setup)
        {
            Width = setup.Width;
            Height = setup.Height;
            _cells = new BattleUnit[Width * Height];
            _units = new BattleUnit[setup.Units.Count];
            for (int i = 0; i < _units.Length; i++)
            {
                _units[i] = new BattleUnit(i, setup.Units[i]);
                this[_units[i].Cell] = _units[i];
            }
        }

        public BattleUnit this[Cell cell]
        {
            get => _cells[cell.Y * Width + cell.X];
            private set => _cells[cell.Y * Width + cell.X] = value;
        }

        public bool Contains(Cell cell) => cell.X >= 0 && cell.X < Width && cell.Y >= 0 && cell.Y < Height;

        /// <summary>킹 걸음으로 잰 거리.</summary>
        public static int Distance(Cell a, Cell b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

        /// <summary>
        /// 다른 조건이 모두 같을 때 칸을 고르는 순서 (작은 쪽 먼저).
        /// 자기 쪽에서 본 줄로 세어 어느 쪽도 유리하지 않게 한다.
        /// </summary>
        public int TieOrder(Side side, Cell cell) => RowFrom(side, cell) * Width + cell.X;

        public bool IsLastRow(Side side, Cell cell) => RowFrom(side, cell) == Height - 1;

        /// <summary>살아 있는 킹. 없으면 null.</summary>
        public BattleUnit FindKing(Side side)
        {
            foreach (var unit in _units)
            {
                if (unit.IsAlive && unit.Side == side && unit.Kind == PieceKind.King)
                    return unit;
            }
            return null;
        }

        /// <summary>전투를 시작하면 킹 둘레라서 보호막을 받는가. 이미 보호막이 있으면 받지 않는다.</summary>
        public bool GetsKingShield(BattleUnit unit)
        {
            var king = FindKing(unit.Side);
            return king != null && king != unit && !unit.HasShield && Distance(unit.Cell, king.Cell) == 1;
        }

        /// <summary>갈 수 있는 칸. 적이 있는 칸은 잡기(보호막이 있으면 깨기)다.</summary>
        public List<Cell> GetMoves(BattleUnit unit)
        {
            var moves = new List<Cell>();
            CollectAttacks(unit, unit.Cell, _attackBuffer);
            foreach (var cell in _attackBuffer)
            {
                var target = this[cell];
                if (target == null ? unit.Kind != PieceKind.Pawn : target.Side != unit.Side)
                    moves.Add(cell);
            }

            if (unit.Kind == PieceKind.Pawn)
            {
                var one = Ahead(unit.Side, unit.Cell);
                if (Contains(one) && this[one] == null)
                {
                    moves.Add(one);
                    var two = Ahead(unit.Side, one);
                    if (!unit.HasMoved && Contains(two) && this[two] == null)
                        moves.Add(two);
                }
            }
            return moves;
        }

        /// <summary>지금 자리에서 target 칸을 공격하는가.</summary>
        public bool Attacks(BattleUnit unit, Cell target)
        {
            CollectAttacks(unit, unit.Cell, _attackBuffer);
            return _attackBuffer.Contains(target);
        }

        /// <summary>
        /// unit이 destination에 있으면(그 칸의 적은 잡은 것으로 보고) 손해인가 —
        /// 적에게 잡힐 수 있고, 지키는 아군이 없거나 노리는 가장 싼 적이 unit보다 싸다.
        /// 판 끝에 닿는 폰은 퀸이 된 값으로 따진다.
        /// </summary>
        public bool IsLosingAt(BattleUnit unit, Cell destination)
        {
            if (unit.HasShield)
                return false;

            var kindThere = unit.Kind == PieceKind.Pawn && IsLastRow(unit.Side, destination) ? PieceKind.Queen : unit.Kind;
            int value = PieceDef.Of(kindThere).Value;
            var occupant = this[destination];
            this[unit.Cell] = null;
            this[destination] = unit;

            int cheapestAttacker = int.MaxValue;
            bool isGuarded = false;
            foreach (var other in _units)
            {
                if (!other.IsAlive || other == unit || other == occupant || !Attacks(other, destination))
                    continue;
                if (other.Side == unit.Side)
                    isGuarded = true;
                else
                    cheapestAttacker = Math.Min(cheapestAttacker, other.Def.Value);
            }

            this[destination] = occupant;
            this[unit.Cell] = unit;
            return cheapestAttacker != int.MaxValue && (!isGuarded || cheapestAttacker < value);
        }

        /// <summary>
        /// unit이 destination으로 옮기면(그 칸의 적은 잡은 것으로 보고) 그 칸을 노리는 적이 있는가.
        /// 보호막이나 지키는 아군은 따지지 않는다.
        /// </summary>
        public bool IsThreatenedAt(BattleUnit unit, Cell destination)
        {
            var occupant = this[destination];
            this[unit.Cell] = null;
            this[destination] = unit;

            bool isThreatened = false;
            foreach (var other in _units)
            {
                if (other.IsAlive && other.Side != unit.Side && other != occupant && Attacks(other, destination))
                {
                    isThreatened = true;
                    break;
                }
            }

            this[destination] = occupant;
            this[unit.Cell] = unit;
            return isThreatened;
        }

        /// <summary>
        /// unit이 start에서 시작해 적 하나를 공격하기까지 필요한 행동 수. 다른 말은 제자리에 있다고 본다.
        /// 폰이 승급하는 길은 승급한 뒤 두 번 더면 닿는다고 친다.
        /// </summary>
        public int ActionsToCapture(BattleUnit unit, Cell start)
        {
            var steps = new int[_cells.Length];
            var queue = new Queue<Cell>();
            steps[start.Y * Width + start.X] = 1;
            queue.Enqueue(start);

            this[unit.Cell] = null;
            int result = Unreachable;
            while (queue.Count > 0 && result == Unreachable)
            {
                var cell = queue.Dequeue();
                int step = steps[cell.Y * Width + cell.X];
                if (unit.Kind == PieceKind.Pawn && IsLastRow(unit.Side, cell))
                {
                    result = step + 1;
                    break;
                }

                CollectAttacks(unit, cell, _attackBuffer);
                foreach (var attacked in _attackBuffer)
                {
                    var target = this[attacked];
                    if (target == null)
                    {
                        if (unit.Kind != PieceKind.Pawn)
                            Visit(attacked, step + 1);
                    }
                    else if (target.Side != unit.Side)
                    {
                        result = step;
                        break;
                    }
                }

                if (unit.Kind == PieceKind.Pawn)
                {
                    var ahead = Ahead(unit.Side, cell);
                    if (this[ahead] == null)
                        Visit(ahead, step + 1);
                }
            }
            this[unit.Cell] = unit;
            return result;

            void Visit(Cell cell, int step)
            {
                int index = cell.Y * Width + cell.X;
                if (steps[index] != 0)
                    return;
                steps[index] = step;
                queue.Enqueue(cell);
            }
        }

        /// <summary>unit을 옮긴다. 그 칸에 적이 있었으면 잡힌다.</summary>
        internal void Move(BattleUnit unit, Cell destination)
        {
            var target = this[destination];
            if (target != null)
                target.IsAlive = false;
            this[unit.Cell] = null;
            this[destination] = unit;
            unit.Cell = destination;
            unit.HasMoved = true;
        }

        int RowFrom(Side side, Cell cell) => side == Side.Player ? cell.Y : Height - 1 - cell.Y;

        static Cell Ahead(Side side, Cell cell) => new Cell(cell.X, cell.Y + (side == Side.Player ? 1 : -1));

        // unit이 from에 있을 때 공격하는 칸. 아군이 있는 칸도 넣는다 (지키는 칸).
        void CollectAttacks(BattleUnit unit, Cell from, List<Cell> result)
        {
            result.Clear();
            if (unit.Kind == PieceKind.Pawn)
            {
                var ahead = Ahead(unit.Side, from);
                AddIfInside(new Cell(ahead.X - 1, ahead.Y));
                AddIfInside(new Cell(ahead.X + 1, ahead.Y));
                return;
            }

            foreach (var (dx, dy) in unit.Def.Leaps)
                AddIfInside(new Cell(from.X + dx, from.Y + dy));

            foreach (var (dx, dy) in unit.Def.Rides)
            {
                var cell = new Cell(from.X + dx, from.Y + dy);
                while (Contains(cell))
                {
                    result.Add(cell);
                    if (this[cell] != null)
                        break;
                    cell = new Cell(cell.X + dx, cell.Y + dy);
                }
            }

            void AddIfInside(Cell cell)
            {
                if (Contains(cell))
                    result.Add(cell);
            }
        }
    }
}

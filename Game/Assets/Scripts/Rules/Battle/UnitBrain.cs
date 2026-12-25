using System;
using System.Collections.Generic;

namespace ChessRogue.Rules.Battle
{
    /// <summary>성향에 따라 말의 다음 행동을 고른다.</summary>
    public static class UnitBrain
    {
        /// <summary>갈 칸. 적이 있는 칸이면 공격이고, null이면 가만히 있는다.</summary>
        public static Cell? Decide(BattleBoard board, BattleUnit unit, bool isAllOut)
        {
            var king = board.FindKing(unit.Side);
            var stance = isAllOut ? Stance.Assault : EffectiveStance(unit, king);

            var captures = new List<Cell>();
            var quietMoves = new List<Cell>();
            foreach (var cell in board.GetMoves(unit))
                (board[cell] != null ? captures : quietMoves).Add(cell);

            var capture = ChooseCapture(board, unit, stance, king, captures);
            if (capture.HasValue)
                return capture;

            // 모두 돌격은 손해를 따지지 않는다.
            if (!isAllOut)
                quietMoves.RemoveAll(cell => board.IsLosingAt(unit, cell));
            if (quietMoves.Count == 0)
                return null;

            switch (stance)
            {
                case Stance.Assault: return Advance(board, unit, isAllOut, quietMoves);
                case Stance.Guard: return FallBack(board, unit, quietMoves);
                default: return StayByKing(board, unit, king, quietMoves);
            }
        }

        static Stance EffectiveStance(BattleUnit unit, BattleUnit king)
        {
            if (unit.Stance != Stance.Escort)
                return unit.Stance;
            if (king == null)
                return Stance.Assault;
            return king == unit ? Stance.Guard : Stance.Escort;
        }

        static Cell? ChooseCapture(BattleBoard board, BattleUnit unit, Stance stance, BattleUnit king, List<Cell> captures)
        {
            if (stance == Stance.Escort)
            {
                var kingHunters = captures.FindAll(cell => board.Attacks(board[cell], king.Cell));
                if (kingHunters.Count > 0)
                    captures = kingHunters;
                else
                    captures.RemoveAll(IsBadTrade);
            }
            else if (stance == Stance.Guard)
            {
                captures.RemoveAll(IsBadTrade);
            }

            if (captures.Count == 0)
                return null;
            return Best(captures, cell => (
                board[cell].HasShield,
                -board[cell].Def.Value,
                IsLosingAfterAttack(cell),
                board.TieOrder(unit.Side, cell)));

            bool IsBadTrade(Cell cell) =>
                board[cell].Def.Value < unit.Def.Value && IsLosingAfterAttack(cell);

            // 보호막을 깨면 제자리에 남으니 지금 자리로 따진다.
            bool IsLosingAfterAttack(Cell cell) =>
                board.IsLosingAt(unit, board[cell].HasShield ? unit.Cell : cell);
        }

        // 돌격: 적을 공격하기까지 필요한 행동 수, 그다음 가장 가까운 적과의 거리가 줄어드는 칸으로 간다.
        // 폰은 물러날 수 없으니 늘 나아가고, 모두 돌격 때는 줄어들지 않아도 움직인다.
        static Cell? Advance(BattleBoard board, BattleUnit unit, bool isAllOut, List<Cell> quietMoves)
        {
            var best = Best(quietMoves, cell => (Closeness(cell), board.TieOrder(unit.Side, cell)));
            if (isAllOut || unit.Kind == PieceKind.Pawn)
                return best;
            if (Closeness(best).CompareTo(Closeness(unit.Cell)) < 0 || board.IsLosingAt(unit, unit.Cell))
                return best;
            return null;

            (int Actions, int Distance) Closeness(Cell cell) =>
                (board.ActionsToCapture(unit, cell), DistanceToNearestEnemy(board, unit, cell));
        }

        // 수비: 지금 자리가 손해일 때만 처음 자리에서 가까운 칸으로 피한다.
        static Cell? FallBack(BattleBoard board, BattleUnit unit, List<Cell> safeMoves)
        {
            if (!board.IsLosingAt(unit, unit.Cell))
                return null;
            return Best(safeMoves, cell => (BattleBoard.Distance(cell, unit.Home), board.TieOrder(unit.Side, cell)));
        }

        // 호위: 킹에 가까운 칸, 거리가 같으면 적 쪽에 가까운 칸에 선다. 지금 자리가 손해가 아니면 더 나은 칸으로만 옮긴다.
        static Cell? StayByKing(BattleBoard board, BattleUnit unit, BattleUnit king, List<Cell> safeMoves)
        {
            var best = Best(safeMoves, cell => (Post(cell), board.TieOrder(unit.Side, cell)));
            if (board.IsLosingAt(unit, unit.Cell) || Post(best).CompareTo(Post(unit.Cell)) < 0)
                return best;
            return null;

            (int Distance, int Behind) Post(Cell cell) =>
                (BattleBoard.Distance(cell, king.Cell), unit.Side == Side.Player ? -cell.Y : cell.Y);
        }

        static int DistanceToNearestEnemy(BattleBoard board, BattleUnit unit, Cell cell)
        {
            int nearest = int.MaxValue;
            foreach (var other in board.Units)
            {
                if (other.IsAlive && other.Side != unit.Side)
                    nearest = Math.Min(nearest, BattleBoard.Distance(cell, other.Cell));
            }
            return nearest;
        }

        static Cell Best<TKey>(List<Cell> cells, Func<Cell, TKey> keyOf) where TKey : IComparable<TKey>
        {
            var best = cells[0];
            var bestKey = keyOf(best);
            for (int i = 1; i < cells.Count; i++)
            {
                var key = keyOf(cells[i]);
                if (key.CompareTo(bestKey) < 0)
                {
                    best = cells[i];
                    bestKey = key;
                }
            }
            return best;
        }
    }
}

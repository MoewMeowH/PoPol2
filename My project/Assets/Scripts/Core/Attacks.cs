namespace ChessRogue.Core
{
    public static class Attacks
    {
        public static bool InCheck(GameState state, Side side)
        {
            int king = state.FindKing(side);
            return king >= 0 && IsAttacked(state, king, side.Opp());
        }

        // by 쪽 말이 target 칸을 공격하는가 (업그레이드 · 오브젝트 포함)
        public static bool IsAttacked(GameState state, int target, Side by)
        {
            for (int i = 0; i < 64; i++)
            {
                Piece p = state.Cells[i];
                if (p.IsEmpty || p.Side != by)
                    continue;

                if (Attacks1(state, i, p, target))
                    return true;
            }

            return false;
        }

        // from의 말이 target 칸을 공격하는가
        public static bool Attacks1(GameState state, int from, Piece piece, int target)
        {
            int fx = from & 7, fy = from >> 3;
            int dx = (target & 7) - fx;
            int dy = (target >> 3) - fy;
            if (dx == 0 && dy == 0)
                return false;

            if (piece.Kind == PieceKind.Pawn)
            {
                int fwd = piece.Side.Forward();
                if (dy != fwd)
                    return false;
                if (dx == 1 || dx == -1)
                    return true;
                return dx == 0 && state.Upgrades[(int)piece.Side].Has(UpgradeId.PawnCharge);
            }

            PieceDef def = PieceDefs.Get(piece.Kind);
            foreach (Offset o in def.Leaps)
            {
                if (o.Dx == dx && o.Dy == dy)
                    return true;
            }

            if (def.Rides.Length == 0)
                return false;

            bool pierce = dx == 0 && Alekhine.IsMember(state, from);
            foreach (Offset o in def.Rides)
            {
                if (!TryRayDistance(o, dx, dy, out int k))
                    continue;

                if (PathOpen(state, fx, fy, o, k, piece.Side, pierce && o.Dx == 0))
                    return true;
            }

            return false;
        }

        // (dx, dy) = k * o 인 k >= 1을 찾는다
        private static bool TryRayDistance(Offset o, int dx, int dy, out int k)
        {
            k = 0;
            if (o.Dx != 0)
            {
                if (dx % o.Dx != 0)
                    return false;
                k = dx / o.Dx;
            }
            else
            {
                if (dx != 0 || dy % o.Dy != 0)
                    return false;
                k = dy / o.Dy;
            }

            return k >= 1 && dy == k * o.Dy && dx == k * o.Dx;
        }

        // 1..k-1 사이 칸이 열려 있는가. 관통이면 상대 말은 지나가고, 내 말 · 오브젝트는 막는다.
        private static bool PathOpen(GameState state, int fx, int fy, Offset o, int k, Side mover, bool pierce)
        {
            for (int step = 1; step < k; step++)
            {
                int idx = (fy + o.Dy * step) * 8 + fx + o.Dx * step;
                if (state.Objs[idx].Kind != ObjKind.None)
                    return false;

                Piece p = state.Cells[idx];
                if (p.IsEmpty)
                    continue;
                if (pierce && p.Side != mover)
                    continue;
                return false;
            }

            return true;
        }
    }
}

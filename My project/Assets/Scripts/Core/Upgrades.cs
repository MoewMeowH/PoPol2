namespace ChessRogue.Core
{
    public enum UpgradeId : byte
    {
        // 폰 가족 '돌진': 한 칸 앞의 적도 잡는다
        PawnCharge = 0,

        // 룩 가족 '알레킨': 세로 대형 [룩 가족, 룩 가족, 퀸 가족(뒤)]이면 셋이 세로로 관통한다
        Alekhine = 1
    }

    public readonly struct UpgradeSet
    {
        public readonly uint Bits;

        public UpgradeSet(uint bits)
        {
            Bits = bits;
        }

        public bool Has(UpgradeId id) => (Bits & (1u << (int)id)) != 0;

        public UpgradeSet With(UpgradeId id) => new UpgradeSet(Bits | (1u << (int)id));
    }

    public static class Alekhine
    {
        // sq의 말이 알레킨 대형의 일원인가. 대형은 매 수의 현재 판으로 판정한다.
        public static bool IsMember(GameState state, int index)
        {
            Piece piece = state.Cells[index];
            if (piece.IsEmpty || !state.Upgrades[(int)piece.Side].Has(UpgradeId.Alekhine))
                return false;

            int x = index & 7;
            int y = index >> 3;
            Side side = piece.Side;

            // y를 포함하는 세로 3칸 창 [y0, y0 + 2]
            for (int y0 = y - 2; y0 <= y; y0++)
            {
                if (y0 < 0 || y0 + 2 > 7)
                    continue;

                // 퀸 가족은 자기 쪽 뒷줄 방향 끝
                int queenY = side == Side.White ? y0 : y0 + 2;
                bool ok = true;
                for (int yy = y0; yy <= y0 + 2 && ok; yy++)
                {
                    Piece p = state.Cells[yy * 8 + x];
                    if (p.IsEmpty || p.Side != side)
                    {
                        ok = false;
                        break;
                    }

                    Family need = yy == queenY ? Family.Queen : Family.Rook;
                    if ((PieceDefs.Get(p.Kind).Families & need) == 0)
                        ok = false;
                }

                if (ok)
                    return true;
            }

            return false;
        }
    }
}

namespace ChessRogue.Core
{
    // 3회 반복 판정용 위치 해시.
    // 말 배치 · 차례 · 앙파상 · 움직임 여부(캐슬링 · 두 칸 전진에 쓰임) · 오브젝트와 폭탄 타이머 ·
    // 증원까지 남은 턴 · 다음 폭탄 일정까지 남은 턴 · 업그레이드를 넣는다. 절대 턴 번호는 넣지 않는다.
    public static class Zobrist
    {
        private const int KindCount = 9;
        private const int MaxTimer = 16;
        private const int MaxPhase = 16;
        private const int MaxDelay = 64;
        private const int MaxEventIndex = 32;

        private static readonly ulong[] s_Piece = new ulong[KindCount * 2 * 64];
        private static readonly ulong[] s_Moved = new ulong[64];
        private static readonly ulong[] s_Wall = new ulong[64];
        private static readonly ulong[] s_Bomb = new ulong[MaxTimer * 64];
        private static readonly ulong[] s_EnPassant = new ulong[64];
        private static readonly ulong[] s_ReinforcePhase = new ulong[MaxPhase];
        private static readonly ulong[] s_EventIndex = new ulong[MaxEventIndex];
        private static readonly ulong[] s_EventDelay = new ulong[MaxDelay];
        private static readonly ulong[] s_Upgrade = new ulong[2 * 32];
        private static readonly ulong s_BlackToMove;

        static Zobrist()
        {
            ulong seed = 0x9E3779B97F4A7C15UL;
            Fill(s_Piece, ref seed);
            Fill(s_Moved, ref seed);
            Fill(s_Wall, ref seed);
            Fill(s_Bomb, ref seed);
            Fill(s_EnPassant, ref seed);
            Fill(s_ReinforcePhase, ref seed);
            Fill(s_EventIndex, ref seed);
            Fill(s_EventDelay, ref seed);
            Fill(s_Upgrade, ref seed);
            s_BlackToMove = Next(ref seed);
        }

        public static ulong Compute(GameState state)
        {
            ulong h = 0;
            for (int i = 0; i < 64; i++)
            {
                Piece p = state.Cells[i];
                if (!p.IsEmpty)
                {
                    h ^= s_Piece[((int)p.Kind * 2 + (int)p.Side) * 64 + i];
                    if (p.HasMoved && (p.Kind == PieceKind.Pawn || p.Kind == PieceKind.King || p.Kind == PieceKind.Rook))
                        h ^= s_Moved[i];
                }

                Obj o = state.Objs[i];
                if (o.Kind == ObjKind.Wall)
                    h ^= s_Wall[i];
                else if (o.Kind == ObjKind.Bomb)
                    h ^= s_Bomb[Clamp(o.Timer, MaxTimer) * 64 + i];
            }

            if (state.ToMove == Side.Black)
                h ^= s_BlackToMove;

            if (state.EnPassant >= 0)
                h ^= s_EnPassant[state.EnPassant];

            BattleRules rules = state.Rules;
            if (rules.ReinforceEvery > 0)
                h ^= s_ReinforcePhase[Clamp(rules.ReinforceEvery - state.CompletedTurns % rules.ReinforceEvery, MaxPhase)];

            // 일정이 끝났으면 넣지 않는다 (끝난 뒤의 반복은 같은 위치로 본다)
            if (state.NextBombEvent < rules.BombSchedule.Length)
            {
                h ^= s_EventIndex[Clamp(state.NextBombEvent, MaxEventIndex)];
                h ^= s_EventDelay[Clamp(rules.BombSchedule[state.NextBombEvent].Turn - state.CompletedTurns, MaxDelay)];
            }

            for (int side = 0; side < 2; side++)
            {
                uint bits = state.Upgrades[side].Bits;
                for (int b = 0; b < 32 && bits != 0; b++, bits >>= 1)
                {
                    if ((bits & 1) != 0)
                        h ^= s_Upgrade[side * 32 + b];
                }
            }

            return h;
        }

        private static int Clamp(int value, int size) => value < 0 ? 0 : value >= size ? size - 1 : value;

        private static void Fill(ulong[] table, ref ulong seed)
        {
            for (int i = 0; i < table.Length; i++)
                table[i] = Next(ref seed);
        }

        // SplitMix64 — 실행마다 같은 표
        private static ulong Next(ref ulong seed)
        {
            seed += 0x9E3779B97F4A7C15UL;
            ulong z = seed;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}

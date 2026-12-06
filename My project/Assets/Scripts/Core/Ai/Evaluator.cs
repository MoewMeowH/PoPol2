using System;

namespace ChessRogue.Core.Ai
{
    // 정적 평가. 차례인 쪽 관점의 점수 (센티폰). 합법 수 생성을 부르지 않는다.
    public static class Evaluator
    {
        private const int KingInBlastNow = 20000;
        private const int KingInBlastSoon = 3000;

        public static int Evaluate(GameState s, AiPersonality p)
        {
            int score = 0; // 백 관점

            // 킹 거리 항은 가중치가 있을 때만 킹 자리를 찾는다 (없으면 -1 → 그 항을 건너뜀)
            bool kingTerms = p.KingAttackWeight != 0 || p.KingDefenseWeight != 0;
            int whiteKing = -1, blackKing = -1;
            if (kingTerms)
            {
                for (int i = 0; i < 64 && (whiteKing < 0 || blackKing < 0); i++)
                {
                    Piece q = s.Cells[i];
                    if (q.Kind != PieceKind.King)
                        continue;
                    if (q.Side == Side.White)
                        whiteKing = i;
                    else
                        blackKing = i;
                }
            }

            for (int i = 0; i < 64; i++)
            {
                Piece piece = s.Cells[i];
                if (piece.IsEmpty)
                    continue;

                int sign = piece.Side == Side.White ? 1 : -1;
                int x = i & 7, y = i >> 3;
                int v = PieceDefs.Get(piece.Kind).Value;

                if (piece.Kind == PieceKind.Pawn)
                {
                    int advance = piece.Side == Side.White ? y - 1 : 6 - y;
                    v += Math.Max(0, advance) * p.PawnAdvanceWeight;
                }
                else if (piece.Kind == PieceKind.King)
                {
                    v += KingShelter(s, i, piece.Side) * p.KingShelterWeight;
                }
                else
                {
                    // 중앙까지 거리 (0..3)를 뒤집어 가산
                    int dist = Math.Max(Math.Abs(2 * x - 7), Math.Abs(2 * y - 7)) / 2;
                    v += (3 - dist) * p.CenterWeight;

                    if (kingTerms)
                    {
                        bool white = piece.Side == Side.White;
                        int enemyKing = white ? blackKing : whiteKing;
                        int ownKing = white ? whiteKing : blackKing;
                        if (enemyKing >= 0 && p.KingAttackWeight != 0)
                            v += (7 - Chebyshev(i, enemyKing)) * p.KingAttackWeight;
                        if (ownKing >= 0 && p.KingDefenseWeight != 0)
                            v += (7 - Chebyshev(i, ownKing)) * p.KingDefenseWeight;
                    }
                }

                score += sign * v;
            }

            score += BombTerm(s, p);

            return s.ToMove == Side.White ? score : -score;
        }

        private static int Chebyshev(int a, int b) =>
            Math.Max(Math.Abs((a & 7) - (b & 7)), Math.Abs((a >> 3) - (b >> 3)));

        private static int KingShelter(GameState s, int king, Side side)
        {
            int kx = king & 7, ky = king >> 3, n = 0;
            for (int y = ky - 1; y <= ky + 1; y++)
            {
                for (int x = kx - 1; x <= kx + 1; x++)
                {
                    if ((x == kx && y == ky) || !Sq.InBoard(x, y))
                        continue;
                    Piece q = s.Cells[y * 8 + x];
                    if (!q.IsEmpty && q.Side == side)
                        n++;
                }
            }

            return n;
        }

        // 타이머 1 = 이번 턴 끝에 터짐, 2 = 다음 턴 끝. 범위 안 말의 가치를 깎는다 (백 관점).
        private static int BombTerm(GameState s, AiPersonality p)
        {
            int bomb = s.FindBomb();
            if (bomb < 0)
                return 0;

            int timer = s.Objs[bomb].Timer;
            if (timer > 2)
                return 0;

            int percent = timer <= 1 ? p.BombWeight : p.BombWeight / 2;
            int kingPenalty = timer <= 1 ? KingInBlastNow : KingInBlastSoon;
            int bx = bomb & 7, by = bomb >> 3, score = 0;
            for (int y = by - 1; y <= by + 1; y++)
            {
                for (int x = bx - 1; x <= bx + 1; x++)
                {
                    if (!Sq.InBoard(x, y))
                        continue;
                    Piece q = s.Cells[y * 8 + x];
                    if (q.IsEmpty)
                        continue;
                    int loss = q.Kind == PieceKind.King ? kingPenalty : PieceDefs.Get(q.Kind).Value * percent / 100;
                    score += q.Side == Side.White ? -loss : loss;
                }
            }

            return score;
        }
    }
}

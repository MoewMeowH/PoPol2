using System;

namespace ChessRogue.Core
{
    public enum StepResult : byte
    {
        Illegal = 0,
        Continue,
        WhiteWin,
        BlackWin
    }

    // 한 수의 전이. 순서:
    // 1) 말 이동 · 잡기 · 밀기 · 캐슬링 · 승격
    // 2) 적 킹을 잡았으면 즉시 승리 (턴 끝 폭발로 노출된 킹)
    // 3) 둔 쪽 킹이 공격받으면 불법 (턴 끝 효과 전에 판정)
    // 4) 반수 시계
    // 5) 흑이 둔 뒤면 턴 끝: 폭탄 감소 · 폭발 → 킹 폭사 판정 → 증원 → 폭탄 일정
    // 6) 차례 넘김 · 해시
    // 메이트 · 스테일메이트 · 반복 · 50수는 호출자가 Outcome으로 판정한다.
    public static class Transition
    {
        // knownLegal: 같은 상태에서 GenerateLegal로 얻은 수라 자기 킹 검사를 건너뛴다 (탐색용)
        public static StepResult Apply(GameState src, in Move move, GameState dst, bool knownLegal = false)
        {
            src.CopyTo(dst);
            Side mover = src.ToMove;
            bool reversible = ApplyMoveOnly(dst, move);

            if ((move.Flags & MoveFlags.KingCapture) != 0)
                return mover == Side.White ? StepResult.WhiteWin : StepResult.BlackWin;

            if (!knownLegal && Attacks.InCheck(dst, mover))
                return StepResult.Illegal;

            dst.HalfmoveClock = reversible ? dst.HalfmoveClock + 1 : 0;

            if (mover == Side.Black)
            {
                StepResult end = EndOfTurn(dst);
                if (end != StepResult.Continue)
                    return end;
            }

            dst.ToMove = mover.Opp();
            dst.RecomputeHash();
            return StepResult.Continue;
        }

        public static bool IsLegal(GameState src, in Move move, GameState scratch)
        {
            if ((move.Flags & MoveFlags.KingCapture) != 0)
                return true;

            src.CopyTo(scratch);
            ApplyMoveOnly(scratch, move);
            return !Attacks.InCheck(scratch, src.ToMove);
        }

        // 판 위 변화만 적용한다. 되돌릴 수 있는 수(잡기 · 폰 이동이 아닌 수)면 true.
        private static bool ApplyMoveOnly(GameState s, in Move move)
        {
            int from = move.From.Index;
            int to = move.To.Index;
            s.EnPassant = -1;

            if ((move.Flags & MoveFlags.PushBomb) != 0)
            {
                int dirX = Math.Sign(move.To.X - move.From.X);
                int dirY = Math.Sign(move.To.Y - move.From.Y);
                int dest = (move.To.Y + dirY) * 8 + move.To.X + dirX;
                s.Objs[dest] = s.Objs[to];
                s.Objs[to] = default;
                return true;
            }

            Piece mover = s.Cells[from];
            bool reversible = mover.Kind != PieceKind.Pawn;

            ulong mask = move.CaptureMask;
            if (mask != 0)
            {
                reversible = false;
                while (mask != 0)
                {
                    int idx = TrailingZeroCount(mask);
                    s.Cells[idx] = default;
                    mask &= mask - 1;
                }
            }

            s.Cells[from] = default;
            mover.HasMoved = true;

            if ((move.Flags & MoveFlags.Promotion) != 0)
                mover.Kind = PieceKind.Queen;

            s.Cells[to] = mover;

            if ((move.Flags & MoveFlags.DoublePawn) != 0)
                s.EnPassant = (move.From.Y + mover.Side.Forward()) * 8 + move.From.X;

            if ((move.Flags & MoveFlags.Castle) != 0)
            {
                int rank = move.From.Y * 8;
                bool kingSide = move.To.X == 6;
                int rookFrom = rank + (kingSide ? 7 : 0);
                int rookTo = rank + (kingSide ? 5 : 3);
                Piece rook = s.Cells[rookFrom];
                rook.HasMoved = true;
                s.Cells[rookFrom] = default;
                s.Cells[rookTo] = rook;
            }

            return reversible;
        }

        private static StepResult EndOfTurn(GameState s)
        {
            s.CompletedTurns++;

            int bomb = s.FindBomb();
            if (bomb >= 0)
            {
                s.Objs[bomb].Timer--;
                if (s.Objs[bomb].Timer <= 0)
                {
                    // 터진 폭탄은 사라지고, 3×3의 말만 지운다 (성벽은 남음)
                    s.Objs[bomb] = default;
                    int bx = bomb & 7, by = bomb >> 3;
                    int removed = 0;
                    for (int y = by - 1; y <= by + 1; y++)
                    {
                        for (int x = bx - 1; x <= bx + 1; x++)
                        {
                            if (!Sq.InBoard(x, y))
                                continue;
                            int idx = y * 8 + x;
                            if (s.Cells[idx].IsEmpty)
                                continue;
                            s.Cells[idx] = default;
                            removed++;
                        }
                    }

                    if (removed > 0)
                        s.HalfmoveClock = 0;

                    // 둘 다 폭사하면 플레이어 패배
                    if (s.FindKing(Side.White) < 0)
                        return StepResult.BlackWin;
                    if (s.FindKing(Side.Black) < 0)
                        return StepResult.WhiteWin;
                }
            }

            BattleRules rules = s.Rules;
            if (rules.ReinforceEvery > 0 && s.CompletedTurns % rules.ReinforceEvery == 0)
            {
                foreach (Sq sq in rules.ReinforceSquares)
                {
                    if (!s.IsVacant(sq.Index))
                        continue;
                    // 증원 폰은 두 칸 전진 없음
                    s.Cells[sq.Index] = new Piece(PieceKind.Pawn, Side.Black, hasMoved: true);
                    break;
                }
            }

            ReadOnlySpan<BombEvent> schedule = rules.BombSchedule;
            while (s.NextBombEvent < schedule.Length && schedule[s.NextBombEvent].Turn <= s.CompletedTurns)
            {
                BombEvent ev = schedule[s.NextBombEvent++];
                // 판에 폭탄이 있거나 칸이 차 있으면 그 회는 건너뛴다
                if (ev.Turn == s.CompletedTurns && s.FindBomb() < 0 && s.IsVacant(ev.At.Index))
                    s.Objs[ev.At.Index] = new Obj(ObjKind.Bomb, ev.Timer);
            }

            return StepResult.Continue;
        }

        private static int TrailingZeroCount(ulong value)
        {
            int n = 0;
            while ((value & 1) == 0)
            {
                value >>= 1;
                n++;
            }

            return n;
        }
    }
}

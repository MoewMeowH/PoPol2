using System;

namespace ChessRogue.Core
{
    // 의사 합법 수는 이 한 경로에서만 만든다. 정지 탐색은 같은 목록에서 잡는 수만 골라 쓴다.
    public static class MoveGen
    {
        public static void GeneratePseudo(GameState state, MoveList output)
        {
            output.Clear();
            Side side = state.ToMove;
            for (int i = 0; i < 64; i++)
            {
                Piece p = state.Cells[i];
                if (p.IsEmpty || p.Side != side)
                    continue;

                if (p.Kind == PieceKind.Pawn)
                {
                    GeneratePawn(state, i, p, output);
                    continue;
                }

                PieceDef def = PieceDefs.Get(p.Kind);
                foreach (Offset o in def.Leaps)
                    GenerateLeap(state, i, o, output);

                if (def.Rides.Length > 0)
                {
                    bool member = Alekhine.IsMember(state, i);
                    foreach (Offset o in def.Rides)
                    {
                        if (member && o.Dx == 0)
                            GeneratePierceRay(state, i, o, output);
                        else
                            GenerateRay(state, i, o, output);
                    }
                }

                if (p.Kind == PieceKind.King)
                    GenerateCastles(state, i, output);
            }
        }

        // 합법 수 = 의사 합법 수 중 둔 뒤 자기 킹이 공격받지 않는 수. capturesOnly면 잡는 수만.
        public static void GenerateLegal(GameState state, GameState scratch, MoveList pseudo, MoveList output, bool capturesOnly = false)
        {
            GeneratePseudo(state, pseudo);
            output.Clear();
            for (int i = 0; i < pseudo.Count; i++)
            {
                Move m = pseudo[i];
                if (capturesOnly && !m.IsCapture)
                    continue;
                if (Transition.IsLegal(state, m, scratch))
                    output.Add(m);
            }
        }

        private static void GeneratePawn(GameState state, int from, Piece pawn, MoveList output)
        {
            Side side = pawn.Side;
            int fwd = side.Forward();
            int x = from & 7, y = from >> 3;
            Sq fromSq = Sq.FromIndex(from);
            int y1 = y + fwd;
            if (!Sq.InBoard(x, y1))
                return;

            bool charge = state.Upgrades[(int)side].Has(UpgradeId.PawnCharge);
            int ahead = y1 * 8 + x;
            MoveFlags promo = y1 == side.PromotionRank() ? MoveFlags.Promotion : MoveFlags.None;

            if (state.IsVacant(ahead))
            {
                output.Add(new Move(fromSq, Sq.FromIndex(ahead), promo));

                int y2 = y + 2 * fwd;
                if (!pawn.HasMoved && y == side.PawnStartRank() && Sq.InBoard(x, y2) && state.IsVacant(y2 * 8 + x))
                    output.Add(new Move(fromSq, new Sq(x, y2), MoveFlags.DoublePawn));
            }
            else if (charge)
            {
                // 돌진: 한 칸 앞의 적을 잡거나, 앞의 폭탄을 민다 (공격 칸이므로)
                AddPawnAttack(state, from, ahead, side, promo, output);
            }

            for (int dx = -1; dx <= 1; dx += 2)
            {
                int tx = x + dx;
                if (!Sq.InBoard(tx, y1))
                    continue;

                int target = y1 * 8 + tx;
                // 턴 끝에 폭탄이 앙파상 칸에 놓였으면 앙파상 대신 폭탄 밀기
                if (target == state.EnPassant && state.Objs[target].Kind == ObjKind.None)
                {
                    int victim = y * 8 + tx;
                    output.Add(new Move(fromSq, Sq.FromIndex(target), MoveFlags.EnPassant, 1UL << victim));
                    continue;
                }

                AddPawnAttack(state, from, target, side, promo, output);
            }
        }

        private static void AddPawnAttack(GameState state, int from, int target, Side side, MoveFlags promo, MoveList output)
        {
            if (state.Objs[target].Kind == ObjKind.Bomb)
            {
                TryAddPush(state, from, target, output);
                return;
            }

            if (state.Objs[target].Kind != ObjKind.None)
                return;

            Piece victim = state.Cells[target];
            if (victim.IsEmpty || victim.Side == side)
                return;

            output.Add(CaptureMove(from, target, victim, promo));
        }

        private static void GenerateLeap(GameState state, int from, Offset o, MoveList output)
        {
            int tx = (from & 7) + o.Dx, ty = (from >> 3) + o.Dy;
            if (!Sq.InBoard(tx, ty))
                return;

            int target = ty * 8 + tx;
            AddStep(state, from, target, output);
        }

        // 한 칸에 대한 이동 · 잡기 · 밀기. 계속 나아갈 수 있으면(빈칸) true.
        private static bool AddStep(GameState state, int from, int target, MoveList output)
        {
            Obj obj = state.Objs[target];
            if (obj.Kind == ObjKind.Bomb)
            {
                TryAddPush(state, from, target, output);
                return false;
            }

            if (obj.Kind != ObjKind.None)
                return false;

            Piece victim = state.Cells[target];
            if (victim.IsEmpty)
            {
                output.Add(new Move(Sq.FromIndex(from), Sq.FromIndex(target), MoveFlags.None));
                return true;
            }

            if (victim.Side != state.Cells[from].Side)
                output.Add(CaptureMove(from, target, victim, MoveFlags.None));
            return false;
        }

        private static void GenerateRay(GameState state, int from, Offset o, MoveList output)
        {
            int x = from & 7, y = from >> 3;
            for (int step = 1; ; step++)
            {
                int tx = x + o.Dx * step, ty = y + o.Dy * step;
                if (!Sq.InBoard(tx, ty))
                    return;
                if (!AddStep(state, from, ty * 8 + tx, output))
                    return;
            }
        }

        // 알레킨 세로 관통: 첫 적 전의 빈칸은 보통 이동, 적은 모두 잡고 마지막 적 칸에 멈춘다.
        // 내 말 · 오브젝트 · 판 끝에서 멈춘다. 적 킹을 만나면 거기까지 잡는 승리 수.
        private static void GeneratePierceRay(GameState state, int from, Offset o, MoveList output)
        {
            Side side = state.Cells[from].Side;
            Sq fromSq = Sq.FromIndex(from);
            int x = from & 7, y = from >> 3;
            ulong mask = 0;
            int lastEnemy = -1;
            int enemies = 0;

            for (int step = 1; ; step++)
            {
                int tx = x + o.Dx * step, ty = y + o.Dy * step;
                if (!Sq.InBoard(tx, ty))
                    break;

                int idx = ty * 8 + tx;
                Obj obj = state.Objs[idx];
                if (obj.Kind != ObjKind.None)
                {
                    if (enemies == 0 && obj.Kind == ObjKind.Bomb)
                        TryAddPush(state, from, idx, output);
                    break;
                }

                Piece p = state.Cells[idx];
                if (p.IsEmpty)
                {
                    if (enemies == 0)
                        output.Add(new Move(fromSq, Sq.FromIndex(idx), MoveFlags.None));
                    continue;
                }

                if (p.Side == side)
                    break;

                mask |= 1UL << idx;
                enemies++;
                lastEnemy = idx;

                if (p.Kind == PieceKind.King)
                {
                    MoveFlags kingFlags = MoveFlags.Capture | MoveFlags.KingCapture | (enemies > 1 ? MoveFlags.Pierce : MoveFlags.None);
                    output.Add(new Move(fromSq, Sq.FromIndex(idx), kingFlags, mask));
                    return;
                }
            }

            if (enemies > 0)
            {
                MoveFlags flags = MoveFlags.Capture | (enemies > 1 ? MoveFlags.Pierce : MoveFlags.None);
                output.Add(new Move(fromSq, Sq.FromIndex(lastEnemy), flags, mask));
            }
        }

        private static void GenerateCastles(GameState state, int from, MoveList output)
        {
            Side side = state.Cells[from].Side;
            int rank = side.BackRank();
            if (from != rank * 8 + 4)
                return;

            Side enemy = side.Opp();
            if (state.CanCastleRight(side, true)
                && state.IsVacant(rank * 8 + 5) && state.IsVacant(rank * 8 + 6)
                && !Attacks.IsAttacked(state, rank * 8 + 4, enemy)
                && !Attacks.IsAttacked(state, rank * 8 + 5, enemy)
                && !Attacks.IsAttacked(state, rank * 8 + 6, enemy))
            {
                output.Add(new Move(Sq.FromIndex(from), new Sq(6, rank), MoveFlags.Castle));
            }

            if (state.CanCastleRight(side, false)
                && state.IsVacant(rank * 8 + 3) && state.IsVacant(rank * 8 + 2) && state.IsVacant(rank * 8 + 1)
                && !Attacks.IsAttacked(state, rank * 8 + 4, enemy)
                && !Attacks.IsAttacked(state, rank * 8 + 3, enemy)
                && !Attacks.IsAttacked(state, rank * 8 + 2, enemy))
            {
                output.Add(new Move(Sq.FromIndex(from), new Sq(2, rank), MoveFlags.Castle));
            }
        }

        // 폭탄 밀기: 말은 제자리, 폭탄이 (폭탄 - 말) 방향 부호로 1칸. 밀릴 칸이 판 밖 · 말 · 오브젝트면 없음.
        private static void TryAddPush(GameState state, int from, int bomb, MoveList output)
        {
            int dirX = Math.Sign((bomb & 7) - (from & 7));
            int dirY = Math.Sign((bomb >> 3) - (from >> 3));
            int tx = (bomb & 7) + dirX, ty = (bomb >> 3) + dirY;
            if (!Sq.InBoard(tx, ty) || !state.IsVacant(ty * 8 + tx))
                return;

            output.Add(new Move(Sq.FromIndex(from), Sq.FromIndex(bomb), MoveFlags.PushBomb));
        }

        private static Move CaptureMove(int from, int target, Piece victim, MoveFlags extra)
        {
            MoveFlags flags = MoveFlags.Capture | extra;
            if (victim.Kind == PieceKind.King)
                flags |= MoveFlags.KingCapture;
            return new Move(Sq.FromIndex(from), Sq.FromIndex(target), flags, 1UL << target);
        }
    }
}

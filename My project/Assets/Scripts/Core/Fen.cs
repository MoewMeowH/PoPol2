using System;

namespace ChessRogue.Core
{
    // 시험 · 디버그용 FEN 읽기. 요정 말 글자: W = 와지르, H = 나이트라이더.
    // 캐슬링 칸의 글자가 없으면 그 킹 · 룩은 움직인 것으로 본다. 오브젝트는 따로 놓는다.
    public static class Fen
    {
        public const string Start = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1";

        public static GameState Load(string fen)
        {
            string[] parts = fen.Split(' ');
            var s = new GameState();

            string[] rows = parts[0].Split('/');
            for (int r = 0; r < 8; r++)
            {
                int y = 7 - r;
                int x = 0;
                foreach (char c in rows[r])
                {
                    if (char.IsDigit(c))
                    {
                        x += c - '0';
                        continue;
                    }

                    if (!PieceDefs.TryFromLetter(c, out PieceKind kind))
                        throw new FormatException($"Unknown piece letter '{c}'");

                    Side side = char.IsUpper(c) ? Side.White : Side.Black;
                    bool moved = kind != PieceKind.King && kind != PieceKind.Rook
                                 && !(kind == PieceKind.Pawn && y == side.PawnStartRank());
                    s.Cells[y * 8 + x] = new Piece(kind, side, moved);
                    x++;
                }
            }

            s.ToMove = parts.Length > 1 && parts[1] == "b" ? Side.Black : Side.White;

            string castling = parts.Length > 2 ? parts[2] : "-";
            MarkCastling(s, Side.White, castling.IndexOf('K') >= 0, castling.IndexOf('Q') >= 0);
            MarkCastling(s, Side.Black, castling.IndexOf('k') >= 0, castling.IndexOf('q') >= 0);

            if (parts.Length > 3 && parts[3] != "-")
                s.EnPassant = Sq.Parse(parts[3]).Index;

            if (parts.Length > 4)
                s.HalfmoveClock = int.Parse(parts[4]);

            s.RecomputeHash();
            return s;
        }

        private static void MarkCastling(GameState s, Side side, bool kingSide, bool queenSide)
        {
            int rank = side.BackRank();
            for (int x = 0; x < 8; x++)
            {
                int idx = rank * 8 + x;
                Piece p = s.Cells[idx];
                if (p.Side != side || (p.Kind != PieceKind.King && p.Kind != PieceKind.Rook))
                    continue;

                bool keep = (p.Kind == PieceKind.King && x == 4 && (kingSide || queenSide))
                            || (p.Kind == PieceKind.Rook && x == 7 && kingSide)
                            || (p.Kind == PieceKind.Rook && x == 0 && queenSide);
                s.Cells[idx].HasMoved = !keep;
            }

            // 뒷줄 밖의 킹 · 룩은 움직인 것
            for (int i = 0; i < 64; i++)
            {
                Piece p = s.Cells[i];
                if (p.Side == side && (p.Kind == PieceKind.King || p.Kind == PieceKind.Rook) && (i >> 3) != rank)
                    s.Cells[i].HasMoved = true;
            }
        }
    }
}

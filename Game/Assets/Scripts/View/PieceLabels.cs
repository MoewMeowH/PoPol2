using System;
using ChessRogue.Rules.Battle;

namespace ChessRogue.View
{
    /// <summary>임시 그림 대신 쓰는 말 기호, 말과 성향의 이름.</summary>
    public static class PieceLabels
    {
        public static string Symbol(PieceKind kind) => kind switch
        {
            PieceKind.Pawn => "♟",
            PieceKind.Knight => "♞",
            PieceKind.Bishop => "♝",
            PieceKind.Rook => "♜",
            PieceKind.Queen => "♛",
            PieceKind.King => "♚",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };

        public static string Name(PieceKind kind) => kind switch
        {
            PieceKind.Pawn => "폰",
            PieceKind.Knight => "나이트",
            PieceKind.Bishop => "비숍",
            PieceKind.Rook => "룩",
            PieceKind.Queen => "퀸",
            PieceKind.King => "킹",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };

        public static string Name(Stance stance) => stance switch
        {
            Stance.Assault => "돌격",
            Stance.Guard => "수비",
            Stance.Escort => "호위",
            _ => throw new ArgumentOutOfRangeException(nameof(stance), stance, null),
        };
    }
}

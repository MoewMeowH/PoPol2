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

        /// <summary>승급한 말은 처음 종류도 알 수 있게 "퀸이 된 폰"으로 적는다.</summary>
        public static string Name(BoardState.Unit unit) => unit.Kind == unit.FirstKind
            ? Name(unit.Kind)
            : $"{WithSubjectParticle(Name(unit.Kind))} 된 {Name(unit.FirstKind)}";

        /// <summary>받침이 있으면 "이", 없으면 "가"를 붙인다. 한글로 끝나는 낱말만 된다.</summary>
        public static string WithSubjectParticle(string word) =>
            word + ((word[word.Length - 1] - '가') % 28 == 0 ? "가" : "이");

        public static string Name(Stance stance) => stance switch
        {
            Stance.Assault => "돌격",
            Stance.Guard => "수비",
            Stance.Escort => "호위",
            _ => throw new ArgumentOutOfRangeException(nameof(stance), stance, null),
        };
    }
}

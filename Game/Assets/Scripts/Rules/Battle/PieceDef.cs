using System;
using System.Collections.Generic;

namespace ChessRogue.Rules.Battle
{
    /// <summary>
    /// 말 종류의 정의. 폰의 이동(앞으로 가고 대각으로 잡기)은 벡터로 나타낼 수 없어
    /// <see cref="BattleBoard"/>가 따로 다룬다.
    /// </summary>
    public sealed class PieceDef
    {
        static readonly (int Dx, int Dy)[] None = { };
        static readonly (int Dx, int Dy)[] Straight = { (1, 0), (-1, 0), (0, 1), (0, -1) };
        static readonly (int Dx, int Dy)[] Diagonal = { (1, 1), (1, -1), (-1, 1), (-1, -1) };
        static readonly (int Dx, int Dy)[] AllAround =
        {
            (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1),
        };
        static readonly (int Dx, int Dy)[] KnightJumps =
        {
            (1, 2), (2, 1), (2, -1), (1, -2), (-1, -2), (-2, -1), (-2, 1), (-1, 2),
        };

        static readonly PieceDef Pawn = new PieceDef(None, None, speed: 50, value: 1);
        static readonly PieceDef Knight = new PieceDef(KnightJumps, None, speed: 60, value: 3);
        static readonly PieceDef Bishop = new PieceDef(None, Diagonal, speed: 40, value: 3);
        static readonly PieceDef Rook = new PieceDef(None, Straight, speed: 30, value: 5);
        static readonly PieceDef Queen = new PieceDef(None, AllAround, speed: 10, value: 9);
        static readonly PieceDef King = new PieceDef(AllAround, None, speed: 20, value: 4);

        /// <summary>한 번 뛰는 벡터. 사이의 말을 넘는다.</summary>
        public IReadOnlyList<(int Dx, int Dy)> Leaps { get; }

        /// <summary>막힐 때까지 되풀이하는 벡터.</summary>
        public IReadOnlyList<(int Dx, int Dy)> Rides { get; }

        /// <summary>큰 쪽이 라운드에서 먼저 움직인다.</summary>
        public int Speed { get; }

        /// <summary>말 판단과 라운드 제한 뒤 판정에 쓰는 가치.</summary>
        public int Value { get; }

        PieceDef((int Dx, int Dy)[] leaps, (int Dx, int Dy)[] rides, int speed, int value)
        {
            Leaps = leaps;
            Rides = rides;
            Speed = speed;
            Value = value;
        }

        public static PieceDef Of(PieceKind kind)
        {
            switch (kind)
            {
                case PieceKind.Pawn: return Pawn;
                case PieceKind.Knight: return Knight;
                case PieceKind.Bishop: return Bishop;
                case PieceKind.Rook: return Rook;
                case PieceKind.Queen: return Queen;
                case PieceKind.King: return King;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }
    }
}

using System;

namespace ChessRogue.Core
{
    // White = 플레이어, Black = 적
    public enum Side : byte { White = 0, Black = 1 }

    public static class SideExt
    {
        public static Side Opp(this Side side) => side == Side.White ? Side.Black : Side.White;

        // 폰이 나아가는 Y 방향
        public static int Forward(this Side side) => side == Side.White ? 1 : -1;

        public static int BackRank(this Side side) => side == Side.White ? 0 : 7;

        public static int PawnStartRank(this Side side) => side == Side.White ? 1 : 6;

        public static int PromotionRank(this Side side) => side == Side.White ? 7 : 0;
    }

    // 판 좌표. X = 줄(a..h → 0..7), Y = 행(1..8 → 0..7). Y = 0이 백 뒷줄.
    public readonly struct Sq : IEquatable<Sq>
    {
        public readonly sbyte X;
        public readonly sbyte Y;

        public Sq(int x, int y)
        {
            X = (sbyte)x;
            Y = (sbyte)y;
        }

        public int Index => Y * 8 + X;

        public static Sq FromIndex(int index) => new Sq(index & 7, index >> 3);

        public static bool InBoard(int x, int y) => (uint)x < 8 && (uint)y < 8;

        // "e4" 형식
        public static Sq Parse(string text) => new Sq(text[0] - 'a', text[1] - '1');

        public bool Equals(Sq other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is Sq other && Equals(other);
        public override int GetHashCode() => Index;
        public static bool operator ==(Sq a, Sq b) => a.Equals(b);
        public static bool operator !=(Sq a, Sq b) => !a.Equals(b);

        public override string ToString() => $"{(char)('a' + X)}{Y + 1}";
    }
}

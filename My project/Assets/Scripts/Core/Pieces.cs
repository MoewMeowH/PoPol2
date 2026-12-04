using System;

namespace ChessRogue.Core
{
    // 업그레이드는 가족 단위로 붙는다. 요정 말은 기본 말 가족에 속한다.
    [Flags]
    public enum Family : byte
    {
        None = 0,
        Pawn = 1,
        Knight = 2,
        Bishop = 4,
        Rook = 8,
        Queen = 16,
        King = 32
    }

    // 교체는 한 번에 한 급 위까지
    public enum Tier : byte { PawnTier = 0, Low = 1, Mid = 2, High = 3, Top = 4 }

    public enum PieceKind : byte
    {
        None = 0,
        Pawn,
        Knight,
        Bishop,
        Rook,
        Queen,
        King,
        Wazir,
        Nightrider
    }

    public readonly struct Offset
    {
        public readonly sbyte Dx;
        public readonly sbyte Dy;

        public Offset(int dx, int dy)
        {
            Dx = (sbyte)dx;
            Dy = (sbyte)dy;
        }
    }

    // 생성 뒤 바뀌지 않는 말 정의. 백그라운드 탐색과 공유한다.
    public sealed class PieceDef
    {
        private readonly Offset[] m_Leaps;
        private readonly Offset[] m_Rides;

        public PieceKind Kind { get; }
        public Family Families { get; }
        public Tier Tier { get; }
        public int Value { get; }
        public bool Royal { get; }
        public char Letter { get; }

        // 한 번 뛰는 벡터 (막는 말을 넘는다)
        public ReadOnlySpan<Offset> Leaps => m_Leaps;

        // 막힐 때까지 반복하는 벡터
        public ReadOnlySpan<Offset> Rides => m_Rides;

        public PieceDef(PieceKind kind, Family families, Tier tier, int value, bool royal, char letter, Offset[] leaps, Offset[] rides)
        {
            Kind = kind;
            Families = families;
            Tier = tier;
            Value = value;
            Royal = royal;
            Letter = letter;
            m_Leaps = (Offset[])leaps.Clone();
            m_Rides = (Offset[])rides.Clone();
        }
    }

    public static class PieceDefs
    {
        private static readonly PieceDef[] s_Defs = Build();

        public static PieceDef Get(PieceKind kind) => s_Defs[(int)kind];

        public static bool TryFromLetter(char letter, out PieceKind kind)
        {
            char upper = char.ToUpperInvariant(letter);
            for (int i = 1; i < s_Defs.Length; i++)
            {
                if (s_Defs[i].Letter == upper)
                {
                    kind = s_Defs[i].Kind;
                    return true;
                }
            }

            kind = PieceKind.None;
            return false;
        }

        private static PieceDef[] Build()
        {
            var none = new Offset[0];
            var orth = new[] { new Offset(1, 0), new Offset(-1, 0), new Offset(0, 1), new Offset(0, -1) };
            var diag = new[] { new Offset(1, 1), new Offset(1, -1), new Offset(-1, 1), new Offset(-1, -1) };
            var all8 = new[]
            {
                new Offset(1, 0), new Offset(-1, 0), new Offset(0, 1), new Offset(0, -1),
                new Offset(1, 1), new Offset(1, -1), new Offset(-1, 1), new Offset(-1, -1)
            };
            var knight = new[]
            {
                new Offset(1, 2), new Offset(2, 1), new Offset(2, -1), new Offset(1, -2),
                new Offset(-1, -2), new Offset(-2, -1), new Offset(-2, 1), new Offset(-1, 2)
            };

            var defs = new PieceDef[9];
            defs[(int)PieceKind.None] = new PieceDef(PieceKind.None, Family.None, Tier.PawnTier, 0, false, '.', none, none);
            // 폰 이동은 규칙 코드가 따로 처리한다
            defs[(int)PieceKind.Pawn] = new PieceDef(PieceKind.Pawn, Family.Pawn, Tier.PawnTier, 100, false, 'P', none, none);
            defs[(int)PieceKind.Knight] = new PieceDef(PieceKind.Knight, Family.Knight, Tier.Mid, 300, false, 'N', knight, none);
            defs[(int)PieceKind.Bishop] = new PieceDef(PieceKind.Bishop, Family.Bishop, Tier.Mid, 320, false, 'B', none, diag);
            defs[(int)PieceKind.Rook] = new PieceDef(PieceKind.Rook, Family.Rook, Tier.High, 500, false, 'R', none, orth);
            defs[(int)PieceKind.Queen] = new PieceDef(PieceKind.Queen, Family.Queen, Tier.Top, 900, false, 'Q', none, all8);
            defs[(int)PieceKind.King] = new PieceDef(PieceKind.King, Family.King, Tier.Top, 0, true, 'K', all8, none);
            defs[(int)PieceKind.Wazir] = new PieceDef(PieceKind.Wazir, Family.Rook, Tier.Low, 150, false, 'W', orth, none);
            defs[(int)PieceKind.Nightrider] = new PieceDef(PieceKind.Nightrider, Family.Knight, Tier.High, 500, false, 'H', none, knight);
            return defs;
        }
    }

    public struct Piece
    {
        public PieceKind Kind;
        public Side Side;
        public bool HasMoved;

        // 플레이어 명단 번호 (0..15). 적 · 증원 말은 -1.
        public short RosterId;

        public bool IsEmpty => Kind == PieceKind.None;

        public Piece(PieceKind kind, Side side, bool hasMoved = false, short rosterId = -1)
        {
            Kind = kind;
            Side = side;
            HasMoved = hasMoved;
            RosterId = rosterId;
        }
    }

    public enum ObjKind : byte { None = 0, Wall = 1, Bomb = 2 }

    public struct Obj
    {
        public ObjKind Kind;

        // 폭탄: 남은 턴 수 (턴 끝마다 1 감소, 0이면 폭발)
        public sbyte Timer;

        public Obj(ObjKind kind, int timer = 0)
        {
            Kind = kind;
            Timer = (sbyte)timer;
        }
    }
}

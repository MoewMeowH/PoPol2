using System;

namespace ChessRogue.Core
{
    [Flags]
    public enum MoveFlags : ushort
    {
        None = 0,
        Capture = 1 << 0,
        DoublePawn = 1 << 1,
        EnPassant = 1 << 2,
        Castle = 1 << 3,
        Promotion = 1 << 4,

        // 알레킨 관통: CaptureMask의 적을 모두 잡고 To(마지막 적 칸)에 멈춘다
        Pierce = 1 << 5,

        // 말은 제자리, To의 폭탄이 (From → To 방향 부호)로 1칸 밀린다
        PushBomb = 1 << 6,

        // 적 킹을 잡는 수 (턴 끝 폭발로 노출된 킹에서만 생긴다). 즉시 승리.
        KingCapture = 1 << 7
    }

    public readonly struct Move : IEquatable<Move>
    {
        public readonly Sq From;
        public readonly Sq To;
        public readonly MoveFlags Flags;

        // 이 수로 지워지는 칸 (일반 잡기는 To 한 칸, 앙파상은 잡힌 폰 칸, 관통은 경로의 적 전부)
        public readonly ulong CaptureMask;

        public Move(Sq from, Sq to, MoveFlags flags, ulong captureMask = 0)
        {
            From = from;
            To = to;
            Flags = flags;
            CaptureMask = captureMask;
        }

        public bool IsCapture => (Flags & (MoveFlags.Capture | MoveFlags.EnPassant | MoveFlags.KingCapture)) != 0;

        public bool Equals(Move other) =>
            From == other.From && To == other.To && Flags == other.Flags && CaptureMask == other.CaptureMask;

        public override bool Equals(object obj) => obj is Move other && Equals(other);

        public override int GetHashCode() => (From.Index * 64 + To.Index) ^ ((int)Flags << 12) ^ CaptureMask.GetHashCode();

        public override string ToString() => $"{From}{To}{(Flags != MoveFlags.None ? $"[{Flags}]" : "")}";
    }

    // 탐색 중 할당을 피하기 위한 수 목록 (꽉 차면 두 배로 늘린다)
    public sealed class MoveList
    {
        private Move[] m_Moves;

        public int Count { get; private set; }

        public MoveList(int capacity = 256)
        {
            m_Moves = new Move[capacity];
        }

        public Move this[int index] => m_Moves[index];

        public void Clear() => Count = 0;

        public void Add(in Move move)
        {
            if (Count == m_Moves.Length)
                Array.Resize(ref m_Moves, m_Moves.Length * 2);
            m_Moves[Count++] = move;
        }

        public void Swap(int a, int b)
        {
            Move t = m_Moves[a];
            m_Moves[a] = m_Moves[b];
            m_Moves[b] = t;
        }

        public bool Contains(in Move move)
        {
            for (int i = 0; i < Count; i++)
            {
                if (m_Moves[i].Equals(move))
                    return true;
            }

            return false;
        }
    }
}

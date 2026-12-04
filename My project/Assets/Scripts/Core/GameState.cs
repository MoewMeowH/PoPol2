using System;

namespace ChessRogue.Core
{
    // 폭탄 등장 일정 한 항목. Turn = 끝난 턴 수(CompletedTurns)가 이 값이 되는 턴 끝에 놓인다.
    public readonly struct BombEvent
    {
        public readonly int Turn;
        public readonly Sq At;
        public readonly sbyte Timer;

        public BombEvent(int turn, Sq at, int timer)
        {
            Turn = turn;
            At = at;
            Timer = (sbyte)timer;
        }
    }

    // 전투 규칙. 생성 뒤 바뀌지 않고 탐색 사본과 공유한다.
    public sealed class BattleRules
    {
        public static readonly BattleRules Empty = new BattleRules(new BombEvent[0], 0, new Sq[0]);

        private readonly BombEvent[] m_BombSchedule;
        private readonly Sq[] m_ReinforceSquares;

        public ReadOnlySpan<BombEvent> BombSchedule => m_BombSchedule;

        // 0이면 증원 없음. 끝난 턴 수가 이 값의 배수인 턴 끝에 흑 폰 하나
        public int ReinforceEvery { get; }

        // 증원 폰을 놓을 칸 (앞부터 첫 빈칸)
        public ReadOnlySpan<Sq> ReinforceSquares => m_ReinforceSquares;

        public BattleRules(BombEvent[] bombSchedule, int reinforceEvery, Sq[] reinforceSquares)
        {
            m_BombSchedule = (BombEvent[])bombSchedule.Clone();
            Array.Sort(m_BombSchedule, (a, b) => a.Turn.CompareTo(b.Turn));
            ReinforceEvery = reinforceEvery;
            m_ReinforceSquares = (Sq[])reinforceSquares.Clone();
        }
    }

    // 전투 한 판의 상태. 탐색은 깊이별 사본(CopyTo)으로 다룬다.
    public sealed class GameState
    {
        public readonly Piece[] Cells = new Piece[64];
        public readonly Obj[] Objs = new Obj[64];
        public readonly UpgradeSet[] Upgrades = new UpgradeSet[2];

        public Side ToMove;

        // 앙파상으로 잡을 수 있는 칸의 인덱스, 없으면 -1
        public int EnPassant = -1;

        // 흑이 둔 뒤 턴 끝 처리를 마친 횟수
        public int CompletedTurns;

        // 50수 규칙용 반수 시계 (잡기 · 폰 이동 · 폭발로 말 제거 시 0)
        public int HalfmoveClock;

        // 다음에 볼 폭탄 일정 항목
        public int NextBombEvent;

        public BattleRules Rules = BattleRules.Empty;

        public ulong Hash;

        public void CopyTo(GameState dst)
        {
            Array.Copy(Cells, dst.Cells, 64);
            Array.Copy(Objs, dst.Objs, 64);
            dst.Upgrades[0] = Upgrades[0];
            dst.Upgrades[1] = Upgrades[1];
            dst.ToMove = ToMove;
            dst.EnPassant = EnPassant;
            dst.CompletedTurns = CompletedTurns;
            dst.HalfmoveClock = HalfmoveClock;
            dst.NextBombEvent = NextBombEvent;
            dst.Rules = Rules;
            dst.Hash = Hash;
        }

        public GameState Clone()
        {
            var copy = new GameState();
            CopyTo(copy);
            return copy;
        }

        public Piece At(Sq sq) => Cells[sq.Index];

        // 빈칸 = 말도 오브젝트도 없음
        public bool IsVacant(int index) => Cells[index].IsEmpty && Objs[index].Kind == ObjKind.None;

        public int FindKing(Side side)
        {
            for (int i = 0; i < 64; i++)
            {
                Piece p = Cells[i];
                if (p.Kind == PieceKind.King && p.Side == side)
                    return i;
            }

            return -1;
        }

        public int FindBomb()
        {
            for (int i = 0; i < 64; i++)
            {
                if (Objs[i].Kind == ObjKind.Bomb)
                    return i;
            }

            return -1;
        }

        // 캐슬링 권리는 판에서 바로 읽는다: 킹과 룩(종류가 정확히 Rook)이 원래 자리에서 안 움직였는가
        public bool CanCastleRight(Side side, bool kingSide)
        {
            int rank = side.BackRank();
            Piece king = Cells[rank * 8 + 4];
            if (king.Kind != PieceKind.King || king.Side != side || king.HasMoved)
                return false;

            Piece rook = Cells[rank * 8 + (kingSide ? 7 : 0)];
            return rook.Kind == PieceKind.Rook && rook.Side == side && !rook.HasMoved;
        }

        public void RecomputeHash()
        {
            Hash = Zobrist.Compute(this);
        }
    }

    // 3회 반복 판정용 위치 해시 기록. 탐색은 경로를 Push/Pop 한다.
    public sealed class RepetitionHistory
    {
        private ulong[] m_Hashes;

        public int Count { get; private set; }

        public RepetitionHistory(int capacity = 256)
        {
            m_Hashes = new ulong[Math.Max(16, capacity)];
        }

        public void Clear() => Count = 0;

        public void Push(ulong hash)
        {
            if (Count == m_Hashes.Length)
                Array.Resize(ref m_Hashes, m_Hashes.Length * 2);
            m_Hashes[Count++] = hash;
        }

        public void Pop() => Count--;

        // 마지막 window개(되돌릴 수 없는 수 뒤의 위치들) 안에서 hash가 나온 횟수
        public int CountOf(ulong hash, int window)
        {
            int n = 0;
            int start = Math.Max(0, Count - window);
            for (int i = Count - 1; i >= start; i--)
            {
                if (m_Hashes[i] == hash)
                    n++;
            }

            return n;
        }

        public RepetitionHistory Clone(int extraCapacity)
        {
            var copy = new RepetitionHistory(Count + extraCapacity);
            Array.Copy(m_Hashes, copy.m_Hashes, Count);
            copy.Count = Count;
            return copy;
        }
    }
}

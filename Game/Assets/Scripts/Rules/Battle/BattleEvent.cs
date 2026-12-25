using System.Collections.Generic;

namespace ChessRogue.Rules.Battle
{
    public enum WaitReason
    {
        /// <summary>스스로 가만히 있었다.</summary>
        Held,

        /// <summary>킹이 잡혀 한 번 쉬었다.</summary>
        Stunned,
    }

    public enum EndReason
    {
        /// <summary>한쪽 전멸</summary>
        Wipeout,

        /// <summary>라운드 제한 뒤 남은 말의 가치로 판정</summary>
        Judged,
    }

    /// <summary>전투에서 일어난 일 하나. 화면은 이 목록만 차례로 재생한다.</summary>
    public abstract class BattleEvent
    {
    }

    /// <summary>라운드 시작. Order는 이번 라운드의 행동 순서이고, 차례 전에 잡힌 말은 사건 없이 넘어간다.</summary>
    public sealed class RoundStarted : BattleEvent
    {
        /// <summary>1부터</summary>
        public int Round { get; }
        public IReadOnlyList<int> Order { get; }

        public RoundStarted(int round, IReadOnlyList<int> order)
        {
            Round = round;
            Order = order;
        }
    }

    /// <summary>전투 시작 때 킹 둘레라서 보호막을 받았다. 첫 RoundStarted보다 앞에 나온다.</summary>
    public sealed class ShieldGranted : BattleEvent
    {
        public int UnitId { get; }

        public ShieldGranted(int unitId)
        {
            UnitId = unitId;
        }
    }

    public sealed class Moved : BattleEvent
    {
        public int UnitId { get; }
        public Cell From { get; }
        public Cell To { get; }

        public Moved(int unitId, Cell from, Cell to)
        {
            UnitId = unitId;
            From = from;
            To = to;
        }
    }

    /// <summary>To에 있던 Target을 잡고 그 칸으로 옮겼다.</summary>
    public sealed class Captured : BattleEvent
    {
        public int UnitId { get; }
        public int TargetId { get; }
        public Cell From { get; }
        public Cell To { get; }

        public Captured(int unitId, int targetId, Cell from, Cell to)
        {
            UnitId = unitId;
            TargetId = targetId;
            From = from;
            To = to;
        }
    }

    /// <summary>Target의 보호막만 사라지고, 공격한 말은 제자리에 남았다.</summary>
    public sealed class ShieldBroken : BattleEvent
    {
        public int UnitId { get; }
        public int TargetId { get; }

        public ShieldBroken(int unitId, int targetId)
        {
            UnitId = unitId;
            TargetId = targetId;
        }
    }

    /// <summary>판 끝에 닿아 이 전투 동안 Kind가 됐다. Moved · Captured 바로 뒤에 나온다.</summary>
    public sealed class Promoted : BattleEvent
    {
        public int UnitId { get; }
        public PieceKind Kind { get; }

        public Promoted(int unitId, PieceKind kind)
        {
            UnitId = unitId;
            Kind = kind;
        }
    }

    public sealed class Waited : BattleEvent
    {
        public int UnitId { get; }
        public WaitReason Reason { get; }

        public Waited(int unitId, WaitReason reason)
        {
            UnitId = unitId;
            Reason = reason;
        }
    }

    /// <summary>
    /// Side의 킹이 잡혔다. 그쪽 말의 남은 보호막이 사라지고 다음 행동을 한 번 쉰다.
    /// 킹을 잡은 Captured(승급했으면 Promoted) 뒤에 나온다.
    /// </summary>
    public sealed class KingFell : BattleEvent
    {
        public Side Side { get; }
        public IReadOnlyList<int> LostShields { get; }
        public IReadOnlyList<int> Stunned { get; }

        public KingFell(Side side, IReadOnlyList<int> lostShields, IReadOnlyList<int> stunned)
        {
            Side = side;
            LostShields = lostShields;
            Stunned = stunned;
        }
    }

    /// <summary>모두 돌격이 시작됐다. 다음 RoundStarted보다 앞에 나오고 전투 끝까지 이어진다.</summary>
    public sealed class AllOutStarted : BattleEvent
    {
    }

    /// <summary>늘 마지막 사건.</summary>
    public sealed class BattleEnded : BattleEvent
    {
        /// <summary>null이면 무승부</summary>
        public Side? Winner { get; }
        public EndReason Reason { get; }
        public int Rounds { get; }

        public BattleEnded(Side? winner, EndReason reason, int rounds)
        {
            Winner = winner;
            Reason = reason;
            Rounds = rounds;
        }
    }

    public sealed class BattleResult
    {
        public BattleSetup Setup { get; }
        public IReadOnlyList<BattleEvent> Events { get; }
        public BattleEnded End { get; }

        public BattleResult(BattleSetup setup, IReadOnlyList<BattleEvent> events, BattleEnded end)
        {
            Setup = setup;
            Events = events;
            End = end;
        }
    }
}

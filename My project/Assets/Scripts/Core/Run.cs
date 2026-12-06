using System;
using System.Collections.Generic;

namespace ChessRogue.Core
{
    public readonly struct RosterEntry
    {
        public readonly short Id;
        public readonly PieceKind Kind;
        public readonly Sq Start;

        public RosterEntry(short id, PieceKind kind, Sq start)
        {
            Id = id;
            Kind = kind;
            Start = start;
        }
    }

    public enum RunStage : byte
    {
        Battle = 0,   // 일반 · 엘리트 전투 (CurrentRoom.Kind로 구분)
        Reward = 1,
        Boss = 2,     // 보스 '성주'
        Victory = 3,
        Defeat = 4,
        Map = 5,      // 이번 층의 방 카드 고르기
        Event = 6
    }

    // 판 진행 상태. 메인 스레드에서만 다룬다. 진행 필드는 RunFlow만 바꾼다.
    public sealed class RunState
    {
        public readonly RosterEntry[] Roster = new RosterEntry[16];
        public UpgradeSet Upgrades;
        public RunStage Stage;
        public readonly int Seed;

        public ActMap Map { get; internal set; }

        // 0~7 = 층 번호, ActMap.Floors = 보스
        public int Floor { get; internal set; }

        // 지금 들어온 방 (이벤트면 실제로 연 이벤트 — 화약고가 대장간으로 바뀐 경우 대장간)
        public Room CurrentRoom { get; internal set; }

        // 이번 보상에서 남은 고르기 수
        public int PendingPicks { get; internal set; }

        // 화약고: 다음 일반 · 엘리트 전투에 걸릴 효과 (대기)
        public bool PowderKeg { get; internal set; }

        // 화약고: 지금 전투에 걸린 효과 (이기면 보상 하나 더)
        public bool PowderKegInBattle { get; internal set; }

        public RunState(int seed)
        {
            Seed = seed;
            PieceKind[] back =
            {
                PieceKind.Rook, PieceKind.Knight, PieceKind.Bishop, PieceKind.Queen,
                PieceKind.King, PieceKind.Bishop, PieceKind.Knight, PieceKind.Rook
            };

            for (int x = 0; x < 8; x++)
            {
                Roster[x] = new RosterEntry((short)x, back[x], new Sq(x, 0));
                Roster[8 + x] = new RosterEntry((short)(8 + x), PieceKind.Pawn, new Sq(x, 1));
            }
        }
    }

    public enum RewardKind : byte { Upgrade, Swap }

    public readonly struct RewardOption : IEquatable<RewardOption>
    {
        public readonly RewardKind Kind;
        public readonly UpgradeId Upgrade;
        public readonly short RosterId;
        public readonly PieceKind To;

        private RewardOption(RewardKind kind, UpgradeId upgrade, short rosterId, PieceKind to)
        {
            Kind = kind;
            Upgrade = upgrade;
            RosterId = rosterId;
            To = to;
        }

        public static RewardOption ForUpgrade(UpgradeId id) => new RewardOption(RewardKind.Upgrade, id, -1, PieceKind.None);

        public static RewardOption ForSwap(short rosterId, PieceKind to) => new RewardOption(RewardKind.Swap, default, rosterId, to);

        public bool Equals(RewardOption other) =>
            Kind == other.Kind && Upgrade == other.Upgrade && RosterId == other.RosterId && To == other.To;

        public override bool Equals(object obj) => obj is RewardOption other && Equals(other);

        public override int GetHashCode() => ((int)Kind << 24) ^ ((int)Upgrade << 16) ^ (RosterId << 8) ^ (int)To;
    }

    public static class Rewards
    {
        // 프로토 교체 풀 (한 급 위): 폰 → 와지르, 나이트 · 비숍 → 나이트라이더. 킹 제외.
        private static readonly (PieceKind from, PieceKind to)[] s_SwapPool =
        {
            (PieceKind.Pawn, PieceKind.Wazir),
            (PieceKind.Knight, PieceKind.Nightrider),
            (PieceKind.Bishop, PieceKind.Nightrider)
        };

        private static readonly UpgradeId[] s_Upgrades = { UpgradeId.PawnCharge, UpgradeId.Alekhine };

        // 후보: 아직 없는 업그레이드 각각, 교체 종류별 하나(대상 말은 무작위). 중복 없이 최대 maxCount개.
        public static RewardOption[] Roll(RunState run, Random rng, int maxCount = 3)
        {
            var candidates = new List<RewardOption>();
            foreach (UpgradeId id in s_Upgrades)
            {
                if (!run.Upgrades.Has(id))
                    candidates.Add(RewardOption.ForUpgrade(id));
            }

            AddSwapCandidates(run, rng, candidates);

            // 부분 섞기로 앞에서 maxCount개
            int count = Math.Min(maxCount, candidates.Count);
            for (int i = 0; i < count; i++)
            {
                int j = i + rng.Next(candidates.Count - i);
                RewardOption t = candidates[i];
                candidates[i] = candidates[j];
                candidates[j] = t;
            }

            return candidates.GetRange(0, count).ToArray();
        }

        // 대장간: 교체 종류 하나를 고르고(같은 확률) 그 종류의 대상 말 하나 (Roll과 같은 풀)
        public static bool TryRollSwap(RunState run, Random rng, out RewardOption option)
        {
            var candidates = new List<RewardOption>();
            AddSwapCandidates(run, rng, candidates);
            if (candidates.Count == 0)
            {
                option = default;
                return false;
            }

            option = candidates[rng.Next(candidates.Count)];
            return true;
        }

        private static void AddSwapCandidates(RunState run, Random rng, List<RewardOption> output)
        {
            var eligible = new List<short>();
            foreach (var (from, to) in s_SwapPool)
            {
                eligible.Clear();
                foreach (RosterEntry e in run.Roster)
                {
                    if (e.Kind == from)
                        eligible.Add(e.Id);
                }

                if (eligible.Count > 0)
                    output.Add(RewardOption.ForSwap(eligible[rng.Next(eligible.Count)], to));
            }
        }

        // 적용 시 자격을 다시 확인한다
        public static bool TryApply(RunState run, RewardOption option)
        {
            if (option.Kind == RewardKind.Upgrade)
            {
                if (run.Upgrades.Has(option.Upgrade))
                    return false;
                run.Upgrades = run.Upgrades.With(option.Upgrade);
                return true;
            }

            for (int i = 0; i < run.Roster.Length; i++)
            {
                RosterEntry e = run.Roster[i];
                if (e.Id != option.RosterId)
                    continue;
                if (!IsAllowedSwap(e.Kind, option.To))
                    return false;
                run.Roster[i] = new RosterEntry(e.Id, option.To, e.Start);
                return true;
            }

            return false;
        }

        public static bool IsAllowedSwap(PieceKind from, PieceKind to)
        {
            if (from == PieceKind.King || to == PieceKind.King)
                return false;
            return (int)PieceDefs.Get(to).Tier == (int)PieceDefs.Get(from).Tier + 1;
        }
    }

    // 화면에 띄운 선택 목록 하나를 가리킨다. 판이 바뀌거나 새 목록이 뜨면 지난 토큰은 무효.
    public readonly struct ChoiceToken : IEquatable<ChoiceToken>
    {
        public readonly int RunId;
        public readonly int Revision;

        public ChoiceToken(int runId, int revision)
        {
            RunId = runId;
            Revision = revision;
        }

        public bool Equals(ChoiceToken other) => RunId == other.RunId && Revision == other.Revision;

        public override bool Equals(object obj) => obj is ChoiceToken other && Equals(other);

        public override int GetHashCode() => (RunId * 397) ^ Revision;

        public static bool operator ==(ChoiceToken a, ChoiceToken b) => a.Equals(b);

        public static bool operator !=(ChoiceToken a, ChoiceToken b) => !a.Equals(b);
    }

    public enum EventAction : byte { Skip, ForgeSwap, PowderKegAccept }

    public readonly struct EventOption
    {
        public readonly EventAction Action;

        // ForgeSwap일 때만
        public readonly RewardOption Swap;

        private EventOption(EventAction action, RewardOption swap)
        {
            Action = action;
            Swap = swap;
        }

        public static EventOption Skip() => new EventOption(EventAction.Skip, default);

        public static EventOption ForgeSwap(RewardOption swap) => new EventOption(EventAction.ForgeSwap, swap);

        public static EventOption AcceptPowderKeg() => new EventOption(EventAction.PowderKegAccept, default);
    }

    // 시작할 전투 (Def가 null이면 전투 없음)
    public readonly struct BattleLaunch
    {
        public readonly BattleDef Def;
        public readonly int Seed;

        public BattleLaunch(BattleDef def, int seed)
        {
            Def = def;
            Seed = seed;
        }

        public bool HasBattle => Def != null;
    }

    public readonly struct FlowResult
    {
        public readonly bool Accepted;
        public readonly BattleLaunch Launch;

        public FlowResult(bool accepted, BattleLaunch launch)
        {
            Accepted = accepted;
            Launch = launch;
        }

        public static FlowResult Rejected => default;
    }

    // 1막 진행 규칙: 맵 → (전투 → 보상 | 이벤트) → 다음 층 … → 보스 → 결과. 메인 스레드에서만 다룬다.
    // 무작위는 런 시드로 만든 Random 하나 (맵 · 보상 · 이벤트 · 전투 시드). 거절된 요청은 상태도 무작위도 건드리지 않는다.
    public sealed class RunFlow
    {
        private readonly Random m_Rng;
        private readonly int m_RunId;
        private RewardOption[] m_Offers = Array.Empty<RewardOption>();
        private EventOption[] m_EventOptions = Array.Empty<EventOption>();
        private int m_Revision;
        private bool m_ChoiceOpen;

        public RunState Run { get; }
        public ChoiceToken Choice => new ChoiceToken(m_RunId, m_Revision);
        public ReadOnlySpan<RewardOption> Offers => m_Offers;
        public ReadOnlySpan<EventOption> EventOptions => m_EventOptions;

        public RunFlow(int seed, int runId)
        {
            m_Rng = new Random(seed);
            m_RunId = runId;
            Run = new RunState(seed) { Map = MapGen.Generate(m_Rng), Floor = 0, Stage = RunStage.Map };
            OpenChoice();
        }

        public FlowResult SelectRoom(ChoiceToken token, int index)
        {
            if (!CanChoose(token, RunStage.Map) || index < 0 || index >= Run.Map.Floor(Run.Floor).Length)
                return FlowResult.Rejected;

            m_ChoiceOpen = false;
            Room room = Run.Map.Floor(Run.Floor)[index];
            if (room.Kind == RoomKind.Event)
            {
                EnterEvent(room.Event);
                return new FlowResult(true, default);
            }

            Run.CurrentRoom = room;
            BattleDef def = room.Battle;
            Run.PowderKegInBattle = Run.PowderKeg;
            if (Run.PowderKeg)
            {
                Run.PowderKeg = false;
                def = def.WithStartBomb(BattleDefs.PowderKegBomb);
            }

            Run.Stage = RunStage.Battle;
            return new FlowResult(true, Launch(def));
        }

        public FlowResult OnBattleEnded(BattleOutcome outcome)
        {
            if ((Run.Stage != RunStage.Battle && Run.Stage != RunStage.Boss) || outcome == BattleOutcome.Ongoing)
                return FlowResult.Rejected;

            if (outcome != BattleOutcome.WhiteWin)
            {
                Run.PowderKegInBattle = false;
                Run.Stage = RunStage.Defeat;
                return new FlowResult(true, default);
            }

            if (Run.Stage == RunStage.Boss)
            {
                Run.Stage = RunStage.Victory;
                return new FlowResult(true, default);
            }

            Run.PendingPicks = (Run.CurrentRoom.Kind == RoomKind.Elite ? 2 : 1) + (Run.PowderKegInBattle ? 1 : 0);
            Run.PowderKegInBattle = false;
            return new FlowResult(true, RollRewardOrAdvance());
        }

        public FlowResult SelectReward(ChoiceToken token, int index)
        {
            if (!CanChoose(token, RunStage.Reward) || index < 0 || index >= m_Offers.Length)
                return FlowResult.Rejected;
            if (!Rewards.TryApply(Run, m_Offers[index]))
                return FlowResult.Rejected;

            m_ChoiceOpen = false;
            Run.PendingPicks--;
            return new FlowResult(true, RollRewardOrAdvance());
        }

        public FlowResult SelectEventOption(ChoiceToken token, int index)
        {
            if (!CanChoose(token, RunStage.Event) || index < 0 || index >= m_EventOptions.Length)
                return FlowResult.Rejected;

            EventOption option = m_EventOptions[index];
            if (option.Action == EventAction.ForgeSwap && !Rewards.TryApply(Run, option.Swap))
                return FlowResult.Rejected;

            m_ChoiceOpen = false;
            if (option.Action == EventAction.PowderKegAccept)
                Run.PowderKeg = true;

            m_EventOptions = Array.Empty<EventOption>();
            return new FlowResult(true, AdvanceFloor());
        }

        private bool CanChoose(ChoiceToken token, RunStage stage) =>
            m_ChoiceOpen && Run.Stage == stage && token == Choice;

        private void OpenChoice()
        {
            m_Revision++;
            m_ChoiceOpen = true;
        }

        private BattleLaunch Launch(BattleDef def) => new BattleLaunch(def, m_Rng.Next());

        // 화약고 효과가 이미 걸려 있으면 화약고 대신 대장간을 연다 (누적 없음)
        private void EnterEvent(EventId ev)
        {
            if (ev == EventId.PowderKeg && Run.PowderKeg)
                ev = EventId.Forge;

            Run.CurrentRoom = Room.ForEvent(ev);
            if (ev == EventId.PowderKeg)
            {
                m_EventOptions = new[] { EventOption.AcceptPowderKeg(), EventOption.Skip() };
            }
            else
            {
                m_EventOptions = Rewards.TryRollSwap(Run, m_Rng, out RewardOption swap)
                    ? new[] { EventOption.ForgeSwap(swap), EventOption.Skip() }
                    : new[] { EventOption.Skip() };
            }

            Run.Stage = RunStage.Event;
            OpenChoice();
        }

        // 남은 고르기가 있으면 보상을 굴린다. 후보가 없으면 남은 고르기를 버리고 다음 층으로.
        private BattleLaunch RollRewardOrAdvance()
        {
            m_Offers = Run.PendingPicks > 0 ? Rewards.Roll(Run, m_Rng) : Array.Empty<RewardOption>();
            if (m_Offers.Length == 0)
            {
                Run.PendingPicks = 0;
                return AdvanceFloor();
            }

            Run.Stage = RunStage.Reward;
            OpenChoice();
            return default;
        }

        private BattleLaunch AdvanceFloor()
        {
            m_Offers = Array.Empty<RewardOption>();
            Run.Floor++;
            if (Run.Floor < ActMap.Floors)
            {
                Run.Stage = RunStage.Map;
                OpenChoice();
                return default;
            }

            // 화약고는 보스에 적용하지 않는다
            Run.PowderKeg = false;
            Run.Stage = RunStage.Boss;
            return Launch(BattleDefs.Castellan);
        }
    }
}

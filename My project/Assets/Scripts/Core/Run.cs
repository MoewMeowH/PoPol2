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
        Battle = 0,   // 일반 전투 '폰 무리'
        Reward,
        Boss,         // 보스 '성주'
        Victory,
        Defeat
    }

    // 판 진행 상태. 메인 스레드에서만 다룬다.
    public sealed class RunState
    {
        public readonly RosterEntry[] Roster = new RosterEntry[16];
        public UpgradeSet Upgrades;
        public RunStage Stage;
        public readonly int Seed;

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
                    candidates.Add(RewardOption.ForSwap(eligible[rng.Next(eligible.Count)], to));
            }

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
}

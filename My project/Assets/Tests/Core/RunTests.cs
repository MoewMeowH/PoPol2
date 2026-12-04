using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace ChessRogue.Core.Tests
{
    public class RunTests
    {
        [Test]
        public void Roll_ThreeDistinctOptions()
        {
            var run = new RunState(7);
            for (int seed = 0; seed < 50; seed++)
            {
                RewardOption[] options = Rewards.Roll(run, new Random(seed));
                Assert.AreEqual(3, options.Length);
                Assert.AreEqual(3, new HashSet<RewardOption>(options).Count);
            }
        }

        [Test]
        public void Roll_FewerCandidates_ReturnsWhatExists()
        {
            var run = new RunState(7);
            run.Upgrades = run.Upgrades.With(UpgradeId.PawnCharge).With(UpgradeId.Alekhine);
            for (int i = 0; i < 16; i++)
            {
                RosterEntry e = run.Roster[i];
                if (e.Kind == PieceKind.Knight || e.Kind == PieceKind.Bishop)
                    run.Roster[i] = new RosterEntry(e.Id, PieceKind.Nightrider, e.Start);
            }

            RewardOption[] options = Rewards.Roll(run, new Random(1));
            Assert.AreEqual(1, options.Length);
            Assert.AreEqual(RewardKind.Swap, options[0].Kind);
            Assert.AreEqual(PieceKind.Wazir, options[0].To);
        }

        [Test]
        public void Swap_OneTierUpOnly_KingExcluded()
        {
            Assert.IsTrue(Rewards.IsAllowedSwap(PieceKind.Pawn, PieceKind.Wazir));
            Assert.IsTrue(Rewards.IsAllowedSwap(PieceKind.Knight, PieceKind.Nightrider));
            Assert.IsTrue(Rewards.IsAllowedSwap(PieceKind.Bishop, PieceKind.Nightrider));
            Assert.IsFalse(Rewards.IsAllowedSwap(PieceKind.Pawn, PieceKind.Nightrider));
            Assert.IsFalse(Rewards.IsAllowedSwap(PieceKind.King, PieceKind.Queen));
        }

        [Test]
        public void ApplySwap_KeepsStartSquare_AndAppearsNextBattle()
        {
            var run = new RunState(7);
            short pawnId = 8; // a2
            Assert.IsTrue(Rewards.TryApply(run, RewardOption.ForSwap(pawnId, PieceKind.Wazir)));
            Assert.IsFalse(Rewards.TryApply(run, RewardOption.ForSwap(pawnId, PieceKind.Wazir)), "wazir → wazir is not allowed");

            GameState s = BattleSetup.Create(BattleDefs.PawnHorde, run);
            Piece a2 = s.At(Sq.Parse("a2"));
            Assert.AreEqual(PieceKind.Wazir, a2.Kind);
            Assert.AreEqual(pawnId, a2.RosterId);
        }

        [Test]
        public void ApplyUpgrade_Once()
        {
            var run = new RunState(7);
            Assert.IsTrue(Rewards.TryApply(run, RewardOption.ForUpgrade(UpgradeId.Alekhine)));
            Assert.IsFalse(Rewards.TryApply(run, RewardOption.ForUpgrade(UpgradeId.Alekhine)));
            GameState s = BattleSetup.Create(BattleDefs.Castellan, run);
            Assert.IsTrue(s.Upgrades[(int)Side.White].Has(UpgradeId.Alekhine));
            Assert.IsFalse(s.Upgrades[(int)Side.Black].Has(UpgradeId.Alekhine));
        }

        [Test]
        public void PawnHorde_Setup()
        {
            GameState s = BattleSetup.Create(BattleDefs.PawnHorde, new RunState(1));
            int black = 0, white = 0;
            for (int i = 0; i < 64; i++)
            {
                if (s.Cells[i].IsEmpty)
                    continue;
                if (s.Cells[i].Side == Side.Black)
                    black++;
                else
                    white++;
            }

            Assert.AreEqual(8, black);
            Assert.AreEqual(16, white);
            Assert.AreEqual(Side.White, s.ToMove);
        }
    }
}

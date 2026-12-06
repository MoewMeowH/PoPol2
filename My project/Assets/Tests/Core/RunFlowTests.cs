using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace ChessRogue.Core.Tests
{
    public class RunFlowTests
    {
        // ---- 도우미 ----

        private static FlowResult Room(RunFlow flow, int index)
        {
            FlowResult r = flow.SelectRoom(flow.Choice, index);
            Assert.IsTrue(r.Accepted, $"room {index} on floor {flow.Run.Floor}");
            return r;
        }

        private static int FindRoom(RunFlow flow, Func<Room, bool> match)
        {
            ReadOnlySpan<Room> rooms = flow.Run.Map.Floor(flow.Run.Floor);
            for (int i = 0; i < rooms.Length; i++)
            {
                if (match(rooms[i]))
                    return i;
            }

            return -1;
        }

        private static bool IsBattle(Room r) => r.Kind == RoomKind.Battle;

        // 이번 층 일반 전투를 이기고 보상을 모두 첫 번째로 고른다
        private static void WinNormalFloor(RunFlow flow)
        {
            int floor = flow.Run.Floor;
            Room(flow, FindRoom(flow, IsBattle));
            Assert.IsTrue(flow.OnBattleEnded(BattleOutcome.WhiteWin).Accepted);
            PickAllRewards(flow);
            Assert.AreEqual(floor + 1, flow.Run.Floor);
        }

        private static void PickAllRewards(RunFlow flow)
        {
            while (flow.Run.Stage == RunStage.Reward)
                Assert.IsTrue(flow.SelectReward(flow.Choice, 0).Accepted);
        }

        // 맵이 조건에 맞는 시드를 찾는다 (RunFlow는 같은 시드의 Random으로 맵부터 만든다)
        private static int FindSeed(Func<ActMap, bool> match)
        {
            for (int seed = 0; seed < 20000; seed++)
            {
                if (match(MapGen.Generate(new Random(seed))))
                    return seed;
            }

            Assert.Fail("no seed");
            return -1;
        }

        private static bool FloorHas(ActMap map, int floor, Func<Room, bool> match)
        {
            foreach (Room r in map.Floor(floor))
            {
                if (match(r))
                    return true;
            }

            return false;
        }

        private static bool IsKeg(Room r) => r.Kind == RoomKind.Event && r.Event == EventId.PowderKeg;

        private static bool IsForge(Room r) => r.Kind == RoomKind.Event && r.Event == EventId.Forge;

        // ---- 시험 ----

        [Test]
        public void Start_MapStage_FirstFloor()
        {
            var flow = new RunFlow(1, 1);
            Assert.AreEqual(RunStage.Map, flow.Run.Stage);
            Assert.AreEqual(0, flow.Run.Floor);
            Assert.IsNotNull(flow.Run.Map);
        }

        [Test]
        public void NormalBattle_OnePick_ThenNextFloor()
        {
            var flow = new RunFlow(3, 1);
            FlowResult r = Room(flow, 0);
            Assert.IsTrue(r.Launch.HasBattle);
            Assert.AreSame(flow.Run.Map.Floor(0)[0].Battle, r.Launch.Def);
            Assert.AreEqual(RunStage.Battle, flow.Run.Stage);

            Assert.IsTrue(flow.OnBattleEnded(BattleOutcome.WhiteWin).Accepted);
            Assert.AreEqual(RunStage.Reward, flow.Run.Stage);
            Assert.AreEqual(1, flow.Run.PendingPicks);
            Assert.AreEqual(3, flow.Offers.Length);

            FlowResult pick = flow.SelectReward(flow.Choice, 0);
            Assert.IsTrue(pick.Accepted);
            Assert.IsFalse(pick.Launch.HasBattle);
            Assert.AreEqual(RunStage.Map, flow.Run.Stage);
            Assert.AreEqual(1, flow.Run.Floor);
        }

        [Test]
        public void Elite_TwoPicks()
        {
            var flow = new RunFlow(5, 1);
            while (FindRoom(flow, r => r.Kind == RoomKind.Elite) < 0)
            {
                int i = FindRoom(flow, IsBattle);
                if (i < 0)
                    Assert.Fail($"floor {flow.Run.Floor} has no battle");
                WinNormalFloor(flow);
            }

            Room(flow, FindRoom(flow, r => r.Kind == RoomKind.Elite));
            Assert.AreEqual(RoomKind.Elite, flow.Run.CurrentRoom.Kind);
            Assert.IsTrue(flow.OnBattleEnded(BattleOutcome.WhiteWin).Accepted);
            Assert.AreEqual(2, flow.Run.PendingPicks);

            ChoiceToken first = flow.Choice;
            Assert.IsTrue(flow.SelectReward(first, 0).Accepted);
            Assert.AreEqual(RunStage.Reward, flow.Run.Stage, "second pick");
            Assert.AreEqual(1, flow.Run.PendingPicks);
            Assert.AreNotEqual(first, flow.Choice);
            Assert.IsFalse(flow.SelectReward(first, 0).Accepted, "stale token from the first list");

            Assert.IsTrue(flow.SelectReward(flow.Choice, 0).Accepted);
            Assert.AreEqual(RunStage.Map, flow.Run.Stage);
        }

        [Test]
        public void RewardsRunOut_RemainingPicksDropped()
        {
            var flow = new RunFlow(5, 1);
            while (FindRoom(flow, r => r.Kind == RoomKind.Elite) < 0)
                WinNormalFloor(flow);
            int floor = flow.Run.Floor;
            Room(flow, FindRoom(flow, r => r.Kind == RoomKind.Elite));

            // 남은 후보가 폰 → 와지르 하나뿐인 명단
            RunState run = flow.Run;
            run.Upgrades = run.Upgrades.With(UpgradeId.PawnCharge).With(UpgradeId.Alekhine);
            for (int i = 0; i < 16; i++)
            {
                RosterEntry e = run.Roster[i];
                if (e.Kind == PieceKind.Knight || e.Kind == PieceKind.Bishop)
                    run.Roster[i] = new RosterEntry(e.Id, PieceKind.Nightrider, e.Start);
                else if (e.Kind == PieceKind.Pawn && e.Id != 8)
                    run.Roster[i] = new RosterEntry(e.Id, PieceKind.Wazir, e.Start);
                else if (e.Id == 8)
                    run.Roster[i] = new RosterEntry(e.Id, PieceKind.Pawn, e.Start); // 앞 층 보상으로 바뀌었어도 폰으로 둔다
            }

            Assert.IsTrue(flow.OnBattleEnded(BattleOutcome.WhiteWin).Accepted);
            Assert.AreEqual(RunStage.Reward, flow.Run.Stage);
            Assert.AreEqual(1, flow.Offers.Length);

            Assert.IsTrue(flow.SelectReward(flow.Choice, 0).Accepted);
            Assert.AreEqual(RunStage.Map, flow.Run.Stage, "no candidates left → next floor");
            Assert.AreEqual(0, flow.Run.PendingPicks);
            Assert.AreEqual(floor + 1, flow.Run.Floor);
        }

        [Test]
        public void NoRewardCandidates_SkipsStraightToNextFloor()
        {
            var flow = new RunFlow(3, 1);
            RunState run = flow.Run;
            run.Upgrades = run.Upgrades.With(UpgradeId.PawnCharge).With(UpgradeId.Alekhine);
            for (int i = 0; i < 16; i++)
            {
                RosterEntry e = run.Roster[i];
                if (e.Kind == PieceKind.Knight || e.Kind == PieceKind.Bishop)
                    run.Roster[i] = new RosterEntry(e.Id, PieceKind.Nightrider, e.Start);
                else if (e.Kind == PieceKind.Pawn)
                    run.Roster[i] = new RosterEntry(e.Id, PieceKind.Wazir, e.Start);
            }

            Room(flow, 0);
            Assert.IsTrue(flow.OnBattleEnded(BattleOutcome.WhiteWin).Accepted);
            Assert.AreEqual(RunStage.Map, flow.Run.Stage);
            Assert.AreEqual(1, flow.Run.Floor);
        }

        [Test]
        public void PowderKeg_StartBomb_AndExtraPick()
        {
            int seed = FindSeed(m => FloorHas(m, 1, IsKeg) && FloorHas(m, 2, IsBattle));
            var flow = new RunFlow(seed, 1);
            WinNormalFloor(flow);

            Room(flow, FindRoom(flow, IsKeg));
            Assert.AreEqual(RunStage.Event, flow.Run.Stage);
            Assert.AreEqual(EventAction.PowderKegAccept, flow.EventOptions[0].Action);
            Assert.AreEqual(EventAction.Skip, flow.EventOptions[1].Action);
            Assert.IsTrue(flow.SelectEventOption(flow.Choice, 0).Accepted);
            Assert.IsTrue(flow.Run.PowderKeg);
            Assert.AreEqual(2, flow.Run.Floor);

            int room = FindRoom(flow, IsBattle);
            BattleDef original = flow.Run.Map.Floor(2)[room].Battle;
            FlowResult r = Room(flow, room);
            Assert.AreNotSame(original, r.Launch.Def);
            Assert.AreEqual(BattleDefs.PowderKegBomb.At, r.Launch.Def.StartBomb.Value.At);
            Assert.AreEqual(BattleDefs.PowderKegBomb.Timer, r.Launch.Def.StartBomb.Value.Timer);
            Assert.IsFalse(original.StartBomb.HasValue, "original definition untouched");
            Assert.IsFalse(flow.Run.PowderKeg);
            Assert.IsTrue(flow.Run.PowderKegInBattle);

            Assert.IsTrue(flow.OnBattleEnded(BattleOutcome.WhiteWin).Accepted);
            Assert.AreEqual(2, flow.Run.PendingPicks, "normal 1 + powder keg 1");
            Assert.IsFalse(flow.Run.PowderKegInBattle);
        }

        [Test]
        public void PowderKeg_WhilePending_BecomesForge()
        {
            int seed = FindSeed(m => FloorHas(m, 1, IsKeg) && FloorHas(m, 2, IsKeg));
            var flow = new RunFlow(seed, 1);
            WinNormalFloor(flow);
            Room(flow, FindRoom(flow, IsKeg));
            Assert.IsTrue(flow.SelectEventOption(flow.Choice, 0).Accepted);

            Room(flow, FindRoom(flow, IsKeg));
            Assert.AreEqual(EventId.Forge, flow.Run.CurrentRoom.Event);
            Assert.AreEqual(EventId.PowderKeg, flow.Run.Map.Floor(2)[FindRoom(flow, IsKeg)].Event, "map keeps the original card");
            foreach (EventOption o in flow.EventOptions)
                Assert.AreNotEqual(EventAction.PowderKegAccept, o.Action);
            Assert.IsTrue(flow.Run.PowderKeg, "pending effect stays");
        }

        [Test]
        public void PowderKeg_NotAppliedToBoss()
        {
            int seed = FindSeed(m => FloorHas(m, 6, IsKeg) && FloorHas(m, 7, IsForge));
            var flow = new RunFlow(seed, 1);
            for (int f = 0; f < 6; f++)
            {
                // 전투(일반 · 엘리트)가 있으면 이기고, 없으면 이벤트를 지나간다
                int fight = FindRoom(flow, r => r.Kind != RoomKind.Event);
                if (fight >= 0)
                {
                    Room(flow, fight);
                    Assert.IsTrue(flow.OnBattleEnded(BattleOutcome.WhiteWin).Accepted);
                    PickAllRewards(flow);
                }
                else
                {
                    Room(flow, 0);
                    Assert.IsTrue(flow.SelectEventOption(flow.Choice, flow.EventOptions.Length - 1).Accepted);
                }
            }

            Room(flow, FindRoom(flow, IsKeg));
            Assert.IsTrue(flow.SelectEventOption(flow.Choice, 0).Accepted);
            Room(flow, FindRoom(flow, IsForge));
            FlowResult boss = flow.SelectEventOption(flow.Choice, flow.EventOptions.Length - 1);

            Assert.IsTrue(boss.Accepted);
            Assert.AreEqual(RunStage.Boss, flow.Run.Stage);
            Assert.AreSame(BattleDefs.Castellan, boss.Launch.Def);
            Assert.IsFalse(flow.Run.PowderKeg);
            Assert.IsFalse(flow.Run.PowderKegInBattle);
        }

        [Test]
        public void Forge_SwapsOnePieceOneTierUp()
        {
            int seed = FindSeed(m => FloorHas(m, 1, IsForge));
            var flow = new RunFlow(seed, 1);
            WinNormalFloor(flow);
            var before = (RosterEntry[])flow.Run.Roster.Clone();

            Room(flow, FindRoom(flow, IsForge));
            Assert.AreEqual(2, flow.EventOptions.Length);
            EventOption swap = flow.EventOptions[0];
            Assert.AreEqual(EventAction.ForgeSwap, swap.Action);
            Assert.AreEqual(EventAction.Skip, flow.EventOptions[1].Action);

            Assert.IsTrue(flow.SelectEventOption(flow.Choice, 0).Accepted);
            int changed = 0;
            for (int i = 0; i < 16; i++)
            {
                if (before[i].Kind == flow.Run.Roster[i].Kind)
                    continue;
                changed++;
                Assert.AreEqual(swap.Swap.RosterId, flow.Run.Roster[i].Id);
                Assert.AreEqual(before[i].Start, flow.Run.Roster[i].Start);
                Assert.IsTrue(Rewards.IsAllowedSwap(before[i].Kind, flow.Run.Roster[i].Kind));
            }

            Assert.AreEqual(1, changed);
            Assert.AreEqual(RunStage.Map, flow.Run.Stage);
        }

        [Test]
        public void Forge_NoCandidates_OnlySkip()
        {
            int seed = FindSeed(m => FloorHas(m, 1, IsForge));
            var flow = new RunFlow(seed, 1);
            WinNormalFloor(flow);
            RunState run = flow.Run;
            for (int i = 0; i < 16; i++)
            {
                RosterEntry e = run.Roster[i];
                if (e.Kind == PieceKind.Knight || e.Kind == PieceKind.Bishop)
                    run.Roster[i] = new RosterEntry(e.Id, PieceKind.Nightrider, e.Start);
                else if (e.Kind == PieceKind.Pawn)
                    run.Roster[i] = new RosterEntry(e.Id, PieceKind.Wazir, e.Start);
            }

            Room(flow, FindRoom(flow, IsForge));
            Assert.AreEqual(1, flow.EventOptions.Length);
            Assert.AreEqual(EventAction.Skip, flow.EventOptions[0].Action);
        }

        [Test]
        public void FullAct_BossThenVictory()
        {
            var flow = new RunFlow(11, 1);
            FlowResult last = default;
            while (flow.Run.Stage == RunStage.Map)
            {
                last = flow.SelectRoom(flow.Choice, 0);
                Assert.IsTrue(last.Accepted);
                if (flow.Run.Stage == RunStage.Event)
                {
                    last = flow.SelectEventOption(flow.Choice, flow.EventOptions.Length - 1);
                    Assert.IsTrue(last.Accepted);
                    continue;
                }

                last = flow.OnBattleEnded(BattleOutcome.WhiteWin);
                Assert.IsTrue(last.Accepted);
                while (flow.Run.Stage == RunStage.Reward)
                {
                    last = flow.SelectReward(flow.Choice, 0);
                    Assert.IsTrue(last.Accepted);
                }
            }

            Assert.AreEqual(RunStage.Boss, flow.Run.Stage);
            Assert.AreEqual(ActMap.Floors, flow.Run.Floor);
            Assert.AreSame(BattleDefs.Castellan, last.Launch.Def);

            Assert.IsTrue(flow.OnBattleEnded(BattleOutcome.WhiteWin).Accepted);
            Assert.AreEqual(RunStage.Victory, flow.Run.Stage);
            Assert.IsFalse(flow.OnBattleEnded(BattleOutcome.WhiteWin).Accepted, "already finished");
        }

        [Test]
        public void Loss_IsDefeat()
        {
            var flow = new RunFlow(3, 1);
            Room(flow, 0);
            Assert.IsTrue(flow.OnBattleEnded(BattleOutcome.BlackWin).Accepted);
            Assert.AreEqual(RunStage.Defeat, flow.Run.Stage);
            Assert.IsFalse(flow.SelectRoom(flow.Choice, 0).Accepted);
        }

        [Test]
        public void PowderKegBattle_Loss_ClearsKeg()
        {
            int seed = FindSeed(m => FloorHas(m, 1, IsKeg) && FloorHas(m, 2, IsBattle));
            var flow = new RunFlow(seed, 1);
            WinNormalFloor(flow);
            Room(flow, FindRoom(flow, IsKeg));
            Assert.IsTrue(flow.SelectEventOption(flow.Choice, 0).Accepted);
            Room(flow, FindRoom(flow, IsBattle));
            Assert.IsTrue(flow.Run.PowderKegInBattle);

            Assert.IsTrue(flow.OnBattleEnded(BattleOutcome.BlackWin).Accepted);
            Assert.AreEqual(RunStage.Defeat, flow.Run.Stage);
            Assert.IsFalse(flow.Run.PowderKegInBattle);
        }

        [Test]
        public void InvalidRequests_ChangeNothing_AndKeepRandom()
        {
            var a = new RunFlow(9, 1);
            var b = new RunFlow(9, 1);
            ChoiceToken token = a.Choice;

            Assert.IsFalse(a.SelectRoom(token, -1).Accepted);
            Assert.IsFalse(a.SelectRoom(token, 9).Accepted);
            Assert.IsFalse(a.SelectRoom(new ChoiceToken(2, token.Revision), 0).Accepted, "other run");
            Assert.IsFalse(a.SelectRoom(new ChoiceToken(1, token.Revision + 1), 0).Accepted, "future list");
            Assert.IsFalse(a.SelectReward(token, 0).Accepted, "wrong stage");
            Assert.IsFalse(a.SelectEventOption(token, 0).Accepted, "wrong stage");
            Assert.IsFalse(a.OnBattleEnded(BattleOutcome.WhiteWin).Accepted, "no battle running");
            Assert.AreEqual(RunStage.Map, a.Run.Stage);
            Assert.AreEqual(token, a.Choice);

            FlowResult ra = a.SelectRoom(a.Choice, 0);
            FlowResult rb = b.SelectRoom(b.Choice, 0);
            Assert.AreEqual(rb.Launch.Seed, ra.Launch.Seed, "rejected calls did not use the random");

            Assert.IsFalse(a.SelectRoom(token, 0).Accepted, "same list twice");
            Assert.IsFalse(a.OnBattleEnded(BattleOutcome.Ongoing).Accepted);
        }

        [Test]
        public void SameSeed_SameChoices_SameBattleSeeds()
        {
            List<int> Play(int seed)
            {
                var flow = new RunFlow(seed, 1);
                var seeds = new List<int>();
                while (flow.Run.Stage == RunStage.Map)
                {
                    FlowResult r = flow.SelectRoom(flow.Choice, flow.Run.Map.Floor(flow.Run.Floor).Length - 1);
                    if (r.Launch.HasBattle)
                        seeds.Add(r.Launch.Seed);
                    if (flow.Run.Stage == RunStage.Event)
                    {
                        r = flow.SelectEventOption(flow.Choice, 0);
                    }
                    else
                    {
                        r = flow.OnBattleEnded(BattleOutcome.WhiteWin);
                        while (flow.Run.Stage == RunStage.Reward)
                            r = flow.SelectReward(flow.Choice, flow.Offers.Length - 1);
                    }

                    if (r.Launch.HasBattle)
                        seeds.Add(r.Launch.Seed);
                }

                return seeds;
            }

            CollectionAssert.AreEqual(Play(21), Play(21));
        }
    }
}

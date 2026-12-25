using System.Collections.Generic;
using System.Linq;
using ChessRogue.Rules.Battle;
using NUnit.Framework;
using static ChessRogue.Rules.Battle.PieceKind;
using static ChessRogue.Rules.Battle.Stance;
using static ChessRogue.Rules.Tests.Battle.BattleTestKit;

namespace ChessRogue.Rules.Tests.Battle
{
    public class BattleSimulatorTests
    {
        static readonly PieceKind[] SmallArmy = { King, Knight, Pawn, Pawn, Pawn };
        static readonly PieceKind[] FullArmy = { King, Queen, Rook, Bishop, Knight, Pawn, Pawn, Pawn, Pawn, Pawn };

        static string Text(IEnumerable<BattleEvent> events) =>
            Describe(new BattleResult(null, events.ToList(), null)).Replace("\r\n", "\n").TrimEnd('\n');

        // ---- 라운드

        [Test]
        public void Order_IsFastestFirst()
        {
            var result = Run(SeedWhereFirstIs(Side.Player),
                Player(Queen, 0, 0), Player(King, 1, 0), Player(Rook, 2, 0), Player(Bishop, 3, 0),
                Player(Pawn, 4, 0), Player(Knight, 5, 0), Enemy(Pawn, 7, 6));
            CollectionAssert.AreEqual(new[] { 5, 4, 6, 3, 2, 1, 0 }, Orders(result)[0]);
        }

        [Test]
        public void SameSpeed_AlternatesSides_AndKeepsListOrderWithinSide()
        {
            var units = new[] { Player(Pawn, 0, 1), Enemy(Pawn, 7, 6), Player(Pawn, 1, 1), Enemy(Pawn, 6, 6) };
            var playerFirst = Orders(Run(SeedWhereFirstIs(Side.Player), units));
            CollectionAssert.AreEqual(new[] { 0, 2, 1, 3 }, playerFirst[0]);
            CollectionAssert.AreEqual(new[] { 1, 3, 0, 2 }, playerFirst[1]);
            CollectionAssert.AreEqual(new[] { 0, 2, 1, 3 }, playerFirst[2]);

            var enemyFirst = Orders(Run(SeedWhereFirstIs(Side.Enemy), units));
            CollectionAssert.AreEqual(new[] { 1, 3, 0, 2 }, enemyFirst[0]);
        }

        [Test]
        public void FirstSide_MatchesFirstRoundOrder()
        {
            for (ulong seed = 0; seed < 32; seed++)
            {
                var order = Orders(Run(seed, Player(Pawn, 0, 1), Enemy(Pawn, 7, 6)))[0];
                Assert.AreEqual(order[0] == 0 ? Side.Player : Side.Enemy, BattleSimulator.FirstSide(seed), $"시드 {seed}");
            }
        }

        [Test]
        public void UnitCapturedBeforeItsTurn_IsSkipped()
        {
            var result = Run(1, Player(Knight, 0, 0, Assault), Enemy(Rook, 1, 2), Enemy(Pawn, 7, 6));
            CollectionAssert.Contains(Orders(result)[0], 1);
            Assert.AreEqual("Captured 0 1 (0, 0) (1, 2)\nWaited 2 Held", Text(EventsInRound(result, 1)));
        }

        // ---- 보호막

        [Test]
        public void Shield_AbsorbsOneAttack_AndAttackerStays()
        {
            var result = Run(1, Player(Rook, 0, 0, Assault), Enemy(Pawn, 0, 3, shield: true));
            StringAssert.Contains("ShieldBroken 0 1", Text(EventsInRound(result, 1)));
            StringAssert.Contains("Captured 0 1 (0, 0) (0, 3)", Text(EventsInRound(result, 2)));
        }

        [Test]
        public void PawnThatOnlyBrokeShield_CanStillAdvanceTwo()
        {
            var result = Run(1, Player(Pawn, 3, 1, Assault), Enemy(Knight, 4, 2, shield: true));
            StringAssert.Contains("ShieldBroken 0 1", Text(EventsInRound(result, 1)));
            StringAssert.Contains("Moved 0 (3, 1) (3, 3)", Text(EventsInRound(result, 2)));
        }

        [Test]
        public void KingShieldsOnlyAdjacentAllies_WithoutStacking()
        {
            var result = Run(1,
                Player(King, 3, 0), Player(Pawn, 2, 1), Player(Pawn, 4, 1, shield: true), Player(Rook, 5, 0),
                Enemy(Pawn, 3, 1), Enemy(Pawn, 7, 6));
            Assert.AreEqual("ShieldGranted 1", Text(result.Events.TakeWhile(e => !(e is RoundStarted))));
        }

        [Test]
        public void GetsKingShield_MatchesShieldGrantedEvents()
        {
            for (ulong seed = 0; seed < 50; seed++)
            {
                var units = RandomArmies(seed, FullArmy);
                var board = Board(units);
                CollectionAssert.AreEqual(
                    Run(seed, units).Events.OfType<ShieldGranted>().Select(e => e.UnitId),
                    board.Units.Where(board.GetsKingShield).Select(u => u.Id), $"배치 시드 {seed}");
            }
        }

        // ---- 킹 잡힘

        [Test]
        public void KingFall_RemovesShields_AndStunsEachAllyOnce()
        {
            // 나이트는 이미 행동했으니 2라운드에, 퀸은 아직이니 1라운드에 쉰다.
            var result = Run(1,
                Player(Rook, 0, 0, Assault), Enemy(King, 0, 7), Enemy(Knight, 6, 5, shield: true), Enemy(Queen, 4, 4));
            Assert.AreEqual(
                "Waited 2 Held\nCaptured 0 1 (0, 0) (0, 7)\nKingFell Enemy [2] [2 3]\nWaited 3 Stunned",
                Text(EventsInRound(result, 1)));
            StringAssert.StartsWith("Waited 2 Stunned", Text(EventsInRound(result, 2)));
            Assert.AreEqual(2, result.Events.OfType<Waited>().Count(e => e.Reason == WaitReason.Stunned));
        }

        [Test]
        public void LastKingCaptured_EndsAfterEmptyKingFell()
        {
            var result = Run(1, Player(Rook, 0, 0, Assault), Enemy(King, 0, 7));
            Assert.AreEqual(
                "Captured 0 1 (0, 0) (0, 7)\nKingFell Enemy [] []\nEnded Player Wipeout 1", Text(EventsInRound(result, 1)));
            Assert.AreSame(result.End, result.Events[result.Events.Count - 1]);
        }

        // ---- 승급

        [Test]
        public void Pawn_PromotesAtLastRow_AndUsesQueenSpeedNextRound()
        {
            var result = Run(SeedWhereFirstIs(Side.Enemy), Player(Pawn, 0, 6, Assault), Enemy(Pawn, 7, 6));
            StringAssert.Contains("Moved 0 (0, 6) (0, 7)\nPromoted 0 Queen", Text(EventsInRound(result, 1)));
            // 폰 그대로라면 2라운드는 내 쪽이 먼저다.
            CollectionAssert.AreEqual(new[] { 1, 0 }, Orders(result)[1]);
        }

        [Test]
        public void EnemyPawn_PromotesAtFirstRow()
        {
            var result = Run(1, Enemy(Pawn, 0, 1, Assault), Player(Pawn, 7, 1));
            StringAssert.Contains("Moved 0 (0, 1) (0, 0)\nPromoted 0 Queen", Text(EventsInRound(result, 1)));
        }

        [Test]
        public void PromotionByCapturingKing_ComesBeforeKingFell()
        {
            var result = Run(1, Player(Pawn, 0, 6, Assault), Enemy(King, 1, 7), Enemy(Bishop, 7, 0));
            StringAssert.Contains(
                "Captured 0 1 (0, 6) (1, 7)\nPromoted 0 Queen\nKingFell Enemy [] [2]", Text(EventsInRound(result, 1)));
        }

        // ---- 끝내기

        [Test]
        public void AllOut_StartsAfterThreeQuietRounds_AndStays()
        {
            var result = Run(1, Player(Pawn, 0, 1), Enemy(Pawn, 7, 6));
            AssertAllOutBefore(4, result);
            Assert.IsTrue(EventsInRound(result, 3).Where(e => !(e is AllOutStarted)).All(e => e is Waited));
            for (int round = 4; round <= 6; round++)
                Assert.AreEqual(2, EventsInRound(result, round).OfType<Moved>().Count(), $"{round}라운드");
        }

        [Test]
        public void CaptureOrShieldBreak_RestartsQuietCount()
        {
            AssertAllOutBefore(5, Run(1, Player(Knight, 0, 0), Enemy(Pawn, 1, 2), Enemy(Pawn, 7, 6)));
            AssertAllOutBefore(5, Run(1, Player(Pawn, 3, 1), Enemy(Knight, 4, 2, shield: true)));
        }

        static void AssertAllOutBefore(int round, BattleResult result)
        {
            Assert.AreEqual(1, result.Events.Count(e => e is AllOutStarted));
            int index = result.Events.ToList().FindIndex(e => e is AllOutStarted);
            Assert.AreEqual(round, ((RoundStarted)result.Events[index + 1]).Round);
        }

        [Test]
        public void RoundLimit_JudgesByRemainingValue()
        {
            // 마주 막힌 폰은 끝까지 움직일 수 없다.
            var blocked = new[] { Player(Pawn, 0, 3), Enemy(Pawn, 0, 4) };
            Assert.AreEqual("Ended Draw Judged 30", Text(new[] { Run(1, blocked).End }));
            Assert.AreEqual(30, Orders(Run(1, blocked)).Count);

            var playerAhead = blocked.Append(Player(Pawn, 0, 2)).ToArray();
            Assert.AreEqual("Ended Player Judged 30", Text(new[] { Run(1, playerAhead).End }));

            var enemyAhead = blocked.Append(Enemy(Pawn, 0, 5)).ToArray();
            Assert.AreEqual("Ended Enemy Judged 30", Text(new[] { Run(1, enemyAhead).End }));
        }

        // ---- 여러 전투

        [Test]
        public void SameInput_GivesSameEvents()
        {
            for (ulong seed = 0; seed < 20; seed++)
            {
                var units = RandomArmies(seed, FullArmy);
                Assert.AreEqual(Describe(Run(seed, units)), Describe(Run(seed, units)));
            }
        }

        [Test]
        public void FlippedSides_GiveExactlyFlippedBattle()
        {
            ulong playerFirst = SeedWhereFirstIs(Side.Player), enemyFirst = SeedWhereFirstIs(Side.Enemy);
            for (ulong seed = 0; seed < 100; seed++)
            {
                var units = RandomArmies(seed, seed % 2 == 0 ? SmallArmy : FullArmy);
                var original = Run(playerFirst, units);
                var flipped = Run(enemyFirst, units.Select(Flip).ToArray());
                Assert.AreEqual(Describe(original), Describe(flipped, isFlipped: true), $"배치 시드 {seed}");
            }
        }

        [Test]
        public void EveryBattleEnds_AndEventsAloneReplayIt()
        {
            for (ulong seed = 0; seed < 200; seed++)
            {
                var units = RandomArmies(seed, seed % 2 == 0 ? SmallArmy : FullArmy);
                var result = Run(seed, units);
                AssertReplays(result, $"시드 {seed}");
            }
        }

        // 순서의 한 자리를 쓰는 행동 사건이면 그 말 번호
        static int? ActorOf(BattleEvent battleEvent)
        {
            switch (battleEvent)
            {
                case Moved e: return e.UnitId;
                case Captured e: return e.UnitId;
                case ShieldBroken e: return e.UnitId;
                case Waited e: return e.UnitId;
                default: return null;
            }
        }

        // 화면처럼 사건만 보고 판을 따라가, 사건끼리 어긋나지 않고 끝의 승패가 남은 말과 맞는지 본다.
        static void AssertReplays(BattleResult result, string message)
        {
            var units = result.Setup.Units;
            var cells = units.Select(u => (Cell?)u.Cell).ToArray();
            var kinds = units.Select(u => u.Kind).ToArray();
            var shields = units.Select(u => u.HasShield).ToArray();
            var stunned = new HashSet<int>();
            var waiting = new Queue<int>();

            foreach (var battleEvent in result.Events)
            {
                int? actor = ActorOf(battleEvent);
                if (actor.HasValue)
                {
                    SkipCaptured();
                    Assert.IsNotEmpty(waiting, message);
                    Assert.AreEqual(waiting.Dequeue(), actor.Value, message);
                    bool isStunnedWait = battleEvent is Waited w && w.Reason == WaitReason.Stunned;
                    Assert.AreEqual(stunned.Remove(actor.Value), isStunnedWait, message);
                }

                switch (battleEvent)
                {
                    case ShieldGranted e:
                        Assert.IsFalse(shields[e.UnitId], message);
                        shields[e.UnitId] = true;
                        break;
                    case RoundStarted e:
                        SkipCaptured();
                        Assert.IsEmpty(waiting, message);
                        waiting = new Queue<int>(e.Order);
                        CollectionAssert.AreEquivalent(
                            Enumerable.Range(0, cells.Length).Where(i => cells[i].HasValue), e.Order, message);
                        break;
                    case Moved e:
                        Assert.AreEqual(cells[e.UnitId], e.From, message);
                        Assert.IsFalse(cells.Contains(e.To), message);
                        cells[e.UnitId] = e.To;
                        break;
                    case Captured e:
                        Assert.AreEqual(cells[e.UnitId], e.From, message);
                        Assert.AreEqual(cells[e.TargetId], e.To, message);
                        Assert.IsFalse(shields[e.TargetId], message);
                        cells[e.TargetId] = null;
                        cells[e.UnitId] = e.To;
                        break;
                    case ShieldBroken e:
                        Assert.IsTrue(shields[e.TargetId], message);
                        shields[e.TargetId] = false;
                        break;
                    case Promoted e:
                        kinds[e.UnitId] = e.Kind;
                        break;
                    case KingFell e:
                        foreach (int id in e.LostShields)
                            shields[id] = false;
                        stunned.UnionWith(e.Stunned);
                        break;
                }
            }

            SkipCaptured();
            if (result.End.Reason == EndReason.Judged)
                Assert.IsEmpty(waiting, message);

            void SkipCaptured()
            {
                while (waiting.Count > 0 && !cells[waiting.Peek()].HasValue)
                    waiting.Dequeue();
            }

            int Value(Side side) => Enumerable.Range(0, cells.Length)
                .Where(i => cells[i].HasValue && units[i].Side == side)
                .Sum(i => PieceDef.Of(kinds[i]).Value);
            int lead = Value(Side.Player) - Value(Side.Enemy);
            Assert.AreEqual(lead == 0 ? (Side?)null : lead > 0 ? Side.Player : Side.Enemy, result.End.Winner, message);
            Assert.AreEqual(result.End.Reason == EndReason.Wipeout, Value(Side.Player) == 0 || Value(Side.Enemy) == 0, message);
            Assert.AreEqual(1, result.Events.Count(e => e is BattleEnded), message);
            Assert.AreSame(result.End, result.Events[result.Events.Count - 1], message);
        }
    }
}

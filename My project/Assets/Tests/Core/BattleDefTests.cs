using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace ChessRogue.Core.Tests
{
    public class BattleDefTests
    {
        private static List<BattleDef> All()
        {
            var all = new List<BattleDef>(BattleDefs.Normals.ToArray());
            all.AddRange(BattleDefs.Elites.ToArray());
            all.Add(BattleDefs.Castellan);
            return all;
        }

        [Test]
        public void AllDefs_ValidStart()
        {
            foreach (BattleDef def in All())
            {
                var seen = new HashSet<int>();
                int kings = 0;
                foreach (PiecePlacement p in def.Enemy)
                {
                    Assert.IsTrue(seen.Add(p.At.Index), $"{def.Id}: two pieces on {p.At}");
                    Assert.GreaterOrEqual(p.At.Y, 2, $"{def.Id}: {p.At} is on white's start rows");
                    if (p.Kind == PieceKind.King)
                        kings++;
                }

                foreach (Sq w in def.Walls)
                    Assert.IsTrue(seen.Add(w.Index), $"{def.Id}: wall on a piece {w}");
                Assert.AreEqual(1, kings, def.Id);

                GameState s = BattleSetup.Create(def, new RunState(1));
                var history = new RepetitionHistory();
                history.Push(s.Hash);
                var legal = new MoveList();
                MoveGen.GenerateLegal(s, new GameState(), new MoveList(), legal);
                Assert.AreEqual(BattleOutcome.Ongoing, Outcome.Evaluate(s, history, legal), def.Id);
                Assert.IsFalse(Attacks.InCheck(s, Side.White), def.Id);
                Assert.AreEqual(def.EnemyUpgrades.Bits, s.Upgrades[(int)Side.Black].Bits, def.Id);
            }
        }

        [Test]
        public void PowderKegSquare_EmptyInNormalAndEliteBattles()
        {
            foreach (BattleDef def in BattleDefs.Normals.ToArray())
                Assert.IsTrue(BattleSetup.Create(def, new RunState(1)).IsVacant(BattleDefs.PowderKegBomb.At.Index), def.Id);
            foreach (BattleDef def in BattleDefs.Elites.ToArray())
                Assert.IsTrue(BattleSetup.Create(def, new RunState(1)).IsVacant(BattleDefs.PowderKegBomb.At.Index), def.Id);
        }

        [Test]
        public void Fortress_NoCastlingRights()
        {
            GameState s = BattleSetup.Create(BattleDefs.Fortress, new RunState(1));
            Assert.IsFalse(s.CanCastleRight(Side.Black, true));
            Assert.IsFalse(s.CanCastleRight(Side.Black, false));
        }

        [Test]
        public void WithStartBomb_CopyKeepsEverything()
        {
            BattleDef elite = BattleDefs.EliteHorde;
            BattleDef keg = elite.WithStartBomb(BattleDefs.PowderKegBomb);
            Assert.AreNotSame(elite, keg);
            Assert.IsFalse(elite.StartBomb.HasValue);
            Assert.AreEqual(elite.Id, keg.Id);
            Assert.AreSame(elite.Rules, keg.Rules);
            Assert.AreSame(elite.Ai, keg.Ai);
            Assert.AreEqual(elite.EnemyUpgrades.Bits, keg.EnemyUpgrades.Bits);
            Assert.AreEqual(elite.Enemy.Length, keg.Enemy.Length);

            GameState s = BattleSetup.Create(keg, new RunState(1));
            Obj bomb = s.Objs[Sq.Parse("e5").Index];
            Assert.AreEqual(ObjKind.Bomb, bomb.Kind);
            Assert.AreEqual(2, bomb.Timer);
            Assert.IsTrue(s.Upgrades[(int)Side.Black].Has(UpgradeId.PawnCharge));
            Assert.AreNotEqual(BattleSetup.Create(elite, new RunState(1)).Hash, s.Hash, "start bomb is in the hash");
        }

        [Test]
        public void StartBomb_OnOccupiedSquare_Throws()
        {
            BattleDef bad = BattleDefs.PawnHorde.WithStartBomb(new BombPlacement(Sq.Parse("e8"), 2));
            Assert.Throws<InvalidOperationException>(() => BattleSetup.Create(bad, new RunState(1)));
        }

        [Test]
        public void PowderKegBomb_ExplodesTurnTwo_ThenEliteScheduleStillPlaces()
        {
            GameState s = BattleSetup.Create(BattleDefs.EliteHorde.WithStartBomb(BattleDefs.PowderKegBomb), new RunState(1));
            s = TestUtil.Play(s, "a2", "a3");
            s = TestUtil.Play(s, "a7", "a6");
            Assert.AreEqual(1, s.Objs[Sq.Parse("e5").Index].Timer, "after turn 1");

            s = TestUtil.Play(s, "b2", "b3");
            s = TestUtil.Play(s, "b7", "b6");
            Assert.AreEqual(ObjKind.None, s.Objs[Sq.Parse("e5").Index].Kind, "exploded at the end of turn 2");
            Obj scheduled = s.Objs[Sq.Parse("d5").Index];
            Assert.AreEqual(ObjKind.Bomb, scheduled.Kind, "elite turn-2 bomb placed after the explosion");
            Assert.AreEqual(2, scheduled.Timer);
        }

        [Test]
        public void BlackPawnCharge_ChecksForwardAndCapturesForward()
        {
            GameState s = Fen.Load("4k3/8/8/8/8/8/4p3/4K3 w - - 0 1");
            Assert.IsFalse(Attacks.InCheck(s, Side.White), "no upgrade: pawn does not attack forward");
            TestUtil.Give(s, Side.Black, UpgradeId.PawnCharge);
            Assert.IsTrue(Attacks.InCheck(s, Side.White));
            Assert.IsTrue(TestUtil.Has(s, "e1", "e2"), "king takes the checking pawn");
            Assert.IsFalse(TestUtil.Has(s, "e1", "d1"), "d1 is attacked by the pawn");

            GameState t = Fen.Load("4k3/8/8/8/8/4p3/4N3/K7 b - - 0 1");
            Assert.IsFalse(TestUtil.Has(t, "e3", "e2"));
            TestUtil.Give(t, Side.Black, UpgradeId.PawnCharge);
            Assert.IsTrue(TestUtil.Has(t, "e3", "e2"));
        }
    }
}

using System.Collections.Generic;
using NUnit.Framework;

namespace ChessRogue.Core.Tests
{
    internal static class TestUtil
    {
        public static List<Move> Legal(GameState s)
        {
            var pseudo = new MoveList();
            var legal = new MoveList();
            MoveGen.GenerateLegal(s, new GameState(), pseudo, legal);
            var list = new List<Move>();
            for (int i = 0; i < legal.Count; i++)
                list.Add(legal[i]);
            return list;
        }

        public static List<Move> From(GameState s, string from)
        {
            Sq f = Sq.Parse(from);
            return Legal(s).FindAll(m => m.From == f);
        }

        public static Move Find(GameState s, string from, string to)
        {
            Sq f = Sq.Parse(from), t = Sq.Parse(to);
            Move? found = null;
            foreach (Move m in Legal(s))
            {
                if (m.From == f && m.To == t)
                    found = m;
            }

            Assert.IsTrue(found.HasValue, $"no legal move {from}{to}");
            return found.Value;
        }

        public static bool Has(GameState s, string from, string to)
        {
            Sq f = Sq.Parse(from), t = Sq.Parse(to);
            return Legal(s).Exists(m => m.From == f && m.To == t);
        }

        // 수를 두고 새 상태를 돌려준다
        public static GameState Play(GameState s, string from, string to, out StepResult result)
        {
            Move m = Find(s, from, to);
            var next = new GameState();
            result = Transition.Apply(s, m, next);
            return next;
        }

        public static GameState Play(GameState s, string from, string to)
        {
            GameState next = Play(s, from, to, out StepResult result);
            Assert.AreEqual(StepResult.Continue, result, $"{from}{to}");
            return next;
        }

        public static void PutBomb(GameState s, string at, int timer)
        {
            s.Objs[Sq.Parse(at).Index] = new Obj(ObjKind.Bomb, timer);
            s.RecomputeHash();
        }

        public static void PutWall(GameState s, string at)
        {
            s.Objs[Sq.Parse(at).Index] = new Obj(ObjKind.Wall);
            s.RecomputeHash();
        }

        public static void Give(GameState s, Side side, UpgradeId id)
        {
            s.Upgrades[(int)side] = s.Upgrades[(int)side].With(id);
            s.RecomputeHash();
        }

        public static GameState WithRules(GameState s, BattleRules rules)
        {
            s.Rules = rules;
            s.RecomputeHash();
            return s;
        }
    }
}

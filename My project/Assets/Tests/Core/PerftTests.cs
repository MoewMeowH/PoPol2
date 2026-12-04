using NUnit.Framework;

namespace ChessRogue.Core.Tests
{
    // 업그레이드 · 오브젝트 없는 판에서 정식 체스와 같은 수를 만드는지 (승격이 없는 깊이까지)
    public class PerftTests
    {
        private const string Kiwipete = "r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq - 0 1";
        private const string Position3 = "8/2p5/3p4/KP5r/1R3p1k/8/4P1P1/8 w - - 0 1";

        [TestCase(Fen.Start, 1, 20L)]
        [TestCase(Fen.Start, 2, 400L)]
        [TestCase(Fen.Start, 3, 8902L)]
        [TestCase(Fen.Start, 4, 197281L)]
        [TestCase(Kiwipete, 1, 48L)]
        [TestCase(Kiwipete, 2, 2039L)]
        [TestCase(Kiwipete, 3, 97862L)]
        [TestCase(Position3, 1, 14L)]
        [TestCase(Position3, 2, 191L)]
        [TestCase(Position3, 3, 2812L)]
        [TestCase(Position3, 4, 43238L)]
        public void Perft(string fen, int depth, long expected)
        {
            GameState s = Fen.Load(fen);
            Assert.AreEqual(expected, Count(s, depth));
        }

        private static long Count(GameState s, int depth)
        {
            var pseudo = new MoveList();
            var legal = new MoveList();
            MoveGen.GenerateLegal(s, new GameState(), pseudo, legal);
            if (depth == 1)
                return legal.Count;

            long n = 0;
            var next = new GameState();
            for (int i = 0; i < legal.Count; i++)
            {
                StepResult r = Transition.Apply(s, legal[i], next);
                Assert.AreEqual(StepResult.Continue, r);
                n += Count(next, depth - 1);
            }

            return n;
        }
    }
}

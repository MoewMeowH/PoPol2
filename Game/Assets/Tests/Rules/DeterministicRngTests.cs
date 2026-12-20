using NUnit.Framework;

namespace ChessRogue.Rules.Tests
{
    public class DeterministicRngTests
    {
        [Test]
        public void Seed42_MatchesPcg32ReferenceOutput()
        {
            // pcg32 공개 예제(pcg32_srandom_r(42, 54))의 첫 여섯 값 — 알고리즘이 바뀌면 깨진다.
            var rng = new DeterministicRng(42);
            uint[] expected = { 0xa15c02b7, 0x7b47f409, 0xba1d3330, 0x83d2f293, 0xbfa4784b, 0xcbed606e };
            foreach (uint value in expected)
                Assert.AreEqual(value, rng.NextUInt());
        }

        [Test]
        public void SameSeed_GivesSameSequence()
        {
            var a = new DeterministicRng(12345);
            var b = new DeterministicRng(12345);
            for (int i = 0; i < 1000; i++)
                Assert.AreEqual(a.NextUInt(), b.NextUInt());
        }

        [Test]
        public void DifferentSeeds_GiveDifferentSequences()
        {
            var a = new DeterministicRng(1);
            var b = new DeterministicRng(2);
            bool anyDifferent = false;
            for (int i = 0; i < 10; i++)
                anyDifferent |= a.NextUInt() != b.NextUInt();
            Assert.IsTrue(anyDifferent);
        }

        [Test]
        public void Clone_ContinuesWithSameSequence()
        {
            var original = new DeterministicRng(7);
            for (int i = 0; i < 5; i++)
                original.NextUInt();

            var copy = original.Clone();
            for (int i = 0; i < 100; i++)
                Assert.AreEqual(original.NextUInt(), copy.NextUInt());
        }

        [Test]
        public void Next_StaysInRange()
        {
            var rng = new DeterministicRng(99);
            for (int i = 0; i < 10000; i++)
            {
                int value = rng.Next(7);
                Assert.That(value, Is.InRange(0, 6));
            }
        }

        [Test]
        public void Range_StaysInRange_IncludingNegativeAndFullWidth()
        {
            var rng = new DeterministicRng(3);
            for (int i = 0; i < 10000; i++)
                Assert.That(rng.Range(-3, 4), Is.InRange(-3, 3));

            bool anyNegative = false, anyPositive = false;
            for (int i = 0; i < 1000; i++)
            {
                int value = rng.Range(int.MinValue, int.MaxValue);
                anyNegative |= value < 0;
                anyPositive |= value > 0;
            }
            Assert.IsTrue(anyNegative && anyPositive);
        }

        [Test]
        public void InvalidBounds_Throw()
        {
            var rng = new DeterministicRng(0);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => rng.Next(0));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => rng.Range(5, 5));
        }
    }
}

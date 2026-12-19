using System;

namespace ChessRogue.Rules
{
    /// <summary>
    /// 시드가 같으면 어느 런타임에서도 같은 수열을 내는 난수기 (PCG32 XSH-RR, 스트림 54).
    /// 자동전투를 시드로 다시 내기 위해 쓴다. System.Random은 런타임 사이 알고리즘이 같다는
    /// 보장이 없고 상태를 복사할 수 없어 쓰지 않는다.
    /// </summary>
    public sealed class DeterministicRng
    {
        const ulong Multiplier = 6364136223846793005UL;
        const ulong Increment = (54UL << 1) | 1UL;

        ulong _state;

        public DeterministicRng(ulong seed)
        {
            _state = 0;
            NextUInt();
            _state = unchecked(_state + seed);
            NextUInt();
        }

        DeterministicRng(DeterministicRng other)
        {
            _state = other._state;
        }

        /// <summary>지금 상태를 그대로 복사한다 — 전투를 한 시점에서 갈라 볼 때 쓴다.</summary>
        public DeterministicRng Clone() => new DeterministicRng(this);

        public uint NextUInt()
        {
            ulong old = _state;
            _state = unchecked(old * Multiplier + Increment);
            uint xorShifted = (uint)(((old >> 18) ^ old) >> 27);
            int rotation = (int)(old >> 59);
            return (xorShifted >> rotation) | (xorShifted << (-rotation & 31));
        }

        /// <summary>[0, maxExclusive) 안의 수.</summary>
        public int Next(int maxExclusive)
        {
            if (maxExclusive <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            return (int)NextBelow((uint)maxExclusive);
        }

        /// <summary>[minInclusive, maxExclusive) 안의 수.</summary>
        public int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
                throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            uint span = unchecked((uint)(maxExclusive - minInclusive));
            return unchecked(minInclusive + (int)NextBelow(span));
        }

        // 나머지 연산의 치우침을 없애려고 아래쪽 자투리 값은 버리고 다시 뽑는다.
        uint NextBelow(uint bound)
        {
            uint threshold = unchecked(0u - bound) % bound;
            while (true)
            {
                uint r = NextUInt();
                if (r >= threshold)
                    return r % bound;
            }
        }
    }
}

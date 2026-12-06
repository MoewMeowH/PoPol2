using System;

namespace ChessRogue.Core
{
    public enum RoomKind : byte { Battle, Elite, Event }

    public enum EventId : byte
    {
        Forge,      // 대장간: 말 하나를 한 급 위로 교체
        PowderKeg   // 화약고: 다음 전투 시작 때 폭탄 하나, 이기면 보상 하나 더
    }

    public readonly struct Room
    {
        public readonly RoomKind Kind;

        // 전투 · 엘리트일 때만 (이벤트는 null)
        public readonly BattleDef Battle;

        // 이벤트일 때만
        public readonly EventId Event;

        private Room(RoomKind kind, BattleDef battle, EventId ev)
        {
            Kind = kind;
            Battle = battle;
            Event = ev;
        }

        public static Room ForBattle(BattleDef def) => new Room(RoomKind.Battle, def, default);

        public static Room ForElite(BattleDef def) => new Room(RoomKind.Elite, def, default);

        public static Room ForEvent(EventId ev) => new Room(RoomKind.Event, null, ev);
    }

    // 1막 맵: 층마다 방 카드 2~3장. 생성 뒤 바뀌지 않는다.
    public sealed class ActMap
    {
        public const int Floors = 8;

        private readonly Room[][] m_Floors;

        internal ActMap(Room[][] floors)
        {
            m_Floors = new Room[floors.Length][];
            for (int i = 0; i < floors.Length; i++)
                m_Floors[i] = (Room[])floors[i].Clone();
        }

        public ReadOnlySpan<Room> Floor(int index) => m_Floors[index];
    }

    public static class MapGen
    {
        // 엘리트가 나올 수 있는 첫 층 번호 (화면 5층)
        public const int FirstEliteFloor = 4;

        private const double EventChance = 0.25;
        private const double EliteChance = 0.30;

        // 0층은 일반 전투만. 그 뒤 방마다 이벤트(층당 하나) → 엘리트(층당 하나) → 일반 전투 순으로 굴린다.
        // 같은 층 일반 전투의 적은 겹치지 않는다. 마지막 층 이벤트는 대장간만 (화약고는 보스에 적용되지 않음).
        public static ActMap Generate(Random rng)
        {
            ReadOnlySpan<BattleDef> normals = BattleDefs.Normals;
            ReadOnlySpan<BattleDef> elites = BattleDefs.Elites;
            var floors = new Room[ActMap.Floors][];
            var pool = new BattleDef[normals.Length];
            bool anyElite = false;

            for (int f = 0; f < ActMap.Floors; f++)
            {
                var rooms = new Room[2 + rng.Next(2)];
                normals.CopyTo(pool);
                int poolCount = pool.Length;
                bool hasEvent = false, hasElite = false;

                for (int i = 0; i < rooms.Length; i++)
                {
                    if (f > 0 && !hasEvent && rng.NextDouble() < EventChance)
                    {
                        hasEvent = true;
                        bool last = f == ActMap.Floors - 1;
                        rooms[i] = Room.ForEvent(last || rng.Next(2) == 0 ? EventId.Forge : EventId.PowderKeg);
                    }
                    else if (f >= FirstEliteFloor && !hasElite && rng.NextDouble() < EliteChance)
                    {
                        hasElite = true;
                        anyElite = true;
                        rooms[i] = Room.ForElite(elites[rng.Next(elites.Length)]);
                    }
                    else
                    {
                        int k = rng.Next(poolCount);
                        rooms[i] = Room.ForBattle(pool[k]);
                        pool[k] = pool[--poolCount];
                    }
                }

                floors[f] = rooms;
            }

            // 엘리트 카드 보장: 없으면 5~8층 중 한 층의 일반 전투 하나를 엘리트로 바꾼다.
            // 엘리트가 없는 층은 이벤트가 많아야 하나라 일반 전투가 반드시 있다.
            if (!anyElite)
            {
                Room[] rooms = floors[FirstEliteFloor + rng.Next(ActMap.Floors - FirstEliteFloor)];
                int battles = 0;
                foreach (Room r in rooms)
                {
                    if (r.Kind == RoomKind.Battle)
                        battles++;
                }

                int pick = rng.Next(battles);
                for (int i = 0; i < rooms.Length; i++)
                {
                    if (rooms[i].Kind == RoomKind.Battle && pick-- == 0)
                    {
                        rooms[i] = Room.ForElite(elites[rng.Next(elites.Length)]);
                        break;
                    }
                }
            }

            return new ActMap(floors);
        }
    }
}

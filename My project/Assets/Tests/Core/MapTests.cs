using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace ChessRogue.Core.Tests
{
    public class MapTests
    {
        [Test]
        public void Generate_Rules_Seeds0To499()
        {
            for (int seed = 0; seed < 500; seed++)
            {
                ActMap map = MapGen.Generate(new Random(seed));
                bool anyLateElite = false;
                for (int f = 0; f < ActMap.Floors; f++)
                {
                    ReadOnlySpan<Room> rooms = map.Floor(f);
                    Assert.That(rooms.Length, Is.InRange(2, 3), $"seed {seed} floor {f}");

                    int events = 0, elites = 0;
                    var normals = new HashSet<BattleDef>();
                    foreach (Room r in rooms)
                    {
                        if (r.Kind == RoomKind.Event)
                        {
                            events++;
                            Assert.IsNull(r.Battle);
                            if (f == ActMap.Floors - 1)
                                Assert.AreEqual(EventId.Forge, r.Event, $"seed {seed}: last floor event is forge only");
                        }
                        else if (r.Kind == RoomKind.Elite)
                        {
                            elites++;
                            Assert.GreaterOrEqual(f, MapGen.FirstEliteFloor, $"seed {seed} floor {f}");
                            Assert.IsTrue(Contains(BattleDefs.Elites, r.Battle));
                            anyLateElite = true;
                        }
                        else
                        {
                            Assert.IsTrue(Contains(BattleDefs.Normals, r.Battle));
                            Assert.IsTrue(normals.Add(r.Battle), $"seed {seed} floor {f}: same enemy twice");
                        }
                    }

                    if (f == 0)
                        Assert.AreEqual(rooms.Length, normals.Count, $"seed {seed}: first floor is battles only");
                    Assert.LessOrEqual(events, 1, $"seed {seed} floor {f}");
                    Assert.LessOrEqual(elites, 1, $"seed {seed} floor {f}");
                }

                Assert.IsTrue(anyLateElite, $"seed {seed}: no elite card on floors 5~8");
            }
        }

        [Test]
        public void Generate_SameSeed_SameMap()
        {
            ActMap a = MapGen.Generate(new Random(42));
            ActMap b = MapGen.Generate(new Random(42));
            for (int f = 0; f < ActMap.Floors; f++)
            {
                ReadOnlySpan<Room> ra = a.Floor(f), rb = b.Floor(f);
                Assert.AreEqual(ra.Length, rb.Length);
                for (int i = 0; i < ra.Length; i++)
                {
                    Assert.AreEqual(ra[i].Kind, rb[i].Kind);
                    Assert.AreSame(ra[i].Battle, rb[i].Battle);
                    Assert.AreEqual(ra[i].Event, rb[i].Event);
                }
            }
        }

        private static bool Contains(ReadOnlySpan<BattleDef> defs, BattleDef def)
        {
            foreach (BattleDef d in defs)
            {
                if (ReferenceEquals(d, def))
                    return true;
            }

            return false;
        }
    }
}

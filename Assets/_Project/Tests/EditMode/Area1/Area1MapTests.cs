using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sightless.EditorTools.Area1;
using UnityEngine;

namespace Sightless.Tests.Area1
{
    /// <summary>
    /// LD-02: the committed text map of Area 1 and the numbers beside it (Area1Data): enemies, markers, door, spikes; the
    /// lead table; every enemy in one room, on a floor, with a patrol it can walk; and the ways through it, found with the
    /// same tile search as GD-14's area1.py.
    /// </summary>
    public class Area1MapTests
    {
        private Area1Map _map;

        [SetUp]
        public void SetUp() => _map = Area1Map.Load();

        [Test]
        public void Map_HasTwentyEnemies_AndOneOfEachOtherMarker()
        {
            Assert.AreEqual(7, _map.All('s').Length, "Saber Bandits");
            Assert.AreEqual(7, _map.All('p').Length, "Spearmen");
            Assert.AreEqual(6, _map.All('d').Length, "Dart Throwers");
            foreach (char c in "CHTGIAMWg") Assert.AreEqual(1, _map.All(c).Length, $"marker {c}");
            Assert.AreEqual(20 + 9, _map.Markers.Count);
        }

        [Test]
        public void Map_KeepsTheCoordinatesOfGd14_WithTheAshRoomAddedOnTheLeft()
        {
            Assert.AreEqual(404, _map.LastX);
            Assert.AreEqual(-28, _map.MinY);
            Assert.AreEqual(22, _map.MaxY);
            Assert.AreEqual(new Vector2(122.5f, 9f), _map.One('C'));
            Assert.AreEqual(new Vector2(384.5f, -4f), _map.One('H'));
            Assert.AreEqual(new Vector2(77.5f, -8f), _map.One('T'));
            Assert.AreEqual(new Vector2(400.5f, -4f), _map.One('G'));
            Assert.AreEqual(new Vector2(-12.5f, 0f), _map.One('W'));
            Assert.AreEqual(new Vector2(-9.5f, 0f), _map.One('A'));
            Assert.AreEqual(new Vector2(-4.5f, 0f), _map.One('M'));
            Assert.AreEqual(new Vector2(0.5f, 0f), _map.One('g'));
        }

        [Test]
        public void TheAshRoom_IsWalled_WithAWayOutThreeTilesHigh()
        {
            for (int y = _map.MinY; y <= _map.MaxY; y++)
                Assert.IsTrue(_map.IsGround(-17, y) && _map.IsGround(-16, y), $"left wall, y {y}");
            for (int y = 0; y <= 7; y++)
            for (int x = -1; x <= 0; x++)
                Assert.AreEqual(y > 2, _map.IsGround(x, y), $"({x}, {y})");
        }

        [Test]
        public void TheShortcutDoor_IsThreeCellsOnTopOfEachOther()
        {
            CollectionAssert.AreEquivalent(new[] { new Vector2Int(137, 9), new Vector2Int(137, 10), new Vector2Int(137, 11) },
                _map.DoorCells);
        }

        [Test]
        public void Spikes_AreElevenRuns()
        {
            List<Area1Run> runs = Area1Map.Runs(_map.Spikes);

            Assert.AreEqual(11, runs.Count);
            CollectionAssert.AreEquivalent(new[] { 8, 4, 4, 2, 3, 4, 23, 12, 4, 5, 4 }, runs.Select(r => r.Length));
        }

        [Test]
        public void Parse_ReadsWideRowNumbers_AndRejectsAnEmptyMapOrAnUnknownCharacter()
        {
            Area1Map m = Area1Map.Parse("# note\n      0\n  22 #.s\n -28 =^X\n");

            Assert.AreEqual(22, m.MaxY);
            Assert.AreEqual(-28, m.MinY);
            Assert.IsTrue(m.IsGround(-17, 22));
            Assert.AreEqual(new Vector2(-14.5f, 22f), m.One('s'));
            Assert.IsTrue(m.OneWay.Contains(new Vector2Int(-17, -28)));
            Assert.Throws<FormatException>(() => Area1Map.Parse("# nothing\n"));
            Assert.Throws<FormatException>(() => Area1Map.Parse("   0 #?\n"));
        }

        [Test]
        public void Leads_GoFrom140To110_By003_OverElevenRooms()
        {
            float[] leads = Area1Data.LEAD_ROOMS.Select(Area1Data.LeadOf).ToArray();

            Assert.AreEqual(11, leads.Length);
            Assert.AreEqual(1.40f, leads[0], 1e-5f);
            Assert.AreEqual(1.10f, leads[10], 1e-5f);
            for (int i = 1; i < leads.Length; i++)
                Assert.AreEqual(0.03f, leads[i - 1] - leads[i], 1e-4f, Area1Data.LEAD_ROOMS[i]);
            Assert.Throws<ArgumentException>(() => Area1Data.LeadOf("R7"));
        }

        [Test]
        public void EveryEnemy_IsInOneRoomWithALead_AndStandsOnAFloor()
        {
            foreach (Area1Marker m in Enemies())
            {
                Assert.AreEqual(1, Area1Data.ROOMS.Count(r => r.ContainsCell(m.Column, m.Row)), $"{m.Letter} at {m.Feet}");
                Assert.DoesNotThrow(() => Area1Data.LeadOf(Area1Data.RoomAt(m.Column, m.Row).Id));
                Assert.IsTrue(_map.CanStand(m.Column, m.Row), $"{m.Letter} at {m.Feet} stands on nothing");
            }
            CollectionAssert.AreEquivalent(Area1Data.LEAD_ROOMS,
                Enemies().Select(m => Area1Data.RoomAt(m.Column, m.Row).Id).Distinct());
        }

        [Test]
        public void EveryPatrol_BelongsToAnEnemy_AndRunsOverFloor()
        {
            Area1Marker[] walkers = _map.All('s').Concat(_map.All('p')).ToArray();
            Assert.AreEqual(walkers.Length, Area1Data.PATROLS.Length);
            foreach (Area1Marker m in walkers)
            {
                Vector2 patrol = Area1Data.PatrolOf(m);
                Assert.That(m.Feet.x, Is.InRange(patrol.x, patrol.y), $"{m.Letter} at {m.Feet} starts on its patrol");
                for (int x = Mathf.FloorToInt(patrol.x); x <= Mathf.FloorToInt(patrol.y); x++)
                    Assert.IsTrue(_map.CanStand(x, m.Row), $"{m.Letter} at {m.Feet}: no floor at x {x}");
            }
        }

        [Test]
        public void SpikeSites_HaveSafeGroundOnFloor_InTheSameRoom_NotOnSpikes()
        {
            foreach (Area1Run run in Area1Map.Runs(_map.Spikes))
            {
                Area1SpikeSite site = Area1SpikeSite.Of(_map, run);
                Area1Room room = Area1Data.RoomAt(run.XMin, run.Y);
                int banks = run.XMin == 219 ? 1 : 2; // the R9 pit ends at a wall
                Assert.AreEqual(banks, site.SafePoints.Length, $"spikes at x {run.XMin}, y {run.Y}");
                foreach (Vector2 p in site.SafePoints)
                {
                    int y = Mathf.RoundToInt(p.y);
                    foreach (float side in new[] { -0.3f, 0.29f })
                        Assert.IsTrue(_map.CanStand(Mathf.FloorToInt(p.x + side), y), $"SafeGround {p}");
                    Assert.IsTrue(room.Bounds.Contains(p), $"SafeGround {p} in {room.Id}");
                }
                Assert.IsTrue(room.Bounds.Contains(new Vector2(run.XMin, run.Y)), "the camera can see the spikes");
            }
        }

        // ---------- ways through ----------

        [Test]
        public void FromTheWakePoint_EverythingCanBeReached()
        {
            HashSet<Vector2Int> seen = Reach(Cell('W'), doorOpen: false);

            foreach (char c in "AICTHG") Assert.IsTrue(seen.Contains(Cell(c)), $"W → {c}");
        }

        [Test]
        public void FromTheWell_ToTheTeapotAndBack()
        {
            var well = new Vector2Int(133, -18);

            Assert.IsTrue(Reach(well, false).Contains(Cell('T')));
            HashSet<Vector2Int> back = Reach(Cell('T'), false);
            Assert.IsTrue(back.Contains(well));
            Assert.IsTrue(back.Contains(Cell('G')));
        }

        [Test]
        public void TheShortcut_WorksBothWays_OnceOpen()
        {
            var ledge = new Vector2Int(196, 9);

            Assert.IsTrue(Reach(ledge, true).Contains(Cell('C')), "arena → Courtyard Shrine");
            Assert.IsTrue(Reach(Cell('C'), true).Contains(ledge), "Courtyard Shrine → arena");
        }

        private IEnumerable<Area1Marker> Enemies() => _map.Markers.Where(m => "spd".IndexOf(m.Letter) >= 0);

        private Vector2Int Cell(char c)
        {
            Vector2 p = _map.One(c);
            return new Vector2Int(Mathf.FloorToInt(p.x), Mathf.RoundToInt(p.y));
        }

        // The search of area1.py: walk, fall, or jump up to 5 rows and about 9 columns (double jump and dash, one to spare).
        private const int MAX_UP = 5, MAX_DOWN = 12, MAX_SIDE = 12, SIDE = 9;

        private HashSet<Vector2Int> Reach(Vector2Int start, bool doorOpen)
        {
            var seen = new HashSet<Vector2Int> { start };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(start);
            while (queue.Count > 0)
                foreach (Vector2Int q in Next(queue.Dequeue(), doorOpen))
                    if (seen.Add(q)) queue.Enqueue(q);
            return seen;
        }

        private IEnumerable<Vector2Int> Next(Vector2Int p, bool doorOpen)
        {
            foreach (int side in new[] { -1, 1 })
                if (Clear(p.x + side, p.y, doorOpen) && TryFall(p.x + side, p.y, doorOpen, out Vector2Int q)) yield return q;
            for (int dx = -MAX_SIDE; dx <= MAX_SIDE; dx++)
            for (int dy = -MAX_DOWN; dy <= MAX_UP; dy++)
            {
                if (dx == 0 && dy <= 0) continue;
                int reach = dy <= 0 ? SIDE + Math.Min(3, -dy) : SIDE - dy;
                if (Math.Abs(dx) > reach) continue;
                var q = new Vector2Int(p.x + dx, p.y + dy);
                if (Stand(q.x, q.y, doorOpen) && ArcClear(p, q, doorOpen)) yield return q;
            }
        }

        private bool Solid(int x, int y, bool doorOpen) =>
            _map.IsGround(x, y) || !doorOpen && _map.DoorCells.Contains(new Vector2Int(x, y));

        private bool Clear(int x, int y, bool doorOpen) => !Solid(x, y, doorOpen) && !Solid(x, y + 1, doorOpen);

        private bool Stand(int x, int y, bool doorOpen) => Clear(x, y, doorOpen) && _map.CanStand(x, y);

        private bool TryFall(int x, int y, bool doorOpen, out Vector2Int landed)
        {
            while (y > _map.MinY && !_map.IsGround(x, y - 1) && !_map.OneWay.Contains(new Vector2Int(x, y - 1))) y--;
            landed = new Vector2Int(x, y);
            return Stand(x, y, doorOpen);
        }

        private bool ArcClear(Vector2Int from, Vector2Int to, bool doorOpen)
        {
            int top = Math.Max(from.y, to.y) + 1;
            for (int y = from.y; y <= top; y++) if (!Clear(from.x, y, doorOpen)) return false;
            for (int x = from.x; x != to.x; x += Math.Sign(to.x - from.x)) if (!Clear(x, top, doorOpen)) return false;
            for (int y = to.y; y <= top; y++) if (!Clear(to.x, y, doorOpen)) return false;
            return true;
        }
    }
}

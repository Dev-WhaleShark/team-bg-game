using NUnit.Framework;
using UnityEngine;

namespace CheeseStorm.Tests
{
    public sealed class SnowSurfaceTests
    {
        static readonly District Road = Town.Areas[0];

        static StormWorld SetUpWorker(int gear)
        {
            var w = new StormWorld();
            w.Enter(0);
            w.Mice[0].Owned = w.Mice[0].Gear = gear;
            return w;
        }

        [Test]
        public void NearbyScoopsLeaveDifferentHeightsWithinOneMetre()
        {
            var w = SetUpWorker(-1);
            var p = w.Mice[0];
            p.Position = new Vector2(.02f, 2.55f);
            var near = new Vector2(.13f, 3.5f);
            var far = new Vector2(.88f, 3.5f);
            Assert.That(Town.CellAt(near), Is.EqualTo(Town.CellAt(far)));
            w.Input(0, Vector2.zero, Vector2.up, true);
            w.Advance(1.8f);
            Assert.That(w.SnowLevel(Road, near), Is.LessThan(.16f));
            Assert.That(w.SnowLevel(Road, far), Is.GreaterThan(.99f));
            Assert.That(w.Gathered, Is.EqualTo(23040));
            float left = w.SnowLevel(Road, new Vector2(-.001f, 3.5f));
            float right = w.SnowLevel(Road, new Vector2(.001f, 3.5f));
            Assert.That(right, Is.EqualTo(left).Within(.008f));
        }

        [TestCase(1, 0, 800000)]
        [TestCase(1, 1, 1000000)]
        [TestCase(2, 0, 1600000)]
        [TestCase(3, 0, 3200000)]
        public void StartingAtGateSweepsTheWholeBladeIncludingBothCorners(int gear, int level, int lane)
        {
            var w = SetUpWorker(gear);
            var p = w.Mice[0];
            p.Blade = level;
            p.Position = Road.Gate;
            w.Input(0, Vector2.up, Vector2.up, true);
            w.Advance(gear == 3 ? 2.2f : 4.2f);
            Assert.That(w.Gathered, Is.EqualTo(lane));
            Assert.That(w.Remaining[0], Is.EqualTo(Road.Total - lane));
            Assert.That(p.Collected, Is.EqualTo(lane));
        }

        [Test]
        public void UpgradingPowerChangesTheWorkAheadOfAMovingBlade()
        {
            int Dig(int level, bool moving)
            {
                var w = SetUpWorker(1);
                w.Mice[0].Power = level;
                w.Input(0, moving ? Vector2.up : Vector2.zero, Vector2.up, true);
                w.Advance(.8f);
                return w.Gathered;
            }
            Assert.That(Dig(0, false), Is.EqualTo(32000));
            Assert.That(Dig(3, false), Is.EqualTo(46400));
            Assert.That(Dig(3, true), Is.GreaterThan(Dig(0, true)));
        }

        [Test]
        public void RepositioningDoesNotDigAChannelBetweenPlaces()
        {
            var w = SetUpWorker(1);
            w.Input(0, Vector2.zero, Vector2.up, true);
            w.Advance(.1f);
            w.Mice[0].Position += Vector2.up * 5;
            w.Advance(.1f);
            Assert.That(w.Cheese[Road.Index(-2, 0)], Is.LessThan(Road.PerCell));
            Assert.That(w.Cheese[Road.Index(-2, 3)], Is.EqualTo(Road.PerCell));
            Assert.That(w.Cheese[Road.Index(-2, 5)], Is.LessThan(Road.PerCell));
            Assert.That(w.Gathered, Is.EqualTo(8000));
        }

        [TestCase(1)]
        [TestCase(200)]
        [TestCase(1200)]
        public void TwentySecondsAtADoorPayForTwoHundredTicks(int frames)
        {
            var w = SetUpWorker(-1);
            w.Mice[0].Position = Town.Door(0) + Town.Outside(0) * 1.2f;
            w.Input(0, Vector2.zero, -Town.Outside(0), true);
            for (int f = 0; f < frames; ++f) w.Advance(20f / frames);
            Assert.That(w.Gathered, Is.EqualTo(256000));
            Assert.That(w.Mice[0].Gear, Is.EqualTo(-1));
            Assert.That(w.Mice[0].Owned, Is.EqualTo(-1));
        }

        [Test]
        public void CurvedPathKeepsOccupancyWhenMovementIsSplitUp()
        {
            StormWorld Curve(int frames)
            {
                var w = SetUpWorker(1);
                for (int i = 0; i < 32; ++i)
                {
                    var aim = new Vector2(Mathf.Sin(.215f * i) * .85f, 1f).normalized;
                    w.Input(0, aim, aim, true);
                    for (int j = 0; j < frames; ++j) w.Advance(.1f / frames);
                }
                return w;
            }
            var slow = Curve(1);
            var fast = Curve(5);
            int changed = 0;
            for (int i = 0; i < Road.End * StormWorld.Samples; ++i)
                if ((slow.SnowMass(i) == 0) != (fast.SnowMass(i) == 0)) ++changed;
            Assert.That(changed, Is.LessThanOrEqualTo(1));
            Assert.That(fast.Gathered, Is.EqualTo(slow.Gathered).Within(800));
            Assert.That(slow.SnowLevel(Road, new Vector2(-.3f, 2.5f)), Is.LessThan(.1f));
            Assert.That(slow.SnowLevel(Road, new Vector2(-2.25f, 2.5f)), Is.GreaterThan(.9f));
        }

        [Test]
        public void RemoteSnowPreservesAmountsAndEmptySpotsAndInvalidatesTheSurface()
        {
            var w = SetUpWorker(1);
            var copy = SetUpWorker(-1);
            var inside = new Vector2(-1.5f, 1.5f);
            Assert.That(copy.SnowLevel(Road, inside), Is.EqualTo(1).Within(.0001f));
            w.Input(0, Vector2.up, Vector2.up, true);
            w.Advance(1.2f);
            int partialCells = 0, total = 0;
            for (int c = Road.First; c < Road.End; ++c)
            {
                copy.ReadSnow(Road, c, new SnowPatch(w, Road, c));
                int mass = 0;
                for (int k = c * StormWorld.Samples; k < (c + 1) * StormWorld.Samples; ++k)
                {
                    Assert.That(copy.SnowMass(k) == 0, Is.EqualTo(w.SnowMass(k) == 0));
                    mass += copy.SnowMass(k);
                }
                if (mass != 0 && mass != Road.PerCell) ++partialCells;
                Assert.That(mass, Is.EqualTo(w.Cheese[c]));
                total += mass;
            }
            Assert.That(partialCells, Is.Positive);
            Assert.That(total + w.Gathered, Is.EqualTo(Road.Total));
            Assert.That(copy.SnowLevel(Road, inside), Is.Zero);
        }

        [TestCase(0, 0d)]
        [TestCase(75, 32d)]
        [TestCase(150, 64d)]
        [TestCase(234, 99.8d)]
        [TestCase(235, 100d)]
        public void DoorProgressUsesExactMassAndOnlyFinishesAtZero(int ticks, double expected)
        {
            var w = SetUpWorker(-1);
            w.Mice[0].Position = Town.Door(0) + Town.Outside(0) * 1.25f;
            w.Input(0, Vector2.zero, -Town.Outside(0), true);
            for (int i = 0; i < ticks; i++) w.Advance(StormWorld.Interval);
            Assert.That(w.Gathered, Is.EqualTo(Mathf.Min(ticks * 1280, 300000)));
            Assert.That(w.DoorPercent(0), Is.EqualTo(expected));
            Assert.That(w.DoorSnow(0) == 0, Is.EqualTo(expected == 100));
        }

        [Test]
        public void DiggingNextToTheSharedAreaDoesNotChangeTheDoor()
        {
            var w = SetUpWorker(-1);
            var point = new Vector2(-10.125f, -.75f);
            float initial = HouseSnow.Height(w, point);
            w.Mice[0].Position = new Vector2(-3.41f, 1.282f - .95f);
            w.Input(0, Vector2.zero, Vector2.up, true);
            w.Advance(6f);
            Assert.That(w.Gathered, Is.Positive);
            Assert.That(w.DoorSnow(0), Is.EqualTo(1f));
            Assert.That(HouseSnow.Height(w, point), Is.EqualTo(initial).Within(.0001f));
            w.Mice[0].Position = Town.Door(0) + Town.Outside(0) * 1.2f;
            w.Advance(20f);
            Assert.That(HouseSnow.Height(w, point), Is.LessThan(initial));
        }

        [TestCase(Order.Harvester, 3)]
        [TestCase(Order.Snow, 2)]
        public void PracticeCannotSpendOrTransferEarnings(Order trial, int gear)
        {
            var room = new StormRoom();
            var real = room.World;
            real.Mice[0].Position = Town.Door(0) + Town.Outside(0) * 1.2f;
            room.ControlPlayer(Vector2.zero, Vector2.up, true);
            room.Step(24f);
            room.ControlPlayer(Vector2.zero, Vector2.up, false);
            room.Request(Order.BuyEquip, 0);
            Assert.That(real.Mice[0].Credit(real.Grams), Is.EqualTo(250));
            room.Request(trial);
            Assert.That(room.Practicing, Is.True);
            Assert.That(room.World, Is.Not.SameAs(real));
            Assert.That(room.World.Mice[0].Trial, Is.True);
            room.ControlPlayer(Vector2.up, Vector2.up, true);
            room.Step(2f);
            Assert.That(room.World.Grams, Is.GreaterThan(250));
            room.Request(Order.BuyEquip, 0);
            room.Request(Order.ResetTown);
            Assert.That(room.World.Mice[0].Owned, Is.EqualTo(-1));
            Assert.That(room.World.Grams, Is.GreaterThan(250));
            room.Request(Order.ResetStation);
            Assert.That(room.World.Grams, Is.Zero);
            Assert.That(room.World.Mice[0].Gear, Is.EqualTo(gear));
            Assert.That(room.World.Mice[0].Trial, Is.True);
            Assert.That(room.World.Mice[0].Owned, Is.EqualTo(-1));
            room.EndPractice();
            Assert.That(room.World, Is.SameAs(real));
            Assert.That(real.Grams, Is.EqualTo(300));
            Assert.That(real.Mice[0].Gear, Is.EqualTo(0));
            Assert.That(real.Mice[0].Credit(real.Grams), Is.EqualTo(250));
            Assert.That(room.Close().IsCompleted, Is.True);
        }
    }
}

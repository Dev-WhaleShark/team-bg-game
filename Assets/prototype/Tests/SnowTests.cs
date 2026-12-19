using NUnit.Framework;
using UnityEngine;

namespace CheeseStorm.Tests
{
    public sealed class SnowTests
    {
        StormWorld world;
        readonly Vector2 start = new Vector2(-1.5f, .5f);

        [SetUp]
        public void SetUp()
        {
            world = new StormWorld();
            world.Enter(0);
        }

        [Test]
        public void SceneCanCreateTheFourWorkerSlots()
        {
            var root = new GameObject("View initialization");
            try
            {
                var view = root.AddComponent<StormView>();
                Assert.That(view.Actors, Has.Length.EqualTo(StormWorld.Slots));
                Assert.That(view.MouseLook, Is.True);
                Assert.That(view.FirstPerson, Is.True);
                view.NextCamera();
                Assert.That(view.FirstPerson, Is.False);
                Assert.That(view.MouseLook, Is.True);
                view.NextCamera();
                Assert.That(view.MouseLook, Is.False);
                view.NextCamera();
                Assert.That(view.FirstPerson, Is.True);
                view.NextCamera();
                view.ResetCamera();
                Assert.That(view.FirstPerson, Is.True);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ApproachIsOpenWithSnowbanksAlongBothSides()
        {
            for (int z = -1; z >= -6; --z)
            {
                Assert.That(CheeseField.Height(world, new Vector2(-1.5f, z)), Is.Zero);
                Assert.That(CheeseField.Height(world, new Vector2(-.35f, z)), Is.GreaterThan(.12f));
                Assert.That(CheeseField.Height(world, new Vector2(-2.65f, z)), Is.GreaterThan(.12f));
            }
        }

        [Test]
        public void WalkingForwardOpensOneLaneAndPilesSnowOnTheVerge()
        {
            var side = new Vector2(6.32f, .5f);
            float before = CheeseField.Height(world, side);
            // 구매한 폭 2m 눈삽의 한쪽만 구역에 걸치고 이동한다.
            world.Mice[0].Owned = 1;
            Assert.That(world.Apply(0, Order.Equip, 1), Is.True);
            world.Mice[0].Position = new Vector2(-6f, -1.3f);
            world.Input(0, Vector2.up, Vector2.up, true);
            for (int i = 0; i < 45; i++) world.Advance(.1f);
            for (int row = 0; row < 8; row++)
            {
                Vector2 point = new Vector2(-5.5f, row + .5f);
                Assert.That(CheeseField.Height(world, point), Is.Zero);
                Assert.That(world.Cheese[Town.CellAt(point)], Is.Zero);
                Assert.That(world.Cheese[Town.CellAt(point + Vector2.right)], Is.EqualTo(50000));
            }
            Assert.That(world.Gathered, Is.EqualTo(400000));
            Assert.That(world.Mice[0].Collected, Is.EqualTo(world.Gathered));
            Assert.That(CheeseField.Height(world, side), Is.GreaterThan(before));
            Assert.That(world.Apply(0, Order.ResetStation), Is.True);
            Assert.That(CheeseField.Height(world, side), Is.EqualTo(before).Within(.0001f));
            Assert.That(CheeseField.Height(world, start), Is.GreaterThan(.1f));
        }

        [Test]
        public void StationaryShovelingLowersTheSurfaceWithoutRefilling()
        {
            float top = CheeseField.Height(world, start);
            world.Input(0, Vector2.zero, Vector2.up, true);
            world.Advance(1f);
            float midway = CheeseField.Height(world, start);
            Assert.That(midway, Is.GreaterThan(0).And.LessThan(top));
            int total = 0;
            var remaining = world.SelectSnow(1);
            for (int i = 0; i < remaining.Count; ++i) total += world.SnowMass(remaining.Point(i));
            total += world.Gathered;
            world.Advance(6f);
            Assert.That(CheeseField.Height(world, start), Is.Zero);
            world.Input(0, Vector2.up, Vector2.up, false);
            world.Advance(1f);
            Assert.That(world.Gathered, Is.EqualTo(total));
        }

        [Test]
        public void TwoWorkersPushingTheSameLaneOnlyGetCreditOnce()
        {
            world.Enter(1);
            world.Mice[0].Owned = world.Mice[1].Owned = 1;
            world.Apply(0, Order.Equip, 1);
            world.Apply(1, Order.Equip, 1);
            for (int i = 0; i < 2; i++) world.Input(i, Vector2.up, Vector2.up, true);
            // 같은 날의 같은 경로를 두 사람이 미는 경우에도 사라진 총량과 팀/개인 정산이 맞는다.
            world.Mice[0].Position = world.Mice[1].Position = new Vector2(-6f, 6.5f);
            world.Advance(.5f);
            int original = world.Gathered;
            Assert.That(original, Is.Positive.And.LessThanOrEqualTo(56250));
            Assert.That(world.Mice[0].Collected + world.Mice[1].Collected, Is.EqualTo(original));
            Assert.That(world.Remaining[0], Is.EqualTo(Town.Areas[0].Total - original));
            int amount = 0;
            for (int k = 0; k < Town.Areas[0].End * StormWorld.Samples; k++) amount += world.SnowMass(k);
            Assert.That(amount, Is.EqualTo(world.Remaining[0]));
        }

        [Test]
        public void HandsThenSpoonThenShovelAndBackAfterReset()
        {
            var me = world.Mice[0];
            Assert.That(world.ByHand(me), Is.True);
            Assert.That(world.Apply(0, Order.Equip, 1), Is.False);
            world.Input(0, Vector2.up, Vector2.up, true);
            world.Advance(.1f);
            Assert.That(world.Gathered, Is.InRange(1, 49999));
            Assert.That(world.ByHand(me), Is.True);
            world.Advance(4f);
            Assert.That(world.ByHand(me), Is.True);
            Assert.That(world.Grams, Is.GreaterThanOrEqualTo(50));
            Assert.That(world.Apply(0, Order.BuyEquip, 0), Is.True);
            Assert.That(world.ToolName(me), Is.EqualTo("스푼"));
            world.Advance(15f);
            Assert.That(world.Grams, Is.GreaterThanOrEqualTo(250));
            Assert.That(world.ToolName(me), Is.EqualTo("스푼"));
            Assert.That(world.Apply(0, Order.BuyEquip, 1), Is.True);
            Assert.That(world.ToolName(me), Is.EqualTo("눈삽"));
            Assert.That(world.Apply(0, Order.ResetStation), Is.True);
            Assert.That(world.ByHand(me), Is.True);
        }

        [Test]
        public void LateArrivalHasSharedEarningsButChoosesTheirOwnGear()
        {
            world.Input(0, Vector2.up, Vector2.up, true);
            world.Advance(25f);
            Assert.That(world.Grams, Is.GreaterThanOrEqualTo(250));
            world.Enter(2);
            var guest = world.Mice[2];
            Assert.That(world.ByHand(guest), Is.True);
            Assert.That(guest.Span, Is.EqualTo(1));
            Assert.That(guest.Credit(world.Grams), Is.EqualTo(world.Grams));
            Assert.That(world.Apply(2, Order.Equip, 0), Is.False);
            Assert.That(world.Apply(2, Order.BuyEquip, 0), Is.True);
            Assert.That(world.ToolName(guest), Is.EqualTo("스푼"));
            Assert.That(world.ByHand(world.Mice[0]), Is.True);
        }

        [Test]
        public void ScoopingOnlyStopsTheForwardPartOfTheStride()
        {
            var me = world.Mice[0];
            world.Input(0, Vector2.up, Vector2.up, true);
            world.Advance(.2f);
            Assert.That(me.LastTick, Is.Positive);
            Assert.That(me.Velocity, Is.EqualTo(Vector2.zero));
            Vector2 from = me.Position;
            world.Input(0, Vector2.right, Vector2.up, true);
            world.Advance(.1f);
            Assert.That(me.Velocity.x, Is.EqualTo(me.Speed));
            Assert.That((me.Position - from).x, Is.EqualTo(me.Speed * .1f).Within(.0001f));
            world.Input(0, Vector2.down, Vector2.up, true);
            Assert.That(me.Velocity.y, Is.EqualTo(-me.Speed));
        }

        [TestCase(0)]
        [TestCase(1)]
        public void LinkedWorkersCanClearEitherPartnersDoor(int atDoor)
        {
            world.Enter(1);
            for (int i = 0; i < 2; ++i)
            {
                Assert.That(world.Apply(i, Order.Snow), Is.True);
                world.Mice[i].Position = Town.Door(0) + Town.Outside(0) * 1.28f +
                    (i == atDoor ? Vector2.zero : Vector2.left * 2f);
                world.Input(i, Vector2.zero, Vector2.up, true);
            }
            Assert.That(world.Apply(0, Order.Link, 1), Is.True);
            Assert.That(world.Apply(1, Order.Link, 0), Is.True);
            world.Advance(.1f);
            Assert.That(world.Taut(0, 1), Is.True);
            Assert.That(world.DoorSnow(0), Is.LessThan(1));
            Assert.That(world.Gathered, Is.EqualTo(46000));
            world.Mice[0].Position = world.Mice[1].Position = Town.Door(0) + Town.Outside(0) * 1.28f;
            world.Advance(1f);
            Assert.That(world.DoorSnow(0), Is.Zero);
            Assert.That(world.Gathered, Is.EqualTo(Town.WalkCells * Town.Areas[0].PerCell));
            Assert.That(world.Mice[0].Collected + world.Mice[1].Collected, Is.EqualTo(world.Gathered));
        }

        [Test]
        public void BuriedDoorsCanBeDugOutAndShareRoadProgress()
        {
            for (int house = 0; house < Town.Shops.Length; house++)
            {
                world.Reset();
                var door = Town.Door(house);
                var outward = Town.Outside(house);
                var threshold = door + outward * .12f;
                Assert.That(HouseSnow.Height(world, threshold), Is.GreaterThan(.7f));
                var approach = door + outward * 1.1f;
                world.Mice[0].Position = approach;
                world.Input(0, Vector2.zero, -outward, true);
                world.Advance(24f);
                Assert.That(world.DoorSnow(house), Is.Zero);
                Assert.That(HouseSnow.Height(world, threshold), Is.Zero);
                int amount = Town.WalkCells * Town.Areas[Town.Road(house)].PerCell;
                Assert.That(world.Gathered, Is.EqualTo(amount));
                world.Advance(1f);
                Assert.That(world.Gathered, Is.EqualTo(amount));
            }
        }

        [Test]
        public void ClearedSnowJoinsTheNextBankWithoutASeparateRidge()
        {
            world.Input(0, Vector2.up, Vector2.up, true);
            world.Advance(4.1f);
            Assert.That(world.Gathered, Is.EqualTo(52480));
            bool bank = false;
            for (int j = 0; j <= 30; ++j)
            {
                float h = CheeseField.Height(world, start + Vector2.up * (j / 30f));
                if (bank) Assert.That(h, Is.GreaterThan(0), $"끊긴 눈 표면 {j}");
                bank |= h > 0;
            }
            Assert.That(bank, Is.True);
        }

        [Test]
        public void OnlyRemovableSnowUsesTheWorkColor()
        {
            var mesh = new Mesh();
            try
            {
                CheeseField.Build(mesh, world, 0);
                AssertWorkColor(mesh, start, true);
                AssertWorkColor(mesh, new Vector2(-6.5f, 3.5f), false);
                world.Input(0, Vector2.up, Vector2.up, true);
                world.Advance(4f);
                CheeseField.Build(mesh, world, 0);
                AssertWorkColor(mesh, start, false);
                AssertWorkColor(mesh, new Vector2(-6.5f, 3.5f), false);
                AssertWorkColor(mesh, new Vector2(4.5f, 3.5f), true);
                for (int h = 0; h < Town.Shops.Length; h++)
                {
                    HouseSnow.Preview(mesh, h);
                    var n = Town.Outside(h);
                    var p = Town.Door(h) + n * .45f;
                    AssertWorkColor(mesh, p, true);
                    AssertWorkColor(mesh, p + new Vector2(n.y, -n.x) * 1.8f, false);
                }
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        static void AssertWorkColor(Mesh mesh, Vector2 p, bool expected)
        {
            float best = float.MaxValue;
            int index = 0;
            var points = mesh.vertices;
            for (int i = 0; i < points.Length; i++)
            {
                float distance = (new Vector2(points[i].x, points[i].z) - p).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                index = i;
            }
            Assert.That(best, Is.LessThan(.06f));
            var color = mesh.colors32[index];
            Assert.That(color.g > color.b, Is.EqualTo(expected), $"작업 눈 구분 {p}, {color}");
        }

        [Test]
        public void SnowMeshIsContinuousAndSinksBelowTheRoadOnClear()
        {
            var mesh = new Mesh();
            try
            {
                CheeseField.Build(mesh, world, 0);
                Assert.That(mesh.vertexCount, Is.GreaterThan(12 * 8));
                Assert.That(mesh.normals.Length, Is.EqualTo(mesh.vertexCount));
                var a = CheeseField.Height(world, new Vector2(-1.001f, .5f));
                var b = CheeseField.Height(world, new Vector2(-.999f, .5f));
                Assert.That(Mathf.Abs(a - b), Is.LessThan(.02f));
                world.Input(0, Vector2.up, Vector2.up, true);
                world.Advance(4f);
                CheeseField.Build(mesh, world, 0);
                bool found = false;
                foreach (var v in mesh.vertices)
                {
                    if (Mathf.Abs(v.x - start.x) > .001f || Mathf.Abs(v.z - start.y) > .001f) continue;
                    found = true;
                    Assert.That(v.y, Is.LessThan(0));
                }
                Assert.That(found, Is.True);
            }
            finally { Object.DestroyImmediate(mesh); }
        }
    }
}

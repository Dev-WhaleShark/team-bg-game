using NUnit.Framework;
using UnityEngine;

namespace CheeseStorm.Tests
{
    public sealed class WorkshopTests
    {
        StormWorld world;
        MouseState Player => world.Mice[0];

        [SetUp]
        public void SetUp()
        {
            world = new StormWorld();
            world.Enter(0);
        }

        [Test]
        public void PurchaseOnlyLeavesGearUntilEquipped()
        {
            world.Gathered = 49_999;
            Assert.That(world.Apply(0, Order.BuyEquip, 0), Is.False);
            Assert.That(Player.Owned, Is.EqualTo(-1));
            Assert.That(world.ByHand(Player), Is.True);

            world.Gathered++;
            Assert.That(world.Apply(0, Order.BuyTool, 0), Is.True);
            Assert.That(Player.Credit(world.Grams), Is.Zero);
            Assert.That(Player.Owned, Is.Zero);
            Assert.That(Player.Gear, Is.EqualTo(-1));
            Assert.That(world.ToolName(Player), Is.EqualTo(Tool.For(-1).Name));

            Assert.That(world.Apply(0, Order.Equip, 0), Is.True);
            Assert.That(Player.Gear, Is.Zero);
            Assert.That(world.ByHand(Player), Is.False);
            Assert.That(world.ToolName(Player), Is.EqualTo(Tool.All[0].Name));
            Assert.That(world.Apply(0, Order.Equip, -1), Is.True);
            Assert.That(world.Apply(0, Order.Equip, 0), Is.True);
            Assert.That(Player.Credit(world.Grams), Is.Zero);
        }

        [Test]
        public void PurchasesAreSequentialAndPaidFromEachPlayersBalance()
        {
            world.Gathered = 250_000;
            Assert.That(world.Apply(0, Order.BuyEquip, 1), Is.False);
            BuyThrough(1);
            world.Enter(1);
            MouseState teammate = world.Mice[1];
            Assert.That(Player.Owned, Is.EqualTo(1));
            Assert.That(Player.Gear, Is.EqualTo(1));
            Assert.That(Player.Credit(world.Grams), Is.Zero);
            Assert.That(teammate.Owned, Is.EqualTo(-1));
            Assert.That(teammate.Gear, Is.EqualTo(-1));
            Assert.That(teammate.Credit(world.Grams), Is.EqualTo(250));
            Assert.That(world.Apply(1, Order.Equip, 1), Is.False);
            Assert.That(world.Apply(1, Order.BuyTool, 0), Is.True);
            Assert.That(teammate.Credit(world.Grams), Is.EqualTo(200));
            Assert.That(Player.Credit(world.Grams), Is.Zero);
            Assert.That(world.Gathered, Is.EqualTo(250_000));
        }

        [Test]
        public void InvalidAndDuplicateOrdersMakeNoChangesOrEvents()
        {
            world.Gathered = 50_000;
            Assert.That(world.Apply(0, Order.BuyTool, 0), Is.True);
            int accepted = 0;
            world.Ordered += (_, _, _) => accepted++;

            Assert.That(world.Apply(0, Order.BuyEquip, 0), Is.False);
            Assert.That(world.Apply(0, Order.BuyTool, 1), Is.False);
            Assert.That(world.Apply(0, Order.BuyTool, -1), Is.False);
            Assert.That(world.Apply(0, Order.BuyEquip, int.MaxValue), Is.False);
            Assert.That(world.Apply(0, Order.Equip, -2), Is.False);
            Assert.That(world.Apply(0, Order.Power, -1), Is.False);
            Assert.That(world.Apply(0, (Order)255), Is.False);
            Assert.That(world.Apply(-1, Order.BuyEquip, 0), Is.False);
            Assert.That(world.Apply(1, Order.BuyEquip, 0), Is.False);
            Assert.That(accepted, Is.Zero);
            Assert.That(Player.Owned, Is.Zero);
            Assert.That(Player.Gear, Is.EqualTo(-1));
            Assert.That(Player.Power, Is.Zero);
            Assert.That(Player.Credit(world.Grams), Is.Zero);
        }

        [TestCase(Order.Power, 150, 300)]
        [TestCase(Order.Blade, 250, 450)]
        [TestCase(Order.Frame, 200, 400)]
        public void UpgradeRequiresOwnedGearExactBalanceAndCurrentLevel(Order stat, int first, int second)
        {
            world.Gathered = (250 + first - 1) * 1000;
            Assert.That(world.Apply(0, stat, 0), Is.False);
            BuyThrough(1);
            Assert.That(world.Apply(0, Order.Equip, -1), Is.True);
            Assert.That(world.Apply(0, stat, 0), Is.False);
            world.Gathered += 1000;
            Assert.That(world.Apply(0, stat, 0), Is.True);
            Assert.That(Player.Credit(world.Grams), Is.Zero);

            world.Gathered += (2500 + second) * 1000;
            Assert.That(world.Apply(0, stat, 0), Is.False);
            Assert.That(world.Apply(0, stat, 1), Is.False);
            Assert.That(world.Apply(0, Order.Snow), Is.True);
            Assert.That(world.Apply(0, stat, 1), Is.False);
            Assert.That(world.Apply(0, Order.BuyTool, 2), Is.True);
            Assert.That(world.Apply(0, stat, 1), Is.True);
            Assert.That(Player.Level(stat), Is.EqualTo(2));
            Assert.That(Player.Credit(world.Grams), Is.Zero);
        }

        [Test]
        public void CatalogPricesAndUpgradeCapsProduceTheFullCost()
        {
            world.Gathered = 17_100_000;
            BuyThrough(3);
            Assert.That(Player.Credit(world.Grams), Is.EqualTo(2350));
            foreach (Order stat in new[] { Order.Power, Order.Blade, Order.Frame })
            {
                int limit = stat == Order.Power ? 3 : 2;
                Assert.That(Tool.UpgradeLimit(stat), Is.EqualTo(limit));
                for (int level = 0; level < limit; ++level)
                    Assert.That(world.Apply(0, stat, level), Is.True);
                Assert.That(world.Apply(0, stat, limit), Is.False);
                Assert.That(Tool.UpgradeCost(stat, limit), Is.EqualTo(-1));
            }
            Assert.That(Tool.UpgradeCost(Order.Equip, 0), Is.EqualTo(-1));
            Assert.That(Tool.UpgradeCost(Order.Power, -1), Is.EqualTo(-1));
            Assert.That(Player.Credit(world.Grams), Is.Zero);
            Assert.That(Player.Gear, Is.EqualTo(3));
        }

        [TestCase(-1, 12.8f, 1f, 1, 2.1f)]
        [TestCase(0, 28.8f, 1f, 1, 2.1f)]
        [TestCase(1, 40f, 2f, 2, 2.1f)]
        [TestCase(2, 200f, 4f, 2, 2.1f)]
        [TestCase(3, 960f, 8f, 3, 4f)]
        public void PerformanceUsesEquippedToolAndEligibleUpgrades(int gear, float output, float width, int depth, float speed)
        {
            world.Gathered = 17_100_000;
            BuyThrough(3);
            Assert.That(world.Apply(0, Order.Equip, gear), Is.True);
            Assert.That(world.Output(Player), Is.EqualTo(output).Within(.001f));
            Assert.That(Player.Width, Is.EqualTo(width));
            Assert.That(Player.Depth, Is.EqualTo(depth));
            Assert.That(Player.Speed, Is.EqualTo(6f));
            Player.Working = true;
            Assert.That(Player.Speed, Is.EqualTo(speed).Within(.001f));

            bool eligible = gear >= 1;
            Assert.That(world.OutputFor(Player, gear, 1), Is.EqualTo(output * (eligible ? 1.15f : 1f)).Within(.001f));
            Assert.That(Player.WidthFor(gear, 1), Is.EqualTo(width + (eligible ? .5f : 0f)));
            Assert.That(Player.SpeedFor(gear, 1), Is.EqualTo(speed + (eligible ? .25f : 0f)).Within(.001f));
            Assert.That(world.Apply(0, Order.Power, 0), Is.True);
            Assert.That(world.Apply(0, Order.Blade, 0), Is.True);
            Assert.That(world.Apply(0, Order.Frame, 0), Is.True);
            Assert.That(Player.PowerPercent, Is.EqualTo(eligible ? 115 : 100));
            Assert.That(world.Output(Player), Is.EqualTo(output * (eligible ? 1.15f : 1f)).Within(.001f));
            Assert.That(Player.Width, Is.EqualTo(width + (eligible ? .5f : 0f)));
            Assert.That(Player.Speed, Is.EqualTo(speed + (eligible ? .25f : 0f)).Within(.001f));
        }

        [Test]
        public void PopulationModifierUsesTheSameBaseRateForAllPlayerCounts()
        {
            world.Gathered = 2750_000;
            BuyThrough(2);
            world.Enter(1);
            Assert.That(world.Output(Player), Is.EqualTo(200f));
            world.Enter(2);
            Assert.That(world.Output(Player), Is.EqualTo(150f));
            world.Enter(3);
            Assert.That(world.Output(Player), Is.EqualTo(125f));
        }

        [Test]
        public void TrialGearHasNoCostOwnershipOrEffectOnOtherPlayers()
        {
            world.Gathered = 2750_000;
            world.Enter(1);
            Assert.That(world.Apply(0, Order.Harvester), Is.True);
            Assert.That(Player.Gear, Is.EqualTo(3));
            Assert.That(Player.Trial, Is.True);
            Assert.That(Player.Owned, Is.EqualTo(-1));
            Assert.That(Player.Credit(world.Grams), Is.EqualTo(2750));
            Assert.That(world.Mice[1].Gear, Is.EqualTo(-1));
            Assert.That(world.Apply(0, Order.BuyEquip, 2), Is.False);
            Assert.That(world.Apply(0, Order.Equip, 3), Is.False);
            Assert.That(world.Apply(0, Order.Snow), Is.True);
            Assert.That(world.Apply(0, Order.BuyTool, 0), Is.True);
            Assert.That(Player.Gear, Is.EqualTo(2));
            Assert.That(Player.Trial, Is.True);
            Assert.That(world.Apply(0, Order.BuyTool, 1), Is.True);
            Assert.That(world.Apply(0, Order.BuyTool, 2), Is.True);
            Assert.That(world.Apply(0, Order.Equip, 2), Is.True);
            Assert.That(Player.Trial, Is.False);
            Assert.That(Player.Credit(world.Grams), Is.Zero);
        }

        [Test]
        public void EquippingPersonalGearClearsLinks()
        {
            world.Enter(1);
            Assert.That(world.Apply(0, Order.Snow), Is.True);
            Assert.That(world.Apply(1, Order.Snow), Is.True);
            Assert.That(world.Apply(0, Order.Link, 1), Is.True);
            Assert.That(world.Apply(1, Order.Link, 0), Is.True);
            Assert.That(world.Connected(0), Is.EqualTo(3));
            Assert.That(world.Apply(0, Order.Equip, -1), Is.True);
            Assert.That(Player.Trial, Is.False);
            Assert.That(world.Connected(0), Is.EqualTo(1));
            Assert.That(world.Connected(1), Is.EqualTo(2));
        }

        [Test]
        public void StationResetRetainsAffordablePurchasesAndTownResetClearsThem()
        {
            world.Gathered = 430_000;
            BuyThrough(1);
            Assert.That(world.Apply(0, Order.Power, 0), Is.True);
            var entrance = Town.Areas[0];
            world.Remaining[0] = entrance.Total - 20_000;
            Assert.That(world.Apply(0, Order.ResetStation), Is.True);
            Assert.That(Player.Owned, Is.EqualTo(1));
            Assert.That(Player.Power, Is.EqualTo(1));
            Assert.That(Player.Credit(world.Grams), Is.EqualTo(10));

            world.Remaining[0] = entrance.Total - 360_000;
            Assert.That(world.Apply(0, Order.Harvester), Is.True);
            Assert.That(world.Apply(0, Order.ResetStation), Is.True);
            Assert.That(world.Remaining[0], Is.EqualTo(entrance.Total));
            Assert.That(Player.Owned, Is.Zero);
            Assert.That(Player.Gear, Is.EqualTo(-1));
            Assert.That(Player.Power, Is.Zero);
            Assert.That(Player.Trial, Is.False);
            Assert.That(Player.Credit(world.Grams), Is.Zero);

            int round = world.Round;
            Assert.That(world.Apply(0, Order.ResetTown), Is.True);
            Assert.That(world.Round, Is.EqualTo(round + 1));
            Assert.That(world.Gathered, Is.Zero);
            Assert.That(Player.Here, Is.True);
            Assert.That(Player.Owned, Is.EqualTo(-1));
            Assert.That(Player.Gear, Is.EqualTo(-1));
            Assert.That(Player.Credit(world.Grams), Is.Zero);
        }

        [Test]
        public void RoundedFootprintIncludesEdgesAndExcludesSquareCorners()
        {
            var player = new MouseState { Gear = 3, Aim = Vector2.right };
            Vector2 edge = player.Edge;
            Assert.That(player.Covers(edge), Is.True);
            Assert.That(player.Covers(edge + player.Aim * 3f), Is.True);
            Assert.That(player.Covers(edge + player.Aim * 1.5f + player.Right * 4f), Is.True);
            Assert.That(player.Covers(edge + player.Right * 4f), Is.False);
            float diagonal = .9f * Mathf.Sqrt(.5f);
            var arc = edge + player.Aim * (.9f - diagonal) + player.Right * (3.1f + diagonal);
            Assert.That(player.Covers(arc), Is.True);
            Assert.That(player.Covers(arc + player.Right * .01f), Is.False);
        }

        void BuyThrough(int gear)
        {
            for (int item = 0; item <= gear; ++item)
                Assert.That(world.Apply(0, Order.BuyEquip, item), Is.True);
        }
    }
}

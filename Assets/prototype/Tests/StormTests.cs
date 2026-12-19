using NUnit.Framework;
using UnityEngine;

namespace CheeseStorm.Tests
{
    public sealed class StormTests
    {
        StormWorld w;

        [SetUp]
        public void SetUp()
        {
            w = new StormWorld();
            for (int i = 0; i < 4; ++i) w.Enter(i);
        }

        [Test]
        public void FirstPersonMovementFollowsHeadingAtAnyPitch()
        {
            var look = new FirstPersonLook();
            look.Reset(Vector2.right);
            look.Turn(Vector2.up * 2000);
            Assert.That(look.Pitch, Is.EqualTo(-70));
            Assert.That(Vector2.Distance(look.Movement(Vector2.up), Vector2.right), Is.LessThan(.0001f));
            Assert.That(Vector2.Distance(look.Movement(Vector2.right), Vector2.down), Is.LessThan(.0001f));
            look.Turn(Vector2.down * 2000);
            Assert.That(look.Pitch, Is.EqualTo(78));
            Assert.That(look.Movement(Vector2.one).magnitude, Is.EqualTo(1).Within(.0001f));
            Assert.That(Vector2.Dot(look.Forward, Vector2.right), Is.GreaterThan(.999f));
        }

        [Test]
        public void FirstPersonCenterStartsOnTheCellThatTheSpoonCollects()
        {
            var look = new FirstPersonLook();
            var p = w.Mice[0];
            var eye = StormView.At(p.Position, 1.378f);
            int cell = Town.CellAt(look.PingPoint(w, eye));
            Assert.That(cell, Is.EqualTo(Town.CellAt(p.Position + Vector2.up)));
            int before = w.Cheese[cell];
            w.Input(0, Vector2.zero, look.Forward, true);
            w.Advance(StormWorld.Interval);
            Assert.That((int)w.Cheese[cell], Is.LessThan(before));
            look.Turn(Vector2.up * 2000);
            var open = new Vector3(4, 1.38f, 0);
            Assert.That(Vector2.Distance(look.PingPoint(w, open), new Vector2(4, 20)), Is.LessThan(.001f));
        }

        [Test]
        public void FirstPersonPingStopsAtTheNearSideOfAShop()
        {
            var look = new FirstPersonLook();
            look.Turn(Vector2.up * 140);
            var hit = look.PingPoint(w, new Vector3(-2, 1.38f, 15));
            Assert.That(hit.y, Is.InRange(15.94f, 15.99999f));
        }

        [Test]
        public void FirstPersonInvitationUsesNearestVisibleTeammate()
        {
            var look = new FirstPersonLook();
            var p = w.Mice[0];
            w.Mice[1].Position = p.Position - Vector2.up;
            w.Mice[2].Position = p.Position + Vector2.up * 3;
            w.Mice[3].Position = p.Position + Vector2.up * 2;
            var eye = StormView.At(p.Position, 2.4f);
            var feet = new Vector3[StormWorld.Slots];
            for (int i = 0; i < feet.Length; ++i)
                feet[i] = StormView.At(w.Mice[i].Position, CheeseField.Height(w, w.Mice[i].Position));
            Assert.That(look.FindPartner(w, 0, eye, feet), Is.EqualTo(3));
            w.Mice[3].Position += Vector2.right * 1.2f;
            Assert.That(look.FindPartner(w, 0, eye, feet), Is.EqualTo(3), "Use the interpolated pose seen by the player");
            w.Mice[3].Here = false;
            Assert.That(look.FindPartner(w, 0, eye, feet), Is.EqualTo(2));
            look.Turn(Vector2.up * (20f / .13f));
            p.Position = new Vector2(-2, 15);
            w.Mice[2].Position = new Vector2(-2, 22);
            feet[2] = StormView.At(w.Mice[2].Position);
            Assert.That(look.FindPartner(w, 0, StormView.At(p.Position, 1.38f), feet), Is.EqualTo(-1));
        }

        [Test]
        public void FirstPersonLookDoesNotSnapBackWhenServerUpdatesTheWorker()
        {
            var look = new FirstPersonLook();
            look.Turn(new Vector2(300, 40));
            var heading = look.Forward;
            Assert.That(heading.x, Is.GreaterThan(.5f));
            w.Input(0, Vector2.zero, Vector2.left, false);
            Assert.That(look.Forward, Is.EqualTo(heading));
            look.Reset(w.Mice[0].Aim);
            Assert.That(Vector2.Dot(look.Forward, Vector2.left), Is.GreaterThan(.999f));
            Assert.That(look.Pitch, Is.EqualTo(20));
        }

        void At(int i, float x, float z, int gear = 0, bool work = true)
        {
            var p = w.Mice[i];
            p.Position = new Vector2(x, z);
            p.Gear = gear;
            w.Input(i, Vector2.zero, Vector2.up, work);
        }

        void Link(int a, int b)
        {
            bool extend = w.Mice[a].Links != 0 || w.Mice[b].Links != 0;
            var command = extend ? Order.Extend : Order.Link;
            Assert.That(w.Apply(a, command, b), Is.True);
            Assert.That(w.Apply(b, command, a), Is.True);
        }

        [Test]
        public void PackedMapHasExactIntegerMass()
        {
            int total = 0;
            foreach (var d in Town.Areas)
                for (int c = d.First; c < d.End; ++c)
                {
                    Assert.That(Town.CellAt(d.Center(c)), Is.EqualTo(c));
                    Assert.That(w.Cheese[c], Is.EqualTo(d.PerCell));
                    total += w.Cheese[c];
                }
            Assert.That(w.Remaining, Is.EqualTo(new[] {4800000, 1536000, 1536000, 48000000}));
            Assert.That(total, Is.EqualTo(55872000));
        }

        [Test]
        public void QA01_OverlappingSpoonsCannotDoubleCount()
        {
            At(0, -5.5f, -0.5f);
            At(1, -5.5f, -0.5f);
            int initial = 0;
            var selected = w.SelectSnow(1);
            for (int i = 0; i < selected.Count; ++i) initial += w.SnowMass(selected.Point(i));
            Assert.That(initial, Is.GreaterThan(3600));
            w.Advance(((initial - 1) / 3600) * .1f);
            Assert.That(initial - w.Gathered, Is.InRange(1, 3600));
            w.Advance(.1f);
            Assert.That(w.Gathered, Is.EqualTo(initial));
            Assert.That(w.Mice[0].Collected + w.Mice[1].Collected, Is.EqualTo(initial));
            Assert.That(w.Grams, Is.EqualTo(initial / 1000));
            w.Advance(.1f);
            Assert.That(w.Gathered, Is.EqualTo(initial));
            Assert.That(w.Mice[0].LastTick, Is.Zero);
        }

        [Test]
        public void UnusedBudgetIsRedistributedAcrossNonEmptySamples()
        {
            At(0, -5.5f, -.5f);
            // 첫 타격의 중심이 먼저 소진되더라도 남은 예산은 주위의 눈을 치운다.
            for (int i = 1; i <= 20; i++)
            {
                w.Advance(.1f);
                Assert.That(w.Gathered, Is.EqualTo(i * 1800));
            }
            Assert.That(w.SnowMass(StormWorld.SnowIndex(Town.Areas[0], 3, 3)), Is.Zero);
            Assert.That(w.Cheese[0], Is.Positive);
            Assert.That(w.Cheese[1], Is.LessThan(50000));
        }

        [TestCase(4, 8)]
        [TestCase(8, 12)]
        public void QA02_ClothGrowsWithoutIncreasingTotal(int gap, int width)
        {
            At(0, -gap / 2f, -0.5f, 2);
            At(1, gap / 2f, -0.5f, 2);
            Link(0, 1);
            for (int i = 0; i < 10; ++i) w.Advance(0.1f);
            Assert.That(w.Mice[0].Span, Is.EqualTo(width));
            Assert.That(w.Gathered, Is.EqualTo(287500));
            Assert.That(w.Cheese[5], Is.LessThan(50000));
        }

        [Test]
        public void QA03_MiddleMenuSplitsFourWorkersAndRestoresImmediately()
        {
            for (int i = 0; i < 4; ++i) At(i, -9 + 6 * i, 51.5f, 2);
            Link(0, 1);
            Link(2, 3);
            Link(1, 2);
            Assert.That(w.Apply(3, Order.Extend, 0), Is.False);
            w.Advance(0.1f);
            Assert.That(w.Gathered, Is.EqualTo(57500));
            w.Input(1, Vector2.zero, Vector2.up, false);
            w.Advance(0.1f);
            Assert.That(w.Mice[0].LastTick, Is.EqualTo(12500));
            Assert.That(w.Mice[1].LastTick, Is.Zero);
            Assert.That(w.Mice[2].LastTick + w.Mice[3].LastTick, Is.EqualTo(28750));
            Assert.That(w.Mice[2].Partners, Is.EqualTo(2));
            w.Input(1, Vector2.zero, Vector2.up, true);
            w.Advance(0.1f);
            Assert.That(w.Mice[3].Partners, Is.EqualTo(4));
            w.Leave(1);
            w.Advance(0.1f);
            Assert.That(w.Mice[0].Links, Is.Zero);
            Assert.That(w.Mice[2].Partners, Is.EqualTo(2));
        }

        [Test]
        public void DuplicateAcceptCannotDetachAndStalledWorkersStayInFrame()
        {
            At(0, -2, -.5f, 2);
            At(1, 2, -.5f, 2);
            Link(0, 1);
            w.Apply(1, Order.Link, 0);
            w.Input(1, Vector2.zero, Vector2.up, false);
            w.Advance(.1f);
            Assert.That(w.Mice[1].Links, Is.EqualTo(1));
            Assert.That(w.Mice[0].Partners, Is.EqualTo(1));
            Assert.That(w.Connected(0), Is.EqualTo(3));
            Assert.That(w.Apply(1, Order.Unlink), Is.True);
            Assert.That(w.Connected(0), Is.EqualTo(1));
            Assert.That(w.Mice[1].Links, Is.Zero);
        }

        [Test]
        public void LinkRejectsWallsAndBreaksOnlyAfterOneSecond()
        {
            At(0, -4.5f, 18, 2);
            At(1, 0.5f, 18, 2);
            Assert.That(w.Apply(0, Order.Link, 1), Is.False);
            At(0, -3, -0.5f, 2);
            At(1, 3, -0.5f, 2);
            Link(0, 1);
            w.Input(1, Vector2.zero, Vector2.right, true);
            w.Advance(0.1f);
            Assert.That(w.Taut(0, 1), Is.False);
            At(1, 6, -0.5f, 2);
            w.Advance(0.9f);
            Assert.That(w.Mice[0].Links, Is.EqualTo(2));
            At(1, 3, -0.5f, 2);
            w.Advance(0.1f);
            Assert.That(w.Taut(0, 1), Is.True);
            At(1, 6, -0.5f, 2);
            w.Advance(1f);
            Assert.That(w.Mice[0].Links, Is.Zero);
        }

        [Test]
        public void EarnedCreditsDoNotBuyOrBoostToolsAutomatically()
        {
            Assert.That(w.Apply(0, Order.Power), Is.False);
            w.Gathered = 720000;
            var p = w.Mice[0];
            Assert.That(w.ByHand(p), Is.True);
            Assert.That(w.Apply(0, Order.Equip, 1), Is.False);
            Assert.That(w.Apply(0, Order.BuyTool, 0), Is.True);
            Assert.That(w.Apply(0, Order.BuyEquip, 1), Is.True);
            Assert.That(w.Apply(0, Order.Power), Is.True);
            Assert.That(w.Apply(0, Order.Blade), Is.True);
            Assert.That(p.Credit(w.Grams), Is.EqualTo(70));
            Assert.That(w.Mice[1].Credit(w.Grams), Is.EqualTo(720));
            Assert.That(w.Output(p), Is.EqualTo(28.75f));
            Assert.That(p.Width, Is.EqualTo(2.5f));
            Assert.That(w.Apply(0, Order.Power, 1), Is.False);
            Assert.That(w.Apply(0, Order.Frame), Is.False);
            Assert.That(p.Credit(w.Grams), Is.EqualTo(70));
            Assert.That(w.Output(w.Mice[1]), Is.EqualTo(8));
        }

        void Drive(int district, float x)
        {
            var d = Town.Areas[district];
            w.Apply(0, Order.Travel, district);
            w.Mice[0].Position = new Vector2(x, d.Z - 1.5f);
            w.Input(0, Vector2.up, Vector2.up, true);
            for (int t = 0; t < Mathf.CeilToInt((d.Length + 1.6f) / .4f); t++) w.Advance(.1f);
            w.Input(0, Vector2.zero, Vector2.up, false);
        }

        void Plow(int area)
        {
            var d = Town.Areas[area];
            for (float left = d.X; left < d.X + d.Width; left += 8)
                Drive(area, Mathf.Min(left + 4, d.X + d.Width - 4));
        }

        [Test]
        public void StationRestoresOnceAndResetRestoresMass()
        {
            w.Apply(0, Order.Harvester);
            Plow(0);
            Assert.That(w.Restored(0), Is.True);
            Assert.That(w.Remaining[0], Is.Zero);
            Assert.That(w.Gathered, Is.EqualTo(4800000));
            float stamp = w.Finished[0];
            w.Advance(0.5f);
            Assert.That(w.Finished[0], Is.EqualTo(stamp));
            Assert.That(w.Apply(1, Order.ResetStation), Is.False);
            w.Apply(0, Order.ResetStation);
            Assert.That(w.Restored(0), Is.False);
            Assert.That(w.Gathered, Is.Zero);
            Assert.That(w.Mice[0].Gear, Is.EqualTo(-1));
        }

        [Test]
        public void EightMetrePlowClearsTenBenchesInThreePasses()
        {
            w.Apply(0, Order.Harvester);
            Drive(3, -8);
            Assert.That(w.Gathered, Is.EqualTo(16_000_000));
            Drive(3, 0);
            Assert.That(w.Gathered, Is.EqualTo(32_000_000));
            Drive(3, 8);
            Assert.That(w.Gathered, Is.EqualTo(48_000_000));
            Assert.That(w.Finished[3], Is.InRange(29f, 32f));
            for (int i = 1; i <= 10; ++i) Assert.That(w.Restored(i), Is.True);
        }

        [Test]
        public void StartByHandThenBuySpoonsAndShovelsToFinishStation()
        {
            w.Leave(2);
            w.Leave(3);
            var station = Town.Areas[0];
            for (int row = 0; row < 8; ++row)
                for (int col = 0; col < 6; ++col)
                {
                    int cell = row * station.Width + col;
                    for (int i = 0; i < 2; ++i)
                    {
                        int c = cell + 6 * i;
                        w.Mice[i].Position = station.Center(c) - Vector2.up;
                        var p = w.Mice[i];
                        if (p.Owned < 1 && p.Credit(w.Grams) >= Tool.All[p.Owned + 1].Cost)
                            Assert.That(w.Apply(i, Order.BuyEquip, p.Owned + 1), Is.True);
                        w.Input(i, Vector2.zero, Vector2.up, true);
                    }
                    for (int tick = 0; tick < 70 && (w.Cheese[cell] > 0 || w.Cheese[cell + 6] > 0); ++tick)
                        w.Advance(.1f);
                }
            Assert.That(w.Mice[0].Owned, Is.EqualTo(1));
            Assert.That(w.Mice[1].Owned, Is.EqualTo(1));
            // 둥근 손자국 사이의 첫 줄 잔설은 실제 플레이와 동일하게 F로 마무리한다.
            Assert.That(w.IsLast(0), Is.True);
            Assert.That(w.Remaining[0], Is.InRange(1, station.Total / 200));
            for (int i = 0; i < 2; ++i) Assert.That(w.Apply(i, Order.Residue), Is.True);
            w.Advance(.4f);
            Assert.That(w.Remaining[0], Is.Zero);
            Assert.That(w.Gathered, Is.EqualTo(4800000));
            Assert.That(w.Restored(0), Is.True);
            Assert.That(w.Mice[0].Collected + w.Mice[1].Collected, Is.EqualTo(w.Gathered));
        }

        [Test]
        public void InviteExpiresAndTheSixtyDegreeLimitIsInclusive()
        {
            At(0, -2, -.5f, 2, false);
            At(1, 2, -.5f, 2, false);
            Assert.That(w.Apply(0, Order.Link, 1), Is.True);
            w.Advance(5.01f);
            Assert.That(w.Mice[1].Offer, Is.EqualTo(-1));
            Assert.That(w.Apply(1, Order.Link, -1), Is.False);
            Link(0, 1);
            w.Input(0, Vector2.zero, Vector2.up, true);
            w.Input(1, Vector2.zero, new Vector2(Mathf.Sqrt(.75f), .5f), true);
            w.Advance(.1f);
            Assert.That(w.Taut(0, 1), Is.True);
            w.Input(1, Vector2.zero, new Vector2(.87f, .49f), true);
            w.Advance(.1f);
            Assert.That(w.Taut(0, 1), Is.False);
            Assert.That(w.Mice[1].Links, Is.EqualTo(1));
        }

        [Test]
        public void LastHalfPercentCanOnlyBeSweptFromInsideDistrict()
        {
            var a = Town.Areas[0];
            for (int c = 1; c < a.End; ++c) w.ReadSnow(a, c, default);
            w.Remaining[0] = a.PerCell;
            w.Gathered = a.Total - a.PerCell;
            At(0, -5.5f, -.5f, 1);
            w.Advance(1.1f);
            Assert.That(w.Remaining[0], Is.EqualTo(22500));
            Assert.That(w.IsLast(0), Is.True);
            Assert.That(w.Apply(0, Order.Residue), Is.False);
            At(0, 3, 5, 1);
            Assert.That(w.Apply(0, Order.Residue), Is.True);
            w.Advance(1.1f);
            Assert.That(w.Gathered, Is.EqualTo(a.Total));
            Assert.That(w.Remaining[0], Is.Zero);
            Assert.That(w.Mice[0].Residue, Is.False);
        }

        [Test]
        public void AllFourDistrictsCanFinishAndRestartWithoutLosingTheParty()
        {
            w.Apply(0, Order.Harvester);
            for (int i = 0; i < 4; ++i)
            {
                Plow(i);
                Assert.That(w.Remaining[i], Is.Zero, Town.Areas[i].Name);
                Assert.That(w.Finished[i], Is.GreaterThan(w.Started[i]));
            }
            Assert.That(w.Done, Is.True);
            Assert.That(w.Gathered, Is.EqualTo(55872000));
            float completed = w.Elapsed;
            w.Advance(3f);
            Assert.That(w.Elapsed, Is.EqualTo(completed));
            Assert.That(w.Apply(1, Order.ResetTown), Is.False);
            Assert.That(w.Apply(0, Order.ResetTown), Is.True);
            Assert.That(w.Online, Is.EqualTo(4));
            Assert.That(w.Done, Is.False);
            Assert.That(w.Mice[0].Owned, Is.EqualTo(-1));
            Assert.That(w.Time, Is.Zero);
            Assert.That(w.Mice[0].Rate, Is.Zero);
            Assert.That(w.Remaining, Is.EqualTo(new[] {4800000, 1536000, 1536000, 48000000}));
        }

        [Test]
        public void MovementNormalizesAndRespectsBuildingWalls()
        {
            At(0, 0, -3);
            w.Input(0, Vector2.one, Vector2.right, false);
            w.Advance(0.5f);
            Assert.That((w.Mice[0].Position - new Vector2(0, -3)).magnitude, Is.EqualTo(3).Within(0.001f));
            At(0, 10, -1);
            w.Input(0, Vector2.up, Vector2.up, false);
            w.Advance(2);
            Assert.That(w.Mice[0].Position.y, Is.EqualTo(-0.46f).Within(0.001f));
        }
    }
}

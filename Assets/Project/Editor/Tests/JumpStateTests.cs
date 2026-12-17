using NUnit.Framework;
using whaleshark.Gameplay;

namespace whaleshark.Tests
{
    public class JumpStateTests
    {
        [TestCase(0f)]
        [TestCase(0.001f)]
        public void ShortBufferAllowsOneAttemptOnNextTick(float bufferTime)
        {
            var jump = new JumpState();
            jump.RecordPress(0.001);

            Assert.IsTrue(jump.Step(0.02, true, 2, 0f, bufferTime));
            Assert.IsFalse(jump.IsGrounded);
            Assert.IsFalse(jump.Step(0.04, false, 2, 0f, bufferTime));
        }

        [Test]
        public void ZeroBufferDoesNotRetryFailedAttemptOnLanding()
        {
            var jump = new JumpState();
            jump.RecordPress(0.01);

            Assert.IsFalse(jump.Step(0.02, false, 1, 0.1f, 0f));
            Assert.IsFalse(jump.Step(0.04, true, 1, 0.1f, 0f));
            Assert.IsTrue(jump.IsGrounded);
        }

        [TestCase(0.06, true)]
        [TestCase(0.115, false)]
        public void BufferExpiresRelativeToPressTime(double landingTime, bool expected)
        {
            var jump = new JumpState();
            jump.RecordPress(0.01);
            Assert.IsFalse(jump.Step(0.02, false, 1, 0f, 0.1f));
            Assert.AreEqual(expected, jump.Step(landingTime, true, 1, 0f, 0.1f));
            Assert.IsFalse(jump.Step(landingTime + 0.02, true, 1, 0f, 0.1f));
        }

        [Test]
        public void DisabledJumpDiscardsPressEvenOnGround()
        {
            var jump = new JumpState();
            jump.RecordPress(0.01);

            Assert.IsFalse(jump.Step(0.02, true, 0, 0.1f, 0.1f));
            Assert.IsTrue(jump.IsGrounded);
            Assert.IsFalse(jump.Step(0.04, true, 1, 0.1f, 0.1f));
        }

        [TestCase(0f, 0.02, false)]
        [TestCase(0.1f, 0.04, true)]
        [TestCase(0.1f, 0.12, false)]
        public void WalkingOffLedgeLimitsGroundJump(float coyoteTime, double time, bool expected)
        {
            var jump = new JumpState();
            Assert.IsFalse(jump.Step(0, true, 1, coyoteTime, 0f));
            jump.RecordPress(time - 0.01);

            Assert.AreEqual(expected, jump.Step(time, false, 1, coyoteTime, 0f));
            jump.RecordPress(time + 0.01);
            Assert.IsFalse(jump.Step(time + 0.02, false, 1, coyoteTime, 0f));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void FallingAfterCoyoteTimeUsesOneJumpSlot(int maxJumps)
        {
            var jump = new JumpState();
            jump.Step(0, true, maxJumps, 0.1f, 0f);
            jump.Step(0.12, false, maxJumps, 0.1f, 0f);

            for (int i = 1; i <= maxJumps; i++)
            {
                double time = 0.12 + i * 0.02;
                jump.RecordPress(time - 0.01);
                Assert.AreEqual(i < maxJumps, jump.Step(time, false, maxJumps, 0.1f, 0f));
            }
        }

        [Test]
        public void LingeringGroundDoesNotRechargeWhileRising()
        {
            var jump = new JumpState();
            jump.RecordPress(0.01);
            Assert.IsTrue(jump.Step(0.02, true, 1, 0.1f, 0f));
            Assert.IsFalse(jump.Step(0.04, true, 1, 0.1f, 0f, isRising: true));
            Assert.IsFalse(jump.IsGrounded);

            jump.RecordPress(0.05);
            Assert.IsFalse(jump.Step(0.06, true, 1, 0.1f, 0f, isRising: true));
            Assert.IsFalse(jump.Step(0.08, false, 1, 0.1f, 0f));
            Assert.IsFalse(jump.Step(0.10, true, 1, 0.1f, 0f));
            Assert.IsTrue(jump.IsGrounded);

            jump.RecordPress(0.11);
            Assert.IsTrue(jump.Step(0.12, true, 1, 0.1f, 0f));
        }

        [Test]
        public void ShortJumpCanLandInsideTheGroundProbe()
        {
            var jump = new JumpState();
            jump.RecordPress(0.01);
            Assert.IsTrue(jump.Step(0.02, true, 1, 0f, 0f));
            Assert.IsFalse(jump.Step(0.04, true, 1, 0f, 0f, isRising: true));
            Assert.IsFalse(jump.IsGrounded);
            Assert.IsFalse(jump.Step(0.06, true, 1, 0f, 0f, isRising: false));
            Assert.IsTrue(jump.IsGrounded);
            jump.RecordPress(0.07);
            Assert.IsTrue(jump.Step(0.08, true, 1, 0f, 0f));
        }

        [Test]
        public void DoubleJumpRequiresTwoPressesAndStopsAtLimit()
        {
            var jump = new JumpState();
            jump.RecordPress(0.01);
            Assert.IsTrue(jump.Step(0.02, true, 2, 0.1f, 0.1f));
            Assert.IsFalse(jump.Step(0.04, false, 2, 0.1f, 0.1f));
            jump.RecordPress(0.05);
            Assert.IsTrue(jump.Step(0.06, false, 2, 0.1f, 0.1f));
            jump.RecordPress(0.07);
            Assert.IsFalse(jump.Step(0.08, false, 2, 0.1f, 0.1f));
        }

        [Test]
        public void ClearPressCancelsBufferedJumpWithoutRestoringAirJump()
        {
            var jump = new JumpState();
            jump.RecordPress(0.01);
            Assert.IsTrue(jump.Step(0.02, false, 2, 0.1f, 0.1f));
            jump.RecordPress(0.03);
            Assert.IsFalse(jump.Step(0.04, false, 2, 0.1f, 0.1f));
            jump.ClearPress();
            jump.RecordPress(0.05);
            Assert.IsFalse(jump.Step(0.06, false, 2, 0.1f, 0.1f));
            jump.ClearPress();
            Assert.IsFalse(jump.Step(0.08, true, 2, 0.1f, 0.1f));
        }
    }
}

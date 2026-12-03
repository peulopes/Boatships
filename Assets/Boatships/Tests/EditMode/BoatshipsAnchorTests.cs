using System.Collections.Generic;
using NUnit.Framework;

namespace Boatships.Tests
{
    public sealed class BoatshipsAnchorTests
    {
        private const float Step = 0.02f;
        private const float FullSpeed = 2.25f;

        /// <summary>Runs the anchor for <paramref name="seconds"/> on a ship that keeps her speed under sail until the
        /// anchor takes her. Returns the degrees she swung; <paramref name="speed"/> ends as her final speed.</summary>
        private static float Run(BoatshipsAnchor anchor, float seconds, ref float speed, out bool held, out bool slid)
        {
            float swung = 0f;
            held = false; slid = false;
            int steps = UnityEngine.Mathf.CeilToInt(seconds / Step);
            for (int i = 0; i < steps; i++)
            {
                AnchorPull pull = anchor.Step(Step, speed, FullSpeed);
                held = pull.Held;
                slid |= pull.Sliding;
                speed = pull.Speed;
                swung += pull.Yaw;
            }
            return swung;
        }

        private static float Run(BoatshipsAnchor anchor, float seconds, ref float speed, out bool held) =>
            Run(anchor, seconds, ref speed, out held, out _);

        [Test]
        public void SheSailsOnUntilTheAnchorBites()
        {
            var anchor = new BoatshipsAnchor();
            float speed = FullSpeed;
            Assert.IsTrue(anchor.LetGo(0f));
            Run(anchor, BoatshipsAnchor.FallSeconds - 0.1f, ref speed, out bool held);
            Assert.IsFalse(held);
            Assert.AreEqual(FullSpeed, speed, 1e-4f);
            Assert.AreEqual(AnchorState.Falling, anchor.State);
        }

        [Test]
        public void LetGoWithTheHelmAmidshipsBringsHerUpWithoutTurning()
        {
            var anchor = new BoatshipsAnchor();
            float speed = FullSpeed;
            anchor.LetGo(0f);
            float swung = Run(anchor, BoatshipsAnchor.FallSeconds + BoatshipsAnchor.BringUpSeconds + 0.1f, ref speed, out bool held);
            Assert.IsTrue(held);
            Assert.AreEqual(AnchorState.Holding, anchor.State);
            Assert.AreEqual(0f, speed, 1e-4f);
            Assert.AreEqual(0f, swung, 1e-4f);
            Assert.AreEqual(1, anchor.Side, "With the helm amidships the starboard bower is let go.");
        }

        [Test]
        public void HelmHardOverAtFullSpeedSwingsHerNearlyAboutAndLeavesHerHeld()
        {
            var anchor = new BoatshipsAnchor();
            float speed = FullSpeed;
            anchor.LetGo(1f);
            float swung = Run(anchor, BoatshipsAnchor.FallSeconds + BoatshipsAnchor.SwingSeconds + 0.1f, ref speed, out bool held, out bool slid);
            Assert.AreEqual(BoatshipsAnchor.LargestSwingDegrees, swung, 0.01f);
            Assert.IsTrue(slid, "She should skid along her old course while her bow comes round.");
            Assert.IsTrue(held);
            Assert.AreEqual(AnchorState.Holding, anchor.State);
            Assert.AreEqual(0f, speed, 1e-4f);
        }

        [Test]
        public void HelmToPortSwingsHerToPortByHerWay()
        {
            var anchor = new BoatshipsAnchor();
            float speed = FullSpeed * 0.65f;
            anchor.LetGo(-1f);
            float swung = Run(anchor, BoatshipsAnchor.FallSeconds + BoatshipsAnchor.SwingSeconds + 0.1f, ref speed, out _);
            float expected = (BoatshipsAnchor.SmallestSwingDegrees + BoatshipsAnchor.LargestSwingDegrees) * 0.5f;
            Assert.AreEqual(-expected, swung, 0.01f);
            Assert.AreEqual(-1, anchor.Side);
        }

        [Test]
        public void SwingDiesAwayEvenlyWithHerWay()
        {
            var anchor = new BoatshipsAnchor();
            float speed = FullSpeed;
            anchor.LetGo(1f);
            Run(anchor, BoatshipsAnchor.FallSeconds + Step * 1.5f, ref speed, out _);
            Assert.AreEqual(AnchorState.Swinging, anchor.State);
            float lastYaw = float.MaxValue, lastSpeed = speed;
            while (anchor.State == AnchorState.Swinging)
            {
                AnchorPull pull = anchor.Step(Step, speed, FullSpeed);
                Assert.LessOrEqual(pull.Yaw, lastYaw + 1e-4f, "The bow should come round fastest at the snub.");
                Assert.LessOrEqual(pull.Speed, lastSpeed + 1e-4f);
                lastYaw = pull.Yaw; lastSpeed = speed = pull.Speed;
            }
            Assert.AreEqual(0f, speed, 1e-4f);
        }

        [Test]
        public void TooLittleWayOnlyStopsHer()
        {
            var anchor = new BoatshipsAnchor();
            float speed = FullSpeed * (BoatshipsAnchor.SwingWay - 0.1f);
            anchor.LetGo(1f);
            float swung = Run(anchor, BoatshipsAnchor.FallSeconds + BoatshipsAnchor.BringUpSeconds, ref speed, out bool held);
            Assert.AreEqual(0f, swung, 1e-4f);
            Assert.IsTrue(held);
            Assert.AreEqual(AnchorState.Holding, anchor.State);
        }

        [Test]
        public void SheRidesAtAnchorUntilTheCrewHaveWeighedIt()
        {
            var anchor = new BoatshipsAnchor();
            float speed = 0f;
            anchor.LetGo(0f);
            Assert.IsFalse(anchor.Weigh(), "An anchor still falling cannot be weighed.");
            Assert.IsFalse(anchor.LetGo(1f), "Only one anchor goes at a time.");
            Run(anchor, BoatshipsAnchor.FallSeconds + 0.1f, ref speed, out _);
            Assert.IsTrue(anchor.Weigh());
            Assert.IsFalse(anchor.Weigh());
            Run(anchor, BoatshipsAnchor.WeighSeconds - 0.1f, ref speed, out bool held);
            Assert.IsTrue(held, "She stays held while the crew are still heaving.");
            Assert.AreEqual(AnchorState.Weighing, anchor.State);
            Run(anchor, 0.2f, ref speed, out held);
            Assert.IsFalse(held);
            Assert.AreEqual(AnchorState.Stowed, anchor.State);
            Assert.IsTrue(anchor.LetGo(0f), "Once weighed it can be let go again.");
        }

        [Test]
        public void EveryChangeIsAnnouncedInOrder()
        {
            var anchor = new BoatshipsAnchor();
            var seen = new List<AnchorState>();
            anchor.StateChanged += seen.Add;
            float speed = FullSpeed;
            anchor.LetGo(1f);
            Run(anchor, BoatshipsAnchor.FallSeconds + BoatshipsAnchor.SwingSeconds + 0.1f, ref speed, out _);
            anchor.Weigh();
            Run(anchor, BoatshipsAnchor.WeighSeconds + 0.1f, ref speed, out _);
            CollectionAssert.AreEqual(new[] { AnchorState.Falling, AnchorState.Swinging, AnchorState.Holding,
                AnchorState.Weighing, AnchorState.Stowed }, seen);
        }

        [Test]
        public void StowingFreesHerAtOnce()
        {
            var anchor = new BoatshipsAnchor();
            float speed = 0f;
            anchor.LetGo(0f);
            Run(anchor, BoatshipsAnchor.FallSeconds + 0.1f, ref speed, out _);
            anchor.Stow();
            Assert.AreEqual(AnchorState.Stowed, anchor.State);
            Assert.IsFalse(anchor.Step(Step, 1f, FullSpeed).Held);
        }
    }
}

using NUnit.Framework;
using UnityEngine;

namespace Boatships.Tests
{
    public sealed class ShipCrashMathTests
    {
        private static ShipFootprint Ship(float x, float z, Vector2 forward, Vector2 velocity = default) =>
            new ShipFootprint(new Vector2(x, z), forward, 1f, 2.5f, velocity);

        [Test]
        public void ShipsFarApartDoNotTouch()
        {
            Assert.IsFalse(ShipCrashMath.TryContact(Ship(0f, 0f, Vector2.up), Ship(5f, 0f, Vector2.up), out _));
        }

        [Test]
        public void SideBySideHullsOverlapByTheirWidthsAndPushApartSideways()
        {
            Assert.IsTrue(ShipCrashMath.TryContact(Ship(0f, 0f, Vector2.up), Ship(1.5f, 0f, Vector2.up), out ShipContact contact));
            Assert.AreEqual(0.5f, contact.Depth, 1e-4f);
            Assert.AreEqual(1f, contact.Normal.x, 1e-4f);
            Assert.AreEqual(0f, contact.Normal.y, 1e-4f);
        }

        [Test]
        public void RotatedHullsAreTestedAlongTheirOwnAxes()
        {
            // The second ship lies across the first's bow, 3 m ahead: her beam (1 m) + the first's half length (2.5 m) overlap by 0.5 m.
            Assert.IsTrue(ShipCrashMath.TryContact(Ship(0f, 0f, Vector2.up), Ship(0f, 3f, Vector2.right), out ShipContact contact));
            Assert.AreEqual(0.5f, contact.Depth, 1e-4f);
            Assert.AreEqual(1f, contact.Normal.y, 1e-4f);
        }

        [Test]
        public void ClosingSpeedCountsOnlyMotionTowardEachOther()
        {
            ShipFootprint rammer = Ship(0f, 0f, Vector2.up, new Vector2(0f, 6f));
            ShipFootprint target = Ship(0f, 3f, Vector2.right);
            ShipCrashMath.TryContact(rammer, target, out ShipContact contact);
            Assert.AreEqual(6f, contact.ClosingSpeed, 1e-4f);

            ShipFootprint backingAway = Ship(0f, 0f, Vector2.up, new Vector2(0f, -3f));
            ShipCrashMath.TryContact(backingAway, target, out contact);
            Assert.AreEqual(0f, contact.ClosingSpeed);
        }

        [Test]
        public void GentleBumpsDoNoDamageAndFullSpeedDoesTheMost()
        {
            Assert.AreEqual(0f, ShipCrashMath.Severity(ShipCrashMath.GentleBumpSpeed));
            Assert.AreEqual(1f, ShipCrashMath.Severity(ShipCrashMath.FullCrashSpeed + 3f));
            Assert.AreEqual(0f, ShipCrashMath.HullDamage(0f, 0f));
            Assert.AreEqual(ShipCrashMath.FullCrashDamage, ShipCrashMath.HullDamage(1f, 0f), 1e-3f);
        }

        [Test]
        public void TheRammingBowTakesLessDamageThanTheHullStruckAbeam()
        {
            ShipFootprint rammer = Ship(0f, 0f, Vector2.up);
            ShipFootprint target = Ship(0f, 3f, Vector2.right);
            float rammerBowOn = ShipCrashMath.BowOn(rammer, Vector2.up);
            float targetBowOn = ShipCrashMath.BowOn(target, Vector2.down);
            Assert.AreEqual(1f, rammerBowOn, 1e-4f);
            Assert.AreEqual(0f, targetBowOn, 1e-4f);
            Assert.Less(ShipCrashMath.HullDamage(1f, rammerBowOn), ShipCrashMath.HullDamage(1f, targetBowOn));
        }

        [Test]
        public void SeparationClearsTheOverlapAndTheLighterShipGivesWayMore()
        {
            var heavy = new ShipFootprint(Vector2.zero, Vector2.up, 2f, 4f, Vector2.zero);
            var light = new ShipFootprint(new Vector2(2.5f, 0f), Vector2.up, 1f, 2f, Vector2.zero);
            Assert.IsTrue(ShipCrashMath.TryContact(heavy, light, out ShipContact contact));
            ShipCrashMath.Separation(heavy, light, contact, out Vector2 heavyShove, out Vector2 lightShove);
            Assert.AreEqual(contact.Depth, (lightShove - heavyShove).magnitude, 1e-4f);
            Assert.Greater(lightShove.magnitude, heavyShove.magnitude);
            Assert.Less(heavyShove.x, 0f);
            Assert.Greater(lightShove.x, 0f);
        }

        [Test]
        public void EasingOntoABeachIsHarmlessButDrivingOntoItIsNot()
        {
            Assert.AreEqual(0f, ShipCrashMath.GroundingSeverity(ShipCrashMath.GentleGroundingSpeed));
            Assert.Greater(ShipCrashMath.GroundingSeverity(5f), 0f);
            Assert.AreEqual(1f, ShipCrashMath.GroundingSeverity(ShipCrashMath.FullCrashSpeed));
            Assert.Greater(ShipCrashMath.RockDamageFactor, ShipCrashMath.CoastDamageFactor);
        }

        [Test]
        public void LandStopsAShipHarderTheFasterSheHitsIt()
        {
            Assert.Greater(ShipCrashMath.SpeedKeptAground(0.1f), ShipCrashMath.SpeedKeptAground(0.9f));
            Assert.AreEqual(0f, ShipCrashMath.SpeedKeptAground(1f), 1e-4f);
        }

        [Test]
        public void APointInsideARockCircleIsPushedOutToItsEdgeAndOneOutsideStays()
        {
            Vector2 pushed = ArchipelagoWorld.PushOutOfCircle(new Vector2(1f, 0f), Vector2.zero, 4f);
            Assert.AreEqual(4f, pushed.x, 1e-4f);
            Assert.AreEqual(0f, pushed.y, 1e-4f);
            Vector2 clear = new Vector2(5f, 0f);
            Assert.AreEqual(clear, ArchipelagoWorld.PushOutOfCircle(clear, Vector2.zero, 4f));
        }

        [Test]
        public void AHeavyShipHardlySlowsWhenALightOneHitsHer()
        {
            float heavyKeeps = ShipCrashMath.SpeedKept(1f, 32f, 8f);
            float lightKeeps = ShipCrashMath.SpeedKept(1f, 8f, 32f);
            Assert.Greater(heavyKeeps, lightKeeps);
            Assert.That(lightKeeps, Is.InRange(0f, 1f));
        }
    }
}

using NUnit.Framework;
using UnityEngine;

namespace Boatships.Tests
{
    [Category("Unit")]
    public sealed class BoatshipsUIRulesTests
    {
        private const float k_Tolerance = 0.05f;

        [Test]
        public void Contrast_BlackOnWhite_IsTwentyOne()
        {
            Assert.AreEqual(21f, BoatshipsUIRules.Contrast(Color.black, Color.white), k_Tolerance);
        }

        [Test]
        public void Contrast_SameColour_IsOne()
        {
            Color brass = new Color(0.85f, 0.63f, 0.24f);

            Assert.AreEqual(1f, BoatshipsUIRules.Contrast(brass, brass), k_Tolerance);
        }

        [Test]
        public void Contrast_IsSymmetric()
        {
            Color ink = new Color(0.13f, 0.08f, 0.04f), parchment = new Color(0.91f, 0.84f, 0.68f);

            Assert.AreEqual(BoatshipsUIRules.Contrast(ink, parchment), BoatshipsUIRules.Contrast(parchment, ink), 0.0001f);
        }

        [Test]
        public void Contrast_KnownWcagPair_MatchesPublishedRatio()
        {
            // #777777 on white is the classic borderline pair: 4.48:1.
            Color grey = new Color(0x77 / 255f, 0x77 / 255f, 0x77 / 255f);

            Assert.AreEqual(4.48f, BoatshipsUIRules.Contrast(grey, Color.white), k_Tolerance);
        }

        [TestCase(16, false, BoatshipsUIRules.MinContrast)]
        [TestCase(24, false, BoatshipsUIRules.MinLargeContrast)]
        [TestCase(19, true, BoatshipsUIRules.MinLargeContrast)]
        [TestCase(19, false, BoatshipsUIRules.MinContrast)]
        public void RequiredContrast_FollowsWcagLargeText(int size, bool bold, float expected)
        {
            Assert.AreEqual(expected, BoatshipsUIRules.RequiredContrast(size, bold));
        }
    }
}

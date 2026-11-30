using NUnit.Framework;
using UnityEngine;

namespace Boatships.Tests
{
    [Category("Unit")]
    public sealed class BoatshipsFactionsTests
    {
        private const int k_Merchant = 0;
        private const int k_Navy = 1;
        private const int k_FreePorts = 2;

        [TestCase(k_Merchant, "Merchant League")]
        [TestCase(k_Navy, "Royal Navy")]
        [TestCase(k_FreePorts, "Free Ports")]
        public void Name_KnownFaction_ReturnsDisplayName(int faction, string expected)
        {
            Assert.AreEqual(expected, BoatshipsFactions.Name(faction));
        }

        [TestCase(k_Merchant)]
        [TestCase(k_Navy)]
        [TestCase(k_FreePorts)]
        public void AddReputation_OneFaction_ChangesOnlyThatFaction(int faction)
        {
            CampaignProgress progress = new CampaignProgress();

            BoatshipsFactions.AddReputation(progress, faction, 5);

            for (int other = k_Merchant; other <= k_FreePorts; other++)
            {
                int expected = other == faction ? 5 : 0;
                Assert.AreEqual(expected, BoatshipsFactions.Reputation(progress, other), $"faction {other}");
            }
        }

        [Test]
        public void AddReputation_NegativeAmount_LowersReputation()
        {
            CampaignProgress progress = new CampaignProgress();

            BoatshipsFactions.AddReputation(progress, k_Navy, 3);
            BoatshipsFactions.AddReputation(progress, k_Navy, -7);

            Assert.AreEqual(-4, BoatshipsFactions.Reputation(progress, k_Navy));
        }

        [Test]
        public void OfPort_AnyCell_ReturnsValidFaction()
        {
            for (int x = -10; x <= 10; x++)
            {
                for (int y = -10; y <= 10; y++)
                {
                    int faction = BoatshipsFactions.OfPort(new Vector2Int(x, y));
                    Assert.That(faction, Is.InRange(k_Merchant, k_FreePorts), $"cell ({x}, {y})");
                }
            }
        }

        [Test]
        public void OfPort_SameCell_IsStable()
        {
            Vector2Int cell = new Vector2Int(7, -4);

            Assert.AreEqual(BoatshipsFactions.OfPort(cell), BoatshipsFactions.OfPort(cell));
        }
    }
}

using NUnit.Framework;
using UnityEngine;

namespace Boatships.Tests
{
    [Category("Unit")]
    public sealed class CampaignProgressSaveTests
    {
        [Test]
        public void JsonRoundTrip_FilledProgress_KeepsSavedFields()
        {
            CampaignProgress original = new CampaignProgress
            {
                victories = 4,
                captures = 2,
                navyReputation = -3,
                hullLevel = 1,
                contractAccepted = true,
                deliveryPort = new Vector2Int(5, -2),
            };
            original.discovered.Add(new Vector2Int(1, 2));
            original.encounters.Add(new EncounterRecord
            {
                id = "raider-1",
                kind = EncounterKind.Brig,
                tier = 2,
                defeated = true,
                defenderHealth = 37.5f,
            });

            CampaignProgress loaded = JsonUtility.FromJson<CampaignProgress>(JsonUtility.ToJson(original));

            Assert.AreEqual(original.version, loaded.version);
            Assert.AreEqual(4, loaded.victories);
            Assert.AreEqual(2, loaded.captures);
            Assert.AreEqual(-3, loaded.navyReputation);
            Assert.AreEqual(1, loaded.hullLevel);
            Assert.IsTrue(loaded.contractAccepted);
            Assert.AreEqual(new Vector2Int(5, -2), loaded.deliveryPort);
            CollectionAssert.AreEqual(original.discovered, loaded.discovered);
            Assert.AreEqual(1, loaded.encounters.Count);
            Assert.AreEqual("raider-1", loaded.encounters[0].id);
            Assert.AreEqual(EncounterKind.Brig, loaded.encounters[0].kind);
            Assert.AreEqual(2, loaded.encounters[0].tier);
            Assert.IsTrue(loaded.encounters[0].defeated);
            Assert.AreEqual(37.5f, loaded.encounters[0].defenderHealth);
        }
    }
}

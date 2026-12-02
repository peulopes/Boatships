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

        [Test]
        public void JsonRoundTrip_EncounterVesselClass_IsKeptAndSetsHerCrew()
        {
            var record = new EncounterRecord { id = "patrol-1", kind = EncounterKind.Patrol, tier = 2, vesselClass = "atakebune",
                region = ContinentRegion.Japan, regionChosen = true };
            record.Muster(new System.Random(7));
            RegionalShipClass atakebune = BoatshipsRegionalHulls.Find("atakebune");
            Assert.AreEqual(EncounterRecord.ClassCrew(atakebune, 2), record.crewMax);
            Assert.GreaterOrEqual(record.crewMax, atakebune.CrewNeeded, "she sails with at least the hands she needs");

            var progress = new CampaignProgress();
            progress.encounters.Add(record);
            CampaignProgress loaded = JsonUtility.FromJson<CampaignProgress>(JsonUtility.ToJson(progress));
            Assert.AreEqual(CampaignProgress.CurrentVersion, loaded.version);
            Assert.AreSame(atakebune, loaded.encounters[0].VesselClass);
            StringAssert.Contains("Atakebune", loaded.encounters[0].DisplayName);
        }

        [Test]
        public void VersionOneSave_EncounterWithoutAClass_SailsHerRegionsOldClass()
        {
            const string v1 = "{\"version\":1,\"encounters\":[{\"id\":\"old\",\"kind\":1,\"tier\":2,\"region\":3,\"regionChosen\":true," +
                "\"crew\":9,\"crewMax\":13}]}";
            CampaignProgress loaded = JsonUtility.FromJson<CampaignProgress>(v1);
            EncounterRecord record = loaded.encounters[0];
            Assert.IsTrue(string.IsNullOrEmpty(record.vesselClass));
            Assert.AreSame(BoatshipsRegionalHulls.LegacyClass(ContinentRegion.Iberia), record.VesselClass);
            record.Muster(new System.Random(1));
            Assert.AreEqual(9, record.crew, "a mustered crew is kept");
            Assert.AreEqual(13, record.crewMax);
        }
    }
}

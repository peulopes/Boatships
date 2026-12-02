using NUnit.Framework;
using UnityEngine;

namespace Boatships.Tests
{
    [Category("Unit")]
    public sealed class CharacterCreationDraftTests
    {
        private const int k_Sailing = 0;
        private const int k_Fighting = 2;
        private const int k_Trade = 3;

        private static CharacterCreationDraft NewDraft()
        {
            var draft = new CharacterCreationDraft();
            draft.Reset();
            return draft;
        }

        [Test]
        public void Reset_StartsAtFirstStepWithAllPointsFree()
        {
            CharacterCreationDraft draft = NewDraft();

            Assert.AreEqual(CreationStep.Homeland, draft.Step);
            Assert.AreEqual(CreationStep.Homeland, draft.Furthest);
            Assert.AreEqual(CharacterCreationDraft.FreePoints, draft.Remaining);
        }

        [Test]
        public void GoTo_StepNotYetReached_IsRefused()
        {
            CharacterCreationDraft draft = NewDraft();

            Assert.IsFalse(draft.GoTo(CreationStep.Skills));
            Assert.AreEqual(CreationStep.Homeland, draft.Step);
        }

        [Test]
        public void GoTo_StepAlreadyReached_ReturnsThereAndKeepsFurthest()
        {
            CharacterCreationDraft draft = NewDraft();
            draft.Next();
            draft.Next();

            Assert.IsTrue(draft.GoTo(CreationStep.Homeland));
            Assert.AreEqual(CreationStep.Homeland, draft.Step);
            Assert.AreEqual(CreationStep.Skills, draft.Furthest);
            Assert.IsTrue(draft.GoTo(CreationStep.Skills), "a step reached before stays reachable after going back");
        }

        [Test]
        public void NextAndPrevious_StopAtTheEnds()
        {
            CharacterCreationDraft draft = NewDraft();

            Assert.IsFalse(draft.Previous());
            for (int i = 1; i < CharacterCreationDraft.StepCount; i++) Assert.IsTrue(draft.Next());
            Assert.IsTrue(draft.IsLastStep);
            Assert.IsFalse(draft.Next());
        }

        [Test]
        public void ChangeSkill_SpendsAndRefundsPoints()
        {
            CharacterCreationDraft draft = NewDraft();

            Assert.IsTrue(draft.ChangeSkill(k_Sailing, 1));
            Assert.AreEqual(CharacterCreationDraft.FreePoints - 1, draft.Remaining);
            Assert.IsTrue(draft.ChangeSkill(k_Sailing, -1));
            Assert.AreEqual(CharacterCreationDraft.FreePoints, draft.Remaining);
            Assert.IsFalse(draft.ChangeSkill(k_Sailing, -1), "cannot refund a point that was never spent");
        }

        [Test]
        public void ChangeSkill_NoPointsLeft_IsRefused()
        {
            CharacterCreationDraft draft = NewDraft();
            for (int i = 0; i < CharacterCreationDraft.FreePoints; i++) draft.ChangeSkill(i % CharacterProfile.SkillCount, 1);

            Assert.AreEqual(0, draft.Remaining);
            Assert.IsFalse(draft.ChangeSkill(k_Trade, 1));
        }

        [Test]
        public void ChangeSkill_AtStartingCap_IsRefused()
        {
            CharacterCreationDraft draft = NewDraft();
            draft.ChooseBackground(CharacterBackground.Fisherman); // Sailing 3 from the background

            while (draft.ChangeSkill(k_Sailing, 1)) { }

            Assert.AreEqual(CharacterCreationDraft.SkillCap, draft.SkillTotal(k_Sailing));
            Assert.AreEqual(CharacterCreationDraft.FreePoints - (CharacterCreationDraft.SkillCap - 3), draft.Remaining);
        }

        [Test]
        public void ChooseBackground_ThatWouldBreakTheCap_GivesBackTheExtraPoints()
        {
            CharacterCreationDraft draft = NewDraft();
            draft.ChooseBackground(CharacterBackground.Dockhand); // Fighting 1
            for (int i = 0; i < CharacterCreationDraft.FreePoints; i++) draft.ChangeSkill(k_Fighting, 1);
            Assert.AreEqual(CharacterCreationDraft.SkillCap, draft.SkillTotal(k_Fighting));

            draft.ChooseBackground(CharacterBackground.EscapedPrisoner); // Fighting 3

            Assert.AreEqual(CharacterCreationDraft.SkillCap, draft.SkillTotal(k_Fighting));
            Assert.AreEqual(2, draft.Remaining);
        }

        [Test]
        public void ToProfile_CarriesEveryChoice()
        {
            CharacterCreationDraft draft = NewDraft();
            draft.Home = HomeRegion.FreePorts;
            draft.ChooseBackground(CharacterBackground.Dockhand);
            draft.ChangeSkill(k_Trade, 1);
            draft.ChooseSailColour(2);
            draft.ChooseFlagColour(4);
            draft.Name = "  Anne Halyard ";
            Color[] sails = Palette(Color.red), flags = Palette(Color.blue);

            CharacterProfile profile = draft.ToProfile(sails, flags);

            Assert.AreEqual("Anne Halyard", profile.name);
            Assert.AreEqual(HomeRegion.FreePorts, profile.home);
            Assert.AreEqual(CharacterBackground.Dockhand, profile.background);
            Assert.IsFalse(profile.ownsShip);
            Assert.AreEqual(draft.SkillTotal(k_Trade), profile.skills[k_Trade]);
            Assert.AreEqual(sails[2], profile.sailColor);
            Assert.AreEqual(flags[4], profile.flagColor);
        }

        [TestCase("", false)]
        [TestCase("   ", false)]
        [TestCase(" Wren ", true)]
        public void HasName_IgnoresSurroundingSpaces(string name, bool expected)
        {
            CharacterCreationDraft draft = NewDraft();
            draft.Name = name;

            Assert.AreEqual(expected, draft.HasName);
        }

        private static Color[] Palette(Color tint)
        {
            var colours = new Color[CharacterCreationDraft.ColourCount];
            for (int i = 0; i < colours.Length; i++) colours[i] = tint * (i + 1) / colours.Length;
            return colours;
        }
    }
}

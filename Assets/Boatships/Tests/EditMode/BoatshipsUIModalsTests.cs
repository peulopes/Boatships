using NUnit.Framework;
using UnityEngine;

namespace Boatships.Tests
{
    [Category("Unit")]
    public sealed class BoatshipsUIModalsTests
    {
        private GameObject storyOwner;
        private GameObject panelOwner;
        private bool storyOpen;
        private bool panelOpen;

        [SetUp]
        public void SetUp()
        {
            storyOwner = new GameObject("Story menu");
            panelOwner = new GameObject("Campaign panel");
            storyOpen = panelOpen = false;
            BoatshipsUIModals.Register(storyOwner, BoatshipsUILayer.StoryMenu, () => storyOpen);
            BoatshipsUIModals.Register(panelOwner, BoatshipsUILayer.CampaignPanel, () => panelOpen);
        }

        [TearDown]
        public void TearDown()
        {
            BoatshipsUIModals.Unregister(storyOwner);
            BoatshipsUIModals.Unregister(panelOwner);
            if (storyOwner != null) Object.DestroyImmediate(storyOwner);
            if (panelOwner != null) Object.DestroyImmediate(panelOwner);
        }

        [Test]
        public void Top_NothingOpen_IsGameplay()
        {
            Assert.AreEqual(BoatshipsUILayer.Gameplay, BoatshipsUIModals.Top);
            Assert.IsTrue(BoatshipsUIModals.GameplayKeys);
        }

        [Test]
        public void Top_TwoOpen_IsTheHigherOne()
        {
            storyOpen = panelOpen = true;

            Assert.AreEqual(BoatshipsUILayer.CampaignPanel, BoatshipsUIModals.Top);
            Assert.IsTrue(BoatshipsUIModals.KeysFor(BoatshipsUILayer.CampaignPanel));
            Assert.IsFalse(BoatshipsUIModals.KeysFor(BoatshipsUILayer.StoryMenu), "the story menu underneath must not act on keys");
            Assert.IsFalse(BoatshipsUIModals.GameplayKeys);
        }

        [Test]
        public void Top_ScreenClosedByAnyRoute_ReturnsTheKeyboard()
        {
            storyOpen = true;
            Assert.IsFalse(BoatshipsUIModals.GameplayKeys);

            storyOpen = false;

            Assert.IsTrue(BoatshipsUIModals.GameplayKeys);
        }

        [Test]
        public void Top_DestroyedOwner_IsForgotten()
        {
            storyOpen = true;

            Object.DestroyImmediate(storyOwner);

            Assert.AreEqual(BoatshipsUILayer.Gameplay, BoatshipsUIModals.Top);
        }

        [Test]
        public void Unregister_RemovesOnlyThatOwner()
        {
            storyOpen = panelOpen = true;

            BoatshipsUIModals.Unregister(panelOwner);

            Assert.AreEqual(BoatshipsUILayer.StoryMenu, BoatshipsUIModals.Top);
        }
    }
}

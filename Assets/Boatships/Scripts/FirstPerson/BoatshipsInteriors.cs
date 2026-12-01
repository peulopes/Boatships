using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Boatships
{
    /// <summary>Someone the player can meet inside a building, built from campaign data (a recruit on offer, the
    /// barkeep). The interior only places and dresses them; what talking to them does is up to the caller.</summary>
    public sealed class InteriorPerson
    {
        public string Prompt;
        public Color Shirt = new Color(0.55f, 0.45f, 0.35f);
        public HumanoidHat Hat = HumanoidHat.Random;
        public Action Use;
        /// <summary>Optional: the person cannot be talked to while this returns false (e.g. already hired).</summary>
        public Func<bool> Available;
    }

    /// <summary>Where the player starts inside a building, and what they can use there.</summary>
    public sealed class InteriorLayout
    {
        public Vector3 Spawn;
        public float Facing;
        /// <summary>Talking to people, in the order given, then the way out.</summary>
        public readonly List<FpsInteractable> Interactables = new List<FpsInteractable>();
        /// <summary>The way out, also included in <see cref="Interactables"/>. Its Use is set by the caller.</summary>
        public FpsInteractable Exit;
    }

    /// <summary>Building interiors, after Mount &amp; Blade: each visit builds the room in its own runtime scene from
    /// campaign data, and leaving unloads that scene. Interiors stand far above the world (beyond the first-person
    /// camera's range of the sea and islands) and share the default physics scene, so the usual first-person walking,
    /// collisions and interactions work in them unchanged. An open interior closes itself when the player leaves the
    /// town (see <see cref="BoatshipsTravelController.ModeChanged"/>).</summary>
    public sealed class BoatshipsInteriors : MonoBehaviour
    {
        /// <summary>Floor centre of every interior: further above the sea than the first-person camera's far plane
        /// (700), so nothing of the world below is drawn while the player is inside.</summary>
        public static readonly Vector3 Origin = new Vector3(0f, 1000f, 0f);

        private BoatshipsTravelController travel;
        private Scene scene;
        private int serial;

        public bool IsOpen => scene.IsValid() && scene.isLoaded;

        public void Configure(BoatshipsTravelController controller)
        {
            travel = controller;
            travel.ModeChanged += OnModeChanged;
        }

        private void OnDestroy() { if (travel != null) travel.ModeChanged -= OnModeChanged; }

        private void OnModeChanged(TravelMode previous, TravelMode next)
        {
            if (previous == TravelMode.Town) Close();
        }

        /// <summary>Builds a port's tavern in a fresh scene, with the given people inside. Closes any open interior first.</summary>
        public InteriorLayout OpenTavern(ArchipelagoWorld.IslandSite port, IReadOnlyList<InteriorPerson> people)
        {
            Transform root = CreateRoom("Tavern " + port.Cell.x + "_" + port.Cell.y);
            return BoatshipsTavernInterior.Build(root, port.DetailSeed, people);
        }

        /// <summary>Unloads the open interior, if any, with everything in it.</summary>
        public void Close()
        {
            if (!IsOpen) { scene = default; return; }
            Scene closing = scene;
            scene = default;
            SceneManager.UnloadSceneAsync(closing);
        }

        private Transform CreateRoom(string name)
        {
            Close();
            // Scene names must be unique among loaded scenes, and the old one may still be unloading.
            scene = SceneManager.CreateScene("Interior " + name + " " + ++serial);
            var root = new GameObject(name + " Interior");
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = Origin;
            return root.transform;
        }
    }
}

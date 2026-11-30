using UnityEngine;

namespace Boatships
{
    /// <summary>Deck fittings shared by every first-person session aboard a ship (battles and coastal exploring).</summary>
    public static class BoatshipsDeckProps
    {
        /// <summary>Where the helmsman stands: on the centreline, well aft.</summary>
        public static Vector3 HelmLocal(DeckSpace deck) => deck.Nearest(new Vector3(0f, deck.Top, -deck.HalfLength * 0.72f));

        /// <summary>A deck prop root: parented to the hull, sized in world metres whatever the hull's scale.</summary>
        public static Transform Prop(DeckSpace deck, string name, Vector3 local, float yaw)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(deck.Frame, false);
            root.transform.localScale = Vector3.one / deck.Scale;
            root.transform.localPosition = local;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return root.transform;
        }

        /// <summary>The ship's wheel on its post, just forward of where the helmsman stands. The caller destroys it.</summary>
        public static GameObject CreateWheel(DeckSpace deck, Vector3 helmLocal)
        {
            Transform helm = Prop(deck, "Ship's Wheel", helmLocal + Vector3.forward * (0.12f / deck.Scale), 0f);
            BoatshipsHumanoid.Part(PrimitiveType.Cube, "Wheel Post", helm, new Vector3(0f, 0.2f, 0f), new Vector3(0.06f, 0.4f, 0.06f), new Color(0.32f, 0.2f, 0.1f));
            GameObject wheel = BoatshipsHumanoid.Part(PrimitiveType.Cylinder, "Wheel", helm, new Vector3(0f, 0.42f, -0.04f),
                new Vector3(0.3f, 0.015f, 0.3f), new Color(0.45f, 0.3f, 0.15f));
            wheel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < 4; i++)
            {
                GameObject spoke = BoatshipsHumanoid.Part(PrimitiveType.Cube, "Spoke", helm, new Vector3(0f, 0.42f, -0.06f),
                    new Vector3(0.38f, 0.02f, 0.02f), new Color(0.6f, 0.45f, 0.2f));
                spoke.transform.localRotation = Quaternion.Euler(0f, 0f, i * 45f);
            }
            return helm.gameObject;
        }
    }
}

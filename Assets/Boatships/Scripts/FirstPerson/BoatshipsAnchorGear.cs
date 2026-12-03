using UnityEngine;

namespace Boatships
{
    /// <summary>The flagship's bower anchors as seen from her deck: one hangs at each cathead over the bows. Let go, it
    /// drops into the sea with a rattle of cable and a splash; its cable then runs from the hawse down into the water to
    /// where the anchor lies, and comes in again as the crew weigh it. The helm makes one for a first-person session
    /// and destroys it when the session ends.</summary>
    public sealed class BoatshipsAnchorGear : MonoBehaviour
    {
        /// <summary>How far below the cathead a let-go anchor comes to rest on the bottom, in metres.</summary>
        private const float BedDepth = 2.5f;
        /// <summary>Where along the deck the catheads stand (share of the half length, forward of amidships).</summary>
        private const float CatheadStation = 0.92f;
        private const float CableWidth = 0.035f;
        private static readonly Color Iron = new Color(0.17f, 0.17f, 0.18f);
        private static readonly Color Hemp = new Color(0.56f, 0.46f, 0.31f);

        private BoatshipsAnchor anchor;
        private DeckSpace deck;
        /// <summary>The port bower at [0], the starboard one at [1].</summary>
        private readonly Transform[] bowers = new Transform[2];
        /// <summary>Each bower's stowage at its cathead, in hull space.</summary>
        private readonly Vector3[] catheads = new Vector3[2];
        private readonly Vector3[] cablePoints = new Vector3[2];
        private LineRenderer cable;
        private AnchorState previous;
        /// <summary>Where the anchor that was let go lies on the bottom, in world space.</summary>
        private Vector3 bed;

        /// <summary>Hangs both bowers at their catheads on <paramref name="deck"/>, showing the state of <paramref name="shipAnchor"/>.</summary>
        public static BoatshipsAnchorGear Create(DeckSpace deck, BoatshipsAnchor shipAnchor)
        {
            if (deck == null || !deck.Valid || shipAnchor == null) return null;
            Transform root = BoatshipsDeckProps.Prop(deck, "Anchor Gear", Vector3.zero, 0f);
            BoatshipsAnchorGear gear = root.gameObject.AddComponent<BoatshipsAnchorGear>();
            gear.Build(deck, shipAnchor);
            return gear;
        }

        private void Build(DeckSpace shipDeck, BoatshipsAnchor shipAnchor)
        {
            deck = shipDeck; anchor = shipAnchor;
            previous = anchor.State;
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                Vector3 rail = deck.Rail(side, CatheadStation);
                catheads[i] = rail + new Vector3(side * 0.12f, 0.08f, 0f) / deck.Scale;
                bowers[i] = BuildBower(side < 0 ? "Port Bower" : "Starboard Bower");
            }
            cable = gameObject.AddComponent<LineRenderer>();
            cable.useWorldSpace = true;
            cable.positionCount = cablePoints.Length;
            cable.widthMultiplier = CableWidth;
            cable.numCapVertices = 0;
            cable.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cable.sharedMaterial = BoatshipsHumanoid.MaterialFor(Hemp);
            cable.enabled = false;
            anchor.StateChanged += OnAnchorChanged;
            LateUpdate();
        }

        /// <summary>A stocked anchor about half a man's height: ring and stock at the top, shank, and two upswept arms.</summary>
        private Transform BuildBower(string name)
        {
            Transform bower = new GameObject(name).transform;
            bower.SetParent(transform, false);
            BoatshipsHumanoid.Part(PrimitiveType.Cylinder, "Ring", bower, new Vector3(0f, 0.02f, 0f), new Vector3(0.07f, 0.008f, 0.07f), Iron)
                .transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            BoatshipsHumanoid.Part(PrimitiveType.Cube, "Stock", bower, new Vector3(0f, -0.04f, 0f), new Vector3(0.32f, 0.03f, 0.03f), Iron);
            BoatshipsHumanoid.Part(PrimitiveType.Cube, "Shank", bower, new Vector3(0f, -0.2f, 0f), new Vector3(0.035f, 0.36f, 0.035f), Iron);
            foreach (int end in new[] { -1, 1 })
            {
                GameObject arm = BoatshipsHumanoid.Part(PrimitiveType.Cube, "Arm", bower, new Vector3(0f, -0.33f, end * 0.07f),
                    new Vector3(0.03f, 0.03f, 0.17f), Iron);
                arm.transform.localRotation = Quaternion.Euler(end * -35f, 0f, 0f);
                BoatshipsHumanoid.Part(PrimitiveType.Cube, "Fluke", bower, new Vector3(0f, -0.28f, end * 0.145f),
                    new Vector3(0.02f, 0.07f, 0.06f), Iron);
            }
            return bower;
        }

        private void OnDestroy()
        {
            if (anchor != null) anchor.StateChanged -= OnAnchorChanged;
        }

        private void OnAnchorChanged(AnchorState state)
        {
            int let = anchor.Side > 0 ? 1 : 0;
            Vector3 hawse = deck != null && deck.Valid ? deck.ToWorld(catheads[let]) : transform.position;
            switch (state)
            {
                case AnchorState.Falling:
                    BoatshipsAudio.Play(Sfx.AnchorCable, hawse);
                    BoatshipsAudio.Play(Sfx.Splash, hawse + Vector3.down, 0.7f);
                    break;
                case AnchorState.Swinging:
                case AnchorState.Holding:
                    if (previous == AnchorState.Falling) bed = hawse + Vector3.down * BedDepth;
                    // The cable snubbing taut as she swings: a surge of cable and a wall of white water at the bow.
                    if (state == AnchorState.Swinging)
                    {
                        BoatshipsAudio.Play(Sfx.Splash, hawse, 1f);
                        BoatshipsAudio.Play(Sfx.AnchorCable, hawse, 0.6f);
                    }
                    break;
                case AnchorState.Weighing:
                    BoatshipsAudio.Play(Sfx.AnchorCable, hawse, 0.45f);
                    break;
                case AnchorState.Stowed:
                    if (previous == AnchorState.Weighing) BoatshipsAudio.Play(Sfx.Clang, hawse, 0.5f);
                    break;
            }
            previous = state;
        }

        private void LateUpdate()
        {
            if (anchor == null || deck == null || !deck.Valid) return;
            int let = anchor.Side > 0 ? 1 : 0;
            Quaternion hanging = deck.Frame.rotation;
            for (int i = 0; i < bowers.Length; i++)
            {
                if (i == let && anchor.Down) continue;
                bowers[i].SetPositionAndRotation(deck.ToWorld(catheads[i]), hanging);
            }
            if (!anchor.Down) { cable.enabled = false; return; }
            Vector3 hawse = deck.ToWorld(catheads[let]);
            bowers[let].SetPositionAndRotation(AnchorPosition(hawse), hanging);
            cablePoints[0] = hawse;
            cablePoints[1] = bowers[let].position;
            cable.SetPositions(cablePoints);
            cable.enabled = true;
        }

        /// <summary>Where the let-go bower is: dropping (gathering speed) under the hawse, lying on the bottom, or coming up.</summary>
        private Vector3 AnchorPosition(Vector3 hawse)
        {
            float progress = anchor.Progress;
            switch (anchor.State)
            {
                case AnchorState.Falling: return hawse + Vector3.down * (BedDepth * progress * progress);
                case AnchorState.Weighing: return Vector3.Lerp(bed, hawse, progress * progress);
                default: return bed;
            }
        }
    }
}

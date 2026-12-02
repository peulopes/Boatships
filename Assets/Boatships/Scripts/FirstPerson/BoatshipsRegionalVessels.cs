using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>Low-poly models of the vessel classes: each region's three traditional ships (see
    /// <see cref="BoatshipsRegionalHulls"/>) drawn after their real counterparts, plus the legacy designs older saves still
    /// sail. Built two ways: whole, hull and all, moored in a regional harbour (see <see cref="Moor"/>), or as the rig and
    /// dressing stepped on the class's sailable voxel hull (see <see cref="BuildRig"/>). Designs are drawn in hull space from
    /// the hull's own proportions: origin at mid-depth amidships, +z the bow, the deck at <see cref="HullShape.DeckY"/>.
    /// A vessel's timbers are one low-poly mesh; each sail is its own renderer, and the main one is named "Sail" so the
    /// captain's colours and flag find it.</summary>
    public static partial class BoatshipsRegionalVessels
    {
        // Palette slots of a vessel's timber mesh.
        private const int Wood = 0, Dark = 1, Pale = 2, Iron = 3, Rope = 4, Red = 5, Gold = 6, Black = 7, White = 8,
            Straw = 9, Blue = 10, Green = 11, Hide = 12, Lacquer = 13, Ice = 14, Slots = 15;

        private static readonly Color[] SlotColors =
        {
            new Color(0.45f, 0.3f, 0.17f), new Color(0.28f, 0.18f, 0.1f), new Color(0.66f, 0.52f, 0.34f), ShipPalette.Iron,
            ShipPalette.Rope, new Color(0.72f, 0.12f, 0.1f), new Color(0.88f, 0.72f, 0.28f), new Color(0.1f, 0.1f, 0.11f),
            new Color(0.9f, 0.88f, 0.82f), new Color(0.78f, 0.66f, 0.38f), new Color(0.18f, 0.3f, 0.55f),
            new Color(0.2f, 0.42f, 0.3f), new Color(0.82f, 0.72f, 0.54f), new Color(0.46f, 0.16f, 0.1f),
            new Color(0.84f, 0.92f, 0.98f)
        };

        // Sail cloths.
        private static readonly Color Canvas = new Color(0.93f, 0.9f, 0.8f);
        private static readonly Color Cotton = new Color(0.96f, 0.94f, 0.88f);
        private static readonly Color Matting = new Color(0.62f, 0.3f, 0.17f);
        private static readonly Color RedMatting = new Color(0.7f, 0.18f, 0.12f);
        private static readonly Color MatSail = new Color(0.8f, 0.68f, 0.46f);
        private static readonly Color Wool = new Color(0.88f, 0.84f, 0.74f);
        private static readonly Color Weathered = new Color(0.74f, 0.73f, 0.68f);
        private static readonly Color Crimson = new Color(0.72f, 0.12f, 0.1f);
        private static readonly Color Ink = new Color(0.12f, 0.12f, 0.14f);

        /// <summary>Where the region's small, medium and large vessels lie along the shore either side of the pier (metres
        /// along the coast, out to sea): the bigger the ship, the further out she lies.</summary>
        private static readonly Vector2[] Berths = { new Vector2(-7.5f, 2.5f), new Vector2(9.5f, 3.5f), new Vector2(-18f, 5f) };
        private static readonly List<RegionalShipClass> Harbour = new List<RegionalShipClass>(3);

        /// <summary>Moors the region's three vessels, small to large, beside the pier wherever the water is deep enough.</summary>
        /// <param name="ground">Ground height at a world point (negative under water).</param>
        public static void Moor(ContinentRegion region, Transform parent, Vector2 dock, Vector2 inland, Vector2 alongShore,
            Func<Vector2, float> ground)
        {
            if (region == ContinentRegion.None || parent == null || ground == null) return;
            BoatshipsRegionalHulls.Fleet(region, Harbour);
            for (int i = 0; i < Harbour.Count && i < Berths.Length; i++)
            {
                Vector2 berth = dock + alongShore * Berths[i].x - inland * Berths[i].y;
                if (ground(berth) > -0.5f - 0.25f * i) continue; // too shallow: she would sit on the beach
                float heading = Mathf.Atan2(alongShore.x, alongShore.y) * Mathf.Rad2Deg + (i % 2 == 0 ? 0f : 180f);
                Transform vessel = new GameObject(Harbour[i].VesselName).transform;
                vessel.SetParent(parent, false);
                vessel.SetPositionAndRotation(new Vector3(berth.x, 0.05f, berth.y), Quaternion.Euler(0f, heading, 0f));
                Build(Harbour[i], vessel, i);
            }
        }

        /// <summary>Builds a whole vessel of a class (hull, rig and harbour details) under <paramref name="vessel"/>, whose
        /// origin is on the waterline. <paramref name="variant"/> varies details between the boats of one harbour.</summary>
        public static void Build(RegionalShipClass shipClass, Transform vessel, int variant)
        {
            HullDefinition hull = shipClass != null ? BoatshipsRegionalHulls.Definition(shipClass) : null;
            if (hull == null || vessel == null) return;
            Transform frame = new GameObject("Hull Frame").transform;
            frame.SetParent(vessel, false);
            // She floats with about a third of her depth under water.
            frame.localPosition = Vector3.up * (0.15f * HullShape.Depth(hull));
            var yard = new Yard(hull, frame, true, variant);
            Draw(shipClass.Design, yard);
            yard.Finish(null);
        }

        /// <summary>Steps a design's rig and dressing (masts, sails, castles, shields, outriggers…) on a voxel hull.
        /// <paramref name="mount"/> is the mast mount, a child of the hull; the rig is drawn in the hull's space whatever the
        /// mount's position.</summary>
        /// <param name="sailCloth">Cloth for every sail (the captain's colours), or null to keep the design's own.</param>
        public static void BuildRig(VesselDesign design, Transform mount, HullDefinition hull, Material sailCloth)
        {
            if (mount == null || hull == null) return;
            Transform frame = new GameObject("Regional Rig").transform;
            frame.SetParent(mount, false);
            Quaternion undo = Quaternion.Inverse(mount.localRotation);
            frame.localRotation = undo;
            frame.localPosition = undo * -mount.localPosition;
            var yard = new Yard(hull, frame, false, 0);
            Draw(design, yard);
            yard.Finish(sailCloth);
        }

        private static void Draw(VesselDesign design, Yard k)
        {
            switch (design)
            {
                case VesselDesign.Classic: Sloop(k); break;
                case VesselDesign.Kobaya: Kobaya(k); break;
                case VesselDesign.Sekibune: Sekibune(k); break;
                case VesselDesign.Atakebune: Atakebune(k); break;
                case VesselDesign.WarJunk: WarJunk(k); break;
                case VesselDesign.LouChuan: LouChuan(k); break;
                case VesselDesign.BaoChuan: BaoChuan(k); break;
                case VesselDesign.Caravela: Caravela(k); break;
                case VesselDesign.Nau: Nau(k); break;
                case VesselDesign.Galeao: Galeao(k); break;
                case VesselDesign.Brig: Brig(k); break;
                case VesselDesign.Frigate: Frigate(k); break;
                case VesselDesign.WaaKaukahi: WaaKaukahi(k); break;
                case VesselDesign.Pahi: Pahi(k); break;
                case VesselDesign.Drua: Drua(k); break;
                case VesselDesign.CedarCanoe: CedarCanoe(k); break;
                case VesselDesign.Totora: Totora(k); break;
                case VesselDesign.BalsaRaft: BalsaRaft(k); break;
                case VesselDesign.Mtumbwi: Mtumbwi(k); break;
                case VesselDesign.Dau: Dau(k); break;
                case VesselDesign.Mtepe: Mtepe(k); break;
                case VesselDesign.Faering: Faering(k); break;
                case VesselDesign.Knarr: Knarr(k); break;
                case VesselDesign.Drakkar: Drakkar(k); break;
                case VesselDesign.Uniaq: Uniaq(k); break;
                case VesselDesign.Langship: Langship(k); break;
                case VesselDesign.Schooner: Schooner(k); break;
                case VesselDesign.Whaler: Whaler(k); break;
            }
        }

        // ───────────────────────────── Sail devices ─────────────────────────────

        /// <summary>Thin vertical seams across a square sail (the sewn cloth strips of a Japanese sail).</summary>
        private static Rect[] Seams(int count)
        {
            var seams = new Rect[count];
            for (int i = 0; i < count; i++) seams[i] = new Rect(-0.5f + (i + 1f) / (count + 1f) - 0.012f, -0.5f, 0.024f, 1f);
            return seams;
        }

        /// <summary>Thin horizontal lines across a square sail (the strips of a mat or reed sail).</summary>
        private static Rect[] Bands(int count)
        {
            var bands = new Rect[count];
            for (int i = 0; i < count; i++) bands[i] = new Rect(-0.5f, -0.5f + (i + 1f) / (count + 1f) - 0.012f, 1f, 0.024f);
            return bands;
        }

        /// <summary>Broad vertical stripes: every other one of <paramref name="panels"/> panels (a Norse sail).</summary>
        private static Rect[] Stripes(int panels)
        {
            var stripes = new Rect[panels / 2];
            for (int i = 0; i < stripes.Length; i++) stripes[i] = new Rect(-0.5f + (2 * i + 1f) / panels, -0.5f, 1f / panels, 1f);
            return stripes;
        }

        /// <summary>A chequer of <paramref name="cells"/> × <paramref name="cells"/> squares, every other one painted.</summary>
        private static Rect[] Checks(int cells)
        {
            var checks = new Rect[(cells * cells + 1) / 2];
            int n = 0;
            for (int i = 0; i < cells; i++)
                for (int j = 0; j < cells; j++)
                    if ((i + j) % 2 == 0) checks[n++] = new Rect(-0.5f + (float)i / cells, -0.5f + (float)j / cells, 1f / cells, 1f / cells);
            return checks;
        }

        /// <summary>The red cross of the Order of Christ worn on Portuguese and Spanish sails.</summary>
        private static readonly Rect[] CrossOfChrist = { new Rect(-0.07f, -0.36f, 0.14f, 0.68f), new Rect(-0.3f, -0.02f, 0.6f, 0.14f) };

        /// <summary>A cross-in-circle crest (mon), drawn plainly as a cross, on a Japanese sail.</summary>
        private static readonly Rect[] Mon = { new Rect(-0.035f, -0.22f, 0.07f, 0.32f), new Rect(-0.15f, -0.095f, 0.3f, 0.07f) };

        /// <summary>Clinker strakes: the overlapping planks of a Norse hull, drawn as lines along her sides.</summary>
        private static void Clinker(Yard k)
        {
            foreach (float t in new[] { 0.3f, 0.55f, 0.8f }) k.Band(t - 0.014f, t + 0.014f, Dark);
        }

        /// <summary>Thwarts (seats) across the boat at the given stations, a little above the deck.</summary>
        private static void Thwarts(Yard k, float up, int sub, params float[] stations)
        {
            foreach (float zc in stations) k.Box(k.P(zc, up), new Vector3(k.Rail(zc) * 2f - 0.06f, 0.04f, 0.1f), sub);
        }

        /// <summary>A gunwale timber along both rails from stern to bow.</summary>
        private static void Gunwale(Yard k, float up, float radius, int sub)
        {
            const int Segments = 10;
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < Segments; i++)
                {
                    float za = Mathf.Lerp(-0.92f, 0.92f, (float)i / Segments), zb = Mathf.Lerp(-0.92f, 0.92f, (i + 1f) / Segments);
                    k.Rod(new Vector3(side * (k.Rail(za) - radius), k.Y + up, za * k.L),
                        new Vector3(side * (k.Rail(zb) - radius), k.Y + up, zb * k.L), radius, sub);
                }
        }

        /// <summary>The classic sloop, moored: her hull with the shipyard's own mast and sails stepped at her mast slot.</summary>
        private static void Sloop(Yard k)
        {
            k.Loft(Wood, Pale, Dark);
            k.Band(0.78f, 0.9f, Gold);
            k.Posts(false);
            if (!k.Whole) return;
            foreach (HullHardpoint slot in k.Hull.Hardpoints)
            {
                if (slot.type != HullHardpointType.Mast) continue;
                Transform mount = new GameObject("Mast Mount").transform;
                mount.SetParent(k.Frame, false);
                mount.localPosition = slot.localPosition;
                ShipEquipmentModels.Rig(mount, null, k.Hull);
                return;
            }
        }

        /// <summary>One vessel under construction: her timbers gathered into one low-poly mesh, her sails made as their own
        /// renderers. Positions are in hull space; stations (zc) run from -1 at the stern to 1 at the bow.</summary>
        private sealed class Yard
        {
            public readonly HullDefinition Hull;
            public readonly Transform Frame;
            /// <summary>Built whole for a harbour: her hull is lofted too, and harbour-only details are added.</summary>
            public readonly bool Whole;
            public readonly int Variant;
            /// <summary>Half length, deck height, depth and half beam at the deck amidships, in metres.</summary>
            public readonly float L, Y, D, B;
            public readonly LowPolyMesh M = new LowPolyMesh(Slots);
            /// <summary>Middle of the last fore-and-aft sail made, for painting a device on it.</summary>
            public Vector3 LastMiddle { get; private set; }
            private readonly List<Renderer> sails = new List<Renderer>();

            public Yard(HullDefinition hull, Transform frame, bool whole, int variant)
            {
                Hull = hull; Frame = frame; Whole = whole; Variant = variant;
                L = HullShape.HalfLength(hull); Y = HullShape.DeckY(hull); D = HullShape.Depth(hull);
                B = Rail(0f);
            }

            /// <summary>Water level in hull space: about a third of her depth up from the keel.</summary>
            public float Water => -0.15f * D;

            /// <summary>A point at station zc, <paramref name="up"/> metres above the deck.</summary>
            public Vector3 P(float zc, float up, float x = 0f) => new Vector3(x, Y + up, zc * L);
            /// <summary>Half beam at the deck at a station.</summary>
            public float Rail(float zc) => HullShape.HalfWidthBlocks(Hull, 1f, Mathf.Clamp(zc, -1f, 1f)) * Hull.BlockSize;
            public float Bulwark(float zc) => HullShape.BulwarkHeight(Hull, Mathf.Clamp(zc, -1f, 1f));
            /// <summary>A point on her side: side -1 (port) to 1 (starboard), t from the keel (0) to the deck (1).</summary>
            public Vector3 Side(float side, float t, float zc) => HullShape.Surface(Hull, side, t, zc);

            public void Finish(Material sailCloth)
            {
                var materials = new Material[Slots];
                for (int i = 0; i < Slots; i++) materials[i] = ShipPalette.Solid(SlotColors[i]);
                M.CreateUsed("Timbers", Frame, Vector3.zero, Quaternion.identity, materials);
                if (sailCloth == null) return;
                foreach (Renderer sail in sails) sail.sharedMaterial = sailCloth;
            }

            // ───────────────────────────── Timbers ─────────────────────────────

            public void Box(Vector3 centre, Vector3 size, int sub) => M.Box(centre, size, sub);
            public void Box(Vector3 centre, Vector3 size, int sub, Quaternion turn) => M.Box(centre, turn, size, sub);
            public void Rod(Vector3 a, Vector3 b, float radius, int sub) => M.Rod(a, b, radius, radius * 0.8f, 6, sub);
            public void Line(Vector3 a, Vector3 b) => M.Beam(a, b, 0.012f, 0.012f, Rope);

            /// <summary>A mast stepped at a station, raked aft by <paramref name="rake"/> degrees (forward if negative).
            /// Returns its head.</summary>
            public Vector3 Mast(float zc, float height, float radius, float rake = 0f, int sub = Dark)
            {
                Vector3 foot = P(zc, -0.05f);
                Vector3 head = foot + Quaternion.Euler(-rake, 0f, 0f) * Vector3.up * height;
                M.Rod(foot, head, radius, radius * 0.6f, 8, sub);
                M.Box(head, Vector3.one * (radius * 1.6f), Iron);
                return head;
            }

            /// <summary>Shrouds from both rails, just aft of the mast, up to its head.</summary>
            public void Shrouds(Vector3 head, int pairs = 2)
            {
                for (int side = -1; side <= 1; side += 2)
                    for (int i = 0; i < pairs; i++)
                    {
                        float z = head.z - 0.2f - i * 0.22f;
                        float zc = Mathf.Clamp(z / L, -0.98f, 0.98f);
                        Line(new Vector3(side * Rail(zc), Y + Bulwark(zc) * 0.9f, z), head + new Vector3(side * 0.04f, -0.12f, 0f));
                    }
            }

            /// <summary>Oars run out along both sides from station zFrom to zTo, their blades in the water.</summary>
            public void Oars(int perSide, float zFrom, float zTo, float reach, int sub = Pale)
            {
                for (int side = -1; side <= 1; side += 2)
                    for (int i = 0; i < perSide; i++)
                    {
                        float zc = perSide == 1 ? (zFrom + zTo) * 0.5f : Mathf.Lerp(zFrom, zTo, i / (perSide - 1f));
                        float x = Rail(zc);
                        var loom = new Vector3(side * (x - 0.12f), Y + Bulwark(zc) + 0.08f, zc * L);
                        var blade = new Vector3(side * (x + reach), Water - 0.04f, zc * L - reach * 0.25f);
                        M.Rod(loom, blade, 0.022f, 0.018f, 5, sub);
                        M.Box(blade, Quaternion.LookRotation(blade - loom), new Vector3(0.025f, 0.12f, 0.28f), sub);
                    }
            }

            /// <summary>Round shields hung along both rails from station zFrom to zTo, painted in two colours by turns.</summary>
            public void Shields(float zFrom, float zTo, int count, int a, int b, float radius)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Quaternion face = Quaternion.Euler(0f, 0f, -90f * side);
                    for (int i = 0; i < count; i++)
                    {
                        float zc = Mathf.Lerp(zFrom, zTo, count == 1 ? 0.5f : i / (count - 1f));
                        var centre = new Vector3(side * (Rail(zc) + 0.01f), Y + Mathf.Max(0.06f, Bulwark(zc) * 0.55f), zc * L);
                        M.Prism(centre, face, radius, radius, 0.025f, 8, (i + Variant) % 2 == 0 ? a : b);
                        M.Prism(centre + Vector3.right * (side * 0.025f), face, radius * 0.24f, radius * 0.16f, 0.035f, 6, Iron);
                    }
                }
            }

            /// <summary>A wall of boards standing on both rails from station z0 to z1, pierced with loopholes.</summary>
            public void Screen(float z0, float z1, float height, int sub, int holes)
            {
                int boards = Mathf.Max(2, Mathf.RoundToInt((z1 - z0) * L / 0.34f));
                for (int side = -1; side <= 1; side += 2)
                    for (int i = 0; i < boards; i++)
                    {
                        float za = Mathf.Lerp(z0, z1, (float)i / boards), zb = Mathf.Lerp(z0, z1, (i + 1f) / boards);
                        var a = new Vector3(side * Rail(za), Y - 0.02f, za * L);
                        var b = new Vector3(side * Rail(zb), Y - 0.02f, zb * L);
                        M.Board(a, b, height, height, 0.04f, sub);
                        if (i % 2 == 0)
                            M.Box((a + b) * 0.5f + new Vector3(side * 0.022f, height * 0.62f, 0f), new Vector3(0.012f, 0.06f, 0.1f), holes);
                    }
            }

            /// <summary>A raised deck (castle, poop, forecastle) across the beam from station z0 to z1, standing
            /// <paramref name="baseUp"/> above the deck; its sides follow the rail and lean in by <paramref name="inset"/>.</summary>
            public void Castle(float z0, float z1, float baseUp, float height, int walls, int top, float inset = 0.93f, bool railing = true)
            {
                var p = new Vector3[8];
                for (int i = 0; i < 8; i++)
                {
                    float zc = (i & 4) != 0 ? z1 : z0;
                    bool high = (i & 2) != 0;
                    float x = Rail(zc) * (baseUp > 0f ? inset : 1f) * (high ? inset : 1f) - 0.02f;
                    p[i] = new Vector3((i & 1) != 0 ? x : -x, Y + baseUp + (high ? height : -0.02f), zc * L);
                }
                M.Hexa(p, walls);
                float width = Mathf.Min(Rail(z0), Rail(z1)) * inset * 2f;
                M.Box(P((z0 + z1) * 0.5f, baseUp + height + 0.015f), new Vector3(width * 0.96f, 0.03f, (z1 - z0) * L * 0.97f), top);
                if (railing) Railing(z0, z1, baseUp + height, 0.22f, baseUp > 0f ? inset * inset : inset, Dark);
            }

            /// <summary>Posts and a top rail along both sides from station z0 to z1, <paramref name="baseUp"/> above the deck.</summary>
            public void Railing(float z0, float z1, float baseUp, float height, float inset, int sub)
            {
                int posts = Mathf.Max(2, Mathf.RoundToInt((z1 - z0) * L / 0.3f) + 1);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 previous = Vector3.zero;
                    for (int i = 0; i < posts; i++)
                    {
                        float zc = Mathf.Lerp(z0, z1, i / (posts - 1f));
                        var foot = new Vector3(side * (Rail(zc) * inset - 0.04f), Y + baseUp, zc * L);
                        Vector3 top = foot + Vector3.up * height;
                        M.Box(foot + Vector3.up * (height * 0.5f), new Vector3(0.03f, height, 0.03f), sub);
                        if (i > 0) M.Beam(previous, top, 0.04f, 0.03f, sub);
                        previous = top;
                    }
                }
            }

            /// <summary>A walled house: box walls on <paramref name="floor"/> under a pitched roof, its ridge fore and aft.</summary>
            public void House(Vector3 floor, Vector3 size, int walls, int roof, float rise, float eaves = 0.1f)
            {
                M.Box(floor + Vector3.up * (size.y * 0.5f), size, walls);
                Roof(floor + Vector3.up * size.y, size.x + eaves * 2f, size.z + eaves * 2f, rise, roof);
            }

            /// <summary>An open shelter: corner posts under a pitched roof, so what stands beneath it stays in view.</summary>
            public void Shelter(Vector3 floor, Vector3 size, int posts, int roof, float rise)
            {
                for (int x = -1; x <= 1; x += 2)
                    for (int z = -1; z <= 1; z += 2)
                        M.Box(floor + new Vector3(x * size.x * 0.45f, size.y * 0.5f, z * size.z * 0.45f), new Vector3(0.05f, size.y, 0.05f), posts);
                Roof(floor + Vector3.up * size.y, size.x + 0.2f, size.z + 0.2f, rise, roof);
            }

            /// <summary>A pitched roof over a rectangle centred at <paramref name="eave"/> (the eave height), ridge along z.</summary>
            public void Roof(Vector3 eave, float width, float length, float rise, int sub)
            {
                float hw = width * 0.5f, hl = length * 0.5f;
                Vector3 ridgeFore = eave + new Vector3(0f, rise, hl), ridgeAft = eave + new Vector3(0f, rise, -hl);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 fore = eave + new Vector3(side * hw, 0f, hl), aft = eave + new Vector3(side * hw, 0f, -hl);
                    Face(ridgeAft, ridgeFore, fore, aft, new Vector3(side, 1f, 0f), sub);
                    Face(ridgeAft, aft, fore, ridgeFore, new Vector3(side, -1f, 0f), sub);
                }
                for (int end = -1; end <= 1; end += 2)
                {
                    Vector3 port = eave + new Vector3(-hw, 0f, end * hl), starboard = eave + new Vector3(hw, 0f, end * hl);
                    Vector3 ridge = end > 0 ? ridgeFore : ridgeAft;
                    Tri(port, starboard, ridge, new Vector3(0f, 0f, end), sub);
                    Tri(port, ridge, starboard, new Vector3(0f, 0f, -end), sub);
                }
            }

            /// <summary>Painted eyes on both sides of the bow (Chinese oculi, or a Swahili stem's eye).</summary>
            public void Eyes(float zc, float t, float radius, int white = White, int pupil = Black)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 at = Side(side, t, zc);
                    Vector3 normal = HullShape.SurfaceNormal(Hull, side, t, zc);
                    Quaternion face = Quaternion.FromToRotation(Vector3.up, normal);
                    M.Prism(at - normal * 0.01f, face, radius, radius, 0.025f, 10, white);
                    M.Prism(at + normal * 0.012f, face, radius * 0.5f, radius * 0.45f, 0.012f, 8, pupil);
                }
            }

            /// <summary>A pole with a tall banner hanging from a crossbar at its head (Japanese nobori, Chinese flags).</summary>
            public void Banner(Vector3 foot, float height, float width, float drop, int pole, int cloth)
            {
                Vector3 head = foot + Vector3.up * height;
                M.Rod(foot, head, 0.016f, 0.012f, 5, pole);
                M.Rod(head - Vector3.up * 0.03f, head + new Vector3(0f, -0.03f, -width - 0.03f), 0.01f, 0.01f, 4, pole);
                M.Box(head + new Vector3(0f, -drop * 0.5f - 0.04f, -width * 0.5f - 0.02f), new Vector3(0.015f, drop, width), cloth);
            }

            /// <summary>A staff with a pennant named "Sail", for a boat that rows or paddles: it flies the captain's colours
            /// and her flag is raised above it.</summary>
            public void Pennant(Vector3 foot, float height, Color color)
            {
                Vector3 head = foot + Vector3.up * height;
                M.Rod(foot, head, 0.018f, 0.014f, 5, Dark);
                Fore("Sail", color, head - Vector3.up * 0.04f, head - Vector3.up * 0.3f, head + new Vector3(0f, -0.15f, -0.55f));
            }

            /// <summary>The stem and sternposts a moored hull would otherwise lack (the voxel hull's dressing draws its own).</summary>
            public void Posts(bool sternToo, float rise = 0.18f, int sub = Dark)
            {
                if (!Whole || Hull.Form == HullForm.Junk || Hull.Form == HullForm.Raft) return;
                for (int end = -1; end <= 1; end += 2)
                {
                    if (end < 0 && !sternToo) continue;
                    Vector3 foot = Side(0f, 0.15f, end), top = Side(0f, 1f, end) + new Vector3(0f, rise * D, end * 0.08f * D);
                    M.Beam(foot, top, 0.07f, 0.09f, sub);
                }
                M.Beam(Side(0f, 0f, -0.95f) - Vector3.up * 0.03f, Side(0f, 0f, 0.95f) - Vector3.up * 0.03f, 0.07f, 0.06f, sub);
            }

            /// <summary>A tall staff aft (or on the stern castle) with a pennant streaming from it.</summary>
            public void Streamer(Vector3 foot, float height, int pole, int cloth)
            {
                Vector3 head = foot + Vector3.up * height;
                M.Rod(foot, head, 0.016f, 0.012f, 5, pole);
                M.Box(head + new Vector3(0f, -0.08f, -0.25f), Quaternion.Euler(-4f, 0f, 0f), new Vector3(0.012f, 0.1f, 0.5f), cloth);
            }

            // ───────────────────────────── Hull ─────────────────────────────

            /// <summary>Her own hull, lofted from the voxel hull's outline (whole vessels only), with bulwarks.</summary>
            public void Loft(int sides, int deck, int bottom)
            {
                if (!Whole) return;
                Shell(Vector3.zero, 1f, sides, deck, bottom);
                if (Hull.Form == HullForm.Raft) return;
                const int Stations = 16;
                for (int s = 0; s < Stations; s++)
                {
                    float z0 = -1f + 2f * s / Stations, z1 = -1f + 2f * (s + 1) / Stations;
                    for (int side = -1; side <= 1; side += 2)
                        M.Board(Side(side, 1f, z0) - new Vector3(side * 0.02f, 0.01f, 0f), Side(side, 1f, z1) - new Vector3(side * 0.02f, 0.01f, 0f),
                            Bulwark(z0), Bulwark(z1), 0.04f, sides);
                }
            }

            /// <summary>A lofted hull of her form, scaled about her origin and moved by <paramref name="offset"/>: her own
            /// hull, or the second hull of a twin-hulled canoe.</summary>
            public void Shell(Vector3 offset, float scale, int sides, int deck, int bottom)
            {
                const int Stations = 16;
                float[] bands = { 0f, 0.4f, 0.75f, 1f };
                for (int s = 0; s < Stations; s++)
                {
                    float z0 = -1f + 2f * s / Stations, z1 = -1f + 2f * (s + 1) / Stations;
                    for (int side = -1; side <= 1; side += 2)
                        for (int b = 0; b + 1 < bands.Length; b++)
                            Face(Shelled(side, bands[b], z0, offset, scale), Shelled(side, bands[b + 1], z0, offset, scale),
                                Shelled(side, bands[b + 1], z1, offset, scale), Shelled(side, bands[b], z1, offset, scale),
                                new Vector3(side, 0f, 0f), b == 0 ? bottom : sides);
                    Face(Shelled(-1f, 0f, z0, offset, scale), Shelled(1f, 0f, z0, offset, scale), Shelled(1f, 0f, z1, offset, scale),
                        Shelled(-1f, 0f, z1, offset, scale), Vector3.down, bottom);
                    Face(Shelled(-1f, 1f, z0, offset, scale), Shelled(1f, 1f, z0, offset, scale), Shelled(1f, 1f, z1, offset, scale),
                        Shelled(-1f, 1f, z1, offset, scale), Vector3.up, deck);
                }
                for (int end = -1; end <= 1; end += 2)
                    for (int b = 0; b + 1 < bands.Length; b++)
                        Face(Shelled(-1f, bands[b], end, offset, scale), Shelled(1f, bands[b], end, offset, scale),
                            Shelled(1f, bands[b + 1], end, offset, scale), Shelled(-1f, bands[b + 1], end, offset, scale),
                            new Vector3(0f, 0f, end), sides);
            }

            private Vector3 Shelled(float side, float t, float zc, Vector3 offset, float scale) => offset + Side(side, t, zc) * scale;

            /// <summary>A painted band along both sides between heights t0 and t1 (whole vessels only: on a voxel hull it
            /// would hang in the air over a shot-away plank).</summary>
            public void Band(float t0, float t1, int sub, float z0 = -0.97f, float z1 = 0.97f, float lift = 0.012f)
            {
                if (!Whole) return;
                const int Stations = 14;
                for (int s = 0; s < Stations; s++)
                {
                    float za = Mathf.Lerp(z0, z1, (float)s / Stations), zb = Mathf.Lerp(z0, z1, (s + 1f) / Stations);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 out0 = HullShape.SurfaceNormal(Hull, side, (t0 + t1) * 0.5f, za) * lift;
                        Vector3 out1 = HullShape.SurfaceNormal(Hull, side, (t0 + t1) * 0.5f, zb) * lift;
                        Face(Side(side, t0, za) + out0, Side(side, t1, za) + out0, Side(side, t1, zb) + out1, Side(side, t0, zb) + out1,
                            new Vector3(side, 0f, 0f), sub);
                    }
                }
            }

            /// <summary>Gunports along a painted band (whole vessels only).</summary>
            public void Ports(int perSide, float z0, float z1, float t, float size)
            {
                if (!Whole) return;
                for (int side = -1; side <= 1; side += 2)
                    for (int i = 0; i < perSide; i++)
                    {
                        float zc = Mathf.Lerp(z0, z1, perSide == 1 ? 0.5f : i / (perSide - 1f));
                        Vector3 at = Side(side, t, zc) + HullShape.SurfaceNormal(Hull, side, t, zc) * 0.016f;
                        M.Box(at, new Vector3(0.02f, size, size * 1.1f), Black);
                    }
            }

            // ───────────────────────────── Sails ─────────────────────────────

            /// <summary>A square sail across the ship on its yard, at station zc between heights low and high above the
            /// deck. Returns it so devices can be painted on it with <see cref="Marks"/>.</summary>
            public Transform Square(string name, float zc, float low, float high, float width, Color color, bool foot = false)
            {
                Vector3 yardCentre = P(zc, high + 0.03f) + Vector3.forward * 0.05f;
                float spar = 0.025f + width * 0.008f;
                for (int side = -1; side <= 1; side += 2)
                {
                    M.Rod(yardCentre, yardCentre + Vector3.right * (side * (width * 0.5f + 0.12f)), spar, spar * 0.6f, 6, Wood);
                    if (foot) M.Rod(P(zc, low - 0.02f) + Vector3.forward * 0.1f,
                        P(zc, low - 0.02f, side * width * 0.5f) + Vector3.forward * 0.1f, spar * 0.8f, spar * 0.5f, 6, Wood);
                }
                return Cloth(name, P(zc, (low + high) * 0.5f) + Vector3.forward * 0.07f,
                    new Vector3(width, high - low, Mathf.Min(0.3f, width * 0.1f)), color);
            }

            private Transform Cloth(string name, Vector3 centre, Vector3 size, Color color)
            {
                var sail = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                sail.transform.SetParent(Frame, false);
                sail.transform.localPosition = centre;
                sail.transform.localScale = size;
                sail.GetComponent<MeshFilter>().sharedMesh = LowPolyMesh.SailMesh;
                Renderer renderer = sail.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = ShipPalette.Solid(color);
                sails.Add(renderer);
                return sail.transform;
            }

            /// <summary>Paints patches (crosses, stripes, crests) on a square sail, in its unit space: x and y run from
            /// -0.5 to 0.5. They follow the sail's belly and show on both faces.</summary>
            public void Marks(Transform sail, Color color, params Rect[] patches)
            {
                var mesh = new LowPolyMesh(1);
                float push = 0.025f / Mathf.Max(0.01f, sail.localScale.z);
                const int Cells = 3;
                foreach (Rect patch in patches)
                    for (int i = 0; i < Cells; i++)
                        for (int j = 0; j < Cells; j++)
                        {
                            float xa = patch.xMin + patch.width * i / Cells, xb = patch.xMin + patch.width * (i + 1) / Cells;
                            float ya = patch.yMin + patch.height * j / Cells, yb = patch.yMin + patch.height * (j + 1) / Cells;
                            for (int face = -1; face <= 1; face += 2)
                            {
                                float lift = face * push;
                                FaceOn(mesh, Belly(xa, ya, lift), Belly(xa, yb, lift), Belly(xb, yb, lift), Belly(xb, ya, lift),
                                    new Vector3(0f, 0f, face));
                            }
                        }
                mesh.Create("Sail Device", sail, Vector3.zero, Quaternion.identity, new[] { ShipPalette.Solid(color) });
            }

            /// <summary>The belly of <see cref="LowPolyMesh.SailMesh"/> at a point of its unit square.</summary>
            private static Vector3 Belly(float x, float y, float lift) =>
                new Vector3(x, y, (1f - 3.2f * x * x) * (0.25f + 0.75f * Mathf.Sin((0.5f - y) * Mathf.PI * 0.5f)) + lift);

            /// <summary>A flat fore-and-aft sail (lateen, lug, crab claw, gaff, jib) through the given corners, which must
            /// go round a convex (or nearly convex) outline. Its pivot is the middle of its height, so a flag raised above
            /// it flies over its peak.</summary>
            public Transform Fore(string name, Color color, params Vector3[] corners)
            {
                Vector3 min = corners[0], max = corners[0], middle = Vector3.zero;
                foreach (Vector3 corner in corners) { min = Vector3.Min(min, corner); max = Vector3.Max(max, corner); middle += corner; }
                middle /= corners.Length;
                LastMiddle = middle;
                Vector3 centre = (min + max) * 0.5f;
                float height = Mathf.Max(0.01f, max.y - min.y);
                var mesh = new LowPolyMesh(1);
                Vector3 hub = Squash(middle, centre, height);
                for (int i = 0; i < corners.Length; i++)
                {
                    Vector3 a = Squash(corners[i], centre, height), b = Squash(corners[(i + 1) % corners.Length], centre, height);
                    mesh.Triangle(hub, a, b, 0);
                    mesh.Triangle(hub, b, a, 0);
                }
                GameObject sail = mesh.Create(name, Frame, centre, Quaternion.identity, new[] { ShipPalette.Solid(color) });
                sail.transform.localScale = new Vector3(1f, height, 1f);
                sails.Add(sail.GetComponent<Renderer>());
                return sail.transform;
            }

            private static Vector3 Squash(Vector3 p, Vector3 centre, float height) =>
                new Vector3(p.x - centre.x, (p.y - centre.y) / height, p.z - centre.z);

            /// <summary>Paints a cross on a flat sail at a point of its plane.</summary>
            public void Cross(Vector3 at, float size, int sub)
            {
                M.Box(at, new Vector3(0.05f, size, size * 0.26f), sub);
                M.Box(at + Vector3.up * (size * 0.12f), new Vector3(0.05f, size * 0.26f, size * 0.8f), sub);
            }

            /// <summary>A lateen rig: a mast with a long yard slung slantwise, its fore end low over the bow and its peak high
            /// aft, and the triangular sail hanging from it. Returns the sail.</summary>
            public Transform Lateen(string name, float zc, float mastHeight, float yardLength, Color color, float slant = 34f,
                float rake = 0f, float x = 0.07f)
            {
                Vector3 head = Mast(zc, mastHeight, 0.03f + L * 0.01f, rake);
                Vector3 along = new Vector3(0f, Mathf.Sin(slant * Mathf.Deg2Rad), -Mathf.Cos(slant * Mathf.Deg2Rad));
                Vector3 sling = head + new Vector3(x, -mastHeight * 0.1f, 0.06f);
                Vector3 tack = sling - along * (yardLength * 0.4f);
                if (tack.y < Y + 0.3f) { float lift = Y + 0.3f - tack.y; tack.y += lift; sling.y += lift; }
                Vector3 peak = sling + along * (yardLength * 0.6f);
                var clew = new Vector3(x, Mathf.Max(Y + 0.35f, tack.y + 0.1f), Mathf.Max(-L * 1.02f, peak.z + yardLength * 0.14f));
                M.Rod(tack, peak, 0.03f + yardLength * 0.006f, 0.018f, 6, Wood);
                Line(tack, P(Mathf.Clamp(tack.z / L + 0.04f, -0.98f, 0.98f), Bulwark(tack.z / L)));
                Line(clew, P(clew.z / L, Bulwark(clew.z / L), 0.3f * B));
                return Fore(name, color, tack + new Vector3(0f, -0.04f, 0f), peak + new Vector3(0f, -0.06f, 0f), clew);
            }

            /// <summary>A gaff sail abaft a mast at station zc: four-sided, hung from a gaff angled up aft and laced to a
            /// boom along its foot. Heights are above the deck. Returns the sail.</summary>
            public Transform Gaff(string name, float zc, float low, float throat, float peak, float length, Color color, float x = 0f)
            {
                float z = zc * L - 0.08f;
                var tack = new Vector3(x, Y + low, z);
                var jaws = new Vector3(x, Y + throat, z);
                var head = new Vector3(x, Y + peak, Mathf.Max(-L * 1.02f, z - length * 0.92f));
                var clew = new Vector3(x, Y + low + 0.05f, Mathf.Max(-L * 0.99f, z - length));
                M.Rod(jaws, head, 0.025f + length * 0.004f, 0.016f, 6, Wood);
                M.Rod(tack, clew + Vector3.back * 0.12f, 0.03f + length * 0.004f, 0.02f, 6, Wood);
                Line(head, new Vector3(x, Y + peak + 0.35f, z));
                return Fore(name, color, tack, jaws, head, clew);
            }

            /// <summary>A triangular headsail set on a stay from a mast to the bowsprit, its clew sheeted aft. Returns it.</summary>
            public Transform Jib(string name, Vector3 masthead, Vector3 bowsprit, float footUp, Color color, float x = 0f)
            {
                Line(masthead, bowsprit);
                Vector3 shift = Vector3.right * x;
                Vector3 head = Vector3.Lerp(bowsprit, masthead, 0.78f) + shift;
                Vector3 tack = Vector3.Lerp(bowsprit, masthead, 0.04f) + shift;
                var clew = new Vector3(x, Y + footUp, Mathf.Lerp(masthead.z, bowsprit.z, 0.35f));
                return Fore(name, color, tack, head, clew);
            }

            /// <summary>A Chinese battened lug sail on its own mast: a panel of matting stiffened by bamboo battens, its luff
            /// a little forward of the mast and its leech curving aft. Sails of neighbouring masts hang on alternate sides
            /// (<paramref name="x"/>) so they never share a plane. Returns the sail.</summary>
            public Transform Junk(string name, float zc, float mastHeight, float low, float high, float length, Color color,
                int battens, float rake = 0f, float x = 0.07f)
            {
                Mast(zc, mastHeight, 0.035f + L * 0.012f, rake);
                float z = zc * L, h = high - low, fore = z + length * 0.22f, aft = z - length * 0.78f;
                float X = x;
                var tack = new Vector3(X, Y + low, fore);
                var luff = new Vector3(X, Y + high - h * 0.08f, fore - length * 0.04f);
                var peak = new Vector3(X, Y + high, aft + length * 0.2f);
                var leech = new Vector3(X, Y + low + h * 0.45f, aft - length * 0.06f);
                var clew = new Vector3(X, Y + low, aft + length * 0.06f);
                Transform sail = Fore(name, color, tack, clew, leech, peak, luff);
                for (int i = 0; i <= battens; i++)
                {
                    float f = (float)i / battens;
                    float front = Mathf.Lerp(tack.z, luff.z, f);
                    float back = f < 0.45f ? Mathf.Lerp(clew.z, leech.z, f / 0.45f) : Mathf.Lerp(leech.z, peak.z, (f - 0.45f) / 0.55f);
                    float y = Mathf.Lerp(low, high - (i == battens ? 0f : h * 0.04f * f), f);
                    M.Rod(new Vector3(X, Y + y, front + 0.03f), new Vector3(X, Y + y, back - 0.03f), i == battens ? 0.03f : 0.018f, 0.016f, 5, Dark);
                    if (i % 2 == 1) Line(new Vector3(X, Y + y, back), P(Mathf.Max(-0.98f, (z - length) / L), Bulwark(-0.9f), 0.2f));
                }
                return sail;
            }

            /// <summary>An Oceanic crab-claw sail: two spars rising in a V from a low tack, leaning aft against a short mast,
            /// the woven sail between them hollowed at the top. Returns the sail.</summary>
            public Transform CrabClaw(string name, float zc, float height, Color color, float lean = 22f, float spread = 30f, float x = 0f)
            {
                Vector3 tack = P(zc + 0.18f * (height / Mathf.Max(1f, L * 2f)), 0.12f, x);
                Vector3 fore = tack + new Vector3(0f, Mathf.Cos((lean - spread * 0.5f) * Mathf.Deg2Rad), -Mathf.Sin((lean - spread * 0.5f) * Mathf.Deg2Rad)) * height;
                Vector3 aft = tack + new Vector3(0f, Mathf.Cos((lean + spread * 0.5f) * Mathf.Deg2Rad), -Mathf.Sin((lean + spread * 0.5f) * Mathf.Deg2Rad)) * (height * 0.94f);
                Vector3 hollow = Vector3.Lerp(fore, aft, 0.5f) - (Vector3.Lerp(fore, aft, 0.5f) - tack) * 0.16f;
                Vector3 mastFoot = P(zc, -0.05f, x);
                M.Rod(mastFoot, mastFoot + Vector3.up * (height * 0.62f), 0.035f + L * 0.006f, 0.025f, 6, Dark);
                M.Rod(tack, fore, 0.03f, 0.018f, 6, Dark);
                M.Rod(tack, aft, 0.03f, 0.018f, 6, Dark);
                Line(fore, P(Mathf.Min(0.98f, zc + 0.6f), Bulwark(0.9f), x));
                Line(aft, P(Mathf.Max(-0.98f, zc - 0.7f), Bulwark(-0.9f), x));
                return Fore(name, color, tack + Vector3.up * 0.05f, fore, hollow, aft);
            }

            // ───────────────────────────── Faces ─────────────────────────────

            /// <summary>A quad turned to face <paramref name="outward"/> whichever way its corners were listed.</summary>
            public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, int sub) => FaceOn(M, a, b, c, d, outward, sub);

            private void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, int sub)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) >= 0f) M.Triangle(a, b, c, sub);
                else M.Triangle(a, c, b, sub);
            }

            private static void FaceOn(LowPolyMesh mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, int sub = 0)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a), outward) >= 0f) mesh.Quad(a, b, c, d, sub);
                else mesh.Quad(a, d, c, b, sub);
            }
        }
    }
}

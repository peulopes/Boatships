using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>Lays out a harbour tavern at the towns' toy scale (people are <see cref="BoatshipsFirstPerson.HumanHeight"/>
    /// tall): a bar with the barkeep behind it, tables with patrons, a hearth and a lantern. The room's details are
    /// seeded by the port, so each port's tavern keeps its look; who is in it comes from the caller. Built from shared
    /// primitive meshes and shared per-colour materials, so it creates no meshes or materials of its own.</summary>
    public static class BoatshipsTavernInterior
    {
        private const float HalfWidth = 2.5f;
        private const float HalfDepth = 2f;
        private const float Height = 1.4f;
        private const float WallThickness = 0.1f;
        private const float TalkRadius = 0.6f;
        private const int ScenicDrinkers = 2;

        private static readonly Color Floorboards = new Color(0.42f, 0.28f, 0.16f);
        private static readonly Color Plaster = new Color(0.82f, 0.72f, 0.55f);
        private static readonly Color DarkWood = new Color(0.3f, 0.2f, 0.12f);
        private static readonly Color BarWood = new Color(0.47f, 0.31f, 0.18f);
        private static readonly Color Stone = new Color(0.45f, 0.44f, 0.42f);
        private static readonly Color Embers = new Color(1f, 0.45f, 0.1f);
        private static readonly Color Pewter = new Color(0.62f, 0.62f, 0.6f);
        private static readonly Color[] BottleGlass = { new Color(0.2f, 0.5f, 0.3f), new Color(0.45f, 0.25f, 0.12f), new Color(0.3f, 0.35f, 0.6f) };
        private static readonly Color[] DrinkerShirts = { new Color(0.35f, 0.4f, 0.55f), new Color(0.55f, 0.3f, 0.25f), new Color(0.4f, 0.5f, 0.35f) };

        // Tables in room space (x, z); the entrance is at −z, the bar along +z.
        private static readonly Vector2[] Tables = { new Vector2(-1.4f, -0.8f), new Vector2(1.4f, -0.8f), new Vector2(1.5f, 0.35f), new Vector2(-1.25f, 0.35f) };

        /// <summary>Builds the tavern under <paramref name="root"/> (its floor centre). People with
        /// <see cref="InteriorPerson.Use"/> can be talked to; the first one stands behind the bar, the rest at tables.</summary>
        public static InteriorLayout Build(Transform root, int seed, IReadOnlyList<InteriorPerson> people)
        {
            var random = new System.Random(seed);
            var layout = new InteriorLayout
            {
                Spawn = root.TransformPoint(new Vector3(0f, 0.05f, -HalfDepth + 0.75f)),
                Facing = root.eulerAngles.y
            };
            BuildShell(root);
            BuildBar(root, random);
            BuildHearth(root);
            for (int i = 0; i < Tables.Length; i++) BuildTable(root, Tables[i]);
            PlacePeople(root, people, random, layout);

            Vector3 door = root.TransformPoint(new Vector3(0f, 0f, -HalfDepth + 0.3f));
            layout.Exit = new FpsInteractable { Position = () => door, Prompt = "Step outside", Radius = 0.5f };
            layout.Interactables.Add(layout.Exit);
            return layout;
        }

        private static void BuildShell(Transform root)
        {
            float width = HalfWidth * 2f, depth = HalfDepth * 2f, outer = width + WallThickness * 2f;
            Part(root, PrimitiveType.Cube, new Vector3(0f, -0.05f, 0f), new Vector3(width, 0.1f, depth), Floorboards, true);
            Part(root, PrimitiveType.Cube, new Vector3(0f, Height + 0.05f, 0f), new Vector3(outer, 0.1f, depth + WallThickness * 2f), DarkWood, true);
            Part(root, PrimitiveType.Cube, new Vector3(0f, Height * 0.5f, HalfDepth + WallThickness * 0.5f), new Vector3(outer, Height, WallThickness), Plaster, true);
            Part(root, PrimitiveType.Cube, new Vector3(0f, Height * 0.5f, -HalfDepth - WallThickness * 0.5f), new Vector3(outer, Height, WallThickness), Plaster, true);
            Part(root, PrimitiveType.Cube, new Vector3(-HalfWidth - WallThickness * 0.5f, Height * 0.5f, 0f), new Vector3(WallThickness, Height, depth), Plaster, true);
            Part(root, PrimitiveType.Cube, new Vector3(HalfWidth + WallThickness * 0.5f, Height * 0.5f, 0f), new Vector3(WallThickness, Height, depth), Plaster, true);
            for (int i = -1; i <= 1; i++)
                Part(root, PrimitiveType.Cube, new Vector3(0f, Height - 0.04f, i * 1.2f), new Vector3(width, 0.07f, 0.08f), DarkWood);
            // The door the player came in by.
            Part(root, PrimitiveType.Cube, new Vector3(0f, 0.45f, -HalfDepth + 0.02f), new Vector3(0.5f, 0.9f, 0.04f), DarkWood);
            AddLamp(root, new Vector3(0f, Height - 0.25f, 0f), new Color(1f, 0.8f, 0.55f), 5.5f, 1.6f);
            Part(root, PrimitiveType.Cube, new Vector3(0f, Height - 0.15f, 0f), new Vector3(0.12f, 0.16f, 0.12f), Embers);
        }

        private static void BuildBar(Transform root, System.Random random)
        {
            Part(root, PrimitiveType.Cube, new Vector3(0f, 0.22f, 1.2f), new Vector3(2.4f, 0.44f, 0.3f), BarWood, true);
            Part(root, PrimitiveType.Cube, new Vector3(0f, 0.455f, 1.2f), new Vector3(2.5f, 0.03f, 0.36f), DarkWood);
            for (int shelf = 0; shelf < 2; shelf++)
            {
                float y = 0.75f + shelf * 0.25f;
                Part(root, PrimitiveType.Cube, new Vector3(0f, y, HalfDepth - 0.08f), new Vector3(2.2f, 0.03f, 0.14f), DarkWood);
                for (int i = 0; i < 8; i++)
                {
                    float x = -0.95f + i * 0.27f + (float)(random.NextDouble() - 0.5) * 0.08f;
                    Color glass = BottleGlass[random.Next(BottleGlass.Length)];
                    Part(root, PrimitiveType.Cylinder, new Vector3(x, y + 0.075f, HalfDepth - 0.08f), new Vector3(0.05f, 0.06f, 0.05f), glass);
                }
            }
            Part(root, PrimitiveType.Cylinder, new Vector3(-1.85f, 0.2f, 1.6f), new Vector3(0.34f, 0.2f, 0.34f), DarkWood, true);
            Part(root, PrimitiveType.Cylinder, new Vector3(1.85f, 0.2f, 1.6f), new Vector3(0.34f, 0.2f, 0.34f), DarkWood, true);
            Part(root, PrimitiveType.Cylinder, new Vector3(0.6f, 0.5f, 1.15f), new Vector3(0.05f, 0.035f, 0.05f), Pewter);
        }

        private static void BuildHearth(Transform root)
        {
            float x = -HalfWidth + 0.15f;
            Part(root, PrimitiveType.Cube, new Vector3(x, 0.3f, -0.25f), new Vector3(0.3f, 0.6f, 0.8f), Stone, true);
            Part(root, PrimitiveType.Cube, new Vector3(x + 0.1f, 1f, -0.25f), new Vector3(0.2f, 0.8f, 0.6f), Stone);
            Part(root, PrimitiveType.Cube, new Vector3(x + 0.16f, 0.1f, -0.25f), new Vector3(0.04f, 0.08f, 0.45f), Embers);
            AddLamp(root, new Vector3(x + 0.4f, 0.3f, -0.25f), Embers, 2.2f, 1f);
        }

        private static void BuildTable(Transform root, Vector2 at)
        {
            Part(root, PrimitiveType.Cylinder, new Vector3(at.x, 0.32f, at.y), new Vector3(0.6f, 0.02f, 0.6f), BarWood, true);
            Part(root, PrimitiveType.Cylinder, new Vector3(at.x, 0.16f, at.y), new Vector3(0.08f, 0.16f, 0.08f), DarkWood);
            Part(root, PrimitiveType.Cylinder, new Vector3(at.x + 0.12f, 0.36f, at.y - 0.05f), new Vector3(0.05f, 0.035f, 0.05f), Pewter);
            for (int side = -1; side <= 1; side += 2)
                Part(root, PrimitiveType.Cylinder, new Vector3(at.x + side * 0.42f, 0.11f, at.y), new Vector3(0.16f, 0.11f, 0.16f), DarkWood);
        }

        /// <summary>The barkeep behind the bar, everyone else beside a table facing the door, then scenery drinkers at
        /// the tables left over. Only people with something to say can be talked to.</summary>
        private static void PlacePeople(Transform root, IReadOnlyList<InteriorPerson> people, System.Random random, InteriorLayout layout)
        {
            int table = 0;
            for (int i = 0; i < people.Count; i++)
            {
                InteriorPerson person = people[i];
                if (i == 0)
                {
                    Place(root, person, new Vector3(0f, 0f, 1.6f), random.Next(), new Vector3(0f, 0f, 0.95f), layout);
                    continue;
                }
                if (table >= Tables.Length) break;
                Vector2 at = Tables[table++];
                Vector3 spot = new Vector3(at.x, 0f, at.y + 0.42f);
                Place(root, person, spot, random.Next(), new Vector3(at.x, 0f, at.y), layout);
            }
            for (int i = 0; i < ScenicDrinkers && table < Tables.Length; i++)
            {
                Vector2 at = Tables[table++];
                var drinker = new InteriorPerson { Shirt = DrinkerShirts[random.Next(DrinkerShirts.Length)] };
                Place(root, drinker, new Vector3(at.x, 0f, at.y + 0.42f), random.Next(), Vector3.zero, layout);
            }
        }

        private static void Place(Transform root, InteriorPerson person, Vector3 local, int seed, Vector3 talkAt, InteriorLayout layout)
        {
            Transform spot = new GameObject("Person").transform;
            spot.SetParent(root, false);
            spot.localPosition = local;
            spot.localRotation = Quaternion.Euler(0f, 180f, 0f);
            BoatshipsHumanoid.Build(spot, person.Shirt, BoatshipsFirstPerson.HumanHeight, false, seed, person.Hat);
            if (person.Use == null) return;
            Vector3 at = root.TransformPoint(talkAt);
            layout.Interactables.Add(new FpsInteractable
            {
                Position = () => at, Prompt = person.Prompt, Radius = TalkRadius, Use = person.Use, Available = person.Available
            });
        }

        private static void Part(Transform root, PrimitiveType type, Vector3 position, Vector3 scale, Color color, bool solid = false)
        {
            GameObject part = BoatshipsPrimitives.Create(type, solid);
            part.transform.SetParent(root, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = BoatshipsHumanoid.MaterialFor(color);
        }

        private static void AddLamp(Transform root, Vector3 position, Color color, float range, float intensity)
        {
            var lamp = new GameObject("Lamp Light").AddComponent<Light>();
            lamp.transform.SetParent(root, false);
            lamp.transform.localPosition = position;
            lamp.type = LightType.Point;
            lamp.color = color;
            lamp.range = range;
            lamp.intensity = intensity;
            lamp.shadows = LightShadows.None;
        }
    }
}

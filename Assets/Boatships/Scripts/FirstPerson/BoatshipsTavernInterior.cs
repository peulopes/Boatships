using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>Lays out a harbour tavern at the towns' toy scale: a bar with the barkeep behind it, tables with
    /// patrons, a hearth and a lantern. Who is in it comes from the caller.</summary>
    public static class BoatshipsTavernInterior
    {
        private static readonly Vector3 Size = new Vector3(5f, 1.4f, 4f);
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

        /// <summary>Builds the tavern under <paramref name="root"/> (its floor centre): the barkeep behind the bar and
        /// each patron at a table of their own (as many as there are tables).</summary>
        public static InteriorLayout Build(Transform root, int seed, InteriorPerson barkeep, IReadOnlyList<InteriorPerson> patrons)
        {
            var room = new BoatshipsRoomBuilder(root, seed, Size);
            room.Shell(Floorboards, Plaster, DarkWood);
            room.Lamp(new Vector3(0f, room.Height - 0.25f, 0f), new Color(1f, 0.8f, 0.55f), 5.5f, 1.6f);
            room.Part(PrimitiveType.Cube, new Vector3(0f, room.Height - 0.15f, 0f), new Vector3(0.12f, 0.16f, 0.12f), Embers);
            BuildBar(room);
            BuildHearth(room);
            foreach (Vector2 table in Tables) BuildTable(room, table);

            room.Person(barkeep, new Vector3(0f, 0f, 1.6f), new Vector3(0f, 0f, 0.95f));
            int seat = 0;
            for (int i = 0; i < patrons.Count && seat < Tables.Length; i++, seat++) SeatAt(room, patrons[i], Tables[seat]);
            for (int i = 0; i < ScenicDrinkers && seat < Tables.Length; i++, seat++)
                SeatAt(room, new InteriorPerson { Shirt = DrinkerShirts[room.Random.Next(DrinkerShirts.Length)] }, Tables[seat]);
            return room.Finish();
        }

        /// <summary>Behind the table, facing the door; talked to from anywhere around the table.</summary>
        private static void SeatAt(BoatshipsRoomBuilder room, InteriorPerson person, Vector2 table) =>
            room.Person(person, new Vector3(table.x, 0f, table.y + 0.42f), new Vector3(table.x, 0f, table.y));

        private static void BuildBar(BoatshipsRoomBuilder room)
        {
            room.Part(PrimitiveType.Cube, new Vector3(0f, 0.22f, 1.2f), new Vector3(2.4f, 0.44f, 0.3f), BarWood, true);
            room.Part(PrimitiveType.Cube, new Vector3(0f, 0.455f, 1.2f), new Vector3(2.5f, 0.03f, 0.36f), DarkWood);
            for (int shelf = 0; shelf < 2; shelf++)
            {
                float y = 0.75f + shelf * 0.25f;
                room.Part(PrimitiveType.Cube, new Vector3(0f, y, room.HalfDepth - 0.08f), new Vector3(2.2f, 0.03f, 0.14f), DarkWood);
                for (int i = 0; i < 8; i++)
                {
                    float x = -0.95f + i * 0.27f + (float)(room.Random.NextDouble() - 0.5) * 0.08f;
                    Color glass = BottleGlass[room.Random.Next(BottleGlass.Length)];
                    room.Part(PrimitiveType.Cylinder, new Vector3(x, y + 0.075f, room.HalfDepth - 0.08f), new Vector3(0.05f, 0.06f, 0.05f), glass);
                }
            }
            room.Part(PrimitiveType.Cylinder, new Vector3(-1.85f, 0.2f, 1.6f), new Vector3(0.34f, 0.2f, 0.34f), DarkWood, true);
            room.Part(PrimitiveType.Cylinder, new Vector3(1.85f, 0.2f, 1.6f), new Vector3(0.34f, 0.2f, 0.34f), DarkWood, true);
            room.Part(PrimitiveType.Cylinder, new Vector3(0.6f, 0.5f, 1.15f), new Vector3(0.05f, 0.035f, 0.05f), Pewter);
        }

        private static void BuildHearth(BoatshipsRoomBuilder room)
        {
            float x = -room.HalfWidth + 0.15f;
            room.Part(PrimitiveType.Cube, new Vector3(x, 0.3f, -0.25f), new Vector3(0.3f, 0.6f, 0.8f), Stone, true);
            room.Part(PrimitiveType.Cube, new Vector3(x + 0.1f, 1f, -0.25f), new Vector3(0.2f, 0.8f, 0.6f), Stone);
            room.Part(PrimitiveType.Cube, new Vector3(x + 0.16f, 0.1f, -0.25f), new Vector3(0.04f, 0.08f, 0.45f), Embers);
            room.Lamp(new Vector3(x + 0.4f, 0.3f, -0.25f), Embers, 2.2f, 1f);
        }

        private static void BuildTable(BoatshipsRoomBuilder room, Vector2 at)
        {
            room.Part(PrimitiveType.Cylinder, new Vector3(at.x, 0.32f, at.y), new Vector3(0.6f, 0.02f, 0.6f), BarWood, true);
            room.Part(PrimitiveType.Cylinder, new Vector3(at.x, 0.16f, at.y), new Vector3(0.08f, 0.16f, 0.08f), DarkWood);
            room.Part(PrimitiveType.Cylinder, new Vector3(at.x + 0.12f, 0.36f, at.y - 0.05f), new Vector3(0.05f, 0.035f, 0.05f), Pewter);
            for (int side = -1; side <= 1; side += 2)
                room.Part(PrimitiveType.Cylinder, new Vector3(at.x + side * 0.42f, 0.11f, at.y), new Vector3(0.16f, 0.11f, 0.16f), DarkWood);
        }
    }
}

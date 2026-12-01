using UnityEngine;

namespace Boatships
{
    /// <summary>Lays out a harbour master's office: the harbour master at a desk of ledgers under the wall charts,
    /// a shipping clerk at a chart table on the left and a sergeant of the guard by the lock-up's barred door on the
    /// right. The clerk and sergeant are optional.</summary>
    public static class BoatshipsHarbourOfficeInterior
    {
        private static readonly Vector3 Size = new Vector3(5f, 1.5f, 4f);
        private static readonly Vector2 ChartTable = new Vector2(-1.6f, -0.2f);
        private static readonly Vector2 GuardPost = new Vector2(1.75f, 0.1f);

        private static readonly Color Flagstones = new Color(0.46f, 0.46f, 0.44f);
        private static readonly Color SeaPlaster = new Color(0.66f, 0.74f, 0.78f);
        private static readonly Color DarkWood = new Color(0.28f, 0.19f, 0.11f);
        private static readonly Color DeskWood = new Color(0.42f, 0.27f, 0.15f);
        private static readonly Color Paper = new Color(0.9f, 0.86f, 0.74f);
        private static readonly Color ChartSea = new Color(0.42f, 0.6f, 0.72f);
        private static readonly Color Iron = new Color(0.3f, 0.3f, 0.32f);
        private static readonly Color Brass = new Color(0.78f, 0.6f, 0.25f);
        private static readonly Color[] Bindings = { new Color(0.45f, 0.15f, 0.12f), new Color(0.18f, 0.28f, 0.45f), new Color(0.25f, 0.35f, 0.2f) };

        public static InteriorLayout Build(Transform root, int seed, InteriorPerson harbourMaster, InteriorPerson clerk, InteriorPerson sergeant)
        {
            var room = new BoatshipsRoomBuilder(root, seed, Size);
            room.Shell(Flagstones, SeaPlaster, DarkWood);
            room.Lamp(new Vector3(0f, room.Height - 0.25f, 0.2f), new Color(1f, 0.86f, 0.66f), 5.5f, 1.7f);
            BuildDesk(room);
            BuildWallCharts(room);
            BuildChartTable(room);
            BuildLockUp(room);

            room.Person(harbourMaster, new Vector3(0f, 0f, 1.55f), new Vector3(0f, 0f, 0.7f));
            room.Person(clerk, new Vector3(ChartTable.x, 0f, ChartTable.y + 0.62f), new Vector3(ChartTable.x, 0f, ChartTable.y - 0.5f));
            room.Person(sergeant, new Vector3(GuardPost.x, 0f, GuardPost.y), new Vector3(GuardPost.x - 0.2f, 0f, GuardPost.y - 0.3f));
            return room.Finish();
        }

        /// <summary>The harbour master's desk: stacked ledgers, an inkpot and the harbour bell.</summary>
        private static void BuildDesk(BoatshipsRoomBuilder room)
        {
            room.Part(PrimitiveType.Cube, new Vector3(0f, 0.22f, 1.1f), new Vector3(1.6f, 0.44f, 0.5f), DeskWood, true);
            room.Part(PrimitiveType.Cube, new Vector3(0f, 0.45f, 1.1f), new Vector3(1.7f, 0.02f, 0.56f), DarkWood);
            for (int i = 0; i < 3; i++)
                room.Part(PrimitiveType.Cube, new Vector3(-0.5f, 0.48f + i * 0.035f, 1.1f), Quaternion.Euler(0f, room.Random.Next(-12, 12), 0f),
                    new Vector3(0.22f, 0.03f, 0.16f), Bindings[room.Random.Next(Bindings.Length)]);
            room.Part(PrimitiveType.Cube, new Vector3(0.1f, 0.465f, 1.05f), new Vector3(0.3f, 0.005f, 0.22f), Paper);
            room.Part(PrimitiveType.Cylinder, new Vector3(0.4f, 0.48f, 1.15f), new Vector3(0.05f, 0.03f, 0.05f), Iron);
            room.Part(PrimitiveType.Sphere, new Vector3(0.62f, 0.52f, 1.15f), new Vector3(0.1f, 0.1f, 0.1f), Brass);
        }

        /// <summary>Charts of the surrounding waters pinned on the back wall, above a shelf with a ship model.</summary>
        private static void BuildWallCharts(BoatshipsRoomBuilder room)
        {
            float wall = room.HalfDepth - 0.03f;
            for (int i = -1; i <= 1; i++)
            {
                room.Part(PrimitiveType.Cube, new Vector3(i * 0.75f, 0.95f, wall), new Vector3(0.6f, 0.42f, 0.01f), Paper);
                room.Part(PrimitiveType.Cube, new Vector3(i * 0.75f + 0.05f, 0.93f, wall - 0.006f), new Vector3(0.36f, 0.26f, 0.005f), ChartSea);
            }
            float shelfX = room.HalfWidth - 0.6f;
            room.Part(PrimitiveType.Cube, new Vector3(shelfX, 0.7f, room.HalfDepth - 0.1f), new Vector3(0.7f, 0.03f, 0.18f), DarkWood);
            room.Part(PrimitiveType.Cube, new Vector3(shelfX, 0.75f, room.HalfDepth - 0.1f), new Vector3(0.32f, 0.07f, 0.08f), DeskWood);
            room.Part(PrimitiveType.Cylinder, new Vector3(shelfX, 0.88f, room.HalfDepth - 0.1f), new Vector3(0.015f, 0.12f, 0.015f), DarkWood);
            room.Part(PrimitiveType.Cube, new Vector3(shelfX, 0.9f, room.HalfDepth - 0.1f), new Vector3(0.005f, 0.14f, 0.12f), Paper);
        }

        /// <summary>Where the clerk books passages: a broad table with an open chart, dividers and a candle.</summary>
        private static void BuildChartTable(BoatshipsRoomBuilder room)
        {
            Vector2 at = ChartTable;
            room.Part(PrimitiveType.Cube, new Vector3(at.x, 0.22f, at.y), new Vector3(1f, 0.44f, 0.7f), DeskWood, true);
            room.Part(PrimitiveType.Cube, new Vector3(at.x, 0.445f, at.y), Quaternion.Euler(0f, -6f, 0f), new Vector3(0.8f, 0.005f, 0.55f), Paper);
            room.Part(PrimitiveType.Cube, new Vector3(at.x + 0.05f, 0.45f, at.y), Quaternion.Euler(0f, -6f, 0f), new Vector3(0.55f, 0.004f, 0.36f), ChartSea);
            room.Part(PrimitiveType.Cube, new Vector3(at.x + 0.25f, 0.455f, at.y - 0.1f), Quaternion.Euler(0f, 40f, 0f), new Vector3(0.01f, 0.01f, 0.2f), Brass);
            room.Part(PrimitiveType.Cylinder, new Vector3(at.x - 0.38f, 0.5f, at.y + 0.22f), new Vector3(0.04f, 0.05f, 0.04f), Paper);
        }

        /// <summary>The lock-up's barred door in the right wall, where prisoners are handed over.</summary>
        private static void BuildLockUp(BoatshipsRoomBuilder room)
        {
            float wall = room.HalfWidth - 0.04f;
            float doorZ = GuardPost.y + 0.55f;
            room.Part(PrimitiveType.Cube, new Vector3(wall, 0.48f, doorZ), new Vector3(0.04f, 0.96f, 0.6f), DarkWood);
            for (int i = 0; i < 6; i++)
                room.Part(PrimitiveType.Cube, new Vector3(wall - 0.03f, 0.48f, doorZ - 0.25f + i * 0.1f), new Vector3(0.02f, 0.9f, 0.02f), Iron);
            room.Part(PrimitiveType.Cube, new Vector3(wall - 0.03f, 0.62f, doorZ), new Vector3(0.02f, 0.02f, 0.58f), Iron);
            room.Part(PrimitiveType.Cylinder, new Vector3(wall - 0.06f, 0.5f, doorZ - 0.38f), new Vector3(0.03f, 0.03f, 0.03f), Brass);
        }
    }
}

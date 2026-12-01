using UnityEngine;

namespace Boatships
{
    /// <summary>Lays out a shipwright's shed: a hull in frame on the stocks down the middle, the shipwright at a
    /// drafting table on the left, a prize agent at a desk on the right, a workbench and a stack of timber. The agent
    /// is optional (only a captain with a ship has prizes to deal in).</summary>
    public static class BoatshipsShipwrightInterior
    {
        private static readonly Vector3 Size = new Vector3(6f, 1.7f, 5f);
        private static readonly Vector2 DraftingTable = new Vector2(-2f, -0.6f);
        private static readonly Vector2 AgentDesk = new Vector2(2f, -0.6f);
        private const int Frames = 9;

        private static readonly Color Sawdust = new Color(0.62f, 0.52f, 0.37f);
        private static readonly Color PlankWalls = new Color(0.5f, 0.36f, 0.22f);
        private static readonly Color DarkWood = new Color(0.28f, 0.19f, 0.11f);
        private static readonly Color FreshTimber = new Color(0.78f, 0.62f, 0.4f);
        private static readonly Color Paper = new Color(0.9f, 0.86f, 0.74f);
        private static readonly Color Iron = new Color(0.32f, 0.32f, 0.34f);

        public static InteriorLayout Build(Transform root, int seed, InteriorPerson shipwright, InteriorPerson agent)
        {
            var room = new BoatshipsRoomBuilder(root, seed, Size);
            room.Shell(Sawdust, PlankWalls, DarkWood);
            room.Lamp(new Vector3(0f, room.Height - 0.25f, 0.3f), new Color(1f, 0.85f, 0.62f), 6.5f, 1.7f);
            BuildHullOnStocks(room);
            BuildWorkshop(room);
            BuildDesk(room, DraftingTable, true);
            BuildDesk(room, AgentDesk, false);

            room.Person(shipwright, new Vector3(DraftingTable.x, 0f, DraftingTable.y + 0.5f), new Vector3(DraftingTable.x, 0f, DraftingTable.y - 0.35f));
            room.Person(agent, new Vector3(AgentDesk.x, 0f, AgentDesk.y + 0.5f), new Vector3(AgentDesk.x, 0f, AgentDesk.y - 0.35f));
            return room.Finish();
        }

        /// <summary>A keel on three stocks with its frames rising in pairs, fenced by the cradle's rails so the player
        /// walks around her rather than through.</summary>
        private static void BuildHullOnStocks(BoatshipsRoomBuilder room)
        {
            const float length = 2.6f, keelZ = 0.5f;
            room.Part(PrimitiveType.Cube, new Vector3(0f, 0.22f, keelZ), new Vector3(0.12f, 0.1f, length), DarkWood);
            for (int i = -1; i <= 1; i++)
                room.Part(PrimitiveType.Cube, new Vector3(0f, 0.08f, keelZ + i * 1f), new Vector3(0.5f, 0.16f, 0.2f), DarkWood);
            for (int side = -1; side <= 1; side += 2)
                room.Part(PrimitiveType.Cube, new Vector3(side * 0.5f, 0.2f, keelZ), new Vector3(0.06f, 0.4f, length + 0.2f), FreshTimber, true);
            for (int i = 0; i < Frames; i++)
            {
                float along = (i + 0.5f) / Frames;
                float beam = 0.12f + 0.3f * Mathf.Sin(along * Mathf.PI);
                float z = keelZ - length * 0.5f + along * length;
                for (int side = -1; side <= 1; side += 2)
                    room.Part(PrimitiveType.Cube, new Vector3(side * beam * 0.5f, 0.5f, z), Quaternion.Euler(0f, 0f, -side * 25f),
                        new Vector3(0.04f, 0.6f, 0.05f), FreshTimber);
            }
        }

        private static void BuildWorkshop(BoatshipsRoomBuilder room)
        {
            float left = -room.HalfWidth + 0.3f, right = room.HalfWidth - 0.4f, back = room.HalfDepth - 0.7f;
            room.Part(PrimitiveType.Cube, new Vector3(left, 0.34f, back), new Vector3(0.5f, 0.05f, 1.2f), DarkWood, true);
            for (int i = -1; i <= 1; i += 2)
                room.Part(PrimitiveType.Cube, new Vector3(left, 0.16f, back + i * 0.5f), new Vector3(0.4f, 0.32f, 0.06f), DarkWood);
            room.Part(PrimitiveType.Cube, new Vector3(left + 0.05f, 0.39f, back - 0.2f), new Vector3(0.05f, 0.04f, 0.25f), Iron);
            room.Part(PrimitiveType.Cylinder, new Vector3(left - 0.05f, 0.39f, back + 0.25f), new Vector3(0.06f, 0.03f, 0.06f), Iron);
            for (int i = 0; i < 6; i++)
            {
                float jitter = (float)(room.Random.NextDouble() - 0.5) * 0.06f;
                room.Part(PrimitiveType.Cube, new Vector3(right + jitter, 0.03f + i * 0.06f, back), new Vector3(0.5f, 0.05f, 1.4f), FreshTimber, i == 5);
            }
        }

        /// <summary>A table to talk across: drawings for the shipwright, a ledger and an inkpot for the agent.</summary>
        private static void BuildDesk(BoatshipsRoomBuilder room, Vector2 at, bool drawings)
        {
            room.Part(PrimitiveType.Cube, new Vector3(at.x, 0.22f, at.y), new Vector3(0.8f, 0.44f, 0.5f), DarkWood, true);
            if (drawings)
                room.Part(PrimitiveType.Cube, new Vector3(at.x, 0.445f, at.y), Quaternion.Euler(0f, 8f, 0f), new Vector3(0.5f, 0.005f, 0.34f), Paper);
            else
            {
                room.Part(PrimitiveType.Cube, new Vector3(at.x - 0.1f, 0.46f, at.y), new Vector3(0.24f, 0.04f, 0.18f), new Color(0.45f, 0.15f, 0.12f));
                room.Part(PrimitiveType.Cylinder, new Vector3(at.x + 0.22f, 0.47f, at.y + 0.05f), new Vector3(0.05f, 0.03f, 0.05f), Iron);
            }
        }
    }
}

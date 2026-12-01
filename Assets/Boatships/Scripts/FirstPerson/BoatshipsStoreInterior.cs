using UnityEngine;

namespace Boatships
{
    /// <summary>Lays out a harbour store: the shopkeeper behind a counter of ship's supplies at the back, a merchant's
    /// stall of trade goods on the left and an armourer's stall and weapon rack on the right. Each keeper is optional;
    /// an empty stall is left unattended.</summary>
    public static class BoatshipsStoreInterior
    {
        private static readonly Vector3 Size = new Vector3(5f, 1.4f, 4f);
        private static readonly Vector2 MerchantStall = new Vector2(-1.6f, -0.2f);
        private static readonly Vector2 ArmourerStall = new Vector2(1.6f, -0.2f);

        private static readonly Color Flagstones = new Color(0.5f, 0.47f, 0.42f);
        private static readonly Color Whitewash = new Color(0.86f, 0.82f, 0.72f);
        private static readonly Color DarkWood = new Color(0.3f, 0.2f, 0.12f);
        private static readonly Color CounterWood = new Color(0.5f, 0.34f, 0.2f);
        private static readonly Color Planks = new Color(0.62f, 0.46f, 0.28f);
        private static readonly Color Iron = new Color(0.32f, 0.32f, 0.34f);
        private static readonly Color Steel = new Color(0.78f, 0.8f, 0.84f);
        private static readonly Color Sacking = new Color(0.72f, 0.62f, 0.44f);
        private static readonly Color[] Cloth = { new Color(0.62f, 0.18f, 0.16f), new Color(0.2f, 0.35f, 0.6f), new Color(0.85f, 0.72f, 0.3f) };

        public static InteriorLayout Build(Transform root, int seed, InteriorPerson shopkeeper, InteriorPerson merchant, InteriorPerson armourer)
        {
            var room = new BoatshipsRoomBuilder(root, seed, Size);
            room.Shell(Flagstones, Whitewash, DarkWood);
            room.Lamp(new Vector3(0f, room.Height - 0.25f, 0f), new Color(1f, 0.85f, 0.65f), 5.5f, 1.7f);
            BuildCounter(room);
            BuildMerchantStall(room);
            BuildArmourerStall(room);

            room.Person(shopkeeper, new Vector3(0f, 0f, 1.6f), new Vector3(0f, 0f, 0.95f));
            room.Person(merchant, new Vector3(MerchantStall.x, 0f, MerchantStall.y + 0.5f), new Vector3(MerchantStall.x, 0f, MerchantStall.y - 0.35f));
            room.Person(armourer, new Vector3(ArmourerStall.x, 0f, ArmourerStall.y + 0.5f), new Vector3(ArmourerStall.x, 0f, ArmourerStall.y - 0.35f));
            return room.Finish();
        }

        /// <summary>The supplies the shopkeeper sells, on show behind the counter: planks, iron, sacks of rations and a cannon.</summary>
        private static void BuildCounter(BoatshipsRoomBuilder room)
        {
            float back = room.HalfDepth - 0.12f;
            room.Part(PrimitiveType.Cube, new Vector3(0f, 0.22f, 1.2f), new Vector3(2.6f, 0.44f, 0.3f), CounterWood, true);
            room.Part(PrimitiveType.Cube, new Vector3(0f, 0.455f, 1.2f), new Vector3(2.7f, 0.03f, 0.36f), DarkWood);
            room.Part(PrimitiveType.Cube, new Vector3(0f, 0.8f, back), new Vector3(2.4f, 0.03f, 0.2f), DarkWood);
            for (int i = 0; i < 4; i++)
                room.Part(PrimitiveType.Sphere, new Vector3(-0.9f + i * 0.22f, 0.9f, back), new Vector3(0.2f, 0.17f, 0.16f), Sacking);
            for (int i = 0; i < 5; i++)
                room.Part(PrimitiveType.Cube, new Vector3(0.45f + i * 0.13f, 0.84f, back), new Vector3(0.1f, 0.05f, 0.16f), Iron);
            for (int i = 0; i < 4; i++)
                room.Part(PrimitiveType.Cube, new Vector3(-1.9f, 0.04f + i * 0.06f, 1.55f), new Vector3(0.25f, 0.05f, 0.7f), Planks, i == 3);
            room.Part(PrimitiveType.Cylinder, new Vector3(1.5f, 0.1f, 1.65f), Quaternion.Euler(0f, 90f, 90f), new Vector3(0.14f, 0.32f, 0.14f), Iron);
            room.Part(PrimitiveType.Cube, new Vector3(1.95f, 0.18f, 1.55f), new Vector3(0.36f, 0.36f, 0.36f), Planks, true);
        }

        /// <summary>Bolts of cloth, crates and a jar of spice on the merchant's table.</summary>
        private static void BuildMerchantStall(BoatshipsRoomBuilder room)
        {
            Vector2 at = MerchantStall;
            room.Part(PrimitiveType.Cube, new Vector3(at.x, 0.22f, at.y), new Vector3(0.9f, 0.44f, 0.5f), CounterWood, true);
            for (int i = 0; i < 3; i++)
                room.Part(PrimitiveType.Cylinder, new Vector3(at.x - 0.28f + i * 0.14f, 0.5f, at.y), Quaternion.Euler(90f, 0f, 0f),
                    new Vector3(0.1f, 0.18f, 0.1f), Cloth[room.Random.Next(Cloth.Length)]);
            room.Part(PrimitiveType.Cube, new Vector3(at.x + 0.25f, 0.52f, at.y + 0.05f), new Vector3(0.18f, 0.14f, 0.18f), Planks);
            room.Part(PrimitiveType.Cylinder, new Vector3(at.x + 0.25f, 0.65f, at.y + 0.05f), new Vector3(0.07f, 0.05f, 0.07f), Cloth[2]);
            room.Part(PrimitiveType.Cube, new Vector3(-room.HalfWidth + 0.25f, 0.2f, at.y + 0.6f), new Vector3(0.4f, 0.4f, 0.4f), Planks, true);
        }

        /// <summary>Cutlasses and a helmet on the armourer's table, more blades racked on the wall behind.</summary>
        private static void BuildArmourerStall(BoatshipsRoomBuilder room)
        {
            Vector2 at = ArmourerStall;
            room.Part(PrimitiveType.Cube, new Vector3(at.x, 0.22f, at.y), new Vector3(0.9f, 0.44f, 0.5f), CounterWood, true);
            for (int i = 0; i < 2; i++)
                room.Part(PrimitiveType.Cube, new Vector3(at.x - 0.2f + i * 0.14f, 0.455f, at.y), Quaternion.Euler(0f, 15f, 0f),
                    new Vector3(0.03f, 0.01f, 0.36f), Steel);
            room.Part(PrimitiveType.Sphere, new Vector3(at.x + 0.25f, 0.5f, at.y), new Vector3(0.16f, 0.1f, 0.16f), Iron);
            float wall = room.HalfWidth - 0.06f;
            room.Part(PrimitiveType.Cube, new Vector3(wall, 0.75f, at.y + 0.6f), new Vector3(0.04f, 0.06f, 0.9f), DarkWood);
            for (int i = 0; i < 5; i++)
                room.Part(PrimitiveType.Cube, new Vector3(wall - 0.03f, 0.55f, at.y + 0.25f + i * 0.17f), new Vector3(0.01f, 0.42f, 0.03f), Steel);
        }
    }
}

using UnityEngine;

namespace Boatships
{
    /// <summary>Shared pieces of a building interior: the room's shell (floor, walls, ceiling, beams and the door in
    /// at −z), furniture parts, lamps and the people in it. Positions are in room space: the floor centre is the
    /// origin and the entrance is at −z. Uses shared primitive meshes and shared per-colour materials only.</summary>
    public sealed class BoatshipsRoomBuilder
    {
        private const float WallThickness = 0.1f;
        private const float TalkRadius = 0.6f;
        private const float DoorWidth = 0.5f;
        private const float DoorHeight = 0.9f;

        private readonly Transform root;
        private readonly float halfWidth, halfDepth, height;

        /// <summary>Seeded by the port, so a building keeps its look between visits.</summary>
        public System.Random Random { get; }
        public InteriorLayout Layout { get; } = new InteriorLayout();

        public BoatshipsRoomBuilder(Transform root, int seed, Vector3 size)
        {
            this.root = root;
            halfWidth = size.x * 0.5f; halfDepth = size.z * 0.5f; height = size.y;
            Random = new System.Random(seed);
            Layout.Spawn = root.TransformPoint(new Vector3(0f, 0.05f, -halfDepth + 0.75f));
            Layout.Facing = root.eulerAngles.y;
        }

        public float HalfWidth => halfWidth;
        public float HalfDepth => halfDepth;
        public float Height => height;

        /// <summary>Floor, ceiling, four solid walls, ceiling beams and the door the player came in by.</summary>
        public void Shell(Color floor, Color walls, Color timber)
        {
            float width = halfWidth * 2f, depth = halfDepth * 2f, outer = width + WallThickness * 2f;
            Part(PrimitiveType.Cube, new Vector3(0f, -0.05f, 0f), new Vector3(width, 0.1f, depth), floor, true);
            Part(PrimitiveType.Cube, new Vector3(0f, height + 0.05f, 0f), new Vector3(outer, 0.1f, depth + WallThickness * 2f), timber, true);
            Part(PrimitiveType.Cube, new Vector3(0f, height * 0.5f, halfDepth + WallThickness * 0.5f), new Vector3(outer, height, WallThickness), walls, true);
            Part(PrimitiveType.Cube, new Vector3(0f, height * 0.5f, -halfDepth - WallThickness * 0.5f), new Vector3(outer, height, WallThickness), walls, true);
            Part(PrimitiveType.Cube, new Vector3(-halfWidth - WallThickness * 0.5f, height * 0.5f, 0f), new Vector3(WallThickness, height, depth), walls, true);
            Part(PrimitiveType.Cube, new Vector3(halfWidth + WallThickness * 0.5f, height * 0.5f, 0f), new Vector3(WallThickness, height, depth), walls, true);
            for (float z = -halfDepth + 0.8f; z < halfDepth - 0.4f; z += 1.2f)
                Part(PrimitiveType.Cube, new Vector3(0f, height - 0.04f, z), new Vector3(width, 0.07f, 0.08f), timber);
            Part(PrimitiveType.Cube, new Vector3(0f, DoorHeight * 0.5f, -halfDepth + 0.02f), new Vector3(DoorWidth, DoorHeight, 0.04f), timber);
        }

        public void Part(PrimitiveType type, Vector3 position, Vector3 scale, Color color, bool solid = false) =>
            Part(type, position, Quaternion.identity, scale, color, solid);

        public void Part(PrimitiveType type, Vector3 position, Quaternion rotation, Vector3 scale, Color color, bool solid = false)
        {
            GameObject part = BoatshipsPrimitives.Create(type, solid);
            part.transform.SetParent(root, false);
            part.transform.localPosition = position;
            part.transform.localRotation = rotation;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = BoatshipsHumanoid.MaterialFor(color);
        }

        public void Lamp(Vector3 position, Color color, float range, float intensity)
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

        /// <summary>Stands a person at <paramref name="position"/> facing the door. If they have something to say, the
        /// player talks to them from within reach of <paramref name="talkAt"/> (in front of their counter or table).</summary>
        public void Person(InteriorPerson person, Vector3 position, Vector3 talkAt)
        {
            if (person == null) return;
            Transform spot = new GameObject("Person").transform;
            spot.SetParent(root, false);
            spot.localPosition = position;
            spot.localRotation = Quaternion.Euler(0f, 180f, 0f);
            BoatshipsHumanoid.Build(spot, person.Shirt, BoatshipsFirstPerson.HumanHeight, false, Random.Next(), person.Hat);
            if (person.Use == null) return;
            Vector3 at = root.TransformPoint(talkAt);
            Layout.Interactables.Add(new FpsInteractable
            {
                Position = () => at, Prompt = person.Prompt, Radius = TalkRadius, Use = person.Use, Available = person.Available
            });
        }

        /// <summary>Adds the way out (by the door) last and returns the finished layout.</summary>
        public InteriorLayout Finish()
        {
            Vector3 door = root.TransformPoint(new Vector3(0f, 0f, -halfDepth + 0.3f));
            Layout.Exit = new FpsInteractable { Position = () => door, Prompt = "Step outside", Radius = 0.5f };
            Layout.Interactables.Add(Layout.Exit);
            return Layout;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>The dry dock the flagship is shown in: a stone graving dock pumped dry behind its timber gate, the ship's
    /// stand-in on keel blocks with shores and a painters' scaffold sized to her hull, shipwrights at work around her,
    /// and a quay with a shed, a crane, a capstan, timber, barrels and lanterns, a harbour town and hills beyond.
    /// Built from shared primitives and merged by <see cref="BoatshipsMeshBatcher"/>; stage space has the dock floor's
    /// centre at the origin, the dock head at +z and the gate and the sea at -z.</summary>
    public sealed class BoatshipsDryDockStage : MonoBehaviour
    {
        public const float FloorY = 0f, QuayY = 1.6f, WaterY = 1.15f, KeelTop = 0.3f;
        public const float PitHalfWidth = 2.7f, StepWidth = 0.5f, HeadZ = 5.4f, GateZ = -6f;
        public const float ShipZ = -0.3f;
        private const int Steps = 3;
        private const float TopHalfWidth = PitHalfWidth + Steps * StepWidth;
        private const float HeadTopZ = HeadZ + Steps * StepWidth;
        private const float StepHeight = QuayY / Steps;

        private static readonly Color Stone = new Color(0.56f, 0.53f, 0.48f);
        private static readonly Color StoneDark = new Color(0.43f, 0.41f, 0.38f);
        private static readonly Color StoneWet = new Color(0.33f, 0.32f, 0.31f);
        private static readonly Color Coping = new Color(0.68f, 0.64f, 0.57f);
        private static readonly Color Oak = new Color(0.42f, 0.28f, 0.16f);
        private static readonly Color OakDark = new Color(0.28f, 0.18f, 0.1f);
        private static readonly Color Pine = new Color(0.66f, 0.5f, 0.31f);
        private static readonly Color IronDark = new Color(0.2f, 0.2f, 0.22f);
        private static readonly Color Rope = new Color(0.6f, 0.48f, 0.3f);
        private static readonly Color Grass = new Color(0.37f, 0.44f, 0.27f);
        private static readonly Color Tile = new Color(0.55f, 0.24f, 0.16f);
        private static readonly Color Slate = new Color(0.3f, 0.31f, 0.35f);

        private readonly List<Light> lamps = new List<Light>();
        private readonly List<float> lampLevels = new List<float>();
        private Transform fitted;
        private Transform cradle;
        private Transform capstanBars;
        private Material water;
        private HullDefinition fittedFor;

        /// <summary>Where the ship's own (hull) space is placed in the dock.</summary>
        public Transform Cradle => cradle;

        /// <summary>A box round the whole dock for culling the ship drawn in it.</summary>
        public Bounds CullBounds => new Bounds(transform.TransformPoint(new Vector3(0f, 3f, ShipZ)), new Vector3(36f, 30f, 36f));

        /// <summary>Builds the dock with its floor centre at <paramref name="origin"/>.</summary>
        public static BoatshipsDryDockStage Build(Transform parent, Vector3 origin)
        {
            var root = new GameObject("Boatships Dry Dock");
            root.transform.SetParent(parent, false);
            root.transform.position = origin;
            BoatshipsDryDockStage stage = root.AddComponent<BoatshipsDryDockStage>();
            stage.BuildScenery();
            return stage;
        }

        /// <summary>Sets the ship on her blocks and sizes the shores, scaffold and the men working on her hull to her.
        /// <paramref name="shipBounds"/> is her extent in her own space (with masts and rudder).</summary>
        public void FitShip(HullDefinition hull, Bounds shipBounds)
        {
            if (hull == null) return;
            float halfHeight = hull.Height * hull.BlockSize * 0.5f;
            // Rest the keel on the blocks, but never let a deep rudder dig into the floor.
            float lift = Mathf.Max(KeelTop + halfHeight, FloorY + 0.03f - shipBounds.min.y);
            cradle.localPosition = new Vector3(0f, lift, ShipZ);
            if (fittedFor == hull && fitted != null) return;
            fittedFor = hull;
            if (fitted != null) Destroy(fitted.gameObject);
            fitted = new GameObject("Fitted To Ship").transform;
            fitted.SetParent(transform, false);
            BuildFitted(hull.Width * hull.BlockSize * 0.5f, hull.Length * hull.BlockSize * 0.5f, lift - halfHeight, lift + halfHeight);
        }

        /// <summary>Moves a camera position out of the stone: above the dock floor inside the pit, above the quay
        /// beyond it, and over the gate rather than through it.</summary>
        public Vector3 KeepClear(Vector3 world)
        {
            Vector3 p = transform.InverseTransformPoint(world);
            float side = Mathf.InverseLerp(PitHalfWidth - 0.3f, TopHalfWidth + 0.3f, Mathf.Abs(p.x));
            float head = Mathf.InverseLerp(HeadZ - 0.3f, HeadTopZ + 0.3f, p.z);
            float lowest = Mathf.Lerp(FloorY + 0.3f, QuayY + 0.4f, Mathf.Max(side, head));
            if (p.z < GateZ + 0.4f) lowest = Mathf.Max(lowest, QuayY + 0.35f);
            if (p.y < lowest) p.y = lowest;
            return transform.TransformPoint(p);
        }

        private void Update()
        {
            float time = Time.time;
            for (int i = 0; i < lamps.Count; i++)
                if (lamps[i] != null) lamps[i].intensity = lampLevels[i] * (0.86f + 0.14f * Mathf.PerlinNoise(time * 2.7f, i * 3.1f));
        }

        private void OnDestroy()
        {
            if (water != null) Destroy(water);
        }

        // ───────────────────────────── Scenery ─────────────────────────────

        private void BuildScenery()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            water = new Material(lit != null ? lit : Shader.Find("Standard")) { name = "Dry Dock Water", color = new Color(0.12f, 0.29f, 0.35f) };
            if (water.HasProperty("_Smoothness")) water.SetFloat("_Smoothness", 0.88f);

            cradle = new GameObject("Ship Stand-In").transform;
            cradle.SetParent(transform, false);
            cradle.localPosition = new Vector3(0f, KeelTop + 0.5f, ShipZ);

            Transform scenery = new GameObject("Scenery").transform;
            scenery.SetParent(transform, false);
            BuildDock(scenery);
            BuildGate(scenery);
            BuildQuay(scenery);
            BuildYard(scenery);
            BuildHarbour(scenery);
            Transform capstan = BuildCapstan(scenery, new Vector3(-2.9f, QuayY, HeadTopZ + 1.7f));
            BoatshipsMeshBatcher.Combine(scenery, new[] { capstan });

            Transform crew = new GameObject("Shipwrights").transform;
            crew.SetParent(transform, false);
            BoatshipsDockWorker.Spawn(crew, DockWorkerJob.Saw, new Vector3(-TopHalfWidth - 1.7f, QuayY, ShipZ + 1.1f), 0f,
                new Color(0.62f, 0.33f, 0.2f), HumanoidHat.Bandana, 11);
            BoatshipsDockWorker.Spawn(crew, DockWorkerJob.Carry, new Vector3(TopHalfWidth + 0.9f, QuayY, -4f), 0f,
                new Color(0.78f, 0.73f, 0.6f), HumanoidHat.None, 23, new[]
                {
                    new Vector3(TopHalfWidth + 0.9f, QuayY, 6.4f), new Vector3(TopHalfWidth + 2.7f, QuayY, 6.4f),
                    new Vector3(TopHalfWidth + 2.7f, QuayY, -4.2f), new Vector3(TopHalfWidth + 0.9f, QuayY, -4.2f)
                });
            BoatshipsDockWorker.Spawn(crew, DockWorkerJob.Foreman, new Vector3(1.1f, QuayY, HeadTopZ + 0.55f), 192f,
                new Color(0.17f, 0.22f, 0.37f), HumanoidHat.Tricorn, 37);
            BoatshipsDockWorker.Spawn(crew, DockWorkerJob.Capstan, new Vector3(-2.9f, QuayY, HeadTopZ + 1.7f + 0.62f), 90f,
                new Color(0.36f, 0.45f, 0.32f), HumanoidHat.StrawHat, 41, null, capstanBars);
        }

        private void BuildDock(Transform root)
        {
            float length = HeadZ - GateZ;
            float middle = (HeadZ + GateZ) * 0.5f;
            Box(root, new Vector3(0f, -0.15f, middle), new Vector3(PitHalfWidth * 2f, 0.3f, length), StoneWet);
            // Flagstone joints, side gutters and a few puddles left by the pumps.
            for (float z = GateZ + 1.2f; z < HeadZ; z += 1.4f)
                Box(root, new Vector3(0f, 0.003f, z), new Vector3(PitHalfWidth * 2f, 0.006f, 0.035f), StoneDark);
            for (int side = -1; side <= 1; side += 2)
                Box(root, new Vector3(side * (PitHalfWidth - 0.14f), 0.004f, middle), new Vector3(0.16f, 0.008f, length), Shade(OakDark, 0.7f));
            Puddle(root, new Vector3(-1.6f, 0.005f, -3.4f), new Vector3(0.9f, 0.004f, 0.6f));
            Puddle(root, new Vector3(1.9f, 0.005f, 2.6f), new Vector3(0.7f, 0.004f, 1.1f));
            Puddle(root, new Vector3(-0.2f, 0.005f, -5.3f), new Vector3(1.4f, 0.004f, 0.5f));

            // Stepped stone altars down both sides and round the dock head.
            for (int i = 0; i < Steps; i++)
            {
                float inner = PitHalfWidth + i * StepWidth;
                float top = (i + 1) * StepHeight;
                Color stone = i % 2 == 0 ? Stone : Shade(Stone, 0.94f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float width = TopHalfWidth - inner;
                    Box(root, new Vector3(side * (inner + width * 0.5f), top * 0.5f, (GateZ + HeadTopZ) * 0.5f),
                        new Vector3(width, top, HeadTopZ - GateZ), stone);
                    Box(root, new Vector3(side * (inner + 0.05f), top + 0.012f, (GateZ + HeadTopZ) * 0.5f),
                        new Vector3(0.1f, 0.024f, HeadTopZ - GateZ), Coping);
                }
                float depth = HeadTopZ - (HeadZ + i * StepWidth);
                Box(root, new Vector3(0f, top * 0.5f, HeadZ + i * StepWidth + depth * 0.5f), new Vector3(TopHalfWidth * 2f, top, depth), stone);
                Box(root, new Vector3(0f, top + 0.012f, HeadZ + i * StepWidth + 0.05f), new Vector3(inner * 2f, 0.024f, 0.1f), Coping);
            }
            // Ladders down the altars at the dock head.
            for (int side = -1; side <= 1; side += 2)
                Ladder(root, new Vector3(side * (PitHalfWidth - 0.45f), 0f, HeadZ - 0.42f), QuayY + 0.5f, 18f);
        }

        private void BuildGate(Transform root)
        {
            float height = QuayY - 0.08f;
            Box(root, new Vector3(0f, height * 0.5f - 0.15f, GateZ - 0.2f), new Vector3(TopHalfWidth * 2f, height + 0.3f, 0.4f), OakDark);
            for (float x = -TopHalfWidth + 0.18f; x < TopHalfWidth; x += 0.36f)
                Box(root, new Vector3(x, height * 0.5f, GateZ + 0.01f), new Vector3(0.3f, height, 0.04f),
                    Mathf.Repeat(x * 1.7f, 1f) < 0.5f ? Oak : Shade(Oak, 0.88f));
            for (int band = 0; band < 2; band++)
                Box(root, new Vector3(0f, 0.45f + band * 0.6f, GateZ + 0.04f), new Vector3(TopHalfWidth * 2f, 0.07f, 0.04f), IronDark);
            // Walkway and rope rail along the top of the gate.
            Box(root, new Vector3(0f, height + 0.03f, GateZ - 0.2f), new Vector3(TopHalfWidth * 2f + 0.6f, 0.06f, 0.7f), Pine);
            for (float x = -TopHalfWidth; x <= TopHalfWidth + 0.01f; x += TopHalfWidth / 3f)
                Box(root, new Vector3(x, height + 0.3f, GateZ + 0.08f), new Vector3(0.05f, 0.5f, 0.05f), OakDark);
            Cylinder(root, new Vector3(0f, height + 0.5f, GateZ + 0.08f), new Vector3(0.025f, TopHalfWidth, 0.025f), Rope,
                Quaternion.Euler(0f, 0f, 90f));
            // Sluice wheel the dockmaster opens to flood the dock.
            Transform wheel = new GameObject("Sluice Wheel").transform;
            wheel.SetParent(root, false);
            wheel.localPosition = new Vector3(TopHalfWidth - 0.6f, height + 0.5f, GateZ - 0.1f);
            Cylinder(wheel, Vector3.zero, new Vector3(0.36f, 0.02f, 0.36f), IronDark, Quaternion.Euler(90f, 0f, 0f));
            Box(wheel, Vector3.zero, new Vector3(0.38f, 0.03f, 0.03f), IronDark);
            Box(wheel, Vector3.zero, new Vector3(0.03f, 0.38f, 0.03f), IronDark);
            Box(root, new Vector3(TopHalfWidth - 0.6f, height + 0.25f, GateZ - 0.1f), new Vector3(0.06f, 0.5f, 0.06f), IronDark);
        }

        private void BuildQuay(Transform root)
        {
            const float far = 18f, edge = 14f, pier = GateZ - 9f;
            float bottom = -1.2f, height = QuayY - bottom;
            Box(root, new Vector3(-(edge + TopHalfWidth) * 0.5f, bottom + height * 0.5f, (pier + far) * 0.5f),
                new Vector3(edge - TopHalfWidth, height, far - pier), Stone);
            Box(root, new Vector3((edge + TopHalfWidth) * 0.5f, bottom + height * 0.5f, (pier + far) * 0.5f),
                new Vector3(edge - TopHalfWidth, height, far - pier), Stone);
            Box(root, new Vector3(0f, bottom + height * 0.5f, (HeadTopZ + far) * 0.5f), new Vector3(TopHalfWidth * 2f, height, far - HeadTopZ), Stone);
            // Coping round the pit and down the pier arms.
            for (int side = -1; side <= 1; side += 2)
            {
                Box(root, new Vector3(side * (TopHalfWidth + 0.12f), QuayY + 0.03f, (pier + HeadTopZ) * 0.5f),
                    new Vector3(0.24f, 0.06f, HeadTopZ - pier), Coping);
                Box(root, new Vector3(side * (edge - 0.12f), QuayY + 0.03f, (pier + 0f) * 0.5f), new Vector3(0.24f, 0.06f, -pier), Coping);
                for (float z = pier + 1.2f; z < GateZ - 0.6f; z += 2.6f)
                    Cylinder(root, new Vector3(side * (TopHalfWidth + 0.45f), QuayY + 0.16f, z), new Vector3(0.22f, 0.16f, 0.22f), IronDark);
            }
            Box(root, new Vector3(0f, QuayY + 0.03f, HeadTopZ + 0.12f), new Vector3(TopHalfWidth * 2f + 0.48f, 0.06f, 0.24f), Coping);
            Box(root, new Vector3(0f, QuayY + 0.03f, pier + 0.12f), new Vector3(edge * 2f, 0.06f, 0.24f), Coping);
            // Paving joints.
            for (float z = pier + 1.5f; z < far; z += 1.5f)
                for (int side = -1; side <= 1; side += 2)
                    Box(root, new Vector3(side * (edge + TopHalfWidth) * 0.5f, QuayY + 0.002f, z), new Vector3(edge - TopHalfWidth, 0.004f, 0.03f), StoneDark);

            // The harbour beyond the gate, the land behind the quay and the sea wall between.
            // The sea runs out to the camera's far plane, so its edge lies on the horizon and nothing floats above it.
            Box(root, new Vector3(0f, WaterY - 0.5f, GateZ - 400f), new Vector3(1200f, 1f, 800f), water);
            Box(root, new Vector3(-(edge + 120f) * 0.5f, QuayY - 0.55f, 60f), new Vector3(120f - edge, 1f, 132f), Grass);
            Box(root, new Vector3((edge + 120f) * 0.5f, QuayY - 0.55f, 60f), new Vector3(120f - edge, 1f, 132f), Grass);
            Box(root, new Vector3(0f, QuayY - 0.55f, (far + 126f) * 0.5f), new Vector3(edge * 2f, 1f, 126f - far), Grass);
            for (int side = -1; side <= 1; side += 2)
                Box(root, new Vector3(side * (edge + 120f) * 0.5f, (WaterY + QuayY) * 0.5f - 0.4f, -6.1f),
                    new Vector3(120f - edge, QuayY - WaterY + 0.8f, 0.4f), StoneDark);
        }

        private void BuildYard(Transform root)
        {
            // Open-fronted shipwright's shed behind the dock head.
            Vector3 shed = new Vector3(0.6f, QuayY, HeadTopZ + 4.6f);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    Box(root, shed + new Vector3(x * 3.3f, 1.25f, z * 1.4f), new Vector3(0.16f, 2.5f, 0.16f), OakDark);
            Box(root, shed + new Vector3(0f, 1.25f, 1.55f), new Vector3(6.8f, 2.5f, 0.12f), Shade(Pine, 0.92f));
            Box(root, shed + new Vector3(0f, 2.55f, 0f), new Vector3(6.9f, 0.14f, 3.2f), OakDark);
            for (int side = -1; side <= 1; side += 2)
                Box(root, shed + new Vector3(0f, 3.05f, side * 0.86f), new Vector3(7.4f, 0.1f, 2.1f), Tile,
                    Quaternion.Euler(side * 28f, 0f, 0f));
            Box(root, shed + new Vector3(0f, 3.55f, 0f), new Vector3(7.5f, 0.12f, 0.16f), Shade(Tile, 0.8f));
            Box(root, shed + new Vector3(-1.6f, 0.45f, 0.9f), new Vector3(2.2f, 0.1f, 0.6f), Pine);
            for (int leg = -1; leg <= 1; leg += 2)
                Box(root, shed + new Vector3(-1.6f + leg * 0.95f, 0.2f, 0.9f), new Vector3(0.08f, 0.4f, 0.5f), OakDark);
            Box(root, shed + new Vector3(-2.1f, 0.56f, 0.85f), new Vector3(0.35f, 0.12f, 0.25f), IronDark);
            Lamp(root, shed + new Vector3(1.9f, 2.25f, 0.2f), 5f, 1.6f);

            // A jib crane at the dock head, a plank bundle hanging from it over the ship.
            Vector3 crane = new Vector3(TopHalfWidth + 0.9f, QuayY, HeadTopZ - 0.6f);
            Box(root, crane + new Vector3(0f, 0.15f, 0f), new Vector3(1.1f, 0.3f, 1.1f), StoneDark);
            Box(root, crane + new Vector3(0f, 2.4f, 0f), new Vector3(0.24f, 4.6f, 0.24f), Oak);
            for (int brace = 0; brace < 4; brace++)
            {
                Quaternion turn = Quaternion.Euler(0f, brace * 90f, 0f);
                Box(root, crane + turn * new Vector3(0f, 0.75f, 0.45f), new Vector3(0.1f, 1.2f, 0.1f), OakDark, turn * Quaternion.Euler(-24f, 0f, 0f));
            }
            Vector3 jibStart = crane + new Vector3(0f, 3.6f, 0f), jibEnd = crane + new Vector3(-3.6f, 4.4f, -1.6f);
            Beam(root, jibStart, jibEnd, 0.16f, Oak);
            Beam(root, crane + new Vector3(0f, 4.7f, 0f), jibEnd, 0.05f, Rope);
            Vector3 load = jibEnd + new Vector3(0f, -2.1f, 0f);
            Beam(root, jibEnd, load + new Vector3(0f, 0.2f, 0f), 0.03f, Rope);
            for (int plank = 0; plank < 4; plank++)
                Box(root, load + new Vector3(0f, -plank % 2 * 0.06f, (plank - 1.5f) * 0.13f), new Vector3(1.8f, 0.06f, 0.12f), Pine,
                    Quaternion.Euler(0f, 18f, 0f));

            // Sawyer's trestles, timber stacks, barrels, crates and the tar kettle.
            Vector3 trestle = new Vector3(-TopHalfWidth - 1.7f, QuayY, ShipZ + 1.65f);
            for (int end = -1; end <= 1; end += 2)
            {
                Box(root, trestle + new Vector3(end * 0.55f, 0.25f, 0.12f), new Vector3(0.06f, 0.52f, 0.06f), OakDark, Quaternion.Euler(-14f, 0f, 0f));
                Box(root, trestle + new Vector3(end * 0.55f, 0.25f, -0.12f), new Vector3(0.06f, 0.52f, 0.06f), OakDark, Quaternion.Euler(14f, 0f, 0f));
            }
            Box(root, trestle + new Vector3(0f, 0.52f, 0f), new Vector3(1.8f, 0.07f, 0.26f), Pine);
            Box(root, trestle + new Vector3(0.95f, 0.06f, 0.3f), new Vector3(0.5f, 0.04f, 0.3f), new Color(0.82f, 0.7f, 0.5f));
            TimberStack(root, new Vector3(-7.6f, QuayY, 3.2f), 4);
            TimberStack(root, new Vector3(7.4f, QuayY, 9.6f), 3);
            TimberStack(root, new Vector3(-6.4f, QuayY, 10.5f), 5);
            Barrels(root, new Vector3(7.6f, QuayY, -2.6f));
            Barrels(root, new Vector3(-5.9f, QuayY, -5.2f));
            Crates(root, new Vector3(6.2f, QuayY, 1.4f));
            Crates(root, new Vector3(-8.8f, QuayY, -2.4f));
            TarKettle(root, new Vector3(-6.3f, QuayY, -3.6f));
            for (int side = -1; side <= 1; side += 2)
                for (int end = 0; end < 2; end++)
                    LanternPost(root, new Vector3(side * (TopHalfWidth + 0.45f), QuayY, end == 0 ? -3.2f : 3.9f), side < 0 == (end == 0));
        }

        private void BuildHarbour(Transform root)
        {
            var random = new System.Random(9071);
            Color[] walls = { new Color(0.88f, 0.84f, 0.74f), new Color(0.82f, 0.7f, 0.52f), new Color(0.74f, 0.76f, 0.72f), new Color(0.86f, 0.78f, 0.6f) };
            Color[] roofs = { Tile, Slate, Shade(Tile, 0.85f) };
            for (int i = 0; i < 26; i++)
            {
                bool back = i < 12;
                float x = back ? -26f + i * 4.6f + (float)random.NextDouble() : (i % 2 == 0 ? -1f : 1f) * (19f + (float)random.NextDouble() * 10f);
                float z = back ? 24f + (float)random.NextDouble() * 8f : 6f + (i - 12) * 2.6f + (float)random.NextDouble() * 2f;
                House(root, new Vector3(x, QuayY - 0.05f, z), 2.6f + (float)random.NextDouble() * 1.6f, 2.2f + (float)random.NextDouble() * 1.8f,
                    walls[random.Next(walls.Length)], roofs[random.Next(roofs.Length)], (float)random.NextDouble() * 12f - 6f);
            }
            // A church tower over the roofs and a lighthouse out on the headland.
            Box(root, new Vector3(-9f, QuayY + 4.5f, 33f), new Vector3(2.4f, 9f, 2.4f), walls[0]);
            Box(root, new Vector3(-9f, QuayY + 10f, 33f), new Vector3(1.6f, 2.2f, 1.6f), Slate, Quaternion.Euler(0f, 45f, 0f));
            Cylinder(root, new Vector3(-58f, WaterY + 6f, -104f), new Vector3(2.2f, 6f, 2.2f), walls[0]);
            Cylinder(root, new Vector3(-58f, WaterY + 12.6f, -104f), new Vector3(2.6f, 0.6f, 2.6f), Tile);
            Sphere(root, new Vector3(-58f, WaterY - 3f, -104f), new Vector3(26f, 10f, 18f), new Color(0.42f, 0.47f, 0.36f));
            for (int i = 0; i < 18; i++)
            {
                float x = (float)random.NextDouble() * 70f - 35f;
                float z = 14f + (float)random.NextDouble() * 20f;
                if (Mathf.Abs(x) < 16f && z < 22f) continue;
                Tree(root, new Vector3(x, QuayY - 0.05f, z), 0.8f + (float)random.NextDouble() * 0.6f);
            }
            // Hills, greener near and bluer far off.
            Sphere(root, new Vector3(-55f, -4f, 70f), new Vector3(70f, 26f, 44f), new Color(0.36f, 0.46f, 0.3f));
            Sphere(root, new Vector3(40f, -6f, 85f), new Vector3(90f, 34f, 50f), new Color(0.34f, 0.43f, 0.31f));
            Sphere(root, new Vector3(0f, -10f, 140f), new Vector3(170f, 48f, 60f), new Color(0.42f, 0.5f, 0.5f));
            Sphere(root, new Vector3(95f, -8f, 30f), new Vector3(60f, 30f, 90f), new Color(0.4f, 0.48f, 0.42f));
            Sphere(root, new Vector3(-100f, -8f, 10f), new Vector3(60f, 28f, 100f), new Color(0.43f, 0.5f, 0.46f));
            Sphere(root, new Vector3(70f, WaterY - 6f, -150f), new Vector3(90f, 18f, 30f), new Color(0.47f, 0.54f, 0.56f));
            // Ships riding at anchor in the harbour.
            Moored(root, new Vector3(-24f, WaterY, -34f), 35f, 1f);
            Moored(root, new Vector3(28f, WaterY, -58f), -60f, 1.3f);
            Moored(root, new Vector3(-8f, WaterY, -88f), 80f, 0.9f);
        }

        // ───────────────────────────── Fitted to the ship ─────────────────────────────

        private void BuildFitted(float halfWidth, float halfLength, float keel, float deck)
        {
            Transform root = fitted;
            for (float z = -halfLength * 0.82f; z <= halfLength * 0.82f + 0.01f; z += Mathf.Max(0.5f, halfLength * 0.27f))
            {
                Box(root, new Vector3(0f, 0.06f, ShipZ + z), new Vector3(0.46f, 0.12f, 0.36f), OakDark);
                Box(root, new Vector3(0f, 0.17f, ShipZ + z), new Vector3(0.36f, 0.1f, 0.3f), Oak);
                Box(root, new Vector3(0f, (keel + 0.22f) * 0.5f, ShipZ + z), new Vector3(0.26f, Mathf.Max(0.02f, keel - 0.22f), 0.24f), OakDark);
            }
            // Shores from the altar steps to the turn of the bilge.
            float bilge = keel + (deck - keel) * 0.42f;
            float[] stations = { -0.62f, 0f, 0.62f };
            foreach (float station in stations)
                for (int side = -1; side <= 1; side += 2)
                {
                    if (side > 0 && Mathf.Abs(station) < 0.01f) continue; // the scaffold stands there
                    float z = ShipZ + station * halfLength;
                    float beam = halfWidth * (1f - 0.72f * Mathf.Pow(Mathf.Abs(station), 3f)) * 0.9f;
                    Vector3 hull = new Vector3(side * beam, bilge, z);
                    Vector3 foot = new Vector3(side * (PitHalfWidth + StepWidth + 0.15f), 2f * StepHeight, z);
                    Beam(root, foot, hull, 0.09f, Pine);
                    Box(root, foot + Vector3.up * 0.04f, new Vector3(0.22f, 0.08f, 0.16f), OakDark);
                }
            // Painters' scaffold along the starboard side.
            float inner = halfWidth + 0.38f, outer = halfWidth + 0.98f;
            float walk = Mathf.Max(0.45f, deck - 0.62f);
            float span = Mathf.Max(1.2f, halfLength * 0.6f);
            for (float z = -span; z <= span + 0.01f; z += span / 2f)
            {
                Box(root, new Vector3(inner, (walk + 0.55f) * 0.5f, ShipZ + z), new Vector3(0.08f, walk + 0.55f, 0.08f), OakDark);
                Box(root, new Vector3(outer, (walk + 0.55f) * 0.5f, ShipZ + z), new Vector3(0.08f, walk + 0.55f, 0.08f), OakDark);
                Box(root, new Vector3((inner + outer) * 0.5f, walk * 0.45f, ShipZ + z), new Vector3(outer - inner, 0.05f, 0.05f), OakDark);
            }
            Box(root, new Vector3((inner + outer) * 0.5f, walk, ShipZ), new Vector3(outer - inner + 0.12f, 0.045f, span * 2f + 0.3f), Pine);
            Box(root, new Vector3(outer, walk + 0.5f, ShipZ), new Vector3(0.05f, 0.05f, span * 2f + 0.1f), OakDark);
            Beam(root, new Vector3(outer, 0.05f, ShipZ - span), new Vector3(outer, walk, ShipZ), 0.05f, OakDark);
            Ladder(root, new Vector3((inner + outer) * 0.5f, 0f, ShipZ - span - 0.3f), walk + 0.5f, 18f);
            BoatshipsMeshBatcher.Combine(root);

            // The men working on her hull.
            BoatshipsDockWorker.Spawn(root, DockWorkerJob.Hammer, new Vector3(-halfWidth - 0.4f, FloorY, ShipZ - halfLength * 0.28f), 90f,
                new Color(0.8f, 0.76f, 0.64f), HumanoidHat.None, 3);
            BoatshipsDockWorker.Spawn(root, DockWorkerJob.Hammer, new Vector3(0.55f, FloorY, ShipZ - halfLength - 0.42f), -38f,
                new Color(0.4f, 0.48f, 0.62f), HumanoidHat.Bandana, 7);
            float painter = (inner + outer) * 0.5f - 0.06f;
            BoatshipsDockWorker.Spawn(root, DockWorkerJob.Paint, new Vector3(painter, walk + 0.02f, ShipZ + span * 0.3f), -90f,
                new Color(0.86f, 0.85f, 0.8f), HumanoidHat.StrawHat, 19, new[]
                {
                    new Vector3(painter, walk + 0.02f, ShipZ - span * 0.55f), new Vector3(painter, walk + 0.02f, ShipZ + span * 0.55f)
                });
        }

        // ───────────────────────────── Props ─────────────────────────────

        private Transform BuildCapstan(Transform root, Vector3 at)
        {
            Transform capstan = new GameObject("Capstan").transform;
            capstan.SetParent(root, false);
            capstan.localPosition = at;
            Cylinder(capstan, new Vector3(0f, 0.05f, 0f), new Vector3(0.55f, 0.05f, 0.55f), OakDark);
            capstanBars = new GameObject("Capstan Drum").transform;
            capstanBars.SetParent(capstan, false);
            capstanBars.localPosition = Vector3.zero;
            Cylinder(capstanBars, new Vector3(0f, 0.32f, 0f), new Vector3(0.3f, 0.26f, 0.3f), Oak);
            Cylinder(capstanBars, new Vector3(0f, 0.6f, 0f), new Vector3(0.38f, 0.04f, 0.38f), OakDark);
            for (int bar = 0; bar < 4; bar++)
            {
                Quaternion turn = Quaternion.Euler(0f, bar * 45f, 0f);
                Box(capstanBars, new Vector3(0f, 0.55f, 0f), new Vector3(0.05f, 0.05f, 1.3f), Pine, turn);
            }
            // The capstan hauls on a hawser run down to the gate.
            Beam(root, at + new Vector3(0.1f, 0.35f, -0.1f), new Vector3(-TopHalfWidth + 0.6f, QuayY - 0.02f, HeadTopZ - 0.1f), 0.03f, Rope);
            return capstan;
        }

        private void TimberStack(Transform root, Vector3 at, int layers)
        {
            for (int layer = 0; layer < layers; layer++)
            {
                float y = 0.05f + layer * 0.12f;
                for (int stick = -1; stick <= 1; stick++)
                    Box(root, at + new Vector3(stick * 0.9f, y, 0f), new Vector3(0.06f, 0.05f, 1.1f), OakDark);
                for (int plank = 0; plank < 4; plank++)
                    Box(root, at + new Vector3(0f, y + 0.06f, -0.4f + plank * 0.27f), new Vector3(2.3f, 0.06f, 0.22f),
                        (layer + plank) % 3 == 0 ? Shade(Pine, 0.9f) : Pine);
            }
        }

        private void Barrels(Transform root, Vector3 at)
        {
            Vector3[] spots = { Vector3.zero, new Vector3(0.38f, 0f, 0.1f), new Vector3(0.15f, 0f, 0.42f), new Vector3(0.2f, 0.47f, 0.2f) };
            foreach (Vector3 spot in spots)
            {
                Cylinder(root, at + spot + new Vector3(0f, 0.23f, 0f), new Vector3(0.34f, 0.23f, 0.34f), Oak);
                Cylinder(root, at + spot + new Vector3(0f, 0.36f, 0f), new Vector3(0.355f, 0.015f, 0.355f), IronDark);
                Cylinder(root, at + spot + new Vector3(0f, 0.1f, 0f), new Vector3(0.355f, 0.015f, 0.355f), IronDark);
            }
        }

        private void Crates(Transform root, Vector3 at)
        {
            Box(root, at + new Vector3(0f, 0.2f, 0f), new Vector3(0.42f, 0.4f, 0.42f), Pine, Quaternion.Euler(0f, 12f, 0f));
            Box(root, at + new Vector3(0.48f, 0.17f, 0.12f), new Vector3(0.36f, 0.34f, 0.36f), Shade(Pine, 0.9f), Quaternion.Euler(0f, -8f, 0f));
            Box(root, at + new Vector3(0.18f, 0.58f, 0.05f), new Vector3(0.34f, 0.34f, 0.34f), Shade(Pine, 0.95f), Quaternion.Euler(0f, 30f, 0f));
        }

        private void TarKettle(Transform root, Vector3 at)
        {
            for (int leg = 0; leg < 3; leg++)
            {
                Quaternion turn = Quaternion.Euler(0f, leg * 120f, 0f);
                Box(root, at + turn * new Vector3(0f, 0.38f, 0.22f), new Vector3(0.04f, 0.8f, 0.04f), IronDark, turn * Quaternion.Euler(-16f, 0f, 0f));
            }
            Cylinder(root, at + new Vector3(0f, 0.35f, 0f), new Vector3(0.36f, 0.14f, 0.36f), IronDark);
            Cylinder(root, at + new Vector3(0f, 0.5f, 0f), new Vector3(0.3f, 0.01f, 0.3f), new Color(0.05f, 0.04f, 0.04f));
            Sphere(root, at + new Vector3(0f, 0.06f, 0f), new Vector3(0.34f, 0.1f, 0.34f), ShipPalette.Glow(new Color(1f, 0.45f, 0.12f)));
            for (int log = 0; log < 3; log++)
                Box(root, at + new Vector3(0f, 0.05f, 0f), new Vector3(0.05f, 0.05f, 0.42f), OakDark, Quaternion.Euler(0f, log * 60f, 0f));
            Lamp(root, at + new Vector3(0f, 0.35f, 0f), 3.2f, 1.4f, new Color(1f, 0.55f, 0.25f));
        }

        private void LanternPost(Transform root, Vector3 at, bool lit)
        {
            Box(root, at + new Vector3(0f, 0.9f, 0f), new Vector3(0.09f, 1.8f, 0.09f), OakDark);
            Box(root, at + new Vector3(0f, 1.82f, -0.12f), new Vector3(0.05f, 0.05f, 0.3f), OakDark);
            Box(root, at + new Vector3(0f, 1.66f, -0.24f), new Vector3(0.14f, 0.2f, 0.14f), ShipPalette.Glow(ShipPalette.Lamp));
            Box(root, at + new Vector3(0f, 1.79f, -0.24f), new Vector3(0.18f, 0.05f, 0.18f), IronDark);
            if (lit) Lamp(root, at + new Vector3(0f, 1.6f, -0.3f), 4.5f, 1.2f);
        }

        private void House(Transform root, Vector3 at, float width, float depth, Color wall, Color roof, float yaw)
        {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            float height = 1.8f + width * 0.25f;
            Box(root, at + new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, depth), wall, turn);
            for (int side = -1; side <= 1; side += 2)
                Box(root, at + turn * new Vector3(0f, height + depth * 0.22f, side * depth * 0.26f), new Vector3(width + 0.2f, 0.12f, depth * 0.62f), roof,
                    turn * Quaternion.Euler(side * 36f, 0f, 0f));
            Box(root, at + turn * new Vector3(0f, height * 0.35f, -depth * 0.5f - 0.01f), new Vector3(0.45f, height * 0.62f, 0.04f), OakDark, turn);
            for (int window = -1; window <= 1; window += 2)
                Box(root, at + turn * new Vector3(window * width * 0.28f, height * 0.62f, -depth * 0.5f - 0.01f), new Vector3(0.34f, 0.34f, 0.04f),
                    new Color(0.22f, 0.26f, 0.3f), turn);
        }

        private void Tree(Transform root, Vector3 at, float size)
        {
            Cylinder(root, at + new Vector3(0f, size * 0.9f, 0f), new Vector3(0.22f * size, size * 0.9f, 0.22f * size), OakDark);
            Sphere(root, at + new Vector3(0f, size * 2.2f, 0f), new Vector3(1.7f, 1.5f, 1.7f) * size, new Color(0.24f, 0.38f, 0.2f));
            Sphere(root, at + new Vector3(0.35f * size, size * 2.8f, 0.1f), new Vector3(1.1f, 1f, 1.1f) * size, new Color(0.28f, 0.43f, 0.23f));
        }

        /// <summary>A small vessel at anchor: hull, mast and a furled sail.</summary>
        private void Moored(Transform root, Vector3 at, float yaw, float size)
        {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Box(root, at + new Vector3(0f, 0.25f * size, 0f), new Vector3(1.6f, 0.7f, 5.2f) * size, OakDark, turn);
            Box(root, at + turn * new Vector3(0f, 0.62f * size, -1.6f * size), new Vector3(1.4f, 0.3f, 1.4f) * size, Oak, turn);
            Box(root, at + new Vector3(0f, 3f * size, 0f), new Vector3(0.12f, 5f, 0.12f) * size, Oak, turn);
            Box(root, at + turn * new Vector3(0f, 3.6f * size, 0.05f * size), new Vector3(2.4f, 2.6f, 0.06f) * size, new Color(0.9f, 0.86f, 0.74f), turn);
        }

        /// <summary>A ladder standing at <paramref name="foot"/>, its top leaning <paramref name="lean"/> degrees towards +z.</summary>
        private void Ladder(Transform root, Vector3 foot, float height, float lean)
        {
            Quaternion tilt = Quaternion.Euler(lean, 0f, 0f);
            for (int rail = -1; rail <= 1; rail += 2)
                Box(root, foot + tilt * new Vector3(rail * 0.17f, height * 0.5f, 0f), new Vector3(0.05f, height, 0.05f), Oak, tilt);
            for (float y = 0.25f; y < height - 0.1f; y += 0.28f)
                Box(root, foot + tilt * new Vector3(0f, y, 0f), new Vector3(0.36f, 0.035f, 0.035f), Oak, tilt);
        }

        private void Puddle(Transform root, Vector3 at, Vector3 size) => Cylinder(root, at, size, water);

        private void Lamp(Transform root, Vector3 at, float range, float intensity, Color? color = null)
        {
            var lamp = new GameObject("Dock Lamp").AddComponent<Light>();
            lamp.transform.SetParent(root, false);
            lamp.transform.localPosition = at;
            lamp.type = LightType.Point;
            lamp.color = color ?? new Color(1f, 0.78f, 0.5f);
            lamp.range = range;
            lamp.intensity = intensity;
            lamp.shadows = LightShadows.None;
            lamps.Add(lamp);
            lampLevels.Add(intensity);
        }

        private static Color Shade(Color color, float amount) => new Color(color.r * amount, color.g * amount, color.b * amount, 1f);

        /// <summary>A square timber (or rope) between two points.</summary>
        private static void Beam(Transform root, Vector3 from, Vector3 to, float thickness, Color color)
        {
            Vector3 along = to - from;
            if (along.sqrMagnitude < 0.0001f) return;
            Box(root, (from + to) * 0.5f, new Vector3(thickness, thickness, along.magnitude), color, Quaternion.LookRotation(along));
        }

        private static void Box(Transform root, Vector3 at, Vector3 size, Color color, Quaternion rotation = default) =>
            Part(root, PrimitiveType.Cube, at, size, ShipPalette.Solid(color), rotation);

        private static void Box(Transform root, Vector3 at, Vector3 size, Material material) =>
            Part(root, PrimitiveType.Cube, at, size, material, default);

        private static void Cylinder(Transform root, Vector3 at, Vector3 size, Color color, Quaternion rotation = default) =>
            Part(root, PrimitiveType.Cylinder, at, size, ShipPalette.Solid(color), rotation);

        private static void Cylinder(Transform root, Vector3 at, Vector3 size, Material material) =>
            Part(root, PrimitiveType.Cylinder, at, size, material, default);

        private static void Sphere(Transform root, Vector3 at, Vector3 size, Color color) =>
            Part(root, PrimitiveType.Sphere, at, size, ShipPalette.Solid(color), default);

        private static void Sphere(Transform root, Vector3 at, Vector3 size, Material material) =>
            Part(root, PrimitiveType.Sphere, at, size, material, default);

        private static void Part(Transform root, PrimitiveType type, Vector3 at, Vector3 size, Material material, Quaternion rotation)
        {
            GameObject part = BoatshipsPrimitives.Create(type);
            part.transform.SetParent(root, false);
            part.transform.localPosition = at;
            // Quaternion == compares by dot product, so an unset (all-zero) rotation is tested by its components.
            bool unset = rotation.x == 0f && rotation.y == 0f && rotation.z == 0f && rotation.w == 0f;
            part.transform.localRotation = unset ? Quaternion.identity : rotation;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}

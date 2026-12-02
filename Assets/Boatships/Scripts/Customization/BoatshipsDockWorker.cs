using UnityEngine;

namespace Boatships
{
    /// <summary>The jobs shipwrights do around the dry dock.</summary>
    public enum DockWorkerJob { Hammer, Paint, Saw, Carry, Foreman, Capstan }

    /// <summary>A shipwright at work in the dry dock. Builds a <see cref="BoatshipsHumanoid"/> figure with the tools of
    /// the job and poses its arms over the humanoid rig, which still swings the legs and walks the figure when it moves:
    /// caulkers knock oakum into the seams, a painter works along the scaffold, a sawyer cuts planks, a labourer carries
    /// timber round the quay, the foreman checks the plans and points, and a hand walks the capstan round.</summary>
    public sealed class BoatshipsDockWorker : MonoBehaviour
    {
        private const float HammerCycle = 0.95f;
        private const float WalkSpeed = 0.42f;
        private const float HammerVolume = 0.28f;

        private static readonly Color Iron = new Color(0.25f, 0.25f, 0.27f);
        private static readonly Color Handle = new Color(0.52f, 0.36f, 0.2f);
        private static readonly Color Timber = new Color(0.72f, 0.55f, 0.34f);
        private static readonly Color Parchment = new Color(0.9f, 0.84f, 0.66f);

        private DockWorkerJob job;
        private BoatshipsHumanoidRig rig;
        private Transform leftShoulder, rightShoulder, leftElbow, rightElbow;
        private Vector3[] path;
        private int target;
        private float pause;
        private float phase;
        private float face;
        private Transform turning;
        private Vector3 capstanCentre;
        private float capstanRadius;
        private float angle;
        private bool struck;
        private float pointUntil, pointNext;

        /// <summary>Stands a worker at <paramref name="position"/> (parent space) facing <paramref name="facing"/> degrees.
        /// Walking jobs follow <paramref name="route"/> (parent space); the capstan hand walks round <paramref name="capstan"/>.</summary>
        public static BoatshipsDockWorker Spawn(Transform parent, DockWorkerJob job, Vector3 position, float facing,
            Color shirt, HumanoidHat hat, int seed, Vector3[] route = null, Transform capstan = null)
        {
            Transform root = new GameObject("Shipwright (" + job + ")").transform;
            root.SetParent(parent, false);
            root.localPosition = position;
            root.localRotation = Quaternion.Euler(0f, facing, 0f);
            BoatshipsHumanoid.Build(root, shirt, BoatshipsFirstPerson.HumanHeight, false, seed, hat);
            BoatshipsDockWorker worker = root.gameObject.AddComponent<BoatshipsDockWorker>();
            worker.Bind(job, facing, seed, route, capstan);
            return worker;
        }

        private void Bind(DockWorkerJob workerJob, float facing, int seed, Vector3[] route, Transform capstan)
        {
            job = workerJob;
            face = facing;
            path = route;
            phase = (seed % 97) * 0.173f;
            pause = job == DockWorkerJob.Paint ? 3f : 0f;
            pointNext = 3f + (seed % 5);
            rig = GetComponent<BoatshipsHumanoidRig>();
            Transform figure = transform.Find("Figure");
            leftShoulder = figure.Find("Left Shoulder");
            rightShoulder = figure.Find("Right Shoulder");
            leftElbow = leftShoulder.Find("Elbow");
            rightElbow = rightShoulder.Find("Elbow");
            if (capstan != null)
            {
                turning = capstan;
                capstanCentre = transform.parent.InverseTransformPoint(capstan.position);
                Vector3 away = transform.localPosition - capstanCentre;
                away.y = 0f;
                capstanRadius = Mathf.Max(0.3f, away.magnitude);
                angle = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
            }
            GiveTools();
        }

        private void GiveTools()
        {
            float h = BoatshipsFirstPerson.HumanHeight;
            Transform rightHand = rightElbow.Find("Hand");
            Transform leftHand = leftElbow.Find("Hand");
            switch (job)
            {
                case DockWorkerJob.Hammer:
                    BoatshipsHumanoid.Part(PrimitiveType.Cube, "Mallet Handle", rightHand, new Vector3(0f, 0f, h * 0.1f), new Vector3(h * 0.025f, h * 0.025f, h * 0.2f), Handle);
                    BoatshipsHumanoid.Part(PrimitiveType.Cylinder, "Mallet Head", rightHand, new Vector3(0f, 0f, h * 0.21f), new Vector3(h * 0.07f, h * 0.05f, h * 0.07f), Timber);
                    BoatshipsHumanoid.Part(PrimitiveType.Cube, "Caulking Iron", leftHand, new Vector3(0f, 0f, h * 0.07f), new Vector3(h * 0.02f, h * 0.02f, h * 0.13f), Iron);
                    break;
                case DockWorkerJob.Paint:
                    BoatshipsHumanoid.Part(PrimitiveType.Cube, "Brush Handle", rightHand, new Vector3(0f, 0f, h * 0.08f), new Vector3(h * 0.02f, h * 0.02f, h * 0.15f), Handle);
                    BoatshipsHumanoid.Part(PrimitiveType.Cube, "Brush", rightHand, new Vector3(0f, 0f, h * 0.17f), new Vector3(h * 0.06f, h * 0.025f, h * 0.05f), new Color(0.2f, 0.16f, 0.12f));
                    BoatshipsHumanoid.Part(PrimitiveType.Cylinder, "Paint Pot", leftHand, new Vector3(0f, -h * 0.05f, 0f), new Vector3(h * 0.08f, h * 0.05f, h * 0.08f), Iron);
                    break;
                case DockWorkerJob.Saw:
                    BoatshipsHumanoid.Part(PrimitiveType.Cube, "Saw Grip", rightHand, new Vector3(0f, 0f, h * 0.03f), new Vector3(h * 0.03f, h * 0.06f, h * 0.05f), Handle);
                    BoatshipsHumanoid.Part(PrimitiveType.Cube, "Saw Blade", rightHand, new Vector3(0f, -h * 0.02f, h * 0.2f), new Vector3(h * 0.006f, h * 0.08f, h * 0.32f), new Color(0.7f, 0.72f, 0.76f));
                    break;
                case DockWorkerJob.Carry:
                    // A plank over the right shoulder, steadied by the raised right hand.
                    BoatshipsHumanoid.Part(PrimitiveType.Cube, "Plank", transform, new Vector3(h * 0.17f, h * 0.86f, h * 0.05f), new Vector3(h * 0.08f, h * 0.035f, h * 1.6f), Timber);
                    break;
                case DockWorkerJob.Foreman:
                    GameObject plans = BoatshipsHumanoid.Part(PrimitiveType.Cube, "Ship's Plans", leftHand, new Vector3(0f, h * 0.01f, h * 0.06f), new Vector3(h * 0.2f, h * 0.006f, h * 0.15f), Parchment);
                    plans.transform.localRotation = Quaternion.Euler(-15f, 0f, 0f);
                    break;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || rig == null) return;
            phase += dt;
            switch (job)
            {
                case DockWorkerJob.Hammer: Hammer(); break;
                case DockWorkerJob.Paint: Paint(dt); break;
                case DockWorkerJob.Saw: Saw(); break;
                case DockWorkerJob.Carry: Carry(dt); break;
                case DockWorkerJob.Foreman: Foreman(); break;
                case DockWorkerJob.Capstan: Capstan(dt); break;
            }
        }

        /// <summary>Slow lift, sharp blow: knocks oakum into the seams, with a knock on every blow.</summary>
        private void Hammer()
        {
            rig.RightArmPosed = rig.LeftArmPosed = true;
            float t = Mathf.Repeat(phase / HammerCycle, 1f);
            float lift = t < 0.68f ? Mathf.SmoothStep(0f, 1f, t / 0.68f) : t < 0.8f ? 1f - (t - 0.68f) / 0.12f : 0f;
            Pose(rightShoulder, rightElbow, Mathf.Lerp(-55f, -128f, lift), 6f, Mathf.Lerp(-12f, -95f, lift));
            Pose(leftShoulder, leftElbow, -72f, -14f, -22f);
            bool down = t >= 0.8f;
            if (down && !struck) BoatshipsAudio.Play(Sfx.Hammer, transform.position + transform.forward * 0.35f + Vector3.up * 0.5f, HammerVolume);
            struck = down;
        }

        /// <summary>Paints a stretch of strakes, then shifts along the scaffold and paints the next.</summary>
        private void Paint(float dt)
        {
            if (path != null && path.Length > 1 && pause <= 0f)
            {
                rig.RightArmPosed = rig.LeftArmPosed = false;
                if (Walk(dt)) pause = 5f + Mathf.Repeat(phase * 7.3f, 2.5f);
                return;
            }
            pause -= dt;
            transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.Euler(0f, face, 0f), 1f - Mathf.Exp(-6f * dt));
            rig.RightArmPosed = rig.LeftArmPosed = true;
            float stroke = Mathf.Sin(phase * 2.4f);
            Pose(rightShoulder, rightElbow, -78f + stroke * 26f, 8f + Mathf.Sin(phase * 1.2f) * 10f, -32f - stroke * 18f);
            Pose(leftShoulder, leftElbow, -28f, -8f, -72f);
        }

        private void Saw()
        {
            rig.RightArmPosed = rig.LeftArmPosed = true;
            float stroke = Mathf.Sin(phase * 5.5f);
            Pose(rightShoulder, rightElbow, -38f + stroke * 16f, 4f, -62f - stroke * 34f);
            Pose(leftShoulder, leftElbow, -52f, -22f, -38f);
        }

        private void Carry(float dt)
        {
            rig.RightArmPosed = true;
            rig.LeftArmPosed = false;
            Pose(rightShoulder, rightElbow, -168f, 18f, -70f);
            if (pause > 0f) { pause -= dt; return; }
            if (path != null && path.Length > 1 && Walk(dt)) pause = 1.2f;
        }

        /// <summary>Studies the plans; now and then points at the hull to put a man right.</summary>
        private void Foreman()
        {
            rig.LeftArmPosed = true;
            Pose(leftShoulder, leftElbow, -48f, -6f, -58f);
            if (phase >= pointNext) { pointUntil = phase + 2.4f; pointNext = phase + 7f + Mathf.Repeat(phase * 3.1f, 4f); }
            bool pointing = phase < pointUntil;
            rig.RightArmPosed = pointing;
            if (pointing) Pose(rightShoulder, rightElbow, -98f + Mathf.Sin(phase * 3f) * 4f, -12f, -6f);
        }

        /// <summary>Walks the capstan round, leaning on a bar, and turns its drum and bars.</summary>
        private void Capstan(float dt)
        {
            rig.RightArmPosed = rig.LeftArmPosed = true;
            Pose(rightShoulder, rightElbow, -82f, 6f, -14f);
            Pose(leftShoulder, leftElbow, -82f, -6f, -14f);
            angle += dt * WalkSpeed * 0.8f / capstanRadius * Mathf.Rad2Deg;
            float radians = angle * Mathf.Deg2Rad;
            Vector3 offset = new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians)) * capstanRadius;
            transform.localPosition = new Vector3(capstanCentre.x + offset.x, transform.localPosition.y, capstanCentre.z + offset.z);
            // Walking clockwise round the drum, pushing the bar ahead of him.
            transform.localRotation = Quaternion.Euler(0f, angle + 90f, 0f);
            if (turning != null) turning.localRotation = Quaternion.Euler(0f, angle, 0f);
        }

        /// <summary>Walks towards the next point of the route; true on arriving.</summary>
        private bool Walk(float dt)
        {
            Vector3 here = transform.localPosition;
            Vector3 goal = path[target];
            Vector3 to = goal - here;
            to.y = 0f;
            float step = WalkSpeed * dt;
            if (to.magnitude <= step)
            {
                transform.localPosition = new Vector3(goal.x, here.y, goal.z);
                target = (target + 1) % path.Length;
                return true;
            }
            transform.localPosition = here + to.normalized * step;
            Quaternion heading = Quaternion.LookRotation(to, Vector3.up);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, heading, 1f - Mathf.Exp(-8f * dt));
            return false;
        }

        private static void Pose(Transform shoulder, Transform elbow, float raise, float spread, float bend)
        {
            shoulder.localRotation = Quaternion.Euler(raise, 0f, spread);
            elbow.localRotation = Quaternion.Euler(bend, 0f, 0f);
        }
    }
}

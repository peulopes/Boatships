using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>
    /// Single-enemy naval AI for Milestone 5. Reuses OceanWaves, VoxelHull,
    /// ShipCombatTarget and BoatshipsProjectile from the existing project.
    /// This prototype uses a kinematic Rigidbody and does not simulate sinking.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class EnemyShipAI : MonoBehaviour, IShipCrashBody
    {
        private const float CrashRecoveryPerSecond = 0.35f;

        public enum EnemyState { Waiting, Pursuing, Broadside, Repositioning, Retreating, Defeated }

        [SerializeField] private ShipCombatTarget player;
        [SerializeField] private ShipCombatTarget self;
        [SerializeField] private OceanWaves ocean;
        [SerializeField] private ShipCustomization playerShipyard;
        [SerializeField] private Transform visualPivot;
        [SerializeField] private Transform[] portMuzzles;
        [SerializeField] private Transform[] starboardMuzzles;
        [SerializeField] private Material cannonballMaterial;

        [Header("Navigation")]
        [SerializeField, Min(1f)] private float detectionRange = 38f;
        [SerializeField, Min(1f)] private float approachRange = 16f;
        [SerializeField, Min(1f)] private float closeRange = 8f;
        [SerializeField, Min(0f)] private float speed = 5.5f;
        [SerializeField, Min(1f)] private float turnRate = 85f;
        [SerializeField, Range(0.05f, 0.9f)] private float retreatAtHullFraction = 0.28f;
        [SerializeField] private float heightAboveWaves = 0.55f;

        [Header("Cannon Battery")]
        [SerializeField, Min(1f)] private float muzzleSpeed = 22f;
        [SerializeField, Min(1f)] private float shotGravity = 18f;
        [SerializeField, Min(0.2f)] private float reloadSeconds = 3.5f;
        [SerializeField, Min(0f)] private float damage = 24f;
        [SerializeField, Min(0.05f)] private float impactRadius = 0.38f;
        [SerializeField, Min(1f)] private float fireRange = 22f;
        [SerializeField, Range(5f, 65f)] private float broadsideTolerance = 28f;

        private Rigidbody body;
        private float[] portReady;
        private float[] starboardReady;
        private Vector3 previousTargetPosition;
        private Vector3 targetVelocity;
        private bool targetPositionSet;
        private int preferredSide = 1; // 1 starboard, -1 port; selected when entering range.
        private EnemyState state;
        private float nextFireAllowedAt;
        private bool patrolEnabled;
        private Vector3 patrolOrigin;
        private float patrolPhase;
        private Vector3 pendingShove;
        private Vector3 planarVelocity;
        /// <summary>After a crash she regains her way over a few seconds (1 = full speed).</summary>
        private float crashSpeedFactor = 1f;
        /// <summary>How her vessel class sails compared with the classic sloop.</summary>
        private float classSpeed = 1f, classTurning = 1f, classAcceleration = 1f;
        /// <summary>How much higher than the sloop her class's deeper (or lower, for a raft) hull rides.</summary>
        private float classFloat;
        /// <summary>Speed through the water: she gathers and loses way at her class's rate rather than at once.</summary>
        private float currentSpeed;
        /// <summary>Way gathered per second by the classic sloop.</summary>
        private const float BaseAcceleration = 3f;
        /// <summary>The pace her speed was last measured at (see <see cref="BoatshipsSeaPace.KeepWay"/>).</summary>
        private float paceApplied = 1f;

        /// <summary>Way she gathers or loses per second: quick in the command view; in first person as slow to build as
        /// the player's own ship, so both sides fight at the same realistic pace.</summary>
        private float Acceleration => classAcceleration * (BoatshipsSeaPace.FirstPerson
            ? speed * classSpeed * BoatshipsSeaPace.SpeedScale / BoatshipsSeaPace.FirstPersonSecondsToFullWay
            : BaseAcceleration);

        /// <summary>Her vessel class (null for the scene's template ship before a class is applied).</summary>
        public RegionalShipClass VesselClass { get; private set; }
        public ContinentRegion VesselRegion => VesselClass != null ? VesselClass.Region : ContinentRegion.None;

        public void ConfigureEncounter(EncounterKind kind, int tier, Vector3 origin)
        {
            patrolEnabled = true;
            patrolOrigin = origin;
            detectionRange = 48f;
            speed = kind == EncounterKind.Raider ? 6.5f : kind == EncounterKind.Brig ? 4f : kind == EncounterKind.ManOfWar ? 3.6f : 5f;
            damage = (16f + Mathf.Clamp(tier, 1, 5) * 5f) * (kind == EncounterKind.ManOfWar ? 1.35f : 1f);
            reloadSeconds = Mathf.Max(1.8f, 4.2f - tier * 0.3f) * (kind == EncounterKind.ManOfWar ? 0.85f : 1f);
            retreatAtHullFraction = kind == EncounterKind.Patrol || kind == EncounterKind.ManOfWar ? 0.12f : 0.3f;
        }

        /// <summary>A ship of the player's company: no patrol wandering, and her captain's skill sharpens her gunnery.</summary>
        public void ConfigureCompany(EncounterKind kind, int tier, int captainSkill)
        {
            ConfigureEncounter(kind, tier, transform.position);
            patrolEnabled = false;
            detectionRange = 60f;
            float skill = Mathf.Clamp01(captainSkill / 100f);
            damage *= 1f + skill * 0.4f;
            reloadSeconds = Mathf.Max(1.4f, reloadSeconds * (1f - skill * 0.3f));
            retreatAtHullFraction = 0.2f;
        }

        /// <summary>Points this ship's AI at another vessel (used for AI-vs-AI crew battles).
        /// The player's shipyard pause no longer applies once retargeted.</summary>
        public void SetTarget(ShipCombatTarget target)
        {
            if (target == player && playerShipyard == null) return; // already on it: keep the current manoeuvre
            player = target;
            playerShipyard = null;
            targetPositionSet = false;
            targetVelocity = Vector3.zero;
            state = EnemyState.Waiting;
        }

        public ShipCombatTarget Target => player;
        public float CloseRange => closeRange;
        public float ApproachRange => approachRange;

        /// <summary>Every broadside muzzle, port then starboard.</summary>
        public IEnumerable<Transform> Muzzles
        {
            get
            {
                if (portMuzzles != null) foreach (Transform muzzle in portMuzzles) yield return muzzle;
                if (starboardMuzzles != null) foreach (Transform muzzle in starboardMuzzles) yield return muzzle;
            }
        }

        /// <summary>When the ship's crew is simulated on deck, its gunners load and fire the deck cannons by hand,
        /// so the automatic broadside is off.</summary>
        public bool CrewGunnery { get; set; }
        /// <summary>False when nobody is left at the wheel: the ship drifts.</summary>
        public bool Helmed { get; set; } = true;

        /// <summary>Distances the ship keeps from its target (closer lets its crew board).</summary>
        public void SetEngagementRanges(float close, float approach)
        {
            closeRange = Mathf.Max(1f, close);
            approachRange = Mathf.Max(closeRange + 1f, approach);
        }

        public EnemyState State => state;
        public Vector3 PlanarVelocity => planarVelocity;

        /// <summary>Rebuilds this ship as a vessel class: her hull takes the class's proportions and form (call before
        /// restoring saved damage), her rig becomes the class's, her broadside is re-mounted at the class's gun ports, and
        /// her collision box, float height and sailing follow suit. A hull already of that class is left as it is.</summary>
        public bool ApplyVesselClass(RegionalShipClass vessel)
        {
            VoxelHull hull = self != null ? self.Hull : null;
            HullDefinition definition = vessel != null ? BoatshipsRegionalHulls.Definition(vessel) : null;
            if (definition == null || hull == null || hull.Definition == null) return false;
            HullDefinition old = hull.Definition;
            if (old.HullId != definition.HullId)
            {
                Transform oldRig = hull.transform.Find("Pirate Rig");
                if (oldRig != null) { oldRig.name = "Old Rig"; Destroy(oldRig.gameObject); }
                hull.Configure(definition, hull.GetComponent<MeshRenderer>().sharedMaterial);
                Transform rig = new GameObject("Pirate Rig").transform;
                rig.SetParent(hull.transform, false);
                rig.localPosition = new Vector3(0f, HullShape.DeckY(definition) - 0.1f, HullShape.HalfLength(definition) * 0.19f);
                ShipEquipmentModels.Rig(rig, null, definition);
                ArmBroadside(hull, definition);
                BoatshipsRegionalHulls.FitCollider(GetComponent<BoxCollider>(), old, definition);
            }
            classSpeed = vessel.Speed;
            classTurning = vessel.Turning;
            classAcceleration = vessel.Acceleration;
            classFloat = BoatshipsRegionalHulls.FloatOffset(definition);
            VesselClass = vessel;
            return true;
        }

        /// <summary>Moves her broadside guns and muzzles to the class's gun ports along each rail, cloning the template's
        /// guns for a bigger battery and scrapping the ones a smaller hull has no port for.</summary>
        private void ArmBroadside(VoxelHull hull, HullDefinition definition)
        {
            var guns = new List<Transform>();
            foreach (Transform part in GetComponentsInChildren<Transform>(true))
                if (part != transform && part.Find("Barrel") != null && part.GetComponentInChildren<VoxelHull>(true) == null &&
                    !part.IsChildOf(hull.transform)) guns.Add(part);
            var ports = new List<float>();
            portMuzzles = Remount(-1, hull, definition, guns, portMuzzles, ports);
            starboardMuzzles = Remount(1, hull, definition, guns, starboardMuzzles, ports);
            SetupReloadArrays();
        }

        /// <summary>Re-mounts one side's guns and returns its muzzles, fore to aft.</summary>
        private Transform[] Remount(int side, VoxelHull hull, HullDefinition definition, List<Transform> allGuns,
            Transform[] oldMuzzles, List<float> ports)
        {
            ports.Clear();
            foreach (HullHardpoint slot in definition.Hardpoints)
                if (slot.type == HullHardpointType.Cannon && Mathf.Sign(slot.localPosition.x) == side) ports.Add(slot.localPosition.z);
            ports.Sort((a, b) => b.CompareTo(a));
            var guns = new List<Transform>();
            foreach (Transform gun in allGuns)
                if (Mathf.Sign(hull.transform.InverseTransformPoint(gun.position).x) == side) guns.Add(gun);
            var muzzles = new List<Transform>();
            if (oldMuzzles != null) foreach (Transform muzzle in oldMuzzles) if (muzzle != null) muzzles.Add(muzzle);

            Transform gunTemplate = guns.Count > 0 ? guns[0] : null;
            Transform muzzleParent = muzzles.Count > 0 ? muzzles[0].parent : visualPivot != null ? visualPivot : transform;
            string sideName = side < 0 ? "Port" : "Starboard";
            float deck = HullShape.DeckY(definition), half = HullShape.HalfLength(definition), block = definition.BlockSize;
            var result = new Transform[ports.Count];
            for (int i = 0; i < ports.Count; i++)
            {
                float z = ports[i];
                // The gun sits just outboard of the rail at her port's station, its muzzle clear of the side.
                float rail = HullShape.HalfWidthBlocks(definition, 1f, half > 0f ? z / half : 0f) * block + 0.05f;
                if (gunTemplate != null)
                {
                    Transform gun = i < guns.Count ? guns[i] : Instantiate(gunTemplate, gunTemplate.parent);
                    gun.name = sideName + " Cannon " + (i + 1);
                    gun.position = hull.transform.TransformPoint(new Vector3(side * rail, deck - 0.11f, z));
                }
                Transform muzzle = i < muzzles.Count ? muzzles[i] : new GameObject("Muzzle").transform;
                if (i >= muzzles.Count) muzzle.SetParent(muzzleParent, false);
                muzzle.position = hull.transform.TransformPoint(new Vector3(side * (rail + 0.61f), deck - 0.06f, z));
                result[i] = muzzle;
            }
            for (int i = ports.Count; i < guns.Count; i++) Destroy(guns[i].gameObject);
            for (int i = ports.Count; i < muzzles.Count; i++) Destroy(muzzles[i].gameObject);
            return result;
        }

        public void Shove(Vector3 worldOffset, float speedKept)
        {
            pendingShove += new Vector3(worldOffset.x, 0f, worldOffset.z);
            crashSpeedFactor = Mathf.Min(crashSpeedFactor, Mathf.Clamp01(speedKept));
        }
        public float HullFraction => self != null && self.TotalVoxels > 0
            ? (float)self.RemainingVoxels / self.TotalVoxels : 0f;

        public void Configure(ShipCombatTarget playerShip, ShipCombatTarget enemyShip,
            OceanWaves waves, ShipCustomization playerCustomization, Transform shipVisuals,
            Transform[] portCannons, Transform[] starboardCannons, Material projectileMaterial)
        {
            player = playerShip;
            self = enemyShip;
            ocean = waves;
            playerShipyard = playerCustomization;
            visualPivot = shipVisuals;
            portMuzzles = portCannons;
            starboardMuzzles = starboardCannons;
            cannonballMaterial = projectileMaterial;
            SetupReloadArrays();
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            SetupReloadArrays();
            RigMast();
        }

        /// <summary>Swaps the scene's placeholder pirate mast and sail for the low-poly rig the player's ship uses.
        /// Clones of an already-rigged template keep the rig they copied.</summary>
        private void RigMast()
        {
            if (visualPivot == null) return;
            VoxelHull hull = visualPivot.GetComponentInChildren<VoxelHull>(true);
            Transform oldMast = visualPivot.Find("Pirate Mast"), oldSail = visualPivot.Find("Pirate Sail");
            if (hull == null || hull.Definition == null || oldSail == null) return;
            if (hull.transform.Find("Pirate Rig") == null)
            {
                Renderer sail = oldSail.GetComponent<Renderer>();
                var rig = new GameObject("Pirate Rig").transform;
                rig.SetParent(hull.transform, false);
                rig.localPosition = new Vector3(0f, HullShape.DeckY(hull.Definition) - 0.1f, 0.3f);
                ShipEquipmentModels.Rig(rig, sail != null ? sail.sharedMaterial : null, hull.Definition);
            }
            oldSail.gameObject.SetActive(false);
            if (oldMast != null) oldMast.gameObject.SetActive(false);
        }

        private void SetupReloadArrays()
        {
            portReady = new float[portMuzzles != null ? portMuzzles.Length : 0];
            starboardReady = new float[starboardMuzzles != null ? starboardMuzzles.Length : 0];
        }

        private void FixedUpdate()
        {
            if (body == null || player == null || self == null || ocean == null) return;
            if (playerShipyard != null && playerShipyard.InShipyard)
            {
                state = EnemyState.Waiting;
                return;
            }
            if (self.RemainingVoxels <= 0)
            {
                state = EnemyState.Defeated;
                return;
            }
            if (player.RemainingVoxels <= 0)
            {
                state = EnemyState.Waiting;
                return;
            }

            Vector3 toPlayer = player.transform.position - body.position;
            toPlayer.y = 0f;
            float distance = toPlayer.magnitude;
            float dt = Time.fixedDeltaTime;
            TrackPlayerVelocity(dt);

            if (distance > detectionRange)
            {
                state = EnemyState.Waiting;
                float heading = body.rotation.eulerAngles.y;
                if (patrolEnabled)
                {
                    patrolPhase += dt * 0.08f;
                    Vector3 waypoint = patrolOrigin + new Vector3(Mathf.Sin(patrolPhase), 0f,
                        Mathf.Cos(patrolPhase)) * 12f;
                    Vector3 direction = waypoint - body.position;
                    heading = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                }
                FollowOcean(dt, patrolEnabled ? speed * 0.45f : 0f, heading);
                return;
            }

            float targetHeading = Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg;
            float course = targetHeading;
            float throttle = 0f;
            bool inAttackBand = distance >= closeRange && distance <= approachRange;

            if (HullFraction < retreatAtHullFraction)
            {
                state = EnemyState.Retreating;
                course = targetHeading + 180f;
                throttle = speed;
            }
            else if (distance > approachRange)
            {
                state = EnemyState.Pursuing;
                course = targetHeading;
                throttle = speed;
            }
            else if (distance < closeRange)
            {
                state = EnemyState.Repositioning;
                course = targetHeading + 180f;
                throttle = speed * 0.75f;
            }
            else
            {
                if (state != EnemyState.Broadside)
                {
                    float starboardCourse = targetHeading - 90f;
                    float portCourse = targetHeading + 90f;
                    preferredSide = Mathf.Abs(Mathf.DeltaAngle(body.rotation.eulerAngles.y, starboardCourse)) <=
                        Mathf.Abs(Mathf.DeltaAngle(body.rotation.eulerAngles.y, portCourse)) ? 1 : -1;
                }
                state = EnemyState.Broadside;
                course = targetHeading + (preferredSide == 1 ? -90f : 90f);
                throttle = speed * 0.15f;
            }

            if (!Helmed) { throttle = 0f; course = body.rotation.eulerAngles.y; }
            FollowOcean(dt, throttle, course);
            if (!CrewGunnery && inAttackBand && state == EnemyState.Broadside && Time.time >= nextFireAllowedAt)
                TryFireBroadside(distance);
        }

        private void TrackPlayerVelocity(float dt)
        {
            Vector3 now = player.transform.position;
            if (targetPositionSet && dt > 0f)
            {
                Vector3 sample = (now - previousTargetPosition) / dt;
                sample.y = 0f;
                // Smooth rapid direction changes so shots remain fair on mobile.
                targetVelocity = Vector3.Lerp(targetVelocity, sample, 0.2f);
            }
            previousTargetPosition = now;
            targetPositionSet = true;
        }

        private void FollowOcean(float dt, float forwardSpeed, float heading)
        {
            BoatshipsSeaPace.KeepWay(ref currentSpeed, ref paceApplied);
            float yaw = Mathf.MoveTowardsAngle(body.rotation.eulerAngles.y, heading, turnRate * classTurning * BoatshipsSeaPace.TurnScale * dt);
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            crashSpeedFactor = Mathf.MoveTowards(crashSpeedFactor, 1f, CrashRecoveryPerSecond * dt);
            currentSpeed = Mathf.MoveTowards(currentSpeed, forwardSpeed * classSpeed * BoatshipsSeaPace.SpeedScale, Acceleration * dt);
            planarVelocity = (rotation * Vector3.forward) * currentSpeed * crashSpeedFactor;
            Vector3 p = body.position + planarVelocity * dt + pendingShove;
            pendingShove = Vector3.zero;
            float targetY = ocean.SampleHeight(p.x, p.z, Time.fixedTime) + heightAboveWaves + classFloat;
            p.y = Mathf.Lerp(p.y, targetY, 1f - Mathf.Exp(-6f * dt));
            body.MoveRotation(rotation);
            body.MovePosition(p);
        }

        private void TryFireBroadside(float distance)
        {
            if (distance > fireRange) return;
            Vector3 towardPlayer = player.transform.position - transform.position;
            towardPlayer.y = 0f;
            if (towardPlayer.sqrMagnitude < 0.01f) return;

            Vector3 broadsideDirection = transform.right * preferredSide;
            float angle = Vector3.Angle(broadsideDirection, towardPlayer);
            if (angle > broadsideTolerance) return;

            Transform[] muzzles = preferredSide == 1 ? starboardMuzzles : portMuzzles;
            float[] ready = preferredSide == 1 ? starboardReady : portReady;
            if (muzzles == null || ready == null) return;

            int shots = 0;
            for (int i = 0; i < muzzles.Length && i < ready.Length; i++)
            {
                Transform muzzle = muzzles[i];
                if (muzzle == null || Time.time < ready[i]) continue;
                if (!TryFindBallisticVelocity(muzzle.position, out Vector3 velocity)) continue;

                BoatshipsProjectile projectile = BoatshipsProjectile.Spawn(muzzle.position, cannonballMaterial);
                projectile.Launch(velocity, self, ocean, damage, impactRadius, shotGravity);
                ready[i] = Time.time + reloadSeconds;
                shots++;
            }
            if (shots > 0) nextFireAllowedAt = Time.time + 0.15f;
        }

        private bool TryFindBallisticVelocity(Vector3 muzzle, out Vector3 velocity)
        {
            velocity = Vector3.zero;
            Vector3 delta = player.transform.position - muzzle;
            Vector3 flat = Vector3.ProjectOnPlane(delta, Vector3.up);
            float d = flat.magnitude;
            if (d < 0.1f || d > fireRange) return false;

            // Approximate moving-target lead, capped to avoid overly precise AI.
            float flightTime = d / Mathf.Max(1f, muzzleSpeed * 0.88f);
            Vector3 prediction = player.transform.position +
                Vector3.ClampMagnitude(targetVelocity * flightTime * 0.7f, 2.5f);
            delta = prediction - muzzle;
            flat = Vector3.ProjectOnPlane(delta, Vector3.up);
            d = flat.magnitude;
            if (d < 0.1f) return false;

            float v2 = muzzleSpeed * muzzleSpeed;
            float g = shotGravity;
            float discriminant = v2 * v2 - g * (g * d * d + 2f * delta.y * v2);
            if (discriminant < 0f) return false;
            float tangent = (v2 - Mathf.Sqrt(discriminant)) / (g * d);
            float elevation = Mathf.Atan(tangent);
            if (elevation < -0.06f || elevation > 0.80f) return false;
            Vector3 horizontalDirection = flat / d;
            velocity = muzzleSpeed * (horizontalDirection * Mathf.Cos(elevation) +
                Vector3.up * Mathf.Sin(elevation));
            return true;
        }

        private void LateUpdate()
        {
            if (visualPivot == null || ocean == null) return;
            Vector3 p = transform.position;
            Vector3 f = transform.forward * 1.5f;
            Vector3 r = transform.right * 1.5f;
            float t = Time.time;
            float pitch = -Mathf.Atan2(
                ocean.SampleHeight(p.x + f.x, p.z + f.z, t) -
                ocean.SampleHeight(p.x - f.x, p.z - f.z, t), 3f) * Mathf.Rad2Deg;
            float roll = Mathf.Atan2(
                ocean.SampleHeight(p.x + r.x, p.z + r.z, t) -
                ocean.SampleHeight(p.x - r.x, p.z - r.z, t), 3f) * Mathf.Rad2Deg;
            Quaternion tilt = Quaternion.Euler(Mathf.Clamp(pitch, -12f, 12f), 0f,
                Mathf.Clamp(roll, -12f, 12f));
            visualPivot.localRotation = Quaternion.Slerp(visualPivot.localRotation, tilt,
                1f - Mathf.Exp(-5f * Time.deltaTime));
        }
    }
}

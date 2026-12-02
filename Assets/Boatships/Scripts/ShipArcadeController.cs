using UnityEngine;
using UnityEngine.InputSystem;

namespace Boatships
{
    /// <summary>
    /// Prototype arcade navigation and visual buoyancy. The kinematic body is
    /// deliberate: proper collisions and physics-based sinking come later.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ShipArcadeController : MonoBehaviour, IShipCrashBody
    {
        [SerializeField] private OceanWaves ocean;
        [SerializeField] private VirtualJoystick moveJoystick;
        [SerializeField] private Transform visualPivot;

        [Header("Arcade Motion")]
        [SerializeField] private float forwardSpeed = 9f;
        [SerializeField] private float reverseSpeed = 3.5f;
        [SerializeField] private float turningSpeedDeg = 105f;
        [SerializeField] private float acceleration = 16f;
        [SerializeField] private float deceleration = 11f;

        [Header("Wave Following")]
        [SerializeField] private float floatOffset = 0.55f;
        [SerializeField] private float waterFollowSpeed = 7f;
        [SerializeField] private float tiltFollowSpeed = 5f;
        [SerializeField] private float tiltSampleDistance = 1.5f;

        private Rigidbody body;
        private float currentSpeed;
        private Vector3 pendingShove;

        // Optional M13 crew modifiers; defaults preserve baseline arcade controls.
        public float CrewSpeedMultiplier { get; set; } = 1f;
        public float CrewTurnMultiplier { get; set; } = 1f;
        public float UpgradeSpeedMultiplier { get; set; } = 1f;
        public float HullSpeedMultiplier { get; set; } = 1f;
        public float HullDraft { get; set; }
        /// <summary>An overloaded hold slows the ship (set by the inventory).</summary>
        public float CargoSpeedMultiplier { get; set; } = 1f;
        /// <summary>How the ship's vessel class sails compared with the classic sloop (see BoatshipsRegionalHulls).</summary>
        public float ClassSpeedMultiplier { get; set; } = 1f;
        public float ClassTurnMultiplier { get; set; } = 1f;
        /// <summary>How quickly her class gathers and loses way: big ships carry their momentum.</summary>
        public float ClassAccelerationMultiplier { get; set; } = 1f;
        /// <summary>How much higher (or lower) than the sloop her class rides, in metres.</summary>
        public float ClassFloatOffset { get; set; }
        /// <summary>How well she is worked with the hands aboard (1 = fully manned; see BoatshipsRegionalHulls.ManningFactor).</summary>
        public float ManningMultiplier { get; set; } = 1f;

        /// <summary>First-person sailing: the helm and sails drive the ship instead of WASD.
        /// Throttle is the sail setting (-0.35 backing … 1 full sail) and persists when nobody is at the wheel.</summary>
        public bool ExternalControl { get; set; }
        public float ExternalThrottle { get; set; }
        public float ExternalRudder { get; set; }
        public float CurrentSpeed => currentSpeed;
        public Vector3 PlanarVelocity => FlatDirection(transform.forward) * currentSpeed;

        public void Shove(Vector3 worldOffset, float speedKept)
        {
            pendingShove += new Vector3(worldOffset.x, 0f, worldOffset.z);
            currentSpeed *= Mathf.Clamp01(speedKept);
        }

        private static Vector3 FlatDirection(Vector3 direction)
        {
            direction.y = 0f;
            return direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector3.forward;
        }

        public OceanWaves Ocean { set => ocean = value; }
        public VirtualJoystick Joystick { set => moveJoystick = value; }
        public Transform VisualPivot { set => visualPivot = value; }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            // PC build: the on-screen touch stick from the prototype scenes is never shown.
            if (moveJoystick != null) moveJoystick.gameObject.SetActive(false);
        }

        private Vector2 ReadMoveInput()
        {
            // WASD steers; the arrow keys are reserved for cannon aim (WeaponGroupCombat).
            if (ExternalControl) return new Vector2(Mathf.Clamp(ExternalRudder, -1f, 1f), Mathf.Clamp(ExternalThrottle, -1f, 1f));
            // Captain away from the helm (walking the deck, manning a gun): she holds her course and sail.
            if (BoatshipsFirstPerson.OnFoot)
            {
                if (!holdingCourse)
                {
                    holdingCourse = true;
                    float top = forwardSpeed * Mathf.Max(0.1f, UpgradeSpeedMultiplier * HullSpeedMultiplier * ClassSpeedMultiplier * Manning);
                    heldThrottle = Mathf.Clamp(currentSpeed / top, -1f, 1f);
                }
                return new Vector2(0f, heldThrottle);
            }
            holdingCourse = false;
            Keyboard kb = Keyboard.current;
            if (kb == null || BoatshipsUI.Typing) return Vector2.zero;

            float x = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
            float y = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
            return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
        }

        private float heldThrottle;
        private bool holdingCourse;

        private float Manning => Mathf.Clamp(ManningMultiplier, 0.5f, 1f);

        private void FixedUpdate()
        {
            Vector2 input = ReadMoveInput();
            float targetSpeed = input.y >= 0f
                ? input.y * forwardSpeed * Mathf.Clamp(CrewSpeedMultiplier, 0.5f, 1.5f)
                : input.y * reverseSpeed * Mathf.Clamp(CrewSpeedMultiplier, 0.5f, 1.5f);
            float speedChange = (Mathf.Abs(input.y) > 0.01f ? acceleration : deceleration) *
                Mathf.Clamp(ClassAccelerationMultiplier, 0.2f, 2f) * Manning;
            targetSpeed *= UpgradeSpeedMultiplier * HullSpeedMultiplier * ClassSpeedMultiplier * Manning * Mathf.Clamp(CargoSpeedMultiplier, 0.3f, 1f);
            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, speedChange * Time.fixedDeltaTime);

            Quaternion yaw = body.rotation * Quaternion.Euler(
                0f, input.x * turningSpeedDeg * Mathf.Clamp(CrewTurnMultiplier, 0.5f, 1.5f) * ClassTurnMultiplier * Manning * Time.fixedDeltaTime, 0f);

            Vector3 next = body.position + (yaw * Vector3.forward) * currentSpeed * Time.fixedDeltaTime + pendingShove;
            pendingShove = Vector3.zero;
            float waterHeight = ocean != null ? ocean.SampleHeight(next.x, next.z, Time.fixedTime) : 0f;
            float follow = 1f - Mathf.Exp(-waterFollowSpeed * Time.fixedDeltaTime);
            next.y = Mathf.Lerp(body.position.y, waterHeight + floatOffset + ClassFloatOffset - HullDraft, follow);

            body.MoveRotation(yaw);
            body.MovePosition(next);
        }

        private void LateUpdate()
        {
            if (ocean == null || visualPivot == null) return;

            Vector3 p = transform.position;
            Vector3 f = transform.forward * tiltSampleDistance;
            Vector3 r = transform.right * tiltSampleDistance;
            float time = Time.time;

            float front = ocean.SampleHeight(p.x + f.x, p.z + f.z, time);
            float back = ocean.SampleHeight(p.x - f.x, p.z - f.z, time);
            float right = ocean.SampleHeight(p.x + r.x, p.z + r.z, time);
            float left = ocean.SampleHeight(p.x - r.x, p.z - r.z, time);

            float pitch = -Mathf.Atan2(front - back, tiltSampleDistance * 2f) * Mathf.Rad2Deg;
            float roll = Mathf.Atan2(right - left, tiltSampleDistance * 2f) * Mathf.Rad2Deg;
            Quaternion tilt = Quaternion.Euler(
                Mathf.Clamp(pitch, -12f, 12f), 0f, Mathf.Clamp(roll, -12f, 12f));
            float blend = 1f - Mathf.Exp(-tiltFollowSpeed * Time.deltaTime);
            visualPivot.localRotation = Quaternion.Slerp(visualPivot.localRotation, tilt, blend);
        }
    }
}

using System;
using UnityEngine;

namespace Boatships
{
    /// <summary>Where the anchor is: stowed at the bow, falling, swinging her round, holding her, or being weighed.</summary>
    public enum AnchorState { Stowed, Falling, Swinging, Holding, Weighing }

    /// <summary>What the anchor does to the ship over one physics step.</summary>
    public readonly struct AnchorPull
    {
        /// <summary>The anchor has her: her sails and rudder do nothing, and she goes only where the anchor lets her.</summary>
        public readonly bool Held;
        /// <summary>Her speed through the water after the anchor's drag (ahead positive).</summary>
        public readonly float Speed;
        /// <summary>Degrees she swings round this step, to starboard when positive.</summary>
        public readonly float Yaw;
        /// <summary>Swinging round on the anchor: she skids on along her old course while her bow comes round.</summary>
        public readonly bool Sliding;

        public AnchorPull(bool held, float speed, float yaw, bool sliding)
        {
            Held = held; Speed = speed; Yaw = yaw; Sliding = sliding;
        }

        /// <summary>The anchor is up or still falling: she sails as her helm and sails take her.</summary>
        public static AnchorPull Free(float speed) => new AnchorPull(false, speed, 0f, false);
    }

    /// <summary>The flagship's two bower anchors. Let go with the helm amidships, an anchor falls, bites and brings her up
    /// where she lies, so she cannot sail away while her captain leaves the wheel or goes ashore. Let go with the helm hard
    /// over while she has good way on, the anchor on that bow snubs her round in a skidding handbrake turn: the anchor
    /// turn, for bringing a broadside to bear in a hurry. Either way she then rides at anchor until the crew weigh it,
    /// a few seconds' heaving at the capstan. Pure rules with no scene objects, so Edit Mode tests can cover them.</summary>
    public sealed class BoatshipsAnchor
    {
        /// <summary>Seconds from letting go until the anchor finds the bottom and bites.</summary>
        public const float FallSeconds = 1.2f;
        /// <summary>Seconds the crew heave at the capstan to weigh it.</summary>
        public const float WeighSeconds = 4f;
        /// <summary>Seconds an anchor turn lasts, from the bite until she lies at rest.</summary>
        public const float SwingSeconds = 3.5f;
        /// <summary>Seconds an anchor that bites without swinging her takes to bring her up from full speed.</summary>
        public const float BringUpSeconds = 1.5f;
        /// <summary>Share of her full speed she must be making for the anchor to swing her; slower, it only stops her.</summary>
        public const float SwingWay = 0.3f;
        /// <summary>How far an anchor turn brings her round: a quarter turn with the least way, nearly about at full speed.</summary>
        public const float SmallestSwingDegrees = 90f;
        public const float LargestSwingDegrees = 170f;
        /// <summary>How far over the helm must be when the anchor is let go for it to swing her.</summary>
        public const float HelmOverToSwing = 0.3f;

        private float timer;
        private int swingDirection;
        private float swingDegrees;
        private float swingEntrySpeed;

        /// <summary>Raised whenever the anchor changes state.</summary>
        public event Action<AnchorState> StateChanged;

        public AnchorState State { get; private set; }
        /// <summary>The bower that was let go: -1 the port anchor, 1 the starboard one (the one let go when the helm is amidships).</summary>
        public int Side { get; private set; } = 1;
        /// <summary>Which way an anchor turn swings her: -1 to port, 1 to starboard, 0 when the anchor was let go straight.</summary>
        public int SwingDirection => swingDirection;
        public bool Down => State != AnchorState.Stowed;
        /// <summary>How far the anchor is through falling, swinging or weighing (0 to 1); 1 while it holds.</summary>
        public float Progress =>
            State == AnchorState.Falling ? Mathf.Clamp01(timer / FallSeconds) :
            State == AnchorState.Swinging ? Mathf.Clamp01(timer / SwingSeconds) :
            State == AnchorState.Weighing ? Mathf.Clamp01(timer / WeighSeconds) :
            State == AnchorState.Holding ? 1f : 0f;

        /// <summary>Lets go a bower. With <paramref name="helm"/> hard over (beyond <see cref="HelmOverToSwing"/>) the anchor
        /// on that bow goes, and swings her round to that side if she has the way. False if an anchor is already down.</summary>
        public bool LetGo(float helm)
        {
            if (State != AnchorState.Stowed) return false;
            swingDirection = helm >= HelmOverToSwing ? 1 : helm <= -HelmOverToSwing ? -1 : 0;
            Side = swingDirection != 0 ? swingDirection : 1;
            Enter(AnchorState.Falling);
            return true;
        }

        /// <summary>Sets the crew heaving at the capstan. Only once the anchor has brought her up; false otherwise.</summary>
        public bool Weigh()
        {
            if (State != AnchorState.Holding) return false;
            Enter(AnchorState.Weighing);
            return true;
        }

        /// <summary>Back in its stowage at once, as when she leaves for the world map.</summary>
        public void Stow()
        {
            swingDirection = 0;
            if (State != AnchorState.Stowed) Enter(AnchorState.Stowed);
        }

        /// <summary>Advances the anchor by one step and says what it does to a ship making <paramref name="speed"/>
        /// (ahead positive) whose full speed is <paramref name="fullSpeed"/>.</summary>
        public AnchorPull Step(float deltaTime, float speed, float fullSpeed)
        {
            if (State == AnchorState.Stowed) return AnchorPull.Free(speed);
            timer += deltaTime;
            if (State == AnchorState.Falling)
            {
                if (timer < FallSeconds) return AnchorPull.Free(speed);
                Bite(speed, fullSpeed);
            }
            if (State == AnchorState.Swinging) return Swing(deltaTime);
            if (State == AnchorState.Weighing && timer >= WeighSeconds)
            {
                Enter(AnchorState.Stowed);
                return AnchorPull.Free(speed);
            }
            float bringUpPerSecond = Mathf.Max(0.1f, fullSpeed) / BringUpSeconds;
            return new AnchorPull(true, Mathf.MoveTowards(speed, 0f, bringUpPerSecond * deltaTime), 0f, false);
        }

        private void Bite(float speed, float fullSpeed)
        {
            float way = fullSpeed > 0.01f ? speed / fullSpeed : 0f;
            if (swingDirection == 0 || way < SwingWay) { Enter(AnchorState.Holding); return; }
            swingDegrees = Mathf.Lerp(SmallestSwingDegrees, LargestSwingDegrees, Mathf.InverseLerp(SwingWay, 1f, way));
            swingEntrySpeed = speed;
            Enter(AnchorState.Swinging);
        }

        /// <summary>The bow comes round fastest the moment the cable snubs, and her turn and her way die away together, so
        /// she ends the turn at rest, held, the full swing further round whatever the step length.</summary>
        private AnchorPull Swing(float deltaTime)
        {
            float before = Mathf.Clamp(timer - deltaTime, 0f, SwingSeconds);
            float after = Mathf.Min(timer, SwingSeconds);
            float yaw = swingDirection * (SwungBy(after) - SwungBy(before));
            float speed = swingEntrySpeed * (1f - after / SwingSeconds);
            if (timer >= SwingSeconds) Enter(AnchorState.Holding);
            return new AnchorPull(true, speed, yaw, true);
        }

        /// <summary>Degrees swung <paramref name="seconds"/> into the turn, with the turn rate falling evenly to nothing.</summary>
        private float SwungBy(float seconds)
        {
            float remaining = 1f - Mathf.Clamp01(seconds / SwingSeconds);
            return swingDegrees * (1f - remaining * remaining);
        }

        private void Enter(AnchorState next)
        {
            State = next;
            timer = 0f;
            StateChanged?.Invoke(next);
        }
    }
}

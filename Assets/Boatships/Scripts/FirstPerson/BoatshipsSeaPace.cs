using UnityEngine;

namespace Boatships
{
    /// <summary>How fast ships sail in the current view. The command view keeps its brisk arcade pace, but seen from a
    /// deck that pace is absurd: a sloop covered two hull lengths a second and spun right round in under four. While the
    /// captain is aboard (or ashore) in first person, every ship in the scene sails at a realistic pace instead: a quarter
    /// of the speed, gathering and losing way over many seconds, and turning slowly, and only with way on her.</summary>
    public static class BoatshipsSeaPace
    {
        /// <summary>First-person speed against the arcade pace: a sloop under full sail makes 2.25 m/s, about half her
        /// length a second, and at half sail (the usual fighting sail) a walking pace.</summary>
        public const float FirstPersonSpeedScale = 0.25f;
        /// <summary>First-person turning against the arcade pace: about 16° a second with the helm hard over, so a
        /// sloop at full speed turns in a circle under four hull lengths across.</summary>
        public const float FirstPersonTurnScale = 0.15f;
        /// <summary>Seconds a sloop takes to gather full way from a standstill under full sail, in first person.</summary>
        public const float FirstPersonSecondsToFullWay = 12f;
        /// <summary>Seconds a sloop carries her way after the sails are furled, in first person.</summary>
        public const float FirstPersonSecondsToLoseWay = 18f;

        /// <summary>True while the captain is in first person, aboard or ashore.</summary>
        public static bool FirstPerson => BoatshipsFirstPerson.OnFoot;
        /// <summary>Speed against the command view's arcade pace (1 there).</summary>
        public static float SpeedScale => FirstPerson ? FirstPersonSpeedScale : 1f;
        /// <summary>Turning against the command view's arcade pace (1 there).</summary>
        public static float TurnScale => FirstPerson ? FirstPersonTurnScale : 1f;

        /// <summary>A speed at the current pace as it would be at the arcade pace, so rules tuned there (how hard a
        /// crash or a grounding is) judge a first-person ram the same as one seen from the command view.</summary>
        public static float AtArcadePace(float speed) => speed / SpeedScale;

        /// <summary>Carries a ship's way across a change of view: a ship at full sail in the command view is at full
        /// sail in first person, not suddenly racing (or crawling) until her sails catch up.</summary>
        public static void KeepWay(ref float speed, ref float scaleApplied)
        {
            float scale = SpeedScale;
            if (Mathf.Approximately(scale, scaleApplied)) return;
            if (scaleApplied > 0f) speed *= scale / scaleApplied;
            scaleApplied = scale;
        }
    }
}

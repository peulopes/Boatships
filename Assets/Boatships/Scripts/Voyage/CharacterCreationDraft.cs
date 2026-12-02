using System;
using UnityEngine;

namespace Boatships
{
    /// <summary>The steps of character creation, in order.</summary>
    public enum CreationStep { Homeland = 0, Background = 1, Skills = 2, Colours = 3, Name = 4 }

    /// <summary>The choices made so far in character creation and the rules for changing them: the free skill points,
    /// the starting skill cap, and which steps can be reached (only steps already visited, so every value on a skipped
    /// step has been seen). Plain C#, so the rules are covered by EditMode tests.</summary>
    public sealed class CharacterCreationDraft
    {
        public const int FreePoints = 5;
        public const int SkillCap = 6;
        public const int MaxNameLength = 22;
        public const int StepCount = 5;
        public const int ColourCount = 6;

        private readonly int[] allocated = new int[CharacterProfile.SkillCount];

        public CreationStep Step { get; private set; }
        /// <summary>The furthest step reached; steps up to it can be revisited.</summary>
        public CreationStep Furthest { get; private set; }
        public HomeRegion Home { get; set; } = HomeRegion.MerchantLeague;
        public CharacterBackground Background { get; private set; } = CharacterBackground.MerchantsChild;
        public int SailColour { get; private set; }
        public int FlagColour { get; private set; }
        public string Name { get; set; } = "";

        public bool IsFirstStep => Step == CreationStep.Homeland;
        public bool IsLastStep => Step == CreationStep.Name;
        public string TrimmedName => Name != null ? Name.Trim() : "";
        public bool HasName => TrimmedName.Length > 0;

        public int Remaining
        {
            get
            {
                int used = 0;
                foreach (int points in allocated) used += points;
                return FreePoints - used;
            }
        }

        /// <summary>Starts over at the first step with the default choices.</summary>
        public void Reset()
        {
            Step = Furthest = CreationStep.Homeland;
            Home = HomeRegion.MerchantLeague;
            Background = CharacterBackground.MerchantsChild;
            SailColour = FlagColour = 0;
            Name = "";
            Array.Clear(allocated, 0, allocated.Length);
        }

        // ───────────────────────────── Steps ─────────────────────────────

        public bool CanVisit(CreationStep step) => step >= CreationStep.Homeland && step <= Furthest;

        public bool GoTo(CreationStep step)
        {
            if (!CanVisit(step)) return false;
            Step = step;
            return true;
        }

        public bool Next()
        {
            if (IsLastStep) return false;
            Step++;
            if (Step > Furthest) Furthest = Step;
            return true;
        }

        public bool Previous()
        {
            if (IsFirstStep) return false;
            Step--;
            return true;
        }

        // ───────────────────────────── Choices ─────────────────────────────

        /// <summary>Switches background, giving back any points that would now lift a skill past the cap.</summary>
        public void ChooseBackground(CharacterBackground chosen)
        {
            Background = chosen;
            for (int i = 0; i < allocated.Length; i++)
                allocated[i] = Mathf.Clamp(allocated[i], 0, Mathf.Max(0, SkillCap - BaseSkill(i)));
        }

        public void ChooseSailColour(int index) => SailColour = Mathf.Clamp(index, 0, ColourCount - 1);
        public void ChooseFlagColour(int index) => FlagColour = Mathf.Clamp(index, 0, ColourCount - 1);

        /// <summary>The level a background gives a skill before any points are spent.</summary>
        public int BaseSkill(int skill) => CharacterBackgrounds.Get(Background).SkillBonus[skill];
        public int Allocated(int skill) => allocated[skill];
        public int SkillTotal(int skill) => BaseSkill(skill) + allocated[skill];
        public bool CanRaise(int skill) => Remaining > 0 && SkillTotal(skill) < SkillCap;
        public bool CanLower(int skill) => allocated[skill] > 0;

        /// <summary>Spends (+1) or refunds (−1) a point. Returns false when the rules forbid it.</summary>
        public bool ChangeSkill(int skill, int delta)
        {
            if (skill < 0 || skill >= allocated.Length || delta == 0) return false;
            if (delta > 0 ? !CanRaise(skill) : !CanLower(skill)) return false;
            allocated[skill] += delta > 0 ? 1 : -1;
            return true;
        }

        /// <summary>The finished character, using the colour palettes the screen offered.</summary>
        public CharacterProfile ToProfile(Color[] sailColours, Color[] flagColours)
        {
            var profile = new CharacterProfile
            {
                name = TrimmedName,
                background = Background,
                home = Home,
                sailColor = sailColours[SailColour],
                flagColor = flagColours[FlagColour],
                ownsShip = CharacterBackgrounds.Get(Background).Ship
            };
            for (int i = 0; i < CharacterProfile.SkillCount; i++) profile.skills[i] = SkillTotal(i);
            return profile;
        }
    }
}

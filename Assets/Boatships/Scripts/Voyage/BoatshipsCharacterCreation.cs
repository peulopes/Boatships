using System;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Boatships
{
    /// <summary>New-game character creation as a five-step stepper, after Mount &amp; Blade: homeland, upbringing,
    /// skills, colours, then name. Each page slides in from the side it comes from; the Captain's Log beside it says
    /// what the current choice means, sums up the captain so far and shows the sloop in her colours. Next and Back
    /// (Enter and Esc) walk the steps, and any step already reached can be clicked. The rules are in
    /// <see cref="CharacterCreationDraft"/>.</summary>
    public sealed class BoatshipsCharacterCreation : MonoBehaviour
    {
        public const int FreePoints = CharacterCreationDraft.FreePoints;
        public const int CreationCap = CharacterCreationDraft.SkillCap;
        private const float PageSlide = 90f;
        private const int HomelandCount = 3;

        private static readonly string[] StepNames = { "Homeland", "Upbringing", "Skills", "Colours", "Name" };
        private static readonly string[] StepTitles =
            { "Where were you born?", "How were you raised?", "What have you learned?", "What colours will you fly?", "What do they call you?" };
        private static readonly string[] StepHints =
        {
            "Your home waters decide the harbour where your story begins.",
            "Your upbringing sets your purse, your first ship (if any) and the skills you start with.",
            "Spend your free points. No skill can start above " + CharacterCreationDraft.SkillCap + ".",
            "Your sails and flag are how the sea will know you, and how you are marked on the world map.",
            "Choose a name, check your Captain's Log, and begin your story."
        };
        private static readonly string[] HomelandSubtitles =
            { "Rich trading ports", "The Crown's fortified harbours", "Lawless havens beyond the Crown's reach" };
        private static readonly string[] HomelandBlurbs =
        {
            "Counting-houses and crowded wharves. League ports grow rich on trade, and their merchants remember a friendly flag.",
            "Stone forts and drilled crews. Crown harbours are safe and orderly, and the Navy keeps the sea lanes clear of pirates.",
            "No crown, no tariffs, few questions. The Free Ports welcome smugglers, privateers and anyone who pays in coin."
        };
        private static readonly string[] SkillHelp =
        {
            "Faster world-map travel, better escapes and a wider sighting range.",
            "More cannon damage in battle. Pays well as a gunner's mate.",
            "Wins fights aboard ships you work on. Pays well as a marine.",
            "Cheaper stores, fares and ships. Pays well as a purser.",
            "Pirates hesitate to attack you, and every job pays a little more."
        };
        private static readonly Color[] SailColors =
        {
            new Color(0.95f, 0.9f, 0.72f), new Color(0.97f, 0.97f, 0.97f), new Color(0.7f, 0.12f, 0.12f),
            new Color(0.15f, 0.22f, 0.45f), new Color(0.14f, 0.14f, 0.15f), new Color(0.2f, 0.45f, 0.3f)
        };
        private static readonly string[] SailNames = { "Canvas", "White", "Crimson", "Navy blue", "Black", "Green" };
        private static readonly Color[] FlagColors =
        {
            new Color(0.95f, 0.75f, 0.2f), new Color(0.85f, 0.15f, 0.15f), new Color(0.2f, 0.42f, 0.95f),
            new Color(0.1f, 0.1f, 0.1f), new Color(0.97f, 0.97f, 0.97f), new Color(0.55f, 0.25f, 0.65f)
        };
        private static readonly string[] FlagNames = { "Gold", "Red", "Blue", "Black", "White", "Purple" };
        private static readonly string[] RandomNames =
        {
            "Anne Halyard", "Edmund Reef", "Isla Storm", "Corin Vale", "Mara Blackwood", "Silas Drake",
            "Tamsin Gale", "Bram Marsh", "Wren Cross", "Elin Stern", "Jules Harbour", "Rosa Kestrel"
        };
        private static readonly Color PipEmpty = new Color(0f, 0f, 0f, 0.45f);
        private static readonly Color PipSpent = new Color(0.3f, 0.75f, 0.74f);

        private readonly CharacterCreationDraft draft = new CharacterCreationDraft();
        private readonly StringBuilder text = new StringBuilder(512);
        private readonly RectTransform[] pages = new RectTransform[CharacterCreationDraft.StepCount];
        private readonly Button[] homeButtons = new Button[HomelandCount];
        private readonly Image[] homeMarkers = new Image[HomelandCount];
        private readonly Text[] homeSubtitles = new Text[HomelandCount];
        private readonly Button[] backgroundButtons = new Button[5];
        private readonly Image[] backgroundMarkers = new Image[5];
        private readonly Text[] backgroundSubtitles = new Text[5];
        private readonly Text[] skillLabels = new Text[CharacterProfile.SkillCount];
        private readonly Button[] minusButtons = new Button[CharacterProfile.SkillCount];
        private readonly Button[] plusButtons = new Button[CharacterProfile.SkillCount];
        private readonly Image[,] skillPips = new Image[CharacterProfile.SkillCount, CharacterCreationDraft.SkillCap];
        private readonly Image[] sailMarkers = new Image[CharacterCreationDraft.ColourCount];
        private readonly Image[] flagMarkers = new Image[CharacterCreationDraft.ColourCount];
        private Canvas canvas;
        private BoatshipsStepper stepper;
        private Text pointsText;
        private Text sailName;
        private Text flagName;
        private InputField nameField;
        private RectTransform logContent;
        private Text logTitle;
        private Text logDetail;
        private Text logSummary;
        private RectTransform preview;
        private Image previewSail;
        private Image previewFlag;
        private Button backButton;
        private Button nextButton;
        private Text statusText;
        private Action onBack;
        private Func<CharacterProfile, string> onBegin;
        private bool allowBack;
        private bool submitting;
        private int advancedFrame = -1;

        public bool IsOpen => canvas != null && canvas.gameObject.activeSelf;
        /// <summary>The step on screen.</summary>
        public CreationStep CurrentStep => draft.Step;

        private void Awake()
        {
            Build();
            canvas.gameObject.SetActive(false);
            BoatshipsUIModals.Register(this, BoatshipsUILayer.CharacterCreation, () => IsOpen);
        }

        private void OnDestroy() => BoatshipsUIModals.Unregister(this);

        /// <summary>Shows the screen at its first step. onBegin receives the profile and returns an error message,
        /// or null on success. With <paramref name="allowBack"/>, Back on the first step closes it and calls back.</summary>
        public void Open(bool allowBack, Action back, Func<CharacterProfile, string> begin)
        {
            this.allowBack = allowBack; onBack = back; onBegin = begin; submitting = false;
            string keptName = nameField.text;
            draft.Reset();
            draft.Name = string.IsNullOrEmpty(keptName) ? RandomNames[UnityEngine.Random.Range(0, RandomNames.Length)] : keptName;
            nameField.text = draft.Name;
            statusText.text = "";
            canvas.gameObject.SetActive(true);
            BoatshipsUITween.FadeIn(canvas.transform, BoatshipsUITween.Standard);
            ShowStep(0);
        }

        public void Close() { if (canvas != null) canvas.gameObject.SetActive(false); }

        /// <summary>Editor play-validation helper: creates a captain of the given background straight away.</summary>
        public void BeginForTesting(CharacterBackground chosen)
        {
            draft.Reset();
            draft.ChooseBackground(chosen);
            nameField.text = "Test Captain";
            draft.Name = nameField.text;
            Begin();
        }

        // ───────────────────────────── Steps ─────────────────────────────

        private void Update()
        {
            if (!IsOpen) return;
            stepper.Animate(Time.unscaledTime);
            // The sloop rides a gentle swell in the log.
            preview.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 1.3f) * 3f);
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || submitting || !BoatshipsUIModals.KeysFor(BoatshipsUILayer.CharacterCreation)) return;
            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) Advance();
            else if (keyboard.escapeKey.wasPressedThisFrame) Retreat();
            else ChooseByNumber(keyboard);
        }

        private void ChooseByNumber(Keyboard keyboard)
        {
            int options = draft.Step == CreationStep.Homeland ? HomelandCount :
                draft.Step == CreationStep.Background ? backgroundButtons.Length : 0;
            for (int i = 0; i < options; i++)
            {
                if (!keyboard[Key.Digit1 + i].wasPressedThisFrame) continue;
                (draft.Step == CreationStep.Homeland ? homeButtons[i] : backgroundButtons[i]).onClick.Invoke();
                return;
            }
        }

        /// <summary>Next, or Begin on the last step. Enter in the name field and Enter on the page can land on the
        /// same frame; only the first counts.</summary>
        private void Advance()
        {
            if (Time.frameCount == advancedFrame) return;
            advancedFrame = Time.frameCount;
            if (draft.IsLastStep) { Begin(); return; }
            draft.Next();
            ShowStep(1);
        }

        private void Retreat()
        {
            if (draft.Previous()) { ShowStep(-1); return; }
            if (!allowBack) return;
            Close();
            onBack?.Invoke();
        }

        private void VisitStep(int step)
        {
            var target = (CreationStep)step;
            if (target == draft.Step) return;
            int direction = target > draft.Step ? 1 : -1;
            if (draft.GoTo(target)) ShowStep(direction);
        }

        /// <summary>Shows the current page, sliding in from the right (forward) or left (back); 0 for no slide.</summary>
        private void ShowStep(int direction)
        {
            int current = (int)draft.Step;
            for (int i = 0; i < pages.Length; i++) pages[i].gameObject.SetActive(i == current);
            if (direction != 0) BoatshipsUITween.Slide(pages[current], new Vector2(PageSlide * direction, 0f));
            BoatshipsUITween.FadeIn(logContent, BoatshipsUITween.Quick);
            statusText.text = "";
            Refresh();
        }

        // ───────────────────────────── Choices ─────────────────────────────

        private void ChooseHome(int index)
        {
            draft.Home = (HomeRegion)index;
            BoatshipsUITween.FadeIn(logContent, BoatshipsUITween.Quick);
            Refresh();
        }

        private void ChooseBackground(int index)
        {
            draft.ChooseBackground(CharacterBackgrounds.All[index]);
            BoatshipsUITween.FadeIn(logContent, BoatshipsUITween.Quick);
            Refresh();
        }

        private void ChangeSkill(int skill, int delta) { if (draft.ChangeSkill(skill, delta)) Refresh(); }

        private void ChooseSail(int index) { draft.ChooseSailColour(index); BoatshipsUITween.Bump(preview); Refresh(); }

        private void ChooseFlag(int index) { draft.ChooseFlagColour(index); BoatshipsUITween.Bump(preview); Refresh(); }

        private void RandomName()
        {
            nameField.text = RandomNames[UnityEngine.Random.Range(0, RandomNames.Length)];
            draft.Name = nameField.text;
            Refresh();
        }

        private void OnNameChanged(string value) { draft.Name = value; Refresh(); }

        private void OnNameSubmitted(string value)
        {
            draft.Name = value;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)) Advance();
        }

        private void Begin()
        {
            if (submitting) return;
            draft.Name = nameField.text;
            if (!draft.HasName) { statusText.text = "Enter a name for your captain."; return; }
            CharacterProfile profile = draft.ToProfile(SailColors, FlagColors);
            submitting = true;
            nextButton.interactable = false;
            string error = onBegin != null ? onBegin(profile) : "Character creation is not connected.";
            if (error == null) { statusText.text = "Preparing your world…"; return; }
            submitting = false;
            nextButton.interactable = true;
            statusText.text = error;
        }

        // ───────────────────────────── Showing state ─────────────────────────────

        private void Refresh()
        {
            stepper.Show((int)draft.Step, (int)draft.Furthest);
            BoatshipsUI.SetButton(backButton, draft.IsFirstStep && allowBack ? "Main menu  [Esc]" : "Back  [Esc]",
                !draft.IsFirstStep || allowBack);
            BoatshipsUI.SetButton(nextButton, draft.IsLastStep ? "Begin your story  [Enter]" : "Next: " +
                StepNames[(int)draft.Step + 1] + "  [Enter]", !submitting && (!draft.IsLastStep || draft.HasName));
            if (draft.IsLastStep && !draft.HasName && !submitting) statusText.text = "Enter a name for your captain.";
            else if (statusText.text == "Enter a name for your captain.") statusText.text = "";
            for (int i = 0; i < HomelandCount; i++) ShowOption(homeButtons[i], homeMarkers[i], homeSubtitles[i], (int)draft.Home == i);
            for (int i = 0; i < backgroundButtons.Length; i++)
                ShowOption(backgroundButtons[i], backgroundMarkers[i], backgroundSubtitles[i], CharacterBackgrounds.All[i] == draft.Background);
            RefreshSkills();
            for (int i = 0; i < CharacterCreationDraft.ColourCount; i++)
            {
                sailMarkers[i].enabled = i == draft.SailColour;
                flagMarkers[i].enabled = i == draft.FlagColour;
            }
            sailName.text = "Sails: " + SailNames[draft.SailColour];
            flagName.text = "Flag: " + FlagNames[draft.FlagColour];
            previewSail.color = SailColors[draft.SailColour];
            previewFlag.color = FlagColors[draft.FlagColour];
            RefreshLog();
        }

        /// <summary>A chosen card is teal and carries a gem, so the choice does not rest on colour alone.</summary>
        private static void ShowOption(Button card, Image marker, Text subtitle, bool chosen)
        {
            card.targetGraphic.color = chosen ? BoatshipsUI.Selected : BoatshipsUI.ButtonColor;
            marker.enabled = chosen;
            subtitle.color = chosen ? BoatshipsUI.TextColor : BoatshipsUI.Muted;
        }

        private void RefreshSkills()
        {
            pointsText.text = "Points to spend: " + draft.Remaining + " of " + CharacterCreationDraft.FreePoints;
            for (int i = 0; i < skillLabels.Length; i++)
            {
                int bonus = draft.BaseSkill(i);
                skillLabels[i].text = "<b>" + (CharacterSkill)i + "  " + draft.SkillTotal(i) + "</b>" +
                    (bonus > 0 ? "   (upbringing +" + bonus + ")" : "");
                minusButtons[i].interactable = draft.CanLower(i);
                plusButtons[i].interactable = draft.CanRaise(i);
                for (int pip = 0; pip < CharacterCreationDraft.SkillCap; pip++)
                    skillPips[i, pip].color = pip < bonus ? BoatshipsUI.Border : pip < draft.SkillTotal(i) ? PipSpent : PipEmpty;
            }
        }

        private void RefreshLog()
        {
            BackgroundInfo info = CharacterBackgrounds.Get(draft.Background);
            switch (draft.Step)
            {
                case CreationStep.Homeland:
                    logTitle.text = BoatshipsFactions.Name(draft.Home);
                    logDetail.text = HomelandBlurbs[(int)draft.Home] + "\n\nYour story begins in a " + BoatshipsFactions.Name(draft.Home) + " harbour.";
                    break;
                case CreationStep.Background:
                    logTitle.text = info.Title;
                    logDetail.text = info.Description + "\n\n" + (info.Ship ? "You begin as captain of your own sloop." :
                        "You begin with NO ship. Work aboard other ships for wages, or book passage, until you can buy one (about 600 gold).");
                    break;
                case CreationStep.Skills:
                    logTitle.text = "Skills";
                    text.Clear();
                    for (int i = 0; i < SkillHelp.Length; i++) text.Append("<b>").Append((CharacterSkill)i).Append("</b>  ").Append(SkillHelp[i]).Append('\n');
                    logDetail.text = text.ToString();
                    break;
                case CreationStep.Colours:
                    logTitle.text = "Colours";
                    logDetail.text = SailNames[draft.SailColour] + " sails under a " + FlagNames[draft.FlagColour].ToLowerInvariant() +
                        " flag. Your sloop flies these colours, and so does your marker on the world map.";
                    break;
                default:
                    logTitle.text = draft.HasName ? draft.TrimmedName : "An unnamed captain";
                    logDetail.text = "Ready to sail. Check your choices below, then begin your story.";
                    break;
            }
            text.Clear();
            text.Append("<b>Homeland</b>   ").Append(BoatshipsFactions.Name(draft.Home)).Append('\n');
            text.Append("<b>Upbringing</b>   ").Append(info.Title).Append('\n');
            text.Append("<b>Start</b>   ").Append(info.Gold).Append(" gold, ").Append(info.Rations).Append(" rations");
            if (info.Crew > 0) text.Append(", ").Append(info.Crew).Append(" sailors");
            text.Append(info.Ship ? ", your own sloop" : ", no ship").Append('\n');
            text.Append("<b>Skills</b>   ");
            for (int i = 0; i < CharacterProfile.SkillCount; i++)
                text.Append(i > 0 ? "  ·  " : "").Append((CharacterSkill)i).Append(' ').Append(draft.SkillTotal(i));
            text.Append('\n').Append("<b>Colours</b>   ").Append(SailNames[draft.SailColour]).Append(" sails, ")
                .Append(FlagNames[draft.FlagColour].ToLowerInvariant()).Append(" flag");
            if (info.HomeReputation > 0) text.Append("\n<b>Standing</b>   +").Append(info.HomeReputation).Append(" at home");
            if (info.NavyReputation < 0)
                text.Append("\n<color=").Append(BoatshipsUI.WarningOnParchmentHex).Append(">The Royal Navy wants you back in chains (")
                    .Append(info.NavyReputation).Append(").</color>");
            logSummary.text = text.ToString();
        }

        // ───────────────────────────── Layout ─────────────────────────────

        private void Build()
        {
            canvas = BoatshipsUI.CreateCanvas("Boatships Character Creation", 50, transform);
            Image blocker = BoatshipsUI.Image("Input Blocker", canvas.transform, new Color(0f, 0f, 0f, 0f));
            BoatshipsUI.Stretch(blocker.rectTransform);
            BoatshipsUI.Backdrop(canvas.transform);
            RectTransform safe = BoatshipsUI.SafeArea(canvas);

            Text title = BoatshipsUI.Heading("CREATE YOUR CAPTAIN", safe, 40);
            BoatshipsUI.Anchor(title.rectTransform, 0.2f, 0.925f, 0.8f, 0.99f);
            RectTransform steps = BoatshipsUI.Rect("Steps", safe);
            BoatshipsUI.Anchor(steps, 0.1f, 0.8f, 0.9f, 0.925f);
            stepper = new BoatshipsStepper(steps, StepNames, VisitStep);

            Image choices = BoatshipsUI.Image("Choices", safe, BoatshipsUI.Panel);
            BoatshipsUI.Frame(choices.gameObject, 2f);
            BoatshipsUI.Anchor(choices.rectTransform, 0.035f, 0.125f, 0.5f, 0.785f);
            choices.gameObject.AddComponent<RectMask2D>(); // pages slide in from beyond the edge
            for (int i = 0; i < pages.Length; i++) pages[i] = Page(choices.transform, i);
            BuildHomeland(pages[0]);
            BuildBackgrounds(pages[1]);
            BuildSkills(pages[2]);
            BuildColours(pages[3]);
            BuildName(pages[4]);

            BuildLog(safe);
            BuildFooter(safe);
        }

        private static RectTransform Page(Transform parent, int step)
        {
            RectTransform page = BoatshipsUI.Rect("Page " + StepNames[step], parent);
            BoatshipsUI.Stretch(page);
            page.offsetMin = new Vector2(30f, 26f); page.offsetMax = new Vector2(-30f, -26f);
            BoatshipsUI.Column(page, 10f, 0);
            Text heading = BoatshipsUI.Heading(StepTitles[step], page, 34, TextAnchor.MiddleLeft);
            heading.gameObject.AddComponent<LayoutElement>().preferredHeight = 50f;
            BoatshipsUI.FixedLabel(StepHints[step], page, 20, 50f, TextAnchor.UpperLeft).color = BoatshipsUI.Muted;
            return page;
        }

        private void BuildHomeland(RectTransform page)
        {
            for (int i = 0; i < HomelandCount; i++)
            {
                int index = i;
                homeButtons[i] = OptionCard(page, (i + 1) + ".  " + BoatshipsFactions.Name((HomeRegion)i), HomelandSubtitles[i],
                    () => ChooseHome(index), 104f, out homeMarkers[i], out homeSubtitles[i]);
            }
        }

        private void BuildBackgrounds(RectTransform page)
        {
            for (int i = 0; i < CharacterBackgrounds.All.Length; i++)
            {
                int index = i;
                BackgroundInfo info = CharacterBackgrounds.Get(CharacterBackgrounds.All[i]);
                string subtitle = (info.Ship ? "Your own sloop" : "No ship") + "  ·  " + info.Gold + " gold";
                backgroundButtons[i] = OptionCard(page, (i + 1) + ".  " + info.Title, subtitle, () => ChooseBackground(index), 84f,
                    out backgroundMarkers[i], out backgroundSubtitles[i]);
            }
        }

        /// <summary>A selectable card: a serif title over a short subtitle, with a gem that marks the chosen one.</summary>
        private static Button OptionCard(Transform parent, string title, string subtitle, Action choose, float height,
            out Image marker, out Text subtitleText)
        {
            Button card = BoatshipsUI.Button(title, parent, choose, height, 24);
            Text label = card.GetComponentInChildren<Text>();
            label.alignment = TextAnchor.UpperLeft;
            label.rectTransform.offsetMin = new Vector2(52f, height * 0.42f);
            label.rectTransform.offsetMax = new Vector2(-16f, -10f);
            subtitleText = BoatshipsUI.Label(subtitle, card.transform, 18, TextAnchor.UpperLeft);
            BoatshipsUI.Stretch(subtitleText.rectTransform);
            subtitleText.rectTransform.offsetMin = new Vector2(52f, 6f);
            subtitleText.rectTransform.offsetMax = new Vector2(-16f, -height * 0.56f);
            marker = BoatshipsUI.Image("Chosen", card.transform, BoatshipsUI.Title);
            marker.sprite = BoatshipsUI.Diamond;
            marker.raycastTarget = false;
            BoatshipsUI.Place(marker.rectTransform, new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(24f, 24f));
            return card;
        }

        private void BuildSkills(RectTransform page)
        {
            pointsText = BoatshipsUI.Heading("", page, 24, TextAnchor.MiddleLeft);
            pointsText.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;
            for (int i = 0; i < CharacterProfile.SkillCount; i++)
            {
                int skill = i;
                HorizontalLayoutGroup row = BoatshipsUI.Row(page, 84f, 10f);
                row.childForceExpandWidth = false;
                row.childForceExpandHeight = false;
                row.childAlignment = TextAnchor.MiddleLeft;
                RectTransform words = BoatshipsUI.Rect("Words", row.transform, typeof(LayoutElement));
                words.GetComponent<LayoutElement>().flexibleWidth = 1f;
                VerticalLayoutGroup column = BoatshipsUI.Column(words, 0f, 0);
                column.childAlignment = TextAnchor.MiddleLeft;
                skillLabels[i] = BoatshipsUI.FixedLabel("", words, 22, 34f);
                skillLabels[i].font = BoatshipsUI.HeadingFont;
                BoatshipsUI.FixedLabel(SkillHelp[i], words, 17, 44f, TextAnchor.UpperLeft).color = BoatshipsUI.Muted;
                RectTransform pips = BoatshipsUI.Rect("Level", row.transform, typeof(LayoutElement), typeof(HorizontalLayoutGroup));
                pips.GetComponent<LayoutElement>().preferredWidth = CharacterCreationDraft.SkillCap * 24f;
                HorizontalLayoutGroup pipRow = pips.GetComponent<HorizontalLayoutGroup>();
                pipRow.spacing = 4f; pipRow.childAlignment = TextAnchor.MiddleCenter;
                pipRow.childControlWidth = pipRow.childControlHeight = false;
                for (int pip = 0; pip < CharacterCreationDraft.SkillCap; pip++)
                {
                    Image gem = BoatshipsUI.Image("Pip", pips, PipEmpty);
                    gem.sprite = BoatshipsUI.Diamond; gem.raycastTarget = false;
                    gem.rectTransform.sizeDelta = new Vector2(20f, 20f);
                    skillPips[i, pip] = gem;
                }
                minusButtons[i] = BoatshipsUI.Button("−", row.transform, () => ChangeSkill(skill, -1), 56f, 30);
                minusButtons[i].GetComponent<LayoutElement>().preferredWidth = 56f;
                plusButtons[i] = BoatshipsUI.Button("+", row.transform, () => ChangeSkill(skill, 1), 56f, 30);
                plusButtons[i].GetComponent<LayoutElement>().preferredWidth = 56f;
            }
        }

        private void BuildColours(RectTransform page)
        {
            sailName = BoatshipsUI.Heading("", page, 24, TextAnchor.MiddleLeft);
            sailName.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;
            Swatches(page, SailColors, sailMarkers, ChooseSail);
            flagName = BoatshipsUI.Heading("", page, 24, TextAnchor.MiddleLeft);
            flagName.gameObject.AddComponent<LayoutElement>().preferredHeight = 52f;
            Swatches(page, FlagColors, flagMarkers, ChooseFlag);
        }

        private static void Swatches(RectTransform page, Color[] colors, Image[] markers, Action<int> choose)
        {
            HorizontalLayoutGroup row = BoatshipsUI.Row(page, 112f, 14f);
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            row.childAlignment = TextAnchor.UpperLeft;
            for (int i = 0; i < colors.Length; i++)
            {
                int index = i;
                Button swatch = BoatshipsUI.Button("", row.transform, () => choose(index), 80f, 20);
                swatch.name = "Swatch " + (i + 1);
                swatch.GetComponent<LayoutElement>().preferredWidth = 80f;
                BoatshipsUI.StyleButton(swatch, colors[i]);
                // A gem under the chosen swatch: the choice is marked by shape, not only by colour.
                markers[i] = BoatshipsUI.Image("Chosen", swatch.transform, BoatshipsUI.Title);
                markers[i].sprite = BoatshipsUI.Diamond;
                markers[i].raycastTarget = false;
                BoatshipsUI.Place(markers[i].rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -30f), new Vector2(22f, 22f));
            }
        }

        private void BuildName(RectTransform page)
        {
            HorizontalLayoutGroup row = BoatshipsUI.Row(page, 66f, 12f);
            row.childForceExpandWidth = false;
            nameField = CreateInputField(row.transform);
            nameField.onValueChanged.AddListener(OnNameChanged);
            nameField.onEndEdit.AddListener(OnNameSubmitted);
            Button random = BoatshipsUI.Button("Random name", row.transform, RandomName, 66f, 21);
            random.GetComponent<LayoutElement>().preferredWidth = 220f;
            BoatshipsUI.FixedLabel("Up to " + CharacterCreationDraft.MaxNameLength + " letters. Press Enter to begin.", page, 18, 34f)
                .color = BoatshipsUI.Muted;
        }

        private static InputField CreateInputField(Transform parent)
        {
            RectTransform rect = BoatshipsUI.Rect("Name Field", parent, typeof(Image), typeof(InputField), typeof(LayoutElement));
            rect.GetComponent<LayoutElement>().flexibleWidth = 1f;
            Image image = rect.GetComponent<Image>();
            image.color = BoatshipsUI.Parchment;
            BoatshipsUI.Frame(rect.gameObject, 1f);
            Text value = BoatshipsUI.Label("", rect, 26);
            value.font = BoatshipsUI.HeadingFont;
            value.color = BoatshipsUI.Ink;
            BoatshipsUI.Stretch(value.rectTransform);
            value.rectTransform.offsetMin = new Vector2(18f, 4f); value.rectTransform.offsetMax = new Vector2(-18f, -4f);
            value.supportRichText = false;
            value.horizontalOverflow = HorizontalWrapMode.Overflow;
            Text placeholder = BoatshipsUI.Label("Your name", rect, 26);
            BoatshipsUI.Stretch(placeholder.rectTransform);
            placeholder.rectTransform.offsetMin = value.rectTransform.offsetMin;
            placeholder.rectTransform.offsetMax = value.rectTransform.offsetMax;
            placeholder.color = BoatshipsUI.FadedInk;
            placeholder.fontStyle = FontStyle.Italic;
            InputField field = rect.GetComponent<InputField>();
            field.targetGraphic = image;
            field.textComponent = value;
            field.placeholder = placeholder;
            field.characterLimit = CharacterCreationDraft.MaxNameLength;
            field.lineType = InputField.LineType.SingleLine;
            field.customCaretColor = true;
            field.caretColor = BoatshipsUI.Ink;
            field.selectionColor = new Color(BoatshipsUI.Selected.r, BoatshipsUI.Selected.g, BoatshipsUI.Selected.b, 0.35f);
            return field;
        }

        private void BuildLog(RectTransform safe)
        {
            Image log = BoatshipsUI.ParchmentPanel("Captain's Log", safe);
            BoatshipsUI.Anchor(log.rectTransform, 0.52f, 0.125f, 0.965f, 0.785f);
            logContent = BoatshipsUI.Rect("Content", log.transform);
            BoatshipsUI.Stretch(logContent);
            logContent.offsetMin = new Vector2(32f, 24f); logContent.offsetMax = new Vector2(-32f, -24f);
            BoatshipsUI.Column(logContent, 8f, 0);
            HorizontalLayoutGroup header = BoatshipsUI.Row(logContent, 150f, 10f);
            header.childForceExpandWidth = false;
            RectTransform heading = BoatshipsUI.Rect("Heading", header.transform, typeof(LayoutElement));
            heading.GetComponent<LayoutElement>().flexibleWidth = 1f;
            BoatshipsUI.Column(heading, 0f, 0).childAlignment = TextAnchor.MiddleLeft;
            BoatshipsUI.FixedLabel("CAPTAIN'S LOG", heading, 18, 30f).color = BoatshipsUI.FadedInk;
            logTitle = BoatshipsUI.FixedLabel("", heading, 34, 60f);
            logTitle.font = BoatshipsUI.HeadingFont;
            logTitle.color = BoatshipsUI.Ink;
            RectTransform holder = BoatshipsUI.Rect("Ship Preview", header.transform, typeof(LayoutElement));
            holder.GetComponent<LayoutElement>().preferredWidth = 180f;
            preview = BoatshipsUI.ShipEmblem(holder, new Vector2(150f, 140f), SailColors[0], FlagColors[0], out previewSail, out previewFlag);
            BoatshipsUI.Divider(logContent, 520f);
            logDetail = BoatshipsUI.FixedLabel("", logContent, 20, 190f, TextAnchor.UpperLeft);
            logDetail.color = BoatshipsUI.Ink;
            BoatshipsUI.FixedLabel("THE CAPTAIN SO FAR", logContent, 18, 28f).color = BoatshipsUI.FadedInk;
            logSummary = BoatshipsUI.FixedLabel("", logContent, 19, 190f, TextAnchor.UpperLeft);
            logSummary.color = BoatshipsUI.Ink;
            logSummary.lineSpacing = 1.15f;
        }

        private void BuildFooter(RectTransform safe)
        {
            RectTransform footer = BoatshipsUI.Rect("Footer", safe, typeof(HorizontalLayoutGroup));
            BoatshipsUI.Anchor(footer, 0.035f, 0.02f, 0.965f, 0.1f);
            HorizontalLayoutGroup bar = footer.GetComponent<HorizontalLayoutGroup>();
            bar.spacing = 16f; bar.childControlWidth = true; bar.childControlHeight = true;
            bar.childForceExpandWidth = false; bar.childForceExpandHeight = true;
            backButton = BoatshipsUI.Button("Back", footer, Retreat, 70f, 24);
            backButton.GetComponent<LayoutElement>().preferredWidth = 280f;
            statusText = BoatshipsUI.Label("", footer, 22, TextAnchor.MiddleCenter);
            statusText.color = BoatshipsUI.Title;
            statusText.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
            statusText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            nextButton = BoatshipsUI.Button("Next", footer, Advance, 70f, 26);
            nextButton.GetComponent<LayoutElement>().preferredWidth = 420f;
            BoatshipsUI.StyleButton(nextButton, BoatshipsUI.Accent);
            nextButton.GetComponentInChildren<Text>().color = BoatshipsUI.Ink;
        }
    }
}

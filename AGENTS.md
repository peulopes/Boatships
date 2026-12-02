# AGENTS.md — rules for all code in Boatships

These rules apply to every change in this repo, whether a person or an AI agent writes it.
Boatships is a Unity **6000.6.7f1** (URP 17.6, new Input System) naval sandbox game. It targets PC first and still builds for Android and iOS.

## Layout

| Path | What goes there |
|---|---|
| `Assets/Boatships/Scripts/<Feature>/` | Runtime code, one folder per feature (`Combat`, `Crew`, `Realm`, `Saving`, `Voyage`, `World`, …). |
| `Assets/Boatships/Editor/` | Editor-only code: scene builders, validators, play checks and benchmarks. |
| `Assets/Boatships/Resources/Boatships/` | The few assets loaded at runtime with `Resources.Load("Boatships/...")`. |
| `Assets/Boatships/Scenes/` | Scenes that the builders generate. Don't edit them by hand. |

- Put new runtime code in the matching feature folder. Make a new folder only for a real new subsystem.
- Never edit `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `Builds/`, `*.csproj` or `*.slnx`. They are generated or ignored.
- Every new asset or folder under `Assets/` needs its `.meta` file committed with it. Never delete or regenerate a `.meta` for an asset that already exists, because that breaks GUID references.

## C# style

- Namespace: `Boatships` for runtime code and `Boatships.Editor` for editor code. Use file-scoped braces the way existing files do.
- Type names start with `Boatships` unless the name is already specific (`ShipCombatTarget`, `VoxelHull`). One main type per file, with the file named after it. Large controllers may use `partial` files named `Type.Part.cs` (see `BoatshipsTravelController.Company.cs`).
- Mark classes `sealed` unless they are designed to be inherited from.
- Make fields `private` and expose them with `[SerializeField]`. Use properties or methods for public access. Serializable save DTOs are the exception: they use public lowercase fields so `JsonUtility` can read them.
- Give each public type and each non-obvious member a one-line `/// <summary>`. Comments explain *why*, not *what*.
- Inside each file, match the style already there: compact single-line guards (`if (!Ready) return;`), `var` only when the type is obvious, explicit `UnityEngine.Object` aliasing when `System` is imported.
- Keep files focused. Files over about 1,000 lines (`BoatshipsTravelController`, `BoatshipsTown`) should grow through a new `partial` file or a new component, not by getting longer.

## Architecture

- **Decouple systems with events.** A system raises `event Action<...>`. Listeners subscribe in `OnEnable`/`Start` and must unsubscribe in `OnDisable`/`OnDestroy`. New meta-game systems attach to existing events (for example `BoatshipsTravelController.PartyDefeated` and `BattleWon`) instead of being called directly from the controller. See `BoatshipsRealm`.
- **Don't add a second implementation of an existing system.** Own-ship combat is only the deck-and-wheel `BoatshipsShipBattle`. Extend it rather than adding another combat mode.
- **Scenes come from code.** Scene content is built by `Assets/Boatships/Editor/*Builder.cs`. When you add a component the campaign needs, also add it to `BoatshipsCampaignBuilder` and to the `Required<T>()` list in `ValidateCampaign`.
- Find references once, in `Awake`/`Start`, and cache them. Never call `FindAnyObjectByType`/`FindObjectsByType` or `GetComponent` per frame.
- Wrap any editor-only API used in runtime code in `#if UNITY_EDITOR`.

## Saving

- All game state goes through `BoatshipsSaveStore.Read/Write`, using `JsonUtility` DTOs. Never write save data with `File.*` directly, because that bypasses the atomic, slot-isolated checkpoint.
- A system that saves state subscribes to `BoatshipsSaveCoordinator.CheckpointCapturing` so its document is staged into the same commit.
- Every save DTO carries a `version` field. When the format changes, bump the version and keep loading older saves. Never break an existing save.
- Wrap loads in `try`/`catch`. A missing or corrupt file falls back to defaults and must not throw.
- Use `PlayerPrefs` only for user settings (volume, sensitivity, one-time flags), with keys prefixed `Boatships.`.

## Input

- Use the new Input System only (`Keyboard.current`, `Mouse.current`, `Gamepad.current`). Null-check the device first. Never use legacy `UnityEngine.Input`.

## UI and UX

These rules draw on Nielsen's usability heuristics, WCAG 2.2 AA and the Game Accessibility Guidelines. The measurable ones live in `BoatshipsUIRules` and are enforced by `BoatshipsUIAudit` in the play checks.

**Look: a pirate theme, in flat low-poly**
- Build every screen with uGUI through the kit in `Assets/Boatships/Scripts/UI/`: `BoatshipsUI` factories (`Button`, `Heading`, `FramedPanel`, `ParchmentPanel`, `Divider`, `Backdrop`, `ShipEmblem`) and its palette. Restyle scene-built controls with `BoatshipsUI.StyleButton` / `Frame`. `OnGUI` is only for debug or demo tools.
- Panels are tarred planks with cut corners and brass trim. Story text sits on parchment in `Ink`. The chosen option is `Selected` (sea-teal), the screen's main action is `Accent` (brass, with `Ink` text), and danger is `Danger`. Use palette constants rather than new colours.
- Art is flat facets drawn by `BoatshipsUISprites` into one atlas. Don't add textured, gradient or photographic UI art, and don't add a sprite outside the atlas.
- Titles and buttons use the serif `HeadingFont`; body text uses `Font`.

**Readable and reachable**
- Text is at least 16 px at the 1920×1080 reference size (`MinFontSize`), including best-fit minimums. Body text is 20 px or more.
- Text keeps at least 4.5:1 contrast with the surface behind it, or 3:1 for large text (24 px, or 19 px bold). Inline `<color>` tags count too. Text drawn straight over the 3D world or the backdrop needs a `Shadow`.
- Anything clickable is at least 40×40 px (`MinTargetSize`).
- Never show a state by colour alone. A choice also gets a gem marker, a disabled control fades its label, and a colour swatch is named in text.
- Put content inside `BoatshipsUI.SafeArea`, on canvases from `BoatshipsUI.CreateCanvas`.

**Navigation: every exit is one step back to where the player came from**
- Every screen has a visible way back. Esc, Back or Tab goes up exactly one level, never further. For example: building → street (Tab) → the town's menu (Tab) → world map ("Leave town"). The harbour services and the shipyard go back into the building they were opened from.
- A submenu takes a `back` action and labels it "Back". A `null` action only closes a top-level menu ("Close", "Leave town") or ends a conversation ("Farewell", where the player stays where they stand). An option that changes place says where it leads ("Board your ship and set sail", "Back to the harbour office").
- Story menus need an explicit choice, so Esc doesn't dismiss them. Their first nine options are numbered and can be picked with keys 1–9.
- A multi-step flow uses `BoatshipsStepper` (see `BoatshipsCharacterCreation`). Steps are numbered, Next and Back sit in the footer (Enter and Esc), and any step already reached can be clicked. Every step has defaults, and a value is validated on the step where it's entered.

**One screen owns the input**
- A modal screen registers its layer once with `BoatshipsUIModals.Register` and unregisters in `OnDestroy`. Every key handler checks `BoatshipsUIModals.KeysFor(layer)`, or `GameplayKeys` for sailing, walking and map keys, before acting. A key press must never reach two screens.
- A modal frees the cursor and, if the cursor was captured, captures it again when the modal closes. The click or key that closes a menu must not also act in the game.

**Feedback and motion**
- Every button shows hover, press and disabled states (`BoatshipsButtonFeel`), plays the click sound and shows its hotkey in brackets: "Character  [C]".
- An action reports its result in the menu text or through `Notify`. A disabled option stays visible and says why ("Buy a used sloop (600 gold)").
- Animate with `BoatshipsUITween` (pop, fade, slide), on unscaled time because menus pause the game. Keep transitions at 0.4 s or less with an ease-out, and never block input longer than the transition takes. Settled screens do no per-frame work.

**Checks**
- When you add or change a screen, open it in `BoatshipsCampaignPlayChecks` and run `BoatshipsUIAudit.Require` on it. Drive its paths through its real buttons.
- Touch builds still need 48 dp (about 7 mm) targets on phones. The 40 px reference minimum doesn't guarantee that yet.

## Performance (the game runs on mobile)

- Don't allocate in `Update`, `FixedUpdate` or `LateUpdate`. No LINQ, no string concatenation, no `new List` and no lambdas capturing state in hot paths. Reuse buffers and use the `NonAlloc` physics queries.
- Generated scenery is batched with `BoatshipsMeshBatcher` and shares materials and meshes. Don't create a material or mesh for each object. Destroy any `Mesh`, `Material` or `Texture` you create at runtime.
- Throttle work that doesn't need to run every frame (AI decisions, UI text refresh, saves) with timers or by checking only when something changed.
- When you touch the world, ocean, streaming or checkpoint code, run the performance benchmark before and after and report the numbers.

## Verification (required before you call a change done)

Run these batch checks, or the matching `Tools/Boatships/...` menu items in the editor. All must pass:

```sh
# 1. Rebuild the campaign scene, validate components and missing scripts, run hull and save regression checks
Unity -batchmode -projectPath . -executeMethod Boatships.Editor.BoatshipsCampaignBuilder.ValidateBatch -quit -logFile -
#    Pass marker: BOATSHIPS_BATCH_VALIDATION_PASSED

# 2. Play-mode campaign checks (needs step 1 first)
Unity -batchmode -projectPath . -executeMethod Boatships.Editor.BoatshipsCampaignPlayChecks.BeginBatch -logFile -

# 3. Only for performance-sensitive changes (run in an isolated project copy, because it replaces the scene)
Unity -batchmode -projectPath . -executeMethod Boatships.Editor.BoatshipsPerformanceChecks.BeginBatch -logFile -
#    Report: Library/boatships-performance-report.txt
```

- Fix every compiler error **and warning** you introduce. A change that compiles with new warnings is not done.
- New gameplay rules get a check in the matching `*PlayChecks.cs`, using the existing `Check(condition, message)` pattern. Regression-prone data code (hulls, saves) gets a `Run*Checks` method.
- If you couldn't run a check, say so plainly. Don't claim it passed.

## Git

- Branch off `main` and never commit straight to it.
- Commit subjects are short and imperative and describe the player-facing result (for example "Add renown tiers, sea lords, port requests, treasure and a kingdom ending").
- Never commit generated folders, builds, `UserSettings/`, or scenes copied for validation (`Boatships_PlayValidation*.unity`). Don't add new `* 1.unity` duplicate scenes. Some older ones are already tracked; leave them alone unless asked to clean them up.

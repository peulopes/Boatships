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

## Input and UI

- Use the new Input System only (`Keyboard.current`, `Mouse.current`, `Gamepad.current`). Null-check the device first. Never use legacy `UnityEngine.Input`.
- Build UI with uGUI the way existing HUDs do. `OnGUI` is only for debug or demo tools.
- Pause, menus and modal panels must release and restore cursor lock correctly.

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

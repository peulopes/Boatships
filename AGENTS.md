# AGENTS.md

Instructions for AI coding agents working on Boatships. Based on the starter `AGENTS.md` from
[unity-code-style-guide](https://github.com/krogh-jacobsen/unity-code-style-guide); the supporting
documents live in [AgentsInstructions](AgentsInstructions/README.md).

Keep this file short: add a rule only after the agent got something wrong, and leave out anything it can
discover by reading the repo or that `.editorconfig` and the compiler already enforce.

## This project decides

These choices beat the generic examples in the linked documents.

| Decision | Value |
|---|---|
| Unity version | 6000.6.7f1, from `ProjectSettings/ProjectVersion.txt` (checked 2026-11-30) |
| Render pipeline | URP (`com.unity.render-pipelines.universal` 17.6.0) |
| Input | Input System only (`com.unity.inputsystem` 1.20.1, active input handling set to the new system) |
| Runtime UI | uGUI (`com.unity.ugui` 2.6.0) |
| Async | Both: mostly coroutines today, some `async`/`Awaitable`. Prefer `Awaitable` for new work |
| Domain reload on Enter Play Mode | Off (Enter Play Mode Options enabled with domain reload disabled). Static resets must work |
| Protected folders | `Packages/`, `Assets/TutorialInfo/` (Unity template). Wrap, do not edit |
| Main scene | `Assets/Boatships/Scenes/Boatships_Campaign.unity` is the game and the only build scene. Edit it through the Editor or Unity CLI; there is no builder that regenerates it. Check it with **Tools → Boatships → Validate Campaign** |
| Unity CLI | Official `unity-cli` skill (Claude Code plugin `unity@claude-plugins-official`, installed with `unity setup claude`). Find a command with `unity commands --grep <term>` before guessing |
| Test command | `unity test . --mode EditMode --output TestResults/editmode.xml --timeout 600`. Exit code 0 = all passed, 8 = some failed, anything else = no verdict (compile error, timeout). Tests live in `Assets/Boatships/Tests/EditMode` (`Boatships.Tests.EditMode`) |
| Assemblies | `Boatships.Runtime` (`Assets/Boatships/Scripts`), `Boatships.Editor` (`Assets/Boatships/Editor`). New runtime code goes in `Scripts/`; tests reference `Boatships.Runtime` |
| Compile check | `unity status` shows the Editor as `ready`, and `unity pipeline list` works. If the Editor is in Safe Mode, scripts have compile errors |
| Player compile check | None yet |
| Console | `unity command get_console_logs --format json`, filtered with `jq` (confirmed 2026-11-30) |
| Visual check | Ask a human |

## Unity safety

- **Assets go through Unity.** Create, move, rename and delete assets with Editor APIs or Unity CLI.
  Never hand-edit `*.unity`, `*.prefab`, `*.asset` or `*.meta`, and never delete a `.meta` to reset
  import settings. Raw YAML edits can break GUID and fileID references without a compile error.
  A hook in `.claude/settings.json` enforces this for the file-editing tools; do not route around it
  with shell commands.
- **Generated assets have an owner.** If a builder or tool generates a prefab, change the builder and
  regenerate. Do not patch the output.
- **Preserve what is not yours.** Keep concurrent edits, unsaved scenes, existing serialized field
  names (`[FormerlySerializedAs]` when renaming) and serialized enum values.
- **Wrap vendor code, do not edit it.** When an edit is unavoidable, log it in a patch ledger and keep
  the file's encoding and line endings.
- **Prefer the project's Unity CLI skill** for compiling, testing and Editor control instead of
  guessing commands.

## Unity bugs the compiler won't catch

These compile, often pass in the Editor, and fail later.

- **Destroyed objects look alive to `?.`, `??` and `is null`.** Compare `UnityEngine.Object` references
  with `==` or `!=`.
- **Unsubscribe what you subscribe.** Subscribe in `OnEnable`, unsubscribe in `OnDisable`, and subscribe
  named methods, not lambdas that cannot be removed.
- **Reset mutable statics** in a `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`
  method, so code works with domain reload on or off.
- **ScriptableObjects hold config, not runtime state.** Play Mode writes to an asset persist in the Editor.
- **Editor-only code** goes in an Editor assembly or behind `#if UNITY_EDITOR`, or the player build breaks.
- **Development code stays out of players.** Cheats, debug consoles and lab scenes go in an assembly
  with `defineConstraints` such as `UNITY_EDITOR || DEVELOPMENT_BUILD`.
- **Async work ends with its owner.** Pass `destroyCancellationToken` and never drop an exception.
- **Whoever acquires it releases it.** Loaded assets, Addressables handles, requests and service
  registrations are released at their owner's lifetime.

## Verification

- Before saying "done": compile, run the EditMode tests, and confirm the console is clean.
- After editing C#, wait for compilation to finish before testing. Tests against the old assemblies prove nothing.
- Zero tests run, a cached result, or "command accepted" is not a pass. Read the fresh result.
- Editor compilation does not prove the player build compiles.
- Report automated checks and what a player would see as separate results. A UI object existing
  does not mean it is visible.
- Say what you did not verify.

## Working rules

- **Reproduce first.** Before changing tuning or settings to fix a bug, reproduce the symptom.
- **Fix at the owner.** Correct the prefab, tool or data that owns the problem, not the scene-local symptom.
- **Smallest useful change.** Return anything outside the requested scope as a suggestion.
- **Skip generated folders.** Do not search or read `Library/`, `Temp/`, `Logs/`, `obj/` or
  `UserSettings/`. Unity regenerates them, and they flood search results.
- **Audit before changing existing code to these rules.** Report differences, list the proposed changes,
  and wait for the exact list to be confirmed.

## Where to read more

| When you are… | Read |
|---|---|
| Writing or reviewing C# | [Unity rules](AgentsInstructions/UnityProjectRules/UnityRules.md), then the [style guide](AgentsInstructions/CodeStyleGuide/UnityStyleGuide.md) |
| Choosing APIs or packages | [Tech stack](AgentsInstructions/UnityTechStack/UnityTechStack.md) |
| Enforcing a rule with a hook, delegating tests, or loading rules only for C# files | [Tooling](AgentsInstructions/Tooling/README.md) |

Add a document here only for a distinct, recurring task, and give it one loading condition.

## How to work with me

- **Clarify before non-trivial work.** Ask questions until goal, scope and edge cases are shared,
  and point out gaps or weak assumptions. Skip this for trivial or unambiguous requests. In a
  non-interactive run, state your assumptions instead of waiting.
- **Be succinct.** Lead with the answer. No preamble, no restating the request.
- **In a multi-phase plan, end each phase with a status:** what is done, where you are, what is next.
- **Finish with a TL;DR** of what changed and how it was verified.
- **Close with a recommended next step.** When there are real alternatives, offer them as options to
  pick from, with your recommendation first and the reason for it.

## Precedence

When instructions conflict: the user's request, then this file, then the linked documents, then
skill defaults.

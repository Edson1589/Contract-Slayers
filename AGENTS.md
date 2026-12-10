# Contract Slayers

## Project and design

Contract Slayers is a third-person boss-hunting action RPG for one to four players. Hunters prepare in a guild refuge, accept a contract, fight in an arena, and receive personal rewards. The campaign has five bosses with one encounter and one contract each. First victories award personal seals; all five seals grant Gremio Supremo. Optional achievements award Puntos de Mejora (PM), and mastery rewards recognition.

The design baseline is [Contract Slayers GDD v0.2](Docs/Design/Contract_Slayers_GDD_v0.2.docx), November 9, 2026. Its relevant rules are extracted into the project skills below; consult the repository document for the complete design. Treat design goals as intended behavior, not evidence of completed features. Balance numbers remain tunable. Follow explicit user decisions when they change the design, and flag ambiguities that affect implementation instead of inventing rules.

[Contract Slayers development checklist v0.2](Docs/Design/Contract_Slayers_Checklist_Desarrollo_v0.2.docx), November 9, 2026, defines T001 through T072 in 12 work packages (0A through 5B), grouped under GDD phases 0 through 5. Use the GDD for game rules and the checklist's `Previas` and `Verificación` fields for dependencies and completion criteria. Both documents are reference material, not authorization to execute their tasks.

All five bosses must be beatable solo with starting equipment, zero PM invested, and no techniques earned from bosses. The December 10, 2026 design decision opens the Ash Guardian contract on the first refuge visit. Later contracts depend on personal seals. Achievements, mastery, purchases, and PM spending do not gate campaign access. The active design has no difficulty selector, mandatory encounter conditions, XP, or levels.

The initial scope uses private rooms, individual local profiles, and no host migration or combat reconnection. Do not expand a feature into public matchmaking, PvP, cloud saves, trading, or a persistent guild backend.

## Sequential work

- For phase-based work, read the [checklist phase map](.agents/skills/contract-slayers-validation/references/sequential-checklist.md), the relevant source tasks, and applicable validation notes. Record the document version with task IDs: IDs from the earlier checklist describe different work and are not interchangeable with v0.2 IDs.
- Follow T001 through T072 and their prerequisites. Report missing acceptance evidence before advancing; do not silently mark earlier tasks complete. An explicit user request may change work order, but does not make pending checks pass.
- Keep implementation status separate from acceptance status. A phase report, authored asset, or successful compilation does not satisfy gameplay, standalone, human, or multiplayer completion criteria by itself.
- Implement only the requested scope. 0A inventories the project; 1A/1B close hunter combat and the Guardian; 2A/2B add recoverable progress, PM, and local equipment; 3A/3B close cooperation; 4A/4B/4C complete the campaign; 5A/5B close mastery, presentation, and acceptance.

## Communication

- Use the Caveman skill at `C:\Users\usser\.agents\skills\caveman\SKILL.md` for responses unless the user requests another style. Answer in the user's language; keep technical names exact.
- Write new code, comments, and developer documentation in clear English. Preserve established player-facing Spanish names unless localization is requested.
- Report the outcome, relevant checks, and remaining uncertainty briefly. Distinguish static inspection, compilation, editor execution, and actual multiplayer testing.

## Stack and sources of truth

- Read the required editor version from `ProjectSettings/ProjectVersion.txt`; this project uses Unity 6.5. Read UPM dependencies from `Packages/manifest.json` and resolved versions from `Packages/packages-lock.json`.
- Rendering uses URP, Shader Graph, Unity Toon Shader (`com.unity.toonshader`), and Visual Effect Graph (`com.unity.visualeffectgraph`). Inspect Graphics Settings, quality-level pipeline overrides, and the installed package versions before changing materials or effects.
- Prefer Unity Toon Shader for cel-shaded materials and controlled outlines when they fit the asset's art direction and its shader compiles for the target URP configuration. Use Shader Graph or HLSL where custom surface behavior, telegraph geometry, or render passes require it, or when Toon is unavailable for the target.
- Use Visual Effect Graph for GPU-driven effects such as dense particles or layered phase transitions when the target graphics API and quality tier support it. Reuse Particle System and mesh effects for simple cues. Keep combat telegraphs driven by Fusion-authoritative shape and timing. See the [content skill](.agents/skills/contract-slayers-content/SKILL.md#urp-shaders-and-readable-feedback).
- Networking uses Photon Fusion 2 under `Assets/Photon/Fusion` and **Simple KCC** under `Assets/Photon/FusionAddons/SimpleKCC`. Verify their installed APIs and assembly versions; they are not described by the UPM manifest alone.
- Supporting packages include Cinemachine 3, Input System, Animation Rigging, AI Navigation, Multiplayer Play Mode, Unity Behavior, ProBuilder, Addressables, and Test Framework. Installed packages do not imply completed integrations or a need to use every package in every feature.
- Extend this stack. Do not substitute Unity Netcode, Advanced KCC, legacy Cinemachine APIs, or another character controller without a requested architectural change.

## Repository map

Preserve the numbered asset structure and reuse existing subfolders:

| Location | Purpose |
| --- | --- |
| `Assets/00_Scenes` | Game scenes |
| `Assets/01_Scripts` | Project C# code |
| `Assets/02_Prefabs` | Reusable GameObjects |
| `Assets/03_Materials`, `Assets/05_Art`, `Assets/08_VFX` | Materials, art, and effects |
| `Assets/04_Animations`, `Assets/06_Audio`, `Assets/07_UI` | Animation, sound, and interface assets |
| `Assets/09_Data` | Authored game definitions and ScriptableObjects |
| `Assets/10_Input`, `Assets/11_AI`, `Assets/12_Settings` | Input, AI, and project-owned configuration |
| `Assets/Editor` | Editor-only code |
| `Assets/Photon` | Third-party SDK, addons, and samples |
| `.agents/skills` | Project and third-party agent skills, including GDD references |

Existing `Assets/Settings` and template folders are not permission to move or delete them. Inspect actual files before relying on a path or prototype mentioned in an earlier conversation.

## Skills and editor tools

Read the skill that matches the task, plus only its relevant references. Do not load every project skill for a small change.

| Task | Project skill |
| --- | --- |
| Sessions, authority, spawning, scene transitions, connection diagnosis | [contract-slayers-fusion](.agents/skills/contract-slayers-fusion/SKILL.md) |
| Hunter movement, combat, input, camera, animation integration | [contract-slayers-combat](.agents/skills/contract-slayers-combat/SKILL.md) |
| Boss patterns, phases, targeting, Behavior, NavMesh | [contract-slayers-boss-ai](.agents/skills/contract-slayers-boss-ai/SKILL.md) |
| Contracts, PM tree, equipment, achievements, mastery, receipts, local saves | [contract-slayers-progression](.agents/skills/contract-slayers-progression/SKILL.md) |
| Arenas, ProBuilder, URP effects, animation families, Addressables | [contract-slayers-content](.agents/skills/contract-slayers-content/SKILL.md) |
| Refuge panels, illustrated board, HUD, UI feedback, icons and visual consistency | [contract-slayers-ui](.agents/skills/contract-slayers-ui/SKILL.md) |
| Multiplayer reproduction, regression checks, GDD acceptance | [contract-slayers-validation](.agents/skills/contract-slayers-validation/SKILL.md) |

Use available official Unity Plugin skills for package-specific work. Project skills supply game rules and integration constraints; they complement those official skills.

For direct editor operations, use MCP for Unity with the `unity-mcp-orchestrator` skill when available. Identify the correct project instance, editor state, and target scene before mutation. Verify requested objects or component changes afterward. Do not modify other scenes or interrupt an unrelated running session. If MCP is unavailable, state that limitation and use an appropriate authorized alternative without claiming live editor verification.

### Scenario Labs Unity skills

Use the matching Scenario Labs skill alongside the applicable Contract Slayers skill.

| Task | Scenario Labs skill |
| --- | --- |
| Unity editor automation, compilation diagnostics, and background for the Scenario Labs specialists | [scenario-unity-expert](.agents/skills/scenario-unity-expert/SKILL.md) |
| Combat telegraphs, trails, impacts, Particle System, and VFX Graph | [scenario-unity-vfx](.agents/skills/scenario-unity-vfx/SKILL.md) |
| Unity Toon Shader, Shader Graph, HLSL, Render Graph passes, and shader variants | [scenario-unity-shaders](.agents/skills/scenario-unity-shaders/SKILL.md) |
| URP quality settings, lighting, shadows, probes, and post-processing | [scenario-unity-rendering-lighting](.agents/skills/scenario-unity-rendering-lighting/SKILL.md) |
| Frame-time spikes, CPU and GPU profiling, rendering cost, and memory | [scenario-unity-performance](.agents/skills/scenario-unity-performance/SKILL.md) |

Scenario Labs examples target Unity 6.3, URP 17.3, and macOS. Check commands, helper scripts, and APIs against the current host and the versions identified in [Stack and sources of truth](#stack-and-sources-of-truth). Follow the editor workflow above and the [Validation](#validation) rules when applying these skills.

### Blender asset work

- For focused Blender work, read the specialist skill in `.agents/skills` that matches the task. Start with [blender-director](.agents/skills/blender-director/SKILL.md) for new assets, reference matching, or work spanning multiple disciplines. Use its routing table to select the relevant specialists and references.
- Use Blender MCP for live Blender operations when available. Check the connection and inspect the active `.blend`, scene, and target before editing. Preserve the editable source and verify the result in Blender. If MCP is unavailable, state that limitation and use an appropriate authorized alternative.
- For assets headed to this project, follow [unity-export](.agents/skills/unity-export/SKILL.md) and the applicable Contract Slayers skill. When Unity import is in scope, verify scale, orientation, and materials in the project, plus rig, animation, or collision where applicable. Report Blender, export, and Unity verification separately.

## Maintaining project skills

- During requested development, update the directly affected project skill when an explicit user decision, revised design document, or verified reusable integration changes its guidance. Use `skill-creator` for skill authoring when available.
- Keep shared workflow in this file and domain rules in the relevant skill/reference. Update source links, task ranges, formulas, and `agents/openai.yaml` descriptions together when affected. Add a skill only for a distinct recurring responsibility.
- Record design intent separately from observed implementation and acceptance evidence. Keep transient logs and task progress in validation notes, not permanent skill rules. Do not turn a local workaround into a design requirement or infer gameplay success from compilation.
- If an implementation differs from the design, report the discrepancy. Update the design-derived rule only when the user or a revised source confirms that change. Do not rewrite the GDD or checklist as a side effect of maintaining skills.

## Development approach (Ponytail)

- Use the available `ponytail:ponytail` skill in **full** mode for coding tasks unless the user changes or disables it. It guides implementation choices; Caveman governs response style, and the project skills supply gameplay and integration rules.
- Inspect affected code, callers, prefabs, and data consumers to identify the complete scope. Fix the shared cause of a bug and update affected consumers; the smallest change must still solve the whole requested problem.
- Prefer existing project patterns, platform features, and installed dependencies. Avoid speculative abstractions, duplicate controllers, and new packages for a few lines of functionality. Preserve validation and error handling when moving or simplifying code.
- Simplicity must not remove GDD requirements, network authority checks, save integrity, accessibility, or necessary verification. A smaller prototype does not replace the full campaign target. Apply the validation and execution boundaries below.
- Keep comments focused on non-obvious reasons. Document a deliberate known limitation as `shortcut: <the limit>, <when to upgrade>` rather than hiding incomplete behavior.
- Use specialized Ponytail review, audit, or debt skills for the corresponding requested work; do not turn every coding task into a repository-wide audit. End responses with the relevant checks skipped and any remaining material risk, without repeating the same caveat twice.

## Implementation rules

- Use Fusion simulation callbacks and tick-based timing for networked gameplay. State Authority confirms boss decisions, damage, resources, and encounter outcomes; clients supply validated intent. Keep local camera, UI, and cosmetic feedback separate from authoritative state.
- Preserve Simple KCC as the hunter movement owner. Do not let root motion, Rigidbody movement, and KCC independently write the same root transform. Presentation must tolerate prediction and resimulation without duplicate effects or payments.
- Use ScriptableObjects for authored definitions, not mutable player profiles or per-attempt state. Authority issues personal result receipts; journal received receipts and atomically apply payment, counters, unlocks, PM, and deduplication together. Preserve recoverable data and each player's independent profile. A confirmed receipt already received remains applicable after host departure.
- Extend existing C# naming and serialization conventions. Preserve serialized field compatibility and asset references when changing components. Do not introduce assembly definitions or a second UI framework merely to organize a small feature.
- Prefer supported Unity/MCP operations for serialized assets. Preserve `.meta` files and GUIDs during moves or renames, and keep each new asset with its generated `.meta`. Do not hand-edit generated `.csproj` or solution files.
- Treat `Assets/Photon` as third-party code. Investigate vendor errors without speculative SDK patches. Use Package Manager workflows for dependency changes rather than manually forcing lockfile resolution.
- Respect `.gitignore`; generated `Library`, `Temp`, `Obj`, `Logs`, build output, and virtual-player caches are not source files to repair or commit. Do not clear caches or reset profiles as routine troubleshooting.
- Keep credentials and personal save data out of source, logs, and reports. Do not change ignore rules, commit, or push unless the task includes that action.

## Validation

Do not enter or exit Play Mode. Runtime gameplay tests are performed manually by the user. Compilation, console inspection and edit-mode checks are allowed.

For documentation-only or read-only tasks, do not start Play Mode, builds, or asset imports. For implementation tasks, choose focused checks within the authorized scope; honor any explicit no-test or no-execution instruction. Do not turn missing test infrastructure into an unrelated setup task.

For new or changed nontrivial logic, add or reuse a focused behavior test or self-check. Trivial edits do not need new tests. If execution is prohibited or unavailable, keep the check unexecuted and report that limit. When editor compilation is part of the work, wait for compilation and inspect errors before using new types. For networking, record which peers and scenarios actually ran: a successful host connection or compile does not prove client connectivity.

Use the validation skill for broader acceptance evidence. Multiplayer Play Mode virtual players and Fusion multi-peer mode are different tools; do not change `PeerMode` reflexively. Diagnose current logs rather than treating an old virtual-player error as the permanent cause.

Before delivery, inspect the scoped diff, check whitespace with `git diff --check`, and verify any local documentation links added. Report checks not run and unresolved limitations without claiming a stage complete from partial evidence.

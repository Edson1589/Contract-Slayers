# Content direction and project baseline

Source: [GDD v0.2](../../../../Docs/Design/Contract_Slayers_GDD_v0.2.docx), November 9, 2026, sections 5 and 9-11. These are production targets, not proof that assets are finished.

## World, arena, and family direction

- Stylized dark fantasy with slightly caricatured proportions, readable silhouettes, stone, iron, ash, and subdued vegetation. Keep hunters distinct from the boss and floor.
- Warm, walkable compact refuge: board, smithy, preparation table for tree/equipment, hunt record, trophy display, and stationary training target. Training repeats movement, lock-on, attacks, dodge, block, parry, flask, and techniques without spending profile resources or altering hunt records.
- Two arena art bases: modular ruins for I/III/IV/V and open heath for II. Vary layout for axes, charge routes, sectors, and safe corridors. Keep vestibule/spawn safe; start the attempt only at group entry/confirmation.
- Three animation families: armed humanoid (I/IV), quadruped (II), and heavy guardian (III/V). Reuse rig, locomotion, and AI states while preserving distinct anticipation, trajectories, sequences, and responses.
- Each family needs locomotion, windup, impact, recovery, break reaction, transition, and death. Validate the silhouette gesture before particles. Boss V has three phases at 55%/20%; other bosses have two at 50%.
- Cues for hit, dodge, block, parry, flask, break, downed, rescue, phase transition, and floor warning. Large effects belong mainly to transitions/victory. Reduced effects must preserve boundaries, direction, and rhythm; no color-only safety information.
- Every attack needs an accessible exit from valid positions. Guardián strips have exits on both sides; Colmillo lanes remain visible; Monolito sectors fit four; Cripta has a continuous lateral corridor; Ruina collapse retains a visible escape corridor.
- Refuge music stays quiet. Combat mixes prioritize signals, impacts, and defenses over phase music. Distinct key sounds: raised weapon, scrape, stone pulse, blade release, and Ruina core. Keep music/effects controls and existing licensed asset provenance.

## Interface and narrative boundaries

Use [contract-slayers-ui](../../contract-slayers-ui/SKILL.md) for the illustrated board, preparation, tree/equipment, smithy, hunt record, results, HUD, and UI feedback. Its visual reference records the current palette, typography, existing sprites/portraits, and reuse workflow. Do not introduce a second UI framework through an arena task.

Introduction, boss dossiers, and trophies explain the guild and five seals; title acquisition closes the story. Introduction can be completed or skipped. After the first defeat against a boss, offer a brief relevant hint in results. No branching dialogue or elaborate cinematics are required.

Physical trophies and emblems reflect the local profile's saved seals/mastery/identity achievements. Read [hunt record rules](../../contract-slayers-progression/references/hunt-record.md) for unlocks; cosmetic production does not define eligibility.

## Project paths and stack

Preserve the numbered paths in [AGENTS.md](../../../../AGENTS.md). World scenes are in Assets/00_Scenes, project scripts in Assets/01_Scripts, prefabs in Assets/02_Prefabs, materials in Assets/03_Materials, animations in Assets/04_Animations, art in Assets/05_Art, audio in Assets/06_Audio, UI in Assets/07_UI, VFX in Assets/08_VFX, authored data in Assets/09_Data, input/AI/settings in Assets/10_Input through Assets/12_Settings, and editor utilities in Assets/Editor. Assets/Photon is vendor code. Existing template folders are not permission to move/delete them.

Observed November 9, 2026: Unity 6000.5.6f1; manifest URP 17.5.0, Input System 1.20.1, Cinemachine 3.1.7, Animation Rigging 1.4.1, AI Navigation 2.0.16, Multiplayer Play Mode 2.0.2, Behavior 1.0.16, ProBuilder 6.1.4, Addressables 2.9.1, Test Framework 1.7.0, uGUI 2.5.0. Recheck ProjectVersion.txt, manifest, and packages-lock.json before package-specific work. Verify Shader Graph in the lockfile and Fusion/Simple KCC in Assets/Photon rather than deriving their versions from UPM.

Rendering packages verified in Unity 6000.5.6f1 on December 2, 2026: Unity Toon Shader (`com.unity.toonshader`) 0.16.1-preview and Visual Effect Graph (`com.unity.visualeffectgraph`) 17.5.0 are direct dependencies. URP and Shader Graph resolve to 17.5.0. Recheck these versions and target support when authoring materials and effects.

On that configuration, `Toon/Toon` reports a Direct3D `ForwardLit` compilation error because URP's `LitForwardPass.hlsl` calls `IsSurfaceTypeTransparent()` without an available zero-argument overload. Recheck before assigning Toon materials. Use the existing URP shader path while the error persists.

Use official Unity skills for package-specific work. For editor operations, discover the current MCP instance/state and use unity-mcp-orchestrator; do not assume availability. Keep file inspection, editor changes, visual review, and runtime evidence separate.

## Deferred scope

Extra families, weapons, and arenas, controller support, public matchmaking, cloud saves, host migration, combat reconnection, extensive cosmetic customization, open world, PvP, trading, seasons, public leaderboards, and persistent guilds are outside the base scope. The base scope includes seven equipment slots, five exclusive recipes, eight techniques with one equipped, and five unique encounters.

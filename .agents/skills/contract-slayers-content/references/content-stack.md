# Content direction and project baseline

## Design requirements

Source: GDD v0.1, sections 2, 9, 10, and 11.

- Stylized dark fantasy, readable silhouettes, stone/iron/ash and subdued vegetation. Separate hunters from backgrounds by value and silhouette.
- Compact guild refuge: contract board, smithy, hunter record, legendary trophies, and a training dummy area. No separate training map or elaborate NPC schedules.
- Two arena bases: modular ruins for I/III/IV/V, and an open heath clearing for II. Keep paths wide and attacks visible; avoid persistent camera occlusion from pillars or narrow corridors.
- Three animation families: armed humanoid, quadruped, heavy guardian. IV derives from I; V derives from III. Their sequences, cues, and punish windows must still change play.
- Prioritize windup, impact, recovery, phase transition, posture break, and death animation. Reuse only where the resulting telegraphs remain distinct.
- Essential effects: confirmed hit, dodge, healing, parry, posture break, area warning, fury. Blood/gore is unnecessary.
- Separate music and effects volumes. Preserve attack sounds when phase-two music intensifies. Allow reduced camera motion and readable text.

## UI data and flow

The contract board shows boss, difficulty, condition, individual requirements, and payout. Room preparation shows participants, ready state, equipped ability, and warnings. A new proposal clears readiness.

Hunter HUD: health, stamina, healing charges, equipped ability/cooldown, and ally status. Boss HUD: name, health, posture, and phase; target highlight only if useful and uncluttered. Show condition icon plus brief text, and a visible fury countdown. Results show success/failure, actual received payment, unlocks, retry, and refuge actions.

Online menus do not pause gameplay. Camera supports free look and lock-on, sensitivity, vertical inversion, collision correction, and reduced motion. Alerts combine form, animation, and sound rather than color alone. After the first defeat, show a short relevant tip without interrupting every retry.

Sequential checklist T031 (October 29, 2026) refines the initial practice: teach movement, lock-on, attack, dodge, and healing; offer repetition from training without blocking access to the board. T033-T034 persist completion in the local profile. T111 adds a brief introduction and contract/trophy descriptions explaining the guild and five seals before the first expedition; no branching dialogue or elaborate cinematics.

## Existing project paths

Use these categories and inspect current contents before editing:

| Path | Intended asset category |
| --- | --- |
| `Assets/00_Scenes` | Game scenes |
| `Assets/01_Scripts` | Project C# scripts |
| `Assets/02_Prefabs` | Prefabs |
| `Assets/03_Materials` | Materials |
| `Assets/04_Animations` | Animation assets |
| `Assets/05_Art` | Art assets |
| `Assets/06_Audio` | Audio assets |
| `Assets/07_UI` | UI assets |
| `Assets/08_VFX` | Effects |
| `Assets/09_Data` | Authored game data |
| `Assets/10_Input` | Input assets |
| `Assets/11_AI` | AI assets |
| `Assets/12_Settings` | Project-owned configuration |
| `Assets/Editor` | Editor-only code |
| `Assets/Photon` | Fusion SDK, addons, and vendor samples |

Existing `Assets/Settings` and template folders are not permission to move or delete them. Folder names describe intended use; they do not prove every system exists.

## Observed installed baseline

Snapshot from October 28, 2026; recheck the project version, manifest, and lockfile before package-specific work. Unity **6000.5.6f1**. Manifest versions: URP **17.5.0**, Input System **1.20.1**, Cinemachine **3.1.7**, Animation Rigging **1.4.1**, AI Navigation **2.0.16**, Multiplayer Play Mode **2.0.2**, Behavior **1.0.16**, ProBuilder **6.1.4**, Addressables **2.9.1**, Test Framework **1.7.0**.

Shader Graph is associated with the rendering stack; check its resolved version in `Packages/packages-lock.json`. Fusion 2 lives under `Assets/Photon/Fusion`; Simple KCC under `Assets/Photon/FusionAddons/SimpleKCC`. Check SDK assembly metadata/source before selecting a version-specific API. Do not substitute Advanced KCC, Unity Netcode, or legacy Cinemachine APIs.

Available agent tooling includes Unity Plugin for Codex, MCP for Unity, and Caveman. Reuse available official skills for package operations, UI, NavMesh, and other supported tasks. Caveman controls conversational brevity; persisted code and skill documentation remain clear English. Tool availability can change; inspect rather than assuming an editor connection.

## Deferred scope

No open world, PvP, trade, rankings, seasons, market economy, persistent guild backend, extra weapons, armor-piece inventory, public matchmaking, cloud saves, or mandatory controller support in the initial release. Cacería doble is conditional additional content. Do not add these through an asset pipeline task.

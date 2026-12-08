---
name: contract-slayers-fusion
description: Implement or diagnose Contract Slayers session lifecycle, Photon Fusion 2 authority, player spawning, room readiness, and networked scene transitions. Use for connection failures and private solo or cooperative sessions, not Unity Netcode or unrelated games.
---

# Contract Slayers Fusion networking

## Project contract

Use Photon Fusion 2 and the installed Simple KCC addon. Preserve the existing networking stack; Unity Multiplayer Play Mode is a test harness, not another transport. Read [session rules](references/session-rules.md) for room, authority, and disconnect behavior.

The design source is the [repository GDD v0.2](../../../Docs/Design/Contract_Slayers_GDD_v0.2.docx), November 9, 2026, sections 2, 4, 9, and 11. Its rules are design inputs, not permission to change unrelated code or run sessions. New explicit user decisions take precedence. Distinguish implemented behavior from design targets.

## Inspect before changing

- Read `AGENTS.md`, `ProjectSettings/ProjectVersion.txt`, package manifest and lockfile, and the relevant scripts, scenes, and prefabs.
- Locate Fusion under `Assets/Photon`, including `NetworkProjectConfig.fusion` and `PhotonAppSettings.asset`. Inspect configuration without exposing credentials or copying account identifiers into reports.
- Discover current callers of session entrypoints and shutdown callbacks. Do not assume a prototype connection script still exists.
- Verify APIs against the installed Fusion sources, XML documentation, or live reflection. Unity package versions do not identify the Fusion SDK version.

## Implement the lifecycle

- Keep connect, connected, failed, and shutdown states observable. Catch startup exceptions as well as unsuccessful start results. Disable duplicate starts while an attempt is pending.
- A Fusion runner is single-use. After failure or shutdown, clean up through supported lifecycle APIs and create a fresh runner for another attempt. Preserve the controller needed to display errors and retry.
- Avoid overlapping start and shutdown tasks, abandoned tasks, and logging every tick. Report the operation and a useful failure reason.
- Validate sender identity, room state, capacity, and per-player contract eligibility on State Authority. A client proposes intent; it cannot grant itself damage, progress, or readiness for another player.
- Clear every ready confirmation when the contract, participants, or any player's configuration changes. Freeze roster, configuration, scaling, and a fresh attempt ID at combat start. Authority owns the clock, participation metrics, achievements, and personal result receipts.
- Deliver confirmed receipts to the matching profiles. Receipt confirmation, receipt arrival, and durable local saving are separate facts. A confirmed receipt already received can be saved after host departure; a client without one records local abandonment.
- Keep current facts in networked state. RPCs carry requests or transient events; an RPC alone is not durable state for joining clients.
- Spawn and despawn gameplay objects through the runner and existing prefab registration. Use Fusion-aware scene management; avoid independent client scene loads that split the room.
- Keep network simulation in Fusion callbacks with tick-based timing. Keep cameras, UI, and purely cosmetic effects local. Never assume Unity `FixedUpdate` is the network tick.
- Support the GDD's solo flow without requiring another player. Inspect existing code before choosing `GameMode.Single` or a one-player host; the GDD does not mandate that API choice.

## Diagnose a stalled connection

Compare host and client logs, start results, selected mode, session name, region, app version, capacity, and SDK configuration. A local host success proves neither client access nor a successful join.

For Multiplayer Play Mode failures, distinguish the main editor, virtual player, and Fusion multi-peer mode. Check logs and clone synchronization before attributing errors to networking. A past missing clone `manifest.json` is a diagnostic clue, not a permanent root cause. Do not repair generated clone files or vendor code speculatively.

If a joined virtual hunter stays at `Sincronizando`, check the profile paths resolved by `TrialSession`. The room rejects duplicate profile identities to protect personal receipts. Virtual editors use independent saves under `Profiles/VirtualPlayers/<clone>`, and explicitly selected disposable fixtures take priority.

When direct editor work is requested and MCP is available, use the available `unity-mcp-orchestrator` skill, inspect instances and editor state, and target only the requested scene. If unavailable, report the limitation and use authorized file-based work. Do not open Play Mode merely to inspect configuration.

## Verification

Choose checks for the changed lifecycle: repeated connect clicks, bad room code, full room, failed start followed by retry, client leaving, host leaving, and returning to the refuge. Report which peers and scenarios actually ran. A successful compile does not prove connectivity.

## Authoritative references

- [NetworkRunner lifecycle](https://doc.photonengine.com/fusion/v2/manual/network-runner)
- [Fusion topology](https://doc.photonengine.com/fusion/v2/manual/network-topologies)
- [Networked properties](https://doc.photonengine.com/fusion/v2/manual/networked-properties)
- [Fusion scene loading](https://doc.photonengine.com/fusion/v2/manual/scene-loading)

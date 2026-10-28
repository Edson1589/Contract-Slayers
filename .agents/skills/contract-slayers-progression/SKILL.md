---
name: contract-slayers-progression
description: Implement Contract Slayers contract selection, readiness requirements, difficulty modifiers, personal rewards, equipment upgrades, attributes, unlocks, and local profile saving with ScriptableObjects. Use for economy and progression rules, not generic inventory frameworks or cloud backends.
---

# Contract Slayers contracts and progression

Read [economy and unlock rules](references/economy-rules.md) before changing formulas, requirements, or saves. Source: GDD v0.1, October 28, 2026, sections 2, 5, 8, 9, and 12. Numbers are initial balance values; distinguish user-approved changes from accidental formula drift.

## Existing architecture first

Inspect the current data assets, consumers, profile format, and save/load entrypoints. Current project folders include `Assets/09_Data` and `Assets/01_Scripts`; preserve established subfolders and namespaces rather than creating a parallel hierarchy. Empty folders are not implemented systems.

Use ScriptableObjects for authored definitions such as boss, contract, recipe, ability, and balance data. Do not store a player's health, inventory, readiness, or owned seals by mutating shared definition assets. Use stable explicit content IDs rather than display names, array positions, or Unity instance IDs in saves and protocol messages. Add types only when the current feature needs them.

## Contract lifecycle

- Show boss, difficulty, condition, reward, and each hunter's missing requirements before accepting.
- The host proposes; every participant qualifies and confirms. Changing the proposal clears readiness. Revalidate the selected definition and all participants at expedition start.
- Maintain 15 base contracts: five bosses times three difficulties. Conditions vary existing encounters rather than becoming new bosses.
- Apply difficulty from normal baseline, then participant scaling. Do not compound normal-to-difficult-to-legendary multipliers.
- Freeze scaling at attempt start. Victory, failure, abandonment, and host loss must be distinct terminal outcomes.
- Keep encounter modifiers composable only to the extent requested by the GDD: one difficult variant condition or the boss's fixed legendary condition. Do not build arbitrary modifier stacking.

## Reward and upgrade boundaries

- Derive reward amounts from the authoritative selected contract, never client-supplied amounts. Give each eligible participant a full personal payout, not a share.
- Separate the authoritative encounter outcome from the local profile commit. Use a stable completion/attempt identifier across repeated delivery and reload.
- Apply reward balances, XP, unlocks, first-victory seals, and the processed-completion record in one profile transaction. Replayed callbacks, reopening results, retrying, or loading a save must not pay twice.
- Validate upgrade range, recipe, available funds, and attribute budget before any deduction. Deduct and grant together; a failed purchase changes neither side.
- Clamp resources and rank ranges. Recompute derived stats from base definitions and allocated ranks; do not repeatedly multiply already-upgraded values.
- Local saves and a player-controlled host are not a trusted anti-cheat backend. Do not claim otherwise or add cloud services without a request.

## Local persistence

- Save each player's own profile under an appropriate writable application-data location. Do not save into `Assets`, imported packages, or definition assets.
- Version the actual save schema. Reject invalid values and handle missing, truncated, or unsupported saves without silently overwriting recoverable progress.
- Write a temporary file and use a platform-supported atomic replacement strategy, preserving recovery data as appropriate. Check platform behavior instead of assuming desktop filesystem semantics everywhere.
- Persist one coherent snapshot containing progress and payment deduplication. Do not delete the old save before a replacement succeeds. Surface save failures and avoid reporting a durable success before the write completes.
- Implement migrations only for formats that exist. No account system, cloud sync, trading, random loot, or armor inventory is required by version one.

## Verification

Use focused checks for the changed rule: reward applied twice yields one payment; insufficient funds leave the profile unchanged; unlock prerequisites cover every hunter; save/reload preserves progress; interrupted writes do not erase the last valid profile. Include the numerical examples in the reference when implementing those formulas.

Use the official Unity UI skill when building contract or results panels. UI displays validated model state and does not implement its own reward formulas. Use Fusion networking guidance for authoritative requests, not a second networking stack.

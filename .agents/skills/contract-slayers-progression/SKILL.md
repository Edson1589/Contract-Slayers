---
name: contract-slayers-progression
description: Implement Contract Slayers campaign access, PM tree, seven equipment slots, recipes, achievements, mastery, result receipts, and recoverable local profiles. Use for progression and economy rules; UI layout and authoritative hit resolution belong to their own skills.
---

# Contract Slayers contracts and progression

Source: [GDD v0.2](../../../Docs/Design/Contract_Slayers_GDD_v0.2.docx), November 9, 2026, sections 2 and 5-9, plus 11.2. Read only the references needed for the task:

- [Economy, unlocks, equipment, caps, and profile migration](references/economy-rules.md) for payments, purchases, derived stats, and saves.
- [PM tree](references/upgrade-tree.md) for rank prerequisites, the exclusive Equilibrio and Potencia choice, reassignment, and the active spending cap.
- [Hunt record, participation, mastery, and receipts](references/hunt-record.md) for personal metrics, eligibility, achievements, and exactly-once application.
- [Technique definitions](../contract-slayers-combat/references/combat-rules.md) when modifying an equipped technique's gameplay effect.

Balance values are provisional. Keep user-approved changes distinct from accidental formula drift.

## Existing architecture first

Inspect the current data assets, consumers, profile format, and save/load entrypoints. Current project folders include `Assets/09_Data` and `Assets/01_Scripts`; preserve established subfolders and namespaces rather than creating a parallel hierarchy. Empty folders are not implemented systems.

Use ScriptableObjects for authored definitions such as boss, contract, recipe, ability, and balance data. Do not store a player's health, inventory, readiness, or owned seals by mutating shared definition assets. Use stable explicit content IDs rather than display names, array positions, or Unity instance IDs in saves and protocol messages. Add types only when the current feature needs them.

## Contract lifecycle

- Show one contract per boss: arena, payment, completion state, and each hunter's missing access requirement.
- Every hunter qualifies through their own profile. Any synchronized room member can propose, and the host starts the [group ready check countdown](../contract-slayers-fusion/references/session-rules.md). Revalidate before departure and freeze roster/configuration at combat start.
- Guardian is available on the first refuge visit, including for new profiles in private rooms. Its seal opens II/III/IV in parallel. All four earlier seals open V and five seals grant Gremio Supremo. Repetition remains available.
- Achievements, mastery, purchases, and PM spending never gate campaign access. The active catalog has five contracts and no difficulty/condition selector, XP, or levels.
- Freeze scaling at attempt start. Distinguish a valid victory, victory without participation, group defeat, abandonment, and technical cancellation. A spectator can earn base payment after contributing; feats have stricter requirements.

## Reward and upgrade boundaries

- Derive reward amounts from the authoritative selected contract, never client-supplied amounts. Give each eligible participant a full personal payout, not a share.
- Separate the authoritative encounter outcome from the local profile commit. Use a stable completion/attempt identifier across repeated delivery and reload.
- Journal each received personal receipt before applying it to a profile copy. Atomically commit balances, counters, unlocks, unique achievements, mastery, PM, and the applied ID. Duplicate receipt delivery or recovery returns the original stored result without crediting again.
- Validate node prerequisites, rank limits, slot/recipe ownership, currencies, and PM budget before deduction. Purchase or full free tree reset commits balance and configuration together. Duplicate purchase confirmation cannot charge twice.
- Clamp resources and rank ranges. Recompute derived stats from base definitions and allocated ranks; do not repeatedly multiply already-upgraded values.
- Local saves and a player-controlled host are not a trusted anti-cheat backend. Do not claim otherwise or add cloud services without a request.

## Local persistence

- Save each player's own profile under an appropriate writable application-data location. Do not save into `Assets`, imported packages, or definition assets.
- Version the actual save schema. Reject invalid values and handle missing, truncated, or unsupported saves without silently overwriting recoverable progress.
- Write a temporary file and use a platform-supported atomic replacement strategy, preserving recovery data as appropriate. Check platform behavior instead of assuming desktop filesystem semantics everywhere.
- Persist one coherent snapshot containing progress and payment deduplication. Do not delete the old save before a replacement succeeds. Surface save failures and avoid reporting a durable success before the write completes.
- Implement migrations only for formats that exist, using the source mapping and backup rules in the economy reference. Do not infer old material equivalence from shared boss families. The base design includes seven equipment slots and deterministic variants, without random loot, trading, accounts, or cloud sync.

## Verification

Use focused checks for the changed rule: reward applied twice yields one payment; insufficient funds leave the profile unchanged; unlock prerequisites cover every hunter; save/reload preserves progress; interrupted writes do not erase the last valid profile. Include the numerical examples in the reference when implementing those formulas.

Use `contract-slayers-ui` for contract, tree, equipment, record, and results panels. UI displays validated model state and never duplicates reward or stat formulas. Use the Fusion skill for authoritative requests and receipt delivery.

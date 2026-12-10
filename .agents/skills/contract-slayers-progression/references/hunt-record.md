# Personal hunt records, eligibility, and receipts

Source: [GDD v0.2](../../../../Docs/Design/Contract_Slayers_GDD_v0.2.docx), November 9, 2026, sections 4.2-4.3 and 9; checklist T021-T025, T029, T037-T041, T061-T062. Balance thresholds are provisional.

## Effective contribution and eligibility

Authority records effective damage, effective posture, completed rescues, phase participation, life loss, flask applications, healing received, and boss identity events per profile. Damage excludes overkill and invalid hits; posture excludes excess beyond threshold and contributions during exposure. Self-damage is not contribution. Keep trigger, attack, and sequence identity needed for reactive/identity events.

In a group, base participation requires both:

1. Two valid contributions at least 2 s apart. A contribution is effective damage, effective posture, or a completed ally rescue.
2. At least 2% of scaled boss health in effective damage, 5% of scaled posture threshold in effective posture, or one completed rescue.

Solo credits the active hunter resolving the attempt. A present spectator who contributed can receive the base victory payment. Victory without participation gives no payment, victory count, seal, or unlocks; show the missing criterion.

A feat-eligible victory additionally requires presence from start to result and zero falls. In a group, also require one valid contribution in each phase and at least 2% effective damage or 5% effective posture over the attempt. A rescue counts for phase participation but alone cannot meet this damage/posture minimum. Solo requires presence and finishing standing.

If boss and hunters reach zero in the same simulation step, victory wins, while life loss and falls from that step still affect personal eligibility. Present participating profiles gain a defeat on group defeat; abandonment/cancellation does not add victory or defeat. Losses do not reset accumulated victories.

## Unique PM achievements per boss

| Achievement | Condition | Unique PM |
| --- | --- | --- |
| Primera victoria | Valid victory counter crosses 0 to 1 | 2 |
| Tres victorias | Counter reaches 3 valid victories | 1 |
| Diez victorias | Counter reaches 10 valid victories | 1 |
| Sin curaciones | Feat-eligible win with zero own flask applications and zero health restoration received, excluding initial reset | 1 |
| Sin recibir daño | Feat-eligible win with zero effective life loss, including block chip and hazards | 1 |

Maximum 6 PM per boss, 30 across five. Multiple achievements can unlock in the same victory. Later qualifying wins can update feat counters without repeating PM. A flask applied at full health invalidates Sin curaciones even if restoration is zero; interrupted use before application does not. A teammate's flask affects that teammate, and healing another hunter affects the receiver's healing flag. Parry/evasion without life loss preserves Sin recibir daño.

Each boss's identity achievement grants a cosmetic emblem, not another PM. It uses the same feat eligibility and must be completed within one attempt. Read [identity event requirements](../../contract-slayers-boss-ai/references/boss-rules.md).

## Records and mastery

Store per-boss/profile victories, defeats, best times by initial group size, no-damage/no-healing win counters, earned/pending achievements, PM, rewards, seals, and mastery. Combat time runs from attempt start to the validated winning impact, including transitions, downed time, and arena menus.

| Rank | Saved cumulative requirement | Recognition |
| --- | --- | --- |
| Aprendiz | Contract opens | Record dossier and silhouette |
| Cazador | 1 valid victory | Campaign seal and 3D trophy in the refuge |
| Veterano | 3 valid victories and 1 distinct merit | Gilt insets on the trophy plaque |
| Maestro | 5 valid victories and 2 distinct merits | Maestro badge |

The local campaign seal drives trophy visibility. Mastery and identity drive the additional decorations. Each peer reads its own profile.

Merits are unique categories per boss: no damage, no healing, identity, and fast time. Identity plus fast time can satisfy Maestro without either flawless feat. The 10-victory PM milestone is separate from Maestro. Mastery and the campaign title can coexist; neither mastery nor merits gate access.

Fast-time merits require feat eligibility: I ≤5:30, II ≤6:00, III ≤6:30, IV ≤6:30, V ≤8:00. The initial threshold is the same across group sizes, while records remain separated by initial size. Earning the fast merit at any size grants it once per boss. Ordinary best times accept any valid victory.

## Durable result receipts

Authority generates one receipt per profile with stable attempt ID, boss ID, initial group size, result, and personal metrics. Validate ownership and content against known definitions; a client cannot grant its own victory or nominate reward amounts.

1. Persist a received confirmed receipt in a local journal.
2. Apply it to a copy of the profile. Resolve counters, payment, unique rewards, seals, techniques, recipes, achievements, mastery, credited PM, and applied receipt ID together.
3. Atomically replace the profile. A retry processes the same receipt; an already-applied ID returns its saved result without crediting again.

Deduplicate achievement rewards by boss/profile/achievement as well as attempt receipts. UI must distinguish confirmed result from pending local save. Recover journaled pending receipts on startup or after loading a valid backup. Never report durable success before replacement succeeds.

Host departure before confirmation cancels. A confirmed receipt already received can still be saved after closure. Losing connection before receiving it means local abandonment; do not reconstruct victory from client messages or add reconnect delivery. Preserve backups and pending receipts on failure.

Focused checks should cover duplicate receipt/reward delivery, interrupted journal-to-profile saving, backup recovery, active spectator versus inactive hunter, rescue-only base eligibility versus feat rejection, block chip, full-health flask, per-phase contribution, simultaneous death, and repeated qualifying wins after unique PM is exhausted. Runtime evidence remains separate from static/editor checks.

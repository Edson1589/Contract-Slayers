# Acceptance scenarios

Source: GDD v0.1, sections 3 through 12, plus the sequential checklist dated October 29, 2026. Select relevant cases; this is not an instruction to run every test for every change. Exact timings and balance are initial targets. Use the [phase map](sequential-checklist.md) for task ranges and additional phase/release gates.

## Session and input

| Setup and action | Observable expectation |
| --- | --- |
| Start solo, then separately test two and four hunters | Contracts can complete in every specified group size; no class/ability is mandatory |
| Click connect repeatedly during a pending start | One startup attempt; useful pending status; no duplicate runners |
| Join invalid or full room; then retry a valid room | Visible reason; fresh usable runner for the retry |
| Join in refuge; attempt a new join during combat | Refuge join works; combat join is rejected without disturbing the fight |
| Change proposed contract after players confirm | Readiness clears; all members see the same new requirements and reward |
| One member lacks a required victory/seal | Expedition cannot start; missing individual requirement is visible |
| Client leaves during combat | Remaining players continue; boss health/posture scaling does not change |
| Host leaves during combat or after a saved payment | Session ends with an explanation; no pending payment or penalty; existing progress and already-confirmed, saved payments survive (T047) |
| Open an online menu | Session continues; menu input does not trigger attacks |
| Vary rendering FPS relative to tick rate | One-shot input is neither lost nor duplicated; held actions behave consistently |

## Combat, AI, and fairness

| Setup and action | Observable expectation |
| --- | --- |
| Keep one sword strike overlapping for multiple ticks | Damage follows the specified per-attack hit policy, not frames of overlap |
| Dodge through an attack near the invulnerability boundary | Authoritative resolution agrees with the documented window; no wall traversal |
| Parry marked and unmarked attacks | Only marked attacks can be parried; areas and charges are not canceled by parry |
| Exhaust stamina while blocking | Defined vulnerable opening; stamina never becomes an unintended credit |
| Switch aggro or use Desafío during an active attack | Target changes at a permitted sequence boundary; no instant impact-turn |
| Cross 50% health with a large hit | One announced phase transition; posture reset; no unavoidable transition damage |
| Boss V crosses 20% in phase two | Its second fury triggers once without overlapping the first fury; no invented phase three (T101) |
| Break posture; retry; defeat boss with hazards active | Exposure lasts the intended time; no stale timers/hitboxes/hazards survive cleanup |
| Use Caza sin auxilio | Healing and rescue are unavailable; zero health means spectating; no standing hunters means failure |
| Use Furia prolongada or Terreno inestable | Fury shows its 25-second timer and 80% reduction; hazard sectors retain a safe route |
| Rescue after first fall; fall again; test rescue interruption | 20-second downed limit, three-second rescue, damage interruption, one rescue, 35% restored health |
| Touch boss outside an active damaging attack | No generic contact damage |
| Simulate 80 to 150 ms latency | Review remote dodge/hit fairness and telegraphs; record delay semantics and observed mismatch |

The GDD does not specify a packet-loss percentage, FPS threshold, or maximum error tolerance. Choose and label any extra engineering test settings; do not present them as approved design requirements.

## Economy and saves

| Setup and action | Observable expectation |
| --- | --- |
| Resolve the same completed attempt twice; reopen results; reload | Exactly one personal payout; one first-win seal |
| Win a difficult variant | 212 coins, three family materials, 150 XP at the initial balance |
| Win legendary with its mandatory condition | 250 coins, four materials, 200 XP; no extra condition multiplier |
| Try an unaffordable or capped upgrade | No partial deduction and no extra rank |
| Pay for all sword/shield ranks | Total 1900 coins, four iron, six fangs, eight cores |
| Reach level ten | 1800 cumulative XP; nine earned points; per-attribute cap three |
| Save, close, reopen; exercise failed/interrupted writes | Profile survives; recoverable previous progress is not silently replaced |
| Join a more advanced host | Personal unlocks and profile remain individual |
| Repeat one normal boss three times | Does not satisfy three distinct normal victories |
| Complete practice; close and reopen; repeat from training | Tutorial completion persists; repeat remains available without blocking board access (T031, T033-T034) |

## Human and content acceptance

- After two attempts, a new player can explain the cues and responses for at least two boss-I attacks.
- All five bosses are beatable using dodge without mandatory parry, specialist equipment, or a second player.
- Testers distinguish IV from I and V from III through combat decisions, not only appearance.
- Verify boss and nearby floor visibility, camera collision, readable text, non-color-only alerts, and reduced camera motion.
- Run a fresh profile through the full unlock path to all five legendary seals; no progression dead end.
- Record voluntary replay choices; forced farming is not evidence of replay interest.
- Initial successful-fight targets: normal four to seven minutes, legendary six to ten. Campaign six to ten hours; exploration/mastery twelve to twenty. These are hypotheses, not verified completion times.

## GDD milestone gates

These four milestones are distinct from the checklist's 15 phases. Use the source task's completion criterion to close individual tasks; this summary alone is insufficient.

1. Combat prototype: hunter, sword, dodge, boss I normal; readable and satisfying without upgrades.
2. Vertical slice: refuge-contract-result loop, one upgrade, rewards, two phases, stable one-to-four-player attempts and progress.
3. Base campaign: three families, five identities, 15 contracts, essential conditions, attributes, three abilities, seals, reachable ending.
4. Stabilization: full-session failures, camera, information, balance, and saving resolved before optional expansion.

Report which gate and cases are being evaluated. Do not equate the prototype with campaign completion.

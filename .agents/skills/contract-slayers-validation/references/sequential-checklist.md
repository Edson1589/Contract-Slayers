# Sequential checklist and phase acceptance

Source: [repository sequential checklist](../../../../Docs/Design/Contract_Slayers_Checklist_Secuencial.docx), October 29, 2026, based on the [GDD v0.1](../../../../Docs/Design/Contract_Slayers_GDD.docx). This is a phase map and a summary of workflow constraints, not a replacement for the original task definitions. Neither document records the current checkout's completion status.

## Milestones and phases

| Milestone | Tasks | Required outcome |
| --- | --- | --- |
| 1: Combat prototype | T001-T024 | Readable, satisfying normal Guardian with starting equipment |
| 2: Vertical slice | T025-T056 | Refuge, contract, payment, upgrade, saving, stable one-to-four-player attempts |
| 3: Base campaign | T057-T104 | Three families, five bosses, 15 contracts, essential conditions, five seals and final title |
| 4: Initial release | T105-T120 | Final presentation, full-session checks, validated candidate and retained sources |

| Checklist phase | Tasks | Scope and exit evidence |
| --- | --- | --- |
| 01: Playable foundation | T001-T008 | Solo simulation, movement, camera, input, resources, observable reset |
| 02: Hunter combat | T009-T016 | Action windows, light/heavy, confirmed hits, dodge, block/parry, healing |
| 03: Guardian and prototype | T017-T024 | Two-phase boss I, posture, retry, standalone prototype, new-player readability |
| 04: Refuge and contract loop | T025-T032 | Services, solo preparation, safe arrival and threshold, results, menus, repeatable practice; three cycles covering defeat, abandonment, victory |
| 05: Profile, rewards, first upgrade | T033-T040 | Versioned local profile, safe saving, unique payout, actual results, rank-one purchases, Impulso, persistence in a build |
| 06: Private room and synchronization | T041-T048 | Room code, independent profiles, synchronized combat/travel/results; two computers complete at least three attempts including victory and defeat |
| 07: Cooperation and slice acceptance | T049-T056 | Targeting, fixed scaling, downed/rescue/spectator states, disconnects, HUD; cycles with one, two, three, four hunters and 80-150 ms latency checks |
| 08: Campaign progression | T057-T064 | Levels, attributes, loadout limits, all recipes, unlocks, 15 definitions, three abilities using test data |
| 09: Beast family | T065-T072 | Heath arena, boss II normal/difficult, Aliento unlock, solo/four-player evidence, rank-two purchase |
| 10: Guardian family | T073-T080 | Modular ruins, boss III, waves/core openings, Desafío, full equipment costs and persistence |
| 11: Normal campaign | T081-T088 | Bosses IV/V normal/difficult; distinct decisions from I/III; fresh-profile normal route |
| 12: Conditions and difficult variants | T089-T096 | Condition activation/cleanup, four essential conditions, compatible difficult variants, correct bonuses, four-player checks |
| 13: Legendary campaign | T097-T104 | Five fixed legendary conditions, seals/title, all contract requirements/payments, fresh-profile completion |
| 14: Presentation and accessibility | T105-T112 | Hunter/family animation, environments, VFX/audio/UI, options, introduction; revalidate combat readability |
| 15: Stabilization and release | T113-T120 | Measured PC target, campaign matrix, recovery/balance fixes, versioned candidate/credits, clean-install and two-computer checks, retained validated build/sources/balance |

## Applying the order

- Follow task numbers and their explicit prerequisites. The source assumes earlier tasks and phases have met their completion criteria. Record unmet gates; user-directed work out of order does not close them.
- Check the requested task's original `Previas` and `Hecho` fields in the repository checklist; do not infer them from this summary.
- Keep phase 04's expected reward display separate from phase 05's persistent payout. Solo Fusion foundations precede private multiplayer in phase 06; one-to-four-player slice acceptance closes in phase 07.
- Early placeholders must preserve essential cues and mechanics. Phase 14 adds final presentation after campaign validation; it does not defer readable telegraphs or safe saving until polish.
- Keep implementation, static/editor checks, user gameplay, standalone checks, and multiplayer evidence separate. Do not enter or exit Play Mode; provide manual procedures for runtime criteria.
- Record the tested revision/change and outcome at phase closure. Pending gameplay or human checks leave acceptance pending even when implementation exists.
- Cacería doble and other conditional expansions remain after T120; a prototype or vertical slice does not replace the five-legendary campaign.

## Checklist refinements

- **T031, T033-T034:** offer the initial movement, lock-on, attack, dodge, and healing practice; allow repetition from training without blocking board access. Persist tutorial completion with the profile.
- **T047:** host departure ends the session without a pending payout or penalty; already-confirmed, saved payments remain intact.
- **T055-T056:** slice acceptance includes one, two, three, and four hunters; review online fairness at 80-150 ms simulated latency.
- **T093:** Acecho continuo is exclusive to legendary II, not a generic difficult condition.
- **T101:** boss V triggers fury once at 50% and once at 20%, without overlapping fury states. Lethal-hit precedence and scheduling when one hit crosses both thresholds still need an explicit rule.
- **T113-T120:** choose and record a PC performance target and reference hardware; test all 15 contracts with one, two, and four players, including 20-40-minute sessions. Retain candidate version, licenses/credits, known issues, test evidence, and matching build/sources/balance. These are acceptance requirements, not authorization to run builds or sessions.

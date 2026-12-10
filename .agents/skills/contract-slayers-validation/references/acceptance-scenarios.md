# V0.2 acceptance scenarios

Source: [GDD v0.2](../../../../Docs/Design/Contract_Slayers_GDD_v0.2.docx), November 9, 2026, sections 2-13, and its [development checklist](../../../../Docs/Design/Contract_Slayers_Checklist_Desarrollo_v0.2.docx). Select only cases affected by the request. See the [phase map](sequential-checklist.md) for source task ranges. These cases are not instructions to run gameplay or builds.

## Campaign and preparation

| Setup and action | Observable expectation |
| --- | --- |
| Fresh profile enters the refuge solo or joins a private room | Guardian is immediately available. Later contracts show their personal seal requirements |
| Defeat Guardian, then choose different intermediate orders | II/III/IV open in parallel; V requires all four prior seals; five seals give Gremio Supremo |
| Join an advanced host with an ineligible profile | Departure is blocked with the personal missing requirement; host progress does not grant access |
| Repeat an unlocked boss | Same unique encounter remains available; resources repeat, unique seals/PM do not |
| From a solo refuge, open an eligible contract and start | One action loads its arena. Locked contracts display the missing personal requirements |
| A guest proposes while another hunter uses a refuge service | Everyone sees the current proposal. The notice names the proposer and boss and opens the dossier on request. Only an eligible proposer starts ready |
| Two hunters propose from the same room revision | One proposal wins. An outdated request cannot overwrite it. Changing the active contract resets the other hunters' readiness |
| Join, leave, change a configuration, or cancel readiness during the countdown | Countdown cancels. New hunters remain pending. Departure revalidates personal access when everyone is ready again |
| Host starts a fully ready group | All peers see the same three-second countdown and load the arena once. Guests can cancel their readiness |
| Start/retry at group threshold or confirmation | New attempt ID/clock, fixed roster/configuration/scaling, resources reset once |
| Inspect all active menus/routes | Five contracts; no active difficulty/mandatory-condition selector, XP, or levels |

## Combat, boss identity, and fairness

| Setup and action | Observable expectation |
| --- | --- |
| Sword volume overlaps for several ticks; execute full light chain | One hit per volume/target and a separate cost for each executed strike; no generic boss contact damage |
| Spend a full starting stamina pool without regeneration | Two light-light-heavy chains and one dodge spend exactly 110 stamina. New attacks require recovery |
| Press guard with enough/insufficient parry stamina | Affordable press costs 12 and opens 0.15 s; insufficient stamina guards without parry |
| Block with cost exactly equal to remaining stamina | Guard breaks for 1 s; that hit has no shield reduction |
| Combine mitigation and valid guard | General mitigation applies first, then 80% shield absorption; residual life loss counts against no-damage |
| Dodge at invulnerability boundary near walls/bodies | Base and Paso Espectral invulnerability boundaries, full vulnerable recovery, authored distance and collision |
| Interrupt flask before application; then apply at full health | Early interruption keeps charge; application consumes/records use even with zero restoration |
| Cross health and posture thresholds on one impact | Death precedes transition, transition precedes break; effective posture credit excludes excess |
| Cross a threshold during exposure or multiple thresholds nonlethally | Transition starts after crossing impact action ends; ordered threshold transitions occur once before attacks resume |
| Retry/defeat during hazards or transition | No stale attack, phase trigger, strip, pulse, timer, or identity event survives |
| Guardian short combo versus delayed third; overhead strip | Distinct cues before impact; 2 s strip, once per player, exits on both sides |
| Colmillo second charge targets another hunter | New scrape/cue before second pass, no mid-pass turn, final punish window |
| Monolito two waves and exposed core | Second pulse +0.95 s, valid exits for four, wave block base cost 50, no angle/gear damage gate |
| Cripta delayed overhead and sweep | Same target, continuous corridor, strips last 2.2 s and hit once; next pattern waits for cleanup |
| Soberano crosses 55% then 20% | Three phases and two recognizable last-phase chains; collapse has no residual hazard during pulse |
| Browse the eight techniques on a fresh profile, equip and remove in the refuge | Preview matches the saved and host-confirmed effects. Switching preserves or clamps existing resources. Changes clear readiness and expedition loadouts stay fixed |
| Test Paso de retorno, Bastión, Aliento, Corte, and Juramento | Collision-limited step and one timed return, unblockable absorption, actions at zero stamina, immediate frontal strike, and a shared sword/wave impact |

Every boss must be beatable solo with starting equipment, zero PM spent, and no boss-earned techniques. Dodging can be the main defense; at least one safe punish opening exists per boss. Testers must distinguish I/IV and III/V by combat responses.

## Cooperation and personal results

| Setup and action | Observable expectation |
| --- | --- |
| Complete with initial sizes 1, 2, 3, and 4 | Health/posture ×1.00/1.70/2.40/3.10; damage and telegraphs unchanged |
| Client leaves; retry a bad/full room; repeatedly click connect | Remaining encounter keeps scaling; errors/retry are usable, no duplicate start or reused dead runner |
| First fall, canceled rescue, successful rescue, second fall, timeout | 20 s downed, 3 s channel interrupted by damage/distance/release, one rescue at 35% health, then spectator |
| Boss and party die in the same simulation step | Victory takes precedence; that step's life loss/falls still affect feats |
| Compare contributor spectator and idle survivor | Eligible present spectator can receive base payment; idle survivor receives no payment/win/unlocks |
| Group base contribution at boundary | Two contributions at least 2 s apart plus 2% scaled health damage, 5% scaled posture, or a completed rescue |
| Rescue-only participant versus feat candidate | Rescue can meet base minimum; feats additionally require presence, zero falls, every-phase contribution, and damage/posture threshold |
| Skip contribution in one phase | Base reward can remain eligible; feat and identity rewards are rejected |
| Host exits before confirmation, after receipt arrival, or after save | Before confirmation cancels; received confirmed receipt remains applicable while save pending; saved progress survives |
| Client disconnects before receipt arrival | Local abandonment; no reconstructed victory from client claims |
| Open an online menu or vary render/tick rates | Simulation/clock continue, menu input causes no attacks, one-shot actions are not lost/duplicated |
| Simulate 80 ms and separately 150 ms | Compare host/client cues, impacts, dodge, parry, downed states, transitions, and personal result; record actual peers and delay semantics |

Multiplayer Play Mode and Fusion multi-peer are distinct harnesses. Record whether delay is RTT or one-way and which peers/scenarios ran. No GDD packet-loss percentage, FPS threshold, or maximum error tolerance is prescribed; label added engineering settings as such.

## PM, achievements, equipment, and saving

| Setup and action | Observable expectation |
| --- | --- |
| First/third/tenth win and both feats, including coincident unlocks | Unique PM 2/1/1/1/1: six per boss, 30 campaign; later qualifying wins update counters without repeating PM |
| Teammate uses flask; local player blocks with chip or receives healing | Personal indicators attributed correctly; own full-health flask invalidates no-healing, chip invalidates no-damage |
| Complete each identity challenge | Correct attack/sequence linkage within one feat-eligible win; cosmetic emblem, no extra PM |
| Test each node/rank and invalid dependency | 17 nodes, three 12 PM core branches, one exclusive 2 PM technique choice. Free switching and no deduction on rejection |
| Configure with 2, 10, and 30 PM; reset in refuge | Valid prerequisites, at most 30 active, exact free refund and coherent saved balance/configuration |
| Compare historical credited PM and active capacity | UI distinguishes them; future sources cannot silently raise active cap |
| Combine tree, smithing, variants, and technique | +30% damage, +35% percentage posture, 112 life, 121 stamina, +7% speed, 12% mitigation, fixed defense windows |
| Combine techniques, PM and equipment | Verify the exclusive 2-PM nodes, the three Brasa Vital examples, block and parry, Juramento at 35%, refunds below cost and co-op posture protection |
| Apply technique damage, posture, and fractional costs | Impulso adds a flat amount after sword modifiers. Corte uses a separate attack. Applied integer values round half up. Stamina and costs keep decimals |
| Buy R1 after Guardian | 100 coins + one guild fragment; victory payment 120 + one fragment + two Hierros de ceniza |
| Buy ranks/variants, switch equipped piece | Rank costs 100/220/360 and fragments 1/2/3, correct slot caps, recipe 140 + two exclusive material, slot ranks preserved |
| Reject unaffordable/capped purchase or resend confirmation | No partial deduction, duplicate charge, extra rank, or duplicate item |
| Resolve same receipt twice; restart after journaling; recover valid backup | One coherent payment/counter/PM/unlock application; pending receipt is recoverable |
| Fail save or use corrupt/unsupported input | Preserve recoverable profile and journal; show confirmed result versus pending save |
| Migrate identifiable prior profile twice | At most one recognized win and 2 PM per boss, no retroactive resources/feats/XP conversion, backup uncertain data, no duplicate migration |

For exact slot caps, recipe tradeoffs, nodes, techniques, receipt fields, and eligibility, read the relevant progression/combat references instead of duplicating formulas in tests or UI.

## Mastery, UI, and human evidence

- Records separate initial group sizes. Ordinary best time accepts a valid win; fast merit requires feat eligibility.
- Aprendiz on access, Cazador at one valid win, Veterano at three plus one distinct merit, Maestro at five plus two. Identity plus fast merit can reach Maestro; ten wins are a separate PM milestone.
- Initial fast thresholds: I 5:30, II 6:00, III/IV 6:30, V 8:00. Award once per boss regardless of qualifying group size.
- New players identify cue/response for two Guardian attacks after two attempts. Test silhouette, sound, shape, reduced effects, camera/floor visibility, and four-player clutter.
- Inspect compact life/stamina, flask icons, passive technique label, allies/rescue, top-center boss posture/life/phase, PM/recipe requirements, record criteria, and personal result/save/inelegibility state.
- Check text scaling, Spanish glyphs, focus/disabled/error feedback, sensitivity/inversion, reduced shake, separate volumes, and first-defeat hint per boss.
- T070 measures purchases, participation, routes to Maestro, and 2/10/30-PM configurations. Session 20-40 min, campaign 6-10 h, mastery 12-20 h, successful I-IV 4-7 min and V 6-9 min are hypotheses, not verified times.
- T071 requires an authorized PC build checked end to end with clean profiles: startup/input, solo campaign, private room, restart persistence, and Gremio Supremo. T072 retains evidence, fixes blockers, and separates pending polish/expansion.

Report passed, failed, or not run per selected criterion and source task. Static inspection or authored assets cannot establish gameplay, human learning, rendered readability, standalone, or multiplayer acceptance.

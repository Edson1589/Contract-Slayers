# Boss identities and encounter modifiers

Source: GDD v0.1, sections 3 through 7, with the T101 refinement from the sequential checklist dated October 29, 2026. Names are content identifiers; preserve Spanish display names unless localization is requested.

## Shared rules

Every boss has two phases, switching once at 50% health. Heavy attacks and parries build shared posture. A break opens three seconds of vulnerability; posture resets on phase change. No mandatory synchronized executions, elemental gear checks, or mechanic requiring two players.

Health/posture scaling for one through four hunters is 1.0, 1.7, 2.4, and 3.1. Player count does not scale damage. Difficult health/damage are 1.35/1.20 of normal; legendary are 1.65/1.35. Apply participant scaling afterward. Telegraph clarity must survive reduced recoveries.

## Boss roster

| Boss | Family and normal attacks | Phase two | Legendary identity |
| --- | --- | --- | --- |
| I: Guardián de Ceniza | Armed humanoid; two slashes, parryable thrust, unblockable vertical heavy | Delayed third combo strike; vertical heavy leaves a marked temporary ash strip | Caza sin auxilio; distinct cues for two- and three-hit combos |
| II: Colmillo del Brezal | Quadruped; straight committed charge, double bite, tail sweep | Second charge after a pause; leap with marked landing area | Acecho continuo; shorter charge pauses but recovery after every pair |
| III: Centinela del Monolito | Heavy guardian; slow punch, wide sweep, radial stomp wave | Two wave pulses; alternating impact zones with escape routes | Furia prolongada at phase-two entry |
| IV: Verdugo de la Cripta | Humanoid reused from I; horizontal slash, thrust, delayed overhead with a distinctive sound | Sweep after overhead; floor hazard strips | Terreno inestable throughout the encounter |
| V: Soberano de la Ruina | Guardian reused from III; heavy sweep, double frontal hit, radial wave | Fixed three-action sequences of waves and impact zones | Furia prolongada at 50% and again at 20% health |

Boss I exposes flanks/back after a missed vertical heavy. Boss II exposes a punish window after a sidestepped charge and warns before punishing prolonged rear positioning. Boss III exposes its core after a two-arm hit. Boss IV exposes recovery after the complete combo and permits parrying the thrust. Boss V exposes its core after a sequence for longer than III.

Boss V's 20% trigger must latch independently of its phase transition. Checklist T101 requires one fury per threshold without overlapping fury states. Lethal-hit precedence, scheduling when one hit crosses both thresholds, and ordering with posture exposure remain unspecified; settle relevant ambiguities before coding them.

## Conditions

- **Caza sin auxilio:** disables every health restoration, including rescues. Zero health means spectating; an all-downed group fails. Optional difficult variant and mandatory legendary I.
- **Furia prolongada:** 25-second fury with 80% damage reduction, followed by exhaustion. Optional difficult variant and mandatory legendary III/V. Exact exhaustion duration is unspecified.
- **Terreno inestable:** marked hazards alternate among arena sectors; always retain a safe zone. Optional difficult variant and mandatory legendary IV.
- **Acecho continuo:** exclusive legendary II condition. No numeric pause reduction is specified; tune without removing the punish window.
- **Cacería doble:** two smaller beasts of the same family; both must die. Deferred until camera, attention management, and performance are validated.

Difficult variants permit one selected condition. Legendary conditions are fixed by encounter. Do not freely combine modifiers. Reduced gravity appeared in an early pitch but is not a condition specified by this GDD.

## Construction gates

1. Prototype hunter, sword, dodge, and boss I normal in a simple arena. Validate readability and satisfaction without progression.
2. Vertical slice: refuge, contract, result, rewards, one upgrade, both phases, and one-to-four-player room stability.
3. Base campaign: three families, five identities, 15 contracts, required conditions, attributes, three skills, and seals.
4. Stabilize camera, balance, information, and saves before optional content.

A partial prototype is not completion of the five-legendary campaign.

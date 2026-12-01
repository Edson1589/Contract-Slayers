# Boss combat tactics

Each of the five active boss prefabs loads its arsenal from the **Tactics** section of its existing `*Combat.asset`. An entire arsenal is eligible in phase one. Attack selection still requires a valid target, spacing, cooldown, placement and a compatible field. The Guardián uses heat and overload, the Colmillo keeps collision stun and exhaustion, the Centinela keeps armor and fragments, the Verdugo keeps the pact and linked legion, and the Soberano keeps royal recoveries and its two ultimates.

## Inspector

| Field | What it controls |
| --- | --- |
| Moves | Pattern, category, distance, facing, weight, individual and shared cooldowns, pressure cost and cover requirement. |
| Links | Allowed source and destination patterns with independent continuation chances and selection weights. |
| Phases | Pursuit speed and spacing, decision interval, post-recovery pause, cooldown multiplier, special attack weight and continuation chance. |
| Pressure | Each phase defines a solo budget and capacity per additional standing hunter. Active actors and hazards spend this budget. |
| Maximum Repeat and Maximum Combo Strikes | Repetition limit within the recent attack window and maximum number of strikes across a chain. |

The controller chooses and resolves attacks on Fusion State Authority. It samples positions, facing, cover, arena clearance, posture and existing threats at decision points. Attack and category history influence the draw. Recent links and completed native combos reduce the weight of repeating the same chain. Blocked pursuit uses short swept detours over walkable floor.

A continuation may use the configured portion of the outgoing attack's recovery. Each incoming attack starts its own windup and cues. Closing attacks, core exposures, posture breaks and other intentional punish windows use their authored timings. Cooldowns and history survive phase changes and reset on a new attempt. The Soberano's two royal chains gain weight in the last phase until their final recoveries have appeared. Fin del asedio retains its final-phase requirement.

Summons reserve an attack warning with the boss. The pressure checks count summon strikes, projectiles, area hazards, obstacles and movement control. The two Ruin ultimates share a cooldown and require a clear field. Compatibility checks can allow a light attack during a fading projectile or a ground cast around existing obstacles when the budget and escape checks permit it.

## Verification

Run `Contract Slayers/Validate Shared Boss Tactics (Edit Mode)` for the five linked assets, phase eligibility, contextual selection, repeat limits, combo timing and threat compatibility. The existing encounter, animation, VFX and cooperation checks cover their respective assets and rule fixtures. [BossTacticsChecks.cs](../../../../Assets/Editor/BossTacticsChecks.cs)

Gameplay acceptance uses the five campaign arenas:

1. Begin with starting equipment and zero PM. Compare openings across retries and test close, ranged, rear and obstructed angles in phase one.
2. Cross 50% on the first four bosses and 55% and 20% on the Soberano. Observe each cue, interruption, follow-up, punish window and the change in pace.
3. Use four hunters to test clustered and separated targets, minion warnings, simultaneous threats, escape routes, deaths, defeat and retry cleanup.
4. Compare phase, attack cues, impacts and personal identity-credit events on host and clients. Check both royal recoveries in phase three.

The checks above are designed for Edit Mode. Encounter balance, rendered cues in combat and host/client behavior require gameplay observation.

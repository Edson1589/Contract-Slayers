# Boss combat tactics

Each active boss prefab loads its complete arsenal from **Tactics** in its existing `*Combat.asset`. Every phase allows the same moves and recurring arena variants. Target, spacing, cooldown, placement and active threats determine eligibility. The phase data and timing rules live in the [combat assets](../../../../Assets/09_Data/Bosses) and [BossCombatDefinition.cs](../../../../Assets/01_Scripts/Bosses/BossCombatDefinition.cs).

## Inspector

| Field | What it controls |
| --- | --- |
| Moves | Pattern, category, distance, facing, weight, individual and shared cooldowns, minimum cooldown, pressure cost and cover requirement. |
| Links | Allowed source and destination patterns with independent continuation chances and selection weights. |
| Phases | Attack speed, pursuit and spacing, recovery and cooldown multipliers, decision retry interval, continuation chance and recurring field delay. |
| Pressure | Each phase defines a hazard budget for solo and capacity per additional standing hunter. Compatible ordinary moves remain available during active fields. |

The controller chooses and resolves attacks on Fusion State Authority. It samples positions, facing, cover, arena clearance, posture and existing threats at decision points. Attack and category history influence the draw. Recent links and completed native combos reduce the weight of repeating the same chain. Blocked pursuit uses short swept detours over walkable floor.

A continuation may use part of the outgoing attack's recovery. Each incoming attack starts its own windup and cues. When a sequence ends, the boss can commit another eligible move or pursue. History lowers repeat weight and never makes the sole legal move unavailable. Core exposures, posture breaks, and other intentional punish windows keep their authored timing. Cooldown deadlines and history survive phase changes and reset on a new attempt. The Soberano's royal chains gain weight in the last phase until their respective closing recoveries appear. Fin del asedio retains its final-phase requirement.

Summons reserve an attack warning with the boss. The pressure checks count summon strikes, projectiles, area hazards, obstacles and movement control. The two Ruin ultimates share a cooldown and require a clear field. Compatibility checks can allow a light attack during a fading projectile or a ground cast around existing obstacles when the budget and escape checks permit it.

## Verification

Run `Contract Slayers/Validate Shared Boss Tactics (Edit Mode)` for the five linked assets, phase eligibility, contextual selection, history weights, contact timing and threat compatibility. The existing encounter, animation, VFX and cooperation checks cover their respective assets and rule fixtures. [BossTacticsChecks.cs](../../../../Assets/Editor/BossTacticsChecks.cs)

Gameplay acceptance uses the five campaign arenas:

1. Begin with starting equipment and zero PM. Compare openings across retries and test close, ranged, rear and obstructed angles in phase one.
2. Cross 50% on the first four bosses and 55% and 20% on the Soberano. Observe each cue, interruption, follow-up, punish window and the change in pace.
3. Use four hunters to test clustered and separated targets, minion warnings, simultaneous threats, escape routes, deaths, defeat and retry cleanup.
4. Compare phase, attack cues, impacts and personal identity-credit events on host and clients. Check both royal recoveries in phase three.

The checks above are designed for Edit Mode. Encounter balance, rendered cues in combat and host/client behavior require gameplay observation.

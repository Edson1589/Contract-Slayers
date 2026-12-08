# Hunter rules and initial balance

Source: [GDD v0.2](../../../../Docs/Design/Contract_Slayers_GDD_v0.2.docx), November 9, 2026, sections 3, 4, 7.4, 8, and 10.2. Values are provisional; use the confirmed configuration and shared caps from the progression skill.

## Actions and resources

| Mechanic | Initial rule |
| --- | --- |
| Base health / stamina | 100 / 100 |
| Light chain | Up to three strikes: damage 20/22/26, posture 6/7/9; each executed strike costs 12 stamina |
| Heavy | Damage 40, posture 22, cost 25; committed impact, longer windup/recovery |
| Dodge | Cost 22; 0.25 s invulnerability from validated start; collision still prevents crossing walls and bodies |
| Sprint | 12 stamina per second; Shift + attack takes priority over sprint |
| Stamina regeneration | After 0.8 s without spending, 25/s; half rate with held guard |
| Block | Frontal ±60°; base cost 30 per blockable impact unless its definition overrides it; absorbs 80% after general mitigation |
| Guard break | Block cost greater than or equal to remaining stamina breaks guard for 1 s; that hit receives no shield reduction |
| Parry | Guard press costs 12 if affordable and opens 0.15 s; a resolved parry replaces a parryable impact and adds 35 posture |
| Flask | Three charges; 40% maximum health; application after 1.1 s of vulnerable animation |
| Technique | One equipped; E starts cooldown only on valid activation; no stamina cost |

Insufficient stamina on guard press starts guard without parry. A failed parry window falls back to the available defense; holding the button returns to guard after the window. Areas and charges are not canceled by parry. Every action requires its cost at initiation. Separate windup, impact, and recovery; allow dodge cancellation only in marked recoveries. Initial total light/heavy durations are 0.70/1.15 s, to be matched to available animations.

Consume the flask and record use at its authoritative application point, even at full health. Interruption before application keeps the charge. Record actual restoration separately from use. Attempt initialization restores resources and is excluded from healing feats.

Each damaging volume applies one impact per target, except separately announced pulses. There is no generic boss contact damage. All five encounters must be winnable solo with starting equipment, zero PM spent, and no boss-earned techniques.

## Current Hunter tuning

- Base health and stamina are 200 each. Regenerate 36 stamina/s after 0.30 s without spending, including while walking. Held guard recovers at half rate. Fondo rank 2 raises maximum stamina to 220.
- Light strikes cost 9/10/12, recover 5/6/9 stamina on confirmed damage, and take 0.36/0.37/0.435 s before tick quantization. Heavy costs 22, recovers 14, and takes 0.79 s. Each strike refunds once across all targets. Light 1 advances 0.34 m during windup through Simple KCC if unobstructed. Windup steering and close-range aim assist adjust facing within the authored limits.
- Walk at 4.95 m/s and sprint at 8.50 m/s for 8 stamina per second. Held sprint resumes once 5 stamina is available. Dodge costs 18 before modifiers and travels at 13.65 m/s during its 0.20 s invulnerability window. A 0.08 s vulnerable recovery separates consecutive dashes. The first 0.075 s of a dash can refund 15% of maximum stamina when an incoming damaging attack resolves as evaded. Guard release recovery remains 0.10 s. Parry costs 12, and block costs are authored per impact.
- Store one command for 0.13 s and execute it when the action state allows it. Dash has priority and can cancel any sword phase immediately. A light press chains the first two strikes, and a heavy press can follow any light after recovery. A light after the third strike opens a new chain.
- Sword sweeps and dash wakes use warm embers and a bright flame core. The last light and heavy strikes use larger release and impact cues. Confirmed impacts use the simulated hit sequence and contact position. A teal ring with gold embers and a dedicated spatial sound signal a perfect dodge. Reduced motion tones down the VFX and local camera shake.

## Posture and resolution order

Posture accumulates without decay within a phase. Credit only effective contribution up to the scaled threshold. A break opens 3 s; ignore new posture contributions during the break. Reset posture at break end or phase change. Resolve boss death first, then a health-threshold transition, then posture break. A health threshold crossed during exposure enters transition after the impact action that crossed it ends. See the boss skill for ordered transitions and cleanup.

## Eight techniques

The approved November 29 technique redesign supersedes GDD v0.2 section 7.4 for these effects. Equip one technique in the refuge. Press E for a personal effect with the same rules in solo and co-op. The 0.2 s input buffer covers the end of locked animations. Cooldown starts on activation, even if an immediate strike misses.

| Technique / access | Base effect | Cooldown | Potencia |
| --- | --- | --- | --- |
| Impulso / initial | +5 flat damage per connecting sword strike for 6 s | 25 s | +2 damage |
| Aliento / initial | Zero stamina cost for actions for 5 s | 30 s | +1 s |
| Brasa Vital / I | 6 life per second for four pulses. Effective restore counts as healing | 36 s | +2 life per pulse |
| Zarpazo de Brezal / II | +2.5 m/s to walk/sprint speed for 5 s | 26 s | +1 s |
| Bastión del Monolito / III | Absorb attack damage, including unblockables, for 3 s | 40 s | +0.5 s |
| Paso de retorno / III | Step up to 4 m in the movement direction, mark the origin, and press E again within 4 s to return | 30 s | +1 s to return |
| Corte de la Cripta / IV | Immediate frontal strike with 20 base damage and 32 posture | 28 s | +8 posture |
| Juramento de la Ruina / V | For 6 s, sword waves extend reach by 2 m using the same strike identity | 34 s | +1 m |

Ritmo subtracts 4 s from cooldown. It is exclusive with Potencia. Bastión absorption has its own outcome so it cannot grant parry or evasion credit. An independently executed dodge or parry still resolves normally. Reactive equipment, tree bonuses and feats continue to recognize the first connecting sword hit within 2 s of the validated trigger. See [PM rules](../../contract-slayers-progression/references/upgrade-tree.md).

Paso de retorno uses forward facing when there is no movement input. The Simple KCC capsule limits the outward distance and validates the full return path. A failed return keeps the marker available until expiry. A successful return interrupts the current action except stagger and retains the cooldown started by the first press. Falling or resetting clears the marker.

## PC controls and presentation

| Action | Initial binding |
| --- | --- |
| Move / camera | WASD / mouse |
| Toggle lock-on | Middle mouse |
| Light / heavy | Left mouse / Shift + left mouse |
| Dodge / sprint | Space / Shift with movement |
| Block / parry | Hold right mouse / timed press |
| Flask / technique | Q / E |
| Interact / menu | F / Esc |

Preserve approved remaps. Menus suppress gameplay input while online combat continues. Support free look, lock-on, collision correction, sensitivity, vertical inversion, and reduced shake. Telegraphs combine form, motion, and sound; distinguish parryable flashes and unblockable glyphs. Cosmetic animation never authorizes damage. Controller support is deferred.

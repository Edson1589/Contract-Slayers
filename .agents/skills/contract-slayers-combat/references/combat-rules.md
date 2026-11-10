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

## Posture and resolution order

Posture accumulates without decay within a phase. Credit only effective contribution up to the scaled threshold. A break opens 3 s; ignore new posture contributions during the break. Reset posture at break end or phase change. Resolve boss death first, then a health-threshold transition, then posture break. A health threshold crossed during exposure enters transition after the impact action that crossed it ends. See the boss skill for ordered transitions and cleanup.

## Eight techniques

| Technique / access | Base effect | Cooldown |
| --- | --- | --- |
| Impulso / initial | Next connecting heavy within 5 s gains +20% damage | 25 s |
| Réplica de Ceniza / I | Requires a valid parry in the last 2 s; next sword hit within 4 s adds 16 base posture | 26 s |
| Zarpazo de Brezal / II | Requires a valid evasion in the last 2 s; next sword hit within 4 s gains +18% damage | 24 s |
| Aliento / II | Restores up to 30 stamina; requires stamina below maximum | 30 s |
| Bastión del Monolito / III | +8 percentage points general mitigation for 5 s, subject to the 12% cap; unblockable rules remain | 35 s |
| Desafío / III | In a group, reserves the next sequence's starting target for the activator within 5 s if still standing; solo, block cost ×0.80 for 5 s | 35 s |
| Corte de la Cripta / IV | Next connecting heavy within 5 s adds 18 base posture | 32 s |
| Juramento de la Ruina / V | For 6 s, first sword hit during final recovery or posture break gains +15% damage and +15% posture | 40 s |

A valid evasion avoids with invulnerability an attack that would otherwise hit. Equipment, tree, and achievements recognize a counterattack as the first connecting sword hit within 2 s of its trigger. A hit consumes at most the most recent reactive window. An activated technique uses its own deadline. Misses do not satisfy a connecting-hit requirement.

H2/H5 scale the listed main magnitude by up to 1.10: Impulso/Zarpazo damage percentage, Réplica/Corte flat posture, Aliento stamina, Bastión mitigation, both Juramento percentages, and Desafío's solo reduction. H4 extends follow-up hit deadlines and Desafío's group target reservation; it does not extend fixed buff durations without a defined usage window. H3 restores stamina after the main effect, capped at maximum. Flat technique posture is added after capping percentage posture on the original strike base. See [tree definitions](../../contract-slayers-progression/references/upgrade-tree.md).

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

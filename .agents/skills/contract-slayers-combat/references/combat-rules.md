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
| Technique | Up to one passive specialization, equipped or removed in the refuge |

Insufficient stamina on guard press starts guard without parry. A failed parry window falls back to the available defense; holding the button returns to guard after the window. Areas and charges are not canceled by parry. Every action requires its cost at initiation. Separate windup, impact, and recovery; allow dodge cancellation only in marked recoveries. Initial total light/heavy durations are 0.70/1.15 s, to be matched to available animations.

Consume the flask and record use at its authoritative application point, even at full health. Interruption before application keeps the charge. Record actual restoration separately from use. Attempt initialization restores resources and is excluded from healing feats.

Each damaging volume applies one impact per target, except separately announced pulses. There is no generic boss contact damage. All five encounters must be winnable solo with starting equipment, zero PM spent, and no boss-earned techniques.

## Current Hunter tuning

- Base health and stamina are 200 each. Regenerate 36 stamina/s after 0.30 s without spending, including while walking. Held guard recovers at half rate. Sprint, sword actions and dashes pause natural regeneration. Fondo rank 2 raises maximum stamina to 220.
- Light strikes cost 9/10/12, recover 5/6/9 stamina on confirmed damage, and take 0.36/0.37/0.435 s before tick quantization. Heavy costs 22, recovers 14, and takes 0.79 s. Each strike refunds once across all targets. Light 1 advances 0.34 m during windup through Simple KCC if unobstructed. Windup steering and close-range aim assist adjust facing within the authored limits.
- Walk at 4.95 m/s and sprint at 8.50 m/s for 8 stamina per second. Held sprint resumes once 5 stamina is available. Dodge costs 18 before modifiers and travels at 13.65 m/s during its 0.20 s invulnerability window. A 0.08 s vulnerable recovery separates consecutive dashes. The first 0.075 s of a dash can refund up to 15% of maximum stamina on a confirmed evade. Sword refunds and combined dodge refunds cap at 80% of the cost paid. Guard release recovery remains 0.10 s. Parry costs 12, and block costs are authored per impact.
- Store one command for 0.13 s and execute it when the action state allows it. Dash has priority and can cancel any sword phase immediately. A light press chains the first two strikes, and a heavy press can follow any light after recovery. A light after the third strike opens a new chain.
- Sword sweeps and dash wakes use warm embers and a bright flame core. The last light and heavy strikes use larger release and impact cues. Confirmed impacts use the simulated hit sequence and contact position. A teal ring with gold embers and a dedicated spatial sound signal a perfect dodge. Reduced motion tones down the VFX and local camera shake.

## Posture and resolution order

Posture accumulates without decay within a phase. Credit only effective contribution up to the scaled threshold. A break opens 3 s; ignore new posture contributions during the break. Reset posture at break end or phase change. In co-op, an ordinary break is followed by two seconds of posture protection. Resolve boss death first, then a health-threshold transition, then posture break. A health threshold crossed during exposure enters transition after the impact action that crossed it ends. See the boss skill for ordered transitions and cleanup.

## Eight techniques

The approved passive redesign supersedes GDD v0.2 section 7.4. All eight techniques are available from the first refuge visit. Equip one or leave the slot empty. The host validates the choice in the confirmed loadout and retains it throughout the expedition. Author modifiers on `DefaultHunter.asset`. `HunterStats` applies them after ordinary PM and equipment bonuses.

| Technique | Benefits | Drawbacks |
| --- | --- | --- |
| Impulso | +30% light and heavy sword damage | −25% maximum health |
| Aliento | +100% maximum stamina | −50% maximum health |
| Brasa Vital | +100% maximum health | −50% maximum stamina |
| Zarpazo del Brezal | +25% walk and sprint speed, +20% sword action speed | +35% sword action cost |
| Bastión del Monolito | −25% damage received and block stamina cost | −25% outgoing damage |
| Paso Espectral | +30% dash invulnerability, −30% dodge stamina cost | −30% natural stamina regeneration |
| Corte de la Cripta | +50% posture from sword and parry | −25% direct damage |
| Juramento de la Ruina | +15% damage, rising to a total +50% below 35% health | −50% healing received |

Zarpazo retimes windup, impact and recovery in simulation ticks. Animations, combo timing and hitboxes share those windows. Paso Espectral preserves dash displacement, the early perfect-dodge window and the vulnerable recovery after invulnerability. Juramento modifies restoration from flasks and rescue. Changing the equipped technique caps current resources at the new maxima. A fresh expedition starts with resources filled from the confirmed loadout. See the [PM rules](../../contract-slayers-progression/references/upgrade-tree.md).

## PC controls and presentation

| Action | Initial binding |
| --- | --- |
| Move / camera | WASD / mouse |
| Toggle lock-on | Middle mouse |
| Light / heavy | Left mouse / Shift + left mouse |
| Dodge / sprint | Space / Shift with movement |
| Block / parry | Hold right mouse / timed press |
| Flask | Q |
| Interact / menu | F / Esc |

Preserve approved remaps. Menus suppress gameplay input while online combat continues. Support free look, lock-on, collision correction, sensitivity, vertical inversion, and reduced shake. Telegraphs combine form, motion, and sound; distinguish parryable flashes and unblockable glyphs. Cosmetic animation never authorizes damage. Controller support is deferred.

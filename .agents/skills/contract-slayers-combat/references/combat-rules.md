# Hunter rules and initial balance

Source: GDD v0.1, sections 3, 4, 8, and 9. Numbers are balance starting points, not immutable engine constants.

| Mechanic | Initial rule |
| --- | --- |
| Base health / stamina | 100 / 100 |
| Light attack | Up to three strikes; 12 stamina per light attack |
| Heavy attack | 25 stamina; greater damage and posture impact; no cancellation during its impact |
| Dodge | 22 stamina; 0.25-second invulnerability; cannot cross walls |
| Stamina recovery | Begins 0.8 seconds after spending; 25 per second; half rate while blocking |
| Sprint | Consumes stamina; its exact drain is not specified |
| Block | Reduces frontal damage and spends stamina based on the hit; depletion causes a vulnerable opening |
| Parry | 0.15-second timing window; only explicitly parryable attacks; does not cancel areas or charges |
| Healing | Three charges per attempt; restores 40% maximum health per charge; vulnerable animation |
| Active ability | One equipped; cooldown; no stamina cost in the initial proposal |
| Boss posture break | Heavy hits and parries build a shared meter; full meter exposes the boss for three seconds |

Normal attacks require windup, impact, and recovery. Dodge cancellation is allowed only in designated recoveries. The GDD does not define all damage values, block reduction, stagger durations, combo windows, or attack frame timings; leave these explicit tunables or ask when their exact value blocks the task.

All bosses must be beatable using dodges without requiring parry. No contact damage from touching a boss. Progression must not enlarge dodge invulnerability or parry windows. Posture resets at a phase transition.

## Ability definitions

- **Impulso:** the next heavy attack within five seconds gains 25% damage; 25-second cooldown; available initially.
- **Aliento:** restores 30 stamina; 30-second cooldown; unlocks after boss II normal.
- **Desafío:** attracts attention at the next sequence boundary for five seconds; 35-second cooldown. It never redirects an attack already underway. Solo effect: 20% lower block cost during those five seconds. Unlocks after boss III normal.

Clamp restored resources to their maximum. The GDD does not specify whether an Impulso miss consumes the buff; settle that rule before implementation if relevant.

## Proposed PC bindings

| Action | Binding |
| --- | --- |
| Move / camera | WASD / mouse motion |
| Toggle target lock | Middle mouse button |
| Light / heavy | Left mouse / Shift + left mouse |
| Dodge / sprint | Space / Shift while moving forward |
| Block / parry | Hold right mouse / precise right-mouse press |
| Heal / ability | Q / E |
| Interact / menu | F / Esc |

Shift + attack takes priority over sprint and cancels sprinting. These are proposed controls, not proof of current input asset bindings. Preserve user-approved remaps. Separate menu and gameplay actions so menu clicks do not swing a sword. Online menus do not pause the session. Controller support is deferred.

## Presentation requirements

Telegraphs combine shape, movement, and sound; never rely only on color. Distinguish parryable and unblockable warnings. Keep camera shake optional/reducible. The camera must show nearby ground and avoid abrupt lock-on changes. Cosmetic animation does not authorize damage.

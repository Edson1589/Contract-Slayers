# Boss identities and unique encounters

Source: [GDD v0.2](../../../../Docs/Design/Contract_Slayers_GDD_v0.2.docx), November 9, 2026, sections 3.2, 4, and 5. Balance values are provisional. Keep Spanish display names and stable content IDs.

The requested Guardián de Ceniza redesign supersedes the original Boss I attack starting values and sequence below. Use the [current combat sheet](../../../../Docs/Design/Ash_Guardian_Combat.md) and `AshGuardianCombat.asset` for Boss I tuning and acceptance. A cast shares its hit registry across elemental volumes. State Authority owns heat and the overload window.

## Shared encounter rules

One definition and contract per boss, with explicit arena, family, attack sequences, phases, cues, recoveries, rewards, and achievement events. No difficulty tiers, fury modifiers, or mandatory conditions belong to the active catalog.

| Boss | Family | Base health / posture | Phase thresholds |
| --- | --- | --- | --- |
| I Guardián de Ceniza | Armed humanoid | 2400 / 160 | 50% |
| II Colmillo del Brezal | Quadruped | 2650 / 165 | 50% |
| III Centinela del Monolito | Heavy guardian | 3000 / 200 | 50% |
| IV Verdugo de la Cripta | Humanoid reused from I | 2850 / 175 | 50% |
| V Soberano de la Ruina | Heavy family reused from III | 3600 / 230 | 55%, then 20%: three phases |

Scale health and posture by initial hunters: ×1.00/1.70/2.40/3.10. Damage and telegraphs remain unchanged. Every encounter must be winnable solo with starting equipment, zero PM, and no boss-earned techniques. Do not require parry, specialized gear, or another player.

Choose targets between sequences using proximity and recent damage; ties retain the previous target. Telegraph turns before commitment. Desafío can reserve the next sequence target; it never redirects a committed impact. Preserve the attack-specific retarget rules below.

Each volume hits a target once unless separate pulses are announced. B = blockable, D = parryable (also blockable if parry fails and guard is valid), U = unblockable. Touching the boss causes no damage. Mark D with a weapon flash and U with a distinct glyph and sound; use form, motion, and sound together.

Resolve death before phase transition before posture break. Transitions interrupt remaining attacks, clear prior hazards, reset posture, ignore incoming impacts, and announce for 1.2 s without dealing damage. Latch every threshold. A nonlethal hit crossing multiple thresholds queues their transitions in order before attacking again. A threshold crossed during a break enters transition after the crossing impact action ends. Breaks last 3 s and ignore new posture contributions; posture has no decay within a phase and effective credit stops at the threshold.

## Attack starting values

Damage is before mitigation. Windup starts at the cue; recovery follows the closing impact. Read the source encounter section before altering sequence timing.

| Boss / attack | Windup and follow-up | Damage / defense | Closing recovery |
| --- | --- | --- | --- |
| I Tajo doble | 0.60 s; second at +0.45 s | 18 + 20, B | 0.90 s |
| I Estocada | 0.72 s; forward tip and flash | 24, D | 1.05 s |
| I Descendente | 0.95 s; raised sword and marked axis | 34, U | 1.65 s |
| I Remate tardío | Phase 2 raised elbow after second slash; +0.82 s | 26, B | 1.35 s |
| II Embestida | 0.78 s; scrape and fixed straight line | 30, U | 1.30 s single; 1.55 s after pair |
| II Mordisco doble | 0.48 s; second at +0.40 s | 15 + 19, B | 0.95 s |
| II Barrido de cola | 0.66 s; hip rotation | 23, B | 1.10 s |
| II Salto de acecho | 0.90 s from marked landing circle | 33, U | 1.45 s |
| III Puño de granito | 0.88 s; raised arm and frontal sector | 28, B | 1.00 s |
| III Barrido amplio | 0.72 s; braced hand and torso turn | 25, B | 0.95 s |
| III Pisotón radial | 0.95 s; center mark and ring | 23 per pulse, B; block base cost 50 | 1.25 s single; 1.45 s after pair |
| III Doble martillo | 1.15 s; both hands and marked sector | 38, U | 2.05 s |
| IV Tajo horizontal | 0.56 s; dragged blade and turn | 22, B | 0.85 s |
| IV Estocada baja | 0.72 s; low blade and flash | 26, D | 1.05 s |
| IV Descendente demorado | 1.35 s; held blade and audible release | 37, U | 1.45 s in phase 1 |
| IV Barrido de salida | Phase 2 after overhead; pivot 0.70 s | 25, B | 1.75 s |
| V Barrido de trono | 0.74 s; outer shoulder turn | 28, B | 0.95 s alone |
| V Doble impacto frontal | 0.86 s; second at +0.62 s with own cue | 25 B + 33 U | 1.45 s when closing |
| V Pulso de ruina | 1.05 s; lit core and ring | 27, U | 1.35 s when closing |
| V Colapso sectorial | 1.10 s; bright sectors and open corridor | 40, U | 2.20 s when closing |

## Sequence identity and safe routes

- **I:** phase, spacing, pressure, per-move cooldown and two-move history govern selection. A ready attack can repeat with reduced weight. Roll the pause after recovery and preserve the full attack tell and recovery. Announce the committed one-, two-, or three-hit slash. Fire waves, columns, explosion and trail use fixed warnings. A successful rush parry cancels travel and the announced overhead link. Maintain a continuous escape lane and clear active hazards before choosing a new sequence.
- **II:** use the [Colmillo combat sheet](../../../../Docs/Design/Heath_Fang_Combat.md) for the approved redesign and current tuning. Choose by spacing, phase, rear pressure, hunter count, cooldowns, and two-move history. A linked charge may retarget only before its fresh warning. A stone collision cancels the sequence and grants a bounded stun and posture contribution. Phase II adds the pack, linked hazards, and exhaustion. Keep each ground cast on a shared hit registry and count only validated charge evasion and boss counterattack pairs for the emblem.
- **III:** use the [Centinela combat sheet](../../../../Docs/Design/Monolith_Sentinel_Combat.md) for the approved redesign and active defense flags. Preserve the phase-2 radial pair, with its second pulse 0.95 s after the first, for Entre las ondas. Sector waves leave a lateral exit. Validate temporary pillar spacing, physical cover and beam occlusion in the arena. Only a sword contact with the exposed chest applies the weak-point bonuses. Bound stone armor and fragment healing. Each returning fragment heals a fraction of the boss's scaled maximum health once. Preserve the phase and posture state, and clear networked obstacles and summons at encounter boundaries.
- **IV:** use the [Verdugo combat sheet](../../../../Docs/Design/Crypt_Executioner_Combat.md) and CryptExecutionerCombat.asset for the approved redesign. Keep the 50% pact, distinct landing and thrust warnings, independent staggered echo windows, and bounded projectiles. The single destructible focus owns linked skeleton buffs and cleanup. Preserve the real overhead dodge followed by a same-sequence sweep-recovery hit for Paso de cripta. Keep future presentation hooks driven by replicated state.
- **V:** use the [Soberano combat sheet](../../../../Docs/Design/Ruin_Sovereign_Combat.md) for the approved redesign and current tuning. Keep the original attacks and both royal recovery opportunities. Select moves by phase, spacing, hunter count, cooldowns, recent moves and active threats. Commit projectile lanes before release, preserve escape routes for fractures and sector casts, and clear the field before either ultimate. Breakable pillars protect the boss only while active. Reuse the chest hitbox for core exposure and keep all encounter effects under State Authority.

## Personal identity events

All identity emblems require a feat-eligible victory; events do not accumulate across attempts. See [eligibility](../../contract-slayers-progression/references/hunt-record.md).

| Boss / emblem | Personal requirement in that attempt |
| --- | --- |
| I Guardia perfecta | Parry two thrusts |
| II Cazador de trayectorias | Connect two evasion counterattacks associated with different charges |
| III Entre las ondas | Evade both pulses of the same sequence with two validated dodges |
| IV Paso de cripta | Validly evade overhead, then hit during its sweep recovery in the same sequence |
| V Fin del asedio | Hit during final recovery of each of the two last-phase chains |

Emit attack/sequence IDs, phase, validated defense, and final-recovery state so progression can evaluate these without guessing from animation. Encounter code reports events and outcomes; the profile layer owns rewards.

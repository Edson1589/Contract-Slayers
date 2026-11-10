# Puntos de Mejora and confirmed configurations

Source: [GDD v0.2](../../../../Docs/Design/Contract_Slayers_GDD_v0.2.docx), November 9, 2026, section 6. See [calculation caps](economy-rules.md) and [achievement sources](hunt-record.md).

Start at 0 PM. Five bosses provide at most 6 unique PM each: 30 in the base campaign. First victories alone provide 10. The 20-node catalog costs 48 PM; each branch costs 12. PM buy only nodes, without conversion to/from coins or materials. There is no active XP/level progression.

## Node catalog

Costs are per rank. Every rank requires the previous rank of that node and the listed prerequisites. Effects are per rank unless the node has only one.

| ID / player-facing name | Ranks × PM per rank | Effect | Prerequisite |
| --- | --- | --- | --- |
| O1 Filo diestro | 2 × 1 | +3% light damage | Entry |
| O2 Golpe decisivo | 2 × 1 | +4% heavy damage | Entry |
| O3 Quebraguardias | 2 × 2 | +7% heavy posture | O2 rank 2 |
| O4 Remate de oficio | 1 × 2 | +8% third light damage | O1 rank 2 |
| O5 Réplica afilada | 1 × 2 | +8% first sword hit damage after valid parry/evasion | O3 rank 1 and O4 |
| D1 Fortaleza | 2 × 1 | +6% base maximum health | Entry |
| D2 Temple | 2 × 1 | +2 percentage points general mitigation | Entry |
| D3 Guardia firme | 2 × 2 | −5% base block cost | D2 rank 2 |
| D4 Reponerse | 1 × 2 | −0.20 s guard-break recovery | D1 rank 2 |
| D5 Desvío firme | 1 × 2 | +12% parry posture | D3 rank 1 and D4 |
| M1 Fondo | 2 × 1 | +5% base maximum stamina | Entry |
| M2 Paso ligero | 2 × 1 | +2% base walk/sprint speed | Entry |
| M3 Respiración | 2 × 2 | +6% base stamina regeneration | M1 rank 2 |
| M4 Paso medido | 1 × 2 | −10% base dodge cost | M2 rank 2 |
| M5 Vuelta al ritmo | 1 × 2 | Restore 6 stamina after valid evasion, once per 4 s | M3 rank 1 and M4 |
| H1 Ritmo interior | 2 × 1 | −5% equipped technique base cooldown | Entry |
| H2 Canalizar | 2 × 1 | +3% relative to technique's main magnitude | Entry |
| H3 Reserva táctica | 2 × 2 | Restore 3 stamina on valid technique activation | H2 rank 2 |
| H4 Pulso atento | 1 × 2 | +0.5 s to a technique's defined usage window | H1 rank 2 |
| H5 Técnica concentrada | 1 × 2 | +4% relative to the same magnitude as H2 | H3 rank 1 and H4 |

Branch names: Ofensiva, Defensa, Movilidad y resistencia, Habilidades especiales. H2/H5 combine to at most +10% relative magnitude. H3 applies after the technique's main effect. H4 extends follow-up hit windows and group Desafío reservation, not dodge/parry windows. Clamp resource restoration to maximum. See the combat reference for each technique's magnitude and timing.

## Budget and reassignment

- Available balance is credited PM minus allocated PM. Active allocation cannot exceed 30; every confirmed configuration must satisfy prerequisites and rank limits.
- Free full-tree reset is available in the refuge. Confirm balance refund and new allocation in the same saved operation. Do not expose a partially cleared configuration or allow prerequisite removal leaving dependent nodes active.
- Configuration edits clear group readiness. The attempt uses the confirmed snapshot; no mid-fight allocation changes.
- Additional future content may increase historical PM earned. Keep historical total separate from active spending capacity; at most 30 remain assignable without an explicit design revision. This is an extension constraint, not an instruction to add content.

Reference 30-PM configurations: aggressive O12/D6/M6/H6; defensive O6/D12/M6/H6; agile O6/D6/M12/H6. Six PM can buy both entry nodes at rank 2 plus the first rank of the third node. These are examples, not classes or mandatory builds.

When implementing, verify the catalog totals 48, each branch 12, valid 2/10/30-PM configurations, prerequisite rejection without deduction, overbudget rejection, exact full refund, and shared caps after combining equipment/technique effects.

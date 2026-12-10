# Puntos de Mejora and confirmed configurations

Source: [GDD v0.2](../../../../Docs/Design/Contract_Slayers_GDD_v0.2.docx), November 9, 2026, section 6. See [calculation caps](economy-rules.md) and [achievement sources](hunt-record.md).

Start at 0 PM. Five bosses provide at most 6 unique PM each: 30 in the base campaign. First victories alone provide 10. The technique redesign retains three five-node branches at 12 PM each and replaces the technique branch with two exclusive 2 PM choices. PM buy only nodes, without conversion to/from coins or materials. There is no active XP/level progression.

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
| H1 Equilibrio | 1 × 2 | Reduce passive drawback magnitudes by 15% | Exclusive with H2 |
| H2 Potencia | 1 × 2 | Increase passive benefit magnitudes by 15% | Exclusive with H1 |

Switch between choices for free at the refuge in one saved transaction. Apply changes to the modifier delta. Brasa Vital on 200 base health and stamina gives 400/100, 400/115 with Equilibrio, or 430/100 with Potencia. See the [technique catalog](../../contract-slayers-combat/references/combat-rules.md#eight-techniques).

## Budget and reassignment

- Available balance is credited PM minus allocated PM. Active allocation cannot exceed 30; every confirmed configuration must satisfy prerequisites and rank limits.
- Free full-tree reset is available in the refuge. Confirm balance refund and new allocation in the same saved operation. Do not expose a partially cleared configuration or allow prerequisite removal leaving dependent nodes active.
- Configuration edits clear group readiness. The attempt uses the confirmed snapshot; no mid-fight allocation changes.
- Additional future content may increase historical PM earned. Keep historical total separate from active spending capacity; at most 30 remain assignable without an explicit design revision. This is an extension constraint, not an instruction to add content.

A valid 30-PM configuration can spend 12 in one core branch, 8 in each of the other two, and 2 on Equilibrio or Potencia. Verify prerequisites, rejected spending, exact refunds, a free switch at the active cap, and the saved choice after reloading.

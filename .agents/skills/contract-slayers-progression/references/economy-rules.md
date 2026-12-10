# Campaign, equipment, calculation, and local profiles

Source: [GDD v0.2](../../../../Docs/Design/Contract_Slayers_GDD_v0.2.docx), November 9, 2026, sections 2, 5, 7, 8, 9.3, and 11.2. Balance numbers are provisional. Use [hunt record rules](hunt-record.md) for eligibility and receipts, and [tree rules](upgrade-tree.md) for PM.

## Access and personal payments

| Boss | Personal access | Coins | Exclusive material: 2 per valid victory | First-victory recipe |
| --- | --- | --- | --- | --- |
| I Guardián de Ceniza | Available on the first refuge visit | 120 | Hierro de ceniza | Espada de ceniza |
| II Colmillo del Brezal | Sello de la Ceniza | 150 | Colmillo endurecido | Amuleto del brezal |
| III Centinela del Monolito | Sello de la Ceniza | 175 | Núcleo de piedra | Escudo monolítico |
| IV Verdugo de la Cripta | Sello de la Ceniza | 200 | Acero de cripta | Guanteletes de cripta |
| V Soberano de la Ruina | Ceniza, Brezal, Monolito, and Cripta seals | 250 | Esquirla de la ruina | Armadura de la ruina |

All eight passive techniques are available on a fresh profile. A new hunter starts with the slot empty. Every valid victory also gives one fragmento de gremio. First victory gives the boss's personal seal, recipe access, and the unique 2-PM achievement. Five seals give Gremio Supremo. II/III/IV open in parallel after I; their order is free. Open contracts stay repeatable. Each room member must qualify. Achievements, mastery, PM spending, and purchases never gate campaign access. There are five contracts, without difficulty tiers, mandatory conditions, XP, or levels.

Payment is full per eligible profile, without loot splitting. Victory without participation grants no payment, victory count, or unlocks. Group defeat grants no resources and increments defeat only for present eligible participants. Abandonment/cancellation grants no payment, victory, or defeat unless a confirmed result receipt was already received. Retry is free.

## Seven equipment slots

One equipped variant per slot. Smithing ranks belong to the slot and survive switching variants. Guild pieces can be re-equipped free.

| Slot | Starting item | Effect per smithing rank | Cap |
| --- | --- | --- | --- |
| Sword | Espada del gremio | +4% base sword damage | R3 |
| Shield | Escudo del gremio | −5% base block cost | R3 |
| Armor | Coraza del gremio | +2 percentage points general mitigation | R2 |
| Boots | Botas del gremio | +1.5% base walk/sprint speed | R2 |
| Gauntlets | Guantes del gremio | +3% base heavy posture | R2 |
| Amulet | Insignia del gremio; no combat bonus | Variant recipe; no smithing ranks | One equipped |
| Flasks | Three charges, 40% maximum health per charge | +4 percentage points healing | R1 |

| Rank | Coins | Guild fragments | Prerequisite |
| --- | --- | --- | --- |
| R1 | 100 | 1 | Available from first refuge visit |
| R2 | 220 | 2 | Same slot R1 |
| R3 | 360 | 3 | Same slot R2 and a slot supporting R3 |

One win per boss totals 895 coins, five guild fragments, and two of each exclusive material. One R3 slot costs 680 coins and six fragments; sword plus shield R3 costs 1360 and 12. Starting gear must remain sufficient for the full campaign.

## Five special recipes

First victory opens the matching recipe; crafting costs 140 coins plus two of that boss's exclusive material. Do not infer material equivalence from shared animation families. Variants preserve slot ranks and use the same combat caps.

| Piece | Benefit | Tradeoff |
| --- | --- | --- |
| Espada de ceniza | +6% damage to first sword hit after valid parry | −2% base damage to other sword hits |
| Amuleto del brezal | +8% damage to first sword hit after valid evasion | +5% base dodge cost |
| Escudo monolítico | −8% base block cost against blockable waves | +4% against other impacts |
| Guanteletes de cripta | +8% heavy posture during boss final sequence recovery | −3% outside that recovery |
| Armadura de la ruina | +4 percentage points mitigation against boss area impacts | −2% base walk/sprint speed |

Reactive counterattacks connect within 2 s of the validated trigger and consume at most its most recent window. The equipped technique modifies derived statistics. See [combat definitions](../../contract-slayers-combat/references/combat-rules.md).

## Calculation order and shared caps

Sum modifiers sharing a base; recompute from authored base values and the confirmed configuration. Preserve precision until applying life damage, healing, or posture, then round to nearest integer with halves up. Round scaled boss health and posture at attempt start. Stamina and its costs keep decimals.

| Statistic | Rule |
| --- | --- |
| Outgoing damage / posture | Sum action bonuses on base; cap damage at +30% per impact and percentage posture at +35% per contribution |
| Passive techniques | Apply after ordinary PM and equipment bonuses. Equilibrio scales drawback deltas by 0.85 and Potencia scales benefit deltas by 1.15 |
| Maximum health / stamina | 224 / 220 with Fortaleza and Fondo at rank 2 before the technique, from bases of 200 each |
| Walk and sprint speed | Ordinary bonuses add at most +7%. Zarpazo also retimes sword phases |
| General mitigation | Ordinary mitigation caps at 12%. Apply Bastión to remaining damage and cap combined mitigation at 40%. Blocking absorbs 80% of the remainder |
| Dodge cost | Sum adjustments on the current base of 18, with at most 10% reduction or 5% surcharge before applying Paso Espectral |
| Block cost | Sum shield, tree, and piece adjustments on the impact base, with at most 35% reduction before applying Bastión |
| Flask | At most 44% maximum health before Juramento. Each attempt starts with three charges |

Example from GDD: block base 40 with shield R3 gives 40 ×0.85 = 34. General mitigation 12% on raw damage 100 leaves 88; valid blocking leaves 17.6, rounded to 18 life damage. That residual damage invalidates a no-damage feat.

## Versioned local profile and migration

Save each player's own coherent profile, including received/applied receipts, resources, victory/defeat history, seals, equipped technique ID, recipes/owned/equipped pieces, slot ranks, achievement IDs, credited PM, node ranks, records by initial group size, and mastery recognition as needed by the feature. Derive totals and ranks when practical; avoid divergent copies.

For existing formats, migrate a copy by schema version. Preserve identifiable coins, cosmetics, and sword/shield ranks. An unambiguous defeated-boss record becomes at most one campaign victory per boss, its seal, recipe access, and 2 PM. Unify history by stable boss ID; apply campaign unlock order and enforce outstanding access prerequisites. New slots start at rank zero. Grant title only with all five seals.

Historical wins do not grant retroactive resource payments, feats, or extra PM from old levels/allocations. Preserve uncertain data and old materials in backup unless equivalence is unambiguous; shared families are not evidence. Commit migration version and applied marker with the new state so repeating it is idempotent. If no usable prior profiles exist, use the new schema.

Journal confirmed received receipts before applying them atomically with the profile and applied ID. Recover pending receipts at startup or from a valid backup. Never overwrite recoverable data on parse/write failure; surface confirmed result versus pending save. No cloud sync or client-claimed reconstruction of missing results.

The v10 migration preserves the equipped technique ID. Paso Espectral keeps `desafio` and Brasa Vital keeps `replica-de-ceniza`. The migration refunds the old special allocation and preserves credited PM, core ranks, receipts and campaign progress.

The v11 migration recalculates contract access from seals. It preserves profile identity, receipts, resources, equipment and the v10 technique allocation.

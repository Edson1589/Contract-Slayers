# Economy, contracts, and local profile rules

Source: GDD v0.1, sections 2, 5, 8, and 12, plus sequential checklist T033-T034 and T047, October 29, 2026. All balance values are provisional. Keep Spanish content names unless translation is requested.

## Contract rewards

| Difficulty | Boss health | Boss damage | Coins | Family materials | XP |
| --- | --- | --- | --- | --- | --- |
| Normal | 1.00 | 1.00 | 100 | 2 | 100 |
| Difficult | 1.35 | 1.20 | 170 | 3 | 150 |
| Legendary | 1.65 | 1.35 | 250 | 4 | 200 |

Difficulty is relative to normal; player-count scaling follows it. For three hunters on difficult, health is normal health times 1.35 times 2.40, or 3.24. Damage remains normal damage times 1.20.

One optional difficult condition increases only coins by 25%, rounded down: floor(170 times 1.25) = **212**. Materials remain 3 and XP remains 150. Legendary mandatory conditions are already priced into 250/4/200; no extra bonus. Each player's first legendary victory for a boss also grants that boss's seal.

Victory pays once per eligible participant. Failure gives no payment or XP and costs no coins/materials. Abandonment gives no payment. A host departure ends the session without pending payment or penalty; already-confirmed, saved payments remain intact (T047). Retry restores healing charges. Room membership does not overwrite or copy profiles.

## Unlocks

- Start with boss I normal. Unlock normal II through V by defeating the preceding normal boss.
- Difficult for a boss requires that boss's normal victory.
- Legendary I through IV require that boss's difficult victory and three distinct normal boss victories. Repeating one normal boss is not three distinct wins.
- Legendary V requires its difficult victory and all four earlier legendary seals.
- Every room member must qualify for the proposed contract.
- Five different legendary seals complete the campaign and award **Gremio Supremo**. Repeated wins do not create duplicate seals. Contracts remain available afterward.

## Materials and equipment

| Bosses | Material |
| --- | --- |
| I and IV | Fragmentos de hierro |
| II | Colmillos endurecidos |
| III and V | Núcleos de piedra |

The hunter starts with sword and shield. No random drops, item trading, required classes, or armor-piece inventory.

| Upgrade rank | Coins per item | Materials per item |
| --- | --- | --- |
| 1 | 150 | 2 iron fragments |
| 2 | 300 | 3 hardened fangs |
| 3 | 500 | 4 stone cores |

Apply the recipe separately to sword and shield. Both at rank three cost **1900 coins, 4 iron, 6 fangs, and 8 cores** in total.

Sword damage = base damage times (1 + 0.08 times rank), ranks 0 through 3. Maximum bonus: 24% of base.
Shield block stamina cost = base cost times (1 - 0.05 times rank). Maximum reduction: 15% of base. The interaction with Desafío's temporary 20% reduction is unspecified; do not silently choose additive or multiplicative stacking.

## Attributes and experience

- Levels 1 through 10; one point per level gained, giving nine points total.
- Health: at most three points, each adds 10% of base maximum health. Base 100 becomes 130.
- Stamina: at most three points, each adds 8% of base maximum stamina. Base 100 becomes 124.
- Speed: at most three points, each adds 3% of base walking and sprinting speed. Maximum multiplier: 1.09.
- Attribute reassignment is free in the refuge. Allocations cannot exceed earned points or per-attribute caps.
- Speed changes neither attack animation speed, dodge distance, nor invulnerability. Attributes do not enlarge parry windows.
- Incremental XP thresholds are 100, 125, 150, 175, 200, 225, 250, 275, and 300. Level ten requires **1800 accumulated XP**. Do not sum those as cumulative thresholds a second time.

## Active ability unlocks

Impulso is initially available. Aliento unlocks after II normal; Desafío after III normal. Equip exactly one unlocked active ability in the refuge. No ability upgrade tree is specified.

## Persistence acceptance cases

Persist coins, three material balances, XP/level, attribute allocations, sword/shield ranks, unlocked/equipped ability, boss victories, seals, tutorial completion, and processed completion IDs as needed by the implemented stage. T033-T034 introduce the versioned profile and persistent tutorial state: first entry offers practice, completion records it, and training allows repetition. Keep derived values derived when practical.

At minimum, verify duplicate completion delivery, duplicate first-legendary seal, unaffordable purchase, rank cap, several level-ups from one payment, reload after victory, corrupt/truncated input, and interrupted saving. A failure must not erase existing progress or partially deduct costs.

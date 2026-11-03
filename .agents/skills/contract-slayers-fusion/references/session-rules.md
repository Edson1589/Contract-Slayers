# Session and authority rules

Design extraction: GDD v0.1, sections 2, 4, 5, 9, and 11. These describe the intended game, not completed features.

## Room flow

- Third-person solo or online cooperative play: one to four hunters, private rooms joined by code.
- Main menu, solo or create/join, guild refuge, proposed contract and ready confirmations, arena, result, retry or refuge.
- The host proposes boss, difficulty, and condition. All members must qualify and confirm readiness. A changed proposal clears confirmations.
- New players join only in the refuge. Recheck eligibility and room state when starting the expedition, not only when opening the board.
- Equipment, attributes, and the single active ability are prepared in the refuge. Do not add mid-fight loadout editing.
- Define the attempt boundary explicitly. The arena threshold starts combat; capture participant count and reset attempt resources once at that boundary.

## Scaling snapshot

| Hunters at attempt start | Boss health and posture threshold | Boss damage |
| --- | --- | --- |
| 1 | 1.00 | 1.00 |
| 2 | 1.70 | 1.00 |
| 3 | 2.40 | 1.00 |
| 4 | 3.10 | 1.00 |

Apply difficulty multipliers to normal values, then participant scaling. Freeze participant scaling for the attempt. Do not heal, rescale, or reset the boss when a client leaves.

## Authority boundaries

Engineering recommendation for the existing Host/Client direction: the host has State Authority over encounter phases, target selection, confirmed damage, defeat, revival, and the result. Input Authority belongs to the controlling player. Verify existing topology before implementing; do not silently switch to Shared Mode.

Profiles are individual. Hosting a room does not transfer the host's unlocks to other players. Host validation limits invalid client requests but cannot make a player-hosted game or local saves cheat-proof.

## Downed players

- Cooperative zero health: downed for 20 seconds. An ally channels for 3 seconds; taking damage interrupts the rescuer.
- One successful rescue per hunter per attempt. Restore 35% maximum health. A second fall or expired downed timer means spectating until resolution.
- Solo zero health ends the attempt. If no hunter remains standing in cooperative play, fail the contract.
- `Caza sin auxilio` overrides the normal rescue flow: no healing or rescue; zero health means spectating. No standing hunters still means failure.

## Disconnect and results

- A departing client does not end the other hunters' attempt. No rejoining that combat in version one.
- Host departure ends the session without pending payment or penalty. Already-confirmed, saved payments remain intact (sequential checklist, October 29, 2026, T047). No host migration.
- A completed victory pays each eligible participant the full personal reward once. No contested loot or split pool.
- Failure pays no XP and consumes no coins or materials. Abandonment pays nothing. Retry restores healing charges and attempt state.
- The exact reward eligibility policy for a client that leaves immediately before resolution is unspecified. Do not invent reconnect delivery or offline reward escrow.
- Define the authoritative ordering of simultaneous boss death and party defeat before implementing that edge case; the GDD does not settle it.

## Scope exclusions

No public matchmaking, PvP, friendly fire, integrated voice chat, persistent massive guilds, reconnection, host migration, or cloud saves in the initial version.

# Session and authority rules

Source: [GDD v0.2](../../../../Docs/Design/Contract_Slayers_GDD_v0.2.docx), November 9, 2026, sections 2, 4, and 9; checklist v0.2 T031-T042. These are intended behavior, not evidence of completed features.

## Room and attempt flow

- One to four hunters; solo or a private room joined by code. Join only in the refuge; reject a fifth player and joins during an arena attempt.
- The current ready check lets any synchronized room member propose one of the five contracts. The proposer starts ready if their personal access requirements are met. Other hunters explicitly set or cancel their readiness. Keep individual seal checks authoritative. Guardian requires zero seals.
- Changing the contract, membership, or any player's equipment/tree/technique configuration resets group readiness. A new proposal then evaluates its proposer. Reject requests from outdated room revisions and keep new members unready.
- Only the host starts the three-second departure countdown. Cancel it if readiness, eligibility, or the roster changes. Revalidate the group at expiration and commit travel once before loading the shared scene. Solo starts directly from the contract details.
- Prepare configuration in the refuge. Travel together to a safe vestibule. Once every connected participant crosses the threshold, authority closes the gate and starts the encounter introduction. Freeze scaling at gate closure. Allow movement and suppress combat intent during the introduction. Start the attempt ID and combat clock and restore resources at the end of the introduction.
- Retry uses the same configuration with a new attempt and restored resources. Return to the refuge to edit configuration. Online menus do not pause the attempt clock or simulation.

## Scaling snapshot

| Initial hunters | Boss health and posture threshold | Boss damage and telegraphs |
| --- | --- | --- |
| 1 | ×1.00 | Unchanged |
| 2 | ×1.70 | Unchanged |
| 3 | ×2.40 | Unchanged |
| 4 | ×3.10 | Unchanged |

Scale the encounter definition once and round scaled health/posture at attempt start. Keep this snapshot after a client leaves. There are no difficulty multipliers in the active design.

## Authority and personal metrics

The host validates actions, AI, impacts, resources, clock, transitions, rescues, participation, and achievements from received input. Solo uses equivalent local authority. Input Authority belongs to the controlling player. Verify the existing Host/Client topology; do not silently switch to Shared Mode. Network state must reconstruct an active sequence; transient RPCs alone are insufficient.

Track effective damage, effective posture, life loss, healing, phase contributions, rescues, and identity events per profile. Keep attack/sequence identity where required. The authoritative result contains a personal receipt; the progression layer journals and applies it. See [participation and receipt rules](../../contract-slayers-progression/references/hunt-record.md) for exact eligibility and durable saving.

The room is trusted and saves are local. Host validation does not make this a cheat-proof backend. Do not add cloud services or allow clients to submit their own winning result.

## Downed players and simultaneous outcomes

- Group zero health: downed for 20 s. An ally channels for 3 s; damage, moving away, or releasing interaction cancels rescue.
- One rescue per hunter per attempt restores 35% maximum health. Second fall or timeout means spectating. No standing hunters means defeat.
- Solo zero health means immediate defeat. If boss and hunters reach zero in the same simulation step, victory takes precedence; retain the life-loss and downed events from that step for personal evaluation.
- A present spectator can receive the base victory reward if already eligible through contribution. Feats require zero falls and stricter presence/contribution rules.

## Disconnect and results

- Settle victory or defeat and clean up hazards at the authoritative outcome tick. Deliver personal receipts immediately. Show the synchronized presentation interval before opening the existing results screen. A hunter's individual fall can show a local notice while the remaining party fights and the rescue rules continue.
- A departing client abandons locally; the remaining group continues with fixed scaling. No combat reconnection.
- Host departure before confirmation cancels the session. Abandonment/cancellation grants no payment, victory, or defeat. Group defeat increments the defeat counter only for present profiles with valid participation.
- A confirmed personal receipt already received remains applicable after the room closes, even if the local save is pending. Do not discard it because the host left.
- If connection is lost before receiving a confirmed receipt, record local abandonment. Do not invent reconnect escrow or reconstruct a victory from client claims.
- Each eligible profile receives the full base reward. No split loot pool. Journal each received receipt before atomic profile application; duplicate delivery must return the saved result without another credit.

No public matchmaking, host migration, combat reconnection, PvP, trading, persistent guild backend, or cloud saves in the base scope.

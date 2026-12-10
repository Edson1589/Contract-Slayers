---
name: contract-slayers-boss-ai
description: Implement Contract Slayers five unique boss encounters, attack sequences, targeting, phases, posture, Unity Behavior, and NavMesh movement under Fusion authority. Use for encounter AI and identity events, not hunter controls or profile rewards.
---

# Contract Slayers boss AI

Read [boss encounter rules](references/boss-rules.md) for [GDD v0.2](../../../Docs/Design/Contract_Slayers_GDD_v0.2.docx), November 9, 2026, sections 3.2, 4, and 5. Preserve five unique encounters and three reusable families. Balance timings are provisional; telegraph fairness and the encounter rules are design constraints.

Use the [current boss tactics guide](references/tactics.md) for attack availability, branching chains, cadence and pressure. The full arsenal uses the same eligibility rules in every phase. Health thresholds change aggression and presentation.

## Inspect and choose the smallest extension

- Locate the boss prefab, Animator, Behavior graph and blackboard, NavMesh setup, network components, and current attack selection code.
- Extend the existing `BossController` and `BossCombatDefinition.Tactics` tables. Do not introduce a second competing AI controller merely because Unity Behavior is installed.
- Check installed package documentation and actual graph APIs before generating custom Behavior nodes. Do not confuse Unity Behavior with obsolete behavior-tree packages.
- Use the available official AI Navigation skill for NavMesh operations. Use MCP orchestration for requested scene/graph edits; inspect the active scene and dependencies before changing them.

## Simulation boundaries

- Only State Authority chooses targets, attack sequences, damage, posture breaks, and phase transitions. Clients display the replicated encounter state.
- Gate Behavior execution and NavMesh decisions on authority. If autonomous graph updates are outside Fusion simulation, define how accepted decisions enter network state and avoid pretending the graph is rollback-safe.
- NavMesh pathfinding is not deterministic replay across peers. Do not run competing client agents or replay side effects during resimulation.
- Choose one owner of root displacement. A NavMeshAgent, animation root motion, and a network movement controller must not all write the boss transform. Replicate the accepted pose and movement state using the existing Fusion pattern.
- Use simulated tick timers for attack windows and transitions. Animation events may drive presentation, not authoritative damage or irreversible outcomes.
- Publish enough state to reproduce attack ID, phase, target, committed direction, and start timing. Do not depend on a one-off RPC to reconstruct an active attack.

## Encounter behavior

- Separate target selection, windup, active attack, recovery, posture exposure, phase transition, and death as needed by existing code. Keep decisions readable rather than building a generic AI framework.
- Choose a target between sequences using proximity and recent damage. Lock target and direction once an attack starts unless that attack explicitly telegraphs tracking.
- If the committed target disappears, use a defined safe finish or cancel policy and keep the active hit on its committed direction.
- Bosses I-IV change phase once at 50%; V has three phases with thresholds at 55% and 20%. Latch every threshold. Resolve death before transition before posture break. Nonlethal hits crossing multiple thresholds queue transitions in order before attacks resume.
- Transitions interrupt the remaining sequence, clear old hazards, reset posture, ignore incoming impacts, and signal for 1.2 s without dealing damage. A threshold crossed during a posture break enters transition after the crossing impact action ends.
- After an ordinary posture break in co-op, apply a two-second posture rearm period. Preserve authored attack timings and special vulnerability windows.
- Freeze player-count scaling at attempt start. Use the boss's unique encounter definition; difficulty variants and mandatory conditions are outside the active design.
- Keep hurtboxes, parry flags, warning shapes, audio cues, and actual active hit windows consistent. Do not add touch damage.
- Run defeat and reward handoff once on authority. Encounter code reports the result; it must not also implement a second progression ledger.
- Emit authoritative phase, effective contribution, evasion/parry, and recovery-hit events with enough identity to evaluate each boss's optional emblem. Read [hunt record rules](../contract-slayers-progression/references/hunt-record.md) when changing achievement events; identity rewards never gate campaign access.

## Verification

Check the modified attack with multiple targets: no instant impact-turn, no repeated phase trigger, no stale hazard after defeat/retry, and valid routes out of area attacks. Check solo viability. For graph authoring, distinguish a saved graph from verified runtime behavior.

## References

- [Unity Behavior 1.0](https://docs.unity3d.com/Packages/com.unity.behavior@1.0/manual/index.html)
- [AI Navigation 2.0](https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/manual/index.html)
- [Fusion networked properties](https://doc.photonengine.com/fusion/v2/manual/networked-properties)

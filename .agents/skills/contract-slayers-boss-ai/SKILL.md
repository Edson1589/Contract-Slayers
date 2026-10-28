---
name: contract-slayers-boss-ai
description: Implement Contract Slayers boss attack sequences, target selection, phase changes, posture breaks, Unity Behavior graphs, and NavMesh movement under Fusion authority. Use for encounter AI and legendary modifiers, not player controls or general-purpose NPC systems.
---

# Contract Slayers boss AI

Read [boss and modifier rules](references/boss-rules.md) for GDD v0.1 sections 3 through 7. Preserve the five identities and three reusable families. Balance timings are provisional; telegraph fairness and the encounter rules are design constraints.

## Inspect and choose the smallest extension

- Locate the boss prefab, Animator, Behavior graph and blackboard, NavMesh setup, network components, and current attack selection code.
- Reuse the current state machine or Behavior graph. Do not introduce a second competing AI controller merely because Unity Behavior is installed.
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
- Resolve Desafío at a sequence boundary. If the committed target disappears, use a defined safe finish or cancel policy; never snap an active hit onto another hunter.
- All five bosses change phase once at 50% health. Latch the transition so it cannot retrigger. Reset posture; announce the transition without unavoidable damage. Boss V's later fury at 20% is not a third phase.
- Freeze player-count scaling at attempt start. Difficulty adjusts the normal baseline; it does not stack through previous difficulties.
- Keep hurtboxes, parry flags, warning shapes, audio cues, and actual active hit windows consistent. Do not add touch damage.
- Run defeat and reward handoff once on authority. Encounter code reports the result; it must not also implement a second progression ledger.

## Verification

Check the modified attack with multiple targets: no instant impact-turn, no repeated phase trigger, no stale hazard after defeat/retry, and valid routes out of area attacks. Check solo viability. For graph authoring, distinguish a saved graph from verified runtime behavior.

## References

- [Unity Behavior 1.0](https://docs.unity3d.com/Packages/com.unity.behavior@1.0/manual/index.html)
- [AI Navigation 2.0](https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/manual/index.html)
- [Fusion networked properties](https://doc.photonengine.com/fusion/v2/manual/networked-properties)

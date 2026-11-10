---
name: contract-slayers-validation
description: Review Contract Slayers v0.2 task gates, plan user-run combat and multiplayer checks, and perform authorized static or edit-mode validation. Use for acceptance, participation, PM, receipts, saves, and regression evidence; a test plan is not a passed run.
---

# Contract Slayers validation

Read [acceptance scenarios](references/acceptance-scenarios.md) and select only the rows relevant to the request or changed behavior. They derive from [GDD v0.2](../../../Docs/Design/Contract_Slayers_GDD_v0.2.docx), November 9, 2026, sections 12-13 and their supporting rules. A full campaign audit needs broader evidence than a connection test.

For sequential development or phase acceptance, also read the [checklist phase map](references/sequential-checklist.md). Identify v0.2 task IDs and prerequisites before choosing checks. Use each task's original `Previas` and `Verificación` fields in the [repository checklist](../../../Docs/Design/Contract_Slayers_Checklist_Desarrollo_v0.2.docx); the map does not replace its 72 source tasks. Earlier checklist IDs and phase reports refer to different definitions; verify their relevance to the current criterion.

## Scope and evidence

- Inspect current code, package versions, editor readiness, and existing tests before choosing the smallest useful check. Do not install an alternative network stack or create broad test infrastructure for a narrow fix.
- Do not enter or exit Play Mode. Runtime gameplay checks are performed manually by the user. Respect other execution constraints: read-only diagnosis means no builds, imports, scene saves, or test runs. Prepare concrete manual steps and mark them not run until evidence is supplied.
- When editor execution is requested and MCP is available, use the MCP orchestration skill, identify the exact instance and active scene, and inspect compilation and play state before acting. Do not interrupt an existing session without task authority.
- Keep compilation, static inspection, editor testing, standalone testing, visual checks, and human playtests distinct. Record actual outcomes and logs; do not infer runtime success from code structure.
- A test run does not authorize destructive cache deletion, resetting profiles, editing vendor packages, or modifying another scene. Use disposable test profiles and isolated fixtures when saves or progress are involved.

## Multiplayer diagnosis

- Confirm the same intended scene, app configuration, region, session identifier, and SDK line on peers without exposing credentials.
- Capture startup/shutdown results and exceptions on both host and client. Separate transport failure, simulation divergence, and local camera/UI bugs.
- Multiplayer Play Mode virtual players are separate player contexts. Fusion multi-peer mode is multiple runners in one process; do not confuse the two or change `PeerMode` reflexively.
- Inspect virtual-player logs, package synchronization, and compilation errors before clearing generated state. Historical missing-manifest errors require fresh evidence before becoming a diagnosis.
- If the harness is suspect and a build is authorized, compare an editor-plus-standalone run. This isolates harness behavior; it is not a universal requirement for every change.
- Use available Fusion diagnostics for simulated latency and loss. Record whether a configured value is round-trip or one-way delay. Do not infer real network conditions from a UI label or normal localhost success.

## Meaningful checks

For new nontrivial logic, add or reuse a focused test of observable behavior when within scope: one payment for duplicate completion, no deduction on failed upgrade, one phase transition, or a single accepted action from repeated input. Avoid tests that merely repeat private implementation steps.

Keep test definitions and execution separate. No tests should modify live personal saves. Human-readable telegraphs, camera comfort, and learning require visual or human evidence; unit tests cannot establish them.

## Report

State the tested revision/context, peer count and modes, scene, relevant configuration, actions, observed result, and decisive log evidence. For each selected case use **passed**, **failed**, or **not run**. Include reproduction steps for failures and the remaining uncertainty. Do not mark an entire stage complete from a subset of passing rows.

For checklist work, record phase, task IDs, implementation status, acceptance evidence, and pending user checks separately. Source checkboxes and earlier reports are not current proof; preserve pending gates until their completion criteria have evidence.

## References

- [Fusion disconnect and timeout diagnosis](https://doc.photonengine.com/fusion/v2/troubleshooting/analyzing-disconnects)
- [Fusion multi-peer mode](https://doc.photonengine.com/fusion/v2/manual/testing-and-tooling/multipeer)
- [Multiplayer Play Mode 2.0](https://docs.unity3d.com/Packages/com.unity.multiplayer.playmode@2.0/manual/index.html)
- [Unity Test Framework 1.7](https://docs.unity3d.com/Packages/com.unity.test-framework@1.7/manual/index.html)

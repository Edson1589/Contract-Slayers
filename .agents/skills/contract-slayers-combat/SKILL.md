---
name: contract-slayers-combat
description: Build Contract Slayers hunter movement, sword and shield combat, dodges, parries, healing, input, and local third-person camera using Fusion 2, Simple KCC, Input System, Cinemachine, and Animation Rigging. Use for player mechanics and their network correctness, not boss decision logic.
---

# Contract Slayers hunter combat

Read [combat and input rules](references/combat-rules.md) for [GDD v0.2](../../../Docs/Design/Contract_Slayers_GDD_v0.2.docx), November 9, 2026, sections 3, 4, 7.4, 8, and 10.2. Balance numbers are initial tunables. Read the relevant existing scripts and prefab components before adding a controller.

## Movement and input

- Use the installed **Simple KCC**, not Advanced KCC examples or an added Rigidbody controller. Verify its actual API and the movement integration already used in this project.
- Capture local Input System intent and accumulate button edges until Fusion consumes them. Supply network input through the existing runner callback; read it in Fusion simulation. Avoid losing presses on frames with no tick or repeating one press across multiple ticks.
- Store previous network buttons in rollback-compatible state when edge detection depends on simulated history. Handle missing input deliberately; do not replay a stale one-shot action indefinitely.
- Use Fusion tick time and rollback-aware state for cooldowns, action phases, stamina, invulnerability, and accepted movement. Do not drive authoritative combat with coroutines, `Time.time`, animation events, or independent Unity `Update` damage checks.
- Let KCC own player displacement and collision. Do not let Animator root motion, animation rigging, and KCC independently write the same root transform.
- Separate gameplay facing and aim from local camera presentation. Network the intent needed to resolve attacks; do not network a Cinemachine camera transform merely to reproduce a viewport.

## Damage and defense

- State Authority confirms damage, resource spending, healing, and posture changes. Clients cannot nominate an arbitrary victim, damage amount, or successful dodge.
- Represent windup, active, and recovery phases explicitly. Resolve a valid dash before the sword can hit on that tick. All four sword attacks allow a dash cancel throughout the action.
- Keep one expiring action command in Fusion state. Dash takes priority, menus clear pending commands, and a failed stamina check consumes the command. Equip at most one passive technique in the refuge and derive its effects from the confirmed loadout.
- Give each attack instance a stable simulated identity and an appropriate hit policy. A sword overlapping for several ticks must not deal unintended repeated damage; legitimate combo strikes remain separate attacks.
- Resolve sword contact after movement while the attack is active. Use the same strike identity across the swept samples and all targets. Award the attack's stamina refund once per damaging strike and the perfect-dodge refund once per dash with a confirmed early evade.
- Evaluate range, frontal blocking, parryable tags, dodge timing, target life state, and friendly-fire exclusion at the authoritative resolution point.
- Record effective life loss, posture contribution, flask applications, healing received, validated evasions, and reactive hits at resolution. These feed personal achievements; an animation or button press is not proof of a contribution. Preserve attack and sequence IDs needed to associate identity events.
- Consume a flask and record its use at the simulated application point, even at full health. An earlier interruption preserves the charge. Apply the confirmed loadout through `HunterStats` and its caps. Paso Espectral extends invulnerability while preserving dash displacement and the vulnerable recovery. Zarpazo uses the same retimed tick windows for swings, combos, and animation sampling.
- Verify the chosen latency policy with Fusion's installed hitbox/query API. Lag-compensated queries cover registered hitboxes; ordinary PhysX colliders are not automatically rewound. Do not promise that enabling a checkbox fixes melee fairness.
- Keep presentation repeat-safe under prediction and resimulation. Do not emit duplicate sounds, hit sparks, inventory writes, or rewards from replayed ticks. Confirmed results and predicted feedback must reconcile.

## Camera and animation

- Cinemachine 3 is the installed line; do not paste Cinemachine 2 namespaces or virtual-camera components without checking compatibility.
- Only the local hunter owns gameplay camera input and an active AudioListener. Remote hunters must not steal the view.
- Support free look and boss lock-on, collision correction, vertical inversion, sensitivity, and reduced camera motion. Keep floor hazards and the boss readable.
- Match camera updates to KCC's rendered/interpolated pose and the existing Cinemachine Brain settings. Do not force every camera to `LateUpdate` without checking the integration.
- Rig constraints adjust visuals; they cannot decide hits or displace the network root. Inspect the existing Animator and rig evaluation order before adding constraints.
- Hunter uses the original Mixamo idle, walk, and run with directional gaits and action clips in `Assets/04_Animations/Player/HunterActions.fbx`. Edit the new clips in `SourceArt/Hunter/HunterAnimations.blend`. Keep the FBX in the same units as the Hunter avatar when reimporting with Copy From Other Avatar.
- `HunterController.Render` samples action poses from the Fusion render clock. Align attack contact and flask application markers to tick-quantized windows, and keep gameplay effects on the simulation callbacks. The masked upper body layer leaves the legs available for movement in guard. Use `HunterAnimationChecks.Run()` to verify the clip bindings, movement, timing, and equipment sockets in Edit Mode.
- Confirmed parry audio uses `HunterController.ParrySequence` and `HunterCombatVisuals.AcceptParry`; retain the monotonic sequence across attempt resets and ignore initial history/replayed snapshots. The Hunter prefab's `ParryAudio` source uses `SessionAudioVolume` for effects volume. Do not emit its sound directly from simulation callbacks.
- Perfect dodge uses the same confirmed sequence pattern. Apply hitstop to the local weapon pose for the confirmed swing and release it on an action change. Keep simulation, the action buffer, and KCC movement advancing.
- Use the Hunter's shared VFX pools for flame on the blade, cinder wakes along the rendered dash path, and colored flame accents on utility cues. Preserve distinct healing, parry, and perfect dodge colors. Reduced motion keeps the initial cues and stops the scrolling flame pattern and repeated dash wakes.

Use official Unity skills for package-specific rigging, UI, physics, or package operations when available. Use the MCP orchestration skill for requested editor changes; inspect live state and preserve unrelated objects. These instructions do not authorize Play Mode or package installs on their own.

## Verification

For the mechanic changed, test a meaningful invariant: one hit per permitted strike, one resource charge per action, no wall penetration, or correct cancellation. Include remote-player behavior and differing frame/tick rates when executing network tests is authorized. Use the validation skill for a full multiplayer pass.

The existing focused v0.2 check is `ContractSlayers.Editor.CombatRuleChecks.ValidatePhase1A()` in `Assets/Editor/CombatRuleChecks.cs` (menu: `Contract Slayers/Validate v0.2 Phase 1A (Edit Mode)`). It checks the linked hunter/combat assets, PC bindings, passive technique math, shared tick timings, resource caps, and prefab movement ownership without starting a runner. Use a disposable starting profile and the Guardian encounter for manual combat checks. Camera readability, action interruption, and network hit timing still require user-run gameplay.

Read the progression skill's [calculation rules](../contract-slayers-progression/references/economy-rules.md) when applying tree, equipment, or technique bonuses. Read its [hunt record rules](../contract-slayers-progression/references/hunt-record.md) when changing metrics. UI presentation belongs to `contract-slayers-ui`.

## References

- [Simple KCC](https://doc.photonengine.com/fusion/v2/addons/simple-kcc)
- [Fusion input](https://doc.photonengine.com/fusion/v2/manual/data-transfer/player-input)
- [Fusion lag compensation](https://doc.photonengine.com/fusion/v2/manual/advanced/lag-compensation)
- [Cinemachine 3.1](https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/index.html)
- [Input System 1.20](https://docs.unity3d.com/Packages/com.unity.inputsystem@1.20/manual/index.html)
- [Animation Rigging 1.4](https://docs.unity3d.com/Packages/com.unity.animation.rigging@1.4/manual/index.html)

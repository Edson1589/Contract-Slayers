using System;
using System.Linq;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class AshGuardianChecks
    {
        [MenuItem("Contract Slayers/Validate v0.2 Phase 1B (Edit Mode)")]
        public static void ValidatePhase1B()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Phase 1B checks require edit mode.");
            var currentScene = SceneManager.GetActiveScene();
            bool dirty = currentScene.isDirty;
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(BossSetup.DataPath);
            var contract = AssetDatabase.LoadAssetAtPath<ContractDefinition>(ExpeditionSetup.ContractPath);
            Check(data != null && data.IsAshGuardian && data.Boss.MaxHealth == 2400 && data.Boss.MaxPosture == 160,
                "Guardian must reuse its unique humanoid definition with 2400 health / 160 posture.");
            Check(contract.IsAvailable && contract.Id == PlayerProfile.InitialContractId && contract.Boss == data.Boss &&
                contract.ArenaScenePath == ExpeditionSetup.ArenaPath && contract.DisplayName == "Guardián de Ceniza",
                "Preserve the initial stable contract ID, linked boss and patio.");
            var contracts = AssetDatabase.FindAssets("t:ContractDefinition", new[] { "Assets/09_Data/Contracts" })
                .Select(g => AssetDatabase.LoadAssetAtPath<ContractDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            Check(contracts.Count(c => c.BossNumber == 1 && c.IsAvailable) == 1, "Only one Guardian contract can be active.");
            foreach (var old in contracts.Where(c => c.BossNumber == 1 && c.DifficultyIndex > 0))
                Check(!old.IsAvailable, "Historical Guardian difficulties must be unavailable.");
            foreach (EncounterCondition condition in Enum.GetValues(typeof(EncounterCondition)))
                for (int difficulty = 0; difficulty < 3; difficulty++)
                    Check(EncounterConditionRules.Compatible(1, difficulty, condition) ==
                        (difficulty == 0 && condition == EncounterCondition.None), "Guardian must reject legacy conditions and difficulties.");
            Check(EncounterConditionRules.Compatible(2, 2, EncounterCondition.ContinuousStalking) &&
                EncounterConditionRules.Compatible(5, 2, EncounterCondition.ProlongedFury), "Other bosses retain compatibility until their campaign tasks.");
            var preparation = new SoloPreparation();
            preparation.Propose(contract);
            Check(!preparation.TryStart() && !preparation.SelectCondition(EncounterCondition.NoAid) &&
                preparation.Confirm() && preparation.TryStart() && !preparation.TryStart(), "One confirmed proposal starts once, without a condition.");
            CheckAttacks(data);
            CheckResolution(data);
            CheckEffectTiming();
            CheckAshCutWaves(data.Ash.Move(BossPattern.AshCut));
            CheckAssets(data, contract);
            CheckLateralCover();
            CheckArena(contract.ArenaScenePath, data);
            CheckAttackPlacement(contract.ArenaScenePath, data);
            BossRuleChecks.Run(data, AssetDatabase.LoadAssetAtPath<CombatDefinition>(CombatSetup.DataPath));
            Check(SceneManager.GetActiveScene() == currentScene && currentScene.isDirty == dirty &&
                UnityEngine.Object.FindObjectsByType<NetworkRunner>(FindObjectsSortMode.None).Length == 0,
                "Checks must preserve the open scene and never start a runner.");
            Debug.Log("Ash Guardian redesign edit-mode checks passed: selection, combo branches, parry, elemental volumes, phase/posture, prefab, and arena. Gameplay and multiplayer remain pending.");
        }

        private static void CheckEffectTiming()
        {
            var wave = new ElementalVolume
            {
                Shape = ElementalShape.Wave,
                Origin = new Vector3(2, 0, 3),
                Destination = new Vector3(2, 0, 9),
                Rotation = Quaternion.identity,
                Size = new Vector2(2.4f, .85f),
                StartTick = 100,
                EndTick = 106
            };
            AshGuardianEffects.FootprintAt(wave, 99, out var warning, out var warningSize);
            AshGuardianEffects.FootprintAt(wave, 101, out var sweep, out var sweepSize);
            Check(!wave.Active(99) && warning == new Vector3(2, 0, 6) &&
                warningSize == new Vector2(2.4f, 6.85f), "A wave warning must cover the whole committed lane.");
            Check(wave.Active(101) && sweep == new Vector3(2, 0, 4.5f) &&
                sweepSize == new Vector2(2.4f, 1.85f) && !wave.Active(106),
                "The traveling footprint must cover exactly the current damage sweep and expire with its tick window.");

            var onset = AshGuardianEffects.FlameEnvelope(0, .63f);
            var peak = AshGuardianEffects.FlameEnvelope(.2f, .43f);
            var tail = AshGuardianEffects.FlameEnvelope(.58f, .05f);
            Check(onset.x > 0 && onset.x < peak.x && peak == Vector2.one && tail.y > 0 && tail.y < peak.y &&
                AshGuardianEffects.FlameEnvelope(.63f, 0).y == 0,
                "An eruption must grow from its impact and fade by the end of the active volume.");
            var ignition = AshGuardianEffects.BlastEnvelope(0, .23f);
            var expansion = AshGuardianEffects.BlastEnvelope(.1f, .23f);
            var edge = AshGuardianEffects.BlastEnvelope(.23f, .23f);
            Check(ignition.x > 0 && ignition.x < expansion.x && expansion.x < edge.x && edge.x == 1 &&
                ignition.y > edge.y && edge.y > 0 && AshGuardianEffects.BlastEnvelope(.42f, .23f).y == 0,
                "The explosion shell must expand from the boss, reach the disc radius and fade in recovery.");
            int seen = int.MinValue;
            Check(AshGuardianEffects.AcceptTick(100, ref seen) && !AshGuardianEffects.AcceptTick(100, ref seen) &&
                !AshGuardianEffects.AcceptTick(99, ref seen) && AshGuardianEffects.AcceptTick(101, ref seen),
                "Replicated impact cues must ignore repeated and rewound observation ticks.");
        }

        private static void CheckAshCutWaves(AshGuardianMove move)
        {
            var rotationForWave = typeof(BossController).GetMethod("AshCutRotation",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var facing = Quaternion.Euler(0, 63, 0);
            for (int i = 0; i < 10; i++)
            {
                var rotation = (Quaternion)rotationForWave.Invoke(null, new object[] { facing, i });
                var direction = rotation * Vector3.forward;
                var volume = new ElementalVolume
                {
                    Shape = ElementalShape.Wave, Destination = direction * move.Travel, Rotation = rotation,
                    Size = new Vector2(move.Width, .85f), StartTick = 10, EndTick = 20
                };
                AshGuardianEffects.FootprintAt(volume, 9, out var center, out var size);
                float angle = Vector3.SignedAngle(facing * Vector3.forward, direction, Vector3.up);
                Check(Mathf.Abs(Mathf.DeltaAngle(angle, i * 36)) < .01f && (center - volume.Destination * .5f).sqrMagnitude < .0001f &&
                    Mathf.Approximately(size.y, move.Travel + .85f), "Each Ash Cut wave needs its own aligned warning and sweep.");
            }
            Check(move.Width > 2.55f && move.Travel > 9.4f && move.Attack.Timing.Active < .82f,
                "Radial Ash Cut waves must be wider, travel farther and resolve faster.");
        }

        private static void CheckAttacks(BossCombatDefinition data)
        {
            Check(data.TransitionDuration == 1.2f && data.PostureBreakDuration == 3,
                "Threshold transition and posture break retain their existing durations.");
            Check(data.Combo.Select(a => a.Damage).SequenceEqual(new[] { 18f, 20f, 26f }) &&
                data.Combo.All(a => !a.Parryable && !a.Unblockable && a.BlockCost == 30), "Slashes are distinct blockable impacts.");
            Check(data.Combo[0].Timing.Windup == .56f &&
                data.Combo.Select(a => a.Range).SequenceEqual(new[] { 3.8f, 3.8f, 4f }) &&
                data.Combo.Select(a => a.Arc).SequenceEqual(new[] { 136f, 136f, 146f }),
                "All slash branches must have wider and longer sectors with a faster opener.");
            Check(data.Thrust.Damage == 24 && data.Thrust.Timing.Windup < .72f &&
                data.Thrust.Range > 4.2f && data.Thrust.Arc > 30 &&
                data.Thrust.Timing.Recovery == 1.05f && data.Thrust.Parryable && !data.Thrust.Unblockable &&
                data.Overhead.Damage == 34 && data.Overhead.Timing.Windup < .95f && data.Overhead.Timing.Recovery == 1.65f &&
                data.Overhead.Range > 4.5f && data.Overhead.Arc > 38 && data.Overhead.Unblockable && !data.Overhead.Parryable,
                "The faster, wider sword attacks preserve their damage and defense rules.");
            Check(data.Combo[1].Timing.Recovery == .90f && data.Combo[2].Timing.Recovery == 1.35f &&
                Mathf.Approximately(data.Combo[0].Timing.Active + data.Combo[1].Timing.Windup, .43f) &&
                Mathf.Approximately(data.Combo[1].Timing.Active + data.Combo[2].Timing.Windup, .77f),
                "Follow-ups are measured from the prior impact, without an extra link recovery.");
            var ash = data.Ash;
            Check(ash.HeatLimit == 135f && ash.OverloadDuration == 2.9f, "Overload must need more heat and end sooner.");
            Check(ash.Moves.Length == 9 && ash.Moves.All(move => data.Tactics.Moves.Any(tuning => tuning.Pattern == move.Pattern)),
                "Each elemental move has one entry in the shared catalog.");
            var rush = ash.Move(BossPattern.BurningRush);
            var blast = ash.Move(BossPattern.AshBlast);
            Check(data.Strikes(BossPattern.Combo) == 3 && data.VariableStrikes(BossPattern.Combo),
                "The delayed slash stays available as a contextual extension.");
            CheckRushChain(data, rush);
            Check(ash.Moves.Where(move => move.Pattern != BossPattern.Combo)
                .All(move => BossVisuals.AnimationName(BossState.Attacking, move.Pattern, 0, false) == move.Pattern.ToString()) &&
                ash.PhaseIgnitionFraction > 0 && ash.PhaseIgnitionFraction < 1,
                "Elemental actions need dedicated animations and the ignition must occur during the phase change.");
            var charged = data.Attack(BossPattern.ChargedThrust, 0);
            Check(charged.Timing.Windup > data.Thrust.Timing.Windup && charged.Timing.Windup < 1.35f &&
                charged.Range > 4.65f && charged.Arc > 27 && ash.OverloadDamageMultiplier > 1 && ash.OverloadPostureMultiplier > 1,
                "The wider charged thrust and overload retain distinct timings and effects.");
            var firstPhase = data.Tactics.Aggression(1);
            var secondPhase = data.Tactics.Aggression(2);
            Check(firstPhase.AttackSpeed > 1.30f && secondPhase.AttackSpeed > 1.50f &&
                firstPhase.MoveMultiplier > 1.30f && secondPhase.MoveMultiplier > 1.66f &&
                firstPhase.RecoveryMultiplier < .64f && secondPhase.RecoveryMultiplier < .47f &&
                secondPhase.AttackSpeed > firstPhase.AttackSpeed && secondPhase.RecoveryMultiplier < firstPhase.RecoveryMultiplier,
                "Both phases increase pressure, with a faster second phase.");
            HitResolution Defend(AttackDefinition attack, bool dodge) => CombatRules.ResolveDefense(attack, dodge, true, true, true, 100, .2f, 35);
            Check(Defend(charged, false).Outcome == DamageOutcome.Parried && Defend(rush.Attack, false).Outcome == DamageOutcome.Parried &&
                Defend(blast.Attack, false).Outcome == DamageOutcome.Hit && Defend(blast.Attack, true).Outcome == DamageOutcome.Evaded,
                "Both thrusts and rush accept parry; blast only respects invulnerability.");
            for (int count = 1; count <= 3; count++)
            {
                foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
                {
                    for (int step = 0; step < count; step++)
                    {
                        var timing = data.Combo[step].Timing;
                        float recovery = data.Recovery(BossPattern.Combo, step, count);
                        int start = CombatRules.Ticks(timing.Windup, delta);
                        Check(CombatRules.Window(timing, start - 1, delta) == ActionWindow.Windup &&
                            CombatRules.Window(timing, start, delta) == ActionWindow.Active, "No damage before the cue ends.");
                        Check(step + 1 < count ? recovery == 0 : recovery >= .9f, "Only the closing strike opens a punish window.");
                        if (step == 0) continue;
                        float gap = (CombatRules.Ticks(data.Combo[step - 1].Timing.Active, delta) + start) * delta;
                        float intended = step == 1 ? .43f : .77f;
                        Check(gap >= intended - .0001f && gap <= intended + delta * 2, "Linked impact delay exceeds independent tick rounding.");
                    }
                }
            }
            var wave = new ElementalVolume { Shape = ElementalShape.Wave, Origin = Vector3.zero, Destination = Vector3.forward * 8, StartTick = 10, EndTick = 14 };
            Check(!wave.Active(9) && wave.Active(10) && wave.Active(13) && !wave.Active(14) &&
                wave.Position(9) == wave.Origin && wave.Position(10) == Vector3.forward * 2 && wave.Position(13) == wave.Destination,
                "A travelling volume sweeps from the origin on the first active tick and reaches its destination exactly.");
            int tick = -1, stage = 0;
            Check(BossVisuals.AcceptCue(BossState.Preparation, 100, ref tick, ref stage) &&
                !BossVisuals.AcceptCue(BossState.Preparation, 100, ref tick, ref stage) &&
                BossVisuals.AcceptCue(BossState.Attacking, 100, ref tick, ref stage) &&
                !BossVisuals.AcceptCue(BossState.Preparation, 100, ref tick, ref stage) &&
                !BossVisuals.AcceptCue(BossState.Preparation, 90, ref tick, ref stage) &&
                BossVisuals.AcceptCue(BossState.PhaseTransition, 110, ref tick, ref stage), "Repeated/rewound observations must not replay cues.");
        }

        private static void CheckRushChain(BossCombatDefinition data, AshGuardianMove rush)
        {
            const BossPattern pattern = BossPattern.BurningRush;
            var batch = typeof(AshGuardianCombat).GetMethod("BatchCount",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            int maximum = data.Strikes(pattern);
            Check(maximum == 5 && data.VariableStrikes(pattern) && rush.Width > 2.1f && rush.Travel > 7.9f &&
                rush.Attack.Timing.Windup < .96f &&
                new[] { 0f, .5f, 1f }.Select(roll => (int)batch.Invoke(null, new object[] { roll, 3, maximum }))
                    .SequenceEqual(new[] { 3, 4, 5 }), "Rush must choose between three and five wider, faster passes.");
            for (int count = 3; count <= maximum; count++)
                for (int step = 0; step < count; step++)
                {
                    Check(data.ActionPattern(pattern, step) == pattern && data.Attack(pattern, step) == rush.Attack,
                        "Every pass uses the rush attack and animation.");
                    Check(data.Recovery(pattern, step, count) ==
                        (step + 1 < count ? data.Ash.RushLinkRecovery : rush.Attack.Timing.Recovery) &&
                        data.Recovery(pattern, step, step + 1) == rush.Attack.Timing.Recovery,
                        "Closing or interrupting any pass exposes the full closing recovery.");
                }
        }

        private static void CheckResolution(BossCombatDefinition data)
        {
            Check(BossRules.Outcome(0, false) == AttemptPhase.Victory && BossRules.Outcome(1, false) == AttemptPhase.Defeat &&
                !BossRules.Outcome(1, true).HasValue, "Same-step mutual defeat must award victory.");
            Check(BossRules.ShouldTransition(1200, 2400, 1) && !BossRules.ShouldTransition(0, 2400, 1) &&
                !BossRules.ShouldTransition(1200, 2400, 2), "Death precedes a one-time 50% transition.");
            Check(BossRules.EffectivePosture(150, 35, 160, BossState.Attacking) == 10 &&
                BossRules.EffectivePosture(100, 35, 160, BossState.Staggered) == 0 &&
                BossRules.EffectivePosture(0, 35, 160, BossState.PhaseTransition) == 0 &&
                BossRules.EffectivePosture(0, float.NaN, 160, BossState.Idle) == 0, "Posture credit must exclude overflow, exposure and transition.");
            foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                var timing = data.Combo[0].Timing;
                int active = CombatRules.Ticks(timing.Windup, delta);
                Check(BossRules.ImpactEndTick(timing, active, 100, delta) == 100 + CombatRules.Ticks(timing.Active, delta) &&
                    BossRules.ImpactEndTick(timing, active + CombatRules.Ticks(timing.Active, delta), 100, delta) == 100,
                    "A threshold crossed during exposure must wait only for the crossing active window to finish.");
            }
        }

        private static void CheckAssets(BossCombatDefinition data, ContractDefinition contract)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(BossSetup.PrefabPath);
            var boss = root.GetComponent<BossController>();
            Check(new SerializedObject(boss).FindProperty("definition").objectReferenceValue == data &&
                contract.EncounterPrefab.gameObject == root, "All consumers must use the same encounter data and prefab.");
            var network = root.GetComponent<NetworkObject>();
            Check(root.GetComponentsInChildren<NetworkBehaviour>(true).All(b => network.NetworkedBehaviours.Contains(b)), "Existing network behaviours must remain baked.");
            var visual = new SerializedObject(root.GetComponent<BossVisuals>());
            var effects = root.GetComponent<AshGuardianEffects>();
            Check(effects != null, "The encounter prefab needs its elemental VFX pool.");
            var presentation = new SerializedObject(effects);
            foreach (string name in new[] { "groundMaterial", "telegraphMaterial", "effectsPrefab", "eruptionPrefab", "wavePrefab", "blastShellMaterial", "bladeFire", "bladeHeel", "bladeTip",
                "kindlingCue", "fireCue", "overloadCue", "releaseCue", "awakeningCue" })
                Check(presentation.FindProperty(name).objectReferenceValue != null, "Missing elemental presentation binding: " + name);
            var shader = ((Material)presentation.FindProperty("groundMaterial").objectReferenceValue).shader;
            Check(shader != null && shader.isSupported && !ShaderUtil.ShaderHasError(shader), "Elemental telegraph shader must compile.");
            CheckEffectAssets(presentation);
            foreach (string name in new[] { "weaponFlash", "attackLine", "ashLine", "ashSurface", "normalCue", "thrustCue", "heavyCue", "impactCue", "breakCue" })
                Check(visual.FindProperty(name).objectReferenceValue != null, "Missing presentation binding: " + name);
            CheckBladeFire(presentation, visual.FindProperty("weaponFlash").objectReferenceValue as SkinnedMeshRenderer);
            var animator = visual.FindProperty("animator").objectReferenceValue as Animator;
            Check(animator != null && !animator.applyRootMotion && new[] { "Slash1", "Slash2", "Slash3", "Thrust", "Overhead", "Stagger", "Phase", "Death" }
                .All(n => animator.runtimeAnimatorController.animationClips.Any(c => c.name == n)), "Reuse complete animations without a second movement owner.");
            Check(root.GetComponent<CapsuleCollider>() != null && !root.GetComponent<CapsuleCollider>().isTrigger &&
                root.GetComponent<Rigidbody>().isKinematic, "Boss contact retains collision without rigidbody locomotion.");
        }

        private static void CheckEffectAssets(SerializedObject presentation)
        {
            var rig = (AshGuardianVfxRig)presentation.FindProperty("effectsPrefab").objectReferenceValue;
            var eruption = (AshGuardianFlame)presentation.FindProperty("eruptionPrefab").objectReferenceValue;
            var wave = (AshGuardianFlame)presentation.FindProperty("wavePrefab").objectReferenceValue;
            var particles = rig.GetComponentsInChildren<ParticleSystem>(true);
            var lights = rig.GetComponentsInChildren<Light>(true);
            Check(particles.Length == 4 && particles.Sum(p => p.main.maxParticles) <= 192 &&
                particles.All(p => !p.emission.enabled && p.main.simulationSpace == ParticleSystemSimulationSpace.World) &&
                rig.GetComponentsInChildren<TrailRenderer>(true).Length == 1 &&
                lights.Length == 1 && lights[0].shadows == LightShadows.None,
                "Guardian effects must use the bounded particle pool, one trail and one unshadowed light.");

            var noise = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/08_VFX/AshGuardian/AshFlowNoise.png");
            Check(noise != null && noise.width == 128 && noise.height == 128 && !noise.isDataSRGB,
                "Flame and smoke must share the compact linear flow texture.");
            foreach (var layer in new Component[] { rig, eruption, wave })
            {
                Check(layer.GetComponentInChildren<NetworkObject>(true) == null && layer.GetComponentInChildren<Collider>(true) == null,
                    "VFX prefabs must never add a network object or damage geometry.");
                foreach (var renderer in layer.GetComponentsInChildren<Renderer>(true))
                {
                    var material = renderer.sharedMaterial;
                    Check(material != null && material.GetTexture("_FlowNoise") == noise && material.shader.isSupported &&
                        !ShaderUtil.ShaderHasError(material.shader), "Invalid VFX material on " + renderer.name);
                }
            }
            var ground = (Material)presentation.FindProperty("groundMaterial").objectReferenceValue;
            Check(ground.GetTexture("_FlowNoise") == noise, "Ground cues must use the same ash texture.");
            var blast = (Material)presentation.FindProperty("blastShellMaterial").objectReferenceValue;
            Check(blast.shader.name == "ContractSlayers/Ash Blast Shell" && blast.shader.isSupported &&
                !ShaderUtil.ShaderHasError(blast.shader) && blast.GetTexture("_FlowNoise") == noise &&
                Resources.GetBuiltinResource<Mesh>("Sphere.fbx").bounds.extents.x > 0,
                "Ash Blast needs a supported spherical material using the shared flow texture.");
            var telegraph = (Material)presentation.FindProperty("telegraphMaterial").objectReferenceValue;
            Check(telegraph.shader.name == "ContractSlayers/Ash Ground Telegraph" &&
                telegraph.shader.isSupported && !ShaderUtil.ShaderHasError(telegraph.shader) &&
                telegraph.GetTexture("_FlowNoise") == noise && telegraph.renderQueue < ground.renderQueue,
                "Guardian danger marks must use the dedicated URP shader and shared ash texture beneath decorative effects.");
            var meshes = eruption.GetComponentsInChildren<MeshFilter>(true);
            Check(!eruption.gameObject.activeSelf && !wave.gameObject.activeSelf && meshes.Length == 4 &&
                meshes.All(m => m.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0)) &&
                meshes.Sum(m => (int)m.sharedMesh.GetIndexCount(0) / 3) <= 2500,
                "Eruption needs three UV-mapped flame meshes and a bounded heat veil, disabled outside its window.");
        }

        private static void CheckAttackPlacement(string path, BossCombatDefinition data)
        {
            var scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var arena = ExpeditionScene.RequireContext(scene);
                var origin = arena.BossSpawn.position;
                arena.ArenaGate.enabled = true;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossSetup.PrefabPath);
                var boss = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, scene)).GetComponent<BossController>();
                var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var plan = typeof(BossController).GetMethod("PlanAshGroundHazards", flags);
                var points = (Vector3[])typeof(BossController).GetField("plannedAshGroundPoints", flags).GetValue(boss);
                var physics = scene.GetPhysicsScene();
                boss.transform.position = origin;
                Physics.SyncTransforms();

                var serialized = new SerializedObject(boss);
                var attackHitbox = (MeleeHitbox)serialized.FindProperty("ashHitbox").objectReferenceValue;
                var phaseHitbox = (MeleeHitbox)serialized.FindProperty("terrainHitbox").objectReferenceValue;
                Check(phaseHitbox != null && phaseHitbox != attackHitbox && phaseHitbox.Team == attackHitbox.Team &&
                    new SerializedObject(phaseHitbox).FindProperty("collisionMask").intValue ==
                    new SerializedObject(attackHitbox).FindProperty("collisionMask").intValue,
                    "Arena columns need a separate strike registry with the original eruption's collision layers.");

                var eruption = data.Ash.Move(BossPattern.AshEruption).Attack;
                float radius = eruption.Range;
                var threshold = arena.Threshold.bounds.center;
                var inward = Vector3.ProjectOnPlane(threshold - arena.HunterSpawn.position, Vector3.up).normalized;
                var before = default(Vector3);
                bool reachedCenter = false;
                for (int seed = 0; seed < 64; seed++)
                {
                    int wanted = 40 + seed % 11;
                    int count = (int)plan.Invoke(boss, new object[] { physics, arena, radius, wanted, seed, 0f });
                    Check(count == wanted && points[0] != before,
                        $"A seeded eruption must place all {wanted} columns. Seed {seed} placed {count}.");
                    CheckGroundCircles(points, count, radius, threshold, inward);
                    before = points[0];
                    reachedCenter |= points.Take(count).Any(point => Vector3.Distance(point, origin) < radius);
                }
                Check(reachedCenter, "The center of the arena must be eligible for eruption fields.");
                CheckColumnTiming(data, eruption, origin);

                const float extraRadius = 2.65f;
                float exclusion = data.Ash.Move(BossPattern.AshBlast).Attack.Range + extraRadius + .8f;
                var openLanes = typeof(BossController).GetMethod("OpenAshRadialLanes", flags, null,
                    new[] { typeof(PhysicsScene), typeof(Vector3), typeof(float), typeof(float) }, null);
                foreach (var offset in new[] { Vector3.zero, new Vector3(-9, 0, -8), new Vector3(9, 0, 7) })
                {
                    boss.transform.position = origin + offset;
                    for (int wanted = 5; wanted <= 9; wanted++)
                    {
                        bool reachedTotal = false;
                        for (int seed = 0; seed < 16; seed++)
                        {
                            int count = (int)plan.Invoke(boss, new object[] { physics, arena, extraRadius, wanted, seed, exclusion });
                            Check(count >= 5 && count <= wanted && points.Take(count).All(point =>
                                Vector3.Distance(point, boss.transform.position) >= exclusion - .01f &&
                                (int)openLanes.Invoke(boss, new object[] { physics, point, extraRadius + .75f, origin.y }) == 8),
                                "Extra blasts must fit inside the courtyard without overlapping the central blast.");
                            CheckGroundCircles(points, count, extraRadius, threshold, inward);
                            reachedTotal |= count == wanted;
                        }
                        Check(reachedTotal, $"The layout must support {wanted + 1} total blasts at {offset}.");
                    }
                }

                CheckTravellingAttacks(boss, arena, data);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void CheckGroundCircles(Vector3[] points, int count, float radius, Vector3 threshold, Vector3 inward)
        {
            for (int i = 0; i < count; i++)
            {
                Check(Vector3.Dot(points[i] - threshold, inward) >= radius + .49f, "Ground attacks must leave the entry clear.");
                for (int j = 0; j < i; j++)
                    Check(Vector3.Distance(points[i], points[j]) >= radius * 2 + .79f,
                        "Ground attacks must leave gaps between neighboring circles.");
            }
        }

        private static void CheckColumnTiming(BossCombatDefinition data, AttackDefinition eruption, Vector3 center)
        {
            var plan = typeof(BossController).GetMethod("PhaseColumnVolume",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            const int warning = 100;
            foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
                foreach (var (phase, timing) in new[] { (1, eruption.Timing), (2, eruption.Timing),
                    (2, data.StrikeTiming(BossPattern.AshEruption, 0, 2)) })
                    for (int index = 0; index < 50; index++)
                    {
                        var volume = (ElementalVolume)plan.Invoke(null, new object[] { center, eruption.Range, timing, warning, index, phase, delta });
                        int expected = warning + CombatRules.Ticks(timing.Windup, delta) +
                            (phase == 2 ? index * CombatRules.Ticks(.1f, delta) : index / 2 * CombatRules.Ticks(.28f, delta));
                        Check(volume.StartTick == expected && !volume.Active(expected - 1) && volume.Active(expected) &&
                            volume.EndTick == expected + CombatRules.Ticks(timing.Active, delta) && !volume.Active(volume.EndTick) &&
                            volume.Size == Vector2.one * eruption.Range * 2 && volume.Origin == center,
                            "Individual phase II columns must be staggered by 0.1 s and strike inside their displayed windows.");
                    }
        }

        private static void CheckTravellingAttacks(BossController boss, ExpeditionScene arena, BossCombatDefinition data)
        {
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var physics = arena.gameObject.scene.GetPhysicsScene();
            var origin = arena.BossSpawn.position;
            var planLanes = typeof(BossController).GetMethod("PlanAshLanes", flags);
            var ends = (Vector3[])typeof(BossController).GetField("plannedAshLaneEnds", flags).GetValue(boss);
            var rotation = Quaternion.Euler(0, 25, 0);
            boss.transform.SetPositionAndRotation(origin, rotation);
            var cut = data.Ash.Move(BossPattern.AshCut);
            Check((bool)planLanes.Invoke(boss, new object[] { physics, arena, cut }) &&
                arena.AreHuntersInsideArena(ends.Take(10).ToArray()), "All ten radial waves need traversable lanes and a gap.");
            var trail = data.Ash.Move(BossPattern.BurningTrail);
            Check(trail.Attack.Timing.Windup < 1.04f && (bool)planLanes.Invoke(boss, new object[] { physics, arena, trail }),
                "The faster trail must still find three legal paths.");
            for (int lane = 0; lane < 3; lane++)
                Check(Mathf.Abs(Vector3.SignedAngle(rotation * Vector3.forward, ends[lane] - origin, Vector3.up) -
                    (lane == 1 ? -38 : lane == 2 ? 38 : 0)) < .01f, "Trail paths must follow the front and both diagonals.");

            var rush = data.Ash.Move(BossPattern.BurningRush);
            var planRush = typeof(BossController).GetMethod("PlanAshRush", flags);
            var destination = typeof(BossController).GetField("plannedAshRushEnd", flags);
            var direction = typeof(BossController).GetField("plannedAshRushFacing", flags);
            foreach (var target in new[] { origin + Vector3.forward * 4, origin + new Vector3(12, 0, -8) })
            {
                boss.transform.SetPositionAndRotation(origin, rotation);
                for (int pass = 0; pass < 5; pass++)
                {
                    Check((bool)planRush.Invoke(boss, new object[] { physics, arena, rush, target }),
                        "A standing target, including near the edge, must admit five consecutive rush routes.");
                    var end = (Vector3)destination.GetValue(boss);
                    var facing = (Quaternion)direction.GetValue(boss);
                    Check((end - boss.transform.position).sqrMagnitude >= 4 && arena.AreHuntersInsideArena(new[] { end }) &&
                        Vector3.Angle(facing * Vector3.forward, end - boss.transform.position) < .01f,
                        "Each new rush needs actual travel along its announced facing.");
                    boss.transform.SetPositionAndRotation(end, facing);
                }
            }
        }

        private static void CheckBladeFire(SerializedObject presentation, SkinnedMeshRenderer sword)
        {
            Check(sword != null, "The Guardian sword must use the animated rig.");
            int socket = Array.FindIndex(sword.bones, bone => bone != null && bone.name == "SwordSocket");
            Check(socket >= 0 && sword.sharedMesh.boneWeights.All(w => w.boneIndex0 == socket && Mathf.Approximately(w.weight0, 1)),
                "The trailing embers and flame mesh must follow the rigid sword socket.");
            var fire = (MeshRenderer)presentation.FindProperty("bladeFire").objectReferenceValue;
            var heel = (Transform)presentation.FindProperty("bladeHeel").objectReferenceValue;
            var tip = (Transform)presentation.FindProperty("bladeTip").objectReferenceValue;
            var mesh = fire.GetComponent<MeshFilter>().sharedMesh;
            var material = fire.sharedMaterial;
            Check(fire.transform.parent == sword.bones[socket] && heel.parent == fire.transform.parent && tip.parent == fire.transform.parent &&
                !fire.enabled && fire.gameObject.activeSelf && fire.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off &&
                fire.GetComponentInChildren<Collider>(true) == null && fire.GetComponentInChildren<NetworkObject>(true) == null,
                "The cosmetic flame and both blade endpoints must follow the rigid sword socket.");
            Check(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0) &&
                mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color) && mesh.subMeshCount == 1 && mesh.GetIndexCount(0) <= 4800 &&
                material.GetTexture("_FlowNoise") != null && material.shader.isSupported && !ShaderUtil.ShaderHasError(material.shader),
                "The flame needs one animated URP material and a bounded mesh with flow UVs.");

            Vector3 blade = tip.position - heel.position;
            Vector3 axis = blade.normalized;
            var bounds = mesh.bounds;
            Vector3 front = fire.transform.TransformPoint(new Vector3(bounds.center.x, bounds.center.y, bounds.min.z));
            Vector3 back = fire.transform.TransformPoint(new Vector3(bounds.center.x, bounds.center.y, bounds.max.z));
            Check(blade.magnitude > 1 && blade.magnitude < 1.4f &&
                Vector3.Dot(back - heel.position, axis) >= -.08f && Vector3.Dot(back - heel.position, axis) < 0 &&
                Vector3.Dot(front - tip.position, axis) > 0 && Vector3.Dot(front - tip.position, axis) < .14f,
                "The flame must follow the segment from the guard to the sword point.");
        }

        private static void CheckArena(string path, BossCombatDefinition data)
        {
            Check(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == path), "Patio must remain in the existing scene list.");
            var previous = SceneManager.GetActiveScene();
            var scene = SceneManager.GetSceneByPath(path);
            bool existing = scene.IsValid() && scene.isLoaded;
            if (!existing) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var context = ExpeditionScene.RequireContext(scene);
                Check(context.BossSpawn != null && context.Threshold.isTrigger && !context.ArenaGate.enabled &&
                    !context.IsAtThreshold(context.HunterSpawn.position) && context.IsAtThreshold(context.Threshold.bounds.center - Vector3.up), "Spawn must be safe, with a separate encounter threshold.");
                var center = context.BossSpawn.position + context.BossSpawn.forward * (data.AshSize.y * .5f + .8f);
                foreach (int sign in new[] { -1, 1 })
                {
                    var side = center + context.BossSpawn.right * (sign * (data.AshSize.x * .5f + .5f));
                    Check(!BossRules.InsideAsh(side, center, context.BossSpawn.rotation, data.AshSize), "Both sides must lie outside the damaging strip.");
                }
            }
            finally
            {
                if (!existing) EditorSceneManager.CloseScene(scene, true);
                SceneManager.SetActiveScene(previous);
            }
        }

        private static void CheckLateralCover()
        {
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BossSetup.PrefabPath));
                SceneManager.MoveGameObjectToScene(root, scene);
                root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                BoxCollider Wall(float x)
                {
                    var wall = new GameObject("Lane Wall");
                    SceneManager.MoveGameObjectToScene(wall, scene);
                    wall.transform.position = new Vector3(x, 1, 3.8f);
                    var collider = wall.AddComponent<BoxCollider>();
                    collider.size = new Vector3(.2f, 2, 12);
                    return collider;
                }
                var right = Wall(1.5f);
                var left = Wall(-1.5f);
                var floorObject = new GameObject("Lane Floor");
                SceneManager.MoveGameObjectToScene(floorObject, scene);
                floorObject.transform.position = new Vector3(0, -.5f, 4);
                var floor = floorObject.AddComponent<BoxCollider>();
                floor.size = new Vector3(10, 1, 14);
                var method = typeof(BossController).GetMethod("HasAshLaneExit", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var inputs = new object[] { scene.GetPhysicsScene(), Vector3.zero, Vector3.forward * 8, Vector3.right * 2 };
                Physics.SyncTransforms();
                Check(!(bool)method.Invoke(root.GetComponent<BossController>(), inputs), "Reject a travelling attack when terrain closes both lateral exits.");
                right.enabled = false; Physics.SyncTransforms();
                Check((bool)method.Invoke(root.GetComponent<BossController>(), inputs), "One continuous exit is enough for a travelling attack.");
                left.enabled = false; Physics.SyncTransforms();
                Check((bool)method.Invoke(root.GetComponent<BossController>(), inputs), "Open ground permits both exit lanes.");
                floor.enabled = false; Physics.SyncTransforms();
                Check(!(bool)method.Invoke(root.GetComponent<BossController>(), inputs), "An exit without walkable ground is unsafe.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); SceneManager.SetActiveScene(previous); }
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}

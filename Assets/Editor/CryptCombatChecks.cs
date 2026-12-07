using System;
using System.Linq;
using System.Reflection;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ContractSlayers.Editor
{
    public static class CryptCombatChecks
    {
        [MenuItem("Contract Slayers/Validate Crypt combat (Edit Mode)")]
        public static void Run()
        {
            MonolithCombatSetup.RequireEditMode();
            var definition = CryptCombatSetup.Load<BossCombatDefinition>(FinalBossSetup.ExecutionerData);
            CheckRules(definition);
            CheckAssets(definition.Crypt);
            CheckArenaHazards(definition.Crypt);
            CheckAnimation(definition);
            Debug.Log("Crypt combat: PASS - attack batches, hand placement, lane reach and cover, soul paths, selection, animation and Fusion bindings. Edit Mode only.");
        }

        private static void CheckRules(BossCombatDefinition definition)
        {
            var crypt = definition.Crypt;
            Check(definition.Variant == BossVariant.Executioner && definition.Boss.MaxHealth == 2850 &&
                !BossRules.ShouldTransition(1426, 2850, 1) && BossRules.ShouldTransition(1425, 2850, 1) &&
                !BossRules.ShouldTransition(1425, 2850, 2), "The pact begins once at half health.");
            var moves = definition.Tactics.Moves;
            foreach (var move in new[] { BossPattern.CryptEchoes, BossPattern.CryptCircle, BossPattern.CryptSentence,
                BossPattern.CryptReplay, BossPattern.CryptRiposte })
                Check(moves.Any(entry => entry.Pattern == move), "Shared arsenal includes " + move);
            Check(crypt.StepThrust.Parryable && !crypt.StepThrust.Unblockable && crypt.StepThrust.Damage == definition.Thrust.Damage &&
                crypt.Hands.Unblockable && crypt.Sentence.Unblockable && !crypt.Echo.Parryable && !crypt.Echo.Unblockable &&
                crypt.Soul.IsArea && !crypt.Soul.Unblockable && crypt.Wave.IsArea && !crypt.Wave.Unblockable, "Shared defense flags.");
            Check(crypt.Feint.Timing.Windup > definition.Overhead.Timing.Windup &&
                definition.ActionPattern(BossPattern.CryptReplay, 1) == BossPattern.Sweep &&
                definition.ActionPattern(BossPattern.CryptRiposte, 0) == BossPattern.Combo &&
                definition.ActionPattern(BossPattern.CryptRiposte, 1) == BossPattern.Thrust &&
                definition.Strikes(BossPattern.CryptFeint) == 2 && definition.Strikes(BossPattern.CryptRiposte) == 2,
                "The feint and new branches retain separate windups and recovery.");
            Check(!CryptCombat.ShouldInterrupt(16, 20, 37) && CryptCombat.ShouldInterrupt(17, 20, 37) &&
                !CryptCombat.ShouldInterrupt(37, 0, 37), "Only effective posture during the charge can interrupt it.");
            Check(!CryptCombat.HasSpace(Vector3.zero, new Vector3(1.25f, 3, 0), 1.4f) &&
                CryptCombat.HasSpace(Vector3.zero, new Vector3(1.45f, .1f, 0), 1.4f), "Landing checks planar hunter clearance.");
            Check(crypt.MaxSummons == 6 && crypt.LegionSpeed > 1 && crypt.SummonLifetime < crypt.CircleLifetime &&
                crypt.CircleLifetime < moves.Single(move => move.Pattern == BossPattern.CryptCircle).Cooldown &&
                crypt.LinkedDamage > 1 && crypt.LinkedSpeed > 1 && crypt.LinkedIncomingDamage < 1 &&
                crypt.WeakenDamage > 1 && crypt.WeakenPosture > 1 && crypt.SoulSpeed > 3.45f && crypt.SoulLifetime <= 4 &&
                crypt.SlowSpeedMultiplier < 1 && crypt.SlowDuration > 0, "Bounded minions, source, homing and slow with measurable buffs.");
            CheckBatch(CryptCombat.MinLegion, crypt.MaxSummons, 4, 6);
            CheckBatch(CryptCombat.MinSteps, definition.Strikes(BossPattern.CryptStep), 3, 4);
            CheckBatch(CryptCombat.MinEchoes, CryptCombat.MaxEchoes, 5, 6);
            CheckBatch(CryptCombat.MinSouls, CryptCombat.HazardCapacity, 10, 15);
            CheckBatch(CryptCombat.MinHands, CryptCombat.HandCapacity, 50, 65);
            foreach (int count in new[] { 3, 4 })
            {
                Check(definition.VariableStrikes(BossPattern.CryptStep) && Enumerable.Range(0, count - 1).All(step =>
                    definition.Recovery(BossPattern.CryptStep, step, count) < .3f) &&
                    definition.Recovery(BossPattern.CryptStep, count - 1, count) == crypt.StepThrust.Timing.Recovery,
                    "Each spectral step leads quickly into the next, followed by the closing punish window.");
            }
            foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                int landing = CombatRules.Ticks(crypt.StepReappearTime, delta);
                float reaction = (CombatRules.Ticks(crypt.StepThrust.Timing.Windup, delta) - landing) * delta;
                Check(landing * delta is >= .38f and <= .45f && reaction is >= .29f and <= .38f,
                    "Smoke warns each landing and the visible Executioner gives a short reaction before contact.");
                Check(crypt.EchoWarning < .5f && crypt.EchoInterval < .5f &&
                    CombatRules.Ticks(crypt.EchoInterval, delta) > CombatRules.Ticks(crypt.Echo.Timing.Active, delta),
                    "The dedicated echo attack is faster and its impact windows stay separate.");
                int interval = CombatRules.Ticks(CryptCombat.PhaseHandInterval, delta);
                Check(Mathf.Abs(interval * delta - .1f) < .0001f &&
                    CryptCombat.HandReleaseTick(100, 64, interval) == 100 + 64 * interval,
                    "The phase schedules all 65 hand releases at a tenth of a second apart.");
            }

            var facing = Quaternion.Euler(0, 23, 0);
            var diagonals = new[] { 0, -45, 45, -135, 135 };
            var lanes = Enumerable.Range(0, CryptCombat.LaneCount).Select(i => CryptCombat.LaneRotation(facing, i)).ToArray();
            Check(lanes.Length == diagonals.Length && lanes.Where((lane, i) =>
                Quaternion.Angle(lane, facing * Quaternion.Euler(0, diagonals[i], 0)) < .05f).Count() == 5,
                "The wave and Sentence both use one forward lane and four diagonal lanes.");
            float swingReach = definition.Attack(BossPattern.CryptWave, 0).Range;
            float sentenceRange = crypt.Sentence.Range;
            Check(sentenceRange == 25 && Mathf.Approximately(crypt.Sentence.Timing.Windup, 1.9f) &&
                Mathf.Approximately(crypt.Sentence.Timing.Recovery, 2.5f), "Sentence warns for 1.9 seconds and keeps its punish window.");
            Check(crypt.WaveReach(0, swingReach) == 25 && definition.AshSize.y == 25 &&
                Enumerable.Range(1, 4).All(i => crypt.WaveReach(i, swingReach) < 25), "Wave and strip footprints retain their authored reach.");
            var gap = facing * Vector3.right * 3.8f;
            var size = new Vector2(CryptCombat.SentenceWidth, sentenceRange);
            foreach (var lane in lanes)
            {
                var center = lane * Vector3.forward * (sentenceRange * .5f);
                Check(!crypt.Sentence.IsArea && BossRules.InsideAsh(lane * Vector3.forward * 24.9f, center, lane, size) &&
                    !BossRules.InsideAsh(gap, center, lane, size), "All five Sentence lanes reach 25 m and leave a lateral dodge route.");
            }
            var ultimate = moves.Single(move => move.Pattern == BossPattern.CryptSentence);
            var clear = new BossAttackContext(20, 55, 0, 1, 1, true, false, true, false);
            foreach (var phase in definition.Tactics.Phases)
                Check(BossTacticsRules.ContextWeight(ultimate, clear, phase) > 0 &&
                    BossTacticsRules.FitsPressure(phase.PressureBudget(1), 0, BossThreat.None, ultimate) &&
                    !BossTacticsRules.FitsPressure(phase.PressureBudget(1), 1, BossThreat.Projectile, ultimate),
                    "Sentence can open at range in either phase and waits for other active attacks to end.");
            Check(BossTacticsRules.Pick(new[] { 10f, 1f }, 0, 1) == 1 && BossTacticsRules.Pick(new[] { 10f, 0f }, 0, 1) == 0,
                "Priority selects the first clean Sentence and leaves an invalid candidate out.");
            Check(Enumerable.Range(0, CryptCombat.MaxEchoes).Select(i => CryptCombat.EchoSector(0, i)).Distinct().Count() == 6,
                "A series of echoes prefers a different side of the hunter for each arrival.");
            CheckSoulPaths(crypt);
        }

        private static void CheckSoulPaths(CryptCombat crypt)
        {
            const float delta = 1f / 60;
            int count = CryptCombat.HazardCapacity;
            Vector3 center = Vector3.forward * 6.4f;
            var positions = Enumerable.Range(0, count).Select(i => CryptCombat.SoulSpawnOffset(Vector3.forward, i, count, 723)).ToArray();
            Check(positions.All(point => point.magnitude is >= 2.74f and <= 4.06f) &&
                positions.Max(point => point.magnitude) - positions.Min(point => point.magnitude) > .8f,
                "The open ground layout scatters souls at varied distances farther from the boss.");
            var headings = positions.Select((point, i) => CryptCombat.SoulLaunch((center - point).normalized, 100 + i * 12, i)).ToArray();
            var closest = Enumerable.Repeat(float.PositiveInfinity, positions.Length).ToArray();
            for (int tick = 0; tick < CombatRules.Ticks(crypt.SoulLifetime, delta); tick++)
            {
                float age = tick * delta;
                var hunter = center + Vector3.right * (Mathf.Sin(age * 2) * .9f);
                for (int i = 0; i < positions.Length; i++)
                {
                    headings[i] = crypt.SteerSoul(headings[i], hunter - positions[i], age, 100 + i * 12, i, delta);
                    positions[i] += headings[i] * (crypt.SoulSpeed * delta);
                    closest[i] = Mathf.Min(closest[i], Vector3.Distance(positions[i], hunter));
                }
                if (tick == 45) Check(positions.Min(point => point.x) < -.8f && positions.Max(point => point.x) > 1.1f,
                    "Souls spread into both flanks before converging on a moving hunter.");
            }
            Check(closest.Count(distance => distance < .65f) >= 10, "Divergent trajectories retain their pursuit of a moving hunter.");
        }

        private static void CheckBatch(int min, int max, int expectedMin, int expectedMax)
        {
            var counts = Enumerable.Range(0, 101).Select(i => CryptCombat.BatchCount(i * .01f, min, max)).Distinct();
            Check(counts.SequenceEqual(Enumerable.Range(expectedMin, expectedMax - expectedMin + 1)),
                $"Batch covers every count from {expectedMin} to {expectedMax}.");
        }

        private static void CheckArenaHazards(CryptCombat crypt)
        {
            var stage = EditorSceneManager.OpenPreviewScene("Assets/00_Scenes/Arenas/Crypt.unity");
            try
            {
                var arena = ExpeditionScene.RequireContext(stage);
                Physics.SyncTransforms();
                var physics = stage.GetPhysicsScene();
                var boss = CryptCombatSetup.Load<GameObject>(FinalBossSetup.ExecutionerPrefab).GetComponent<BossController>();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var plan = typeof(BossController).GetMethod("PlanCryptHands", flags);
                var points = (Vector3[])typeof(BossController).GetField("plannedCryptHands", flags).GetValue(boss);
                var randomStarts = new System.Collections.Generic.HashSet<Vector3>();
                for (int i = 0; i < 64; i++)
                {
                    int wanted = 50 + i % 16;
                    bool aimed = i / 16 % 2 == 0;
                    Vector3? focus = aimed ? arena.BossSpawn.position : null;
                    int seed = (i * 197371 + 83) & 0xFFFFFF;
                    int count = (int)plan.Invoke(boss, new object[] { physics, arena, wanted, seed, focus });
                    Check(count == wanted, $"Crypt hand batch {seed} placed {count} of {wanted}.");
                    if (aimed) Check(Vector3.Distance(points[0], focus.Value) < .1f, "The cast warns at its selected target point first.");
                    else randomStarts.Add(points[0]);
                    for (int j = 0; j < count; j++)
                    {
                        Check(arena.AreHuntersInsideArena(new[] { points[j] }) &&
                            physics.Raycast(points[j] + Vector3.up * .2f, Vector3.down, .35f, 1, QueryTriggerInteraction.Ignore),
                            "Hands stay on walkable-height ground inside the arena.");
                        for (int k = 0; k < j; k++)
                            Check(CryptCombat.HasSpace(points[j], points[k], crypt.HandRadius * 2 + .34f),
                                "Neighboring hands leave a gap between danger circles.");
                    }
                }
                Check(randomStarts.Count > 25, "Phase hands begin at varied positions.");

                var reach = typeof(BossController).GetMethod("CryptGroundReach", flags);
                var spawn = arena.BossSpawn.position;
                float longest = 0, shortest = CryptCombat.LongLaneReach;
                for (int x = -12; x <= 12; x += 6)
                for (int z = -12; z <= 12; z += 6)
                {
                    var start = spawn + new Vector3(x, 0, z);
                    if (!arena.AreHuntersInsideArena(new[] { start })) continue;
                    for (int side = 0; side < 8; side++)
                    {
                        var direction = Quaternion.Euler(0, side * 45, 0) * Vector3.forward;
                        float length = (float)reach.Invoke(boss, new object[] { physics, arena, start, direction, 25f, spawn.y });
                        longest = Mathf.Max(longest, length);
                        shortest = Mathf.Min(shortest, length);
                    }
                }
                Check(Mathf.Approximately(longest, 25) && shortest < 8,
                    $"Crypt lanes reach 25 m in open ground and stop against cover. Observed range {shortest:F2}–{longest:F2} m.");
                CheckArenaSoulSpawns(boss, arena, physics);
            }
            finally { EditorSceneManager.ClosePreviewScene(stage); }
        }

        private static void CheckArenaSoulSpawns(BossController boss, ExpeditionScene arena, PhysicsScene physics)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var plan = typeof(BossController).GetMethod("PlanCryptSoulOrigins", flags);
            var origins = (Vector3[])typeof(BossController).GetField("plannedCryptSouls", flags).GetValue(boss);
            var center = arena.BossSpawn.position;
            foreach (var origin in new[] { center, center + Vector3.right * 16, center - Vector3.forward * 16 })
            for (int i = 0; i < 12; i++)
            {
                int wanted = CryptCombat.HazardCapacity;
                int count = (int)plan.Invoke(boss, new object[] { physics, arena, origin, Vector3.forward, wanted, i * 971 + 17 });
                Check(count >= CryptCombat.MinSouls && count <= wanted &&
                    (origin != center || count == wanted && origins.Take(count).Count(point => Vector3.Distance(point, origin) > 2.7f) >= 12),
                    $"Soul batch fits a dispersed group near {origin}. Placed {count} of {wanted}.");
                Check(arena.AreHuntersInsideArena(origins.Take(count).ToArray()), "Soul spawns stay inside the Crypt when space is tight.");
                for (int j = 0; j < count; j++)
                    for (int k = 0; k < j; k++)
                        Check(CryptCombat.HasSpace(origins[j], origins[k], .85f), "Soul spawns have separate footprints.");
            }
        }

        private static void CheckAssets(CryptCombat crypt)
        {
            var prefab = CryptCombatSetup.Load<GameObject>(FinalBossSetup.ExecutionerPrefab);
            var boss = prefab.GetComponent<BossController>();
            var network = prefab.GetComponent<NetworkObject>();
            var damageSlots = new SerializedObject(boss).FindProperty("cryptHitboxes");
            Check(damageSlots.arraySize == CryptCombat.DamageSlotCount &&
                new SerializedObject(boss).FindProperty("cryptBody").objectReferenceValue is CapsuleCollider, "Boss damage slots and body.");
            for (int i = 0; i < damageSlots.arraySize; i++)
                Check(damageSlots.GetArrayElementAtIndex(i).objectReferenceValue is MeleeHitbox box && box.Team == CombatTeam.Enemies &&
                    network.NetworkedBehaviours.Contains(box), "Each hazard owns a baked enemy hit ledger.");
            var markers = new SerializedObject(prefab.GetComponent<CryptMarkers>());
            Check(markers.FindProperty("body").arraySize >= 1, "The teleport body has prefab bindings.");
            foreach (var name in new[] { "echo", "soul", "debris" })
                Check(markers.FindProperty(name).objectReferenceValue is GameObject model &&
                    model.GetComponentInChildren<Renderer>() != null &&
                    model.GetComponentInChildren<Collider>() == null && model.GetComponentInChildren<NetworkObject>() == null,
                    "Pooled, nonblocking model for " + name);
            var hands = markers.FindProperty("hands");
            Check(hands.arraySize == 3 && Enumerable.Range(0, hands.arraySize)
                .Select(i => hands.GetArrayElementAtIndex(i).objectReferenceValue).Distinct().Count() == 3, "Three different hand meshes.");
            Check(crypt.Skeletons.Length == 2 && crypt.Skeletons.Distinct().Count() == 2, "Two armed skeleton variants.");
            foreach (var summon in crypt.Skeletons)
            {
                CheckRegistered<EncounterSummon>(summon);
                Check(summon.GetComponent<CapsuleCollider>() != null && summon.GetComponent<MeleeHitbox>().Team == CombatTeam.Enemies &&
                    summon.GetComponentsInChildren<SkinnedMeshRenderer>().Length == 1 &&
                    summon.GetComponentInChildren<CryptSkeletonVisual>().IsConfigured &&
                    new SerializedObject(summon.GetComponent<EncounterSummon>()).FindProperty("warning").objectReferenceValue is LineRenderer,
                    "Armed skeletons have one rigged mesh and their original melee warning.");
            }
            CheckRegistered<EncounterFocus>(crypt.Focus);
            Check(crypt.Focus.GetComponent<BoxCollider>() != null &&
                new SerializedObject(crypt.Focus.GetComponent<EncounterFocus>()).FindProperty("circle").objectReferenceValue is Transform circle &&
                circle.GetComponentInChildren<MeshFilter>()?.sharedMesh != null, "A hittable source owns the imported ritual geometry.");
            var stage = EditorSceneManager.NewPreviewScene();
            try
            {
                var contacts = crypt.Skeletons.Select(summon => CheckLegion(summon, stage)).ToArray();
                Check(Mathf.Abs(contacts[0] - contacts[1]) > .50f, "Sword and axe have distinct contact heights.");
                CheckProp(crypt.Focus.gameObject, stage, "Core");
                CheckProp(markers.FindProperty("soul").objectReferenceValue as GameObject, stage, "Jaw");
                for (int i = 0; i < hands.arraySize; i++)
                    CheckProp(hands.GetArrayElementAtIndex(i).objectReferenceValue as GameObject, stage, "Digit3Curl");
                var handPose = typeof(CryptMarkers).GetMethod("HandPose", BindingFlags.Static | BindingFlags.NonPublic);
                float active = crypt.Hands.Timing.Active;
                float Sample(float time) => (float)handPose.Invoke(null, new object[] { time, active });
                Check(Sample(0) == 0 && Mathf.Abs(Sample(active) - .38f) < .001f &&
                    Mathf.Abs(Sample(active + CryptCombat.HandTail) - 1) < .001f, "The hands grasp during the authoritative active window, then retract.");
                var echo = (GameObject)PrefabUtility.InstantiatePrefab(
                    markers.FindProperty("echo").objectReferenceValue, stage);
                CheckEcho(echo);
            }
            finally { EditorSceneManager.ClosePreviewScene(stage); }
        }

        private static float CheckLegion(NetworkObject prefab, UnityEngine.SceneManagement.Scene stage)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, stage);
            var animator = instance.GetComponentInChildren<Animator>();
            var model = animator.gameObject;
            var nodes = model.GetComponentsInChildren<Transform>().ToDictionary(t => t.name);
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            var clips = animator.runtimeAnimatorController.animationClips.ToDictionary(clip => clip.name);
            Check(clips.Count == 9 && animator.avatar.isValid && !animator.applyRootMotion &&
                skin.bones.Length >= 18 && skin.sharedMaterials.Length <= 8 && model.GetComponentInChildren<Collider>() == null &&
                nodes["StrikeTip"].parent == nodes["Right_Hand"], "The legion uses meter-scale skinning and a bone-mounted weapon.");
            var strike = clips["Strike"];
            Check(Mathf.Abs(MonolithVisuals.EventTime(strike, CryptAnimations.ContactEvent, -1) - CryptSkeletonVisual.Contact) < .015f &&
                Mathf.Abs(MonolithVisuals.EventTime(strike, CryptAnimations.RecoveryEvent, -1) - CryptSkeletonVisual.Recovery) < .015f,
                "The imported skeleton swing has contact and recovery markers.");
            var summon = instance.GetComponent<EncounterSummon>();
            var settings = new SerializedObject(summon);
            var timing = new ActionTiming
            {
                Windup = settings.FindProperty("attack.Timing.Windup").floatValue,
                Active = settings.FindProperty("attack.Timing.Active").floatValue,
                Recovery = settings.FindProperty("attack.Timing.Recovery").floatValue
            };
            foreach (int hz in new[] { 30, 60, 120 })
            {
                float delta = 1f / hz;
                int first = CombatRules.Ticks(timing.Windup, delta);
                int exit = first + CombatRules.Ticks(timing.Active, delta);
                Check(Mathf.Approximately(CryptSkeletonVisual.StrikePose(timing, first, delta), CryptSkeletonVisual.Contact) &&
                    CryptSkeletonVisual.StrikePose(timing, first - 1, delta) < CryptSkeletonVisual.Contact &&
                    Mathf.Approximately(CryptSkeletonVisual.StrikePose(timing, exit, delta), CryptSkeletonVisual.Recovery),
                    "Skeleton weapon contact lines up with the authoritative hit window.");
            }
            var origin = model.transform.localPosition;
            float scale = model.transform.lossyScale.x;
            var left = nodes["Left_Foot"];
            var right = nodes["Right_Foot"];
            CheckGait(clips["Run"], model, left, right, Vector3.forward * (CryptSkeletonVisual.AdvanceStride * scale), 18);
            CheckGait(clips["SideLeft"], model, left, right, (-Vector3.right + .10f * Vector3.forward) * (CryptSkeletonVisual.SideStride * scale), 10);
            CheckGait(clips["SideRight"], model, left, right, (Vector3.right + .10f * Vector3.forward) * (CryptSkeletonVisual.SideStride * scale), 10);
            clips["Idle"].SampleAnimation(model, 0);
            var baked = new Mesh();
            try
            {
                skin.BakeMesh(baked, useScale: true);
                var vertices = baked.vertices;
                var bounds = new Bounds(skin.transform.TransformPoint(vertices[0]), Vector3.zero);
                foreach (var vertex in vertices) bounds.Encapsulate(skin.transform.TransformPoint(vertex));
                Check(bounds.min.y is >= -.04f and < .14f && bounds.max.y is > 1.65f and < 2.3f &&
                    bounds.size.x > .56f, "The legion has a grounded combat silhouette at meter scale.");
            }
            finally { UnityEngine.Object.DestroyImmediate(baked); }
            var head = nodes["Head"].position;
            clips["Fall"].SampleAnimation(model, clips["Fall"].length * .92f);
            Check(nodes["Head"].position.y < head.y - .45f, "The death clip visibly collapses the skeleton.");
            strike.SampleAnimation(model, strike.length * CryptSkeletonVisual.Contact);
            var blade = nodes["StrikeTip"].position;
            Check(blade.z is > .55f and < 1.7f && Vector3.Distance(origin, model.transform.localPosition) < .001f,
                "The weapon reaches the announced sector while the simulation root stays fixed.");
            return blade.y;
        }

        private static void CheckProp(GameObject prefab, UnityEngine.SceneManagement.Scene stage, string movingPart)
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, stage);
            var prop = root.GetComponentInChildren<CryptPropVisual>();
            Check(prop != null && prop.IsConfigured && !prop.GetComponent<Animator>().enabled &&
                prop.GetComponentInChildren<SkinnedMeshRenderer>() != null, "The hazard uses a manually sampled pose.");
            var part = prop.GetComponentsInChildren<Transform>().Single(t => t.name == movingPart);
            var clip = new SerializedObject(prop).FindProperty("clip").objectReferenceValue as AnimationClip;
            clip.SampleAnimation(prop.gameObject, 0);
            var start = part.localRotation;
            clip.SampleAnimation(prop.gameObject, clip.length * (movingPart == "Jaw" ? .48f : .28f));
            Check(Quaternion.Angle(start, part.localRotation) > 15, "The intended hazard part articulates for " + prefab.name);
        }

        private static void CheckEcho(GameObject echo)
        {
            var skins = echo.GetComponentsInChildren<SkinnedMeshRenderer>();
            Check(echo.GetComponentInChildren<Animator>() == null && skins.Length == 1 &&
                skins.All(skin => skin.enabled && skin.bones.Length > 0 && skin.bones.All(bone => bone != null && bone.IsChildOf(echo.transform))),
                "The echo stands in a fixed pose with its complete rig, body and weapon.");
            var skin = skins.Single(renderer => renderer.name == "ExecutionerArmor");
            var axe = echo.GetComponentsInChildren<MeshRenderer>().Single(renderer => renderer.name == "ExecutionerAxe").bounds;
            var mesh = new Mesh();
            try
            {
                skin.BakeMesh(mesh, useScale: true);
                var vertices = mesh.vertices;
                var body = new Bounds(skin.transform.TransformPoint(vertices[0]), Vector3.zero);
                foreach (var vertex in vertices) body.Encapsulate(skin.transform.TransformPoint(vertex));
                Check(body.min.y >= -.10f && body.min.y <= .18f && body.max.y >= 2.5f && body.max.y <= 3.1f &&
                    body.size.x <= 2.25f && body.size.z >= .65f && body.size.z <= 1.8f &&
                    axe.center.y >= 1.2f && axe.center.y <= 3.2f && (axe.center - body.center).magnitude <= 2.2f,
                    "The full echo silhouette stands at boss scale with its axe within reach.");
            }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }
        }

        private static void CheckAnimation(BossCombatDefinition definition)
        {
            var prefab = CryptCombatSetup.Load<GameObject>(FinalBossSetup.ExecutionerPrefab);
            var animator = prefab.GetComponentsInChildren<Animator>(true).Single();
            var clips = animator.runtimeAnimatorController.animationClips.ToDictionary(clip => clip.name);
            Check(prefab.transform.Find("VisualRoot").childCount == 1 && animator.name == CryptAnimationSetup.ModelName,
                "The encounter contains only the final Executioner model hierarchy.");
            Check(clips.Count == 31 && clips.Values.All(clip => AssetDatabase.GetAssetPath(clip) == CryptAnimationSetup.Model &&
                clip.isLooping == CryptAnimations.Loops(clip.name)), "Every state uses an authored take with the expected loop mode.");
            Check(animator.avatar.isValid && !animator.applyRootMotion &&
                animator.GetComponentInChildren<Collider>() == null, "Presentation keeps collision and root movement with the encounter.");
            var visuals = animator.GetComponentsInChildren<Renderer>();
            Check(visuals.Length == 2 && visuals.All(renderer =>
                renderer.sharedMaterial.GetTexture("_BaseMap") != null && renderer.sharedMaterial.GetTexture("_EmissionMap") != null),
                "Armor and axe use the original atlases and their dedicated purple masks.");
            Check(Mathf.Abs(clips["Death"].length - CryptAnimations.DeathSeconds) < .02f,
                "The collapse pose uses the same clock as its impact effect.");

            foreach (var move in definition.Tactics.Moves)
            for (int step = 0; step < definition.Strikes(move.Pattern); step++)
            {
                string name = CryptAnimations.AttackClip(move.Pattern, step);
                var clip = clips[name];
                var timing = definition.Attack(move.Pattern, step).Timing;
                float recovery = definition.Recovery(move.Pattern, step);
                float contact = MonolithVisuals.EventTime(clip, CryptAnimations.ContactEvent, -1);
                float exit = MonolithVisuals.EventTime(clip, CryptAnimations.RecoveryEvent, -1);
                var expected = CryptAnimations.Markers(name);
                Check(Mathf.Abs(contact - expected.Contact) < .015f && Mathf.Abs(exit - expected.Recovery) < .015f &&
                    contact > 0 && exit > contact && exit < 1, "Authored contact and recovery markers exist on " + name);
                foreach (int rate in new[] { 30, 60, 120 })
                {
                    float delta = 1f / rate;
                    int release = CombatRules.Ticks(timing.Windup, delta);
                    int activeEnd = release + CombatRules.Ticks(timing.Active, delta);
                    float At(int tick) => CryptAnimations.AttackTime(name, timing, recovery, tick, delta, contact, exit, definition.Crypt.StepReappearTime);
                    Check(Mathf.Approximately(At(release), contact) && Mathf.Approximately(At(activeEnd), exit) &&
                        At(release - 1) < contact && At(activeEnd - 1) < exit, "Pose matches authoritative windows: " + name);
                    if (move.Pattern == BossPattern.CryptStep)
                        Check(Mathf.Approximately(At(CombatRules.Ticks(definition.Crypt.StepReappearTime, delta)), .27f),
                            "Paso espectral lands in its braced arrival pose.");
                }
            }

            var stage = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, stage);
                var instanceAnimator = root.GetComponentInChildren<Animator>();
                var visual = root.GetComponent<BossVisuals>();
                typeof(BossVisuals).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(visual, null);
                Check(!instanceAnimator.fireEvents, "Clip markers are sampled against ticks without firing animation callbacks.");
                var model = instanceAnimator.gameObject;
                var nodes = model.GetComponentsInChildren<Transform>().ToDictionary(node => node.name);
                var socket = nodes["AxeSocket"];
                var axe = nodes["ExecutionerAxe"];
                Check(axe.parent == socket && socket.parent == nodes["Right_Hand"], "The weapon is bound to the right wrist.");
                float height = model.transform.lossyScale.x;
                foreach (var clip in clips.Values)
                for (int frame = 0; frame <= 20; frame++)
                {
                    clip.SampleAnimation(model, clip.length * frame / 20f);
                    var left = nodes["Left_Hand"].position - socket.position;
                    float along = Mathf.Clamp(Vector3.Dot(left, socket.forward), -.302f * height, .385f * height);
                    Check((left - socket.forward * along).magnitude > .06f * height &&
                        Vector3.Distance(nodes["Right_Hand"].position, socket.position + socket.forward * (.063f * height)) < .07f * height,
                        "The right wrist alone carries the axe throughout " + clip.name);
                }
                CheckGait(clips["Walk"], model, nodes["Left_Foot"], nodes["Right_Foot"],
                    model.transform.forward * (CryptAnimations.WalkStride * height), 25);
                CheckGait(clips["CombatLeft"], model, nodes["Left_Foot"], nodes["Right_Foot"],
                    (-model.transform.right + .15f * model.transform.forward) * (CryptAnimations.StrafeStride * height), 12);
                CheckGait(clips["CombatRight"], model, nodes["Left_Foot"], nodes["Right_Foot"],
                    (model.transform.right + .15f * model.transform.forward) * (CryptAnimations.StrafeStride * height), 12);
                var origin = model.transform.localPosition;
                foreach (string name in new[] { "Slash", "Thrust", "Overhead", "DelayedOverhead", "LinkedSweep", "Sentence", "SpectralThrust" })
                {
                    var clip = clips[name];
                    float contact = MonolithVisuals.EventTime(clip, CryptAnimations.ContactEvent, 0);
                    clip.SampleAnimation(model, 0);
                    var guardEdge = nodes["ExecutionAxeEdge"].position;
                    clip.SampleAnimation(model, clip.length * contact);
                    Check((model.transform.localPosition - origin).sqrMagnitude < .000001f &&
                        Vector3.Distance(guardEdge, nodes["ExecutionAxeEdge"].position) > .23f,
                        "The axe travels while the visual root stays fixed at " + name);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(stage); }
        }

        private static void CheckGait(AnimationClip clip, GameObject model, Transform left, Transform right,
            Vector3 travelPerCycle, float minimumRoll)
        {
            void Sample(float phase) => clip.SampleAnimation(model, clip.length * phase);
            void CheckPlant(Transform foot, float start, float end)
            {
                Sample(start);
                var planted = foot.position;
                Sample(end);
                Check(Vector3.Distance(foot.position + travelPerCycle * (end - start), planted) < .03f,
                    "The planted foot compensates for encounter travel in " + clip.name);
            }
            CheckPlant(left, .14f, .32f);
            CheckPlant(right, .64f, .82f);
            Sample(0);
            var heel = left.rotation;
            var first = left.position;
            Sample(.60f);
            Check(Quaternion.Angle(heel, left.rotation) > minimumRoll, "The foot rolls from heel to toe in " + clip.name);
            Sample(.999f);
            Check(Vector3.Distance(first, left.position) < .02f && Quaternion.Angle(heel, left.rotation) < 2,
                "The gait loop returns to the contact pose in " + clip.name);
        }

        private static void CheckRegistered<T>(NetworkObject obj) where T : NetworkBehaviour
        {
            Check(obj != null && obj.IsSpawnable && obj.GetComponent<NetworkTransform>() != null &&
                obj.NetworkedBehaviours.Contains(obj.GetComponent<T>()), typeof(T).Name + " prefab has baked network state.");
            var guid = NetworkObjectGuid.Parse(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(obj)));
            var table = NetworkProjectConfig.Global.PrefabTable;
            Check(table.Contains(table.GetId(guid)), typeof(T).Name + " is in the Fusion prefab table.");
        }

        private static void Check(bool passed, string message)
        {
            if (!passed) throw new InvalidOperationException(message);
        }

        [MenuItem("Contract Slayers/Validate Crypt VFX (Edit Mode)")]
        public static void ValidateVfx()
        {
            MonolithCombatSetup.RequireEditMode();
            var boss = AssetDatabase.LoadAssetAtPath<GameObject>(FinalBossSetup.ExecutionerPrefab);
            var marks = boss.GetComponent<CryptMarkers>();
            var fields = new SerializedObject(marks);
            var rig = fields.FindProperty("vfxPrefab").objectReferenceValue as CryptVfxRig;
            Check(marks.IsConfigured && rig != null && rig.IsConfigured, "The Crypt boss references its authored VFX prefab.");
            Check(AssetDatabase.GetAssetPath(rig) == CryptVfxSetup.PrefabPath && rig.GetComponentInChildren<Collider>(true) == null &&
                rig.GetComponentInChildren<NetworkObject>(true) == null, "The VFX prefab is local and introduces no collision.");
            var head = (Transform)fields.FindProperty("helm").objectReferenceValue;
            var chest = (Transform)fields.FindProperty("chest").objectReferenceValue;
            Check(head.parent.name == "Head" && chest.parent.name == "UpperChest" &&
                ((Transform)fields.FindProperty("castingPalm").objectReferenceValue).parent.name == "Left_Hand" &&
                new[] { "axe", "axeEdge", "axeHeel" }.All(field =>
                    ((Transform)fields.FindProperty(field).objectReferenceValue).parent.name == "AxeSocket"),
                "The visual anchors follow the current rig and axe.");

            CheckResources(rig);
            CheckCueOrder();
            CheckProjectileInterpolation();
            CheckEchoAndCleanup(boss, fields);
            Debug.Log("Crypt VFX: PASS - prefab, 9 imported meshes, 4 URP shaders, warnings, 270 particle capacity, pooled teardown, echo pose, effect stamps and projectile interpolation. Edit Mode only.");
        }

        private static void CheckResources(CryptVfxRig rig)
        {
            var meshes = AssetDatabase.LoadAllAssetsAtPath(CryptVfxSetup.MeshPath).OfType<Mesh>().ToArray();
            Check(meshes.Length == 9 && meshes.All(mesh => mesh.HasVertexAttribute(VertexAttribute.TexCoord0) &&
                mesh.subMeshCount == 1 && mesh.GetIndexCount(0) / 3 < 720), "All exported geometry has UVs and a bounded triangle count.");
            var seal = meshes.Single(mesh => mesh.name == "CryptRitualSeal");
            var stroke = meshes.Single(mesh => mesh.name == "CryptCrescent");
            var plume = meshes.Single(mesh => mesh.name == "CryptVeil");
            Check(seal.bounds.size.y < .06f && seal.bounds.extents.x is >= .96f and <= 1.0f &&
                stroke.bounds.max.z > .95f && stroke.bounds.min.z >= 0 && plume.bounds.max.y > 1,
                "Imported local axes and meter-scale pivots match the renderer.");
            var systems = rig.GetComponentsInChildren<ParticleSystem>(true);
            Check(systems.Length == 5 && systems.Sum(emitter => emitter.main.maxParticles) == 270 &&
                systems.All(emitter => emitter.main.simulationSpace == ParticleSystemSimulationSpace.World &&
                    !emitter.main.playOnAwake && !emitter.emission.enabled),
                "Five capped emitters respond to local cues.");
            Check(systems.Count(emitter => emitter.GetComponent<ParticleSystemRenderer>().renderMode == ParticleSystemRenderMode.Mesh) == 2,
                "Bone and stone debris use authored geometry.");
            var lights = rig.GetComponentsInChildren<Light>(true);
            Check(lights.Length == 1 && !lights[0].enabled && lights[0].shadows == LightShadows.None,
                "The rig uses one opt-in shadowless light.");

            string[] shaders = { "Energy", "Apparition", "Particles", "Warning" };
            foreach (string name in shaders)
            {
                var shader = Shader.Find("Contract Slayers/Crypt/" + name);
                Check(shader != null && shader.isSupported && !ShaderUtil.GetShaderMessages(shader)
                    .Any(message => message.severity.ToString() == "Error"), "URP shader compiles: " + name);
            }
            var settings = new SerializedObject(rig);
            foreach (string field in new[] { "energy", "apparition", "warning" })
            {
                var material = (Material)settings.FindProperty(field).objectReferenceValue;
                var texture = material.GetTexture("_CryptPatterns") as Texture2D;
                Check(texture != null && texture.width == 128 && texture.height == 128 &&
                    texture.wrapMode == TextureWrapMode.Repeat, "The authored mask is bound: " + field);
            }
        }

        private static void CheckCueOrder()
        {
            var method = typeof(CryptMarkers).GetMethod("AcceptCue", BindingFlags.NonPublic | BindingFlags.Static);
            int last = 0;
            bool Accept(int tick, float age)
            {
                var args = new object[] { tick, age, .4f, last };
                bool accepted = (bool)method.Invoke(null, args);
                last = (int)args[3];
                return accepted;
            }

            Check(!Accept(119, -.05f) && last == 0 && Accept(119, 0) &&
                !Accept(119, .1f) && !Accept(118, .1f), "Render ticks play a cue once after release.");
            Check(!Accept(120, .6f) && last == 120 && !Accept(120, .15f) && Accept(121, .33f),
                "A skipped effect cannot replay after a newer snapshot.");
        }

        private static void CheckProjectileInterpolation()
        {
            var method = typeof(CryptMarkers).GetMethod("InterpolateHazard", BindingFlags.NonPublic | BindingFlags.Static);
            var a = new CryptHazard
            {
                Kind = CryptHazardKind.Soul, ReleaseTick = 100, EndTick = 270, Direction = Vector3.forward, Position = Vector3.one
            };
            var b = a;
            b.Position += Vector3.forward * 2;
            b.Direction = Vector3.right;
            CryptHazard Sample(float t) => (CryptHazard)method.Invoke(null, new object[] { a, b, t });
            var mid = Sample(.5f);
            Check(mid.Position == a.Position + Vector3.forward && mid.Direction.x > .6f && mid.ReleaseTick == a.ReleaseTick,
                "An active soul interpolates only position and direction.");
            b.ReleaseTick++;
            Check(Sample(.5f).Position == a.Position && Sample(1f).ReleaseTick == b.ReleaseTick,
                "The slot never interpolates between two attacks.");
            b = default;
            Check(Sample(.5f).Kind == CryptHazardKind.Soul && Sample(1).Kind == CryptHazardKind.None,
                "A slot retires at its snapshot boundary.");
        }

        private static void CheckEchoAndCleanup(GameObject boss, SerializedObject marks)
        {
            var stage = EditorSceneManager.NewPreviewScene();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(boss, stage);
                var marker = instance.GetComponent<CryptMarkers>();
                var type = marker.GetType();
                type.GetMethod("Awake", flags).Invoke(marker, null);
                var rig = instance.GetComponentInChildren<CryptVfxRig>(true);
                var clip = (AnimationClip)new SerializedObject(rig).FindProperty("echoSwipe").objectReferenceValue;
                var echo = (GameObject)PrefabUtility.InstantiatePrefab(marks.FindProperty("echo").objectReferenceValue, stage);
                var pose = echo.transform.GetChild(0);
                var bones = pose.GetComponentsInChildren<Transform>(true);
                clip.SampleAnimation(pose.gameObject, clip.length * .22f);
                var rotations = bones.Select(bone => bone.localRotation).ToArray();
                clip.SampleAnimation(pose.gameObject, clip.length * .68f);
                Check(bones.Where((bone, index) => Quaternion.Angle(bone.localRotation, rotations[index]) > 3f).Count() >= 3,
                    "Echo anticipation and strike sample different poses from the Executioner rig.");

                var light = rig.GetComponentInChildren<Light>(true);
                light.enabled = true;
                var blade = (TrailRenderer)type.GetField("blade", flags).GetValue(marker);
                var heel = (TrailRenderer)type.GetField("heel", flags).GetValue(marker);
                blade.emitting = true;
                heel.emitting = true;
                var warning = CheckWarning(marker, flags);
                var hand = type.GetMethod("NewHandView", flags).Invoke(marker, new object[] { 0 });
                var model = (GameObject)hand.GetType().GetField("Model", flags).GetValue(hand);
                var original = (GameObject)marks.FindProperty("hands").GetArrayElementAtIndex(0).objectReferenceValue;
                Check(model.transform.localScale == original.transform.localScale * CryptCombat.HandScale && CryptCombat.HandScale > 1 &&
                    model.GetComponentInChildren<Collider>(true) == null, "Scaled hands are presentation only.");
                var drawGrowth = type.GetMethod("DrawFissureGrowth", flags);
                drawGrowth.Invoke(marker, new object[] { Vector3.zero, Quaternion.identity, 1f, -.1f, .86f, 100, true });
                Check(rig.transform.Find("Rising crypt bone") == null, "Fissure debris stays below the floor before impact.");
                drawGrowth.Invoke(marker, new object[] { Vector3.zero, Quaternion.identity, 1f, .25f, .86f, 100, true });
                var samples = new[] { "Rising crypt bone", "Rising crypt crystal" }
                    .Select(name => rig.transform.Find(name).GetComponent<MeshRenderer>()).ToArray();
                Check(samples.All(renderer => renderer.enabled && renderer.bounds.max.y > .35f &&
                    renderer.GetComponent<Collider>() == null && renderer.GetComponent<NetworkObject>() == null),
                    "Animated bone and amethyst rise from the damage footprint as nonblocking meshes.");
                var fissure = type.GetMethod("DrawFissureLine", flags);
                var halfSize = new Vector2(CryptCombat.SentenceWidth, CryptCombat.LongLaneReach) * .5f;
                for (int lane = 0; lane < CryptCombat.LaneCount; lane++)
                {
                    var direction = CryptCombat.LaneRotation(Quaternion.identity, lane);
                    fissure.Invoke(marker, new object[] { direction * Vector3.forward * halfSize.y, direction, halfSize, .42f, 1.05f, 197 + lane });
                }
                var growth = rig.GetComponentsInChildren<MeshRenderer>(true).Where(renderer => renderer.name is "Rising crypt bone" or "Rising crypt crystal").ToArray();
                Check(growth.Length == 102 && growth.All(renderer => renderer.enabled),
                    "The pool fits the growth on five 25 m lanes alongside existing ground effects.");
                type.GetField("wasActive", flags).SetValue(marker, true);
                type.GetMethod("Clear", flags).Invoke(marker, null);
                Check(!light.enabled && !blade.emitting && !heel.emitting && !warning.enabled && growth.All(renderer => !renderer.enabled) &&
                    rig.GetComponentsInChildren<ParticleSystem>(true).All(emitter => emitter.particleCount == 0),
                    "Closing the encounter removes warnings, light, trails and particles together.");
            }
            finally { EditorSceneManager.ClosePreviewScene(stage); }
        }

        private static MeshRenderer CheckWarning(CryptMarkers marker, BindingFlags flags)
        {
            var type = marker.GetType();
            var layer = type.GetField("attackWarning", flags).GetValue(marker);
            var renderer = (MeshRenderer)layer.GetType().GetField("Renderer", flags).GetValue(layer);
            var sigils = type.GetNestedType("Sigil", BindingFlags.NonPublic);
            var properties = new MaterialPropertyBlock();
            type.GetMethod("Sector", flags).Invoke(marker, new[] { layer, Vector3.zero, Vector3.forward,
                1.45f, 360f, Enum.Parse(sigils, "Hands"), Color.white, .4f, false });
            renderer.GetPropertyBlock(properties);
            Check(renderer.enabled && Mathf.Abs(renderer.bounds.size.x - 2.9f) < .01f &&
                properties.GetVector("_Cue") == new Vector4(.4f, 0, 0, 4),
                "The hand warning uses the authored radius and anticipation phase.");

            type.GetMethod("Rectangle", flags).Invoke(marker, new[] { layer, Vector3.zero, Quaternion.identity,
                new Vector2(CryptCombat.SentenceWidth * .5f, 12.5f), Enum.Parse(sigils, "Sentence"), Color.white, 1f, true });
            renderer.GetPropertyBlock(properties);
            var footprint = properties.GetVector("_Footprint");
            Check(footprint == new Vector4(CryptCombat.SentenceWidth * .5f, 12.5f, 0, 0) &&
                properties.GetVector("_Cue") == new Vector4(1, 1, 2, 3), "The active Sentence warning uses its lane footprint.");

            type.GetMethod("Rectangle", flags).Invoke(marker, new[] { layer, Vector3.zero,
                Quaternion.Euler(0, 90, 0), new Vector2(.75f, 3f), Enum.Parse(sigils, "Descent"), Color.white, .7f, false });
            renderer.GetPropertyBlock(properties);
            Check(Mathf.Abs(renderer.bounds.size.x - 6f) < .01f && Mathf.Abs(renderer.bounds.size.z - 1.5f) < .01f &&
                properties.GetVector("_Cue") == new Vector4(.7f, 0, 2, 2), "The lane warning keeps its oriented footprint.");
            return renderer;
        }
    }
}

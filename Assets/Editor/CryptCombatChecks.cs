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
            Check(crypt.MaxSummons == 8 && crypt.LegionSpeed > 1.2f && crypt.SummonLifetime < crypt.CircleLifetime &&
                crypt.CircleLifetime < moves.Single(move => move.Pattern == BossPattern.CryptCircle).Cooldown &&
                crypt.LinkedDamage > 1 && crypt.LinkedSpeed > 1 && crypt.LinkedIncomingDamage < 1 &&
                crypt.WeakenDamage > 1 && crypt.WeakenPosture > 1 && crypt.SoulSpeed > 3.45f && crypt.SoulLifetime is > 3.1f and <= 4.5f &&
                crypt.SlowSpeedMultiplier < 1 && crypt.SlowDuration > 0, "Bounded minions, source, homing and slow with measurable buffs.");
            CheckBatch(CryptCombat.MinLegion, crypt.MaxSummons, 6, 8);
            CheckBatch(CryptCombat.MinCircleFoci, CryptCombat.CircleCapacity, 2, 4);
            CheckBatch(CryptCombat.MinSteps, definition.Strikes(BossPattern.CryptStep), 6, 8);
            CheckBatch(CryptCombat.MinEchoes, CryptCombat.MaxEchoes, 8, 10);
            Check(CryptCombat.SoulCount == 25 && CryptCombat.HazardCapacity >= CryptCombat.SoulCount,
                "The full cast reserves 25 independent soul slots.");
            CheckBatch(CryptCombat.MinHands, CryptCombat.HandCapacity, 80, 95);
            foreach (int count in new[] { 6, 7, 8 })
            {
                Check(definition.VariableStrikes(BossPattern.CryptStep) && Enumerable.Range(0, count - 1).All(step =>
                    definition.Recovery(BossPattern.CryptStep, step, count) <= .12f) &&
                    definition.Recovery(BossPattern.CryptStep, count - 1, count) == crypt.StepThrust.Timing.Recovery,
                    "Each spectral step leads quickly into the next, followed by the closing punish window.");
            }
            foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                for (int phase = 1; phase <= 2; phase++)
                {
                    float windup = definition.StrikeTiming(BossPattern.CryptStep, 0, phase).Windup;
                    int landing = CombatRules.Ticks(CryptCombat.StepArrival(crypt.ArrivalWarning, windup), delta);
                    float reaction = (CombatRules.Ticks(windup, delta) - landing) * delta;
                    Check(windup < .49f && landing * delta is >= .25f and <= .29f && reaction is >= .19f and <= .22f,
                        "Smoke warns each landing and the visible Executioner gives a short reaction before contact.");
                }
                int echoGap = CombatRules.Ticks(crypt.EchoInterval, delta) - CombatRules.Ticks(crypt.Echo.Timing.Active, delta);
                Check(crypt.EchoWarning is >= .27f and < .32f && crypt.EchoInterval < .32f && echoGap * delta >= .09f,
                    "The dedicated echo attack is faster and its impact windows stay separate.");
                Check(CombatRules.Ticks(CryptCombat.ReplayEchoSpacing, delta) > CombatRules.Ticks(crypt.Echo.Timing.Active, delta),
                    "The two flank echoes have separate contact windows.");
                int interval = CombatRules.Ticks(CryptCombat.HandInterval(environmental: false, phase: 2), delta);
                Check(Mathf.Abs(interval * delta - .1f) < .0001f && CryptCombat.HandInterval(environmental: true, phase: 2) == .1f &&
                    CryptCombat.HandReleaseTick(100, 94, interval) == 100 + 94 * interval,
                    "The phase schedules all 95 hand releases at a tenth of a second apart.");
            }

            var facing = Quaternion.Euler(0, 23, 0);
            var lanes = Enumerable.Range(0, CryptCombat.LaneCount).Select(i => CryptCombat.LaneRotation(facing, i)).ToArray();
            Check(lanes.Length == 8 && lanes.Where((lane, i) => Quaternion.Angle(lane, facing * Quaternion.Euler(0, i * 45, 0)) < .05f).Count() == 8,
                "The wave and Sentence share eight radial lanes.");
            float swingReach = definition.Attack(BossPattern.CryptWave, 0).Range;
            float sentenceRange = crypt.Sentence.Range;
            Check(sentenceRange == 25 && CryptCombat.SentenceWidth > 1.3f &&
                definition.StrikeTiming(BossPattern.CryptSentence, 0, 1).Windup is >= 1.2f and < 1.4f &&
                Mathf.Approximately(crypt.Sentence.Timing.Recovery, 2.5f), "Sentence has a wider, faster warning and keeps its punish window.");
            Check(crypt.WaveReach(0, swingReach) == 25 && definition.AshSize.y == 25 &&
                Enumerable.Range(1, 7).All(i => crypt.WaveReach(i, swingReach) < 25) && crypt.WaveSpeed > 9 &&
                crypt.WaveStart(swingReach, 4) < crypt.WaveStart(swingReach, 25), "Waves start earlier when solid cover shortens a lane.");
            var gap = facing * Quaternion.Euler(0, 22.5f, 0) * Vector3.forward * 3.8f;
            var size = new Vector2(CryptCombat.SentenceWidth, sentenceRange);
            foreach (var lane in lanes)
            {
                var center = lane * Vector3.forward * (sentenceRange * .5f);
                Check(!crypt.Sentence.IsArea && BossRules.InsideAsh(lane * Vector3.forward * 24.9f, center, lane, size) &&
                    !BossRules.InsideAsh(gap, center, lane, size), "All eight Sentence lanes reach 25 m and leave gaps between lanes.");
            }
            CheckFeaturedAttacks(definition);
            Check(BossTacticsRules.Pick(new[] { 10f, 1f }, .99f) == 1 && BossTacticsRules.Pick(new[] { 10f, 0f }, .99f) == 0,
                "The weighted opener can choose Sentence and leaves an invalid candidate out.");
            Check(Enumerable.Range(0, CryptCombat.MinEchoes).Select(i => CryptCombat.EchoSector(0, i)).Distinct().Count() == 8,
                "The echoes visit all eight sides of the hunter before repeating one.");
            CheckSoulPaths(crypt);
        }

        private static void CheckFeaturedAttacks(BossCombatDefinition definition)
        {
            foreach (var move in definition.Tactics.Moves.Where(move => CryptCombat.FeaturedMove(move.Pattern)))
            foreach (var phase in definition.Tactics.Phases)
            {
                float distance = move.Pattern == BossPattern.CryptSentence ? 20 : 4.35f;
                var clear = new BossAttackContext(distance, 52, 0, 1, 1, true, false, true, false);
                int budget = phase.PressureBudget(1);
                Check(BossTacticsRules.ContextWeight(move, clear, phase) > 0 &&
                    CryptCombat.FitsPressure(budget, 4, BossThreat.Summon, move) &&
                    !CryptCombat.FitsPressure(budget, 4, BossThreat.Summon | BossThreat.SummonStrike, move) &&
                    !CryptCombat.FitsPressure(budget, 1, BossThreat.Projectile, move) &&
                    CryptCombat.FeaturedWeight(move.Pattern, 10, 730, 1f / 60) > CryptCombat.FeaturedWeight(move.Pattern, 10, 10, 1f / 60),
                    "Solo signature moves can return after cooldown with walking skeletons and wait during committed hazards: " + move.Pattern);
            }
            Check(definition.Crypt.FeintStrips.x > definition.AshSize.x && definition.Crypt.FeintStrips.y > definition.AshSize.y,
                "The feint keeps the longer windup and has wider and longer floor strips.");
            var forward = Vector3.forward;
            var routes = Enumerable.Range(0, 8).Select(i => CryptCombat.SkeletonHeading(forward, 7, 1.55f, .8f, 201, i)).ToArray();
            Check(routes.All(direction => Vector3.Dot(forward, direction) > .65f) &&
                routes.Min(direction => direction.x) < -.2f && routes.Max(direction => direction.x) > .2f &&
                Vector3.Angle(routes[0], CryptCombat.SkeletonHeading(forward, 7, 1.55f, 1.9f, 201, 0)) > 4 &&
                CryptCombat.SkeletonHeading(forward, 1.5f, 1.55f, .8f, 201, 0) == forward,
                "Skeletons vary direction by time and ordinal while converging within swing reach.");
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
                    int wanted = CryptCombat.MinHands + i % (CryptCombat.HandCapacity - CryptCombat.MinHands + 1);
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
                CheckArenaSummons(boss, arena, physics);
                CheckArenaDescent(boss, arena, stage);
                CheckSkeletonMelee(crypt, arena, stage);
            }
            finally { EditorSceneManager.ClosePreviewScene(stage); }
        }

        private static void CheckSkeletonMelee(CryptCombat crypt, ExpeditionScene arena, UnityEngine.SceneManagement.Scene stage)
        {
            var physics = stage.GetPhysicsScene();
            var origin = arena.BossSpawn.position + Vector3.left * 8;
            var cover = new GameObject("Temporary crypt melee cover");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cover, stage);
            cover.transform.position = origin + Vector3.up + Vector3.forward * .8f;
            var barrier = cover.AddComponent<BoxCollider>();
            barrier.size = new Vector3(.6f, 2, .2f);
            barrier.enabled = false;

            foreach (var prefab in crypt.Skeletons)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, stage);
                instance.transform.position = origin;
                float reach = new SerializedObject(instance.GetComponent<EncounterSummon>()).FindProperty("attack.Range").floatValue;
                var hitbox = instance.GetComponent<MeleeHitbox>();
                var hunter = origin + Vector3.forward * (reach - .02f);
                Physics.SyncTransforms();
                Check(CryptCombat.SkeletonInReach(origin, hunter, reach) && !hitbox.AreaHasCover(physics, hunter + Vector3.up) &&
                    !CryptCombat.SkeletonInReach(origin, hunter + Vector3.forward * .08f, reach),
                    "A skeleton can start its warning at the edge of its authored reach on clear ground.");
                barrier.enabled = true;
                Physics.SyncTransforms();
                Check(hitbox.AreaHasCover(physics, hunter + Vector3.up),
                    "A skeleton blocked by terrain still needs a clear path to the hunter.");
                barrier.enabled = false;
                UnityEngine.Object.DestroyImmediate(instance);
            }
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
                int wanted = CryptCombat.SoulCount;
                int count = (int)plan.Invoke(boss, new object[] { physics, arena, origin, Vector3.forward, wanted, i * 971 + 17 });
                Check(count == wanted &&
                    (origin != center || origins.Take(count).Count(point => Vector3.Distance(point, origin) > 2.7f) >= 20),
                    $"Soul batch fits a dispersed group near {origin}. Placed {count} of {wanted}.");
                Check(arena.AreHuntersInsideArena(origins.Take(count).ToArray()), "Soul spawns stay inside the Crypt when space is tight.");
                for (int j = 0; j < count; j++)
                    for (int k = 0; k < j; k++)
                        Check(CryptCombat.HasSpace(origins[j], origins[k], .85f), "Soul spawns have separate footprints.");
            }
        }

        private static void CheckArenaSummons(BossController boss, ExpeditionScene arena, PhysicsScene physics)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var plan = typeof(BossController).GetMethod("PlanCryptRituals", flags);
            var placements = (CryptRitual[])typeof(BossController).GetField("plannedCryptRituals", flags).GetValue(boss);
            var starts = new System.Collections.Generic.HashSet<Vector3>();
            var formation = typeof(BossController).GetMethod("FindCryptFormation", flags);
            for (int i = 0; i < 48; i++)
            {
                int seed = i * 197371 + 83;
                int wanted = 2 + i % 3;
                int count = (int)plan.Invoke(boss, new object[] { physics, arena, wanted, seed });
                Check(count == wanted && arena.AreHuntersInsideArena(placements.Take(count)
                    .SelectMany(ritual => new[] { ritual.Center, ritual.Skeleton }).ToArray()), "The arena fits every focus and its linked skeleton.");
                starts.Add(placements[0].Center);
                for (int j = 0; j < count; j++)
                    for (int k = 0; k < j; k++)
                        Check(CryptCombat.HasSpace(placements[j].Center, placements[k].Center, boss.Crypt.CircleRadius * 2),
                            "The announced ritual circles do not overlap one another.");
                int legion = 6 + i % 3;
                Check((int)formation.Invoke(boss, new object[] { physics, arena, arena.BossSpawn.position, legion, seed }) == legion,
                    "The legion formation accepts all eight distinct slots when requested.");
            }
            Check(starts.Count > 36, "Ritual centers vary across casts.");
        }

        private static void CheckArenaDescent(BossController boss, ExpeditionScene arena, UnityEngine.SceneManagement.Scene stage)
        {
            var plan = typeof(BossController).GetMethod("PlanCryptStrips", BindingFlags.Instance | BindingFlags.NonPublic);
            Vector3 origin = arena.BossSpawn.position;
            var physics = stage.GetPhysicsScene();
            PlaceWall(new Vector3(-3.2f, 1, 1.8f), new Vector3(.45f, 2, 6));
            PlaceWall(new Vector3(0, 1, 3.1f), new Vector3(1, 2, .45f));
            Physics.SyncTransforms();
            foreach (var pattern in new[] { BossPattern.Execution, BossPattern.CryptReplay, BossPattern.CryptFeint })
            {
                object[] args = { physics, arena, origin, Quaternion.identity, pattern, origin.y, null, null };
                Check((bool)plan.Invoke(boss, args), "One clear lateral route keeps the descending attack selectable: " + pattern);
                var footprint = (Vector2)args[6];
                Check(footprint == (pattern == BossPattern.CryptFeint ? boss.Crypt.FeintStrips : boss.Definition.AshSize),
                    "Each descending pattern commits the footprint it will actually show and resolve.");
            }
            PlaceWall(new Vector3(3.2f, 1, 1.8f), new Vector3(.45f, 2, 6));
            Physics.SyncTransforms();
            Check(!(bool)plan.Invoke(boss, new object[] { physics, arena, origin, Quaternion.identity, BossPattern.Execution, origin.y, null, null }),
                "The descending attack still rejects a blocked corridor with no lateral escape.");

            void PlaceWall(Vector3 offset, Vector3 size)
            {
                var wall = new GameObject("Temporary crypt exit test");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(wall, stage);
                wall.transform.position = origin + offset;
                wall.AddComponent<BoxCollider>().size = size;
            }
        }

        private static void CheckAssets(CryptCombat crypt)
        {
            var prefab = CryptCombatSetup.Load<GameObject>(FinalBossSetup.ExecutionerPrefab);
            var boss = prefab.GetComponent<BossController>();
            var network = prefab.GetComponent<NetworkObject>();
            var damageSlots = new SerializedObject(boss).FindProperty("cryptHitboxes");
            Check(damageSlots.arraySize == CryptCombat.DamageSlotCount &&
                Enumerable.Range(0, damageSlots.arraySize).Select(i => damageSlots.GetArrayElementAtIndex(i).objectReferenceValue)
                    .Distinct().Count() == CryptCombat.DamageSlotCount &&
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
                var properties = new SerializedObject(summon.GetComponent<EncounterSummon>());
                Check(summon.GetComponent<CapsuleCollider>() != null && summon.GetComponent<MeleeHitbox>().Team == CombatTeam.Enemies &&
                    summon.GetComponentsInChildren<SkinnedMeshRenderer>().Length == 1 &&
                    summon.GetComponentInChildren<CryptSkeletonVisual>().IsConfigured &&
                    properties.FindProperty("attack.Timing.Windup").floatValue < .82f &&
                    properties.FindProperty("warning").objectReferenceValue is LineRenderer,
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
                float contact = MonolithVisuals.EventTime(clip, CryptAnimations.ContactEvent, -1);
                float exit = MonolithVisuals.EventTime(clip, CryptAnimations.RecoveryEvent, -1);
                var expected = CryptAnimations.Markers(name);
                Check(Mathf.Abs(contact - expected.Contact) < .015f && Mathf.Abs(exit - expected.Recovery) < .015f &&
                    contact > 0 && exit > contact && exit < 1, "Authored contact and recovery markers exist on " + name);
                for (int phase = 1; phase <= 2; phase++)
                foreach (int rate in new[] { 30, 60, 120 })
                {
                    float delta = 1f / rate;
                    var timing = definition.StrikeTiming(move.Pattern, step, phase);
                    float recovery = definition.StrikeRecovery(move.Pattern, step, definition.Strikes(move.Pattern), phase);
                    float landing = CryptCombat.StepArrival(definition.Crypt.ArrivalWarning, timing.Windup);
                    int release = CombatRules.Ticks(timing.Windup, delta);
                    int activeEnd = release + CombatRules.Ticks(timing.Active, delta);
                    float At(int tick) => CryptAnimations.AttackTime(name, timing, recovery, tick, delta, contact, exit, landing);
                    Check(Mathf.Approximately(At(release), contact) && Mathf.Approximately(At(activeEnd), exit) &&
                        At(release - 1) < contact && At(activeEnd - 1) < exit, "Pose matches authoritative windows: " + name);
                    if (move.Pattern == BossPattern.CryptStep)
                        Check(Mathf.Approximately(At(CombatRules.Ticks(landing, delta)), .27f),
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
                Check(growth.Length == 162 && growth.All(renderer => renderer.enabled),
                    "The pool fits the growth on eight 25 m lanes alongside existing ground effects.");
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

using System;
using System.Linq;
using System.Reflection;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class MonolithCombatChecks
    {
        [MenuItem("Contract Slayers/Validate Monolith combat (Edit Mode)")]
        public static void Run()
        {
            MonolithCombatSetup.RequireEditMode();
            var definition = MonolithCombatSetup.Load<BossCombatDefinition>(GuardianSetup.DataPath);
            var data = definition.Monolith;
            var tactics = definition.Tactics;
            Check(definition.IsMonolith && tactics.Moves.Length == 12, "The shared catalog contains Monolith?s twelve moves.");
            CheckRevisedAttacks(definition);
            CheckSoloSelection(definition);
            Check(BossRules.ShouldTransition(1500, 3000, 1) && !BossRules.ShouldTransition(1501, 3000, 1) &&
                !BossRules.ShouldTransition(1500, 3000, 2), "One transition at half health.");
            Check(definition.Strikes(BossPattern.Stomp) == 2 &&
                tactics.Links.Any(link => link.From == BossPattern.SectorStomp && link.To == BossPattern.EarthFracture) &&
                tactics.Links.Any(link => link.From == BossPattern.GraniteLine && link.To == BossPattern.Sweep), "Original wave pair and two distinct linked skills.");
            Check(MonolithCombat.Exposes(BossPattern.DoubleSlam, 1, 2) && !MonolithCombat.Exposes(BossPattern.DoubleSlam, 0, 2) &&
                MonolithCombat.Exposes(BossPattern.CoreBeam, 0, 1) && MonolithCombat.Exposes(BossPattern.EarthFracture, 0, 1) &&
                !MonolithCombat.Exposes(BossPattern.Punch, 0, 1), "Only final heavy recovery exposes the core.");
            Check(definition.Punch.Parryable && !definition.Sweep.Parryable && !definition.Stomp.Unblockable &&
                definition.DoubleSlam.Unblockable && data.Throw.Unblockable && data.Columns.Unblockable &&
                data.Beam.Unblockable && data.Fracture.Unblockable && !data.GraniteRock.Unblockable, "Defense flags.");
            Check(MonolithCombat.InSector(Vector3.forward, Vector3.forward, data.SectorArc) &&
                !MonolithCombat.InSector(Vector3.forward, Vector3.back, data.SectorArc) &&
                MonolithCombat.InSector(Vector3.forward, Vector3.back, 360), "Sector has an escape and full wave wraps.");
            var target = Vector3.forward * 12;
            Check(MonolithCombat.Flight(Vector3.zero, target, 3, 0) == Vector3.zero &&
                MonolithCombat.Flight(Vector3.zero, target, 3, 1) == target &&
                Mathf.Approximately(MonolithCombat.Flight(Vector3.zero, target, 3, .5f).y, 3), "Boulder lands inside the marked footprint.");
            Check(data.HealthAfterFragment(1200, 3000) == 1350 &&
                data.HealthAfterFragment(4000, 9300) == 4465 &&
                data.HealthAfterFragment(2990, 3000) == 3000 &&
                data.HealthAfterFragment(0, 3000) == 0, "Golems heal from scaled maximum health, cap at full and cannot revive the boss.");
            var armor = new TemporaryArmor { Integrity = data.ArmorResistance };
            armor.Wear(22 + data.HeavyArmorBonus, 100, Vector3.one);
            Check(armor.Integrity > 0 && armor.BreakTick == 0, "Wear accumulates before the armor breaks.");
            armor.Wear(22 + data.HeavyArmorBonus, 101, Vector3.one);
            armor.Wear(22, 102, Vector3.zero);
            Check(armor.Integrity == 0 && armor.BreakTick == 101 && armor.BreakPoint == Vector3.one,
                "Armor break is recorded once, at the first exhausted hit.");
            Check(data.MaxPillars == MonolithCombat.PillarCapacity && data.MaxFragments == MonolithCombat.SummonCapacity &&
                data.PillarSpacing >= 3.5f && data.PillarClearance >= 2.25f && data.PillarLifetime > data.DebrisLifetime,
                "Bounded obstacle and summon lifetimes with passing clearance.");

            var prefab = MonolithCombatSetup.Load<GameObject>(GuardianSetup.PrefabPath);
            Check(prefab.GetComponent<MonolithMarkers>() != null && data.Pillars.Length == 3 && data.Pillars.Distinct().Count() == 3,
                "Distinct pillar variants and marker links.");
            var markers = new SerializedObject(prefab.GetComponent<MonolithMarkers>());
            foreach (string field in new[] { "projectilePrefab", "granitePrefab", "fracturePrefab", "armorPrefab", "debrisPrefab" })
                Check(markers.FindProperty(field).objectReferenceValue is GameObject prop && prop.GetComponentInChildren<MeshFilter>()?.sharedMesh != null,
                    "Imported model on " + field);
            var golem = data.FragmentPrefab;
            CheckNetworked(golem, typeof(EncounterSummon));
            var summon = new SerializedObject(golem.GetComponent<EncounterSummon>());
            float fragmentSpeed = summon.FindProperty("moveSpeed").floatValue;
            Check(summon.FindProperty("returnsToOwner").boolValue && summon.FindProperty("visualBody").objectReferenceValue is SkinnedMeshRenderer &&
                golem.GetComponent<CapsuleCollider>().gameObject.layer == 2 &&
                fragmentSpeed is > 0 and < 2.3f && data.FragmentMinSpawnDistance > 8.3f &&
                data.FragmentSpawnDistance >= data.FragmentMinSpawnDistance &&
                data.FragmentLifetime > .7f + data.FragmentSpawnDistance / fragmentSpeed &&
                Mathf.Approximately(summon.FindProperty("maxHealth").floatValue, 38f),
                "Returning golem retains its combat role and uses the authored skeleton.");
            CheckPresentation(prefab.GetComponent<MonolithMarkers>(), markers);

            var stage = EditorSceneManager.NewPreviewScene();
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, stage);
                CheckMotion(instance, definition);
                CheckFragment((GameObject)PrefabUtility.InstantiatePrefab(golem.gameObject, stage));
                CheckArenaAttacks(instance.GetComponent<BossController>(), data);
                CheckFracturePresentation(instance.GetComponent<MonolithMarkers>());
                CheckArmorAndStompPresentation(instance.GetComponent<MonolithMarkers>());
                var core = instance.transform.Find("Core Hurtbox").GetComponent<BoxCollider>();
                Check(core.isTrigger && !core.enabled && instance.GetComponent<CapsuleCollider>() != null,
                    "Separate chest trigger and original solid body.");
                core.enabled = true;
                Vector3 forward = new Vector3(0, 1, 3.05f);
                Check(CombatWeakPoint.Touches(core, forward, Vector3.back, 75, 2.4f, out _) &&
                    !CombatWeakPoint.Touches(core, new Vector3(0, 1, -2), Vector3.forward, 75, 2.4f, out _) &&
                    !CombatWeakPoint.Touches(core, forward + Vector3.right * 4, Vector3.back, 75, 2.4f, out _),
                    "Front sword reach intersects the chest; flank and rear attacks do not.");
                foreach (var entry in data.Pillars)
                {
                    CheckNetworked(entry, typeof(EncounterObstacle));
                    var clone = (GameObject)PrefabUtility.InstantiatePrefab(entry.gameObject, stage);
                    var box = clone.GetComponent<BoxCollider>();
                    Check(box.enabled && !box.isTrigger && clone.layer == 0 && clone.GetComponentInChildren<MeshFilter>()?.sharedMesh != null,
                        "Pillar is solid on the KCC and damage query layer.");
                    var surface = clone.GetComponentInChildren<MeshRenderer>().bounds;
                    Check(Vector3.Distance(surface.center, box.bounds.center) < .05f &&
                        Vector3.Distance(surface.size, box.bounds.size) < .08f,
                        "The visible plinth and crown align with the existing cover box.");
                    Check(box.Raycast(new Ray(new Vector3(0, 2.15f, -4), Vector3.forward), out _, 8) &&
                        !box.Raycast(new Ray(new Vector3(2, 2.15f, -4), Vector3.forward), out _, 8),
                        "Pillar clips a beam through the center and leaves a side lane.");
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(stage); }
            Debug.Log("Monolith combat: PASS (rules, presentation, imported prefabs, network baking, chest contact and physical cover).");
        }

        private static void CheckRevisedAttacks(BossCombatDefinition definition)
        {
            var data = definition.Monolith;
            const BossPattern toss = BossPattern.MonolithThrow;
            foreach (var (pattern, min, max) in new[]
            {
                (BossPattern.Punch, 2, 4), (BossPattern.Sweep, 2, 4), (BossPattern.SectorStomp, 3, 4), (toss, 4, 6)
            })
            {
                int minimum = MonolithCombat.MinimumStrikes(pattern);
                int maximum = definition.Strikes(pattern);
                Check(definition.VariableStrikes(pattern) && MonolithCombat.BatchCount(0, minimum, maximum) == min &&
                    MonolithCombat.BatchCount(.99f, minimum, maximum) == max,
                    pattern + " plans the full requested sequence range.");
                Check(definition.Recovery(pattern, 0, max) < definition.Recovery(pattern, max - 1, max),
                    pattern + " leaves a longer closing recovery after separate strike tells.");
            }
            Check(MonolithCombat.RocksPerVolley == 4 && data.ThrowFlight < .45f && data.Throw.Timing.Windup < 1.05f &&
                data.Throw.Range > 2.65f, "Monolith throw uses four larger, faster impacts per volley.");
            Check(definition.Recovery(toss, 0, 6) < data.Throw.Timing.Recovery &&
                definition.Recovery(toss, 5, 6) == data.Throw.Timing.Recovery,
                "Consecutive volleys lead into the original closing recovery.");
            Check(MonolithCombat.BatchCount(0, MonolithCombat.MinFragments, data.MaxFragments) == 3 &&
                MonolithCombat.BatchCount(.99f, MonolithCombat.MinFragments, data.MaxFragments) == 5,
                "Returning fragments roll three to five within the available slots.");
            Check(data.ArmorDuration == 10 && data.ArmoredDamageMultiplier == .5f, "The intact armor halves damage for up to ten seconds.");
            Check(data.Fracture.Range == 20 && data.FractureWidth == 3 &&
                data.Fracture.Timing.Windup < 1.35f && MonolithCombat.FractureDirections == 10,
                "Both phases fit ten faster fissures up to 20 m long and 3 m wide.");
            Check(MonolithCombat.GraniteDirections == 8 && data.GraniteCount == 10 &&
                (data.GraniteCount - 1) * data.GraniteSpacing >= 10 && data.GraniteRock.Timing.Windup < .85f &&
                MonolithCombat.GraniteCapacity == 80, "Eight granite lines of ten rocks fit in the snapshot.");
            Check(definition.Punch.Range > 4.6f && definition.Punch.Arc > 65 && definition.Punch.Timing.Windup < .88f &&
                definition.Sweep.Range > 5.8f && definition.Sweep.Arc > 220 && data.SectorArc > 132 &&
                definition.DoubleSlam.Range > 2.5f && definition.DoubleSlam.Timing.Windup < 1.15f && definition.SlamLinkRecovery < .6f,
                "The revised melee attacks and sector cover more ground, with quicker punch and slam tells.");
            Check(MonolithCombat.BatchCount(0, MonolithCombat.MinColumns, data.MaxPillars) == 45 &&
                MonolithCombat.BatchCount(.99f, MonolithCombat.MinColumns, data.MaxPillars) == 60,
                "Both column batches roll between 45 and 60.");
            var hunter = MonolithCombatSetup.Load<HunterDefinition>("Assets/09_Data/Hunters/DefaultHunter.asset");
            foreach (int rate in new[] { 30, 60, 120 })
            {
                float delta = 1f / rate;
                int interval = CombatRules.Ticks(MonolithCombat.PhaseColumnInterval, delta);
                for (int i = 1; i < MonolithCombat.PillarCapacity; i++)
                    Check(Mathf.Abs((MonolithCombat.ColumnImpactTick(100, i, interval) -
                        MonolithCombat.ColumnImpactTick(100, i - 1, interval)) * delta - .1f) < .0001f,
                        "Phase two raises a column every tenth of a second.");

                int active = CombatRules.Ticks(data.Beam.Timing.Active, delta);
                float seconds = (active - 1) * delta;
                float sweepSpeedAtEightMeters = 2 * Mathf.PI * 8 / seconds;
                Check(sweepSpeedAtEightMeters > hunter.WalkSpeed && sweepSpeedAtEightMeters < hunter.SprintSpeed &&
                    (data.Beam.Timing.Windup + data.Beam.Timing.Active) * hunter.SprintCostPerSecond < hunter.MaxStamina,
                    "At 8 m the starting hunter can stay ahead of the beam by sprinting for the entire cast.");
                var facing = Quaternion.Euler(0, 77, 0);
                Vector3 axis = facing * Vector3.forward;
                Check(Vector3.Dot(MonolithCombat.BeamRotation(facing, (active - 1) * .5f, active) * Vector3.forward, axis) < -.999f &&
                    Quaternion.Angle(MonolithCombat.BeamRotation(facing, active - 1, active), facing) < .05f,
                    "The beam passes behind the initial facing and returns to it after a full turn.");
                float sampleStep = 1f / data.BeamSamples(active);
                var next = MonolithCombat.BeamRotation(facing, sampleStep, active) * Vector3.forward;
                float tipShift = Vector3.Distance(axis, next) * (data.Beam.Range + 1.24f);
                Check(tipShift <= 2 * data.BeamHalfWidth, "The outer edge of consecutive beam samples overlaps.");
            }
        }

        private static void CheckSoloSelection(BossCombatDefinition definition)
        {
            var patterns = new[]
            {
                BossPattern.MonolithThrow, BossPattern.GraniteLine, BossPattern.SectorStomp, BossPattern.DoubleSlam, BossPattern.MonolithColumns
            };
            foreach (var phase in definition.Tactics.Phases)
            {
                foreach (var pattern in patterns)
                {
                    float distance = pattern == BossPattern.MonolithThrow ? 2.5f : 2;
                    var context = new BossAttackContext(distance, 42, .3f, 1, 1, true, false, true, false);
                    var move = definition.Tactics.Moves.Single(candidate => candidate.Pattern == pattern);
                    Check(BossTacticsRules.ContextWeight(move, context, phase) > 0 &&
                        BossTacticsRules.FitsPressure(phase.PressureBudget(1), 1, BossThreat.Obstacle, move),
                        pattern + " can be picked against a close solo hunter with standing pillars.");
                }
            }
            Check(definition.Tactics.Aggression(1).AttackSpeed > 1.23f &&
                definition.Tactics.Aggression(2).AttackSpeed > definition.Tactics.Aggression(1).AttackSpeed,
                "Phase one is faster and phase two raises the pace again.");
        }

        private static void CheckArenaAttacks(BossController boss, MonolithCombat data)
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var planColumns = typeof(BossController).GetMethod("PlanMonolithColumns", flags);
            var columns = (Vector3[])typeof(BossController).GetField("plannedMonolithColumns", flags).GetValue(boss);
            var occupied = (Vector3[])typeof(BossController).GetField("occupiedMonolithColumns", flags).GetValue(boss);
            var planThrow = typeof(BossController).GetMethod("PlanMonolithThrow", flags);
            var rocks = (Vector3[])typeof(BossController).GetField("plannedMonolithThrows", flags).GetValue(boss);
            var planGranite = typeof(BossController).GetMethod("PlanMonolithGranite", flags);
            var graniteCounts = (int[])typeof(BossController).GetField("plannedMonolithGraniteCounts", flags).GetValue(boss);
            var graniteRocks = (Vector3[])typeof(BossController).GetField("plannedMonolithGranite", flags).GetValue(boss);
            var planFragments = typeof(BossController).GetMethod("PlanMonolithFragments", flags);
            var planFractures = typeof(BossController).GetMethod("PlanMonolithFractures", flags);
            var fractures = (float[])typeof(BossController).GetField("plannedMonolithFractures", flags).GetValue(boss);
            var previous = SceneManager.GetActiveScene();
            var scene = SceneManager.GetSceneByPath(GuardianSetup.ArenaPath);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(GuardianSetup.ArenaPath, OpenSceneMode.Additive);
            try
            {
                var arena = ExpeditionScene.RequireContext(scene);
                var physics = scene.GetPhysicsScene();
                Physics.SyncTransforms();
                Vector3 caster = arena.BossSpawn.position;
                Vector3 entrance = arena.Threshold.bounds.center;
                Vector3 inward = Vector3.ProjectOnPlane(entrance - arena.HunterSpawn.position, Vector3.up).normalized;
                var starts = new System.Collections.Generic.HashSet<Vector3>();
                int countRange = MonolithCombat.PillarCapacity - MonolithCombat.MinColumns + 1;
                for (int i = 0; i < 96; i++)
                {
                    int wanted = MonolithCombat.MinColumns + i % countRange;
                    bool aimed = i / countRange % 2 == 0;
                    int seed = (i * 197371 + 83) & 0xFFFFFF;
                    var yaw = Quaternion.Euler(0, i * 71, 0);
                    var position = caster + yaw * Vector3.forward * (i % 14);
                    var focus = caster + yaw * Vector3.right * (4 + i % 15);
                    int count = (int)planColumns.Invoke(boss, new object[] { physics, arena, position, focus, wanted, seed, 0, aimed });
                    Check(count == wanted, $"Ruins column batch {seed} placed {count} of {wanted}.");
                    starts.Add(columns[0]);
                    for (int column = 0; column < count; column++)
                    {
                        Check(Vector3.Dot(columns[column] - entrance, inward) >= data.Columns.Range + .49f &&
                            Vector3.Distance(columns[column], position) >= 4, "Columns keep the entrance and the boss footprint clear.");
                        for (int j = 0; j < column; j++)
                            Check(Vector3.Distance(columns[column], columns[j]) >= data.PillarSpacing - .001f,
                                "The column spacing leaves room to cross the arena.");
                    }
                    int existing = MonolithCombat.PillarCapacity - MonolithCombat.MinColumns;
                    Array.Copy(columns, occupied, existing);
                    int next = (int)planColumns.Invoke(boss, new object[]
                        { physics, arena, position, focus, MonolithCombat.MinColumns, seed + 127, existing, false });
                    Check(next == MonolithCombat.MinColumns,
                        $"Ruins column batch {seed + 127} placed {next} with {existing} pillars standing.");
                }
                Check(starts.Count > 35, "Column patterns vary across seeds.");
                foreach (var focus in new[] { caster, caster + Vector3.right * 20, caster - Vector3.right * 20,
                    caster + Vector3.forward * 16, entrance + inward * 2 })
                {
                    Check((bool)planThrow.Invoke(boss, new object[] { physics, arena, focus }), "There is a full volley near arena edges.");
                    Check(rocks.Length == 4, "Each volley has four landing points.");
                    for (int i = 0; i < rocks.Length; i++)
                        for (int j = 0; j < i; j++)
                            Check(Vector3.Distance(rocks[i], rocks[j]) > 2 * data.Throw.Range,
                                "The four shockwaves have distinct footprints and space between them.");
                }
                Check((bool)planGranite.Invoke(boss, new object[] { physics, arena, caster, arena.BossSpawn.rotation }) &&
                    graniteCounts.Length == 8 && graniteCounts.All(count => count > 0) &&
                    graniteCounts.Count(count => count == data.GraniteCount) >= 3, "Eight granite lanes fit the center of Ruins.");
                for (int lane = 0; lane < graniteCounts.Length; lane++)
                {
                    int first = lane * MonolithCombat.MaxGraniteRocks;
                    int next = ((lane + 1) % graniteCounts.Length) * MonolithCombat.MaxGraniteRocks;
                    Check(Mathf.Abs(Vector3.Angle(Vector3.ProjectOnPlane(graniteRocks[first] - caster, Vector3.up),
                        Vector3.ProjectOnPlane(graniteRocks[next] - caster, Vector3.up)) - 45) < .02f,
                        "Granite lanes leave at forty-five-degree intervals.");
                    if (graniteCounts[lane] == data.GraniteCount)
                        Check(Vector3.Distance(graniteRocks[first], graniteRocks[first + data.GraniteCount - 1]) >= 10,
                            "An unobstructed line travels more than ten meters along the ground.");
                }
                Check((int)planFragments.Invoke(boss, new object[] { physics, arena, caster, arena.BossSpawn.rotation, 5 }) == 5 &&
                    (int)planFragments.Invoke(boss, new object[] { physics, arena, entrance + inward * 3, arena.BossSpawn.rotation, 3 }) == 3 &&
                    MonolithCombat.SummonCapacity <= HeathFangCombat.SummonCapacity,
                    "Five golems fit the center, and three can spawn near the entry using the existing exit snapshots.");
                Check((bool)planFractures.Invoke(boss, new object[] { physics, arena, caster, arena.BossSpawn.rotation }) &&
                    fractures.Length == 10 && fractures.Count(reach => reach > 10) >= 3, "Ten fracture routes fit the center of Ruins.");
                var facing = typeof(BossController).GetMethod("MonolithFractureFacing", BindingFlags.NonPublic | BindingFlags.Static);
                for (int i = 0; i < fractures.Length; i++)
                {
                    var from = (Quaternion)facing.Invoke(null, new object[] { arena.BossSpawn.rotation, i });
                    var to = (Quaternion)facing.Invoke(null, new object[] { arena.BossSpawn.rotation, (i + 1) % fractures.Length });
                    Check(Mathf.Abs(Vector3.Angle(from * Vector3.forward, to * Vector3.forward) - 36) < .01f,
                        "The ten visible and damaging lanes are 36 degrees apart.");
                }
                var diagonal = arena.BossSpawn.rotation * Quaternion.Euler(0, 22.5f, 0);
                Check((bool)planFractures.Invoke(boss, new object[] { physics, arena, caster, diagonal }) &&
                    fractures.Any(reach => Mathf.Approximately(reach - 2, data.Fracture.Range)),
                    "An unobstructed fissure reaches its full length from its inner edge.");
                CheckBeamCover(boss, caster, arena.BossSpawn.rotation);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
                if (SceneManager.GetActiveScene() != previous) SceneManager.SetActiveScene(previous);
            }
        }

        private static void CheckBeamCover(BossController boss, Vector3 origin, Quaternion facing)
        {
            const BindingFlags geometry = BindingFlags.Static | BindingFlags.NonPublic;
            var combat = typeof(MonolithCombat);
            var beamFacing = combat.GetMethod("BeamFacing", geometry);
            var beamOrigin = combat.GetMethod("BeamOrigin", geometry);
            var beamDirection = combat.GetMethod("BeamDirection", geometry);
            Check(MonolithCombat.BeamDirections == 4, "The core beam covers four directions.");
            var rotations = new Quaternion[MonolithCombat.BeamDirections];
            var origins = new Vector3[rotations.Length];
            var directions = new Vector3[rotations.Length];
            for (int i = 0; i < rotations.Length; i++)
            {
                rotations[i] = (Quaternion)beamFacing.Invoke(null, new object[] { facing, i });
                origins[i] = (Vector3)beamOrigin.Invoke(null, new object[] { origin, rotations[i] });
                directions[i] = (Vector3)beamDirection.Invoke(null, new object[] { rotations[i] });
                Check(Vector3.Dot(origins[i] - origin, rotations[i] * Vector3.forward) > 1 &&
                    Mathf.Approximately(origins[i].y, origins[0].y), "All four beams leave the boss at the same height.");
            }
            for (int i = 0; i < rotations.Length; i++)
            {
                Vector3 heading = Vector3.ProjectOnPlane(directions[i], Vector3.up).normalized;
                Vector3 next = Vector3.ProjectOnPlane(directions[(i + 1) % directions.Length], Vector3.up).normalized;
                Check(Mathf.Abs(Vector3.Dot(heading, next)) < .001f, "Consecutive beams are perpendicular.");
            }

            var stage = EditorSceneManager.NewPreviewScene();
            try
            {
                var pillar = (GameObject)PrefabUtility.InstantiatePrefab(boss.Definition.Monolith.Pillars[0].gameObject, stage);
                var physics = stage.GetPhysicsScene();
                var clip = typeof(BossController).GetMethod("MonolithSolidDistance", BindingFlags.Instance | BindingFlags.NonPublic);
                float range = boss.Definition.Monolith.Beam.Range;
                for (int blocked = 0; blocked < rotations.Length; blocked++)
                {
                    pillar.transform.SetPositionAndRotation(origin + rotations[blocked] * (Vector3.forward * 5), rotations[blocked]);
                    Physics.SyncTransforms();
                    for (int i = 0; i < rotations.Length; i++)
                    {
                        float length = (float)clip.Invoke(boss, new object[] { physics, origins[i], directions[i], range });
                        Check(i == blocked ? length is > 0 and < 5 : Mathf.Approximately(length, range),
                            "A pillar occludes only the beam pointing towards it.");
                    }
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(stage); }
        }

        private static void CheckFracturePresentation(MonolithMarkers markers)
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var type = typeof(MonolithMarkers);
            Check((bool)type.GetMethod("EnsurePool", flags).Invoke(markers, null), "The Monolith presentation pool initializes.");
            var beams = (Array)type.GetField("beams", flags).GetValue(markers);
            Check(beams.Length == MonolithCombat.BeamDirections && beams.Cast<object>().Distinct().Count() == beams.Length,
                "Each beam direction has an independent presentation.");
            var lanes = (Transform[])type.GetField("fractureLanes", flags).GetValue(markers);
            var stones = (Transform[,])type.GetField("fractureStones", flags).GetValue(markers);
            var draw = type.GetMethod("DrawFracture", flags);
            var volume = new ElementalVolume { Origin = Vector3.forward * 10, Rotation = Quaternion.identity, Size = new Vector2(3, 20) };
            int lane = MonolithCombat.FractureDirections - 1;
            Check(lanes.Length == 10 && stones.GetLength(0) == lanes.Length, "Every fissure has a stone set.");
            var root = lanes[lane].gameObject;
            Draw(-.03f);
            Check(!root.activeSelf, "Solid-looking rocks stay hidden during the warning.");
            Draw(.05f);
            Check(stones[lane, 0].gameObject.activeInHierarchy && !stones[lane, stones.GetLength(1) - 1].gameObject.activeInHierarchy,
                "Stones erupt from the inner end of the fissure first.");
            Draw(.31f);
            Check(root.GetComponentsInChildren<MeshRenderer>().Length == stones.GetLength(1) + 1 &&
                root.GetComponentsInChildren<Collider>().Length == 0 && root.GetComponentsInChildren<NetworkObject>().Length == 0,
                "The full fracture and its stones render without blocking either route or replication.");
            for (int i = 0; i < stones.GetLength(1); i++)
            {
                var bounds = stones[lane, i].GetComponentInChildren<MeshRenderer>().bounds;
                Check(bounds.max.y > volume.Origin.y + .35f && bounds.min.x > -volume.Size.x * .5f &&
                    bounds.max.x < volume.Size.x * .5f && Mathf.Abs(bounds.center.z - volume.Origin.z) < volume.Size.y * .5f,
                    "Raised stones stay within the marked width and emerge above the floor.");
            }
            Draw(.8f);
            Check(!root.activeSelf, "The erupting stones sink and leave the arena clear.");

            void Draw(float age) => draw.Invoke(markers, new object[] { lane, volume, age });
        }

        private static void CheckArmorAndStompPresentation(MonolithMarkers markers)
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var type = typeof(MonolithMarkers);
            var plates = (GameObject[])type.GetField("armorPlates", flags).GetValue(markers);
            var seams = (MeshRenderer[])type.GetField("armorPlateSeams", flags).GetValue(markers);
            Check(plates.Length == 4 && plates.All(plate => !plate.activeSelf) && seams.All(seam => seam != null),
                "The two shoulders and forearms each have a separate plate and fissure layer.");
            var placeArmor = type.GetMethod("DrawArmorPlates", flags);
            placeArmor.Invoke(markers, new object[] { 0f, 1f });
            var forming = plates[0].transform.localScale;
            placeArmor.Invoke(markers, new object[] { .3f, 1f });
            Check(plates[0].transform.localScale.sqrMagnitude > forming.sqrMagnitude &&
                Vector3.Distance(plates[0].transform.position, plates[1].transform.position) > 1.9f,
                "The armor grows into distinct silhouette plates.");

            var bands = (MeshRenderer[])type.GetField("armorBands", flags).GetValue(markers);
            Check(bands.Length == 2 && bands.All(band => !band.enabled), "The pooled armor bands start hidden.");
            var drawBands = type.GetMethod("DrawArmorBands", flags);
            drawBands.Invoke(markers, new object[] { .4f, 1f });
            var firstRotation = bands[0].transform.rotation;
            drawBands.Invoke(markers, new object[] { 1f, 1f });
            var properties = new MaterialPropertyBlock();
            bands[0].GetPropertyBlock(properties);
            Check(bands.All(band => band.enabled) && Quaternion.Angle(firstRotation, bands[0].transform.rotation) > 15 &&
                properties.GetFloat(Shader.PropertyToID("_Mode")) == 6, "Active armor shows two rotating mineral bands.");
            var reduced = type.GetField("reduced", flags);
            reduced.SetValue(markers, true);
            drawBands.Invoke(markers, new object[] { 1f, 1f });
            var stillRotation = bands[0].transform.rotation;
            drawBands.Invoke(markers, new object[] { 2f, 1f });
            Check(bands.All(band => band.enabled) && Quaternion.Angle(stillRotation, bands[0].transform.rotation) < .01f,
                "Reduced motion keeps the armor cue visible and still.");
            reduced.SetValue(markers, false);
            drawBands.Invoke(markers, new object[] { 10f, 1f });
            Check(bands.All(band => !band.enabled), "Armor expiration hides the bands.");

            var stones = (GameObject[])type.GetField("radialStones", flags).GetValue(markers);
            var grounded = (bool[])type.GetField("radialStoneGrounded", flags).GetValue(markers);
            Array.Fill(grounded, true);
            var draw = type.GetMethod("DrawRadialStoneRise", flags);
            draw.Invoke(markers, new object[] { true, .37f, 1f });
            Check(stones.Take(10).All(stone => stone.activeSelf) && stones.Skip(10).All(stone => !stone.activeSelf),
                "The first ring raises stones before the next wavefronts arrive.");
            draw.Invoke(markers, new object[] { true, 1.25f, 1f });
            Check(stones.All(stone => !stone.activeSelf), "Pulse stones sink after the wave passes.");
        }

        private static void CheckFragment(GameObject instance)
        {
            var visual = instance.GetComponentInChildren<MonolithFragmentVisual>();
            Check(visual != null && visual.IsConfigured && visual.GetComponentInChildren<NetworkObject>() == null,
                "The fragment and its exit copy share an independently animatable presentation.");
            var animator = visual.GetComponent<Animator>();
            var skin = visual.GetComponentInChildren<SkinnedMeshRenderer>();
            var capsule = instance.GetComponent<CapsuleCollider>();
            Check(animator.avatar != null && animator.avatar.isValid && !animator.applyRootMotion &&
                skin.sharedMesh.subMeshCount <= 4 && skin.sharedMaterials.Any(mat => mat.IsKeywordEnabled("_EMISSION")) &&
                Mathf.Approximately(capsule.radius, .39f) && Mathf.Approximately(capsule.height, 1.2f),
                "The fragment uses a valid emissive rig and its existing capsule.");
            var clips = animator.runtimeAnimatorController.animationClips.ToDictionary(clip => clip.name);
            Check(clips.Keys.ToHashSet().SetEquals(new[] { "Form", "Idle", "Run", "Shatter", "Absorb" }) &&
                clips["Run"].isLooping && clips["Idle"].isLooping &&
                Mathf.Abs(clips["Form"].length - MonolithFragmentVisual.FormSeconds) < .022f &&
                Mathf.Abs(clips["Absorb"].length - MonolithFragmentVisual.ExitSeconds) < .022f &&
                Mathf.Abs(clips["Shatter"].length - MonolithFragmentVisual.ExitSeconds) < .022f,
                "All five authored takes match their presentation windows.");

            var references = new SerializedObject(visual);
            Transform Bone(string field) => (Transform)references.FindProperty(field).objectReferenceValue;
            var run = clips["Run"];
            for (int side = 0; side < 2; side++)
            {
                var sole = Bone(side == 0 ? "leftSole" : "rightSole");
                float phase = side * .5f;
                run.SampleAnimation(visual.gameObject, run.length * phase);
                var origin = sole.position;
                for (int contact = 1; contact <= 5; contact++)
                {
                    float travel = contact * .10f;
                    run.SampleAnimation(visual.gameObject, run.length * Mathf.Repeat(phase + travel, 1));
                    Check(Vector3.Distance(origin, sole.position + Vector3.forward * (MonolithFragmentVisual.Stride * travel)) < .055f &&
                        Mathf.Abs(sole.position.y - instance.transform.position.y) < .045f,
                        "A planted fragment sole holds its ground throughout the run cycle.");
                }
            }

            var core = Bone("core");
            clips["Form"].SampleAnimation(visual.gameObject, 0);
            float assemblyHeight = core.position.y;
            clips["Form"].SampleAnimation(visual.gameObject, clips["Form"].length);
            Check(core.position.y - assemblyHeight > .065f && instance.transform.position == Vector3.zero,
                "Formation rises on its own rig while the network actor remains at the spawn point.");
            var mesh = new Mesh();
            try
            {
                Vector2 Height()
                {
                    skin.BakeMesh(mesh);
                    var world = mesh.vertices.Select(vertex => skin.transform.TransformPoint(vertex).y).ToArray();
                    return new Vector2(world.Min(), world.Max());
                }
                clips["Idle"].SampleAnimation(visual.gameObject, 0);
                Vector2 idle = Height();
                float idleHeight = idle.y - idle.x;
                Check(idleHeight is > 1f and < 1.24f && idle.x > -.04f, "The golem fits its grounded combat scale.");
                foreach (string name in new[] { "Shatter", "Absorb" })
                {
                    clips[name].SampleAnimation(visual.gameObject, clips[name].length * .96f);
                    Vector2 exit = Height();
                    Check(exit.y - exit.x < idleHeight * .60f && instance.transform.position == Vector3.zero,
                        "The exit pose contracts its render rig on " + name);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }
        }

        private static void CheckMotion(GameObject instance, BossCombatDefinition definition)
        {
            var animator = instance.GetComponentInChildren<Animator>();
            Check(instance.GetComponent<GuardianVisuals>() == null && instance.GetComponent<MonolithVisuals>() != null &&
                animator != null && animator.avatar != null && animator.avatar.isValid && !animator.applyRootMotion,
                "The fight prefab uses the final Generic skeleton with a fixed simulation root.");
            var clips = animator.runtimeAnimatorController.animationClips.ToDictionary(clip => clip.name);
            Check(clips.Count == 28 && clips.Values.All(clip => AssetDatabase.GetAssetPath(clip) == MonolithVisualSetup.Motion),
                "All 28 states use clips from the Sentinel FBX.");
            var preview = MonolithCombatSetup.Load<GameObject>(MonolithVisualSetup.Preview);
            var previewAnimator = preview.GetComponentInChildren<Animator>();
            Check(previewAnimator != null && previewAnimator.runtimeAnimatorController == animator.runtimeAnimatorController &&
                preview.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh == instance.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh,
                "Contract preview uses the same mesh, rig and idle.");

            foreach (var move in definition.Tactics.Moves)
            {
                int count = definition.Strikes(move.Pattern);
                for (int step = 0; step < count; step++)
                {
                    string name = MonolithVisuals.ClipName(BossState.Attacking, move.Pattern, step);
                    var clip = clips[name];
                    float hit = MonolithVisuals.EventTime(clip, MonolithVisuals.ContactEvent, -1);
                    float end = MonolithVisuals.EventTime(clip, MonolithVisuals.RecoveryEvent, -1);
                    Check(hit > 0 && end > hit, "Contact and recovery markers on " + name);
                    var timing = definition.Attack(move.Pattern, step).Timing;
                    foreach (int rate in new[] { 30, 60, 120 })
                    {
                        float delta = 1f / rate;
                        int first = CombatRules.Ticks(timing.Windup, delta);
                        int last = first + CombatRules.Ticks(timing.Active, delta);
                        float recovery = definition.Recovery(move.Pattern, step, count);
                        int lead = move.Pattern == BossPattern.MonolithThrow ? CombatRules.Ticks(definition.Monolith.ThrowFlight, delta) : 0;
                        Check(Mathf.Approximately(MonolithVisuals.AttackTime(timing, recovery, first - lead, delta, hit, end, lead), hit) &&
                            Mathf.Approximately(MonolithVisuals.AttackTime(timing, recovery, last, delta, hit, end, lead), end),
                            "Contact and follow-through align with quantized attack windows on " + name);
                    }
                }
            }
            foreach (var link in definition.Tactics.Links)
            {
                string name = MonolithVisuals.ClipName(BossState.Preparation, link.To, 0, link.From);
                Check(clips.ContainsKey(name), "A transition into every linked attack, including " + link.From + " to " + link.To);
            }
            Check(MonolithVisuals.ClipName(BossState.Preparation, BossPattern.Sweep, 0, BossPattern.GraniteLine) == "LinkedSweep" &&
                MonolithVisuals.ClipName(BossState.Preparation, BossPattern.EarthFracture, 0, BossPattern.SectorStomp) == "LinkedFracture" &&
                MonolithVisuals.ClipName(BossState.Preparation, BossPattern.Sweep, 0, BossPattern.Punch) == "Sweep",
                "Only the intended links use the granite and fracture transition clips.");
            Check(MonolithVisuals.CrossedFootContact(.49f, .51f, .5f) && MonolithVisuals.CrossedFootContact(.99f, 1.02f, 0) &&
                !MonolithVisuals.CrossedFootContact(.51f, .53f, .5f), "Foot contacts cross a marker only once, including cycle wrap.");

            var markers = new SerializedObject(instance.GetComponent<MonolithMarkers>());
            Transform Anchor(string field) => (Transform)markers.FindProperty(field).objectReferenceValue;
            var model = animator.gameObject;
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh = new Mesh();
            try
            {
                foreach (var clip in clips.Values)
                    for (int index = 0; index <= 8; index++)
                    {
                        clip.SampleAnimation(model, clip.length * index / 8f);
                        skin.BakeMesh(mesh, false);
                        float ground = skin.transform.TransformPoint(0, mesh.bounds.min.y, 0).y;
                        Check(mesh.vertexCount >= 7000 && ground >= -.09f && model.transform.localPosition.sqrMagnitude < .0001f,
                            "Skinned geometry holds at ground level with a static actor root on " + clip.name);
                    }

                foreach (string name in new[] { "Walk", "CombatLeft", "CombatRight" })
                {
                    var clip = clips[name];
                    var sole = Anchor("leftFoot");
                    var direction = name == "Walk" ? Vector3.forward : name == "CombatLeft" ? Vector3.left : Vector3.right;
                    float stride = (name == "Walk" ? MonolithVisuals.ForwardStride : MonolithVisuals.StrafeStride) * animator.transform.lossyScale.x;
                    clip.SampleAnimation(model, 0);
                    Vector3 start = sole.position;
                    for (int step = 1; step <= 6; step++)
                    {
                        float phase = step / 10f;
                        clip.SampleAnimation(model, clip.length * phase);
                        Check(Vector3.Distance(sole.position + direction * (phase * stride), start) < .09f,
                            "The support sole remains planted through " + name);
                    }
                }

                var toss = clips["MonolithThrow"];
                toss.SampleAnimation(model, toss.length * MonolithVisuals.EventTime(toss, MonolithVisuals.ContactEvent, 0));
                Check(Vector3.Distance(Anchor("rightFist").position, markers.FindProperty("projectileReleaseOffset").vector3Value) < .025f,
                    "The boulder release matches the animated fist.");

                foreach (string name in new[] { "GraniteLine", "DoubleSlam", "DoubleSlamSecond", "EarthFracture", "LinkedFracture" })
                {
                    var clip = clips[name];
                    clip.SampleAnimation(model, clip.length * MonolithVisuals.EventTime(clip, MonolithVisuals.ContactEvent, 0));
                    Check(Anchor("rightFist").position.y < .58f && (name == "GraniteLine" || Anchor("leftFist").position.y < .58f),
                        "The painted stone fists reach the floor on " + name);
                }
                var weakPoint = instance.transform.Find("Core Hurtbox").GetComponent<BoxCollider>();
                foreach (string name in new[] { "DoubleSlamSecond", "EarthFracture", "LinkedFracture", "CoreBeam" })
                {
                    var clip = clips[name];
                    foreach (float sample in new[] { .64f, .80f })
                    {
                        clip.SampleAnimation(model, clip.length * sample);
                        var crystal = weakPoint.transform.InverseTransformPoint(Anchor("coreAnchor").position);
                        Check(new Bounds(weakPoint.center, weakPoint.size).Contains(crystal),
                            "The animated crystal enters the simulation hurtbox on " + name);
                    }
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }
        }

        private static void CheckPresentation(MonolithMarkers presentation, SerializedObject markers)
        {
            Check(presentation.IsConfigured, "The live boss prefab has the mineral rig and pose anchors.");
            var rig = (MonolithVfxRig)markers.FindProperty("rigPrefab").objectReferenceValue;
            string path = AssetDatabase.GetAssetPath(rig);
            var emitters = rig.GetComponentsInChildren<ParticleSystem>(true);
            Check(rig.GetComponentsInChildren<Collider>(true).Length == 0 &&
                rig.GetComponentsInChildren<NetworkObject>(true).Length == 0 &&
                emitters.Length == 3 && emitters.Sum(emitter => emitter.main.maxParticles) <= 300 &&
                emitters.All(emitter => emitter.main.simulationSpace == ParticleSystemSimulationSpace.World && !emitter.emission.enabled),
                "Bounded local emitters with no combat actors or colliders.");
            Check(rig.GetComponentsInChildren<Light>(true).Length == 1 &&
                rig.GetComponentInChildren<Light>(true).shadows == LightShadows.None, "One shadowless local VFX light.");
            foreach (var shader in AssetDatabase.GetDependencies(path)
                .Where(dependency => dependency.EndsWith(".shader", StringComparison.Ordinal))
                .Select(AssetDatabase.LoadAssetAtPath<Shader>))
                Check(shader != null && shader.isSupported && !ShaderUtil.ShaderHasError(shader),
                    "Compiled URP shader on the local graphics API.");
            var rigFields = new SerializedObject(rig);
            var telegraphQuad = (Mesh)rigFields.FindProperty("telegraphQuad").objectReferenceValue;
            var telegraphMaterial = (Material)rigFields.FindProperty("telegraphMaterial").objectReferenceValue;
            Check(telegraphQuad.vertexCount == 4 && telegraphQuad.bounds.center == Vector3.zero &&
                telegraphQuad.bounds.size == new Vector3(1, 0, 1) &&
                telegraphMaterial.shader.name == "ContractSlayers/Monolith Telegraph",
                "Danger masks use the centered unit ground quad and the Monolith telegraph shader.");
            var front = (Mesh)rigFields.FindProperty("shockFront").objectReferenceValue;
            var beam = (Mesh)rigFields.FindProperty("beamSleeve").objectReferenceValue;
            var meshes = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(front)).OfType<Mesh>().ToArray();
            Check(meshes.Length == 5 && meshes.Sum(mesh => (int)mesh.GetIndexCount(0) / 3) <= 700 &&
                meshes.All(mesh => mesh.subMeshCount == 1 &&
                    mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0) &&
                    mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal)),
                "Imported mineral meshes have UVs, normals and a bounded triangle count.");
            Check(Mathf.Abs(front.bounds.size.y) < .01f && Mathf.Abs(front.bounds.extents.x - 1) < .02f &&
                Mathf.Abs(beam.bounds.min.y) < .02f && Mathf.Abs(beam.bounds.max.y - 1) < .02f,
                "The ring stays on the ground and the beam spans exactly from origin to the clipped end.");
            int last = 0;
            Check(!MonolithMarkers.AcceptEvent(100, -.02f, .2f, ref last) &&
                MonolithMarkers.AcceptEvent(100, 0, .2f, ref last) &&
                !MonolithMarkers.AcceptEvent(100, .02f, .2f, ref last) &&
                !MonolithMarkers.AcceptEvent(99, .03f, .2f, ref last) &&
                !MonolithMarkers.AcceptEvent(101, .4f, .2f, ref last) &&
                MonolithMarkers.AcceptEvent(102, .1f, .2f, ref last), "Future, stale and replayed ticks cannot repeat visual bursts.");
        }

        private static void CheckNetworked(NetworkObject obj, Type behaviour)
        {
            Check(obj != null && obj.IsSpawnable && obj.GetComponent<NetworkTransform>() != null &&
                obj.NetworkedBehaviours.Any(component => component != null && component.GetType() == behaviour) &&
                AssetDatabase.GetLabels(obj.gameObject).Contains("FusionPrefab"), behaviour.Name + " registered and baked.");
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}

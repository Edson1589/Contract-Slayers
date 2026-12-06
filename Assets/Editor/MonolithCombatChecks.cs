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
            Check(data.HealthAfterFragment(1200, 3000) == 1290 &&
                data.HealthAfterFragment(4000, 9300) == 4279 &&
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
                data.PillarSpacing >= 4.5f && data.PillarClearance >= 2.65f && data.PillarLifetime > data.DebrisLifetime,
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
            Check(definition.VariableStrikes(toss) && definition.Strikes(toss) == 5 &&
                MonolithCombat.BatchCount(0, MonolithCombat.MinThrowVolleys, definition.Strikes(toss)) == 3 &&
                MonolithCombat.BatchCount(.5f, MonolithCombat.MinThrowVolleys, definition.Strikes(toss)) == 4 &&
                MonolithCombat.BatchCount(.99f, MonolithCombat.MinThrowVolleys, definition.Strikes(toss)) == 5 &&
                data.ThrowFlight < .85f && data.Throw.Timing.Windup < 2.05f,
                "Monolith throw uses three to five faster volleys.");
            Check(definition.Recovery(toss, 0, 3) < data.Throw.Timing.Recovery &&
                definition.Recovery(toss, 2, 3) == data.Throw.Timing.Recovery,
                "Consecutive volleys lead into the original closing recovery.");
            Check(MonolithCombat.BatchCount(0, 1, data.MaxFragments) == 1 &&
                MonolithCombat.BatchCount(.99f, 1, data.MaxFragments) == 3 &&
                MonolithCombat.BatchCount(.99f, 1, 2) == 2, "Returning fragments roll one to three within the available slots.");
            Check(data.Fracture.Range == 20 && data.FractureWidth == 3 &&
                MonolithCombat.FractureDirections == 8 && MonolithCombat.HazardCapacity >= MonolithCombat.FractureDirections,
                "Both phases fit eight fissures up to 20 m long and 3 m wide.");
            Check(MonolithCombat.BatchCount(0, MonolithCombat.MinColumns, data.MaxPillars) == 30 &&
                MonolithCombat.BatchCount(.99f, MonolithCombat.MinColumns, data.MaxPillars) == 35,
                "Both column batches roll between 30 and 35.");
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

        private static void CheckArenaAttacks(BossController boss, MonolithCombat data)
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var planColumns = typeof(BossController).GetMethod("PlanMonolithColumns", flags);
            var columns = (Vector3[])typeof(BossController).GetField("plannedMonolithColumns", flags).GetValue(boss);
            var occupied = (Vector3[])typeof(BossController).GetField("occupiedMonolithColumns", flags).GetValue(boss);
            var planThrow = typeof(BossController).GetMethod("PlanMonolithThrow", flags);
            var rocks = (Vector3[])typeof(BossController).GetField("plannedMonolithThrows", flags).GetValue(boss);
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
                    Check(next == MonolithCombat.MinColumns, $"Ruins fits another phase batch with {existing} pillars standing.");
                }
                Check(starts.Count > 35, "Column patterns vary across seeds.");
                foreach (var focus in new[] { caster, caster + Vector3.right * 20, caster - Vector3.right * 20,
                    caster + Vector3.forward * 16, entrance + inward * 2 })
                {
                    Check((bool)planThrow.Invoke(boss, new object[] { physics, arena, focus }), "There is a full volley near arena edges.");
                    Check(rocks.Length == 3, "Each volley has three landing points.");
                    for (int i = 0; i < rocks.Length; i++)
                        Check(Vector3.Distance(rocks[i], rocks[(i + 1) % rocks.Length]) > 2 * data.Throw.Range,
                            "The three shockwaves have distinct footprints.");
                }
                Check((bool)planFractures.Invoke(boss, new object[] { physics, arena, caster, arena.BossSpawn.rotation }) &&
                    fractures.Length == 8 && fractures.Count(reach => reach > 10) >= 3, "Eight fracture routes fit the center of Ruins.");
                var facing = typeof(BossController).GetMethod("MonolithFractureFacing", BindingFlags.NonPublic | BindingFlags.Static);
                for (int i = 0; i < fractures.Length; i++)
                {
                    var from = (Quaternion)facing.Invoke(null, new object[] { arena.BossSpawn.rotation, i });
                    var to = (Quaternion)facing.Invoke(null, new object[] { arena.BossSpawn.rotation, (i + 1) % fractures.Length });
                    Check(Mathf.Abs(Vector3.Angle(from * Vector3.forward, to * Vector3.forward) - 45) < .01f,
                        "The eight visible and damaging lanes are 45 degrees apart.");
                }
                var diagonal = arena.BossSpawn.rotation * Quaternion.Euler(0, 22.5f, 0);
                Check((bool)planFractures.Invoke(boss, new object[] { physics, arena, caster, diagonal }) &&
                    fractures.Any(reach => Mathf.Approximately(reach - 2, data.Fracture.Range)),
                    "An unobstructed fissure reaches its full length from its inner edge.");
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
                if (SceneManager.GetActiveScene() != previous) SceneManager.SetActiveScene(previous);
            }
        }

        private static void CheckFracturePresentation(MonolithMarkers markers)
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var type = typeof(MonolithMarkers);
            Check((bool)type.GetMethod("EnsurePool", flags).Invoke(markers, null), "The Monolith presentation pool initializes.");
            var lanes = (Transform[])type.GetField("fractureLanes", flags).GetValue(markers);
            var stones = (Transform[,])type.GetField("fractureStones", flags).GetValue(markers);
            var draw = type.GetMethod("DrawFracture", flags);
            var volume = new ElementalVolume { Origin = Vector3.forward * 10, Rotation = Quaternion.identity, Size = new Vector2(3, 20) };
            int lane = MonolithCombat.FractureDirections - 1;
            Check(lanes.Length == 8 && stones.GetLength(0) == lanes.Length, "Every fissure has a stone set.");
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

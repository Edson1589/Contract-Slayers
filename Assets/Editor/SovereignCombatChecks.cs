using System;
using System.Linq;
using System.Reflection;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class SovereignCombatChecks
    {
        [MenuItem("Contract Slayers/Validate Ruin Sovereign combat")]
        public static void Run()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Run in Edit Mode.");
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(FinalBossSetup.SovereignData);
            var tuning = data.Sovereign;
            CheckRules(data, tuning);
            CheckAssets(tuning);
            CheckRuinFields();
            Debug.Log("Ruin Sovereign combat checks passed in Edit Mode.");
        }

        private static void CheckRules(BossCombatDefinition data, SovereignCombat tuning)
        {
            var moves = data.Tactics.Moves;
            Require(moves.Length == 18 && moves.Select(move => move.Pattern).Distinct().Count() == moves.Length,
                "Every move must have one cooldown slot.");
            foreach (var pattern in new[] { BossPattern.RuinVortex, BossPattern.RuinFinale })
            {
                var ultimate = moves.Single(move => move.Pattern == pattern);
                Require(ultimate.Group == BossCooldownGroup.Ultimate && ultimate.SharedCooldown >= 12 &&
                    !BossTacticsRules.FitsPressure(10, 1, BossThreat.Obstacle, ultimate), pattern + " shares a cooldown and requires a clear field.");
            }

            int phase = 1;
            Require(LaterBossRules.ShouldTransition(15, 100, phase++), "A deep nonlethal hit triggers phase two.");
            Require(LaterBossRules.ShouldTransition(15, 100, phase++), "The same hit triggers phase three after phase two.");
            Require(!LaterBossRules.ShouldTransition(15, 100, phase) && !LaterBossRules.ShouldTransition(0, 100, 1),
                "Transition latches and death retains priority.");

            Require(tuning.Protection(3) < tuning.Protection(2) && tuning.Protection(2) < tuning.Protection(1) &&
                tuning.Protection(1) < tuning.Protection(0) && tuning.Protection(3) > 0, "Breaking each pillar progressively removes protection.");
            Require(Mathf.Approximately(SovereignCombat.PullStrength(0), 0) && Mathf.Approximately(SovereignCombat.PullStrength(1), 1) &&
                SovereignCombat.PullStrength(.25f) < SovereignCombat.PullStrength(.75f), "The pull ramps during the warning.");
            Require(tuning.CoreDamage > 1 && tuning.CorePosture > 1 &&
                tuning.CoreDuration <= Mathf.Min(tuning.Vortex.Timing.Recovery, tuning.KingdomEnd.Timing.Recovery),
                "Ultimate recovery holds the entire localized weak point window.");
            Require(data.ActionPattern(BossPattern.RuinSweep, 1) == BossPattern.RuinWave &&
                data.ActionPattern(BossPattern.RuinPairMagic, 1) == BossPattern.Stomp &&
                data.ActionPattern(BossPattern.RuinFractureChain, 0) == BossPattern.DoubleSlam &&
                data.ActionPattern(BossPattern.RuinFractureChain, 1) == BossPattern.RuinFracture, "Physical spells link into separately timed strikes.");

            foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                Require(CombatRules.Ticks(tuning.SwordInterval * (SovereignCombat.SwordCapacity - 1), delta) <
                    CombatRules.Ticks(tuning.Arsenal.Timing.Active, delta), "Every sword launches before recovery.");
                int interval = CombatRules.Ticks(SovereignCombat.FieldInterval, delta);
                foreach (int count in new[] { SovereignCombat.MeteorCapacity, SovereignCombat.ObstacleCapacity })
                {
                    var field = new RuinField { Count = count, FirstImpact = 100 };
                    Require(Mathf.Approximately(interval * delta, .1f) &&
                        Mathf.Abs((field.LastImpact(interval) - field.FirstImpact) * delta - (count - 1) * .1f) < .001f,
                        "An entire field keeps the 0.1 s impact cadence.");
                }
                Require(tuning.VortexHold > tuning.Vortex.Timing.Active + tuning.Vortex.Timing.Recovery,
                    "The vortex remains after the boss finishes recovering.");
                Require(CombatRules.Ticks(2 * tuning.FinaleInterval, delta) + CombatRules.Ticks(.2f, delta) <=
                    CombatRules.Ticks(tuning.KingdomEnd.Timing.Active, delta), "Last sector finishes before core exposure.");
            }
            CheckSwordPaths(tuning);
            CheckGuardianTurns();
            for (int step = 0; step < 3; step++)
            {
                var facing = Quaternion.Euler(0, 120 * step, 0) * Vector3.forward;
                Require(CombatRules.InArc(facing, facing * 5, tuning.SectorArc) &&
                    !CombatRules.InArc(facing, -facing * 5, tuning.SectorArc), "Each sector leaves a safe portion of the floor.");
            }
        }

        private static void CheckAssets(SovereignCombat tuning)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(FinalBossSetup.SovereignPrefab);
            Require(root != null && root.GetComponent<SovereignIndicators>() != null, "The arena boss owns encounter indicators.");
            var owner = new SerializedObject(root.GetComponent<BossController>());
            var core = owner.FindProperty("monolithCore").objectReferenceValue as BoxCollider;
            Require(core != null && core.isTrigger && !core.enabled, "The existing localized core starts covered.");
            CheckCoreContact(root);
            var slots = owner.FindProperty("ruinHitboxes");
            Require(slots.arraySize == SovereignCombat.CastSlots, "One independent strike registry per ordinary cast slot.");
            var baked = root.GetComponent<NetworkObject>().NetworkedBehaviours;
            for (int i = 0; i < slots.arraySize; i++)
            {
                var hitbox = slots.GetArrayElementAtIndex(i).objectReferenceValue as MeleeHitbox;
                Require(hitbox != null && hitbox.Team == CombatTeam.Enemies && baked.Contains(hitbox), "Every source is baked in Fusion.");
            }
            Require(owner.FindProperty("terrainHitbox").objectReferenceValue is MeleeHitbox area &&
                area.Team == CombatTeam.Enemies && baked.Contains(area), "One-tick field impacts use the baked terrain strike.");

            foreach (var entity in new[] { tuning.FracturePrefab, tuning.PillarPrefab, tuning.BladeGuardian, tuning.StaffGuardian })
            {
                string path = AssetDatabase.GetAssetPath(entity);
                Require(entity != null && entity.IsSpawnable && entity.GetComponent<Collider>() != null &&
                    Fusion.Editor.NetworkProjectConfigUtilities.TryGetPrefabId(path, out var id) && id.IsValid, "Spawnable, registered, and hittable " + path);
                Require(entity.GetComponentsInChildren<NetworkBehaviour>(true).All(b => entity.NetworkedBehaviours.Contains(b)),
                    "All child simulation components are baked.");
                CheckModel(entity.gameObject);
            }
            foreach (var crystal in new[] { tuning.FracturePrefab, tuning.PillarPrefab })
                Require(crystal.GetComponent<EncounterFocus>() != null && crystal.GetComponent<EncounterObstacle>() != null &&
                    !crystal.GetComponent<Collider>().isTrigger, "Crystals combine damageable focus and solid cover.");
            var wall = tuning.FracturePrefab.GetComponent<BoxCollider>();
            var wallArt = new SerializedObject(tuning.FracturePrefab.GetComponent<EncounterObstacle>()).FindProperty("standing");
            Require(new Vector2(wall.size.x, wall.size.z) == SovereignCombat.FractureSize &&
                ((GameObject)wallArt.objectReferenceValue).transform.childCount == SovereignCombat.FractureCrystals,
                "A complete crystal line matches its impact footprint and collision.");
            var blade = new SerializedObject(tuning.BladeGuardian.GetComponent<EncounterSummon>());
            var staff = new SerializedObject(tuning.StaffGuardian.GetComponent<EncounterSummon>());
            Require(blade.FindProperty("rangedSpacing").floatValue == 0 && staff.FindProperty("rangedSpacing").floatValue > 0 &&
                blade.FindProperty("attack").FindPropertyRelative("Parryable").boolValue &&
                !staff.FindProperty("attack").FindPropertyRelative("Parryable").boolValue, "Guardian roles have different threat ranges and defenses.");
            Require(blade.FindProperty("moveSpeed").floatValue > 3.15f && staff.FindProperty("moveSpeed").floatValue > 2.75f,
                "Both guardian roles move faster.");
            Require(blade.FindProperty("cooldown").floatValue < 2.35f && staff.FindProperty("cooldown").floatValue < 3,
                "Both roles recover sooner between their own attacks.");
            Require(tuning.SwordModels.Length == 3 && tuning.SwordModels.Distinct().Count() == 3, "Three distinct Blender blades.");
            foreach (var prop in tuning.SwordModels.Concat(new[] { tuning.BoltModel, tuning.MeteorModel, tuning.VortexModel, tuning.ArmorShard }))
                CheckModel(prop);
        }

        private static void CheckSwordPaths(SovereignCombat tuning)
        {
            var flags = BindingFlags.Static | BindingFlags.NonPublic;
            var offset = typeof(SovereignCombat).GetMethod("SwordOffset", flags);
            var steer = typeof(SovereignCombat).GetMethod("SteerSword", flags);
            var spread = typeof(SovereignCombat).GetMethod("SwordSpreadProgress", flags);
            var hunter = AssetDatabase.LoadAssetAtPath<HunterDefinition>("Assets/09_Data/Hunters/DefaultHunter.asset");
            Require(tuning.SwordSpeed > hunter.SprintSpeed && tuning.SwordSpeed < 15,
                "The blade slows down while still outrunning a sprinting hunter.");
            foreach (int hz in new[] { 30, 60, 120 })
            {
                int windup = CombatRules.Ticks(tuning.Arsenal.Timing.Windup, 1f / hz);
                float TravelAt(int elapsed) => (float)spread.Invoke(null, new object[] { elapsed, windup }) *
                    SovereignCombat.SwordSpreadDistance;
                Require(TravelAt(0) == 0 && TravelAt(windup / 2) is > 0 and < SovereignCombat.SwordSpreadDistance &&
                    Mathf.Approximately(TravelAt(CombatRules.Ticks(tuning.Arsenal.Timing.Windup * .7f, 1f / hz)),
                        SovereignCombat.SwordSpreadDistance), "The blades spread outward and turn before the first launch.");
            }
            foreach (int count in Enumerable.Range(20, SovereignCombat.SwordCapacity - 19))
            {
                var starts = Enumerable.Range(0, count)
                    .Select(i => (Vector3)offset.Invoke(null, new object[] { i, count })).ToArray();
                Require(starts.All(p => p.z < 0 && p.y > 1.5f) && starts.Any(p => p.x < -1.7f) &&
                    starts.Any(p => p.x > 1.7f) && starts.Distinct().Count() == count,
                    "Every formation leaves the front open and surrounds both sides at distinct positions.");
            }
            float delta = 1f / 60;
            var target = Vector3.forward * 12;
            var point = Vector3.zero;
            var direction = Vector3.forward;
            float deviation = 0, closest = 12;
            for (int tick = 0; tick < CombatRules.Ticks(tuning.SwordFlight, delta); tick++)
            {
                direction = (Vector3)steer.Invoke(null, new object[] { direction, target - point, tick * delta, 7, delta });
                point += direction * tuning.SwordSpeed * delta;
                deviation = Mathf.Max(deviation, Mathf.Abs(point.x));
                closest = Mathf.Min(closest, Vector3.Distance(point, target));
            }
            Require(deviation > .35f && closest < .5f, "The blade changes course while closing on its hunter.");
        }

        private static void CheckGuardianTurns()
        {
            var priority = typeof(SovereignCombat).GetMethod("EarlierGuardianTurn", BindingFlags.Static | BindingFlags.NonPublic);
            bool Earlier(int ready, int slot, int otherReady, int otherSlot) =>
                (bool)priority.Invoke(null, new object[] { ready, slot, otherReady, otherSlot });
            Require(Earlier(120, 3, 144, 0) && !Earlier(144, 0, 120, 3) && Earlier(120, 1, 120, 2),
                "A staff guardian waiting longest acts before a blade that just recovered. Ties resolve by slot.");
        }

        private static void CheckRuinFields()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/00_Scenes/Arenas/RuinThrone.unity");
            try
            {
                var arena = ExpeditionScene.RequireContext(scene);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FinalBossSetup.SovereignPrefab);
                var tuning = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(FinalBossSetup.SovereignData).Sovereign;
                var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                root.transform.position = arena.BossSpawn.position;
                Physics.SyncTransforms();
                var boss = root.GetComponent<BossController>();
                var plan = typeof(BossController).GetMethod("PlanRuinSites", BindingFlags.Instance | BindingFlags.NonPublic);
                var sites = (Vector3[])typeof(BossController).GetField("plannedRuinSites", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(boss);
                for (int seed = 1; seed <= 16; seed++)
                {
                    Check(RuinHazardKind.Meteor, SovereignCombat.MeteorCapacity, SovereignCombat.MinMeteors, 2.7f);
                    Check(RuinHazardKind.Fracture, SovereignCombat.ObstacleCapacity, 15, 3.1f);
                    Check(RuinHazardKind.Vortex, SovereignCombat.VortexCapacity, 3, 7.8f);

                    void Check(RuinHazardKind kind, int wanted, int minimum, float gap)
                    {
                        int count = (int)plan.Invoke(boss, new object[]
                            { scene.GetPhysicsScene(), arena, kind, wanted, seed * 397, root.transform.position, Quaternion.identity });
                        Require(count >= minimum && count <= wanted, $"{kind} places {count} sites for seed {seed}.");
                        for (int i = 0; i < count; i++)
                            for (int j = 0; j < i; j++)
                                Require(Vector3.Distance(sites[i], sites[j]) >= gap, $"{kind} sites leave space between hazards.");
                    }
                }

                object[] wallArgs = { scene.GetPhysicsScene(), arena, RuinHazardKind.Fracture, SovereignCombat.ObstacleCapacity,
                    397, root.transform.position, Quaternion.identity };
                int walls = (int)plan.Invoke(boss, wallArgs);
                for (int i = 0; i < walls; i++)
                {
                    var crystal = (GameObject)PrefabUtility.InstantiatePrefab(tuning.FracturePrefab.gameObject, scene);
                    crystal.transform.SetPositionAndRotation(sites[i], (Quaternion)wallArgs[6]);
                }
                Physics.SyncTransforms();
                wallArgs[2] = RuinHazardKind.Meteor;
                wallArgs[3] = SovereignCombat.MeteorCapacity;
                wallArgs[4] = 613;
                Require((int)plan.Invoke(boss, wallArgs) >= SovereignCombat.MinMeteors,
                    "Phase-three rain still places a complete wave around solid crystal lines.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void CheckModel(GameObject prefab)
        {
            var skin = prefab.GetComponentInChildren<SkinnedMeshRenderer>();
            var renderer = (Renderer)skin ?? prefab.GetComponentInChildren<MeshRenderer>();
            var mesh = skin != null ? skin.sharedMesh : renderer.GetComponent<MeshFilter>().sharedMesh;
            Require(mesh != null && mesh.vertexCount < 6500 &&
                renderer.bounds.size.y > .4f && renderer.bounds.size.y < 3.1f &&
                AssetDatabase.GetAssetPath(mesh).StartsWith(SovereignCombatSetup.Art, StringComparison.Ordinal) &&
                renderer.sharedMaterials.All(m => m != null &&
                    (m.shader.name == "Universal Render Pipeline/Lit" || m.shader.name == "Contract Slayers/Environment/Textured Toon")) &&
                renderer.sharedMaterials.Select(m => m.name).Distinct().Count() >= 2, "Imported game-scale mesh and palette on " + prefab.name);
        }

        private static void CheckCoreContact(GameObject prefab)
        {
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, preview);
                var owner = new SerializedObject(root.GetComponent<BossController>());
                var core = (BoxCollider)owner.FindProperty("monolithCore").objectReferenceValue;
                core.enabled = true;
                Physics.SyncTransforms();
                Vector3 chest = core.transform.TransformPoint(core.center);
                Vector3 facing = core.transform.forward;
                Require(CombatWeakPoint.Touches(core, chest + 1.5f * facing, -facing, 90, 2, out _) &&
                    !CombatWeakPoint.Touches(core, chest - 1.5f * facing, facing, 90, 2, out _),
                    "Only a frontal sword contact reaches the localized weak point.");
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static void Require(bool condition, string reason)
        {
            if (!condition) throw new InvalidOperationException(reason);
        }
    }
}

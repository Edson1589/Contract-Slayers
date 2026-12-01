using System;
using System.Linq;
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
            Debug.Log("Ruin Sovereign combat checks passed in Edit Mode.");
        }

        private static void CheckRules(BossCombatDefinition data, SovereignCombat tuning)
        {
            var moves = tuning.Moves.Append(tuning.Finale).ToArray();
            Require(tuning.Moves.Length <= SovereignCombat.MoveCapacity && moves.Select(m => m.Pattern).Distinct().Count() == moves.Length,
                "Every move must have one cooldown slot.");
            foreach (var pattern in new[] { BossPattern.Sweep, BossPattern.FrontalPair, BossPattern.Stomp, BossPattern.DoubleSlam, BossPattern.RuinArsenal })
                Require(moves.Any(m => m.Pattern == pattern && m.Phase == 1), pattern + " is available in all phases.");
            foreach (var pattern in new[] { BossPattern.RuinFracture, BossPattern.RuinPillars, BossPattern.RuinGuardians, BossPattern.RuinRain })
                Require(moves.Any(m => m.Pattern == pattern && m.Phase == 2), pattern + " unlocks in phase two.");
            foreach (var pattern in new[] { BossPattern.RuinVortex, BossPattern.RuinFinale })
                Require(moves.Any(m => m.Pattern == pattern && m.Phase == 3) && !SovereignCombat.AllowsSecondary(pattern) &&
                    !SovereignCombat.AllowsGuardianAttack(pattern), pattern + " unlocks in phase three and runs alone.");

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
                Require(CombatRules.Ticks(tuning.SwordInterval * (tuning.Swords - 1), delta) +
                    CombatRules.Ticks(15 / tuning.SwordSpeed, delta) <= CombatRules.Ticks(tuning.Arsenal.Timing.Active, delta),
                    "Arsenal winds down before its recovery window.");
                Require(CombatRules.Ticks(4 * tuning.RainInterval, delta) + CombatRules.Ticks(.18f, delta) <=
                    CombatRules.Ticks(tuning.Rain.Timing.Active, delta), "Four-player rain finishes before recovery.");
                Require(CombatRules.Ticks(2 * tuning.FinaleInterval, delta) + CombatRules.Ticks(.2f, delta) <=
                    CombatRules.Ticks(tuning.KingdomEnd.Timing.Active, delta), "Last sector finishes before core exposure.");
                var sword = new ElementalVolume { Origin = Vector3.zero, Destination = 15 * Vector3.forward, StartTick = 42, EndTick = 42 + CombatRules.Ticks(1, delta) };
                Require(sword.Position(41) == sword.Origin && sword.Position(sword.EndTick - 1) == sword.Destination &&
                    sword.Position(44).x == 0, "A sword follows its committed path for its full lifetime.");
            }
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
            Require(slots.arraySize == SovereignCombat.HazardCapacity, "One independent strike registry per hazard slot.");
            var baked = root.GetComponent<NetworkObject>().NetworkedBehaviours;
            for (int i = 0; i < slots.arraySize; i++)
            {
                var hitbox = slots.GetArrayElementAtIndex(i).objectReferenceValue as MeleeHitbox;
                Require(hitbox != null && hitbox.Team == CombatTeam.Enemies && baked.Contains(hitbox), "Every source is baked in Fusion.");
            }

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
            var blade = new SerializedObject(tuning.BladeGuardian.GetComponent<EncounterSummon>());
            var staff = new SerializedObject(tuning.StaffGuardian.GetComponent<EncounterSummon>());
            Require(blade.FindProperty("rangedSpacing").floatValue == 0 && staff.FindProperty("rangedSpacing").floatValue > 0 &&
                blade.FindProperty("attack").FindPropertyRelative("Parryable").boolValue &&
                !staff.FindProperty("attack").FindPropertyRelative("Parryable").boolValue, "Guardian roles have different threat ranges and defenses.");
            Require(tuning.SwordModels.Length == 3 && tuning.SwordModels.Distinct().Count() == 3, "Three distinct Blender blades.");
            foreach (var prop in tuning.SwordModels.Concat(new[] { tuning.BoltModel, tuning.MeteorModel, tuning.VortexModel, tuning.ArmorShard }))
                CheckModel(prop);
        }

        private static void CheckModel(GameObject prefab)
        {
            var mesh = prefab.GetComponentInChildren<MeshFilter>();
            var renderer = mesh.GetComponent<MeshRenderer>();
            Require(mesh.sharedMesh != null && mesh.sharedMesh.vertexCount < 6500 &&
                renderer.bounds.size.y > .4f && renderer.bounds.size.y < 3.1f &&
                AssetDatabase.GetAssetPath(mesh.sharedMesh).StartsWith(SovereignCombatSetup.Art, StringComparison.Ordinal) &&
                renderer.sharedMaterials.All(m => m != null && m.shader.name == "Universal Render Pipeline/Lit") &&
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

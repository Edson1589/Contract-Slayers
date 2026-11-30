using System;
using System.Linq;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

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
            Debug.Log("Crypt combat: PASS - phase, cadence, defense, interruption, clearance, model bounds, prefab bindings and Fusion registration. Edit Mode only.");
        }

        private static void CheckRules(BossCombatDefinition definition)
        {
            var crypt = definition.Crypt;
            Check(definition.Variant == BossVariant.Executioner && definition.Boss.MaxHealth == 2850 &&
                !BossRules.ShouldTransition(1426, 2850, 1) && BossRules.ShouldTransition(1425, 2850, 1) &&
                !BossRules.ShouldTransition(1425, 2850, 2), "The pact begins once at half health.");
            Check(crypt.Moves.Length == CryptCombat.MoveCount && crypt.Moves.All(move => move.Weight > 0 && move.Cooldown > 0) &&
                crypt.Moves.Select(move => move.Pattern).Distinct().Count() == CryptCombat.MoveCount &&
                crypt.PhaseTwoStepCooldown < crypt.Moves.Single(move => move.Pattern == BossPattern.CryptStep).Cooldown,
                "Each move has authored tuning and phase two enables faster spectral steps.");
            foreach (var move in new[] { BossPattern.CryptEchoes, BossPattern.CryptCircle, BossPattern.CryptSentence,
                BossPattern.CryptReplay, BossPattern.CryptRiposte })
                Check(!CryptCombat.PhaseAllows(move, 1) && CryptCombat.PhaseAllows(move, 2), "Phase gate for " + move);
            Check(crypt.StepThrust.Parryable && !crypt.StepThrust.Unblockable && crypt.StepThrust.Damage == definition.Thrust.Damage &&
                crypt.Hands.Unblockable && crypt.Sentence.Unblockable && !crypt.Echo.Parryable && !crypt.Echo.Unblockable &&
                crypt.Soul.IsArea && !crypt.Soul.Unblockable && crypt.Wave.IsArea && !crypt.Wave.Unblockable, "Shared defense flags.");
            Check(crypt.Feint.Timing.Windup > definition.Overhead.Timing.Windup &&
                definition.ActionPattern(BossPattern.CryptReplay, 1) == BossPattern.Sweep &&
                definition.ActionPattern(BossPattern.CryptRiposte, 0) == BossPattern.Combo &&
                definition.ActionPattern(BossPattern.CryptRiposte, 1) == BossPattern.Thrust &&
                definition.Strikes(BossPattern.CryptFeint, 2, 0) == 2 && definition.Strikes(BossPattern.CryptRiposte, 2, 0) == 2,
                "The feint and new branches retain separate windups and recovery.");
            Check(!CryptCombat.ShouldInterrupt(16, 20, 37) && CryptCombat.ShouldInterrupt(17, 20, 37) &&
                !CryptCombat.ShouldInterrupt(37, 0, 37), "Only effective posture during the charge can interrupt it.");
            Check(!CryptCombat.HasSpace(Vector3.zero, new Vector3(1.25f, 3, 0), 1.4f) &&
                CryptCombat.HasSpace(Vector3.zero, new Vector3(1.45f, .1f, 0), 1.4f), "Landing checks planar hunter clearance.");
            Check(crypt.MaxSummons is >= 2 and <= CryptCombat.SummonCapacity && crypt.SummonLifetime < crypt.CircleLifetime &&
                crypt.CircleLifetime < crypt.Moves.Single(move => move.Pattern == BossPattern.CryptCircle).Cooldown &&
                crypt.LinkedDamage > 1 && crypt.LinkedSpeed > 1 && crypt.LinkedIncomingDamage < 1 &&
                crypt.WeakenDamage > 1 && crypt.WeakenPosture > 1 && crypt.SoulLifetime <= 4 &&
                crypt.SlowSpeedMultiplier < 1 && crypt.SlowDuration > 0, "Bounded minions, source, homing and slow with measurable buffs.");
            foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                int landing = CombatRules.Ticks(crypt.StepReappearTime, delta);
                Check(landing * delta >= 1.1f && (CombatRules.Ticks(crypt.StepThrust.Timing.Windup, delta) - landing) * delta > .65f,
                    "An arrival marker precedes teleportation and the thrust retains its own reaction window.");
                Check(CombatRules.Ticks(crypt.EchoInterval, delta) > CombatRules.Ticks(crypt.Echo.Timing.Active + .65f, delta),
                    "Echo impacts cannot share an active window.");
            }
        }

        private static void CheckAssets(CryptCombat crypt)
        {
            var prefab = CryptCombatSetup.Load<GameObject>(FinalBossSetup.ExecutionerPrefab);
            var boss = prefab.GetComponent<BossController>();
            var network = prefab.GetComponent<NetworkObject>();
            var damageSlots = new SerializedObject(boss).FindProperty("cryptHitboxes");
            Check(damageSlots.arraySize == CryptCombat.HazardCapacity &&
                new SerializedObject(boss).FindProperty("cryptBody").objectReferenceValue is CapsuleCollider, "Boss damage slots and body.");
            for (int i = 0; i < damageSlots.arraySize; i++)
                Check(damageSlots.GetArrayElementAtIndex(i).objectReferenceValue is MeleeHitbox box && box.Team == CombatTeam.Enemies &&
                    network.NetworkedBehaviours.Contains(box), "Each hazard owns a baked enemy hit ledger.");
            var markers = new SerializedObject(prefab.GetComponent<CryptMarkers>());
            Check(markers.FindProperty("warningMaterial").objectReferenceValue is Material &&
                markers.FindProperty("body").arraySize >= 1, "Warnings and teleport body have prefab bindings.");
            foreach (var name in new[] { "echo", "soul", "debris" })
                Check(markers.FindProperty(name).objectReferenceValue is GameObject model &&
                    model.GetComponentInChildren<MeshFilter>()?.sharedMesh != null &&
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
                    summon.GetComponentsInChildren<MeshRenderer>().Length is >= 4 and <= 8 &&
                    new SerializedObject(summon.GetComponent<EncounterSummon>()).FindProperty("warning").objectReferenceValue is LineRenderer,
                    "Armed skeleton meshes combine by material and carry a melee warning.");
            }
            CheckRegistered<EncounterFocus>(crypt.Focus);
            Check(crypt.Focus.GetComponent<BoxCollider>() != null &&
                new SerializedObject(crypt.Focus.GetComponent<EncounterFocus>()).FindProperty("circle").objectReferenceValue is Transform circle &&
                circle.GetComponentInChildren<MeshFilter>()?.sharedMesh != null, "A hittable source owns the imported ritual geometry.");
            var stage = EditorSceneManager.NewPreviewScene();
            try
            {
                var skeleton = (GameObject)PrefabUtility.InstantiatePrefab(crypt.Skeletons[0].gameObject, stage);
                var pieces = skeleton.GetComponentsInChildren<MeshRenderer>();
                var bounds = pieces[0].bounds;
                foreach (var piece in pieces) bounds.Encapsulate(piece.bounds);
                Check(bounds.min.y >= -.09f && bounds.max.y >= 1.7f && bounds.max.y < 2.6f &&
                    bounds.size.x > .7f && bounds.size.z < .7f, "Skeleton imports at meter scale, with an upright ground pivot.");
                var echo = (GameObject)PrefabUtility.InstantiatePrefab(
                    markers.FindProperty("echo").objectReferenceValue, stage);
                CheckEcho(echo);
            }
            finally { EditorSceneManager.ClosePreviewScene(stage); }
        }

        private static void CheckEcho(GameObject echo)
        {
            var skins = echo.GetComponentsInChildren<SkinnedMeshRenderer>();
            Check(echo.GetComponentInChildren<Animator>() == null && skins.Length == 2 &&
                skins.All(skin => skin.enabled && skin.bones.Length > 0 && skin.bones.All(bone => bone != null && bone.IsChildOf(echo.transform))),
                "The echo stands in a fixed pose with its complete rig, body and weapon.");
            var skin = skins.Single(renderer => renderer.name == "AshGuardianMesh");
            var axe = echo.GetComponentsInChildren<MeshRenderer>().Single(renderer => renderer.name == "ExecutionAxeHead").bounds;
            var mesh = new Mesh();
            try
            {
                skin.BakeMesh(mesh, useScale: true);
                var vertices = mesh.vertices;
                var body = new Bounds(skin.transform.TransformPoint(vertices[0]), Vector3.zero);
                foreach (var vertex in vertices) body.Encapsulate(skin.transform.TransformPoint(vertex));
                Check(body.min.y >= -.25f && body.min.y <= .18f && body.max.y >= 2.6f && body.max.y <= 3.1f &&
                    body.size.x <= 2.25f && body.size.z >= .75f && body.size.z <= 1.8f &&
                    axe.center.y >= 1.2f && axe.center.y <= 3.2f && (axe.center - body.center).magnitude <= 2f,
                    "The full echo silhouette stands at boss scale with its axe within reach.");
            }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }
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
    }
}

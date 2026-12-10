using System;
using System.Linq;
using ContractSlayers;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class ExpeditionRuleChecks
    {
        public static void Run()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Expedition checks are edit-mode only.");
            var contract = AssetDatabase.LoadAssetAtPath<ContractDefinition>(ExpeditionSetup.ContractPath);
            Check(contract != null && contract.IsAvailable && contract.Id == "ash-guardian-normal" && contract.PhaseCount == 2,
                "The initial normal contract must have a stable identity and two phases.");
            Check(contract.ExpectedCoins == HuntResultRules.Coins[0] && contract.ExpectedIron == 2 && contract.ExpectedExperience == 0,
                "The expected payment does not match the checklist.");
            var preparation = new SoloPreparation();
            Check(!preparation.Confirm() && !preparation.TryStart(), "An empty proposal cannot start an expedition.");
            preparation.Propose(contract);
            Check(!preparation.TryStart(), "A valid proposal still requires confirmation.");
            Check(preparation.Confirm() && preparation.TryStart() && !preparation.TryStart(), "Repeated clicks must start only one expedition.");
            preparation.Propose(contract);
            Check(!preparation.Ready && !preparation.Starting && !preparation.TryStart(), "A changed/repeated proposal must clear readiness.");
            Check(preparation.Confirm(), "The player must be able to confirm again.");
            preparation.ResetReady();
            Check(preparation.Selected == contract && !preparation.Ready, "Returning must preserve the proposal but clear confirmation.");
            var invalid = UnityEngine.Object.Instantiate(contract);
            try
            {
                invalid.EncounterPrefab = null;
                preparation.Propose(invalid);
                Check(!preparation.Confirm() && !preparation.TryStart(), "An unavailable contract must be rejected.");
            }
            finally { UnityEngine.Object.DestroyImmediate(invalid); }
            var systems = AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionSetup.SystemsPath);
            Check(systems != null, "The persistent systems prefab is missing.");
            var inputComponent = systems.GetComponentInChildren<HunterInput>(true);
            var actions = (InputActionAsset)new SerializedObject(inputComponent).FindProperty("actions").objectReferenceValue;
            Check(actions.FindAction("Gameplay/Interact", true).bindings.Any(b => b.path == "<Keyboard>/f") &&
                actions.FindAction("Gameplay/Heal", true).bindings.Any(b => b.path == "<Keyboard>/q"), "Interaction and healing must use the documented controls.");
            Check(EditorBuildSettings.scenes.First(s => s.enabled).path == ExpeditionSetup.MenuPath, "The main menu must be the build entry point.");
            foreach (string path in new[] { ExpeditionSetup.MenuPath, ExpeditionSetup.RefugePath, ExpeditionSetup.ArenaPath })
            {
                Check(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == path && s.guid.ToString() == AssetDatabase.AssetPathToGUID(path)), "Missing or stale build scene: " + path);
                Check(SceneUtility.GetBuildIndexByScenePath(path) >= 0, "Scene cannot resolve by build index: " + path);
                InspectScene(path);
            }
            CheckSceneContextIsolation();
            Check(systems != null && systems.GetComponentsInChildren<TrialSession>(true).Length == 1 &&
                systems.GetComponentsInChildren<ExpeditionHud>(true).Length == 1 && systems.GetComponentsInChildren<TrialHud>(true).Length == 1,
                "The persistent prefab must contain one session, one screen controller and the existing HUD.");
            foreach (var component in systems.GetComponentsInChildren<MonoBehaviour>(true)) References(component);
            var boss = AssetDatabase.LoadAssetAtPath<GameObject>(BossSetup.PrefabPath);
            Check(boss.GetComponent<SessionAudioVolume>() != null, "Boss effects must obey the effects volume.");
            Check(boss.GetComponentsInChildren<NetworkBehaviour>(true).All(b => boss.GetComponent<NetworkObject>().NetworkedBehaviours.Contains(b)), "Boss network behaviours must remain baked.");
            BossRuleChecks.Run(AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(BossSetup.DataPath),
                AssetDatabase.LoadAssetAtPath<CombatDefinition>(CombatSetup.DataPath));
            Check(UnityEngine.Object.FindObjectsByType<NetworkRunner>().Length == 0, "No runner may be started by edit-mode checks.");
            Debug.Log("Phase 4 edit-mode checks passed: readiness/repeated starts, contract data, controls, scene contexts, safe threshold geometry, serialized references, audio routing and existing combat rules. No gameplay was run.");
        }

        private static void InspectScene(string path)
        {
            var previous = SceneManager.GetActiveScene();
            var scene = SceneManager.GetSceneByPath(path);
            bool alreadyLoaded = scene.IsValid() && scene.isLoaded;
            if (!alreadyLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var components = roots.SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true)).ToArray();
                foreach (var component in components) References(component);
                if (path == ExpeditionSetup.MenuPath)
                {
                    Check(components.OfType<TrialSession>().Count() == 1 && components.OfType<TrialSession>().Single().IsExpedition, "Menu session is missing.");
                    Check(components.OfType<EventSystem>().Count() == 1 && roots.SelectMany(r => r.GetComponentsInChildren<AudioListener>(true)).Count(a => a.isActiveAndEnabled) == 1,
                        "The menu must own one EventSystem and AudioListener.");
                    return;
                }
                Check(!components.OfType<TrialSession>().Any() && !components.OfType<TrialHud>().Any() && !components.OfType<EventSystem>().Any(),
                    "Travel scenes must not duplicate persistent systems.");
                Check(roots.SelectMany(r => r.GetComponentsInChildren<AudioListener>(true)).Count(a => a.isActiveAndEnabled) == 0, "Travel scenes must not steal the AudioListener.");
                var context = ExpeditionScene.RequireContext(scene);
                Check(context.HunterSpawn != null, "A safe Hunter spawn is required.");
                if (context.IsRefuge)
                {
                    foreach (RefugeService service in Enum.GetValues(typeof(RefugeService)))
                        Check(components.OfType<RefugeInteraction>().Count(s => s.Service == service && s.Range > 0) == 1, "Missing/duplicate refuge service: " + service);
                }
                else
                {
                    Check(context.BossSpawn != null && context.Threshold != null && context.ArenaGate != null && context.Threshold.isTrigger,
                        "The arena needs a boss anchor, threshold and gate.");
                    Check(!context.IsAtThreshold(context.HunterSpawn.position) && !context.ArenaGate.enabled && context.IsAtThreshold(context.Threshold.bounds.center),
                        "The Hunter must spawn outside the threshold with an open gate.");
                    Check(context.HunterSpawn.position.z < context.ArenaGate.transform.position.z && context.ArenaGate.transform.position.z < context.Threshold.transform.position.z,
                        "The gate must close behind the Hunter after crossing the threshold.");
                    CheckArenaEntry(context);
                }
            }
            finally
            {
                if (!alreadyLoaded) EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
        }

        [MenuItem("Contract Slayers/Validate Refuge Tutorial Route (Edit Mode)")]
        public static void RunTutorial()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Tutorial checks require Edit Mode.");
            var systems = AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionSetup.SystemsPath);
            Check(systems != null && systems.GetComponentsInChildren<ExpeditionHud>(true).Length == 1 &&
                systems.GetComponentsInChildren<UiUpgradeView>(true).Length == 1, "The tutorial must use the existing HUD and view.");
            var input = systems.GetComponentInChildren<HunterInput>(true);
            var actions = (InputActionAsset)new SerializedObject(input).FindProperty("actions").objectReferenceValue;
            Check(actions.FindAction("UI/TutorialContinue", true).bindings.Single().path == "<Keyboard>/enter",
                "The tutorial's continue action must come from the shared input asset.");
            var refuge = EditorSceneManager.OpenPreviewScene(TrialSession.RefugeScenePath);
            try
            {
                var context = ExpeditionScene.RequireContext(refuge);
                Check(context.IsRefuge, "The tour must use the playable refuge.");
                var stations = refuge.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<RefugeInteraction>()).ToArray();
                CheckTutorialRoute(stations);
            }
            finally { EditorSceneManager.ClosePreviewScene(refuge); }
            Debug.Log("Refuge tutorial route verified in Edit Mode. Two control steps, four authored stations and the contract board last.");
        }

        private static void CheckTutorialRoute(RefugeInteraction[] stations)
        {
            var rules = typeof(RefugeTutorialStep).Assembly.GetType("ContractSlayers.RefugeTutorial");
            var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            var target = rules.GetMethod("Target", flags);
            var advance = rules.GetMethod("Advance", flags);
            RefugeTutorialStep Next(RefugeTutorialStep step, bool confirmed, RefugeService? nearby = null) =>
                (RefugeTutorialStep)advance.Invoke(null, new object[] { step, confirmed, nearby });

            Check(Next(RefugeTutorialStep.Movement, false) == RefugeTutorialStep.Movement &&
                Next(RefugeTutorialStep.Movement, true) == RefugeTutorialStep.Combat &&
                Next(RefugeTutorialStep.Combat, true) == RefugeTutorialStep.Preparation,
                "Controls advance with confirmation alone.");
            var remaining = Enum.GetValues(typeof(RefugeService)).Cast<RefugeService>().ToHashSet();
            var step = RefugeTutorialStep.Preparation;
            for (; step < RefugeTutorialStep.Ready; step = Next(step, false, (RefugeService)target.Invoke(null, new object[] { step })))
            {
                var service = (RefugeService)target.Invoke(null, new object[] { step });
                var station = stations.SingleOrDefault(s => s.Service == service && s.isActiveAndEnabled);
                Check(remaining.Remove(service) && station != null && station.Range > 0 &&
                    !string.IsNullOrWhiteSpace(station.DisplayName) && station.GetComponentInChildren<TMPro.TMP_Text>() != null,
                    "The tour needs each existing service, its interaction range and its sign: " + service);
                Check(Next(step, true) == step && Next(step, false, service) != step &&
                    (step == RefugeTutorialStep.Contracts) == (service == RefugeService.Contracts),
                    "Arrive at the matching station. Visit contracts last.");
            }
            Check(remaining.Count == 0 && step == RefugeTutorialStep.Ready &&
                Next(step, true, RefugeService.Contracts) == RefugeTutorialStep.Ready, "The tour must cover every service and stop at the debrief.");
        }

        private static void CheckArenaEntry(ExpeditionScene context)
        {
            Vector3 inside = context.BossSpawn.position;
            Vector3 outside = context.HunterSpawn.position;
            Check(!context.IsAtThreshold(inside), "The leading hunter fixture must be past the thin threshold trigger.");
            Check(!context.AreHuntersInsideArena(Array.Empty<Vector3>()), "An empty party cannot start an encounter.");
            Check(context.AreHuntersInsideArena(new[] { context.Threshold.bounds.center }), "A solo online hunter must cross the entry plane.");
            for (int count = 1; count <= 4; count++)
            {
                var positions = Enumerable.Repeat(inside, count).ToArray();
                Check(context.AreHuntersInsideArena(positions), "Hunters beyond the trigger must count as inside for every group size.");
                for (int waiting = 0; waiting < count; waiting++)
                {
                    positions[waiting] = outside;
                    Check(!context.AreHuntersInsideArena(positions), "Any hunter outside must keep the gate open, regardless of player order.");
                    positions[waiting] = inside;
                }
                Check(context.AreHuntersInsideArena(positions), "The final hunter entering must allow combat to start.");
            }
        }
        private static void CheckSceneContextIsolation()
        {
            var previous = SceneManager.GetActiveScene();
            var opened = new System.Collections.Generic.List<Scene>();
            try
            {
                foreach (string path in new[] { ExpeditionSetup.RefugePath, ExpeditionSetup.ArenaPath })
                    if (!SceneManager.GetSceneByPath(path).isLoaded)
                        opened.Add(EditorSceneManager.OpenScene(path, OpenSceneMode.Additive));
                var refuge = ExpeditionScene.RequireContext(SceneManager.GetSceneByPath(ExpeditionSetup.RefugePath));
                var arena = ExpeditionScene.RequireContext(SceneManager.GetSceneByPath(ExpeditionSetup.ArenaPath));
                Check(refuge.IsRefuge && !arena.IsRefuge && refuge != arena,
                    "Spawn lookup must use the requested scene when multiple contexts are loaded.");
                bool rejected = false;
                try { ExpeditionScene.RequireContext(default(Scene)); }
                catch (InvalidOperationException) { rejected = true; }
                Check(rejected, "Spawning before the requested scene is loaded must be rejected.");
            }
            finally
            {
                foreach (var scene in opened) EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
        }
        private static void References(MonoBehaviour component)
        {
            Check(component != null, "Missing script.");
            if (component is ExpeditionScene || component.GetType().Namespace != "ContractSlayers") return;
            var field = new SerializedObject(component).GetIterator();
            while (field.NextVisible(true))
            {
                if (TrialSetup.IsOptionalReference(component, field.propertyPath)) continue;
                if (field.propertyType == SerializedPropertyType.ObjectReference)
                    Check(field.objectReferenceValue != null, "Missing reference: " + component.GetType().Name + "." + field.propertyPath);
            }
        }
        private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}

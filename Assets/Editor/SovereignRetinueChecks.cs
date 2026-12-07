using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ContractSlayers.Editor
{
    public static class SovereignRetinueChecks
    {
        [MenuItem("Contract Slayers/Validate Ruin Sovereign retinue (Edit Mode)")]
        public static void Run()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit Mode is required.");
            var stage = EditorSceneManager.NewPreviewScene();
            try
            {
                foreach (var name in SovereignCombatSetup.RetinueModels)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SovereignCombatSetup.Prefabs + name + ".prefab");
                    var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, stage);
                    root.TryGetComponent<EncounterObstacle>(out var obstacle);
                    var model = obstacle != null
                        ? (GameObject)new SerializedObject(obstacle).FindProperty("standing").objectReferenceValue
                        : root.transform.GetChild(0).gameObject;
                    string source = SovereignCombatSetup.Art + name + ".fbx";
                    bool usesArt = name == "FractureCrystal"
                        ? model.GetComponentsInChildren<MeshFilter>().All(filter => AssetDatabase.GetAssetPath(filter.sharedMesh) == source)
                        : AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromOriginalSource(model)) == source;
                    Require(usesArt && model.GetComponentsInChildren<Collider>(true).Length == 0,
                        "The original gameplay prefab mounts the revised FBX as art only: " + name);
                    if (root.TryGetComponent<EncounterSummon>(out var summon)) CheckGuardian(model, summon);
                    else if (obstacle != null) CheckObstacle(model, obstacle);
                    Object.DestroyImmediate(root);
                }
                var breaks = typeof(SovereignIndicators).GetMethod("GuardianBreaks", BindingFlags.NonPublic | BindingFlags.Static);
                bool Falls(bool dismiss, bool exists, float remaining, bool lethal) =>
                    (bool)breaks.Invoke(null, new object[] { dismiss, exists, remaining, lethal });
                Require(Falls(false, true, .01f, true) && Falls(false, false, 1f, false) &&
                    !Falls(false, false, .06f, false) && !Falls(true, false, 8f, false),
                    "Lethal hits and early despawns collapse, while expiry and transition dismissals fade.");
            }
            finally { EditorSceneManager.ClosePreviewScene(stage); }
            Debug.Log("All eleven retinue models, guardian rig states, planted feet, strike markers and cover alignment passed.");
        }

        private static void CheckGuardian(GameObject model, EncounterSummon summon)
        {
            var animator = model.GetComponent<Animator>();
            var visual = model.GetComponent<SovereignGuardianVisual>();
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            Require(animator.avatar != null && animator.avatar.isValid && !animator.avatar.isHuman && !animator.applyRootMotion &&
                visual != null && visual.IsConfigured && skin.bones.Length >= 22 && skin.bounds.size.y is > 1.8f and < 3.2f,
                "The guardian uses a game-scale Generic rig with imported weapon and foot sockets: " + model.name);
            var clips = animator.runtimeAnimatorController.animationClips.ToDictionary(clip => clip.name);
            Require(new[] { "Form", "Idle", "Advance", "Retreat", "Left", "Right", "Strike", "Hit", "Fall", "Fade" }
                .All(clips.ContainsKey) && clips.Count == 10, "All guardian states have dedicated clips.");
            var strike = clips["Strike"];
            float Marker(string id) => strike.events.Single(e => e.functionName == id).time / strike.length;
            Require(Mathf.Abs(Marker("GuardianContact") - SovereignGuardianVisual.Contact) < .004f &&
                Mathf.Abs(Marker("GuardianRecovery") - SovereignGuardianVisual.Recovery) < .004f,
                "Strike timing markers match the authored contact and recovery poses.");
            var settings = new SerializedObject(summon);
            var action = settings.FindProperty("attack").FindPropertyRelative("Timing");
            var timing = new ActionTiming
            {
                Windup = action.FindPropertyRelative("Windup").floatValue,
                Active = action.FindPropertyRelative("Active").floatValue,
                Recovery = action.FindPropertyRelative("Recovery").floatValue
            };
            foreach (float hz in new[] { 30f, 60f, 120f })
            {
                float delta = 1 / hz;
                int impact = CombatRules.Ticks(timing.Windup, delta);
                int release = impact + CombatRules.Ticks(timing.Active, delta);
                Require(SovereignGuardianVisual.StrikePose(timing, impact - 1, delta) < SovereignGuardianVisual.Contact &&
                    Mathf.Approximately(SovereignGuardianVisual.StrikePose(timing, impact, delta), SovereignGuardianVisual.Contact) &&
                    Mathf.Approximately(SovereignGuardianVisual.StrikePose(timing, release, delta), SovereignGuardianVisual.Recovery),
                    "Guardian attack pose follows the authoritative beat at " + hz + " Hz.");
            }
            Transform Socket(string name) => model.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);
            var weapon = Socket("WeaponSocket");
            strike.SampleAnimation(model, strike.length * .35f);
            Vector3 woundUp = weapon.position;
            strike.SampleAnimation(model, strike.length * SovereignGuardianVisual.Contact);
            Require(weapon.position.z > .90f && Vector3.Distance(weapon.position, woundUp) > .38f,
                "The animated weapon reaches forward at contact: " + model.name + " " + weapon.position);

            foreach (var (name, axis, stride) in new[]
            {
                ("Advance", Vector3.forward, SovereignGuardianVisual.AdvanceStride),
                ("Retreat", Vector3.back, SovereignGuardianVisual.RetreatStride),
                ("Left", Vector3.left, SovereignGuardianVisual.SideStride),
                ("Right", Vector3.right, SovereignGuardianVisual.SideStride)
            })
            {
                var clip = clips[name];
                Require(clip.isLooping, "Gait must loop: " + name);
                CheckPlantedFoot(model, clip, Socket("Sole.L"), axis, stride, .14f);
                CheckPlantedFoot(model, clip, Socket("Sole.R"), axis, stride, .64f);
            }
        }

        private static void CheckPlantedFoot(GameObject model, AnimationClip clip, Transform sole, Vector3 axis, float stride, float start)
        {
            clip.SampleAnimation(model, clip.length * start);
            Vector3 first = sole.position;
            clip.SampleAnimation(model, clip.length * (start + .24f));
            Vector3 last = sole.position;
            float drift = Vector3.Dot(last - first, axis) + stride * .24f;
            Require(Mathf.Abs(drift) < .105f && Mathf.Abs(first.y - last.y) < .07f &&
                model.transform.localPosition.sqrMagnitude < .0001f,
                "Support foot stays grounded against Fusion travel: " + model.name + " " + clip.name + " " + drift);
        }

        private static void CheckObstacle(GameObject model, EncounterObstacle obstacle)
        {
            var renderers = model.GetComponentsInChildren<MeshRenderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            var box = obstacle.GetComponent<BoxCollider>();
            var standing = new SerializedObject(obstacle).FindProperty("standing").objectReferenceValue;
            Require(model == standing && !box.isTrigger && bounds.min.y > -.03f && bounds.min.y < .05f &&
                Mathf.Abs(bounds.size.y - box.size.y) < .12f &&
                Mathf.Abs(bounds.size.x - box.size.x) < .25f && Mathf.Abs(bounds.size.z - box.size.z) < .25f,
                "Destructible cover aligns to its existing collider: " + model.name + " " + bounds);
        }

        private static void Require(bool condition, string issue)
        {
            if (!condition) throw new InvalidOperationException(issue);
        }
    }
}

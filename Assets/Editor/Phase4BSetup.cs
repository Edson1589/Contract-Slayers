using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class Phase4BSetup
    {
        [MenuItem("Contract Slayers/Adapt v0.2 Phase 4B Data")]
        public static void Apply()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Phase 4B adaptation requires Edit Mode.");
            var monolith = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(GuardianSetup.DataPath);
            var crypt = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(FinalBossSetup.ExecutionerData);
            Require(monolith != null && crypt != null, "Adapt the existing encounters, preserving asset identities.");
            monolith.Boss.MaxHealth = 3000; monolith.Boss.MaxPosture = 200;
            crypt.Boss.MaxHealth = 2850; crypt.Boss.MaxPosture = 175;
            foreach (var data in new[] { monolith, crypt })
            {
                data.TransitionDuration = 1.2f; data.PostureBreakDuration = 3; data.SequencePause = 0;
                data.VulnerableDamageMultiplier = data.CoreDamageMultiplier = 1;
                data.HeavyPostureMultiplier = data.ParryPostureMultiplier = 1;
                EditorUtility.SetDirty(data.Boss); EditorUtility.SetDirty(data);
            }
            Configure(monolith.Punch, 28, .88f, .20f, 1);
            Configure(monolith.Sweep, 25, .72f, .25f, .95f);
            Configure(monolith.Stomp, 23, .95f, .65f, 1.25f); monolith.Stomp.BlockCost = 50;
            monolith.SecondPulse = JsonUtility.FromJson<AttackDefinition>(JsonUtility.ToJson(monolith.Stomp));
            // First active window plus the separately announced second windup gives the 0.95-second pulse period.
            monolith.SecondPulse.Timing.Windup = .30f; monolith.SecondPulse.Timing.Recovery = 1.45f;
            Configure(monolith.DoubleSlam, 38, 1.15f, .22f, 2.05f);
            Configure(crypt.Combo[0], 22, .56f, .20f, .85f);
            Configure(crypt.Thrust, 26, .72f, .18f, 1.05f); crypt.Thrust.Parryable = true;
            Configure(crypt.Overhead, 37, 1.35f, .24f, 1.45f); crypt.Overhead.Unblockable = true;
            Configure(crypt.Sweep, 25, .70f, .25f, 1.75f); crypt.Sweep.Arc = 180;
            crypt.ExecutionLinkRecovery = 0;
            crypt.AshWarning = crypt.Overhead.Timing.Windup; crypt.AshDuration = 2.2f; crypt.AshDamage.Damage = 14;
            AdaptExecutionerRig();
            var root = PrefabUtility.LoadPrefabContents(ExpeditionSetup.SystemsPath);
            try
            {
                var view = root.GetComponentInChildren<UiUpgradeView>(true);
                UiJournalSetup.ConfigureHeathTechnique(view);
                var data = new SerializedObject(view);
                var icons = data.FindProperty("abilityIcons"); icons.arraySize = 8;
                icons.GetArrayElementAtIndex(5).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(UiIllustratedSetup.Art + "Shield.png");
                icons.GetArrayElementAtIndex(6).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(UiIllustratedSetup.Art + "Sword.png");
                icons.GetArrayElementAtIndex(7).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(UiIllustratedSetup.Art + "Crown.png");
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, ExpeditionSetup.SystemsPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("Phase4B adapted: existing encounters, shared humanoid rig, seven techniques and four recipes. No scene, profile, runner or Play Mode used.");
        }

        private static void Configure(AttackDefinition attack, float damage, float windup, float active, float recovery)
        {
            attack.Damage = damage; attack.BlockCost = 30;
            attack.Timing.Windup = windup; attack.Timing.Active = active; attack.Timing.Recovery = recovery;
        }

        internal static void AdaptExecutionerRig()
        {
            var root = PrefabUtility.LoadPrefabContents(FinalBossSetup.ExecutionerPrefab);
            try
            {
                var body = root.transform.Find("VisualRoot"); var model = body.Find("RiggedModel");
                Require(model != null, "The inherited Guardian rig is required.");
                foreach (var renderer in body.GetComponentsInChildren<MeshRenderer>(true)) renderer.enabled = false;
                model.gameObject.SetActive(true);
                foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) renderer.enabled = true;
                var animator = model.GetComponent<Animator>(); animator.applyRootMotion = false;
                TrialSetup.Set(root.GetComponent<BossVisuals>(), "animator", animator);
                var visual = root.GetComponent<BossVisuals>();
                var line = root.transform.Find("CryptStripWarning");
                if (line == null) { line = UnityEngine.Object.Instantiate(root.transform.Find("AshWarning"), root.transform); line.name = "CryptStripWarning"; }
                var surface = root.transform.Find("CryptStripSurface");
                if (surface == null) { surface = UnityEngine.Object.Instantiate(root.transform.Find("AshSurface"), root.transform); surface.name = "CryptStripSurface"; }
                TrialSetup.Set(visual, "secondAshLine", line.GetComponent<LineRenderer>());
                TrialSetup.Set(visual, "secondAshSurface", surface);
                var axe = body.GetComponentsInChildren<Transform>(true).First(t => t.name == "ExecutionAxeHead");
                var socket = model.GetComponentsInChildren<Transform>(true).First(t => t.name == "SwordSocket");
                axe.SetParent(socket, false); axe.localRotation = Quaternion.identity;
                // Imported socket coordinates are centimeters; preserve the original axe's meter-sized silhouette.
                float socketScale = socket.lossyScale.x;
                axe.localPosition = new Vector3(0, 1.15f, .1f) / socketScale;
                axe.localScale = new Vector3(1.35f, .55f, .25f) / socketScale;
                axe.GetComponent<Renderer>().enabled = true;
                PrefabUtility.SaveAsPrefabAsset(root, FinalBossSetup.ExecutionerPrefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}

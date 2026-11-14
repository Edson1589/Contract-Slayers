using System;
using UnityEditor;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class Phase4CSetup
    {
        [MenuItem("Contract Slayers/Adapt v0.2 Phase 4C Data")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Phase 4C requires Edit Mode.");
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(FinalBossSetup.SovereignData);
            if (data == null || data.Variant != BossVariant.Sovereign) throw new InvalidOperationException("Retain the existing Sovereign definition.");
            data.Boss.MaxHealth = 3600; data.Boss.MaxPosture = 230;
            data.TransitionDuration = 1.2f; data.PostureBreakDuration = 3; data.SequencePause = 0;
            data.VulnerableDamageMultiplier = data.CoreDamageMultiplier = 1;
            data.HeavyPostureMultiplier = data.ParryPostureMultiplier = 1;
            Configure(data.Sweep, 28, .74f, .20f, .95f);
            Configure(data.Punch, 25, .86f, .18f, 0);
            Configure(data.SecondPunch, 33, .44f, .18f, 1.45f); data.SecondPunch.Unblockable = true;
            Configure(data.Stomp, 27, 1.05f, .65f, 1.35f); data.Stomp.Unblockable = true;
            Configure(data.DoubleSlam, 40, 1.10f, .02f, 2.20f); data.DoubleSlam.Unblockable = true;
            // The outer edge and five-meter corridor both remain exits from the instantaneous collapse.
            data.DoubleSlam.Range = 7.5f;
            data.PairLinkRecovery = 0; data.RoyalLinkRecovery = .30f; data.RoyalCoreRecovery = 2.20f;
            EditorUtility.SetDirty(data.Boss); EditorUtility.SetDirty(data);
            var root = PrefabUtility.LoadPrefabContents(ExpeditionSetup.SystemsPath);
            try
            {
                UiJournalSetup.ConfigureHeathTechnique(root.GetComponentInChildren<UiUpgradeView>(true));
                PrefabUtility.SaveAsPrefabAsset(root, ExpeditionSetup.SystemsPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("Phase4C adapted: existing heavy-family boss/arena retained, eight techniques, seven slots and five recipes. No Play Mode, runner or personal profile used.");
        }

        private static void Configure(AttackDefinition attack, float damage, float windup, float active, float recovery)
        {
            attack.Damage = damage; attack.BlockCost = 30; attack.Parryable = false;
            attack.Timing.Windup = windup; attack.Timing.Active = active; attack.Timing.Recovery = recovery;
        }
    }
}

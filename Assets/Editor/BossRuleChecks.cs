using System;
using ContractSlayers;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class BossRuleChecks
    {
        [UnityEditor.MenuItem("Contract Slayers/Inspect Solo Registration (User Play Mode Only)")]
        public static void CheckSoloRegistration()
        {
            Check(Application.isPlaying, "Start Play Mode manually before inspecting the live session.");
            var session = UnityEngine.Object.FindAnyObjectByType<TrialSession>();
            Check(session != null && session.IsRunning && session.Hunter != null && session.Boss != null,
                "Wait for the solo Hunter and Guardian to spawn.");
            var hunter = session.Hunter;
            var boss = session.Boss;
            var runner = hunter.Runner;
            Check(runner.GameMode == Fusion.GameMode.Single && boss.Runner == runner, "Expected the same solo runner for both actors.");
            Check(runner.TryGetPlayerObject(runner.LocalPlayer, out var playerObject) && playerObject == hunter.Object,
                "The local player must map to the spawned Hunter after Fusion adds the player.");
            Check(boss.HasStateAuthority && boss.Object.IsInSimulation, "The Guardian must run on State Authority.");
            if (Vector3.Distance(hunter.transform.position, boss.transform.position) <= boss.Definition.DetectionRange)
                Check(boss.Target == hunter.Object && boss.Result != AttemptPhase.Preparation,
                    "Wait a few ticks: the Guardian must acquire the registered Hunter inside detection range.");
            Debug.Log("Read-only solo registration check passed in user-started Play Mode: local Hunter mapping and Guardian acquisition. No input or simulation was driven by this check.");
        }

        public static void Run(BossCombatDefinition data, CombatDefinition hunter)
        {
            Check(data != null && data.Boss != null && hunter != null, "Combat definitions are missing.");
            Check(!BossRules.NeedsApproach(2.30000019f, 2.3f) && !BossRules.NeedsApproach(2.2f, 2.3f) &&
                BossRules.NeedsApproach(2.32f, 2.3f), "Arrival must permit attacks despite float rounding without skipping a real approach.");
            Check(BossRules.ShouldTransition(50, 100, 1) && BossRules.ShouldTransition(1, 100, 1), "Crossing half health must transition.");
            Check(!BossRules.ShouldTransition(51, 100, 1) && !BossRules.ShouldTransition(0, 100, 1) &&
                !BossRules.ShouldTransition(40, 100, 2), "Phase transition must happen once and never after death.");
            Check(BossRules.AddPosture(90, 30, 100) == 100 && BossRules.AddPosture(20, float.NaN, 100) == 20 &&
                BossRules.AddPosture(20, -1, 100) == 20, "Posture must clamp and reject invalid contributions.");
            Check(data.PostureBreakDuration == 3, "A posture break must expose the boss for three seconds.");
            Check(data.Combo.Length == 3 && BossCombatDefinition.StrikeCount(BossPattern.Combo, 1) == 2 &&
                BossCombatDefinition.StrikeCount(BossPattern.Combo, 2) == 3, "Combo phases have incorrect strike counts.");
            Check(data.Combo[2].Timing.Windup > data.Combo[1].Timing.Windup, "The third strike must have a deliberate delay.");
            Check(data.Overhead.Timing.Windup > data.Thrust.Timing.Windup && data.Overhead.Timing.Recovery >= (data.IsAshGuardian ? 1.65f : 2),
                "The overhead must have a slow warning and a real punish window.");
            foreach (var attack in new[] { data.Combo[0], data.Combo[1], data.Combo[2], data.Thrust, data.Overhead })
            {
                Check(attack.Timing.Windup >= (data.IsAshGuardian ? .25f : .4f) && attack.Timing.Active > 0 && attack.Timing.Recovery > 0 && attack.Range > data.PreferredDistance,
                    "Each attack needs readable windup, impact, recovery and reachable range.");
                foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
                {
                    int active = CombatRules.Ticks(attack.Timing.Windup, delta);
                    Check(CombatRules.Window(attack.Timing, active - 1, delta) == ActionWindow.Windup &&
                        CombatRules.Window(attack.Timing, active, delta) == ActionWindow.Active, "Attack activated before its warning ended.");
                }
            }
            Check(Defend(data.Thrust, hunter, false).Outcome == DamageOutcome.Parried, "The thrust must allow parry.");
            Check(Defend(data.Overhead, hunter, false).Outcome == DamageOutcome.Hit &&
                Defend(data.Overhead, hunter, true).Outcome == DamageOutcome.Evaded, "The overhead must bypass guard but permit dodge.");
            Check(Defend(data.Combo[0], hunter, false).Outcome == DamageOutcome.Blocked, "Slashes must permit blocking.");
            Check(data.AshDamage.IsArea && data.AshDamage.Unblockable && !data.AshDamage.Parryable && data.AshWarning >= 0.5f &&
                data.AshDuration > 0 && data.AshSize.x > 0 && data.AshSize.x <= 2 && data.AshSize.y > 0, "Ash must be warned, temporary and escapable laterally.");
            var rotation = Quaternion.Euler(0, 75, 0);
            var center = new Vector3(4, 0, 6);
            Check(BossRules.InsideAsh(center, center, rotation, data.AshSize), "Ash center must be dangerous.");
            Check(!BossRules.InsideAsh(center + rotation * Vector3.right * (data.AshSize.x * 0.5f + 0.2f), center, rotation, data.AshSize),
                "Ash must retain a safe route immediately outside its side.");
            CombatRuleChecks.Run(hunter);
        }
        private static HitResolution Defend(AttackDefinition attack, CombatDefinition hunter, bool dodge) =>
            CombatRules.ResolveDefense(attack, dodge, true, true, true, 100, hunter.BlockDamageMultiplier, hunter.ParryPostureContribution);
        private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}

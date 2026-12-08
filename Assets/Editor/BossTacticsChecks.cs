using System;
using System.Linq;
using Fusion;
using UnityEditor;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class BossTacticsChecks
    {
        [MenuItem("Contract Slayers/Validate Shared Boss Tactics (Edit Mode)")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run the boss tactics checks in Edit Mode.");

            CheckCatalog(BossSetup.DataPath, BossSetup.PrefabPath, 9);
            CheckCatalog(BeastSetup.DataPath, BeastSetup.PrefabPath, 10);
            CheckCatalog(GuardianSetup.DataPath, GuardianSetup.PrefabPath, 12);
            CheckCatalog(FinalBossSetup.ExecutionerData, FinalBossSetup.ExecutionerPrefab, 14);
            CheckCatalog(FinalBossSetup.SovereignData, FinalBossSetup.SovereignPrefab, 18);
            CheckSelection();
            CheckPressure();
            CheckComboWindows();
            Debug.Log("Shared boss tactics: PASS. Five arsenals, Fusion prefab bindings, phase timing, variety, safe pressure and recovery. Edit Mode only.");
        }

        private static void CheckCatalog(string assetPath, string prefabPath, int expectedMoves)
        {
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(assetPath);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var boss = prefab.GetComponent<BossController>();
            Require(data != null && boss != null && boss.Definition == data &&
                prefab.GetComponent<NetworkObject>().NetworkedBehaviours.Contains(boss), "Active Fusion prefab uses " + assetPath);
            var tactics = data.Tactics;
            var moves = tactics.Moves;
            Require(moves.Length == expectedMoves && moves.Length <= BossTactics.MoveCapacity &&
                moves.Select(move => move.Pattern).Distinct().Count() == moves.Length, assetPath + " has one slot per move.");
            Require(tactics.Phases.Length == (data.Variant == BossVariant.Sovereign ? 3 : 2), assetPath + " has independent phase tuning.");
            Require(tactics.Phases[0].AttackSpeed >= 1.2f && tactics.Phases[0].MoveMultiplier >= 1.2f &&
                tactics.Phases[0].CooldownMultiplier <= .5f, assetPath + " opens with increased attack and pursuit speed.");
            for (int i = 1; i < tactics.Phases.Length; i++)
            {
                var previous = tactics.Phases[i - 1];
                var phase = tactics.Phases[i];
                Require(phase.AttackSpeed > previous.AttackSpeed && phase.MoveMultiplier > previous.MoveMultiplier &&
                    phase.RecoveryMultiplier < previous.RecoveryMultiplier && phase.ArenaHazardDelay < previous.ArenaHazardDelay &&
                    phase.SpacingMultiplier < previous.SpacingMultiplier && phase.DecisionInterval < previous.DecisionInterval &&
                    phase.CooldownMultiplier < previous.CooldownMultiplier && phase.SpecialWeight > previous.SpecialWeight &&
                    phase.ComboChance > previous.ComboChance && phase.SoloPressure >= previous.SoloPressure,
                    assetPath + " increases attack tempo in each phase.");
            }
            foreach (var move in moves)
            {
                float angle = move.Pattern == BossPattern.Tail ? 160 : 0;
                var context = Context((move.MinimumDistance + move.MaximumDistance) * .5f, angle: angle);
                foreach (var phase in tactics.Phases)
                    Require(BossTacticsRules.ContextWeight(move, context, phase) > 0 &&
                        BossTacticsRules.FitsPressure(phase.PressureBudget(1), 0, BossThreat.None, move) &&
                        move.CooldownSeconds(phase) >= move.MinimumCooldown, assetPath + " can choose " + move.Pattern + " in a clear field.");
                int count = data.Strikes(move.Pattern);
                for (int step = 0; step < count; step++)
                    CheckStrikeTiming(data, move.Pattern, step, count);
            }

            Require(tactics.Links.GroupBy(link => link.From).Any(group => group.Count() > 1) &&
                tactics.Links.GroupBy(link => (link.From, link.To)).All(group => group.Count() == 1), "Distinct branching links in " + assetPath);
            foreach (var link in tactics.Links)
            {
                Require(link.From != link.To && moves.Any(move => move.Pattern == link.From) &&
                    moves.Any(move => move.Pattern == link.To) && link.Chance > 0 && link.Weight > 0,
                    "A linked strike has a distinct authored target and a positive selection chance.");
            }
        }

        private static void CheckStrikeTiming(BossCombatDefinition data, BossPattern pattern, int step, int count)
        {
            var authored = data.Attack(pattern, step).Timing;
            float originalRecovery = data.Recovery(pattern, step, count);
            float previousWarning = authored.Windup;
            for (int phase = 1; phase <= data.Tactics.Phases.Length; phase++)
            {
                var timing = data.StrikeTiming(pattern, step, phase);
                float recovery = data.StrikeRecovery(pattern, step, count, phase);
                Require(timing.Windup > 0 && timing.Windup <= previousWarning && timing.Active > 0 &&
                    timing.Active <= authored.Active && recovery >= 0 && recovery <= originalRecovery,
                    pattern + " preserves a warning and active window at the phase rate.");
                if (data.PreservesRecovery(pattern, step, count))
                    Require(recovery == originalRecovery, pattern + " keeps its punish window.");
                previousWarning = timing.Windup;
                foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
                {
                    int contact = CombatRules.Ticks(timing.Windup, delta);
                    int activeEnd = contact + CombatRules.Ticks(timing.Active, delta);
                    Require(CombatRules.Window(timing, contact - 1, delta) == ActionWindow.Windup &&
                        CombatRules.Window(timing, contact, delta) == ActionWindow.Active &&
                        CombatRules.Window(timing, activeEnd, delta) == ActionWindow.Recovery &&
                        Mathf.Approximately(MonolithVisuals.AttackTime(timing, recovery, contact, delta, .46f, .68f), .46f),
                        pattern + " has one contact boundary for the hit window and sampled pose.");
                    if (data.ActionPattern(pattern, step) == BossPattern.Stomp)
                        Require(Mathf.Approximately(GuardianRules.WaveRadius(data, activeEnd - 1, delta, step, timing), data.Stomp.Range),
                            "The faster pulse still sweeps its full range.");
                }
            }
        }

        private static void CheckSelection()
        {
            var melee = new BossMoveTuning { Category = BossAttackCategory.Melee, MaximumDistance = 4 };
            var otherMelee = new BossMoveTuning { Pattern = BossPattern.Thrust, Category = BossAttackCategory.Melee };
            var shot = new BossMoveTuning
            {
                Pattern = BossPattern.AshCut, Category = BossAttackCategory.Projectile, MinimumDistance = 3, MaximumDistance = 10
            };
            var area = new BossMoveTuning { Pattern = BossPattern.AshBlast, Category = BossAttackCategory.Area };
            var phase = new BossAggression();
            Require(BossTacticsRules.ContextWeight(melee, Context(2), phase) > 0 &&
                BossTacticsRules.ContextWeight(melee, Context(6), phase) == 0 &&
                BossTacticsRules.ContextWeight(shot, Context(8), phase) > BossTacticsRules.ContextWeight(shot, Context(4), phase),
                "Distances distinguish melee and ranged attacks.");
            Require(BossTacticsRules.ContextWeight(shot, Context(8, visible: false), phase) == 0 &&
                BossTacticsRules.ContextWeight(area, Context(2, hunters: 3, grouped: 3), phase) >
                BossTacticsRules.ContextWeight(area, Context(2), phase), "Cover and clustering affect move choice.");
            var moves = new[] { melee, otherMelee, shot };
            int[] history = { 1, 2, 1, 0 };
            float Weight(int move) => BossTacticsRules.HistoryWeight(move, history, moves);
            Require(Weight(0) > 0 && Weight(0) < Weight(1) && Weight(1) < Weight(2) &&
                BossTacticsRules.Pick(new[] { Weight(0), 0f, 0f }, .99f) == 0,
                "Recent move and category lower the draw without rejecting the last available attack.");
            int[] draws = Enumerable.Range(1, 96).Select(seed => BossTacticsRules.Pick(new[] { 2f, 0, 1f },
                BossTacticsRules.Roll(120, 1, seed))).ToArray();
            Require(draws.Contains(0) && draws.Contains(2) && !draws.Contains(1) &&
                BossTacticsRules.Pick(new[] { 0f, 0 }, .5f) == -1, "Openers vary without selecting an invalid candidate.");
        }

        private static void CheckPressure()
        {
            var phase = new BossAggression { SoloPressure = 4, ExtraHunterPressure = 1 };
            var terrain = new BossMoveTuning { Pressure = 3, Threats = BossThreat.Area };
            var melee = new BossMoveTuning { Pressure = 1 };
            var ultimate = new BossMoveTuning { Pressure = 3, Threats = BossThreat.Ultimate };
            Require(!BossTacticsRules.FitsPressure(phase.PressureBudget(1), 2, BossThreat.Obstacle, terrain) &&
                BossTacticsRules.FitsPressure(phase.PressureBudget(3), 2, BossThreat.Obstacle, terrain), "A shared budget scales with living hunters.");
            Require(BossTacticsRules.FitsPressure(4, 12, BossThreat.Area, melee) &&
                BossTacticsRules.FitsPressure(4, 1, BossThreat.Projectile, melee) &&
                !BossTacticsRules.FitsPressure(16, 1, BossThreat.Area, terrain) &&
                !BossTacticsRules.FitsPressure(4, 1, BossThreat.Projectile, terrain) &&
                !BossTacticsRules.FitsPressure(4, 1, BossThreat.Control, melee) &&
                !BossTacticsRules.FitsPressure(4, 1, BossThreat.SummonStrike, melee),
                "A light move can coexist with a field or projectile. Hard control and summon strikes reserve their defense window.");
            Require(!BossTacticsRules.FitsPressure(6, 1, BossThreat.Obstacle, ultimate) &&
                BossTacticsRules.FitsPressure(4, 0, BossThreat.None, ultimate), "Ultimate needs clear routes and an empty field.");
        }

        private static void CheckComboWindows()
        {
            int prefix = BossTacticsRules.ComboKey(0, BossPattern.Combo);
            int slashToThrust = BossTacticsRules.ComboKey(prefix, BossPattern.Thrust);
            int slashToHeavy = BossTacticsRules.ComboKey(prefix, BossPattern.Overhead);
            int[] history = { slashToThrust, 0, 0, slashToThrust };
            Require(BossTacticsRules.ComboNovelty(slashToThrust, history) < BossTacticsRules.ComboNovelty(slashToHeavy, history) &&
                BossTacticsRules.NativeComboKey(BossPattern.Combo, 2) != BossTacticsRules.NativeComboKey(BossPattern.Combo, 3),
                "Different continuations and native lengths have independent recency.");
            Require(BossTacticsRules.LinkRecovery(2, 1, .8f) == 2 &&
                BossTacticsRules.LinkRecovery(.2f, .5f, .8f) == .2f, "Full punish windows and already short recoveries keep their duration.");
            foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                var timing = new ActionTiming { Windup = .6f, Active = .18f, Recovery = .9f };
                float link = BossTacticsRules.LinkRecovery(timing.Recovery, .7f, .85f);
                int tick = BeastRules.TotalTicks(timing, link, delta);
                Require(link >= .38f && link < timing.Recovery &&
                    CombatRules.Window(timing, tick, delta) == ActionWindow.Recovery &&
                    tick < BeastRules.TotalTicks(timing, timing.Recovery, delta), "A follow-up starts between impact and the end of recovery.");
            }
        }

        private static BossAttackContext Context(float distance, float angle = 0, bool visible = true, int hunters = 1, int grouped = 1) =>
            new BossAttackContext(distance, angle, .2f, hunters, grouped, visible, false, true, false);

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}

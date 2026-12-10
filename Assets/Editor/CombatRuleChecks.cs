using System;
using System.Linq;
using ContractSlayers;
using Fusion;
using Fusion.Addons.SimpleKCC;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ContractSlayers.Editor
{
    public static class CombatRuleChecks
    {
        [MenuItem("Contract Slayers/Validate v0.2 Phase 1A (Edit Mode)")]
        public static void ValidatePhase1A()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Phase 1A validation is edit-mode only.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TrialSetup.PrefabPath);
            var hunter = prefab.GetComponent<HunterController>();
            Check(hunter != null && prefab.GetComponent<SimpleKCC>() != null && prefab.GetComponent<MeleeHitbox>() != null,
                "Retain the existing hunter, KCC and authoritative hitbox.");
            Check(prefab.GetComponent<NetworkObject>().NetworkedBehaviours.Contains(hunter), "Hunter network behaviour must remain baked.");
            Check(!prefab.GetComponentInChildren<Animator>().applyRootMotion && prefab.GetComponent<Rigidbody>().isKinematic,
                "KCC must remain the root movement owner.");
            var definition = hunter.Definition;
            Check(definition.MaxHealth == 200 && definition.MaxStamina == 200 && definition.StaminaRegeneration == 36 &&
                definition.RegenerationDelay == .30f && definition.SprintCostPerSecond == 8 && definition.SprintStartStamina == 5 &&
                definition.WalkSpeed == 4.95f && definition.SprintSpeed == 8.50f && definition.TurnSpeed == 825 &&
                definition.MoveAcceleration == 75 && definition.MoveDeceleration == 96 && definition.SprintAnimationSpeed == 6.75f,
                "Hunter mobility or stamina tuning is incorrect.");
            Run(hunter.Combat);
            CheckStaminaBudget(definition, hunter.Combat);
            CheckParryAudio(prefab);
            CheckImpactBindings(prefab);
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/10_Input/HunterControls.inputactions");
            foreach (var binding in new[] { ("LightAttack", "<Mouse>/leftButton"), ("LockTarget", "<Mouse>/middleButton"),
                ("Dodge", "<Keyboard>/space"), ("Sprint", "<Keyboard>/shift"), ("Block", "<Mouse>/rightButton"),
                ("Heal", "<Keyboard>/q"), ("Interact", "<Keyboard>/f") })
            {
                bool found = false;
                foreach (var item in actions.FindAction("Gameplay/" + binding.Item1, true).bindings)
                    if (item.path == binding.Item2) found = true;
                Check(found, "Missing PC binding: " + binding.Item1);
            }
            Check(actions.FindAction("Gameplay/Ability") == null &&
                actions.FindActionMap("Gameplay", true).bindings.All(binding => binding.path != "<Keyboard>/e"),
                "Passive techniques have no activation binding.");
            Check(UnityEngine.Object.FindObjectsByType<NetworkRunner>().Length == 0,
                "Edit-mode validation must not create a runner.");
            Debug.Log("Hunter edit-mode checks passed: resources, PC bindings, buffered actions, perfect dodge, impact bindings, defense, flasks and passive techniques.");
        }

        public static void Run(CombatDefinition data)
        {
            Check(data.LightAttacks.Length == 3 && data.HeavyAttack.Damage == 40 && data.HeavyAttack.PostureContribution == 22 &&
                data.HeavyAttack.StaminaCost == 22 && data.HeavyAttack.StaminaOnHit == 14 &&
                data.DodgeCost == 18 && data.ParryCost == 12 && data.ParryPostureContribution == 35 &&
                data.GuardBreakDuration == 1 && data.BlockArc == 120 && data.BlockDamageMultiplier == 0.2f &&
                data.HealingCharges == 3 && data.HealingFraction == 0.4f && data.Heal.Windup == 1.1f,
                "Hunter attack, defense or flask balance is incorrect.");
            var lightDurations = new[] { .36f, .37f, .435f };
            var lightCosts = new[] { 9, 10, 12 };
            var lightRefunds = new[] { 5, 6, 9 };
            for (int i = 0; i < 3; i++)
            {
                var attack = data.LightAttacks[i];
                Check(attack.Damage == new[] { 20, 22, 26 }[i] && attack.PostureContribution == new[] { 6, 7, 9 }[i] &&
                    attack.StaminaCost == lightCosts[i] && attack.StaminaOnHit == lightRefunds[i] &&
                    Mathf.Approximately(attack.Timing.Windup + attack.Timing.Active + attack.Timing.Recovery, lightDurations[i]),
                    "Light damage, posture, cost or duration differs from the current Hunter tuning.");
            }
            var heavy = data.HeavyAttack.Timing;
            Check(Mathf.Approximately(heavy.Windup + heavy.Active + heavy.Recovery, .79f), "Heavy duration differs from the current Hunter tuning.");
            Check(data.Dodge.Recovery == .08f && data.BlockReleaseRecovery == .10f, "Defensive recovery tuning is incorrect.");
            const float dt = 0.01f;
            var light = data.LightAttacks[0].Timing;
            int active = CombatRules.Ticks(light.Windup, dt);
            int recovery = active + CombatRules.Ticks(light.Active, dt);
            Check(CombatRules.Window(light, active - 1, dt) == ActionWindow.Windup, "Attack became active too early.");
            Check(CombatRules.Window(light, active, dt) == ActionWindow.Active && CombatRules.Window(light, recovery, dt) == ActionWindow.Recovery, "Attack phase boundary is incorrect.");
            CheckComboAndDodge(data);
            Check(CombatRules.Ticks(data.Dodge.Active, dt) == 20 && CombatRules.Ticks(data.ParryWindow, dt) == 15, "Defense windows use the wrong simulation duration.");
            Check(CombatRules.InArc(Vector3.forward, Vector3.forward, data.BlockArc) && !CombatRules.InArc(Vector3.forward, Vector3.back, data.BlockArc), "Defense must remain frontal.");
            Check(CombatRules.InArc(Vector3.forward, Quaternion.Euler(0, 60, 0) * Vector3.forward, data.BlockArc) &&
                !CombatRules.InArc(Vector3.forward, Quaternion.Euler(0, 61, 0) * Vector3.forward, data.BlockArc), "Guard must respect the sixty-degree boundary.");
            Check(!CombatRules.CanReceive(true, true, CombatTeam.Hunters, CombatTeam.Hunters, 100) &&
                !CombatRules.CanReceive(false, true, CombatTeam.Enemies, CombatTeam.Hunters, 100), "Friendly or unauthoritative damage was accepted.");
            var parry = new AttackDefinition { Damage = 20, BlockCost = 35, Parryable = true };
            var normal = new AttackDefinition { Damage = 20, BlockCost = 35, Parryable = false };
            var unblockable = new AttackDefinition { Damage = 20, BlockCost = 30, Unblockable = true };
            Check(Resolve(data, parry, true, true, true, true, 100).Outcome == DamageOutcome.Evaded, "Dodge must avoid the hit.");
            var parried = Resolve(data, parry, false, true, true, true, 100);
            Check(parried.Outcome == DamageOutcome.Parried && parried.Damage == 0 && parried.PostureContribution == 35,
                "Valid frontal parry must replace the impact and add 35 posture.");
            Check(Resolve(data, parry, false, true, true, false, 100).Outcome == DamageOutcome.Blocked,
                "An expired parry must fall back to valid held guard.");
            Check(Resolve(data, parry, false, true, false, true, 100).Damage == parry.Damage, "Rear attacks bypass defense.");
            var blocked = Resolve(data, normal, false, true, true, true, 100);
            Check(blocked.Outcome == DamageOutcome.Blocked && Mathf.Approximately(blocked.Damage, normal.Damage * data.BlockDamageMultiplier) && blocked.StaminaCost == normal.BlockCost, "A normal non-parryable hit must block, not parry.");
            Check(Resolve(data, unblockable, false, true, true, true, 100).Outcome == DamageOutcome.Hit, "Unblockable attack was defended.");
            var area = new AttackDefinition { IsArea = true, Parryable = true };
            Check(Resolve(data, area, false, true, true, true, 100).Outcome != DamageOutcome.Parried, "Area attacks must never be parried.");
            var broken = Resolve(data, normal, false, true, true, false, 30);
            Check(broken.Outcome == DamageOutcome.GuardBroken && broken.StaminaCost == 30 && broken.Damage == 20, "Insufficient block balance must break guard without overspending.");
            var exact = Resolve(data, normal, false, true, true, false, 35);
            Check(exact.Outcome == DamageOutcome.GuardBroken && exact.Damage == normal.Damage,
                "Exact depletion must break guard without shield reduction.");
            float stamina = data.LightAttacks[0].StaminaCost - 1;
            Check(!HunterResourceRules.TrySpend(ref stamina, data.LightAttacks[0].StaminaCost) &&
                stamina == data.LightAttacks[0].StaminaCost - 1, "Rejected action must not spend resources.");
            stamina = 11;
            Check(!HunterResourceRules.TrySpend(ref stamina, data.ParryCost) && stamina == 11, "Unaffordable parry cannot spend stamina.");
            stamina = 12;
            Check(HunterResourceRules.TrySpend(ref stamina, data.ParryCost) && stamina == 0, "Parry must charge its cost on initiation.");
            Check(CombatRules.RoundApplied(3.5f) == 4 && CombatRules.RoundApplied(3.49f) == 3, "Applied values must round halves up.");
            float health = 100;
            int charges = 3;
            Check(CombatRules.TryApplyFlask(ref health, ref charges, 100, 0.4f) && health == 100 && charges == 2,
                "Full-health flask application must still consume one charge.");
            health = 80;
            Check(CombatRules.TryApplyFlask(ref health, ref charges, 100, 0.4f) && health == 100 && charges == 1, "Flask healing must clamp.");
            health = 0;
            Check(!CombatRules.TryApplyFlask(ref health, ref charges, 100, 0.4f) && charges == 1, "Flasks cannot revive a fallen hunter.");
            health = 50; charges = 0;
            Check(!CombatRules.TryApplyFlask(ref health, ref charges, 100, 0.4f) && health == 50, "Empty flasks cannot restore health.");
            CheckTechniques(data);
        }

        private static void CheckStaminaBudget(HunterDefinition definition, CombatDefinition data)
        {
            float stamina = UpgradeTreeRules.MaxStamina(definition.MaxStamina, default);
            Check(stamina == 200, "A hunter without invested PM must start with the full base.");
            for (int i = 0; i < 4; i++)
            {
                Check(HunterResourceRules.TrySpend(ref stamina, data.LightAttacks[0].StaminaCost) &&
                    HunterResourceRules.TrySpend(ref stamina, data.LightAttacks[1].StaminaCost) &&
                    HunterResourceRules.TrySpend(ref stamina, data.HeavyAttack.StaminaCost), "The full base pool must support four heavy finishers from the light chain.");
            }
            Check(HunterResourceRules.TrySpend(ref stamina, data.DodgeCost) &&
                HunterResourceRules.TrySpend(ref stamina, data.LightAttacks[0].StaminaCost) && stamina == 9 &&
                !HunterResourceRules.TrySpend(ref stamina, data.HeavyAttack.StaminaCost), "Missed attacks must still constrain the stamina budget.");
            float rate = definition.StaminaRegeneration;
            Check(HunterResourceRules.Regenerate(0, definition.MaxStamina, rate, 1) == 36 &&
                HunterResourceRules.Regenerate(0, definition.MaxStamina, rate * 0.5f, 1) == 18 &&
                HunterResourceRules.Regenerate(199, definition.MaxStamina, rate, 1) == 200, "Recovery must halve under guard and stop at maximum.");
            var tree = new TreeAllocation();
            tree.Set(10, 1);
            Check(Mathf.Approximately(UpgradeTreeRules.MaxStamina(definition.MaxStamina, tree), 210f), "Fondo rank 1 must scale the new base.");
            tree.Set(10, 2);
            tree.Set(13, 1);
            Check(Mathf.Approximately(UpgradeTreeRules.MaxStamina(definition.MaxStamina, tree), 220f) &&
                Mathf.Approximately(data.DodgeCost * UpgradeTreeRules.DodgeCostMultiplier(tree, false), 16.2f) &&
                Mathf.Approximately(data.DodgeCost * UpgradeTreeRules.DodgeCostMultiplier(tree, true), 17.1f),
                "Fondo, Paso medido and the amulet must scale the new base values.");
        }

        public static void CheckParryAudio(GameObject prefab)
        {
            var visuals = prefab.GetComponentInChildren<HunterCombatVisuals>(true);
            var audio = (AudioSource)new SerializedObject(visuals).FindProperty("parryAudio").objectReferenceValue;
            Check(audio != null && audio.clip != null && audio.clip.length > 0 && !audio.playOnAwake && !audio.loop &&
                audio.spatialBlend == 1 && audio.GetComponent<SessionAudioVolume>() != null &&
                !audio.GetComponent<SessionAudioVolume>().IsMusic, "Parry audio needs a spatial one-shot routed through effects volume.");
            var fixture = new GameObject("ParryAudioCheck", typeof(HunterCombatVisuals));
            try
            {
                var feedback = fixture.GetComponent<HunterCombatVisuals>();
                Check(!feedback.AcceptParry(4) && feedback.AcceptParry(5) && !feedback.AcceptParry(5) &&
                    !feedback.AcceptParry(3) && !feedback.AcceptParry(5) && feedback.AcceptParry(6),
                    "Parry audio must ignore initial history, repeated frames and rewound snapshots while accepting consecutive successes.");
            }
            finally { UnityEngine.Object.DestroyImmediate(fixture); }
        }

        private static void CheckComboAndDodge(CombatDefinition data)
        {
            Check(data.InputBufferSeconds == .13f && data.FirstLightStepDistance == .34f && data.DodgeSpeed == 13.65f &&
                data.PerfectDodgeWindow == .075f && data.PerfectDodgeStaminaFraction == .15f && data.HeavyHitstop > data.LightHitstop,
                "Movement, action buffer, perfect dodge or hitstop tuning is incorrect.");
            Check(CombatRules.ComboFollowUp(HunterAction.Light1, HunterAction.Light1) == HunterAction.Light2 &&
                CombatRules.ComboFollowUp(HunterAction.Light2, HunterAction.Light1) == HunterAction.Light3 &&
                CombatRules.ComboFollowUp(HunterAction.Light3, HunterAction.Light1) == HunterAction.Light1 &&
                CombatRules.ComboFollowUp(HunterAction.Dodge, HunterAction.Light1) == HunterAction.Light1,
                "Lights must chain through three distinct strikes and open a new chain after a finisher or dodge.");
            foreach (var action in new[] { HunterAction.Light1, HunterAction.Light2, HunterAction.Light3 })
                Check(CombatRules.CanStartDodge(action) && CombatRules.ComboFollowUp(action, HunterAction.Heavy) == HunterAction.Heavy,
                    "Every light must support immediate dodge cancel and a heavy follow-up.");
            Check(CombatRules.CanStartDodge(HunterAction.Heavy) && !CombatRules.CanStartDodge(HunterAction.Dodge) &&
                !CombatRules.CanStartDodge(HunterAction.Heal) && !CombatRules.CanStartDodge(HunterAction.Staggered),
                "Heavy must cancel, while dash recovery, healing and stagger retain their lockouts.");
            Check(CombatRules.CanRefundStrike(5, 4, 20) && !CombatRules.CanRefundStrike(5, 5, 20) &&
                !CombatRules.CanRefundStrike(6, 5, 0), "Only the first damaging contact may refund a strike.");
            Check(CombatRules.SwordSweepSteps(Vector3.zero, Vector3.zero) == 1 &&
                CombatRules.SwordSweepSteps(Vector3.right * .24f, Vector3.left * .6f) >= 7,
                "Relative movement must increase contact samples.");
            foreach (int tickRate in new[] { 30, 60, 64, 120 })
            {
                float dt = 1f / tickRate;
                int expires = 100 + CombatRules.Ticks(data.InputBufferSeconds, dt);
                Check(CombatRules.BufferedAction(HunterAction.Light1, expires, HunterAction.Ready, expires) == HunterAction.Light1 &&
                    CombatRules.BufferedAction(HunterAction.Light1, expires, HunterAction.Ready, expires + 1) == HunterAction.Ready &&
                    CombatRules.BufferedAction(HunterAction.Light1, expires, HunterAction.Dodge, 101) == HunterAction.Dodge &&
                    CombatRules.BufferedAction(HunterAction.Dodge, expires, HunterAction.Heavy, 102) == HunterAction.Dodge,
                    "The action buffer must expire on time and prefer a dodge over any attack.");
                int activeTicks = CombatRules.Ticks(data.Dodge.Active, dt);
                int perfectTicks = CombatRules.Ticks(data.PerfectDodgeWindow, dt);
                Check(CombatRules.Window(data.Dodge, activeTicks, dt) == ActionWindow.Recovery &&
                    CombatRules.TotalTicks(data.Dodge, dt) > activeTicks, "Chained dodges need a vulnerable gap.");
                Check(CombatRules.IsPerfectDodge(DamageOutcome.Evaded, false, perfectTicks - 1, perfectTicks) &&
                    !CombatRules.IsPerfectDodge(DamageOutcome.Evaded, false, perfectTicks, perfectTicks) &&
                    !CombatRules.IsPerfectDodge(DamageOutcome.Evaded, true, 0, perfectTicks) &&
                    !CombatRules.IsPerfectDodge(DamageOutcome.Rejected, false, 0, perfectTicks),
                    "Perfect dodge must require an actual early evade and pay only once.");
            }
        }

        private static void CheckImpactBindings(GameObject prefab)
        {
            var visuals = new SerializedObject(prefab.GetComponent<HunterCombatVisuals>());
            var clips = new[] { "lightImpact", "finisherImpact", "heavyImpact", "perfectDodgeAudio" }
                .Select(field => visuals.FindProperty(field).objectReferenceValue as AudioClip).ToArray();
            Check(clips.All(clip => clip != null && clip.length > 0) && clips.Distinct().Count() == clips.Length &&
                visuals.FindProperty("effects").objectReferenceValue is HunterVfxRig rig && rig.IsConfigured,
                "Hunter impact feedback requires the authored VFX rig and distinct audio.");
            int sequence = -1;
            Check(!HunterCombatVisuals.AcceptSequence(ref sequence, 2) && HunterCombatVisuals.AcceptSequence(ref sequence, 3) &&
                !HunterCombatVisuals.AcceptSequence(ref sequence, 3) && !HunterCombatVisuals.AcceptSequence(ref sequence, 1),
                "Confirmed feedback must ignore initial, repeated and rewound snapshots.");
        }

        public static void CheckTechniques(CombatDefinition combat)
        {
            var hunter = AssetDatabase.LoadAssetAtPath<HunterDefinition>("Assets/09_Data/Hunters/DefaultHunter.asset");
            Check(hunter.Techniques.Length == 8 && hunter.Techniques.Select(entry => entry.Technique).Distinct().Count() == 8,
                "Author exactly one modifier set for each of the eight techniques.");
            foreach (var technique in TechniqueRules.Available)
            {
                var entry = hunter.GetTechnique(technique);
                Check(entry != null && !string.IsNullOrWhiteSpace(entry.Description) && entry.Effects.Any(e => e.IsBenefit) &&
                    entry.Effects.Any(e => !e.IsBenefit) && entry.Effects.Select(e => e.Stat).Distinct().Count() == entry.Effects.Length,
                    "Every technique has a description and distinct advantages and drawbacks.");
            }

            var balance = new TreeAllocation();
            balance.Set(UpgradeTreeRules.TechniqueBalance, 1);
            var power = new TreeAllocation();
            power.Set(UpgradeTreeRules.TechniquePower, 1);
            Check(UpgradeTreeRules.Valid(balance, 2) && UpgradeTreeRules.Valid(power, 2), "Either special node costs two PM.");
            var none = new HunterStats(hunter, power, HunterTechnique.None);
            Near(none.MaxHealth, 200);
            Near(none.MaxStamina, 200);
            Near(none.AttackSpeed, 1);
            var brasa = new HunterStats(hunter, default, HunterTechnique.BrasaVital);
            Near(brasa.MaxHealth, 400);
            Near(brasa.MaxStamina, 100);
            var balancedBrasa = new HunterStats(hunter, balance, HunterTechnique.BrasaVital);
            Near(balancedBrasa.MaxHealth, 400);
            Near(balancedBrasa.MaxStamina, 115);
            var poweredBrasa = new HunterStats(hunter, power, HunterTechnique.BrasaVital);
            Near(poweredBrasa.MaxHealth, 430);
            Near(poweredBrasa.MaxStamina, 100);
            power.Set(5, 2);
            Near(new HunterStats(hunter, power, HunterTechnique.BrasaVital).MaxHealth, 200 * 1.12f * 2.15f);
            var aliento = new HunterStats(hunter, default, HunterTechnique.Aliento);
            Near(aliento.MaxHealth, 100);
            Near(aliento.MaxStamina, 400);
            Near(aliento.AttackCost(combat.HeavyAttack.StaminaCost), 22);

            var impulso = new HunterStats(hunter, default, HunterTechnique.Impulso);
            Near(impulso.SwordDamage(0, HunterAction.Light1, false, false, false, false, 1), 1.30f);
            Near(impulso.SwordDamage(0, HunterAction.Heavy, false, false, false, false, 1), 1.30f);
            Near(impulso.MaxHealth, 150);
            var zarpazo = new HunterStats(hunter, default, HunterTechnique.Zarpazo);
            Near(zarpazo.MoveSpeed(0, false), 1.25f);
            Near(zarpazo.AttackSpeed, 1.2f);
            Near(zarpazo.AttackCost(combat.HeavyAttack.StaminaCost), 29.7f);

            var corte = new HunterStats(hunter, default, HunterTechnique.Corte);
            Near(corte.SwordPosture(22, true, false, false, 0), 33);
            Near(corte.ParryPosture(35), 52.5f);
            Near(corte.SwordDamage(0, HunterAction.Heavy, false, false, false, false, 1), .75f);
            var oath = new HunterStats(hunter, default, HunterTechnique.Juramento);
            Near(oath.SwordDamage(0, HunterAction.Heavy, false, false, false, false, .35f), 1.15f);
            Near(oath.SwordDamage(0, HunterAction.Heavy, false, false, false, false, .34f), 1.5f);
            Near(oath.FlaskFraction(1), .22f);

            power.Set(6, 2);
            var bastion = new HunterStats(hunter, power, HunterTechnique.Bastion);
            Near(bastion.Mitigation(2, true), 1 - .88f * .7125f);
            Near(bastion.BlockCost(0, false, false), .7125f);
            Near(bastion.SwordDamage(0, HunterAction.Light1, false, false, false, false, 1), .75f);

            power.Set(13, 1);
            var spectral = new HunterStats(hunter, power, HunterTechnique.PasoEspectral);
            Near(spectral.StaminaRegeneration, 36 * .7f);
            Near(spectral.DodgeCost(18, false), 18 * .9f * .655f);
            Check(!CombatRules.RegeneratesStamina(HunterAction.Dodge) && !CombatRules.RegeneratesStamina(HunterAction.Heavy) &&
                CombatRules.RegeneratesStamina(HunterAction.Ready), "Continuous actions cannot fund themselves through natural regeneration.");
            float spent = spectral.DodgeCost(combat.DodgeCost, false);
            float upgrade = HunterStats.ActionRefund(spent, 0, 6);
            Check(upgrade + HunterStats.ActionRefund(spent, upgrade, spectral.MaxStamina * combat.PerfectDodgeStaminaFraction) < spent &&
                HunterStats.ActionRefund(18, 0, 30) < 18, "Combined refunds always leave a positive action cost.");

            foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                var dodge = spectral.DodgeTiming(combat, delta);
                var baseline = new ActionTicks(combat.Dodge, delta);
                int invulnerabilityEnd = spectral.DodgeInvulnerabilityEnd(combat, delta);
                Check(dodge.ImpactEnd == baseline.ImpactEnd && invulnerabilityEnd > baseline.ImpactEnd &&
                    dodge.Total - invulnerabilityEnd == baseline.Recovery, "Spectral dash retains distance and a vulnerable recovery.");
                foreach (var attack in combat.LightAttacks.Append(combat.HeavyAttack))
                {
                    var normal = new ActionTicks(attack.Timing, delta);
                    var fast = new ActionTicks(attack.Timing, delta, zarpazo.AttackSpeed);
                    Check(fast.Total < normal.Total && fast.Window(fast.Windup) == ActionWindow.Active &&
                        fast.Window(fast.ImpactEnd) == ActionWindow.Recovery, "Retimed attacks keep all combat windows.");
                    Near(HunterController.TimedPose(fast, fast.Windup, HunterController.AttackContactPose,
                        HunterController.AttackFollowThroughPose), HunterController.AttackContactPose);
                    Near(HunterController.TimedPose(fast, fast.ImpactEnd, HunterController.AttackContactPose,
                        HunterController.AttackFollowThroughPose), HunterController.AttackFollowThroughPose);
                }
            }
        }

        private static void Near(float actual, float expected) =>
            Check(Mathf.Abs(actual - expected) < .001f, $"Expected {expected}, got {actual}.");

        private static HitResolution Resolve(CombatDefinition data, AttackDefinition attack, bool invulnerable, bool block, bool frontal, bool parry, float stamina) =>
            CombatRules.ResolveDefense(attack, invulnerable, block, frontal, parry, stamina, data.BlockDamageMultiplier, data.ParryPostureContribution);
        private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}

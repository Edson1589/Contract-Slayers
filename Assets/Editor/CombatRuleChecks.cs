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
            Check(definition.MaxHealth == 100 && definition.MaxStamina == 100 && definition.StaminaRegeneration == 25 &&
                definition.RegenerationDelay == 0.8f && definition.SprintCostPerSecond == 12, "Hunter base resources differ from GDD v0.2.");
            Run(hunter.Combat);
            CheckParryAudio(prefab);
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/10_Input/HunterControls.inputactions");
            foreach (var binding in new[] { ("LightAttack", "<Mouse>/leftButton"), ("LockTarget", "<Mouse>/middleButton"),
                ("Dodge", "<Keyboard>/space"), ("Sprint", "<Keyboard>/shift"), ("Block", "<Mouse>/rightButton"),
                ("Heal", "<Keyboard>/q"), ("Ability", "<Keyboard>/e"), ("Interact", "<Keyboard>/f") })
            {
                bool found = false;
                foreach (var item in actions.FindAction("Gameplay/" + binding.Item1, true).bindings)
                    if (item.path == binding.Item2) found = true;
                Check(found, "Missing PC binding: " + binding.Item1);
            }
            Check(UnityEngine.Object.FindObjectsByType<NetworkRunner>().Length == 0,
                "Edit-mode validation must not create a runner.");
            Debug.Log("GDD v0.2 T007-T012 edit-mode checks passed: base resources, bindings, action windows, damage/posture, guard/parry, flasks and Impulso. Gameplay and camera readability remain manual.");
        }

        public static void Run(CombatDefinition data)
        {
            Check(data.LightAttacks.Length == 3 && data.HeavyAttack.Damage == 40 && data.HeavyAttack.PostureContribution == 22 &&
                data.HeavyAttack.StaminaCost == 25 && data.ParryCost == 12 && data.ParryPostureContribution == 35 &&
                data.GuardBreakDuration == 1 && data.BlockArc == 120 && data.BlockDamageMultiplier == 0.2f &&
                data.HealingCharges == 3 && data.HealingFraction == 0.4f && data.Heal.Windup == 1.1f,
                "Combat baseline differs from GDD v0.2.");
            for (int i = 0; i < 3; i++)
            {
                var attack = data.LightAttacks[i];
                Check(attack.Damage == new[] { 20, 22, 26 }[i] && attack.PostureContribution == new[] { 6, 7, 9 }[i] &&
                    attack.StaminaCost == 12 && Mathf.Approximately(attack.Timing.Windup + attack.Timing.Active + attack.Timing.Recovery, 0.7f),
                    "Light damage, posture, cost or duration differs from GDD v0.2.");
            }
            Check(Mathf.Approximately(data.HeavyAttack.Timing.Windup + data.HeavyAttack.Timing.Active + data.HeavyAttack.Timing.Recovery, 1.15f),
                "Heavy duration differs from the initial v0.2 balance.");
            const float dt = 0.01f;
            var light = new ActionTiming { Windup = 0.22f, Active = 0.12f, Recovery = 0.35f };
            int active = CombatRules.Ticks(light.Windup, dt);
            int recovery = active + CombatRules.Ticks(light.Active, dt);
            Check(CombatRules.Window(light, active - 1, dt) == ActionWindow.Windup, "Attack became active too early.");
            Check(CombatRules.Window(light, active, dt) == ActionWindow.Active && CombatRules.Window(light, recovery, dt) == ActionWindow.Recovery, "Attack phase boundary is incorrect.");
            Check(!CombatRules.CanChain(HunterAction.Light1, light, active, dt, data.ComboWindowFrom, data.ComboWindowTo), "Combo cannot queue during impact.");
            int middleRecovery = recovery + CombatRules.Ticks(light.Recovery * 0.6f, dt);
            Check(CombatRules.CanChain(HunterAction.Light1, light, middleRecovery, dt, data.ComboWindowFrom, data.ComboWindowTo), "Combo recovery window is unavailable.");
            Check(!CombatRules.CanChain(HunterAction.Light3, light, middleRecovery, dt, data.ComboWindowFrom, data.ComboWindowTo), "A fourth combo strike must not queue.");
            Check(CombatRules.CanDodgeCancel(HunterAction.Light1, light, middleRecovery, dt), "Explicit late recovery dodge was rejected.");
            Check(!CombatRules.CanDodgeCancel(HunterAction.Light1, light, active, dt), "Attack impact cannot be dodge-cancelled.");
            Check(!CombatRules.CanDodgeCancel(HunterAction.Heavy, data.HeavyAttack.Timing, CombatRules.Ticks(data.HeavyAttack.Timing.Windup, dt), dt), "Heavy impact must remain committed.");
            Check(!CombatRules.CanDodgeCancel(HunterAction.Heal, data.Heal, 999, dt), "Healing must not allow free dodge cancellation.");
            Check(CombatRules.Ticks(data.Dodge.Active, dt) == 25 && CombatRules.Ticks(data.ParryWindow, dt) == 15, "Defense windows use the wrong simulation duration.");
            Check(CombatRules.InArc(Vector3.forward, Vector3.forward, data.BlockArc) && !CombatRules.InArc(Vector3.forward, Vector3.back, data.BlockArc), "Defense must remain frontal.");
            Check(CombatRules.InArc(Vector3.forward, Quaternion.Euler(0, 60, 0) * Vector3.forward, data.BlockArc) &&
                !CombatRules.InArc(Vector3.forward, Quaternion.Euler(0, 61, 0) * Vector3.forward, data.BlockArc), "Guard must respect the sixty-degree boundary.");
            Check(!CombatRules.CanReceive(true, true, CombatTeam.Hunters, CombatTeam.Hunters, 100) &&
                !CombatRules.CanReceive(false, true, CombatTeam.Enemies, CombatTeam.Hunters, 100), "Friendly or unauthoritative damage was accepted.");
            var parry = new AttackDefinition { Damage = 20, BlockCost = 35, Parryable = true };
            var normal = new AttackDefinition { Damage = 20, BlockCost = 35, Parryable = false };
            Check(Resolve(data, parry, true, true, true, true, 100).Outcome == DamageOutcome.Evaded, "Dodge must avoid the hit.");
            var parried = Resolve(data, parry, false, true, true, true, 100);
            Check(parried.Outcome == DamageOutcome.Parried && parried.Damage == 0 && parried.PostureContribution == 35,
                "Valid frontal parry must replace the impact and add 35 posture.");
            Check(Resolve(data, parry, false, true, true, false, 100).Outcome == DamageOutcome.Blocked,
                "An expired parry must fall back to valid held guard.");
            Check(Resolve(data, parry, false, true, false, true, 100).Damage == parry.Damage, "Rear attacks bypass defense.");
            var blocked = Resolve(data, normal, false, true, true, true, 100);
            Check(blocked.Outcome == DamageOutcome.Blocked && Mathf.Approximately(blocked.Damage, normal.Damage * data.BlockDamageMultiplier) && blocked.StaminaCost == normal.BlockCost, "A normal non-parryable hit must block, not parry.");
            Check(Resolve(data, data.TestUnblockable, false, true, true, true, 100).Outcome == DamageOutcome.Hit, "Unblockable attack was defended.");
            var area = new AttackDefinition { IsArea = true, Parryable = true };
            Check(Resolve(data, area, false, true, true, true, 100).Outcome != DamageOutcome.Parried, "Area attacks must never be parried.");
            var broken = Resolve(data, normal, false, true, true, false, 30);
            Check(broken.Outcome == DamageOutcome.GuardBroken && broken.StaminaCost == 30 && broken.Damage == 20, "Insufficient block balance must break guard without overspending.");
            var exact = Resolve(data, normal, false, true, true, false, 35);
            Check(exact.Outcome == DamageOutcome.GuardBroken && exact.Damage == normal.Damage,
                "Exact depletion must break guard without shield reduction.");
            float stamina = 11;
            Check(!HunterResourceRules.TrySpend(ref stamina, data.LightAttacks[0].StaminaCost) && stamina == 11, "Rejected action must not spend resources.");
            Check(!HunterResourceRules.TrySpend(ref stamina, data.ParryCost) && stamina == 11, "Unaffordable parry cannot spend stamina.");
            stamina = 12;
            Check(HunterResourceRules.TrySpend(ref stamina, data.ParryCost) && stamina == 0, "Parry must charge its cost on initiation.");
            Check(HunterResourceRules.Regenerate(50, 100, 25, 0.4f) == 60 &&
                HunterResourceRules.Regenerate(50, 100, 12.5f, 0.4f) == 55, "Held guard must halve regeneration.");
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
            CheckImpulso();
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

        public static void CheckImpulso()
        {
            const float delta = 0.01f;
            var ability = new ImpulsoState();
            Check(!ability.TryActivate(false, HunterAction.Ready, 100, delta) &&
                !ability.TryActivate(true, HunterAction.Heal, 100, delta), "Impulso requires an equipped, ready hunter.");
            Check(ability.TryActivate(true, HunterAction.Ready, 100, delta) && ability.ExpiresTick == 600 && ability.ReadyTick == 2600,
                "Impulso requires five-second use and twenty-five-second cooldown deadlines.");
            ability.BeginStrike();
            ability.ConfirmHit(HunterAction.Light1, 101);
            Check(ability.IsActive(101) && !ability.CanBoost(HunterAction.Light1, 101), "Light hits must not consume or receive Impulso.");
            ability.BeginStrike();
            Check(ability.IsActive(599) && ability.CanBoost(HunterAction.Heavy, 599), "Starting or missing a heavy cannot consume Impulso.");
            ability.BeginStrike();
            Check(!ability.CanBoost(HunterAction.Heavy, 600), "A heavy connecting at expiry is not boosted.");
            ability.ConfirmHit(HunterAction.Heavy, 600);
            Check(!ability.BoostedStrike, "Expired connections cannot latch the bonus.");
            ability = default;
            Check(ability.TryActivate(true, HunterAction.Ready, 100, delta), "Fresh Impulso must activate.");
            ability.BeginStrike();
            ability.ConfirmHit(HunterAction.Heavy, 599);
            Check(ability.BoostedStrike && !ability.IsActive(599) && ability.CanBoost(HunterAction.Heavy, 600),
                "The connecting heavy consumes Impulso once and retains its bonus for that strike's remaining targets.");
            ability.BeginStrike();
            Check(!ability.CanBoost(HunterAction.Heavy, 600) && !ability.TryActivate(true, HunterAction.Ready, 2599, delta),
                "Another heavy cannot reuse the bonus or bypass cooldown.");
            Check(ability.TryActivate(true, HunterAction.Ready, 2600, delta), "Impulso becomes ready at its cooldown boundary.");
            Check(Mathf.Approximately(CombatRules.SwordDamageMultiplier(1, true), 1.2f) &&
                Mathf.Approximately(CombatRules.SwordDamageMultiplier(1.12f, true), 1.3f), "Impulso adds 20% with the shared 30% damage cap.");
        }

        private static HitResolution Resolve(CombatDefinition data, AttackDefinition attack, bool invulnerable, bool block, bool frontal, bool parry, float stamina) =>
            CombatRules.ResolveDefense(attack, invulnerable, block, frontal, parry, stamina, data.BlockDamageMultiplier, data.ParryPostureContribution);
        private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}

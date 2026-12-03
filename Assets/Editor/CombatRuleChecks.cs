using System;
using System.Linq;
using ContractSlayers;
using Fusion;
using Fusion.Addons.SimpleKCC;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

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
            Check(definition.MaxHealth == 100 && definition.MaxStamina == 120 && definition.StaminaRegeneration == 30 &&
                definition.RegenerationDelay == 0.45f && definition.SprintCostPerSecond == 11 &&
                definition.WalkSpeed == 4.05f && definition.SprintSpeed == 6.75f && definition.TurnSpeed == 600,
                "Hunter mobility or stamina tuning is incorrect.");
            Run(hunter.Combat);
            CheckStaminaBudget(definition, hunter.Combat);
            CheckParryAudio(prefab);
            CheckImpactBindings(prefab);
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
            Debug.Log("Hunter edit-mode checks passed: resources, PC bindings, combo branches, dodge buffering, impact bindings, defense, flasks and Impulso. Gameplay and camera readability remain manual.");
        }

        public static void Run(CombatDefinition data)
        {
            Check(data.LightAttacks.Length == 3 && data.HeavyAttack.Damage == 40 && data.HeavyAttack.PostureContribution == 22 &&
                data.HeavyAttack.StaminaCost == 24 && data.DodgeCost == 20 && data.ParryCost == 12 && data.ParryPostureContribution == 35 &&
                data.GuardBreakDuration == 1 && data.BlockArc == 120 && data.BlockDamageMultiplier == 0.2f &&
                data.HealingCharges == 3 && data.HealingFraction == 0.4f && data.Heal.Windup == 1.1f,
                "Hunter attack, defense or flask balance is incorrect.");
            var lightDurations = new[] { 0.52f, 0.55f, 0.65f };
            for (int i = 0; i < 3; i++)
            {
                var attack = data.LightAttacks[i];
                Check(attack.Damage == new[] { 20, 22, 26 }[i] && attack.PostureContribution == new[] { 6, 7, 9 }[i] &&
                    attack.StaminaCost == 10 + i && Mathf.Approximately(attack.Timing.Windup + attack.Timing.Active + attack.Timing.Recovery, lightDurations[i]),
                    "Light damage, posture, cost or duration differs from the current Hunter tuning.");
            }
            var heavy = data.HeavyAttack.Timing;
            Check(Mathf.Approximately(heavy.Windup + heavy.Active + heavy.Recovery, 1.05f), "Heavy duration differs from the current Hunter tuning.");
            Check(data.Dodge.Recovery == 0.16f && data.BlockReleaseRecovery == 0.10f, "Defensive recovery tuning is incorrect.");
            const float dt = 0.01f;
            var light = data.LightAttacks[0].Timing;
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
            CheckComboAndDodge(data);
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
            CheckImpulso();
        }

        private static void CheckStaminaBudget(HunterDefinition definition, CombatDefinition data)
        {
            float stamina = UpgradeTreeRules.MaxStamina(definition.MaxStamina, default);
            Check(stamina == 120, "A hunter without invested PM must start with the full new base.");
            for (int i = 0; i < 2; i++)
            {
                Check(HunterResourceRules.TrySpend(ref stamina, data.LightAttacks[0].StaminaCost) &&
                    HunterResourceRules.TrySpend(ref stamina, data.LightAttacks[1].StaminaCost) &&
                    HunterResourceRules.TrySpend(ref stamina, data.HeavyAttack.StaminaCost), "The full base pool must support two heavy finishers from the light chain.");
            }
            Check(HunterResourceRules.TrySpend(ref stamina, data.DodgeCost) &&
                HunterResourceRules.TrySpend(ref stamina, data.LightAttacks[0].StaminaCost) && stamina == 0 &&
                !HunterResourceRules.TrySpend(ref stamina, data.LightAttacks[0].StaminaCost), "Two heavy finishers leave one dodge and one light opener before recovery.");
            float rate = definition.StaminaRegeneration;
            Check(HunterResourceRules.Regenerate(0, definition.MaxStamina, rate, 1) == 30 &&
                HunterResourceRules.Regenerate(0, definition.MaxStamina, rate * 0.5f, 1) == 15 &&
                HunterResourceRules.Regenerate(119, definition.MaxStamina, rate, 1) == 120, "Recovery must halve under guard and stop at maximum.");
            var tree = new TreeAllocation();
            tree.Set(10, 1);
            Check(Mathf.Approximately(UpgradeTreeRules.MaxStamina(definition.MaxStamina, tree), 126f), "Fondo rank 1 must scale the new base.");
            tree.Set(10, 2);
            tree.Set(13, 1);
            Check(Mathf.Approximately(UpgradeTreeRules.MaxStamina(definition.MaxStamina, tree), 132f) &&
                Mathf.Approximately(data.DodgeCost * UpgradeTreeRules.DodgeCostMultiplier(tree, false), 18f) &&
                Mathf.Approximately(data.DodgeCost * UpgradeTreeRules.DodgeCostMultiplier(tree, true), 19f),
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
            Check(data.FirstLightStepDistance == 0.5f && data.DodgeBufferSeconds == 0.12f, "Hunter step or dodge buffer tuning is incorrect.");
            Check(CombatRules.ComboFollowUp(HunterAction.Light1, HunterAction.Ready, true, false) == HunterAction.Light2 &&
                CombatRules.ComboFollowUp(HunterAction.Light1, HunterAction.Ready, false, true) == HunterAction.Ready &&
                CombatRules.ComboFollowUp(HunterAction.Light2, HunterAction.Light3, true, true) == HunterAction.Heavy &&
                CombatRules.ComboFollowUp(HunterAction.Light2, HunterAction.Heavy, true, false) == HunterAction.Light3,
                "The first light must lead to light two, and the second light must honor the chosen finisher.");
            foreach (int tickRate in new[] { 30, 60, 120 })
            {
                float dt = 1f / tickRate;
                var light = data.LightAttacks[1].Timing;
                int recovery = CombatRules.Ticks(light.Windup, dt) + CombatRules.Ticks(light.Active, dt);
                int cancel = recovery + Mathf.CeilToInt(CombatRules.Ticks(light.Recovery, dt) * light.DodgeCancelFrom);
                int bufferTicks = Mathf.FloorToInt(data.DodgeBufferSeconds / dt);
                Check(!CombatRules.CanBufferDodge(HunterAction.Light2, light, cancel - bufferTicks - 1, dt, data.DodgeBufferSeconds) &&
                    CombatRules.CanBufferDodge(HunterAction.Light2, light, cancel - bufferTicks, dt, data.DodgeBufferSeconds) &&
                    !CombatRules.CanDodgeCancel(HunterAction.Light2, light, cancel - 1, dt) &&
                    CombatRules.CanDodgeCancel(HunterAction.Light2, light, cancel, dt), "A buffered dodge must execute only at the allowed recovery tick.");
                Check(!CombatRules.CanBufferDodge(HunterAction.Light3, data.LightAttacks[2].Timing, cancel - 1, dt, data.DodgeBufferSeconds),
                    "The third light must remain committed.");
                Check(CombatRules.CanChain(HunterAction.Light2, light, recovery, dt, data.ComboWindowFrom, data.ComboWindowTo) &&
                    CombatRules.CanChain(HunterAction.Light2, light, CombatRules.TotalTicks(light, dt), dt, data.ComboWindowFrom, data.ComboWindowTo),
                    "Follow-up input must be accepted from recovery start through the transition tick.");
            }
        }

        private static void CheckImpactBindings(GameObject prefab)
        {
            var visuals = new SerializedObject(prefab.GetComponent<HunterCombatVisuals>());
            var clips = new[] { "lightImpact", "finisherImpact", "heavyImpact" }
                .Select(field => visuals.FindProperty(field).objectReferenceValue as AudioClip).ToArray();
            Check(clips.All(clip => clip != null && clip.length > 0) && clips.Distinct().Count() == clips.Length &&
                visuals.FindProperty("effects").objectReferenceValue is HunterVfxRig rig && rig.IsConfigured,
                "Hunter impact feedback requires the authored VFX rig and distinct audio.");
            int sequence = -1;
            Check(!HunterCombatVisuals.AcceptSequence(ref sequence, 2) && HunterCombatVisuals.AcceptSequence(ref sequence, 3) &&
                !HunterCombatVisuals.AcceptSequence(ref sequence, 3) && !HunterCombatVisuals.AcceptSequence(ref sequence, 1),
                "Confirmed feedback must ignore initial, repeated and rewound snapshots.");
        }

        public static void CheckImpulso()
        {
            foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                foreach (ActiveAbility technique in Enum.GetValues(typeof(ActiveAbility)))
                {
                    var state = new ActiveAbilityState();
                    Check(!state.TryActivate(technique, HunterAction.Heal, 100, delta), "Locked animation cannot activate a technique.");
                    Check(state.TryActivate(technique, HunterAction.Ready, 100, delta), "Every technique activates directly.");
                    Check(!state.TryActivate(technique, HunterAction.Ready, state.ReadyTick - 1, delta), "Cooldown cannot be bypassed.");
                    Check(!state.IsActive(state.ExpiresTick), "Buff expires at its deadline.");
                    Check(state.TryActivate(technique, HunterAction.Ready, state.ReadyTick, delta), "Technique is reusable at cooldown end.");
                }

                var buffer = new ActiveAbilityState();
                Check(!buffer.TryActivateBuffered(true, ActiveAbility.Impulso, HunterAction.Heavy, 100, delta, default) &&
                    buffer.TryActivateBuffered(false, ActiveAbility.Impulso, HunterAction.Ready, 101, delta, default),
                    "A press during late recovery activates when the hunter is ready.");
                buffer = default;
                buffer.TryActivateBuffered(true, ActiveAbility.Impulso, HunterAction.Heavy, 100, delta, default);
                Check(!buffer.TryActivateBuffered(false, ActiveAbility.Impulso, HunterAction.Ready, 100 + CombatRules.Ticks(.2f, delta), delta, default),
                    "Expired buffered presses do not activate later.");

                var step = new ActiveAbilityState();
                Check(step.TryActivate(ActiveAbility.ReturnStep, HunterAction.Ready, 100, delta) &&
                    step.ExpiresTick == 100 + CombatRules.Ticks(4, delta) &&
                    step.ReadyTick == 100 + CombatRules.Ticks(30, delta), "Return window and cooldown start on the first press.");
                int readyTick = step.ReadyTick;
                int lastReturnTick = step.ExpiresTick - 1;
                step.ReturnAnchor = new Vector3(5, 0, -3);
                step.ReportBlockedReturn(101, delta);
                Check(step.IsReturnBlocked(101) && !step.IsReturnBlocked(lastReturnTick) &&
                    step.ReturnAnchor == new Vector3(5, 0, -3), "A blocked return keeps the marker and expires its feedback.");
                Check(step.TryConsumeReturn(lastReturnTick) && !step.TryConsumeReturn(lastReturnTick) &&
                    step.ReadyTick == readyTick && step.ReturnAnchor == Vector3.zero,
                    "Only one return can consume the marker, with the original cooldown intact.");
                step = default;
                step.TryActivate(ActiveAbility.ReturnStep, HunterAction.Ready, 100, delta);
                Check(!step.TryConsumeReturn(step.ExpiresTick), "The return is unavailable at the exact expiry tick.");

                var brasa = new ActiveAbilityState();
                brasa.TryActivate(ActiveAbility.Replica, HunterAction.Ready, 100, delta);
                for (int i = 1; i <= 4; i++)
                {
                    int heal = 100 + CombatRules.Ticks(i, delta);
                    Check(!brasa.TryHeal(heal - 1, delta) && brasa.TryHeal(heal, delta) && !brasa.TryHeal(heal, delta),
                        "Brasa heals once at each of four one-second boundaries.");
                }
                Check(!brasa.TryHeal(brasa.ExpiresTick + CombatRules.Ticks(1, delta), delta), "Brasa stops after four pulses.");
                brasa = default;
                brasa.TryActivate(ActiveAbility.Replica, HunterAction.Ready, 100, delta);
                Check(!brasa.TryHeal(brasa.ExpiresTick + 1, delta), "Missed pulses after expiry cannot heal later.");
                int ready = brasa.ReadyTick;
                brasa.EndEffect();
                Check(brasa.ReadyTick == ready && !brasa.TryHeal(100 + CombatRules.Ticks(1, delta), delta),
                    "Falling ends the effect and input buffer without refunding the cooldown.");
            }
            var power = new TreeAllocation(); power.Set(UpgradeTreeRules.TechniquePower, 1);
            var rhythm = new TreeAllocation(); rhythm.Set(UpgradeTreeRules.TechniqueRhythm, 1);
            Check(ActiveAbilityState.ImpulsoDamage(default) == 5 && ActiveAbilityState.ImpulsoDamage(power) == 7 &&
                CampaignRules.AbilityCooldown(ActiveAbility.Impulso, rhythm) == 21, "Impulso applies fixed damage or recovers four seconds earlier.");
            Check(ActiveAbilityState.Duration(ActiveAbility.Bastion, power) == 3.5f &&
                ActiveAbilityState.Duration(ActiveAbility.Aliento, power) == 6 &&
                ActiveAbilityState.Duration(ActiveAbility.Zarpazo, power) == 6 &&
                ActiveAbilityState.Duration(ActiveAbility.ReturnStep, power) == 5 &&
                CampaignRules.AbilityCooldown(ActiveAbility.ReturnStep, rhythm) == 26 &&
                ActiveAbilityState.BrasaHealing(power) == 8 &&
                ActiveAbilityState.Cut(power).PostureContribution == 40 &&
                ActiveAbilityState.JuramentoReach(power) == 3, "Power applies each technique's authored improvement.");
        }

        public static void CheckReturnStepCollision()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Return step validation is edit-mode only.");
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var fixture = new GameObject("Return step fixtures");
                SceneManager.MoveGameObjectToScene(fixture, scene);

                BoxCollider AddBox(string name, Vector3 position, Vector3 size, bool trigger = false)
                {
                    var box = new GameObject(name);
                    SceneManager.MoveGameObjectToScene(box, scene);
                    box.transform.SetParent(fixture.transform, false);
                    box.transform.localPosition = position;
                    var collider = box.AddComponent<BoxCollider>();
                    collider.size = size;
                    collider.isTrigger = trigger;
                    return collider;
                }

                AddBox("Floor", new Vector3(2, -.5f, 2), new Vector3(12, 1, 12));
                AddBox("Wall", new Vector3(2, 1, 0), new Vector3(.2f, 2, 2));
                var threshold = AddBox("Open threshold", new Vector3(2, 1, 3), new Vector3(.4f, 2, 2), true);
                var context = fixture.AddComponent<ExpeditionScene>();
                context.Threshold = threshold;
                Physics.SyncTransforms();
                var physics = scene.GetPhysicsScene();
                var kcc = AssetDatabase.LoadAssetAtPath<GameObject>(TrialSetup.PrefabPath).GetComponent<SimpleKCC>().Settings;
                var overlaps = new Collider[16];
                var hits = new RaycastHit[16];
                var right = Vector3.right * ActiveAbilityState.ReturnStepDistance;

                Collider self = null;
                bool Step(Vector3 origin, Vector3 target, bool returning, out Vector3 destination) =>
                    CombatRules.TryStepDestination(physics, origin, target, kcc.Radius, kcc.Height, kcc.Extent,
                        kcc.CollisionLayerMask, overlaps, hits, self, returning, out destination);

                Vector3 start = Vector3.forward * 3;
                self = AddBox("Hunter collider", start + Vector3.up * .9f, new Vector3(.7f, 1.8f, .7f));
                self.gameObject.layer = kcc.ColliderLayer;
                Physics.SyncTransforms();
                Check(Step(start, start + right, false, out var away) && away == start + right, "Open path covers four meters.");
                Check(Step(away, start, true, out var returned) && returned == start, "Open return restores the marker position exactly.");
                Check(context.CrossesThreshold(start, away) && !context.CrossesThreshold(start, start + Vector3.right),
                    "A full step cannot skip the thin arena trigger.");
                Check(Step(Vector3.zero, right, false, out var stopped) && stopped.x > 1 && stopped.x < 1.6f,
                    "A wall shortens the outward step before capsule contact.");
                Check(!Step(right, Vector3.zero, true, out var blocked) && blocked == right,
                    "Return across a wall leaves the hunter in place.");
                Check(!Step(new Vector3(2, 0, 0), right, false, out _),
                    "A step cannot teleport out through a collider already overlapping the capsule.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static HitResolution Resolve(CombatDefinition data, AttackDefinition attack, bool invulnerable, bool block, bool frontal, bool parry, float stamina) =>
            CombatRules.ResolveDefense(attack, invulnerable, block, frontal, parry, stamina, data.BlockDamageMultiplier, data.ParryPostureContribution);
        private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}

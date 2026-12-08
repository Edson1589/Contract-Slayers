using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class HunterCombatVisuals : MonoBehaviour
    {
        [SerializeField] private HunterController hunter;
        [SerializeField] private Transform swordPivot, shieldPivot;
        [SerializeField] private Transform bladeBase, bladeTip, shieldFace, flaskHand, leftFoot, rightFoot;
        [SerializeField] private HunterVfxRig effects;
        [SerializeField] private AnimationClip fallAnimation;
        [SerializeField] private AudioSource parryAudio;
        [SerializeField] private AudioClip lightImpact, finisherImpact, heavyImpact, perfectDodgeAudio;
        private Quaternion swordRest, shieldRest;
        private Quaternion swordBlendFrom, shieldBlendFrom;
        private int lastParrySequence = -1, lastImpactSequence = -1, lastTechniqueSequence = -1;
        private int lastPerfectDodgeSequence = -1, poseStamp = int.MinValue, lastHitstopStamp = int.MinValue;
        private HunterAction poseAction;
        private GameObject fallRig;
        private float poseBlendStarted, hitstopEnds;
        private int lastDefenseTick, lastFlasks, lastLoadout;
        private int lastDodge = int.MinValue, lastRelease = int.MinValue;
        private Vector3 previousPosition;
        private float previousHealth, previousStamina;
        private HunterLifeState previousLife;
        private AttemptPhase previousPhase;
        private bool observed, reduced, bastionActive;
        private float now;
        private static readonly Color Silver = new Color(.79f, .89f, 1);
        private static readonly Color Gold = new Color(1, .73f, .32f);
        private static readonly Color WarmSpark = new Color(1, .35f, .10f);
        private static readonly Color CinderSmoke = new Color(.24f, .15f, .12f, .46f);
        private static readonly Color Healing = new Color(.59f, 1, .61f);

        private void Awake()
        {
            if (swordPivot != null) swordRest = swordPivot.localRotation;
            if (shieldPivot != null) shieldRest = shieldPivot.localRotation;
            if (fallAnimation != null && GetComponentInChildren<Animator>() is Animator animator) fallRig = animator.gameObject;
        }

        private void LateUpdate()
        {
            if (hunter == null || hunter.Object == null || !hunter.Object.IsValid)
            {
                if (observed) ResetPresentation();
                return;
            }

            var action = hunter.Action;
            var window = hunter.VisualWindow;
            now = Time.unscaledTime;
            reduced = UiFeedback.ReducedMotion;
            if (action == HunterAction.Dead && fallRig != null)
                fallAnimation.SampleAnimation(fallRig, Mathf.Min(fallAnimation.length, hunter.VisualElapsedTickTime * hunter.Runner.DeltaTime));
            bool parry = AcceptParry(hunter.ParrySequence);
            bool impact = AcceptSequence(ref lastImpactSequence, hunter.ImpactSequence);
            bool perfect = AcceptSequence(ref lastPerfectDodgeSequence, hunter.PerfectDodgeSequence);
            bool technique = AcceptSequence(ref lastTechniqueSequence, hunter.TechniqueSequence);
            PoseWeapons(action, impact);
            if (parry && parryAudio != null && parryAudio.clip != null) parryAudio.PlayOneShot(parryAudio.clip);
            if (impact) PlayImpactAudio(hunter.ImpactKind);
            if (perfect && parryAudio != null && perfectDodgeAudio != null) parryAudio.PlayOneShot(perfectDodgeAudio, .80f);
            if (technique && parryAudio != null && lightImpact != null) parryAudio.PlayOneShot(lightImpact, .32f);
            if (effects == null || !effects.IsConfigured) return;
            effects.ReducedMotion = reduced;

            var position = transform.position;
            var life = hunter.Cooperation.Life;
            var phase = hunter.Phase;
            int loadout = LoadoutKey();
            int flasks = hunter.FlaskUses;
            bool ended = phase is AttemptPhase.Victory or AttemptPhase.Defeat or AttemptPhase.Abandoned;
            bool changedLife = observed && life != previousLife;
            bool returned = technique && hunter.EquippedAbility == ActiveAbility.ReturnStep;
            bool clear = !observed || phase != previousPhase || loadout != lastLoadout || flasks < lastFlasks ||
                changedLife || !returned && (position - previousPosition).sqrMagnitude > 2.4f * 2.4f;
            if (clear)
            {
                effects.Clear();
                ResetMovement(position);
                bastionActive = false;
            }
            if (!observed)
            {
                lastDefenseTick = hunter.FeedbackTick;
                if (action == HunterAction.Dodge) lastDodge = hunter.VisualActionStamp;
                if (CombatRules.IsAttack(action) && window == ActionWindow.Active) lastRelease = hunter.VisualActionStamp;
            }
            bool defense = hunter.FeedbackTick > lastDefenseTick && hunter.HasFeedback;
            if (defense) lastDefenseTick = hunter.FeedbackTick;
            if (observed)
            {
                if (impact && (!ended || phase != previousPhase)) PlayImpact(hunter.ImpactKind, hunter.ImpactPoint);
                if (parry && !ended) PlayParry();
                if (perfect && !ended) PlayPerfectDodge();
                if (defense && (!ended || phase != previousPhase) && !(perfect && hunter.LastOutcome == DamageOutcome.Evaded))
                    PlayDefense(hunter.LastOutcome);
                if (changedLife && (life == HunterLifeState.Standing || previousLife == HunterLifeState.Standing))
                    PlayLifeChange(life);
            }

            if (!ended && hunter.IsStanding)
            {
                if (returned) effects.ClearBlade();
                DrawAttacks(action, window);
                DrawHealing(action, window, observed && flasks > lastFlasks && phase == previousPhase);
                DrawTechnique(technique, returned ? previousPosition : position);
                DrawMovement(action, clear || returned);
                DrawVitals();
                DrawRescue();
            }
            else if (!ended && hunter.IsDowned)
            {
                float breath = reduced ? .54f : .51f + .12f * Mathf.Sin(now * 4);
                effects.Hold(HunterVfxLoop.Downed, HunterVfxCue.Downed, position + Vector3.up * .055f,
                    Quaternion.identity, 1, breath);
            }
            else if (technique && phase != previousPhase && phase == AttemptPhase.Victory &&
                hunter.EquippedAbility == ActiveAbility.Corte)
            {
                DrawTechnique(true, position);
            }

            effects.Advance(now);
            observed = true;
            previousLife = life;
            previousPhase = phase;
            previousPosition = position;
            previousHealth = hunter.Health;
            previousStamina = hunter.Stamina;
            lastFlasks = flasks;
            lastLoadout = loadout;
        }

        private void PoseWeapons(HunterAction action, bool impact)
        {
            int stamp = hunter.VisualActionStamp;
            if (action != poseAction || stamp != poseStamp)
            {
                poseAction = action;
                poseStamp = stamp;
                hitstopEnds = 0;
                trackingBlade = false;
                BeginPoseBlend();
            }
            if (!reduced && now < hitstopEnds) return;
            if (hitstopEnds > 0)
            {
                hitstopEnds = 0;
                BeginPoseBlend();
            }

            float swing = 0;
            bool attack = CombatRules.IsAttack(action);
            if (attack) swing = SwingPose(hunter.Timing, hunter.VisualElapsedTickTime, hunter.Runner.DeltaTime, action == HunterAction.Heavy);
            else if (action == HunterAction.TechniqueCut)
                swing = 1f - Mathf.Clamp01(hunter.VisualElapsedTicks * hunter.Runner.DeltaTime / .25f);

            // These visual pivots do not own the KCC root or the hit volumes.
            bool overhead = action is HunterAction.Light3 or HunterAction.Heavy;
            var swordPose = swordRest * (overhead ? Quaternion.Euler(swing * (action == HunterAction.Heavy ? 105 : 85), 0, 0) :
                Quaternion.Euler(0, swing * (action == HunterAction.Light2 ? -85 : 85), -25));
            var shieldPose = shieldRest * Quaternion.Euler(action == HunterAction.Block ? -25 : swing * -9, 0, 0);
            if (action == HunterAction.Dodge && hunter.VisualWindow == ActionWindow.Active)
            {
                swordPose = swordRest * Quaternion.Euler(18, -22, -35);
                shieldPose = shieldRest * Quaternion.Euler(-15, 0, 8);
            }
            float blend = Mathf.SmoothStep(0, 1, (now - poseBlendStarted) / Mathf.Max(.001f, hunter.Combat.AttackBlendSeconds));
            swordPivot.localRotation = Quaternion.Slerp(swordBlendFrom, swordPose, blend);
            shieldPivot.localRotation = Quaternion.Slerp(shieldBlendFrom, shieldPose, blend);

            // Keep the pause on the confirmed swing's pose so a dash or a combo can replace it immediately.
            if (impact && attack && !reduced && hunter.HasInputAuthority && hunter.ImpactActionTick == stamp && lastHitstopStamp != stamp)
            {
                lastHitstopStamp = stamp;
                hitstopEnds = now + (action == HunterAction.Heavy ? hunter.Combat.HeavyHitstop : hunter.Combat.LightHitstop);
            }
        }

        private void BeginPoseBlend()
        {
            poseBlendStarted = now;
            swordBlendFrom = swordPivot.localRotation;
            shieldBlendFrom = shieldPivot.localRotation;
        }

        private static float SwingPose(ActionTiming timing, float elapsed, float delta, bool heavy)
        {
            int contact = CombatRules.Ticks(timing.Windup, delta);
            int active = Mathf.Max(1, CombatRules.Ticks(timing.Active, delta));
            if (elapsed < contact)
            {
                float progress = elapsed / contact;
                float loaded = heavy ? -.66f : -.43f;
                return progress < .64f ? Mathf.SmoothStep(0, loaded, progress / .64f) :
                    Mathf.SmoothStep(loaded, .24f, (progress - .64f) / .36f);
            }
            if (elapsed < contact + active)
                return Mathf.SmoothStep(.24f, 1, (elapsed - contact) / active);
            return Mathf.SmoothStep(1, 0, (elapsed - contact - active) / Mathf.Max(1, CombatRules.Ticks(timing.Recovery, delta)));
        }

        private void DrawAttacks(HunterAction action, ActionWindow window)
        {
            bool attack = CombatRules.IsAttack(action);
            bool heavy = action == HunterAction.Heavy;
            int stamp = hunter.VisualActionStamp;
            if (action is HunterAction.Staggered or HunterAction.Dodge or HunterAction.Heal or HunterAction.Block)
                effects.ClearBlade();
            var timing = hunter.Timing;
            float elapsed = hunter.VisualElapsedTickTime * hunter.Runner.DeltaTime;
            float windup = attack ? Mathf.Clamp01(hunter.VisualElapsedTickTime /
                Mathf.Max(1, CombatRules.Ticks(timing.Windup, hunter.Runner.DeltaTime))) : 0;
            bool finisher = action == HunterAction.Light3;
            bool active = attack && window == ActionWindow.Active;
            bool techniqueCut = action == HunterAction.TechniqueCut && elapsed < .16f;
            bool sweep = active || attack && window == ActionWindow.Windup && windup >= .68f || techniqueCut;
            bool charging = heavy && window == ActionWindow.Windup;
            var blade = bladeTip.position - bladeBase.position;
            if (charging || sweep)
            {
                float gain = charging ? .15f + windup * windup * .72f : heavy ? .86f : finisher ? .69f : .54f;
                effects.Hold(HunterVfxLoop.Charge, charging ? HunterVfxCue.HeavyCharge : HunterVfxCue.BladeFire,
                    bladeBase.position + blade * .10f, Quaternion.FromToRotation(Vector3.up, blade),
                    charging ? .74f + .40f * windup : 1, gain * MotionGain());
            }
            else effects.Hide(HunterVfxLoop.Charge);

            if (sweep)
                effects.SampleBlade(action, stamp, bladeBase.position, bladeTip.position, now, hunter.AshSword,
                    hunter.JuramentoSwing || (hunter.EquippedAbility == ActiveAbility.Impulso && hunter.AbilityActiveSeconds > 0), reduced);
            if (active && stamp > lastRelease)
            {
                lastRelease = stamp;
                var point = Vector3.Lerp(bladeBase.position, bladeTip.position, .73f);
                var tint = hunter.AshSword ? WarmSpark : Gold;
                float size = heavy ? 1 : finisher ? .84f : .61f;
                effects.Burst(heavy ? HunterVfxCue.HeavyRelease : HunterVfxCue.CutGlint, point,
                    Facing(transform.forward), now, size, MotionGain());
                Spray(HunterVfxParticle.Spark, point, transform.forward * 1.55f + blade.normalized * .92f, tint,
                    heavy ? 9 : finisher ? 6 : 4, 1.65f, .069f * size, .18f);
                if (heavy || finisher)
                    Spray(HunterVfxParticle.Mote, point, Vector3.up * .86f + transform.forward * .7f,
                        WarmSpark, heavy ? 6 : 3, .95f, .066f, .23f);
                if (heavy && hunter.CryptGauntlets)
                    effects.Burst(HunterVfxCue.CryptGauntlets, swordPivot.position, Facing(transform.forward), now, .85f, MotionGain());
                if (hunter.JuramentoSwing)
                {
                    float reach = hunter.Combat.GetAttack(action).Range + ActiveAbilityState.JuramentoReach(hunter.Tree);
                    effects.Burst(HunterVfxCue.Juramento, hunter.AimPoint, SliceRotation(action), now, reach, MotionGain());
                }
            }
            DrawSceneryContact(attack && (active || window == ActionWindow.Windup) || techniqueCut, active || techniqueCut, stamp, heavy);
        }

        private void PlayImpactAudio(HunterImpact impact)
        {
            var clip = impact == HunterImpact.Light ? lightImpact : impact == HunterImpact.Finisher ? finisherImpact : heavyImpact;
            if (parryAudio != null && clip != null)
                parryAudio.PlayOneShot(clip, impact == HunterImpact.Light ? .60f : impact == HunterImpact.Finisher ? .75f : .90f);
        }

        private void PlayImpact(HunterImpact impact, Vector3 point)
        {
            bool weak = hunter.ImpactWasWeakPoint;
            bool broken = impact == HunterImpact.PostureBreak;
            bool heavy = impact >= HunterImpact.Heavy;
            float force = impact switch { HunterImpact.PostureBreak => 1.55f, HunterImpact.Heavy => 1.26f,
                HunterImpact.Finisher => .91f, _ => .63f };
            var outward = (hunter.AimPoint - point).normalized;
            var surface = effects.Look(hunter.ImpactSurface);
            var rotation = Facing(outward);
            effects.Burst(weak ? HunterVfxCue.WeakPoint : heavy ? HunterVfxCue.HeavyImpact : HunterVfxCue.Contact,
                point, rotation, now, force, MotionGain());
            if (broken)
                effects.Burst(HunterVfxCue.PostureBreak, point + outward * .09f, rotation, now, 1, MotionGain());
            Spray(surface.Particle, point + outward * .06f, outward * (1.7f * force) + Vector3.up * .65f,
                surface.Fleck, Mathf.RoundToInt(7 * force), 2.55f * force, .075f * force, .22f);
            if (surface.Dust.a > 0)
                Spray(HunterVfxParticle.Dust, point, outward * .65f, surface.Dust, broken ? 4 : 2, .48f, .29f * force, .33f);
            Spray(HunterVfxParticle.Mote, point, outward * .95f + Vector3.up, weak || heavy ? Gold : WarmSpark,
                broken ? 9 : heavy ? 7 : weak ? 5 : 3, 1.18f, .070f * force, .26f);
            if (heavy && !reduced)
                Spray(HunterVfxParticle.Dust, point, Vector3.up * .62f, CinderSmoke, 3, .48f, .29f, .29f);
        }

        private void PlayParry()
        {
            var forward = transform.forward;
            var point = shieldFace.position;
            var rotation = Facing(forward);
            effects.Burst(HunterVfxCue.Parry, point, rotation, now, 1, MotionGain());
            effects.Burst(HunterVfxCue.WeakPoint, point + forward * .045f, rotation, now, 1.2f, MotionGain());
            Spray(HunterVfxParticle.Spark, point, forward * 3.1f + Vector3.up * .9f, Gold, 13, 3.8f, .087f, .22f);
            Spray(HunterVfxParticle.Mote, point, forward * 1.35f, Gold, 8, 2.5f, .075f, .27f);
            if (hunter.AshSword)
                effects.Burst(HunterVfxCue.AshSword, bladeTip.position, rotation, now, .8f, MotionGain());
        }

        private void PlayPerfectDodge()
        {
            var direction = hunter.VisualDodgeDirection;
            if (direction.sqrMagnitude < .001f) direction = transform.forward;
            var point = transform.position - direction * .34f + Vector3.up * .08f;
            effects.Burst(HunterVfxCue.PerfectDodge, point, GroundFacing(direction, Vector3.up), now, 1, MotionGain());
            Spray(HunterVfxParticle.Mote, point + Vector3.up * .26f, -direction * 1.4f + Vector3.up,
                new Color(.34f, .95f, .83f), 8, 1.4f, .07f, .23f);
            Spray(HunterVfxParticle.Spark, point + Vector3.up * .09f, -direction * 2.6f + Vector3.up * 1.2f,
                Gold, 5, .84f, .057f, .21f);
        }

        private void PlayDefense(DamageOutcome outcome)
        {
            var forward = transform.forward;
            var rotation = Facing(forward);
            float loss = Mathf.Max(0, previousHealth - hunter.Health);
            float spent = Mathf.Max(0, previousStamina - hunter.Stamina);
            float force = Mathf.Clamp01(Mathf.Max(spent / (hunter.MaxStamina * .31f), loss / (hunter.MaxHealth * .13f)));
            switch (outcome)
            {
                case DamageOutcome.Blocked:
                    effects.Burst(HunterVfxCue.Block, shieldFace.position, rotation, now, .55f + .48f * force, MotionGain());
                    Spray(HunterVfxParticle.Spark, shieldFace.position, forward * (1.4f + force), WarmSpark,
                        4 + Mathf.RoundToInt(force * 5), 1.8f + force, .065f, .18f);
                    if (hunter.MonolithShield)
                        effects.Burst(HunterVfxCue.MonolithShield, shieldFace.position, rotation, now, .73f, MotionGain());
                    break;
                case DamageOutcome.GuardBroken:
                    effects.Burst(HunterVfxCue.GuardBreak, shieldFace.position, rotation, now, 1, MotionGain());
                    Spray(HunterVfxParticle.Chip, shieldFace.position, forward * 1.6f, WarmSpark, 8, 2.7f, .084f, .30f);
                    if (!reduced)
                        Spray(HunterVfxParticle.Dust, shieldFace.position, Vector3.up * .72f, CinderSmoke, 3, .56f, .25f, .27f);
                    break;
                case DamageOutcome.Absorbed:
                    effects.Burst(HunterVfxCue.BastionBreak, hunter.AimPoint + forward * .53f, rotation, now, .79f, MotionGain());
                    Spray(HunterVfxParticle.Mote, hunter.AimPoint + forward * .53f, forward * 1.2f, Silver, 6, 1.4f, .09f, .28f);
                    break;
                case DamageOutcome.Hit:
                    effects.Burst(HunterVfxCue.Contact, hunter.AimPoint, rotation, now, .52f + .39f * force, .7f * MotionGain());
                    if (force > .68f || hunter.Action == HunterAction.Staggered)
                        effects.Burst(HunterVfxCue.GuardBreak, hunter.AimPoint, rotation, now, .72f, .54f * MotionGain());
                    Spray(HunterVfxParticle.Spark, hunter.AimPoint, -forward * 1.25f, new Color(1, .33f, .23f),
                        3 + Mathf.RoundToInt(force * 5), 1.65f, .058f, .18f);
                    if (hunter.RuinArmor && force > .55f)
                        effects.Burst(HunterVfxCue.RuinArmor, hunter.AimPoint, rotation, now, .68f, MotionGain());
                    break;
                case DamageOutcome.Evaded:
                    Spray(HunterVfxParticle.Mote, hunter.AimPoint - forward * .26f, -forward, WarmSpark, 3, .95f, .06f, .19f);
                    break;
            }
        }

        private float MotionGain() => reduced ? .68f : 1;

        private void Spray(HunterVfxParticle kind, Vector3 point, Vector3 velocity, Color color,
            int count, float scatter, float size, float lifetime) =>
            effects.Spray(kind, point, velocity, color, count, scatter, size, lifetime, reduced);

        private static Quaternion Facing(Vector3 direction)
        {
            if (direction.sqrMagnitude < .0001f) return Quaternion.identity;
            return Quaternion.LookRotation(direction.normalized, Mathf.Abs(direction.normalized.y) > .96f ? Vector3.forward : Vector3.up);
        }

        private Quaternion SliceRotation(HunterAction action) => transform.rotation * (action switch
        {
            HunterAction.Light2 => Quaternion.Euler(12, -10, -19),
            HunterAction.Light3 => Quaternion.Euler(-14, 0, 44),
            HunterAction.Heavy => Quaternion.Euler(-16, 0, 58),
            _ => Quaternion.Euler(8, 0, 13)
        });

        private int LoadoutKey() => System.HashCode.Combine(hunter.EquippedAbility, hunter.SwordRank, hunter.ShieldRank,
            hunter.GauntletsRank, hunter.ArmorRank, hunter.BootsRank, hunter.FlaskRank,
            (hunter.AshSword ? 1 : 0) | (hunter.HeathAmulet ? 2 : 0) | (hunter.MonolithShield ? 4 : 0) |
            (hunter.CryptGauntlets ? 8 : 0) | (hunter.RuinArmor ? 16 : 0));

        private void OnDisable() => ResetPresentation();

        private void ResetPresentation()
        {
            if (effects != null) effects.Clear();
            observed = false;
            lastParrySequence = lastImpactSequence = lastTechniqueSequence = -1;
            lastPerfectDodgeSequence = -1;
            poseStamp = lastHitstopStamp = int.MinValue;
            hitstopEnds = 0;
            lastDefenseTick = 0;
            lastRelease = lastDodge = sceneryStamp = int.MinValue;
        }

        public bool AcceptParry(int sequence) => AcceptSequence(ref lastParrySequence, sequence);
        public static bool AcceptSequence(ref int lastSequence, int sequence)
        {
            if (lastSequence < 0) { lastSequence = sequence; return false; }
            if (sequence <= lastSequence) return false;
            lastSequence = sequence;
            return true;
        }
    }
}

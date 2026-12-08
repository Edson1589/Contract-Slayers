using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class HunterCombatVisuals
    {
        private void DrawHealing(HunterAction action, ActionWindow window, bool applied)
        {
            if (action == HunterAction.Heal && window == ActionWindow.Windup && !hunter.HealthRestorationBlocked)
            {
                float progress = Mathf.Clamp01(hunter.VisualElapsedTicks * hunter.Runner.DeltaTime / hunter.Timing.Windup);
                var vial = flaskHand.position + transform.forward * .19f - transform.right * .08f;
                effects.Hold(HunterVfxLoop.Flask, HunterVfxCue.Flask, vial,
                    Facing(transform.forward), .75f + .34f * progress, (.20f + .54f * progress) * MotionGain());
                var offset = reduced ? Vector3.up * .08f :
                    transform.right * (.115f * Mathf.Cos(now * 9)) + Vector3.up * (.09f + .055f * Mathf.Sin(now * 9));
                effects.Hold(HunterVfxLoop.FlaskMote, HunterVfxCue.FlaskMote, vial + offset,
                    Facing(transform.forward), .34f, (.18f + .5f * progress) * MotionGain());
            }
            else
            {
                effects.Hide(HunterVfxLoop.Flask);
                effects.Hide(HunterVfxLoop.FlaskMote);
            }

            if (applied)
            {
                var point = transform.position;
                effects.Burst(HunterVfxCue.Heal, point, transform.rotation, now, hunter.FlaskRank > 0 ? 1.12f : 1,
                    MotionGain(), follow: true);
                effects.Burst(HunterVfxCue.Rescue, point + Vector3.up * .053f, transform.rotation, now, .68f, .62f * MotionGain());
                Spray(HunterVfxParticle.Mote, flaskHand.position, Vector3.up * 1.2f, Healing, 10, .76f, .074f, .45f);
                Spray(HunterVfxParticle.Spark, point + Vector3.up * .27f, Vector3.up * .96f, Gold, 4, .53f, .048f, .29f);
            }
        }

        private void DrawTechnique(bool activated, Vector3 departure)
        {
            var ability = hunter.EquippedAbility;
            var position = transform.position;
            var rotation = transform.rotation;
            var point = hunter.AimPoint;
            float strength = MotionGain();
            if (activated)
            {
                switch (ability)
                {
                    case ActiveAbility.Impulso:
                        effects.Burst(HunterVfxCue.Impulso, Vector3.Lerp(bladeBase.position, bladeTip.position, .62f),
                            Facing(transform.forward),
                            now, 1, strength, follow: true);
                        Spray(HunterVfxParticle.Spark, bladeTip.position, Vector3.up * 1.2f, Gold, 7, 1.9f, .064f, .24f);
                        break;
                    case ActiveAbility.Aliento:
                        effects.Burst(HunterVfxCue.Aliento, position + Vector3.up * .08f, rotation, now, 1, strength, follow: true);
                        effects.Burst(HunterVfxCue.Exhausted, position + Vector3.up * .05f, rotation, now, 1.1f, strength);
                        Spray(HunterVfxParticle.Mote, point, Vector3.up, new Color(.48f, .94f, 1), 7, 1.05f, .067f, .39f);
                        break;
                    case ActiveAbility.ReturnStep:
                        PlayStep(departure);
                        break;
                    case ActiveAbility.Replica:
                        effects.Burst(HunterVfxCue.Brasa, position, rotation, now, .83f, strength, follow: true);
                        Spray(HunterVfxParticle.Mote, point, Vector3.up * .9f, Gold, 6, 1, .074f, .40f);
                        break;
                    case ActiveAbility.Zarpazo:
                        effects.Burst(HunterVfxCue.Zarpazo, position + Vector3.up * .06f, rotation, now, 1, strength);
                        Spray(HunterVfxParticle.Mote, position + Vector3.up * .24f, -transform.forward * 1.8f,
                            new Color(.69f, .92f, .80f), 7, 1.2f, .051f, .27f);
                        break;
                    case ActiveAbility.Bastion:
                        effects.Burst(HunterVfxCue.BastionBreak, point + transform.forward * .57f, rotation, now, .92f, strength);
                        Spray(HunterVfxParticle.Mote, point, Vector3.up * .6f, Silver, 7, 1.08f, .093f, .31f);
                        break;
                    case ActiveAbility.Corte:
                        float range = ActiveAbilityState.Cut(hunter.Tree).Range;
                        effects.Burst(HunterVfxCue.Corte, point, rotation * Quaternion.Euler(-12, 0, -28), now, range, strength);
                        Spray(HunterVfxParticle.Spark, bladeTip.position, transform.forward * 2.2f,
                            new Color(.95f, .54f, .83f), 9, 2f, .071f, .25f);
                        break;
                    case ActiveAbility.Juramento:
                        effects.Burst(HunterVfxCue.Juramento, point, rotation, now, 1.45f, .75f * strength);
                        effects.Burst(HunterVfxCue.Impulso, bladeTip.position, Facing(transform.forward), now, 1.2f, strength);
                        Spray(HunterVfxParticle.Mote, bladeTip.position, Vector3.up * .86f,
                            new Color(.77f, .53f, 1), 5, .94f, .066f, .25f);
                        break;
                }
            }

            bool bastion = ability == ActiveAbility.Bastion && hunter.AbilityActiveSeconds > 0;
            if (bastion)
            {
                float pulse = reduced ? .25f : .24f + .055f * Mathf.Sin(now * 6.4f);
                effects.Hold(HunterVfxLoop.Ability, HunterVfxCue.Bastion, point - Vector3.up * .16f, rotation, 1, pulse);
            }
            else
            {
                effects.Hide(HunterVfxLoop.Ability);
                if (bastionActive)
                    effects.Burst(HunterVfxCue.BastionBreak, point - Vector3.up * .16f, rotation, now, 1, strength);
            }
            bastionActive = bastion;

            if (hunter.HasInputAuthority && hunter.ReturnStepOpen)
            {
                float energy = hunter.ReturnStepBlocked ? .26f : .65f;
                effects.Hold(HunterVfxLoop.Anchor, HunterVfxCue.ReturnAnchor, hunter.ReturnStepAnchor + Vector3.up * .055f,
                    Quaternion.identity, 1, energy * strength);
            }
            else effects.Hide(HunterVfxLoop.Anchor);

            int pulses = hunter.AbilityState.BrasaPulses;
            if (ability == ActiveAbility.Replica && pulses > brasaPulses && observed && hunter.Health > previousHealth)
            {
                effects.Burst(HunterVfxCue.Brasa, position, rotation, now, .91f, strength, follow: true);
                Spray(HunterVfxParticle.Mote, point - Vector3.up * .3f, Vector3.up * 1.1f, Healing, 6, .62f, .062f, .35f);
            }
            brasaPulses = pulses;
        }

        private void PlayStep(Vector3 departure)
        {
            var position = transform.position;
            if (hunter.ReturnStepOpen) departure = hunter.ReturnStepAnchor;
            var travel = position - departure;
            var rotation = GroundFacing(travel.sqrMagnitude < .02f ? transform.forward : travel, Vector3.up);
            effects.Burst(HunterVfxCue.ReturnStep, departure + Vector3.up * .07f, rotation, now, .75f, MotionGain());
            effects.Burst(HunterVfxCue.ReturnStep, position + Vector3.up * .07f, rotation, now, 1.05f, MotionGain());
            Spray(HunterVfxParticle.Mote, position + Vector3.up * .23f, Vector3.up * 1.1f, new Color(.75f, .72f, 1),
                8, 1.15f, .082f, .32f);
        }
    }
}

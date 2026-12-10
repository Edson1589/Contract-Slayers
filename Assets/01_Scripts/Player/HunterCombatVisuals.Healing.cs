using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class HunterCombatVisuals
    {
        private void DrawHealing(HunterAction action, ActionWindow window, bool applied)
        {
            if (action == HunterAction.Heal && window == ActionWindow.Windup && !hunter.HealthRestorationBlocked)
            {
                float progress = Mathf.Clamp01((float)hunter.VisualElapsedTicks / Mathf.Max(1, hunter.CurrentActionTicks.Windup));
                var vial = flaskHand.position;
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
                PlaySound(HunterSound.Heal, flaskHand.position, hunter.FlaskRank > 0 ? .80f : .68f, 34);
                effects.Burst(HunterVfxCue.Heal, point, transform.rotation, now, hunter.FlaskRank > 0 ? 1.12f : 1,
                    MotionGain(), follow: true);
                effects.Burst(HunterVfxCue.Rescue, point + Vector3.up * .053f, transform.rotation, now, .68f, .62f * MotionGain());
                Spray(HunterVfxParticle.Mote, flaskHand.position, Vector3.up * 1.2f, Healing, 10, .76f, .074f, .45f);
                Spray(HunterVfxParticle.Spark, point + Vector3.up * .27f, Vector3.up * .96f, Gold, 4, .53f, .048f, .29f);
            }
        }

    }
}

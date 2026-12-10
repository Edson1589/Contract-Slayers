using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class HunterCombatVisuals
    {
        private HunterAudio audio;
        private int audioActionStamp = int.MinValue, lastParryMiss = int.MinValue;
        private HunterAction audioAction;
        private bool rescueSound, slowSound, pullSound;
        private float nextGear, nextBreath;

        private bool LocalAudio => hunter.HasInputAuthority;

        private bool PlaySound(HunterSound cue, Vector3 point, float gain, int priority, float pitch = 1) =>
            audio != null && audio.Play(cue, point, LocalAudio, gain, priority, pitch);

        private void DrawActionAudio(HunterAction action, ActionWindow window)
        {
            if (audio == null) return;
            int stamp = hunter.VisualActionStamp;
            if (stamp > audioActionStamp)
            {
                if (CombatRules.IsAttack(audioAction)) audio.Stop(HunterSound.SwordReady);
                if (audioAction == HunterAction.Heal) audio.Stop(HunterSound.Drink);
                if (observed)
                {
                    if (CombatRules.IsAttack(action) && window == ActionWindow.Windup)
                        PlaySound(HunterSound.SwordReady, swordPivot.position, action == HunterAction.Heavy ? .48f : .29f, 70,
                            action == HunterAction.Heavy ? .84f : action == HunterAction.Light2 ? 1.12f : 1);
                    if (action == HunterAction.Block)
                        PlaySound(HunterSound.Guard, shieldFace.position, .44f, 66);
                    if (action == HunterAction.Heal && window == ActionWindow.Windup)
                        PlaySound(HunterSound.Drink, flaskHand.position, .62f, 45);
                    if (action == HunterAction.Dodge && CombatRules.IsAttack(audioAction))
                        PlaySound(HunterSound.Gear, hunter.AimPoint, .37f, 75, 1.14f);
                }
                audioAction = action;
                audioActionStamp = stamp;
            }
            if (observed && stamp > lastParryMiss && hunter.VisualUpperPose == HunterPose.ParryMiss)
            {
                lastParryMiss = stamp;
                PlaySound(HunterSound.ParryFail, shieldFace.position, .54f, 44);
            }
        }

        private void PlayReleaseAudio(HunterAction action, Vector3 point)
        {
            audio?.Stop(HunterSound.SwordReady);
            var cue = action switch
            {
                HunterAction.Light1 => HunterSound.LightOne,
                HunterAction.Light2 => HunterSound.LightTwo,
                HunterAction.Light3 => HunterSound.LightThree,
                _ => HunterSound.Heavy
            };
            bool heavy = action == HunterAction.Heavy;
            PlaySound(cue, point, heavy ? .79f : .64f, heavy ? 38 : 46);
            if (heavy && (hunter.CryptGauntlets || hunter.AshSword))
                PlaySound(HunterSound.Technique, swordPivot.position, .39f, 54, hunter.AshSword ? 1.09f : .91f);
        }

        private void PlayFootAudio(RaycastHit hit, bool sprinting)
        {
            PlaySound(HunterAudio.Step(SurfaceAt(hit.collider)), hit.point, sprinting ? .47f : .34f, 112, sprinting ? 1.11f : 1);
            if (now < nextGear) return;
            nextGear = now + (sprinting ? .44f : .68f);
            PlaySound(HunterSound.Gear, hunter.AimPoint, sprinting ? .25f : .17f, 131);
            if (sprinting && LocalAudio && hunter.Stamina < hunter.MaxStamina * .42f && now >= nextBreath)
            {
                nextBreath = now + 2.5f;
                PlaySound(HunterSound.Breath, hunter.HeadPosition, .42f, 75);
            }
        }

        private void PlayDefenseAudio(DamageOutcome outcome, bool themed)
        {
            switch (outcome)
            {
                case DamageOutcome.Hit:
                    PlaySound(HunterSound.Hurt, hunter.AimPoint, themed ? .38f : .80f, 40);
                    if (hunter.RuinArmor && previousHealth - hunter.Health > hunter.MaxHealth * .07f)
                        PlaySound(HunterSound.Technique, hunter.AimPoint, .29f, 58, .85f);
                    break;
                case DamageOutcome.Blocked:
                    if (!themed) PlaySound(HunterSound.ShieldImpact, shieldFace.position, .75f, 33);
                    if (hunter.MonolithShield) PlaySound(HunterSound.Technique, shieldFace.position, .35f, 55, .96f);
                    break;
                case DamageOutcome.GuardBroken:
                    if (!themed) PlaySound(HunterSound.PostureBreak, shieldFace.position, .81f, 24, .92f);
                    break;
            }
        }

        private void ResetActionAudio()
        {
            audioActionStamp = lastParryMiss = int.MinValue;
            audioAction = HunterAction.Ready;
            rescueSound = slowSound = pullSound = false;
            nextGear = nextBreath = 0;
        }
    }
}

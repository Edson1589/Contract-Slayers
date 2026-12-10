using System;
using System.Collections.Generic;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossVisuals
    {
        private readonly struct CryptClip
        {
            internal readonly int Hash;
            internal readonly float Length, Contact, Recovery;
            internal readonly AnimationEvent[] Feet;

            internal CryptClip(AnimationClip clip)
            {
                Hash = Animator.StringToHash("Base Layer." + clip.name);
                Length = clip.length;
                Contact = MonolithVisuals.EventTime(clip, CryptAnimations.ContactEvent, 0);
                Recovery = MonolithVisuals.EventTime(clip, CryptAnimations.RecoveryEvent, 0);
                Feet = Array.FindAll(clip.events, marker => marker.functionName == CryptAnimations.FootEvent);
            }
        }

        private Dictionary<string, CryptClip> cryptClips;
        private CryptAudio cryptAudio;
        private Transform cryptLeftFoot, cryptRightFoot;
        private Vector3 cryptPosition;
        private float cryptStride, lostFocusAt = float.NegativeInfinity;
        private int observedFocusBreak;

        private void CacheCryptClips()
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            animator.fireEvents = false;
            cryptClips = new Dictionary<string, CryptClip>();
            foreach (var clip in animator.runtimeAnimatorController.animationClips)
                cryptClips.TryAdd(clip.name, new CryptClip(clip));
            foreach (var joint in animator.GetComponentsInChildren<Transform>(true))
            {
                if (joint.name == "Left_Foot") cryptLeftFoot = joint;
                else if (joint.name == "Right_Foot") cryptRightFoot = joint;
            }
        }

        private void AnimateCrypt(BossState state)
        {
            float clock = boss.HasStateAuthority ? boss.Runner.LocalRenderTime : boss.Runner.RemoteRenderTime;
            float delta = boss.Runner.DeltaTime;
            int elapsedTicks = boss.VisualElapsedTicks;
            float elapsed = elapsedTicks * delta;
            if (animationState == 0 || lastAttempt != boss.Attempt)
            {
                animationState = blendFrom = observedFocusBreak = 0;
                readyTime = clock;
                hitTime = victoryTime = lostFocusAt = float.NegativeInfinity;
                previousHealth = boss.Health;
                cryptPosition = transform.position;
                previousFacing = transform.rotation;
                cryptStride = 0;
            }
            Vector3 travel = transform.position - cryptPosition;
            travel.y = 0;
            cryptPosition = transform.position;
            float turn = Mathf.DeltaAngle(previousFacing.eulerAngles.y, transform.eulerAngles.y);
            previousFacing = transform.rotation;
            bool free = !boss.InSequence && state is (BossState.Idle or BossState.Approach);
            if (free && boss.Health < previousHealth) hitTime = clock;
            previousHealth = boss.Health;
            if (boss.CryptFocusBreakTick > observedFocusBreak && boss.CryptWeakened)
            {
                observedFocusBreak = boss.CryptFocusBreakTick;
                lostFocusAt = observedFocusBreak * delta;
            }

            string name;
            float age;
            float previousStride = cryptStride;
            bool advanced = false;
            int tick = boss.StartedTick;
            if (boss.InSequence)
            {
                name = CryptAnimations.AttackClip(boss.Pattern, boss.Step);
                var attack = cryptClips[name];
                float pose = CryptAnimations.AttackTime(name, boss.AttackTiming, boss.RecoverySeconds,
                    elapsedTicks, delta, attack.Contact, attack.Recovery, boss.CryptStepArrival);
                SampleAnimation(attack.Hash, tick, clock, pose, .085f);
                return;
            }

            if (boss.Result == AttemptPhase.Victory || state == BossState.Dead)
            {
                name = "Death";
                tick = boss.AttemptEndedTick > 0 ? boss.AttemptEndedTick : tick;
                age = boss.AttemptEndedTick > 0 ? clock - tick * delta : elapsed;
            }
            else if (state == BossState.PhaseTransition)
            {
                name = "Pact";
                age = elapsed / boss.Definition.TransitionDuration * cryptClips[name].Length;
            }
            else if (state == BossState.Staggered)
            {
                name = "Stagger";
                age = elapsed / boss.Definition.PostureBreakDuration * cryptClips[name].Length;
            }
            else
            {
                tick = 0;
                if (boss.Result == AttemptPhase.Defeat)
                {
                    if (float.IsNegativeInfinity(victoryTime)) victoryTime = clock;
                    name = "Victory"; age = clock - victoryTime;
                }
                else if (!boss.EncounterEnabled) { name = "Ready"; age = clock - readyTime; }
                else if (clock >= lostFocusAt && clock - lostFocusAt < cryptClips["Weakened"].Length) { name = "Weakened"; age = clock - lostFocusAt; }
                else if (clock - hitTime < cryptClips["Hit"].Length) { name = "Hit"; age = clock - hitTime; }
                else if (state == BossState.Approach)
                {
                    name = boss.ApproachStrafe < 0 ? "CombatLeft" : boss.ApproachStrafe > 0 ? "CombatRight" : "Walk";
                    bool walk = name == "Walk";
                    float meters = walk ? Vector3.Dot(travel, transform.forward) : Mathf.Abs(Vector3.Dot(travel, transform.right));
                    float stride = (walk ? CryptAnimations.WalkStride : CryptAnimations.StrafeStride) * animator.transform.lossyScale.x;
                    if (travel.sqrMagnitude < 1)
                    {
                        cryptStride = Mathf.Repeat(cryptStride + meters / stride, 1);
                        advanced = meters > .0001f;
                    }
                    age = cryptStride * cryptClips[name].Length;
                }
                else if (Mathf.Abs(turn) > .45f)
                {
                    name = turn < 0 ? "TurnLeft" : "TurnRight";
                    age = animationState == cryptClips[name].Hash ? clock - blendStarted : 0;
                }
                else if (animationState == cryptClips["TurnLeft"].Hash && clock - blendStarted < cryptClips["TurnLeft"].Length)
                { name = "TurnLeft"; age = clock - blendStarted; }
                else if (animationState == cryptClips["TurnRight"].Hash && clock - blendStarted < cryptClips["TurnRight"].Length)
                { name = "TurnRight"; age = clock - blendStarted; }
                else { name = "Idle"; age = Mathf.Repeat(clock, cryptClips[name].Length); }
            }

            var clip = cryptClips[name];
            float phase = Mathf.Clamp01(age / clip.Length);
            bool pivot = animationState == clip.Hash && name is ("TurnLeft" or "TurnRight");
            float previousPhase = animationTime;
            SampleAnimation(clip.Hash, tick, clock, phase, .12f);
            if (cryptAudio == null || !advanced && !pivot) return;
            foreach (var marker in clip.Feet)
            {
                float contact = marker.time / clip.Length;
                bool crossed = pivot ? previousPhase < contact && phase >= contact :
                    MonolithVisuals.CrossedFootContact(previousStride, cryptStride, contact);
                if (!crossed) continue;
                var foot = marker.intParameter == 0 ? cryptLeftFoot : cryptRightFoot;
                if (foot != null) cryptAudio.Footfall(foot.position, pivot);
            }
        }
    }
}

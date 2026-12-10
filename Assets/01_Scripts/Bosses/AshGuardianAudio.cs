using System;
using UnityEngine;

namespace ContractSlayers
{
    [DisallowMultipleComponent, RequireComponent(typeof(EncounterAudio))]
    public sealed class AshGuardianAudio : MonoBehaviour
    {
        [SerializeField] private Transform leftFoot, rightFoot;
        [SerializeField] private AudioClip armoredStep, weaponReady, parryTell, heavyTell, fireTell;
        [SerializeField] private AudioClip lightCut, heavyCut, thrustRelease, stoneSlam, burningRush;
        [SerializeField] private AudioClip ashWave, column, blast, trailIgnite;
        [SerializeField] private AudioClip armorHit, parryImpact, shieldImpact, postureBreak, ignition, entrance, collapse;

        private enum Hazard { Warning, Column, Wave, Blast, Trail }
        private const int Capacity = BossController.AshVolumeCapacity + BossController.AshPhaseColumnCapacity;
        private const int AttackPriority = 42;
        private const float CueTolerance = .24f;

        private struct Candidate
        {
            internal ElementalVolume Volume;
            internal float Distance;
        }

        private readonly int[] seen = new int[Capacity];
        private readonly int[] warned = new int[Capacity];
        private readonly int[] lastHazard = new int[5];
        private readonly Candidate[] candidates = new Candidate[5];
        private EncounterAudio output;
        private int attempt = -1;
        private int lastRender, strikeTick, strikeStage, reactionTick, ignitionTick, collapseTick, footTick;
        private float health, heat;
        private bool entered, overloaded, current, wasFighting;
        private Vector3 listener;

        internal bool Ready => isActiveAndEnabled && output != null && output.Ready;

        private void Awake() => output = GetComponent<EncounterAudio>();

        private bool Observe(BossController boss, int tick)
        {
            if (boss.Attempt < attempt) return false;
            if (boss.Attempt != attempt)
            {
                attempt = boss.Attempt;
                Array.Fill(seen, int.MinValue);
                Array.Fill(warned, int.MinValue);
                Array.Fill(lastHazard, int.MinValue);
                lastRender = strikeTick = reactionTick = ignitionTick = collapseTick = footTick = int.MinValue;
                strikeStage = 0;
                health = boss.Health;
                heat = boss.AshHeatFraction;
                entered = overloaded = wasFighting = false;
            }
            if (tick < lastRender) return false;
            lastRender = tick;
            return true;
        }

        internal void Draw(BossController boss, BossState state, float elapsed)
        {
            bool observed = Observe(boss, boss.AshRenderTick);
            current = observed && boss.EncounterEnabled && !boss.AttemptFinished;
            if (!observed) return;
            var point = boss.AimPoint;
            if (!entered && boss.Stage == EncounterStage.Introduction)
            {
                if (boss.PresentationAge < .6f) output.Play(entrance, point, .88f, 34);
                entered = true;
            }
            if (state == BossState.Dead && elapsed >= AshGuardianEffects.CollapseSeconds && elapsed < 1.6f &&
                AshGuardianEffects.AcceptTick(boss.StartedTick, ref collapseTick))
                output.Play(collapse, boss.transform.position, 1, 30);

            if (!current) { health = boss.Health; wasFighting = false; return; }
            if (!wasFighting) { health = boss.Health; wasFighting = true; }
            if (!entered && boss.Result == AttemptPhase.Combat)
            {
                if (boss.AttemptSeconds < .6f) output.Play(entrance, point, .72f, 34);
                entered = true;
            }

            if ((state is BossState.Preparation or BossState.Attacking) &&
                BossVisuals.AcceptCue(state, boss.StartedTick, ref strikeTick, ref strikeStage))
            {
                float delta = boss.Runner.DeltaTime;
                float activeAt = CombatRules.Ticks(boss.AttackTiming.Windup, delta) * delta;
                if (state == BossState.Preparation && elapsed <= CueTolerance) PlayTell(boss, point);
                if (state == BossState.Attacking && elapsed - activeAt <= CueTolerance && !boss.AshRushParried)
                    PlayAttack(boss, point);
            }

            if (state == BossState.PhaseTransition && elapsed >= boss.AshPhaseIgnitionSeconds &&
                AshGuardianEffects.AcceptTick(boss.StartedTick, ref ignitionTick))
                output.Play(ignition, point, 1, EncounterAudio.WarningPriority);

            bool isOverloaded = state == BossState.Overloaded;
            if ((isOverloaded || state == BossState.Staggered) && elapsed <= CueTolerance &&
                AshGuardianEffects.AcceptTick(boss.StartedTick, ref reactionTick))
                output.Play(isOverloaded ? ignition : postureBreak, point, .92f, 32, isOverloaded ? .78f : 1);
            if (overloaded && !isOverloaded && state != BossState.PhaseTransition)
                output.Play(weaponReady, point, .42f, 82, .82f);
            overloaded = isOverloaded;

            if (boss.Health < health && state is not (BossState.PhaseTransition or BossState.Staggered))
                output.Play(armorHit, point, .43f, 76);
            health = Mathf.Min(health, boss.Health);
            if (boss.AshHeatFraction > heat && state != BossState.PhaseTransition)
                output.Play(trailIgnite, point, Mathf.Lerp(.18f, .34f, boss.AshHeatFraction), 94, 1.23f);
            heat = boss.AshHeatFraction;
        }

        private void PlayTell(BossController boss, Vector3 point)
        {
            var pattern = boss.ActionPattern;
            bool parryable = boss.Attack.Parryable;
            bool flame = pattern is BossPattern.AshCut or BossPattern.AshBlast or BossPattern.AshEruption or BossPattern.BurningTrail;
            bool heavy = pattern == BossPattern.Overhead || pattern == BossPattern.Combo && boss.Step >= 2;
            var clip = parryable ? parryTell : flame ? fireTell : heavy ? heavyTell : weaponReady;
            float pitch = pattern == BossPattern.ChargedThrust ? .87f : pattern == BossPattern.BurningRush ? 1.13f :
                pattern == BossPattern.AshBlast ? .88f : 1;
            output.Play(clip, point, parryable || flame || heavy ? .93f : .65f,
                parryable || flame || heavy ? EncounterAudio.WarningPriority : 34, pitch);
        }

        private void PlayAttack(BossController boss, Vector3 point)
        {
            var pattern = boss.ActionPattern;
            var clip = pattern switch
            {
                BossPattern.Combo when boss.Step < 2 => lightCut,
                BossPattern.Combo or BossPattern.AshCut or BossPattern.BurningTrail => heavyCut,
                BossPattern.Thrust or BossPattern.ChargedThrust => thrustRelease,
                BossPattern.Overhead or BossPattern.AshEruption => stoneSlam,
                BossPattern.BurningRush => burningRush,
                _ => null
            };
            if (pattern == BossPattern.Overhead)
                point = boss.MotionOrigin + boss.MotionRotation * Vector3.forward * 1.65f;
            float gain = pattern is BossPattern.AshCut or BossPattern.AshEruption ? .72f : .92f;
            float pitch = pattern == BossPattern.ChargedThrust ? .77f : pattern == BossPattern.Combo && boss.Step == 1 ? .91f : 1;
            output.Play(clip, point, gain, AttackPriority, pitch, attached: pattern == BossPattern.BurningRush);
        }

        internal void Footfall(BossController boss, float previous, float travel)
        {
            if (!Ready || !boss.EncounterEnabled || boss.AttemptFinished || travel <= 0 || travel > .4f) return;
            int tick = boss.AshRenderTick;
            if (!Observe(boss, tick)) return;
            // These phases match the authored Walk and CombatLeft/Right foot contacts.
            Transform foot = CrossedContact(previous, travel, .18f) ? leftFoot :
                CrossedContact(previous, travel, .68f) ? rightFoot : null;
            if (foot != null && AshGuardianEffects.AcceptTick(tick, ref footTick))
                output.Play(armoredStep, foot.position, .52f, 114);
        }

        internal static bool CrossedContact(float from, float travel, float contact)
        {
            float offset = Mathf.Repeat(contact - from, 1);
            return offset > 0 && offset <= travel;
        }

        internal bool PlayHunterContact(DamageOutcome outcome, Vector3 point)
        {
            if (!Ready) return false;
            return outcome switch
            {
                DamageOutcome.Parried => output.Play(parryImpact, point, .94f, 28),
                DamageOutcome.Blocked or DamageOutcome.GuardBroken or DamageOutcome.Absorbed => output.Play(shieldImpact, point, .8f, 51),
                DamageOutcome.Hit => output.Play(armorHit, point, .78f, 56, .83f),
                _ => false
            };
        }

        internal void BeginHazards(Vector3 fallback)
        {
            var camera = Camera.main;
            listener = camera != null ? camera.transform.position : fallback;
            Array.Clear(candidates, 0, candidates.Length);
        }

        internal void ObserveHazard(int index, ElementalVolume volume, int tick, float delta, bool periodic)
        {
            if (!current) return;
            float age = (tick - volume.StartTick) * delta;
            if (periodic && age < 0 && age >= -.58f && AshGuardianEffects.AcceptTick(volume.StartTick, ref warned[index]))
                Select(Hazard.Warning, volume, volume.Origin, 18);
            if (!volume.Active(tick) || age > CueTolerance || !AshGuardianEffects.AcceptTick(volume.StartTick, ref seen[index])) return;
            var kind = volume.Shape switch
            {
                ElementalShape.Column => Hazard.Column,
                ElementalShape.Wave => Hazard.Wave,
                ElementalShape.Disc => Hazard.Blast,
                _ => Hazard.Trail
            };
            Select(kind, volume, volume.Position(tick), kind == Hazard.Trail ? 24 : 42);
        }

        private void Select(Hazard kind, ElementalVolume volume, Vector3 point, float range)
        {
            float distance = (point - listener).sqrMagnitude;
            ref var candidate = ref candidates[(int)kind];
            if (distance > range * range || candidate.Volume.EndTick > 0 && distance >= candidate.Distance) return;
            candidate = new Candidate { Volume = volume, Distance = distance };
        }

        internal void PlayHazards(int tick, float delta)
        {
            for (int i = 0; i < candidates.Length; i++)
            {
                var volume = candidates[i].Volume;
                if (volume.EndTick <= volume.StartTick) continue;
                var kind = (Hazard)i;
                float spacing = kind == Hazard.Warning ? .62f : kind == Hazard.Column ? .29f : .17f;
                if (lastHazard[i] != int.MinValue && (tick - lastHazard[i]) * delta < spacing) continue;
                lastHazard[i] = tick;
                var clip = kind switch { Hazard.Warning => fireTell, Hazard.Column => column, Hazard.Wave => ashWave,
                    Hazard.Blast => blast, _ => trailIgnite };
                float gain = kind switch { Hazard.Blast => 1, Hazard.Column => .83f, Hazard.Wave => .80f,
                    Hazard.Warning => .73f, _ => .56f };
                output.Play(clip, volume.Position(tick), gain, kind == Hazard.Warning ? EncounterAudio.WarningPriority : AttackPriority,
                    travel: kind == Hazard.Wave ? volume : default);
            }
        }
    }
}

using System;
using UnityEngine;

namespace ContractSlayers
{
    [DisallowMultipleComponent, RequireComponent(typeof(EncounterAudio))]
    public sealed class HeathFangAudio : MonoBehaviour
    {
        [SerializeField] private AudioClip entrance, fury, collapse, breath, pawstep, windup, stalk;
        [SerializeField] private AudioClip bite, claw, tail, charge, launch, landing, cast, howl;
        [SerializeField] private AudioClip thorn, quillLaunch, quillHit, roots, packlingForm, packlingBite;
        [SerializeField] private AudioClip crash, posture, hit, parryImpact, shieldImpact;

        internal const float CueTolerance = .23f;
        private const int AttackPriority = 42;
        private enum HazardCue { Warning, Thorn, Root, Flight, Quill }

        private struct Candidate
        {
            internal Vector3 Point;
            internal float Distance;
            internal int Tick;
        }

        private readonly Candidate[] candidates = new Candidate[5];
        private readonly int[] lastHazard = new int[5];
        private EncounterAudio output;
        private int attempt = -1;
        private int renderTick, strikeTick, strikeStage, footTick, nextBreath, nextHit;
        private float health;
        private bool entered, fighting;
        private Vector3 listener;

        internal bool Ready => isActiveAndEnabled && output != null && output.Ready;

        private void Awake() => output = GetComponent<EncounterAudio>();

        internal void ResetObservation() => attempt = -1;

        internal bool Observe(BossController boss, BossState state)
        {
            if (!Ready || boss.Attempt < attempt) return false;
            float delta = boss.Runner.DeltaTime;
            float clock = boss.HasStateAuthority ? boss.Runner.LocalRenderTime : boss.Runner.RemoteRenderTime;
            int tick = Mathf.FloorToInt(clock / delta + .00001f);
            if (attempt != boss.Attempt)
            {
                attempt = boss.Attempt;
                Array.Fill(lastHazard, int.MinValue);
                renderTick = strikeTick = footTick = int.MinValue;
                strikeStage = 0;
                nextBreath = nextHit = tick;
                health = boss.Health;
                entered = fighting = false;
            }
            if (tick < renderTick) return false;
            renderTick = tick;

            bool intro = boss.Stage == EncounterStage.Introduction;
            if (!entered && (intro || boss.Result == AttemptPhase.Combat))
            {
                if ((intro ? boss.PresentationAge : boss.AttemptSeconds) < .6f)
                    output.Play(entrance, boss.AimPoint, .94f, 32);
                entered = true;
            }

            bool live = boss.EncounterEnabled && !boss.AttemptFinished;
            if (!live || !fighting) health = boss.Health;
            fighting = live;
            if (!live) return state == BossState.Dead;

            float elapsed = boss.VisualElapsedTicks * delta;
            if (BossVisuals.AcceptCue(state, boss.StartedTick, ref strikeTick, ref strikeStage) &&
                state == BossState.Preparation && elapsed <= CueTolerance)
                PlayTell(boss);

            if (boss.Health < health && tick >= nextHit && state is not (BossState.Staggered or BossState.PhaseTransition))
            {
                output.Play(hit, boss.AimPoint, .53f, 74);
                nextHit = tick + CombatRules.Ticks(.21f, delta);
            }
            health = Mathf.Min(health, boss.Health);

            if (tick >= nextBreath && (state is BossState.Idle or BossState.Approach) && boss.AttemptSeconds > 2.6f)
            {
                output.Play(breath, boss.AimPoint, .33f, 130, boss.Phase == 2 ? 1.17f : 1);
                nextBreath = tick + CombatRules.Ticks(boss.Phase == 2 ? 2.5f : 3.7f, delta);
            }
            return true;
        }

        private void PlayTell(BossController boss)
        {
            var pattern = boss.ActionPattern;
            bool ground = pattern is BossPattern.Thorns or BossPattern.QuillRain or BossPattern.TrappingRoots;
            bool committed = pattern is BossPattern.Charge or BossPattern.Leap or BossPattern.SavageRend or BossPattern.PackCall;
            var clip = ground ? cast : pattern == BossPattern.PredatorStalk ? stalk : windup;
            float pitch = pattern switch
            {
                BossPattern.Leap or BossPattern.QuillRain => 1.17f,
                BossPattern.Tail => 1.12f,
                BossPattern.TrappingRoots or BossPattern.PackCall => .83f,
                BossPattern.SavageRend when boss.Step == 2 => .79f,
                _ => 1
            };
            float gain = ground || committed ? .87f : .68f;
            bool played = output.Play(clip, boss.AimPoint, gain,
                ground || committed || boss.Attack.Parryable ? EncounterAudio.WarningPriority : 34, pitch);
            // The cast already announces ground markers that appear on the same tick.
            if (played && ground) lastHazard[(int)HazardCue.Warning] = Mathf.Max(lastHazard[(int)HazardCue.Warning], boss.StartedTick);
        }

        internal AudioClip AttackClip(BossPattern pattern, int step) => pattern switch
        {
            BossPattern.Bite when step < 2 => bite,
            BossPattern.Bite or BossPattern.SavageRend => claw,
            BossPattern.Tail => tail,
            BossPattern.Charge => charge,
            BossPattern.Leap => landing,
            BossPattern.PackCall => howl,
            BossPattern.Thorns or BossPattern.TrappingRoots => cast,
            _ => null
        };

        internal void Strike(BossController boss, Vector3 muzzle, Vector3 paw, Vector3 tailTip)
        {
            var pattern = boss.ActionPattern;
            bool finisher = pattern == BossPattern.SavageRend && boss.Step == 2;
            var point = pattern switch
            {
                BossPattern.Leap => boss.MotionDestination,
                BossPattern.Charge => boss.transform.position,
                BossPattern.Tail => tailTip,
                BossPattern.Thorns or BossPattern.TrappingRoots or BossPattern.SavageRend => paw,
                BossPattern.Bite when boss.Step == 2 => paw,
                _ => muzzle
            };
            float gain = pattern is BossPattern.Thorns or BossPattern.TrappingRoots ? .45f : .90f;
            float pitch = finisher ? .84f : boss.Step == 1 ? 1.07f : 1;
            output.Play(AttackClip(pattern, boss.Step), point, gain, AttackPriority, pitch, attached: pattern == BossPattern.Charge);
            if (finisher) output.Play(landing, boss.transform.position + boss.transform.forward * 1.13f, .63f, 48);
        }

        internal void Launch(Vector3 point) => output.Play(launch, point, .73f, AttackPriority);

        internal void PhaseBurst(Vector3 point) => output.Play(fury, point, 1, EncounterAudio.WarningPriority);

        internal void Reaction(BossState state, bool collision, Vector3 point) => output.Play(state switch
        {
            BossState.Dead => collapse,
            BossState.BeastExhausted => breath,
            _ => collision ? crash : posture
        }, point, state == BossState.BeastExhausted ? .74f : .96f, 30);

        internal static int GaitContact(float previous, float travel)
        {
            if (travel <= 0 || travel > .4f) return 0;
            return AshGuardianAudio.CrossedContact(previous, travel, .06f) ? -1 :
                AshGuardianAudio.CrossedContact(previous, travel, .56f) ? 1 : 0;
        }

        internal bool Footfall(Vector3 point, bool stalking)
        {
            return HeathFangEffects.AcceptStamp(renderTick, ref footTick) &&
                output.Play(pawstep, point, stalking ? .32f : .58f, 112, stalking ? 1.11f : 1);
        }

        internal bool PlayHunterContact(DamageOutcome outcome, Vector3 point)
        {
            if (!Ready) return false;
            return outcome switch
            {
                DamageOutcome.Parried => output.Play(parryImpact, point, .95f, 28),
                DamageOutcome.Blocked or DamageOutcome.GuardBroken or DamageOutcome.Absorbed =>
                    output.Play(shieldImpact, point, .81f, 51),
                DamageOutcome.Hit => output.Play(hit, point, .81f, 56, .89f),
                _ => false
            };
        }

        internal void PacklingArrival(Vector3 point) => output.Play(packlingForm, point, .54f, 76);
        internal void PacklingTell(Vector3 point) => output.Play(windup, point, .48f, 34, 1.36f);
        internal void PacklingStrike(Vector3 point) => output.Play(packlingBite, point, .75f, 54);
        internal void PacklingStep(Vector3 point) => output.Play(pawstep, point, .27f, 140, 1.43f);
        internal void PacklingExit(Vector3 point, bool killed) => output.Play(killed ? hit : packlingForm, point, .40f, 102, 1.3f);

        internal void BeginHazards(Vector3 fallback)
        {
            var camera = Camera.main;
            listener = camera != null ? camera.transform.position : fallback;
            Array.Clear(candidates, 0, candidates.Length);
        }

        internal void ObserveHazard(HeathHazard hazard, float tick, float delta)
        {
            float age = (tick - hazard.ImpactTick) * delta;
            if (age < 0)
            {
                if ((tick - hazard.WarningTick) * delta <= CueTolerance)
                    Select(HazardCue.Warning, hazard.Center, hazard.WarningTick, 12, delta);
                float flightAge = (tick - hazard.LaunchTick) * delta;
                if (hazard.Kind == HeathHazardKind.Quill && flightAge >= 0 && flightAge <= CueTolerance)
                    Select(HazardCue.Flight, hazard.Launch, hazard.LaunchTick, 32, delta);
                return;
            }
            if (age > CueTolerance) return;
            var kind = hazard.Kind == HeathHazardKind.Roots ? HazardCue.Root :
                hazard.Kind == HeathHazardKind.Thorns ? HazardCue.Thorn : HazardCue.Quill;
            Select(kind, hazard.Center, hazard.ImpactTick, 21, delta);
        }

        private void Select(HazardCue kind, Vector3 point, int tick, float range, float delta)
        {
            int index = (int)kind;
            float spacing = kind is HazardCue.Warning or HazardCue.Flight ? .61f : .31f;
            if (!CanPlayHazard(lastHazard[index], tick, delta, spacing)) return;
            float distance = (point - listener).sqrMagnitude;
            ref var candidate = ref candidates[index];
            if (distance > range * range || candidate.Tick > 0 && distance >= candidate.Distance) return;
            candidate = new Candidate { Point = point, Distance = distance, Tick = tick };
        }

        internal static bool CanPlayHazard(int previous, int next, float delta, float spacing) =>
            next > 0 && (previous == int.MinValue || next > previous && (next - previous) * delta >= spacing);

        internal void PlayHazards()
        {
            for (int i = 0; i < candidates.Length; i++)
            {
                var kind = (HazardCue)i;
                var candidate = candidates[i];
                if (candidate.Tick <= 0) continue;
                lastHazard[i] = candidate.Tick;
                var clip = kind switch
                {
                    HazardCue.Warning => cast,
                    HazardCue.Thorn => thorn,
                    HazardCue.Root => roots,
                    HazardCue.Flight => quillLaunch,
                    _ => quillHit
                };
                float gain = kind switch { HazardCue.Warning => .58f, HazardCue.Flight => .78f, _ => .71f };
                output.Play(clip, candidate.Point, gain, kind == HazardCue.Warning ? EncounterAudio.WarningPriority : 60);
            }
        }
    }
}

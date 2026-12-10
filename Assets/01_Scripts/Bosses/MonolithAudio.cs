using System;
using UnityEngine;

namespace ContractSlayers
{
    [DisallowMultipleComponent, RequireComponent(typeof(EncounterAudio))]
    public sealed class MonolithAudio : MonoBehaviour
    {
        [SerializeField] private AudioClip stoneStep, stoneMotion, parryTell, heavyTell, stoneSweep, graniteStrike, groundShock;
        [SerializeField] private AudioClip rockExtract, rockRelease, boulderLanding, stoneShatter, pillarRise, earthFracture;
        [SerializeField] private AudioClip coreCharge, coreBeam, corePulse, stoneBind, phaseFracture, stoneCollapse;
        [SerializeField] private AudioClip awakening, fragmentStep, bossHit, parryImpact, shieldImpact;

        internal enum Cue
        {
            StoneStep, StoneMotion, ParryTell, HeavyTell, StoneSweep, GraniteStrike, GroundShock, RockExtract,
            RockRelease, BoulderLanding, StoneShatter, PillarRise, EarthFracture, CoreCharge, CorePulse, StoneBind,
            PhaseFracture, StoneCollapse, Awakening, FragmentStep, BossHit
        }

        internal enum Cluster
        {
            ColumnWarning, Granite, ColumnRise, BoulderLanding, Fracture, Debris, BeamContact, FragmentForm,
            FragmentStep, FragmentReturn, Count
        }

        private struct Candidate
        {
            internal Cue Cue;
            internal Vector3 Point;
            internal float Distance, Gain, Pitch;
        }

        internal const float CueTolerance = .23f;
        private readonly Candidate[] candidates = new Candidate[(int)Cluster.Count];
        private readonly int[] nextCluster = new int[(int)Cluster.Count];
        private EncounterAudio output;
        private AudioSource beamVoice;
        private int attempt = -1, lastTick, windupStamp, phaseStamp, nextHit, nextPulse;
        private float delta, health, beamGain;
        private bool entered, fighting, canPlay;
        private Vector3 listener;

        private void Awake() => output = GetComponent<EncounterAudio>();

        internal void Observe(BossController boss, BossState state, int tick, float elapsed, Vector3 core)
        {
            canPlay = false;
            if (output == null || !output.Ready)
            {
                StopBeam();
                return;
            }
            if (boss.Attempt < attempt) return;
            if (boss.Attempt != attempt)
            {
                attempt = boss.Attempt;
                lastTick = int.MinValue;
                windupStamp = phaseStamp = 0;
                nextHit = nextPulse = tick;
                entered = fighting = false;
                Array.Fill(nextCluster, int.MinValue);
                Array.Clear(candidates, 0, candidates.Length);
                StopBeam();
            }
            if (tick < lastTick) return;
            lastTick = tick;
            delta = boss.Runner.DeltaTime;
            var hunter = TrialSession.Active?.Hunter;
            listener = hunter != null && hunter.Object != null && hunter.Object.IsValid && hunter.Runner == boss.Runner
                ? hunter.AimPoint : core;

            bool combat = boss.EncounterEnabled && boss.Result == AttemptPhase.Combat;
            bool intro = boss.Stage == EncounterStage.Introduction;
            if (fighting && !combat)
            {
                output.StopEffects();
                StopBeam();
            }
            canPlay = combat || intro || boss.Result == AttemptPhase.Victory && state == BossState.Dead;
            if (!entered && (intro || combat))
            {
                if ((intro ? boss.PresentationAge : boss.AttemptSeconds) < .6f)
                    Play(Cue.Awakening, core, .91f, 32);
                entered = true;
            }

            if (combat)
            {
                if (state == BossState.Preparation && MonolithMarkers.AcceptEvent(boss.StartedTick, elapsed, CueTolerance, ref windupStamp))
                {
                    var tell = Telegraph(boss.ActionPattern, boss.Attack.Parryable);
                    bool warning = tell != Cue.StoneMotion;
                    Play(tell, core, warning ? .85f : .62f, warning ? EncounterAudio.WarningPriority : 37,
                        .94f + .06f * (boss.Step % 3));
                }
                if (state == BossState.PhaseTransition && MonolithMarkers.AcceptEvent(boss.StartedTick, elapsed, CueTolerance, ref phaseStamp))
                {
                    output.StopEffects();
                    StopBeam();
                    Play(Cue.CoreCharge, core, .79f, EncounterAudio.WarningPriority, .83f);
                }
                if (fighting && boss.Health < health && tick >= nextHit && state is not (BossState.Staggered or BossState.PhaseTransition))
                {
                    Play(Cue.BossHit, core, .48f, 86, boss.StoneArmorIntegrity > 0 ? .82f : 1);
                    nextHit = tick + CombatRules.Ticks(.19f, delta);
                }
            }
            fighting = combat;
            health = boss.Health;
            UpdateBeam(BeamIsActive(combat, state, boss.ActionPattern), core);
        }

        internal static bool BeamIsActive(bool combat, BossState state, BossPattern action) =>
            combat && state == BossState.Attacking && action == BossPattern.CoreBeam;

        internal static Cue Telegraph(BossPattern action, bool parryable) => action switch
        {
            BossPattern.Punch or BossPattern.GraniteLine when parryable => Cue.ParryTell,
            BossPattern.CoreBeam or BossPattern.LivingFragments => Cue.CoreCharge,
            BossPattern.DoubleSlam or BossPattern.Stomp or BossPattern.SectorStomp or BossPattern.MonolithThrow or
                BossPattern.MonolithColumns or BossPattern.EarthFracture => Cue.HeavyTell,
            _ => Cue.StoneMotion
        };

        internal AudioClip Clip(Cue cue) => cue switch
        {
            Cue.StoneStep => stoneStep, Cue.StoneMotion => stoneMotion, Cue.ParryTell => parryTell, Cue.HeavyTell => heavyTell,
            Cue.StoneSweep => stoneSweep, Cue.GraniteStrike => graniteStrike, Cue.GroundShock => groundShock,
            Cue.RockExtract => rockExtract, Cue.RockRelease => rockRelease, Cue.BoulderLanding => boulderLanding,
            Cue.StoneShatter => stoneShatter, Cue.PillarRise => pillarRise, Cue.EarthFracture => earthFracture,
            Cue.CoreCharge => coreCharge, Cue.CorePulse => corePulse, Cue.StoneBind => stoneBind,
            Cue.PhaseFracture => phaseFracture, Cue.StoneCollapse => stoneCollapse, Cue.Awakening => awakening,
            Cue.FragmentStep => fragmentStep, Cue.BossHit => bossHit, _ => null
        };

        internal void Play(Cue cue, Vector3 point, float gain, int priority, float pitch = 1)
        {
            if (canPlay) output.Play(Clip(cue), point, gain, priority, pitch);
        }

        internal void Queue(Cluster cluster, Cue cue, Vector3 point, float gain, float pitch = 1)
        {
            if (!canPlay || lastTick < nextCluster[(int)cluster]) return;
            float distance = (point - listener).sqrMagnitude;
            ref var candidate = ref candidates[(int)cluster];
            if (distance > 42 * 42 || candidate.Gain > 0 && distance >= candidate.Distance) return;
            candidate = new Candidate { Cue = cue, Point = point, Distance = distance, Gain = gain, Pitch = pitch };
        }

        internal void Flush()
        {
            // Keep the closest cue in a cluster when several volumes start on the same render frame.
            for (int i = 0; i < candidates.Length; i++)
            {
                var candidate = candidates[i];
                if (candidate.Gain <= 0) continue;
                candidates[i] = default;
                var cluster = (Cluster)i;
                int priority = cluster == Cluster.ColumnWarning ? EncounterAudio.WarningPriority :
                    cluster is Cluster.FragmentStep or Cluster.Debris or Cluster.BeamContact ? 106 : 51;
                Play(candidate.Cue, candidate.Point, candidate.Gain, priority, candidate.Pitch);
                nextCluster[i] = lastTick + CombatRules.Ticks(ClusterInterval(cluster), delta);
            }
        }

        internal static float ClusterInterval(Cluster cluster) => cluster switch
        {
            Cluster.ColumnWarning => .42f,
            Cluster.ColumnRise or Cluster.Granite => .21f,
            Cluster.BeamContact or Cluster.Debris => .32f,
            Cluster.FragmentStep => .16f,
            _ => .24f
        };

        internal void Pulse(Vector3 point)
        {
            if (!canPlay || lastTick < nextPulse) return;
            Play(Cue.CorePulse, point, .24f, 131, .84f);
            nextPulse = lastTick + CombatRules.Ticks(2.4f, delta);
        }

        internal bool PlayHunterContact(DamageOutcome outcome, Vector3 point)
        {
            if (output == null || !output.Ready) return false;
            return outcome switch
            {
                DamageOutcome.Parried => output.Play(parryImpact, point, .96f, 26),
                DamageOutcome.Blocked => output.Play(shieldImpact, point, .73f, 32, .92f),
                DamageOutcome.GuardBroken => output.Play(shieldImpact, point, .90f, 30, .76f),
                DamageOutcome.Hit => output.Play(graniteStrike, point, .47f, 59, 1.12f),
                _ => false
            };
        }

        private void UpdateBeam(bool active, Vector3 core)
        {
            if (beamVoice == null)
            {
                if (!active || coreBeam == null) return;
                beamVoice = output.CreateEffectLoop(coreBeam);
            }
            beamGain = Mathf.MoveTowards(beamGain, active ? .44f : 0, Time.unscaledDeltaTime * (active ? 5 : 4));
            beamVoice.transform.position = core;
            beamVoice.volume = beamGain * EncounterAudio.SessionGain(false);
            if (active && !beamVoice.isPlaying) beamVoice.Play();
            else if (beamGain <= 0 && beamVoice.isPlaying) beamVoice.Stop();
        }

        private void StopBeam()
        {
            beamGain = 0;
            if (beamVoice != null) beamVoice.Stop();
        }

        internal void Deactivate()
        {
            canPlay = false;
            StopBeam();
        }

        private void OnDisable()
        {
            Deactivate();
            attempt = -1;
        }
    }
}

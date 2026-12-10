using Fusion;
using UnityEngine;
using UnityEngine.Rendering;
using CryptCue = ContractSlayers.CryptAudio.Cue;

namespace ContractSlayers
{
    public sealed partial class CryptMarkers
    {
        private const float StepDissolve = .24f;
        private const float StepReturn = .23f;
        private readonly HazardView[] hazards = new HazardView[CryptCombat.HazardCapacity];
        private readonly Layer[] laneWarnings = new Layer[CryptCombat.LaneCount];
        private HandView[] handViews;
        private readonly Layer[] strips = new Layer[2];
        private readonly Layer[] stripWarnings = new Layer[2];
        private Layer attackWarning, specialWarning;
        private Layer weaponCharge, chargeSpirits, groundCharge, recovery;
        private int releaseStamp, feintStamp, chargeBeat, staggerStamp, weakenStamp, departureStamp, arrivalStamp;
        private int tellStamp, fissureStamp;
        private float returnedAt = float.NegativeInfinity;
        private float echoContact, echoRecovery;
        private NetworkBehaviour.ArrayReader<CryptHazard>? hazardReader;
        private static readonly int WarningFootprint = Shader.PropertyToID("_Footprint");
        private static readonly int WarningCue = Shader.PropertyToID("_Cue");
        private static readonly int WarningColor = Shader.PropertyToID("_CueColor");
        private static readonly int WarningMotion = Shader.PropertyToID("_Motion");

        private enum Sigil { Crescent, Thrust, Descent, Sentence, Hands, Soul, Wave, Echo, Arrival, Ritual }

        private sealed class HazardView
        {
            internal GameObject Echo, Soul;
            internal BodyLook EchoLook;
            internal Transform EchoRig;
            internal CryptPropVisual SoulPose;
            internal TrailRenderer Trail;
            internal Layer Body, Eyes, Warning;
            internal int StartStamp, WarningStamp, ReleaseStamp, ExitStamp, Release, End;
            internal CryptHazardKind Kind;
            internal Vector3 Position, Direction, WaveHead;
        }

        private sealed class HandView
        {
            internal GameObject Model;
            internal BodyLook Look;
            internal CryptPropVisual Pose;
            internal Layer Ground, Body, Warning;
            internal int Frame, WarningStamp, ReleaseStamp;
        }

        private void WarmAttacks()
        {
            echoContact = MonolithVisuals.EventTime(rig.echoSwipe, CryptAnimations.ContactEvent, .47f);
            echoRecovery = MonolithVisuals.EventTime(rig.echoSwipe, CryptAnimations.RecoveryEvent, .70f);
            attackWarning = NewLayer("Crypt attack warning", rig.warning);
            specialWarning = NewLayer("Crypt arrival warning", rig.warning);
            for (int i = 0; i < laneWarnings.Length; i++) laneWarnings[i] = NewLayer("Crypt lane warning", rig.warning);
            float handWindow = boss.Crypt.HandWarning + boss.Crypt.Hands.Timing.Active + CryptCombat.HandTail;
            handViews = new HandView[Mathf.Min(CryptCombat.HandCapacity, Mathf.CeilToInt(handWindow / CryptCombat.CastHandInterval) + 3)];
            for (int i = 0; i < strips.Length; i++)
            {
                strips[i] = NewLayer("Execution fissures");
                stripWarnings[i] = NewLayer("Execution lane warning", rig.warning);
            }
            weaponCharge = NewLayer("Energized axe");
            chargeSpirits = NewLayer("Drawn souls");
            groundCharge = NewLayer("Opening portal");
            recovery = NewLayer("Recovering energy");
            for (int i = 0; i < hazards.Length; i++)
            {
                var skull = Make(soul, "Condemned soul");
                hazards[i] = new HazardView
                {
                    Soul = skull,
                    SoulPose = skull.GetComponentInChildren<CryptPropVisual>(true),
                    Body = NewLayer("Crypt hazard energy"),
                    Eyes = NewLayer("Soul eye glow"),
                    Warning = NewLayer("Crypt hazard warning", rig.warning), Trail = NewTrail("Soul wake")
                };
            }
        }

        private void ResetAttackStamps()
        {
            releaseStamp = feintStamp = chargeBeat = staggerStamp = weakenStamp = departureStamp = arrivalStamp = 0;
            tellStamp = fissureStamp = 0;
            foreach (var view in hazards) view.StartStamp = view.WarningStamp = view.ReleaseStamp = view.ExitStamp = 0;
            foreach (var view in handViews) if (view != null) view.ReleaseStamp = view.WarningStamp = 0;
        }

        private void ClearAttacks()
        {
            ClearHazards();
            ClearHands();
            returnedAt = float.NegativeInfinity;
        }

        private void ClearHazards()
        {
            foreach (var view in hazards)
            {
                HideHazard(view);
                ClearTrail(view.Trail);
                view.Kind = CryptHazardKind.None;
            }
        }

        private static void HideHazard(HazardView view)
        {
            view.Warning.Renderer.enabled = false;
            view.Echo?.SetActive(false);
            view.Soul.SetActive(false);
            view.Trail.emitting = false;
            view.EchoLook?.Restore();
        }

        private LineRenderer NewTether()
        {
            var line = Node("Necromantic energy tether").AddComponent<LineRenderer>();
            line.sharedMaterial = rig.ribbon;
            line.useWorldSpace = true;
            line.alignment = LineAlignment.View;
            line.positionCount = 9;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            return line;
        }

        private void DrawAttacks(BossState state)
        {
            DrawStep();
            DrawStrips();
            DrawStrike(state);
            if (state == BossState.PhaseTransition) { ClearHazards(); ClearHands(); return; }
            DrawHandBatch();
            if (!boss.HasStateAuthority && boss.TryGetSnapshotsBuffers(out var from, out var to, out float alpha))
            {
                hazardReader ??= boss.GetArrayReader<CryptHazard>(nameof(BossController.CryptHazards));
                var past = hazardReader.Value.Read(from);
                var next = hazardReader.Value.Read(to);
                for (int i = 0; i < hazards.Length; i++) DrawHazard(hazards[i], InterpolateHazard(past[i], next[i], alpha));
            }
            else
                for (int i = 0; i < hazards.Length; i++) DrawHazard(hazards[i], boss.CryptHazards[i]);
        }

        internal static CryptHazard InterpolateHazard(CryptHazard past, CryptHazard next, float alpha)
        {
            if (alpha >= 1) return next;
            if (past.Kind == CryptHazardKind.Soul && next.Kind == past.Kind && past.ReleaseTick == next.ReleaseTick)
            {
                past.Position = Vector3.Lerp(past.Position, next.Position, alpha);
                past.Direction = Vector3.Slerp(past.Direction, next.Direction, alpha);
            }
            return past;
        }

        private void DrawStep()
        {
            if (boss.CryptVanished)
            {
                float age = Age(boss.StartedTick);
                if (AcceptCue(boss.StartedTick, age, .55f, ref departureStamp))
                {
                    if (age <= .23f)
                    {
                        sound?.Play(CryptCue.StepVanish, chest.position, .79f);
                        sound?.Play(CryptCue.EchoTell, boss.CryptDestination, .66f, EncounterAudio.WarningPriority, .87f);
                    }
                    Portal(Ground, 1.35f, 1.05f, Violet);
                    Mist(Ground + Vector3.up * .65f, 9, .66f, 1.15f);
                    Mist(boss.CryptDestination + Vector3.up * .32f, 8, .57f, .55f);
                    Spirits(Ground + Vector3.up * 1.25f, 14, .85f, 2.4f, Lilac);
                    ClearTrail(blade);
                    ClearTrail(heel);
                }
                float fade = Mathf.InverseLerp(StepDissolve, 0, age);
                Dissolve(bossLook, Ground.y, 2.95f, .88f * fade, fade, Lilac, true);
                var point = boss.CryptDestination;
                Sector(specialWarning, point, boss.CryptFacing, .88f, 360, Sigil.Arrival, Arrival,
                    Mathf.Clamp01(age / boss.CryptStepArrival), false);
                Paint(groundCharge, rig.seal, point + Vector3.up * .063f,
                    Quaternion.Euler(0, clock * -66, 0), new Vector3(.81f, 1, .81f), Surface.Seal, Soul, .92f);
                return;
            }

            if (boss.Pattern == BossPattern.CryptStep && boss.InSequence &&
                (Ground - boss.CryptDestination).sqrMagnitude < .65f)
            {
                int landing = boss.StartedTick + Ticks(boss.CryptStepArrival);
                if (AcceptCue(landing, Age(landing), .45f, ref arrivalStamp))
                {
                    returnedAt = clock;
                    if (Age(landing) <= .23f) sound?.Play(CryptCue.StepArrival, Ground, .87f, 33);
                    Portal(Ground, 1.52f, .66f, Soul);
                    Sparks(Ground + Vector3.up * .82f, Soul, 14);
                    Mist(Ground + Vector3.up * .21f, 6, .70f, .86f);
                }
            }
            float restored = Mathf.Clamp01((clock - returnedAt) / StepReturn);
            if (boss.Pattern == BossPattern.CryptStep && boss.InSequence && restored < 1)
                Dissolve(bossLook, Ground.y, 2.95f, .45f + restored * .55f, restored, Soul, true);
            else bossLook.Restore();
        }

        private void DrawStrike(BossState state)
        {
            var pattern = boss.Pattern;
            var action = boss.ActionPattern;
            var attack = boss.Attack;
            bool winding = state == BossState.Preparation;
            bool striking = state == BossState.Attacking;
            bool heavy = action == BossPattern.Overhead;
            bool sentence = pattern == BossPattern.CryptSentence;
            float age = Age(boss.StartedTick);
            float windup = Mathf.Clamp01(age / Mathf.Max(.05f, Ticks(boss.AttackTiming.Windup) * delta));
            bool feint = pattern == BossPattern.CryptFeint && boss.Step == 0 && winding &&
                age >= boss.CryptFeintBeat && age < boss.CryptFeintBeat + .22f;
            bool melee = !boss.CryptCasting && !boss.CryptVanished;
            if ((winding || striking) && melee && !feint)
            {
                var color = striking ? Danger : attack.Parryable ? Arrival : Color.Lerp(Danger, Ivory, .24f);
                if (sentence) DrawLaneWarnings(0, CryptCombat.SentenceWidth * .5f, Sigil.Sentence, color, windup, striking);
                else
                {
                    var sigil = heavy ? Sigil.Descent : action == BossPattern.Thrust ? Sigil.Thrust : Sigil.Crescent;
                    Sector(attackWarning, Ground, transform.forward, attack.Range, attack.Arc, sigil, color, windup, striking);
                }
            }
            if (winding && !boss.CryptVanished)
            {
                if (pattern != BossPattern.CryptStep && AcceptCue(boss.StartedTick, age, .22f, ref tellStamp))
                {
                    sound?.Telegraph(pattern, action, attack.Parryable, boss.CryptCasting ? castingPalm.position : axe.position);
                    if (boss.CryptCasting)
                        AddBurst(rig.seal, castingPalm.position, SurfaceFacing(castingPalm),
                            Vector3.one * .26f, Vector3.one * .56f, Surface.Seal, Lilac, .74f, .30f);
                }
                if (pattern == BossPattern.CryptCircle) DrawRitualWarnings(windup);
                if (pattern == BossPattern.CryptLegion)
                {
                    Vector3 destination = boss.CryptDestination;
                    var size = new Vector3(3.2f, 1, 3.2f);
                    Paint(groundCharge, rig.seal, destination + Vector3.up * .061f, Quaternion.Euler(0, -clock * 32, 0),
                        size, Surface.Seal, Lilac, .45f + .45f * windup);
                }
                if (melee) DrawCharge(action, windup, sentence, feint);
                else if (boss.CryptCasting)
                    Paint(chargeSpirits, rig.wisp, castingPalm.position, Facing * Quaternion.Euler(-90, 0, 0),
                        Vector3.one * Mathf.Lerp(.20f, .47f, windup), Surface.Veil, Lilac, windup * .82f);
            }

            int release = boss.StartedTick + Ticks(boss.AttackTiming.Windup);
            float impactAge = Age(release);
            if (pattern == BossPattern.CryptWave && boss.InSequence && impactAge < CryptCombat.WaveLaunchDelay)
                DrawLaneWarnings(attack.Range, boss.Crypt.Wave.Range, Sigil.Wave, Danger, windup, false);
            if ((striking || state == BossState.Recovery) &&
                AcceptCue(release, impactAge, .28f, ref releaseStamp))
                PlayStrike(pattern, action, attack);

            if (striking || state == BossState.Recovery)
            {
                if (sentence) DrawSentenceGround(impactAge);
                else if (heavy)
                    DrawFissureGrowth(Ground + transform.forward * Mathf.Max(.8f, attack.Range * .72f), Facing, 1.05f,
                        impactAge, .86f, release);
            }

            if (state == BossState.Recovery && melee && (heavy || action == BossPattern.Sweep))
            {
                float remaining = 1 - Mathf.Clamp01(Age(release) / Mathf.Max(.2f, boss.RecoverySeconds));
                Paint(recovery, rig.veil, Ground, Quaternion.Euler(0, clock * -54, 0),
                    new Vector3(.80f, 1.4f, .80f), Surface.Veil, Lilac, remaining * .27f);
            }

            bool interrupted = state == BossState.Staggered && sentence && boss.CryptWeakened;
            if (state == BossState.Staggered && AcceptCue(boss.StartedTick, age, .48f, ref staggerStamp))
            {
                if (age <= .25f) sound?.Stagger(interrupted ? axe.position : chest.position, interrupted);
                Portal(Ground, interrupted ? 2.65f : 1.50f, .72f, Soul);
                Sparks(interrupted ? axe.position : chest.position, Soul, interrupted ? 22 : 12, 4.8f);
                if (interrupted) Spirits(axe.position, 15, .54f, 2.1f, Lilac);
            }
            if (boss.CryptWeakened)
            {
                float pulse = .77f + Mathf.Sin(clock * 8) * .20f;
                Paint(recovery, rig.veil, Ground, Quaternion.Euler(0, clock * 48, 0),
                    new Vector3(1.05f, 2.0f, 1.05f), Surface.Veil, Soul, pulse * .48f);
                if (!interrupted && AcceptCue(boss.CryptFocusBreakTick, Age(boss.CryptFocusBreakTick), .48f, ref weakenStamp))
                    Spirits(chest.position, 12, .7f, 1.4f, Soul);
            }

            bool trails = melee && striking;
            DriveTrail(blade, trails, axeEdge.position, Lilac, sentence ? .40f : .25f);
            DriveTrail(heel, trails && !UiFeedback.ReducedMotion, axeHeel.position, Violet * 2.1f, .13f);
        }

        private void DrawLaneWarnings(float meleeReach, float halfWidth, Sigil sigil, Color color, float progress, bool active)
        {
            for (int i = 0; i < laneWarnings.Length; i++)
            {
                float length = boss.CryptLaneLength(i);
                float start = 0;
                if (sigil == Sigil.Wave)
                {
                    var launch = boss.Crypt.WaveStart(meleeReach, length);
                    if (length - launch - halfWidth <= .05f) continue;
                    start = Mathf.Max(0, launch - halfWidth);
                }
                float halfLength = (length - start) * .5f;
                if (halfLength <= .025f) continue;
                var rotation = CryptCombat.LaneRotation(Facing, i);
                Rectangle(laneWarnings[i], Ground + rotation * Vector3.forward * (start + halfLength), rotation,
                    new Vector2(halfWidth, halfLength), sigil, color, progress, active);
            }
        }

        private void DrawCharge(BossPattern action, float weight, bool sentence, bool feint)
        {
            float envelope = feint ? .13f : .19f + weight * weight * .67f;
            var point = axe.position;
            var tipFacing = SurfaceFacing(axe);
            var tint = action == BossPattern.Thrust ? Soul : Lilac;
            if (sentence)
            {
                float swell = .34f + .52f * weight;
                Paint(weaponCharge, rig.veil, point - Vector3.up * .31f, tipFacing * Quaternion.Euler(0, clock * 115, 0),
                    new Vector3(swell, swell * 1.45f, swell), Surface.Veil, tint, envelope);
                Paint(chargeSpirits, rig.wisp, point + Vector3.up * .22f, Quaternion.Euler(0, -clock * 120, 0),
                    Vector3.one * (.48f + weight * .92f), Surface.Veil, Soul, envelope);
                if (tick >= chargeBeat)
                {
                    chargeBeat = tick + Ticks(.18f);
                    Sparks(point, Color.Lerp(Violet, Lilac, weight), 3 + Mathf.RoundToInt(weight * 6), 1.45f);
                }
                SetAccent(point, Lilac, weight * 1.6f, 2.7f);
                return;
            }
            if (action == BossPattern.Thrust)
                Paint(weaponCharge, rig.lance, point, Facing, new Vector3(.18f, .44f, .72f),
                    Surface.Ribbon, tint, envelope);
            else
                Paint(weaponCharge, rig.veil, point - Vector3.up * .26f, tipFacing * Quaternion.Euler(0, clock * 60, 0),
                    new Vector3(.35f, .72f, .35f) * (1 + weight * .32f), Surface.Veil, tint, envelope);
            if (feint && AcceptCue(boss.StartedTick, Age(boss.StartedTick), boss.CryptFeintBeat + .24f, ref feintStamp))
            {
                sound?.Play(CryptCue.ArmorDrag, point, .56f, 57, 1.14f);
                Sparks(point, Violet, 5, 1.1f);
            }
        }

        private void PlayStrike(BossPattern pattern, BossPattern action, AttackDefinition attack)
        {
            if (boss.CryptCasting)
            {
                Sparks(castingPalm.position, Lilac, 8, 1.65f);
                Spirits(castingPalm.position, 5, .42f, 1.15f, Soul);
                if (pattern == BossPattern.CryptLegion)
                {
                    Portal(boss.CryptDestination, 3.2f, .94f, Lilac);
                    Spirits(boss.CryptDestination + Vector3.up * .32f, 12, 1.25f, 1.5f, Soul);
                }
                else
                {
                    sound?.Play(CryptCue.WaveRelease, castingPalm.position, .50f, 53,
                        pattern == BossPattern.CryptHands ? .76f : 1.08f);
                    AddBurst(rig.wisp, castingPalm.position, SurfaceFacing(castingPalm),
                        Vector3.one * .18f, Vector3.one * .63f, Surface.Veil, Soul, .84f, .36f);
                }
                return;
            }
            if (boss.CryptVanished) return;
            Vector3 front = transform.forward;
            bool sentence = pattern == BossPattern.CryptSentence;
            Sparks(axeEdge.position, Lilac, sentence ? 12 : 6, sentence ? 3.3f : 1.9f, front);
            if (sentence)
            {
                sound?.Play(CryptCue.SentenceRelease, axeEdge.position, .98f, 28);
                for (int i = 0; i < laneWarnings.Length; i++)
                {
                    float range = boss.CryptLaneLength(i);
                    if (range <= .05f) continue;
                    var size = new Vector3(CryptCombat.SentenceWidth, .65f, range);
                    var rotation = CryptCombat.LaneRotation(Facing, i);
                    var outward = rotation * Vector3.forward;
                    var center = Ground + outward * (range * .5f);
                    AddBurst(rig.lance, center + Vector3.up * .26f, rotation, size * .62f, size,
                        Surface.Ribbon, Lilac, .95f, .46f);
                    GroundImpact(center + outward * (range * .28f), CryptCombat.SentenceWidth * .5f, 4, false);
                }
                Portal(Ground, 1.3f, .78f, Lilac);
                Spirits(axe.position, 17, .65f, 2.1f, Soul);
                return;
            }
            switch (action)
            {
                case BossPattern.Thrust:
                    sound?.Play(CryptCue.AxeThrust, axeEdge.position, .84f, 39, pattern == BossPattern.CryptStep ? 1.1f : 1);
                    var from = new Vector3(.42f, 1, attack.Range * .68f);
                    AddBurst(rig.lance, Ground + Vector3.up * .83f, Facing, from,
                        new Vector3(.62f, 1.32f, attack.Range), Surface.Ribbon, Soul, .95f, .37f, front * .35f);
                    Sparks(axe.position, Soul, 9, 2.6f, front * 2.2f);
                    break;
                case BossPattern.Overhead:
                    var edge = new Vector3(.45f, .52f, attack.Range);
                    var contact = Ground + front * Mathf.Max(.8f, attack.Range * .72f);
                    sound?.Play(CryptCue.AxeImpact, contact, .94f, 34, pattern == BossPattern.CryptFeint ? .89f : 1);
                    AddBurst(rig.lance, Ground + front * .27f + Vector3.up * .28f, Facing, edge * .61f, edge,
                        Surface.Ribbon, Lilac, .86f, .40f);
                    GroundImpact(contact, 1.65f, 16, true);
                    break;
                default:
                    sound?.Play(CryptCue.AxeCut, axeEdge.position, .86f, 43, action == BossPattern.Sweep ? .9f : 1.05f);
                    Slash(Ground, Facing, attack.Range, action == BossPattern.Sweep ? .67f : .96f, Lilac, .49f);
                    Sparks(axe.position, Lilac, 10, 2.7f);
                    break;
            }
        }

        private void Slash(Vector3 ground, Quaternion rotation, float reach, float height, Color color, float duration)
        {
            var size = new Vector3(reach, 1.8f, reach);
            AddBurst(rig.crescent, ground + Vector3.up * height, rotation, size * .71f, size, Surface.Ribbon,
                color, .94f, duration, rotation * Vector3.forward * .22f);
        }

        private void GroundImpact(Vector3 at, float radius, int chips, bool wave)
        {
            var scale = new Vector3(radius, 1, radius);
            AddBurst(rig.fracture, at + Vector3.up * .064f, Facing, scale * .64f, scale,
                Surface.Fissure, Lilac, .95f, 1.04f);
            if (wave)
                AddBurst(rig.seal, at + Vector3.up * .083f, Facing, scale * .32f, scale * 1.30f,
                    Surface.Seal, Soul, .78f, .50f);
            Mist(at + Vector3.up * .15f, 7, radius * .48f, 1.02f);
            Shards(at + Vector3.up * .04f, chips);
        }

        private void DrawStrips()
        {
            if (!boss.AshPresent) return;
            bool active = boss.AshVisuallyActive;
            float progress = Mathf.Clamp01(Age(boss.AshStartedTick) / Mathf.Max(.05f, boss.AshWarningSeconds));
            int impact = boss.AshStartedTick + Ticks(boss.AshWarningSeconds);
            float activeAge = Age(impact);
            bool playFissure = active && AcceptCue(impact, activeAge, .22f, ref fissureStamp);
            for (int i = 0; i < stripWarnings.Length; i++)
            {
                var halfSize = boss.AshStripSize(i) * .5f;
                if (halfSize.y <= .025f) continue;
                Vector3 center = boss.AshStripCenter(i);
                var rotation = boss.AshRotation;
                if (playFissure && sound != null)
                {
                    var along = rotation * Vector3.forward;
                    float offset = Mathf.Clamp(Vector3.Dot(sound.Listener - center, along), -halfSize.y, halfSize.y);
                    sound.Queue(CryptCue.Fissure, center + along * offset, .65f, 47);
                }
                Rectangle(stripWarnings[i], center, rotation, halfSize, Sigil.Descent,
                    active ? Danger : Color.Lerp(Danger, Ivory, .33f), progress, active);
                Paint(strips[i], rig.fracture, center + Vector3.up * .071f, rotation,
                    new Vector3(halfSize.x * .96f, 1, halfSize.y * .96f), Surface.Fissure, active ? Lilac : Danger,
                    active ? .96f : .56f, active ? .02f : .23f);
                DrawFissureLine(center, rotation, halfSize, activeAge, boss.Definition.AshDuration, boss.AshStartedTick + i * 79);
            }
        }

        private void DrawHazard(HazardView view, CryptHazard hazard)
        {
            if (hazard.Kind == CryptHazardKind.None || tick >= hazard.EndTick)
            {
                if (view.Kind != CryptHazardKind.None) EndHazard(view);
                return;
            }
            if (view.Kind != hazard.Kind || view.Release != hazard.ReleaseTick)
            {
                if (view.Kind != CryptHazardKind.None) EndHazard(view);
                view.Kind = hazard.Kind;
                view.Release = hazard.ReleaseTick;
                ClearTrail(view.Trail);
            }
            view.Position = hazard.Position;
            view.Direction = hazard.Direction;
            view.End = hazard.EndTick;
            float age = Age(hazard.ReleaseTick);
            var rotation = Quaternion.LookRotation(hazard.Direction);
            bool release = AcceptCue(hazard.ReleaseTick, age, .34f, ref view.ReleaseStamp);
            switch (hazard.Kind)
            {
                case CryptHazardKind.Echo:
                case CryptHazardKind.ReplayEcho: DrawEcho(view, rotation, age, release); break;
                case CryptHazardKind.Soul: DrawSoul(view, rotation, age, release); break;
                case CryptHazardKind.Wave: DrawWave(view, rotation, age, release); break;
            }
        }

        private void DrawEcho(HazardView view, Quaternion rotation, float age, bool release)
        {
            Vector3 ground = view.Position;
            bool replay = view.Kind == CryptHazardKind.ReplayEcho;
            float warn = replay ? CryptCombat.ReplayEchoWarning : boss.Crypt.EchoWarning;
            float active = boss.Crypt.Echo.Timing.Active;
            float tail = boss.Crypt.Echo.Timing.Recovery;
            float emergenceAge = age + warn + (replay ? .5f : 0);
            float appear = Mathf.InverseLerp(0, replay ? .68f : .12f, emergenceAge);
            float dissolve = 1 - Mathf.InverseLerp(active * .9f, active + tail, age);
            if (appear > 0)
            {
                if (view.Echo == null)
                {
                    view.Echo = Make(echo, "Spectral echo");
                    view.EchoRig = view.Echo.transform.GetChild(0);
                    view.EchoLook = new BodyLook(view.Echo.GetComponentsInChildren<Renderer>(true), rig.apparition);
                }
                SetModel(view.Echo, ground, rotation);
                if (age < -warn)
                    rig.echoIdle.SampleAnimation(view.EchoRig.gameObject, Mathf.Repeat(clock * .42f, rig.echoIdle.length));
                else
                {
                    float pose = age < 0 ? Mathf.Lerp(.07f, echoContact, Mathf.InverseLerp(-warn, 0, age)) :
                        age < active ? Mathf.Lerp(echoContact, echoRecovery, Mathf.InverseLerp(0, active, age)) :
                        Mathf.Lerp(echoRecovery, 1, Mathf.InverseLerp(active, active + tail, age));
                    rig.echoSwipe.SampleAnimation(view.EchoRig.gameObject, pose * rig.echoSwipe.length);
                }
                Dissolve(view.EchoLook, ground.y, 2.9f, .66f, appear * dissolve, Soul, true);
                if (AcceptCue(view.Release, emergenceAge, replay ? .52f : .22f, ref view.StartStamp))
                {
                    Portal(ground, 1.29f, .84f, Soul);
                    Spirits(ground + Vector3.up * .48f, 7, .66f, 1.65f, Soul);
                }
            }
            if (age >= -warn && age < active)
            {
                Sector(view.Warning, ground, view.Direction, boss.Crypt.Echo.Range, boss.Crypt.Echo.Arc,
                    Sigil.Echo, age < 0 ? Color.Lerp(Danger, Ivory, .41f) : Danger,
                    Mathf.InverseLerp(-warn, 0, age), age >= 0);
                if (age < 0 && AcceptCue(view.Release, age + warn, .17f, ref view.WarningStamp))
                    sound?.Queue(CryptCue.EchoTell, ground + Vector3.up, .81f, EncounterAudio.WarningPriority, 1.09f);
            }
            if (release)
            {
                sound?.Queue(CryptCue.EchoCut, ground + Vector3.up, .78f, 43);
                Slash(ground, rotation, boss.Crypt.Echo.Range, .94f, Soul, .53f);
                Spirits(ground + Vector3.up * .81f, 9, .92f, 1.4f, Soul);
            }
        }

        private void DrawSoul(HazardView view, Quaternion rotation, float age, bool release)
        {
            if (age < -boss.CryptSoulWarning) return;
            float size = Mathf.Lerp(.38f, 1, Mathf.InverseLerp(-.80f, 0, age));
            var point = view.Position + Vector3.up * (.92f + Mathf.Sin(clock * 10 + view.Release) * .075f);
            SetModel(view.Soul, point, rotation * Quaternion.Euler(8 * Mathf.Sin(clock * 8), 0, 0));
            view.Soul.transform.localScale = Vector3.one * size;
            if (age < 0) view.SoulPose?.Pose(Mathf.InverseLerp(-.60f, 0, age) * .1f);
            else view.SoulPose?.Loop(age, .1f);
            Paint(view.Body, rig.wisp, point - view.Direction * .34f, rotation * Quaternion.Euler(-90, 0, clock * 170),
                new Vector3(.69f, .88f, .69f) * size, Surface.Veil, Soul, .92f);
            Paint(view.Eyes, rig.eyes, point + rotation * new Vector3(0, .065f, .235f) * size,
                rotation, Vector3.one * (.43f * size), Surface.Eye, Soul * 1.35f, .94f);
            Sector(view.Warning, view.Position, view.Direction, boss.Crypt.Soul.Range, 360, Sigil.Soul,
                age < 0 ? Arrival : Danger, Mathf.InverseLerp(-boss.CryptSoulWarning, 0, age), age >= 0);
            var trailPoint = point - .26f * view.Direction + transform.right * (.06f * Mathf.Sin(clock * 18));
            DriveTrail(view.Trail, age >= 0, trailPoint, Soul, .34f);
            if (AcceptCue(view.Release, age + .56f, .36f, ref view.StartStamp))
            {
                sound?.Queue(CryptCue.SoulWail, point, .49f, 67, 1.08f, 18);
                Spirits(point, 9, .47f, 1.4f, Soul);
            }
            if (age >= 0) sound?.FollowSoul(point);
            if (release)
            {
                Sparks(point, Lilac, 8, 2.2f, view.Direction * 1.9f);
                Mist(point, 3, .32f, .75f);
            }
        }

        private void DrawHandBatch()
        {
            int warning = Ticks(boss.CryptHandWarning);
            int visible = Ticks(boss.Crypt.Hands.Timing.Active) + Ticks(CryptCombat.HandTail);
            for (int i = 0; i < boss.CryptHandCount; i++)
            {
                int releaseTick = boss.CryptHandRelease(i);
                if (tick < releaseTick - warning) break;
                if (tick >= releaseTick + visible) continue;
                int slot = i % handViews.Length;
                var view = handViews[slot] ??= NewHandView(slot);
                view.Frame = frame;
                float age = Age(releaseTick);
                var point = boss.CryptHandCenter(i);
                int warningTick = releaseTick - warning;
                if (age < 0 && AcceptCue(warningTick, Age(warningTick), .17f, ref view.WarningStamp))
                    sound?.Queue(CryptCue.HandsTell, point, .60f, EncounterAudio.WarningPriority, 1, 10);
                var rotation = Quaternion.Euler(0, i * 137.5f, 0);
                DrawHands(view, point, rotation, age, AcceptCue(releaseTick, age, .22f, ref view.ReleaseStamp));
            }
            foreach (var view in handViews)
                if (view != null && view.Frame != frame) HideHand(view);
        }

        private HandView NewHandView(int slot)
        {
            var model = Make(hands[slot % hands.Length], "Grasping hand");
            model.transform.localScale *= CryptCombat.HandScale;
            return new HandView
            {
                Model = model, Pose = model.GetComponentInChildren<CryptPropVisual>(true),
                Look = new BodyLook(model.GetComponentsInChildren<Renderer>(true), rig.apparition),
                Ground = NewLayer("Crypt hand ground"), Body = NewLayer("Crypt hand energy"),
                Warning = NewLayer("Crypt hand warning", rig.warning)
            };
        }

        private static void HideHand(HandView view)
        {
            if (!view.Model.activeSelf) return;
            view.Model.SetActive(false);
            view.Look.Restore();
        }

        private void ClearHands()
        {
            foreach (var view in handViews) if (view != null) HideHand(view);
        }

        private void DrawHands(HandView view, Vector3 point, Quaternion rotation, float age, bool release)
        {
            float radius = boss.Crypt.HandRadius;
            float rise = Mathf.InverseLerp(0, .14f, age);
            float active = boss.Crypt.Hands.Timing.Active;
            float end = 1 - Mathf.InverseLerp(active, active + CryptCombat.HandTail, age);
            if (age < active)
                Sector(view.Warning, point, rotation * Vector3.forward, radius, 360, Sigil.Hands,
                    age < 0 ? Color.Lerp(Danger, Ivory, .29f) : Danger,
                    Mathf.InverseLerp(-boss.CryptHandWarning, 0, age), age >= 0);
            Paint(view.Ground, rig.fracture, point + Vector3.up * .077f, rotation, new Vector3(radius, 1, radius),
                Surface.Fissure, age < 0 ? Violet * 1.4f : Lilac, (.56f + rise * .40f) * end, .24f * (1 - rise));
            if (age >= 0)
            {
                float sway = Mathf.Sin(age * 14) * 4 * end;
                SetModel(view.Model, point - Vector3.up * ((.52f - .31f * rise + .18f * (1 - end)) * CryptCombat.HandScale),
                    rotation * Quaternion.Euler(sway, 0, -sway * .53f));
                float pose = HandPose(age, active);
                view.Pose?.Pose(pose);
                Dissolve(view.Look, point.y - .31f * CryptCombat.HandScale, 1.46f * CryptCombat.HandScale, .88f * end,
                    (.48f + .52f * rise) * end,
                    Color.Lerp(Ivory, Lilac, .48f));
                Paint(view.Body, rig.veil, point, rotation, new Vector3(radius * .65f, 1.34f, radius * .65f),
                    Surface.Veil, Lilac, end * .66f);
                DrawFissureGrowth(point + rotation * Vector3.right * (radius * .48f), rotation, .55f, age,
                    active + CryptCombat.HandTail, view.ReleaseStamp);
            }
            else HideHand(view);
            if (release)
            {
                sound?.Queue(CryptCue.HandRise, point, .72f, 59, 1, 13);
                GroundImpact(point, radius * .92f, 4, false);
            }
        }

        internal static float HandPose(float age, float active) => age < active
            ? Mathf.Lerp(0, .38f, Mathf.InverseLerp(0, active, age))
            : Mathf.Lerp(.38f, 1, Mathf.InverseLerp(active, active + CryptCombat.HandTail, age));

        private void DrawWave(HazardView view, Quaternion rotation, float age, bool release)
        {
            float radius = boss.Crypt.Wave.Range;
            var head = view.WaveHead = boss.Crypt.WavePosition(view.Position, view.Direction, age);
            Sector(view.Warning, head, view.Direction, radius, 360, Sigil.Wave,
                age < 0 ? Arrival : Danger, Mathf.InverseLerp(-CryptCombat.WaveLaunchDelay, 0, age), age >= 0);
            float life = (view.End - view.Release) * delta;
            float opacity = age < 0 ? .48f : Mathf.Lerp(.93f, .25f, Mathf.InverseLerp(life * .76f, life, age));
            Paint(view.Body, rig.crescent, head - view.Direction * radius * .44f + Vector3.up * .50f,
                rotation, new Vector3(radius * 1.34f, 2.4f, radius * 1.29f), Surface.Ribbon, Lilac, opacity);
            DrawWaveWake(view, rotation, age);
            if (release)
            {
                sound?.Queue(CryptCue.WaveRelease, head + Vector3.up * .53f, .88f, 40);
                Sparks(head + Vector3.up * .53f, Soul, 8, 2.2f, view.Direction * 2.2f);
            }
        }

        private void EndHazard(HazardView view)
        {
            if (view.ReleaseStamp == view.Release && view.ExitStamp < view.Release)
            {
                view.ExitStamp = view.Release;
                if (view.Kind == CryptHazardKind.Soul)
                {
                    var point = view.Position + Vector3.up * .92f;
                    sound?.Queue(CryptCue.SoulContact, point, .59f, 55, 1, 16);
                    Sparks(point, Soul, 11, 2.35f);
                    Spirits(point, 5, .3f, .85f, Lilac);
                    AddBurst(rig.wisp, point, Quaternion.LookRotation(view.Direction),
                        Vector3.one * .39f, Vector3.one * .92f, Surface.Veil, Soul, .91f, .36f);
                    Mist(point, 3, .35f, .56f);
                }
                else if (view.Kind is CryptHazardKind.Echo or CryptHazardKind.ReplayEcho)
                    Spirits(view.Position + Vector3.up * .78f, 10, .55f, 1.55f, Soul);
                else if (view.Kind == CryptHazardKind.Wave)
                {
                    sound?.Queue(CryptCue.Fissure, view.WaveHead, .31f, 88, 1.17f, 15);
                    Sparks(view.WaveHead + Vector3.up * .46f, Lilac, 8, 1.9f, view.Direction * 1.4f);
                }
            }
            HideHazard(view);
            view.Kind = CryptHazardKind.None;
        }

        private static void SetModel(GameObject model, Vector3 position, Quaternion rotation)
        {
            model.transform.SetPositionAndRotation(position, rotation);
            if (!model.activeSelf) model.SetActive(true);
        }

        private void Sector(Layer layer, Vector3 center, Vector3 direction, float radius, float arc,
            Sigil sigil, Color color, float progress, bool active)
        {
            if (radius <= 0 || arc <= 0) return;
            float halfAngle = arc * .5f * Mathf.Deg2Rad;
            var footprint = new Vector4(radius, radius, Mathf.Sin(halfAngle), Mathf.Cos(halfAngle));
            var rotation = direction.sqrMagnitude > .0001f ? Quaternion.LookRotation(direction) : Quaternion.identity;
            DrawWarning(layer, center, rotation, footprint, arc < 359 ? 1 : 0, sigil, color, progress, active);
        }

        private void Rectangle(Layer layer, Vector3 center, Quaternion rotation, Vector2 halfSize,
            Sigil sigil, Color color, float progress, bool active)
        {
            DrawWarning(layer, center, rotation, new Vector4(halfSize.x, halfSize.y, 0, 0),
                2, sigil, color, progress, active);
        }

        private void DrawWarning(Layer layer, Vector3 center, Quaternion rotation, Vector4 footprint, int shape,
            Sigil sigil, Color color, float progress, bool active)
        {
            Place(layer, rig.warningQuad, center + Vector3.up * .083f, rotation, new Vector3(2 * footprint.x, 1, 2 * footprint.y));
            properties.Clear();
            properties.SetVector(WarningFootprint, footprint);
            properties.SetVector(WarningCue, new Vector4(progress, active ? 1 : 0, shape, (int)sigil));
            properties.SetColor(WarningColor, color);
            properties.SetFloat(WarningMotion, UiFeedback.ReducedMotion ? 0 : 1);
            layer.Renderer.SetPropertyBlock(properties);
        }
    }
}

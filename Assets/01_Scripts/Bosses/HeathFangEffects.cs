using UnityEngine;

namespace ContractSlayers
{
    [DisallowMultipleComponent]
    public sealed partial class HeathFangEffects : MonoBehaviour
    {
        internal const float PhaseBurstFraction = .35f;

        [SerializeField] private Mesh thornGrove, rootSnare, quill, mantleQuills, rake, wake, fissure, briarVeil, eyeGlint;
        [SerializeField] private Mesh warningMesh;
        [SerializeField] private Material flowMaterial, barkMaterial, rootMaterial, warningMaterial;
        [SerializeField] private ParticleSystem dust, scree, leaves, sparks;
        [SerializeField] private TrailRenderer trailPrefab;

        private static readonly Color Jade = new Color(.10f, .71f, .33f);
        private static readonly Color Lime = new Color(.78f, 1.13f, .30f);
        private static readonly Color Ivory = new Color(1.34f, 1.14f, .72f);
        private static readonly Color Moss = new Color(.36f, .49f, .16f);
        private static readonly Color Soil = new Color(.44f, .30f, .17f, .65f);
        private static readonly Color Pale = new Color(.66f, .81f, .55f);
        private static readonly Color Gold = new Color(1.12f, .63f, .21f);

        private MeshSlot mantle, rump, mantleVeil, chargeVeil, leftEye, rightEye, opening;
        private TrailRenderer tailRibbon, leftRake, rightRake, leftWake, rightWake;
        private Transform shoulders, haunch, muzzle, eyeL, eyeR, tailTip, leftPaw, rightPaw;
        private int attempt = -1;
        private int strikeTick = int.MinValue, leapTick = int.MinValue, statusTick = int.MinValue, phaseBurstTick = int.MinValue;
        private int launchTick = int.MinValue;
        private float clock, nextStride;
        private bool wasPresent, bound, showDeath;
        private BossState lastState;
        private int ribbonTick = int.MinValue;
        private bool Reduced => UiFeedback.ReducedMotion;

        public bool IsConfigured => thornGrove && rootSnare && quill && mantleQuills && rake && wake && fissure && briarVeil &&
            eyeGlint && warningMesh && flowMaterial && barkMaterial && rootMaterial && warningMaterial && dust && scree && leaves && sparks && trailPrefab;

        private void Awake()
        {
            if (IsConfigured) Warm();
        }

        internal void Bind(Animator animator)
        {
            if (bound || animator == null) return;
            bound = true;
            var rig = animator.GetComponentsInChildren<Transform>(true);
            Transform Socket(string name) => System.Array.Find(rig, item => item.name == name) ?? animator.transform;
            shoulders = Socket("FX_Mantle");
            haunch = Socket("FX_Haunch");
            muzzle = Socket("FX_Muzzle");
            eyeL = Socket("FX_EyeL");
            eyeR = Socket("FX_EyeR");
            tailTip = Socket("FX_TailTip");
            leftPaw = Socket("FX_PawL");
            rightPaw = Socket("FX_PawR");
        }

        internal void Draw(BossController boss, BossState state, HeathFangAudio audio)
        {
            if (!HasGroundTelegraphs || !bound) return;
            if (attempt != boss.Attempt)
            {
                Clear();
                attempt = boss.Attempt;
                strikeTick = leapTick = statusTick = phaseBurstTick = launchTick = int.MinValue;
                ResetHazardStamps();
            }

            bool present = boss.EncounterEnabled && !boss.AttemptFinished;
            bool dead = state == BossState.Dead;
            bool interrupted = state is BossState.Staggered or BossState.PhaseTransition or BossState.BeastExhausted or BossState.Dead;
            if ((wasPresent && !present) || interrupted && state != lastState) Clear();
            wasPresent = present;
            lastState = state;
            if (!present && !dead) return;

            float delta = boss.Runner.DeltaTime;
            clock = boss.HasStateAuthority ? boss.Runner.LocalRenderTime : boss.Runner.RemoteRenderTime;
            float elapsed = boss.VisualElapsedTicks * delta;
            float fury = boss.Phase == 2 ? 1 : 0;
            Color energy = fury > 0 ? Lime : Jade;
            var pattern = boss.ActionPattern;
            var timing = boss.AttackTiming;
            float charge = state == BossState.Preparation ? Mathf.Clamp01(elapsed / Mathf.Max(.01f, timing.Windup)) : 0;
            float flight = pattern == BossPattern.Leap && boss.InSequence ?
                BeastRules.MotionProgress(pattern, timing, boss.VisualElapsedTicks, delta, boss.BeastLeapFlight) : 0;
            DrawBody(boss, state, pattern, elapsed, charge, flight, fury);
            DrawStatus(boss, state, elapsed, energy, audio);

            if (present)
            {
                DrawAttackTelegraph(boss, state, pattern, charge);
                DrawMove(boss, state, pattern, flight, energy, audio);
                DrawHazards(boss, clock / delta, energy, audio);
                DrawAffectedHunters(boss);
                DrawSummonExits(boss, clock / delta, audio);
            }
            PaintBursts();
        }

        private void DrawBody(BossController boss, BossState state, BossPattern pattern, float elapsed, float charge, float flight, float fury)
        {
            bool changing = state == BossState.PhaseTransition;
            bool dead = state == BossState.Dead;
            bool weak = state is BossState.BeastExhausted or BossState.Staggered;
            bool stalk = pattern == BossPattern.PredatorStalk && state == BossState.Preparation;
            float growth = changing ? Mathf.SmoothStep(0, 1, elapsed / boss.Definition.TransitionDuration) : fury;
            if (dead) growth *= 1 - Mathf.Clamp01(elapsed / .85f);
            float quills = pattern == BossPattern.QuillRain && charge > 0 ? charge : 0;
            float crest = Mathf.Max(growth, quills * .6f);
            float flow = Reduced ? 0 : clock;
            Color bodyColor = weak ? Pale : fury > 0 ? Lime : Jade;
            bool aura = growth > .08f && !weak && !dead;
            float chargePower = pattern == BossPattern.Leap || pattern == BossPattern.PackCall ?
                charge * (1 - flight) : pattern == BossPattern.QuillRain ? quills : 0;

            mantle.Renderer.enabled = rump.Renderer.enabled = crest > .01f;
            if (crest > .01f)
            {
                Vector3 scale = new Vector3(1, Mathf.Lerp(.42f, 1.12f, crest), 1);
                PaintBark(mantle, mantleQuills, shoulders.position, shoulders.rotation, scale, crest * 1.16f,
                    dead ? growth : 1, bodyColor, weak ? .11f : .38f + crest * .42f, flow);
                PaintBark(rump, mantleQuills, haunch.position, haunch.rotation, scale * .72f, crest * 1.11f,
                    dead ? growth : 1, bodyColor, weak ? .08f : .30f + crest * .34f, flow + .72f);
            }
            mantleVeil.Renderer.enabled = aura;
            if (aura)
                PaintFlow(mantleVeil, briarVeil, shoulders.position - Vector3.up * .39f, shoulders.rotation,
                    new Vector3(1.48f, 1.26f, 1.56f), Surface.Aura, Jade, Lime, growth * .43f, .5f, flow);
            chargeVeil.Renderer.enabled = chargePower > .04f;
            if (chargeVeil.Renderer.enabled)
            {
                Vector3 origin = pattern == BossPattern.PackCall ? muzzle.position - Vector3.up * .20f : shoulders.position - Vector3.up * .27f;
                var scale = Vector3.one * Mathf.Lerp(.45f, 1.08f, chargePower);
                PaintFlow(chargeVeil, briarVeil, origin, Quaternion.Euler(0, flow * 38, 0), scale,
                    Surface.Aura, Jade, Ivory, chargePower * .72f, .5f, flow + .5f);
            }
            float glint = dead ? 0 : weak ? fury * .38f : Mathf.Max(growth, stalk ? .83f : chargePower * .88f);
            leftEye.Renderer.enabled = rightEye.Renderer.enabled = glint > .06f;
            if (leftEye.Renderer.enabled)
            {
                Vector3 scale = Vector3.one * Mathf.Lerp(.105f, .17f, glint);
                Color pupil = Color.Lerp(Lime, Ivory, .26f);
                PaintFlow(leftEye, eyeGlint, eyeL.position, eyeL.rotation, scale, Surface.Eye, bodyColor, pupil, glint, 0, flow);
                PaintFlow(rightEye, eyeGlint, eyeR.position, eyeR.rotation, scale, Surface.Eye, bodyColor, pupil, glint, 0, flow);
            }
            opening.Renderer.enabled = weak;
            if (weak)
            {
                bool broken = state == BossState.Staggered;
                PaintFlow(opening, wake, boss.transform.position + Vector3.up * .055f, Quaternion.identity,
                    new Vector3(broken ? 1.85f : 1.44f, .55f, broken ? 1.85f : 1.44f),
                    Surface.Wave, broken ? Soil : Moss, broken ? Ivory : Pale, broken ? .49f : .37f, 0, flow * .39f);
            }
        }

        private void DrawStatus(BossController boss, BossState state, float elapsed, Color energy, HeathFangAudio audio)
        {
            var center = boss.transform.position;
            float burstAt = boss.Definition.TransitionDuration * PhaseBurstFraction;
            if (state == BossState.PhaseTransition && elapsed >= burstAt &&
                elapsed < boss.Definition.TransitionDuration + .12f && AcceptStamp(boss.StartedTick, ref phaseBurstTick))
            {
                if (elapsed - burstAt <= HeathFangAudio.CueTolerance) audio?.PhaseBurst(muzzle.position);
                Ring(center, 4.7f, .83f, Jade, Lime, .91f);
                Crack(center, 2.8f, .91f, Jade, Lime, boss.transform.rotation);
                PlaceBurst(rootSnare, rootMaterial, center, boss.transform.rotation, new Vector3(1.98f, .92f, 1.98f),
                    .95f, Surface.Aura, Lime, Pale, .83f);
                GroundSpray(center, 17, 3.9f, Lime);
            }
            if ((state is BossState.Staggered or BossState.BeastExhausted or BossState.Dead) && elapsed < .48f &&
                AcceptStamp(boss.StartedTick, ref statusTick))
            {
                var point = boss.BeastCollisionStunned && state == BossState.Staggered ?
                    center + boss.transform.forward * (boss.Definition.BodyRadius + boss.Definition.BodyHalfLength) : center;
                if (elapsed <= HeathFangAudio.CueTolerance) audio?.Reaction(state, boss.BeastCollisionStunned, point);
                if (state == BossState.Staggered && boss.BeastCollisionStunned)
                {
                    Vector3 wall = point;
                    Ring(wall, 2.9f, .57f, Soil, Ivory, .86f);
                    Crack(wall, 1.95f, .64f, Gold, Ivory, boss.transform.rotation);
                    GroundSpray(wall, 21, 5.1f, Ivory);
                    Spray(scree, wall + Vector3.up * .72f, -boss.transform.forward * 2.6f + Vector3.up, Soil, .23f, .53f, 9);
                }
                else if (state == BossState.Staggered)
                {
                    Ring(center, 2.55f, .48f, Gold, Ivory, .83f);
                    Spray(sparks, shoulders.position, Vector3.up * 1.4f, Ivory, .103f, .47f, 13);
                }
                else if (state == BossState.BeastExhausted)
                {
                    Ring(center, 1.9f, .78f, Moss, Pale, .52f);
                    Spray(leaves, shoulders.position, Vector3.down * .35f, Pale, .13f, .76f, 8);
                }
                else
                {
                    Ring(center, 4.2f, .93f, Jade, Pale, .83f);
                    Crack(center, 2.4f, .96f, Moss, Pale, boss.transform.rotation);
                    GroundSpray(center, 19, 2.65f, energy);
                    showDeath = true;
                }
            }
            if (state == BossState.Dead && showDeath && elapsed >= .73f)
            {
                showDeath = false;
                Ring(center, 2.4f, .65f, Moss, Pale, .61f);
                Spray(leaves, shoulders.position, Vector3.up * .34f, Pale, .16f, .81f, 10);
            }
        }

        internal void Footfall(HeathFangAudio audio, float previous, float travel, bool stalking)
        {
            int contact = HeathFangAudio.GaitContact(previous, travel);
            if (!HasGroundTelegraphs || !bound || contact == 0) return;
            var point = (contact < 0 ? leftPaw : rightPaw).position;
            if (audio.Footfall(point, stalking) && !Reduced)
                Spray(dust, point, Vector3.up * .55f, Soil, stalking ? .16f : .25f, .27f, 2);
        }

        private void DrawMove(BossController boss, BossState state, BossPattern pattern, float flight, Color energy, HeathFangAudio audio)
        {
            Vector3 forward = boss.MotionRotation * Vector3.forward;
            bool active = state == BossState.Attacking;
            bool running = active && pattern == BossPattern.Charge &&
                (boss.MotionDestination - boss.transform.position).sqrMagnitude > .035f;
            bool second = boss.Step > 0;
            bool claw = pattern == BossPattern.SavageRend || pattern == BossPattern.Bite && boss.Step == 2;
            bool alternate = boss.Step == 1;
            bool bothPaws = pattern == BossPattern.SavageRend && boss.Step == 2;
            if (ribbonTick != boss.StartedTick)
            {
                StopMotion();
                ribbonTick = boss.StartedTick;
            }
            Color passColor = second ? Lime : Jade;
            DriveTrail(tailRibbon, active && pattern == BossPattern.Tail, tailTip.position,
                boss.Phase == 2 ? Color.Lerp(Pale, Lime, .51f) : Pale, .34f);
            DriveTrail(leftRake, active && claw && !alternate, leftPaw.position, Ivory, .27f);
            DriveTrail(rightRake, active && claw && (alternate || bothPaws), rightPaw.position, Ivory, .27f);
            Vector3 spread = boss.transform.right * .77f;
            DriveTrail(leftWake, running, shoulders.position - spread - Vector3.up * .62f, passColor, second ? .47f : .30f);
            DriveTrail(rightWake, running, shoulders.position + spread - Vector3.up * .62f, passColor, second ? .35f : .23f);

            if (pattern == BossPattern.Leap && flight > 0 && flight < 1 && AcceptStamp(boss.StartedTick, ref leapTick))
            {
                if (flight * boss.BeastLeapFlight <= HeathFangAudio.CueTolerance) audio?.Launch(boss.MotionOrigin);
                Ring(boss.MotionOrigin, 1.78f, .40f, Jade, energy, .62f);
                Spray(dust, boss.MotionOrigin + Vector3.up * .17f, -forward + Vector3.up * .55f, Soil, .61f, .49f, 6);
                Spray(leaves, boss.MotionOrigin + Vector3.up * .28f, -forward * 2.2f + Vector3.up * 1.8f, Moss, .15f, .49f, 6);
            }
            if (active && AcceptStamp(boss.StartedTick, ref strikeTick))
            {
                Strike(boss, pattern, forward, energy, claw, alternate);
                float delta = boss.Runner.DeltaTime;
                int activeAt = CombatRules.Ticks(boss.AttackTiming.Windup, delta);
                if ((boss.VisualElapsedTicks - activeAt) * delta <= HeathFangAudio.CueTolerance)
                    audio?.Strike(boss, muzzle.position, (alternate ? rightPaw : leftPaw).position, tailTip.position);
            }

            if (Time.time < nextStride) return;
            bool stalking = pattern == BossPattern.PredatorStalk && state == BossState.Preparation;
            if (running || stalking || flight > 0 && flight < 1)
            {
                Vector3 ground = new Vector3(boss.transform.position.x, boss.MotionOrigin.y + .14f, boss.transform.position.z);
                if (running)
                {
                    Spray(dust, ground - forward * .65f, -forward * 1.9f + Vector3.up * .4f, Soil, second ? .88f : .59f, .48f, 3);
                    Spray(scree, ground, -forward * 2.2f + Vector3.up, Soil, .13f, .40f, 2);
                }
                Vector3 point = flight > 0 && flight < 1 ? haunch.position - Vector3.up * .5f : ground;
                Spray(leaves, point, -boss.transform.forward * (running ? 3 : 1.15f) + Vector3.up * .7f,
                    running ? passColor : Moss, running ? .17f : .10f, .46f, running ? 3 : 1);
            }
            else if (boss.Phase == 2 && state is not (BossState.Staggered or BossState.BeastExhausted or BossState.PhaseTransition))
            {
                Spray(sparks, shoulders.position + Jitter() * .40f, Vector3.up * .65f, Jade, .087f, .58f, 1);
                Spray(leaves, haunch.position, Vector3.down * .35f, Moss, .11f, .68f, 1);
            }
            nextStride = Time.time + (Reduced ? .21f : running ? .064f : .12f);
        }

        private void Strike(BossController boss, BossPattern pattern, Vector3 forward, Color energy, bool claw, bool alternate)
        {
            Vector3 center = boss.transform.position;
            switch (pattern)
            {
                case BossPattern.Charge:
                    Ring(boss.MotionOrigin, boss.Step > 0 ? 2.1f : 1.48f, .37f, Jade, boss.Step > 0 ? Ivory : Lime, .68f);
                    GroundSpray(boss.MotionOrigin, boss.Step > 0 ? 9 : 6, 2.6f, energy);
                    break;
                case BossPattern.Leap:
                    Ring(boss.MotionDestination, boss.Attack.Range, .66f, boss.Phase == 2 ? Jade : Soil, energy, .84f);
                    Crack(boss.MotionDestination, boss.Attack.Range, .67f, Moss, energy, boss.MotionRotation);
                    GroundSpray(boss.MotionDestination, boss.Phase == 2 ? 16 : 12, 3.85f, energy);
                    break;
                case BossPattern.PackCall:
                    Quaternion facing = muzzle.rotation * Quaternion.Euler(86, 0, 0);
                    Vector3 howl = muzzle.forward;
                    PlaceBurst(wake, flowMaterial, muzzle.position, facing, Vector3.one * 2.15f, .59f, Surface.Wave, Jade, Lime, .85f, howl * 2.4f);
                    PlaceBurst(wake, flowMaterial, muzzle.position, facing, Vector3.one * 1.48f, .46f, Surface.Wave, Moss, Ivory, .60f, howl * 1.55f);
                    Ring(center, 3.35f, .63f, Jade, Pale, .49f);
                    Spray(sparks, muzzle.position, howl * 2.7f + Vector3.up * .46f, energy, .10f, .54f, 12);
                    break;
                case BossPattern.Thorns:
                case BossPattern.TrappingRoots:
                    Vector3 cast = pattern == BossPattern.Thorns ? leftPaw.position :
                        (leftPaw.position + rightPaw.position) * .5f;
                    Spray(leaves, cast, forward * 1.4f + Vector3.up * .7f, energy, .13f, .46f, 8);
                    break;
                case BossPattern.SavageRend:
                case BossPattern.Bite:
                    var paw = alternate ? rightPaw : leftPaw;
                    bool end = pattern == BossPattern.SavageRend && boss.Step == 2;
                    Vector3 point = end ? (leftPaw.position + rightPaw.position) * .5f :
                        claw ? paw.position : muzzle.position;
                    Quaternion twist = boss.MotionRotation * Quaternion.Euler(claw ? -15 : -3, 0, alternate ? -19 : 21);
                    float reach = claw ? (end ? 2.08f : 1.75f) : 1.18f;
                    Color cut = claw ? energy : boss.Phase == 2 ? Color.Lerp(Pale, Lime, .33f) : Pale;
                    PlaceBurst(rake, flowMaterial, point - forward * .18f, twist,
                        new Vector3((alternate ? -1 : 1) * reach, reach, reach), end ? .36f : .26f,
                        Surface.Cut, cut, Ivory, end ? 1 : .9f);
                    Spray(sparks, point, forward * 2.1f, Ivory, .073f, .24f, claw ? 6 : 4);
                    if (end)
                    {
                        Vector3 landing = center + forward * 1.13f;
                        Ring(landing, 2.42f, .51f, Jade, Ivory, .73f);
                        GroundSpray(landing, 9, 2.9f, energy);
                    }
                    break;
                case BossPattern.Tail:
                    Vector3 tip = tailTip.position;
                    tip.y = center.y;
                    Spray(dust, tip + Vector3.up * .19f, -forward, Soil, .55f, .43f, 6);
                    Spray(leaves, tip + Vector3.up * .31f, -forward + Vector3.up * .75f, Moss, .15f, .48f, 7);
                    break;
            }
        }

        internal bool PlayHit(Vector3 point, Vector3 towardHunter, HunterImpact impact)
        {
            if (properties == null || !isActiveAndEnabled) return false;
            bool heavy = impact >= HunterImpact.Heavy;
            Spray(sparks, point, towardHunter * (heavy ? 3.6f : 2.15f) + Vector3.up * .7f,
                impact == HunterImpact.PostureBreak ? Gold : Ivory, heavy ? .11f : .072f, .24f, heavy ? 10 : 5);
            Spray(leaves, point, towardHunter * 1.8f, Moss, .10f, .39f, heavy ? 6 : 3);
            return true;
        }

        internal bool PlayDefense(Vector3 point, Vector3 forward, DamageOutcome outcome)
        {
            if (properties == null || !isActiveAndEnabled) return false;
            Color color = outcome switch
            {
                DamageOutcome.Parried => Ivory,
                DamageOutcome.Blocked => new Color(.63f, .85f, .98f),
                DamageOutcome.GuardBroken => Gold,
                _ => Jade
            };
            bool parry = outcome == DamageOutcome.Parried;
            Spray(sparks, point, forward * (parry ? 3.7f : 2.2f), color, parry ? .12f : .084f, .27f, parry ? 11 : 6);
            if (parry || outcome == DamageOutcome.GuardBroken)
                PlaceBurst(wake, flowMaterial, point, Quaternion.LookRotation(forward) * Quaternion.Euler(86, 0, 0),
                    Vector3.one * (parry ? .82f : .61f), .28f, Surface.Wave, color, Ivory, .87f);
            return true;
        }
    }
}

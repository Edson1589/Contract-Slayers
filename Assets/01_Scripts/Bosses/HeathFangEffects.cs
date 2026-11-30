using UnityEngine;

namespace ContractSlayers
{
    [DisallowMultipleComponent]
    public sealed partial class HeathFangEffects : MonoBehaviour
    {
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
        private TrailRenderer tailRibbon, pawRibbon, leftWake, rightWake;
        private Anchor shoulders, haunch, muzzle, eyeL, eyeR, tailTip, leftPaw, rightPaw;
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

        internal void Bind(Animator animator, Transform fallbackTail)
        {
            if (bound) return;
            bound = true;
            var skin = animator != null ? animator.GetComponentInChildren<SkinnedMeshRenderer>() : null;
            var bones = skin != null ? skin.bones : System.Array.Empty<Transform>();
            Transform root = transform.parent;
            var chest = Bone(bones, "Chest", root);
            var body = Bone(bones, "Body", root);
            var head = Bone(bones, "Head", root);
            shoulders = new Anchor(root, chest, new Vector3(.13f, 2.58f, .28f));
            haunch = new Anchor(root, body, new Vector3(-.15f, 2.05f, -.76f));
            muzzle = new Anchor(root, Bone(bones, "Jaw", head), new Vector3(.40f, 1.99f, 2.45f));
            eyeL = new Anchor(root, head, new Vector3(.414f, 1.761f, 2.091f),
                Quaternion.LookRotation(new Vector3(.51f, -.30f, .79f)) * Quaternion.Euler(0, 0, -19));
            eyeR = new Anchor(root, head, new Vector3(.058f, 1.779f, 2.049f),
                Quaternion.LookRotation(new Vector3(-.89f, -.32f, .27f)) * Quaternion.Euler(0, 0, 17));
            tailTip = new Anchor(root, Bone(bones, "Tail3", fallbackTail), new Vector3(-1.07f, 1.21f, -2.53f));
            leftPaw = new Anchor(root, Bone(bones, "FrontLPaw", root), new Vector3(1.18f, .30f, 1.76f));
            rightPaw = new Anchor(root, Bone(bones, "FrontRPaw", root), new Vector3(-.39f, .30f, 1.77f));
        }

        private static Transform Bone(Transform[] bones, string name, Transform fallback)
        {
            foreach (var bone in bones)
                if (bone != null && bone.name == name) return bone;
            return fallback;
        }

        private readonly struct Anchor
        {
            private readonly Transform bone;
            private readonly Vector3 offset;
            private readonly Quaternion rotation;

            internal Anchor(Transform root, Transform bone, Vector3 position, Quaternion? facing = null)
            {
                this.bone = bone != null ? bone : root;
                offset = this.bone.InverseTransformPoint(root.TransformPoint(position));
                rotation = Quaternion.Inverse(this.bone.rotation) * root.rotation * (facing ?? Quaternion.identity);
            }

            internal Vector3 Position => bone.TransformPoint(offset);
            internal Quaternion Rotation => bone.rotation * rotation;
        }

        internal void Draw(BossController boss, BossState state)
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
            var timing = boss.Attack.Timing;
            float charge = state == BossState.Preparation ? Mathf.Clamp01(elapsed / Mathf.Max(.01f, timing.Windup)) : 0;
            float flight = pattern == BossPattern.Leap && boss.InSequence ?
                BeastRules.MotionProgress(pattern, timing, boss.VisualElapsedTicks, delta, boss.Definition.LeapFlightSeconds) : 0;
            DrawBody(boss, state, pattern, elapsed, charge, flight, fury);
            DrawStatus(boss, state, elapsed, energy);

            if (present)
            {
                DrawAttackTelegraph(boss, state, pattern, charge);
                DrawMove(boss, state, pattern, flight, energy);
                DrawHazards(boss, clock / delta, energy);
                DrawAffectedHunters(boss);
                DrawSummonExits(boss, clock / delta);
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
                PaintBark(mantle, mantleQuills, shoulders.Position, shoulders.Rotation, scale, crest * 1.16f,
                    dead ? growth : 1, bodyColor, weak ? .11f : .38f + crest * .42f, flow);
                PaintBark(rump, mantleQuills, haunch.Position, haunch.Rotation, scale * .72f, crest * 1.11f,
                    dead ? growth : 1, bodyColor, weak ? .08f : .30f + crest * .34f, flow + .72f);
            }
            mantleVeil.Renderer.enabled = aura;
            if (aura)
                PaintFlow(mantleVeil, briarVeil, shoulders.Position - Vector3.up * .39f, shoulders.Rotation,
                    new Vector3(1.48f, 1.26f, 1.56f), Surface.Aura, Jade, Lime, growth * .43f, .5f, flow);
            chargeVeil.Renderer.enabled = chargePower > .04f;
            if (chargeVeil.Renderer.enabled)
            {
                Vector3 origin = pattern == BossPattern.PackCall ? muzzle.Position - Vector3.up * .20f : shoulders.Position - Vector3.up * .27f;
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
                PaintFlow(leftEye, eyeGlint, eyeL.Position, eyeL.Rotation, scale, Surface.Eye, bodyColor, pupil, glint, 0, flow);
                PaintFlow(rightEye, eyeGlint, eyeR.Position, eyeR.Rotation, scale, Surface.Eye, bodyColor, pupil, glint, 0, flow);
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

        private void DrawStatus(BossController boss, BossState state, float elapsed, Color energy)
        {
            var center = boss.transform.position;
            if (state == BossState.PhaseTransition && elapsed >= boss.Definition.TransitionDuration * .35f &&
                elapsed < boss.Definition.TransitionDuration + .12f && AcceptStamp(boss.StartedTick, ref phaseBurstTick))
            {
                Ring(center, 4.7f, .83f, Jade, Lime, .91f);
                Crack(center, 2.8f, .91f, Jade, Lime, boss.transform.rotation);
                PlaceBurst(rootSnare, rootMaterial, center, boss.transform.rotation, new Vector3(1.98f, .92f, 1.98f),
                    .95f, Surface.Aura, Lime, Pale, .83f);
                GroundSpray(center, 17, 3.9f, Lime);
            }
            if ((state is BossState.Staggered or BossState.BeastExhausted or BossState.Dead) && elapsed < .48f &&
                AcceptStamp(boss.StartedTick, ref statusTick))
            {
                if (state == BossState.Staggered && boss.BeastCollisionStunned)
                {
                    Vector3 wall = center + boss.transform.forward * (boss.Definition.BodyRadius + boss.Definition.BodyHalfLength);
                    Ring(wall, 2.9f, .57f, Soil, Ivory, .86f);
                    Crack(wall, 1.95f, .64f, Gold, Ivory, boss.transform.rotation);
                    GroundSpray(wall, 21, 5.1f, Ivory);
                    Spray(scree, wall + Vector3.up * .72f, -boss.transform.forward * 2.6f + Vector3.up, Soil, .23f, .53f, 9);
                }
                else if (state == BossState.Staggered)
                {
                    Ring(center, 2.55f, .48f, Gold, Ivory, .83f);
                    Spray(sparks, shoulders.Position, Vector3.up * 1.4f, Ivory, .103f, .47f, 13);
                }
                else if (state == BossState.BeastExhausted)
                {
                    Ring(center, 1.9f, .78f, Moss, Pale, .52f);
                    Spray(leaves, shoulders.Position, Vector3.down * .35f, Pale, .13f, .76f, 8);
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
                Spray(leaves, shoulders.Position, Vector3.up * .34f, Pale, .16f, .81f, 10);
            }
        }

        private void DrawMove(BossController boss, BossState state, BossPattern pattern, float flight, Color energy)
        {
            Vector3 forward = boss.MotionRotation * Vector3.forward;
            bool active = state == BossState.Attacking;
            bool running = active && pattern == BossPattern.Charge &&
                (boss.MotionDestination - boss.transform.position).sqrMagnitude > .035f;
            bool second = boss.Step > 0;
            bool claw = pattern == BossPattern.SavageRend || pattern == BossPattern.Bite && boss.Step == 2;
            bool alternate = boss.Step == 1;
            bool cutReady = active && (claw || pattern == BossPattern.Tail);
            if (ribbonTick != boss.StartedTick)
            {
                StopMotion();
                ribbonTick = boss.StartedTick;
            }
            Color passColor = second ? Lime : Jade;
            DriveTrail(tailRibbon, cutReady && pattern == BossPattern.Tail, tailTip.Position,
                boss.Phase == 2 ? Color.Lerp(Pale, Lime, .51f) : Pale, .34f);
            DriveTrail(pawRibbon, cutReady && claw, alternate ? rightPaw.Position : leftPaw.Position, Ivory, .27f);
            Vector3 spread = boss.transform.right * .77f;
            DriveTrail(leftWake, running, shoulders.Position - spread - Vector3.up * .62f, passColor, second ? .47f : .30f);
            DriveTrail(rightWake, running, shoulders.Position + spread - Vector3.up * .62f, passColor, second ? .35f : .23f);

            if (pattern == BossPattern.Leap && flight > 0 && flight < 1 && AcceptStamp(boss.StartedTick, ref leapTick))
            {
                Ring(boss.MotionOrigin, 1.78f, .40f, Jade, energy, .62f);
                Spray(dust, boss.MotionOrigin + Vector3.up * .17f, -forward + Vector3.up * .55f, Soil, .61f, .49f, 6);
                Spray(leaves, boss.MotionOrigin + Vector3.up * .28f, -forward * 2.2f + Vector3.up * 1.8f, Moss, .15f, .49f, 6);
            }
            if (active && AcceptStamp(boss.StartedTick, ref strikeTick))
                Strike(boss, pattern, forward, energy, claw, alternate);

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
                Vector3 point = flight > 0 && flight < 1 ? haunch.Position - Vector3.up * .5f : ground;
                Spray(leaves, point, -boss.transform.forward * (running ? 3 : 1.15f) + Vector3.up * .7f,
                    running ? passColor : Moss, running ? .17f : .10f, .46f, running ? 3 : 1);
            }
            else if (boss.Phase == 2 && state is not (BossState.Staggered or BossState.BeastExhausted or BossState.PhaseTransition))
            {
                Spray(sparks, shoulders.Position + Jitter() * .40f, Vector3.up * .65f, Jade, .087f, .58f, 1);
                Spray(leaves, haunch.Position, Vector3.down * .35f, Moss, .11f, .68f, 1);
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
                    Quaternion facing = boss.MotionRotation * Quaternion.Euler(86, 0, 0);
                    PlaceBurst(wake, flowMaterial, muzzle.Position, facing, Vector3.one * 2.15f, .59f, Surface.Wave, Jade, Lime, .85f, forward * 2.4f);
                    PlaceBurst(wake, flowMaterial, muzzle.Position, facing, Vector3.one * 1.48f, .46f, Surface.Wave, Moss, Ivory, .60f, forward * 1.55f);
                    Ring(center, 3.35f, .63f, Jade, Pale, .49f);
                    Spray(sparks, muzzle.Position, forward * 2.7f + Vector3.up * .46f, energy, .10f, .54f, 12);
                    break;
                case BossPattern.SavageRend:
                case BossPattern.Bite:
                    var paw = alternate ? rightPaw : leftPaw;
                    Vector3 point = claw ? Vector3.Lerp(paw.Position, center + forward + Vector3.up, .53f) : muzzle.Position;
                    bool end = pattern == BossPattern.SavageRend && boss.Step == 2;
                    Quaternion twist = boss.MotionRotation * Quaternion.Euler(claw ? -15 : -3, 0, alternate ? -19 : 21);
                    float reach = claw ? (end ? 2.08f : 1.75f) : 1.18f;
                    Color cut = claw ? energy : boss.Phase == 2 ? Color.Lerp(Pale, Lime, .33f) : Pale;
                    PlaceBurst(rake, flowMaterial, point - forward * .6f, twist,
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
                    Vector3 tip = tailTip.Position;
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

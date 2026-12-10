using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Random = UnityEngine.Random;

namespace ContractSlayers
{
    [DisallowMultipleComponent]
    public sealed class AshGuardianEffects : MonoBehaviour
    {
        [SerializeField] private Material groundMaterial;
        [SerializeField] private Material telegraphMaterial;
        [SerializeField] private AshGuardianVfxRig effectsPrefab;
        [SerializeField] private AshGuardianFlame eruptionPrefab;
        [SerializeField] private AshGuardianFlame wavePrefab;
        [SerializeField] private Material blastShellMaterial;
        [SerializeField] private MeshRenderer bladeFire;
        [SerializeField] private Transform bladeHeel;
        [SerializeField] private Transform bladeTip;
        [SerializeField] private AudioClip kindlingCue;
        [SerializeField] private AudioClip fireCue;
        [SerializeField] private AudioClip overloadCue;
        [SerializeField] private AudioClip releaseCue;
        [SerializeField] private AudioClip awakeningCue;
        [SerializeField, Range(0, 4)] private float lightIntensity = 1.7f;
        [SerializeField, Min(.5f)] private float lightRange = 8;

        private enum Footprint { Box, Disc, Sector, Lane }
        private enum Surface { Warning, Active, Cinders, Ripple, Aura }
        private enum GroundMark { Slash, Thrust, ChargedThrust, Descent, Eruption, Blast, Trail }
        private const int AttackCapacity = BossController.AshVolumeCapacity;
        private const int Capacity = AttackCapacity + BossController.AshPhaseColumnCapacity;
        private const int SharedRippleCount = 3;
        internal const float CollapseSeconds = .8f;
        private const float CinderSeconds = .52f;
        private const float BlastTailSeconds = .18f;
        private static readonly int Tint = Shader.PropertyToID("_Tint");
        private static readonly int Shape = Shader.PropertyToID("_Shape");
        private static readonly int Intensity = Shader.PropertyToID("_Intensity");
        private static readonly int Progress = Shader.PropertyToID("_Progress");
        private static readonly int Style = Shader.PropertyToID("_Style");
        private static readonly int ArcDot = Shader.PropertyToID("_ArcDot");
        private static readonly int HalfSize = Shader.PropertyToID("_HalfSize");
        private static readonly int Mark = Shader.PropertyToID("_Mark");
        private static readonly int Motion = Shader.PropertyToID("_Motion");
        private static readonly int BladeParry = Shader.PropertyToID("_Parry");
        private static readonly Color Amber = new Color(1.3f, .44f, .09f);
        private static readonly Color Coal = new Color(.94f, .20f, .046f);
        private static readonly Color Gold = new Color(1.4f, .74f, .24f);
        private static readonly Color Steel = new Color(.3f, 1.16f, 1.4f);
        private static readonly Color Soot = new Color(.18f, .13f, .13f, .52f);

        private readonly ElementalVolume[] volumes = new ElementalVolume[AttackCapacity];
        private readonly int[] ignited = new int[Capacity];
        private readonly AshGuardianFlame[] columns = new AshGuardianFlame[BossController.AshPhaseColumnCapacity];
        private readonly AshGuardianFlame[] waves = new AshGuardianFlame[BossController.AshCutWaveCount];
        private readonly MeshRenderer[] blastShells = new MeshRenderer[BossController.AshBlastCapacity];
        private readonly MeshRenderer[] ground = new MeshRenderer[Capacity + 2];
        private readonly MeshRenderer[] rings = new MeshRenderer[SharedRippleCount + Capacity];
        private readonly Ripple[] ripples = new Ripple[SharedRippleCount + Capacity];
        private MaterialPropertyBlock properties;
        private Mesh quad;
        private AshGuardianVfxRig rig;
        private float blastMeshRadius;
        private BossState lastState;
        private int lastAttempt = -1;
        private int volumeOwner = int.MinValue;
        private int lastStrike = int.MinValue;
        private int lastIgnition = int.MinValue;
        private int lastStateCue = int.MinValue;
        private int lastCollapse = int.MinValue;
        private int nextRing;
        private float lastHeat;
        private float nextEmission;
        private bool reduced;
        private bool emit;
        private bool distortion;

        private struct Ripple
        {
            internal Vector3 Center;
            internal float Started;
            internal float Duration;
            internal float Diameter;
            internal Color Color;
        }

        public bool IsConfigured => groundMaterial != null && effectsPrefab != null && eruptionPrefab != null &&
            wavePrefab != null && blastShellMaterial != null && bladeFire != null && bladeHeel != null && bladeTip != null;

        public void Draw(BossController boss, BossState state, Renderer weapon, AudioSource audio, AshGuardianAudio sound = null)
        {
            if (!IsConfigured || weapon == null) return;
            if (rig == null) CreatePool();
            if (lastAttempt != boss.Attempt)
            {
                Clear();
                lastAttempt = boss.Attempt;
            }

            reduced = UiFeedback.ReducedMotion;
            float now = Time.unscaledTime;
            emit = now >= nextEmission;
            if (emit) nextEmission = now + (reduced ? .18f : .064f);

            bool present = boss.EncounterEnabled && !boss.AttemptFinished;
            bool changing = present && state == BossState.PhaseTransition;
            bool overloaded = present && state == BossState.Overloaded;
            float delta = boss.Runner.DeltaTime;
            float elapsed = boss.VisualElapsedTicks * delta;
            float renderTime = boss.AshRenderTime;
            int tick = boss.AshRenderTick;
            float clock = tick * delta;
            bool planted = changing && elapsed >= boss.AshPhaseIgnitionSeconds;
            bool lit = present && boss.Phase == 2 && (!changing || planted);
            var action = boss.ActionPattern;
            bool striking = present && state == BossState.Attacking && !boss.AshRushParried;
            bool preparing = present && state == BossState.Preparation;
            bool fireMove = boss.InSequence && boss.Definition.Ash.Move(action)?.Heat > 0;
            float heat = present ? boss.AshHeatFraction : 0;
            Vector3 tip = bladeTip.position;
            Vector3 heel = bladeHeel.position;
            Vector3 forward = boss.MotionRotation * Vector3.forward;

            if (planted && AcceptTick(boss.StartedTick, ref lastIgnition))
            {
                audio?.PlayOneShot(awakeningCue);
                GroundBurst(new Vector3(tip.x, boss.transform.position.y, tip.z), 7, clock, Amber, 1.1f);
            }
            if ((overloaded || state == BossState.Dead || present && state == BossState.Staggered) &&
                AcceptTick(boss.StartedTick, ref lastStateCue))
            {
                if (overloaded) audio?.PlayOneShot(overloadCue);
                Color color = state == BossState.Staggered ? Steel : Gold;
                float diameter = state == BossState.Dead ? 5.6f : overloaded ? 4.4f : 3.1f;
                GroundBurst(boss.transform.position, diameter, clock, color, state == BossState.Dead ? .72f : .56f);
            }
            if (state == BossState.Dead && elapsed >= CollapseSeconds && elapsed < 1.6f && AcceptTick(boss.StartedTick, ref lastCollapse))
                GroundBurst(boss.transform.position, 3.5f, clock, Coal, .64f);
            if (lastState == BossState.Overloaded && present && !overloaded)
            {
                audio?.PlayOneShot(releaseCue);
                Spray(rig.Sparks, tip, Vector3.up * 2.1f, Gold, .076f, .32f, 6);
            }
            if (striking && AcceptTick(boss.StartedTick, ref lastStrike))
            {
                if (fireMove) audio?.PlayOneShot(fireCue, .8f);
                Spray(rig.Sparks, tip, forward * 2.8f + Vector3.up, boss.Attack.Parryable ? Steel : Gold,
                    .075f, .27f, fireMove ? 10 : 5);
                if (action == BossPattern.Overhead)
                    GroundBurst(boss.MotionOrigin + forward * 1.65f, 4.4f, clock, Amber, .48f);
            }
            if (heat > lastHeat && !overloaded)
                audio?.PlayOneShot(kindlingCue, Mathf.Lerp(.3f, .67f, heat));

            float charge = preparing ? Mathf.Clamp01(elapsed / Mathf.Max(.01f, boss.AttackTiming.Windup)) : 0;
            bool parryFlash = preparing && boss.Attack.Parryable;
            bool showBladeFire = weapon.enabled && weapon.gameObject.activeInHierarchy;
            bladeFire.enabled = showBladeFire;
            if (showBladeFire)
            {
                DrawBladeFire(state == BossState.Dead ? .32f : Mathf.Clamp01(.64f + heat * .23f + (lit ? .12f : 0) + charge * .13f),
                    parryFlash);
                if (emit && !reduced && !lit && !parryFlash && state != BossState.Dead)
                {
                    Vector3 ember = Vector3.Lerp(heel, tip, Random.Range(.19f, .95f));
                    Emit(rig.Sparks, ember, Vector3.up * .72f + Random.insideUnitSphere * .28f, Amber, .043f, .43f);
                }
            }
            DrawBlade(boss, action, striking, fireMove, lit, overloaded, charge, tip, heel, heat);

            if (!present && state != BossState.Dead && (lastState != BossState.Idle || volumeOwner != int.MinValue))
                ClearPresentation();

            distortion = !reduced && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline &&
                pipeline.supportsCameraOpaqueTexture;
            if (distortion && Camera.main is Camera camera && camera.TryGetComponent<UniversalAdditionalCameraData>(out var cameraData))
                distortion = cameraData.requiresColorTexture;
            Vector3 lightPoint = showBladeFire ? Vector3.Lerp(heel, tip, .46f) : Vector3.Lerp(boss.AimPoint, tip, .42f);
            float light = overloaded ? .82f : planted || striking && fireMove ? .92f : lit || changing ? .30f : 0;
            if (preparing && fireMove) light = Mathf.Max(light, charge * .48f);
            if (state == BossState.Dead) light = .62f * (1 - Mathf.Clamp01(elapsed / 1.05f));
            if (showBladeFire) light = Mathf.Max(light, state == BossState.Dead ? .07f : .18f);

            if (volumeOwner != boss.StartedTick || !present || !boss.InSequence)
            {
                Array.Clear(volumes, 0, volumes.Length);
                volumeOwner = present && boss.InSequence ? boss.StartedTick : int.MinValue;
            }
            int column = 0, wave = 0, blast = 0;
            int phaseColumns = present ? boss.AshPhaseColumnCount : 0;
            var eruption = phaseColumns > 0 ? boss.Definition.Ash.Move(BossPattern.AshEruption).Attack : null;
            var phaseTiming = eruption != null ? boss.AshPhaseColumnTiming : null;
            int phaseWindupTicks = phaseTiming != null ? CombatRules.Ticks(phaseTiming.Windup, delta) : 0;
            float attackWindup = boss.AttackTiming.Windup;
            sound?.BeginHazards(boss.transform.position);
            for (int i = 0; i < Capacity; i++)
            {
                ElementalVolume volume;
                float windup;
                if (i < AttackCapacity)
                {
                    if (volumeOwner != int.MinValue && i < boss.AshVolumeCount) volumes[i] = boss.AshVolume(i);
                    volume = volumes[i];
                    windup = attackWindup;
                }
                else
                {
                    int phaseIndex = i - AttackCapacity;
                    if (phaseIndex >= phaseColumns)
                    {
                        ground[i].enabled = false;
                        ripples[SharedRippleCount + i] = default;
                        continue;
                    }
                    volume = boss.AshPhaseColumn(phaseIndex, eruption.Range, phaseTiming, delta);
                    if (tick < volume.StartTick - phaseWindupTicks)
                    {
                        ground[i].enabled = false;
                        continue;
                    }
                    windup = phaseWindupTicks * delta;
                }
                if (volume.EndTick <= volume.StartTick)
                {
                    ground[i].enabled = false;
                    continue;
                }
                sound?.ObserveHazard(i, volume, tick, delta, i >= AttackCapacity && !(boss.InSequence && action == BossPattern.AshEruption));
                if (volume.Shape == ElementalShape.Disc && tick >= volume.StartTick &&
                    DrawBlastShell(blastShells[blast], volume, Mathf.Max(0, renderTime - volume.StartTick * delta),
                        (volume.EndTick - volume.StartTick) * delta)) blast++;
                DrawVolume(i, volume, tick, delta, clock, windup, ref column, ref wave, ref lightPoint, ref light);
            }
            for (int i = column; i < columns.Length; i++) columns[i].Hide();
            for (int i = wave; i < waves.Length; i++) waves[i].Hide();
            for (int i = blast; i < blastShells.Length; i++) blastShells[i].enabled = false;
            sound?.PlayHazards(tick, delta);

            DrawWarnings(boss, preparing, striking, charge);
            ground[Capacity + 1].enabled = planted || overloaded;
            if (planted || overloaded)
            {
                var color = overloaded ? Gold : Coal;
                color.a = overloaded ? .55f : .7f;
                DrawGround(ground[Capacity + 1], boss.transform.position, boss.transform.rotation,
                    Vector2.one * (overloaded ? 4.8f : 7), Footprint.Disc, Surface.Aura, color, .65f,
                    changing ? Mathf.Clamp01(elapsed / boss.Definition.TransitionDuration) : .53f);
            }
            DrawRipples(clock);

            var reflected = rig.ReflectedLight;
            reflected.enabled = light > .01f;
            reflected.transform.position = lightPoint;
            reflected.intensity = lightIntensity * light * (reduced ? .65f : .90f + .10f * Mathf.Sin(now * 11));
            lastHeat = heat;
            lastState = state;
        }

        private void DrawBladeFire(float strength, bool parry)
        {
            properties.Clear();
            properties.SetFloat(Intensity, strength);
            properties.SetFloat(Motion, reduced ? .36f : 1);
            properties.SetFloat(BladeParry, parry ? 1 : 0);
            bladeFire.SetPropertyBlock(properties);
            properties.Clear();
        }

        private void DrawBlade(BossController boss, BossPattern action, bool striking, bool fireMove, bool lit, bool overloaded,
            float charge, Vector3 tip, Vector3 heel, float heat)
        {
            bool swing = action is BossPattern.Combo or BossPattern.Thrust or BossPattern.ChargedThrust or BossPattern.Overhead
                or BossPattern.AshCut or BossPattern.BurningRush or BossPattern.BurningTrail;
            var trail = rig.Blade;
            trail.transform.position = tip;
            trail.emitting = !reduced && striking && swing;
            if (trail.emitting)
            {
                bool thrust = action is BossPattern.ChargedThrust or BossPattern.Thrust or BossPattern.BurningRush;
                trail.time = thrust ? .14f : action == BossPattern.Combo && boss.Step < 2 ? .18f : .24f;
                trail.widthMultiplier = thrust ? .15f : fireMove || lit ? .44f : .23f;
                trail.startColor = thrust ? Steel : fireMove || lit ? Gold : Amber;
            }
            if (!emit) return;
            if (lit || striking && swing || overloaded || charge > 0 && fireMove)
            {
                Vector3 point = Vector3.Lerp(heel, tip, Random.Range(.38f, 1f));
                Color color = overloaded ? Gold : Coal;
                Spray(rig.Flame, point, Vector3.up * (1 + heat), color, .27f + .12f * heat, .36f,
                    overloaded || striking ? 3 : 1);
                if (!reduced && lit)
                {
                    Vector2 ash = Random.insideUnitCircle * 2.3f;
                    Emit(rig.Smoke, boss.transform.position + new Vector3(ash.x, .15f, ash.y), Vector3.up * .64f,
                        new Color(.29f, .21f, .19f, .31f), .54f, .68f);
                    Emit(rig.Sparks, point, Vector3.up * 1.1f, Amber, .044f, .47f);
                }
            }
            bool charged = action is BossPattern.AshBlast or BossPattern.AshEruption or BossPattern.Overhead or BossPattern.ChargedThrust;
            if (charge > .18f && charged)
            {
                Vector3 focus = action == BossPattern.ChargedThrust ? tip : Vector3.Lerp(heel, tip, .55f);
                int count = reduced ? 1 : 1 + Mathf.FloorToInt(charge * 3);
                for (int i = 0; i < count; i++)
                {
                    Vector3 offset = Random.insideUnitSphere.normalized * Mathf.Lerp(1.65f, .64f, charge);
                    Emit(rig.Sparks, focus + offset, -offset * 4.5f, boss.Attack.Parryable ? Steel : Gold, .082f, .21f);
                }
            }
        }

        private void DrawWarnings(BossController boss, bool preparing, bool striking, float charge)
        {
            var marker = ground[Capacity];
            marker.enabled = false;
            if (!preparing && !striking) return;
            var action = boss.ActionPattern;
            if (action == BossPattern.BurningRush && preparing)
            {
                Vector3 axis = boss.MotionRotation * Vector3.forward;
                // The rush's swept contact box extends 0.225 m behind and 1.425 m beyond its travel.
                Vector3 from = boss.MotionOrigin - axis * .225f, to = boss.MotionDestination + axis * 1.425f;
                DrawGround(marker, (from + to) * .5f, boss.MotionRotation,
                    new Vector2(boss.Definition.Ash.Move(action).Width, Vector3.Distance(from, to)), Footprint.Lane,
                    Surface.Warning, Steel, 1, charge);
            }
            else if (action is BossPattern.Combo or BossPattern.Thrust or BossPattern.ChargedThrust or BossPattern.Overhead)
            {
                var attack = boss.Attack;
                var mark = action switch
                {
                    BossPattern.Thrust => GroundMark.Thrust,
                    BossPattern.ChargedThrust => GroundMark.ChargedThrust,
                    BossPattern.Overhead => GroundMark.Descent,
                    _ => GroundMark.Slash
                };
                DrawGround(marker, boss.MotionOrigin, boss.MotionRotation, Vector2.one * (attack.Range * 2), Footprint.Sector,
                    preparing ? Surface.Warning : Surface.Active, attack.Parryable ? Steel : Amber,
                    preparing ? 1 : .53f, preparing ? charge : 1, Mathf.Cos(attack.Arc * .5f * Mathf.Deg2Rad), mark);
            }
        }

        public static void FootprintAt(ElementalVolume volume, int tick, out Vector3 center, out Vector2 size)
        {
            center = volume.Position(tick);
            size = volume.Size;
            if (volume.Shape != ElementalShape.Wave) return;
            Vector3 from = tick < volume.StartTick ? volume.Origin : volume.Position(tick - 1);
            Vector3 to = tick < volume.StartTick ? volume.Destination : center;
            center = (from + to) * .5f;
            size.y += Vector3.Distance(from, to);
        }

        public static Vector2 FlameEnvelope(float age, float remaining) =>
            new Vector2(Mathf.SmoothStep(.16f, 1, age / .17f), Mathf.SmoothStep(0, 1, remaining / .23f));

        public static Vector2 BlastEnvelope(float age, float active)
        {
            float remaining = 1 - Mathf.Clamp01(age / active);
            float radius = Mathf.Lerp(.12f, 1, 1 - remaining * remaining);
            float fade = 1 - Mathf.SmoothStep(0, 1, (age - active * .28f) / (active * .72f + BlastTailSeconds));
            return new Vector2(radius, fade);
        }

        public static bool AcceptTick(int tick, ref int last)
        {
            if (tick <= last) return false;
            last = tick;
            return true;
        }

        private void DrawVolume(int index, ElementalVolume volume, int tick, float delta, float clock, float windup,
            ref int column, ref int wave, ref Vector3 lightPoint, ref float light)
        {
            bool eruption = volume.Shape == ElementalShape.Column;
            bool disc = eruption || volume.Shape == ElementalShape.Disc;
            var shape = disc ? Footprint.Disc : volume.Shape == ElementalShape.Wave ? Footprint.Lane : Footprint.Box;
            var mark = eruption ? GroundMark.Eruption :
                volume.Shape == ElementalShape.Disc ? GroundMark.Blast : GroundMark.Trail;
            var marker = ground[index];
            FootprintAt(volume, tick, out var center, out var size);
            if (tick >= volume.EndTick)
            {
                float fade = 1 - Mathf.Clamp01((tick - volume.EndTick) * delta / CinderSeconds);
                marker.enabled = ignited[index] == volume.StartTick && fade > 0 && volume.Shape is ElementalShape.Trail or ElementalShape.Disc;
                if (marker.enabled)
                    DrawGround(marker, center, volume.Rotation, size, shape, Surface.Cinders, Coal, fade, 0);
                return;
            }
            if (!volume.Active(tick))
            {
                float fill = 1 - Mathf.Clamp01((volume.StartTick - tick) * delta / Mathf.Max(.01f, windup));
                DrawGround(marker, center, volume.Rotation, size, shape, Surface.Warning, Amber, 1, fill, mark: mark);
                if (eruption && emit && fill > .37f)
                    Emit(rig.Sparks, center + Vector3.up * .08f, Vector3.up * .9f, Coal, .072f, .35f);
                return;
            }

            float age = (tick - volume.StartTick) * delta;
            float remaining = (volume.EndTick - tick) * delta;
            var envelope = FlameEnvelope(age, remaining);
            DrawGround(marker, center, volume.Rotation, size, shape, Surface.Active, Amber, envelope.y, 1, mark: mark);
            if (AcceptTick(volume.StartTick, ref ignited[index]))
            {
                if (disc) GroundBurst(center, size.x, clock - age, Gold, .52f, index);
                else if (volume.Shape == ElementalShape.Trail)
                {
                    Spray(rig.Flame, center, Vector3.up * 1.65f, Coal, .49f, .48f, 5);
                    Spray(rig.Sparks, center, Vector3.up * 2.3f, Gold, .062f, .36f, 5);
                }
            }

            if (eruption)
            {
                float width = size.x * .5f * Mathf.Lerp(.47f, 1, envelope.x);
                float height = Mathf.Min(size.x * 1.25f, 5.2f) * (reduced ? .60f : 1);
                Quaternion spin = volume.Rotation * Quaternion.Euler(0, (index * 139 + volume.StartTick % 109), 0);
                columns[column++].Draw(center, spin, new Vector3(width, height * envelope.x * Mathf.Lerp(.55f, 1, envelope.y), width),
                    envelope.y, index * .27f, distortion);
                if (emit)
                {
                    Vector2 offset = Random.insideUnitCircle * (width * .65f);
                    Vector3 point = center + new Vector3(offset.x, .18f, offset.y);
                    Spray(rig.Flame, point, Vector3.up * 3.2f, Amber, .45f, .42f, 3);
                    if (!reduced) Emit(rig.Smoke, point, Vector3.up * 1.8f, Soot, .91f, .64f);
                }
            }
            else if (volume.Shape == ElementalShape.Wave)
            {
                float height = (size.x > 2.5f ? 1.85f : 1.27f) * (reduced ? .7f : 1);
                waves[wave++].Draw(center, volume.Rotation, new Vector3(size.x, height, size.y), envelope.y, .6f, distortion);
                if (emit)
                    Spray(rig.Sparks, center + Vector3.up * .46f, volume.Rotation * Vector3.forward * 2.1f,
                        Gold, .059f, .35f, 4);
            }
            else if (volume.Shape == ElementalShape.Trail && emit && !reduced)
            {
                Vector3 offset = volume.Rotation * new Vector3(Random.Range(-.34f, .34f) * size.x, .14f, Random.Range(-.35f, .35f) * size.y);
                Emit(rig.Flame, center + offset, Vector3.up * 1.52f, Coal, .35f, .36f);
            }

            if (disc && age < .32f && .97f - age * 2.4f > light)
            {
                light = .97f - age * 2.4f;
                lightPoint = center + Vector3.up * 1.4f;
            }
        }

        private bool DrawBlastShell(MeshRenderer blastShell, ElementalVolume volume, float age, float active)
        {
            Vector2 envelope = BlastEnvelope(age, active);
            if (envelope.y <= 0) return false;
            blastShell.transform.position = volume.Origin + Vector3.up * .65f;
            blastShell.transform.localScale = Vector3.one * (volume.Size.x * .5f * envelope.x / blastMeshRadius);
            properties.Clear();
            properties.SetColor(Tint, Amber);
            properties.SetFloat(Intensity, envelope.y * (reduced ? .48f : 1));
            properties.SetFloat(Progress, envelope.x);
            properties.SetFloat(Motion, reduced ? 0 : 1);
            blastShell.SetPropertyBlock(properties);
            blastShell.enabled = true;
            return true;
        }

        private void DrawGround(MeshRenderer marker, Vector3 center, Quaternion rotation, Vector2 size, Footprint shape,
            Surface style, Color color, float amount, float progress, float arc = -1, GroundMark mark = GroundMark.Slash)
        {
            float offset = style == Surface.Ripple ? .079f : style == Surface.Aura ? .038f : .057f;
            marker.transform.SetPositionAndRotation(center + Vector3.up * offset, rotation);
            marker.transform.localScale = new Vector3(size.x, 1, size.y);
            bool telegraph = telegraphMaterial != null && style is (Surface.Warning or Surface.Active);
            var material = telegraph ? telegraphMaterial : groundMaterial;
            if (marker.sharedMaterial != material) marker.sharedMaterial = material;
            properties.Clear();
            properties.SetColor(Tint, color);
            properties.SetFloat(Shape, (float)shape);
            properties.SetFloat(Style, (float)style);
            properties.SetFloat(Intensity, amount);
            properties.SetFloat(Progress, progress);
            properties.SetFloat(ArcDot, arc);
            if (telegraph)
            {
                properties.SetVector(HalfSize, new Vector4(size.x * .5f, size.y * .5f, 0, 0));
                properties.SetFloat(Mark, (float)mark);
                properties.SetFloat(Motion, reduced ? 0 : 1);
            }
            marker.SetPropertyBlock(properties);
            marker.enabled = true;
        }

        private void GroundBurst(Vector3 point, float diameter, float clock, Color color, float duration, int volumeIndex = -1)
        {
            int ring = volumeIndex >= 0 ? SharedRippleCount + volumeIndex : nextRing;
            ripples[ring] = new Ripple { Center = point, Started = clock, Duration = duration, Diameter = diameter, Color = color };
            if (volumeIndex < 0) nextRing = (nextRing + 1) % SharedRippleCount;
            Spray(rig.Sparks, point, Vector3.up * 2.5f, color, .087f, .48f, 13, diameter * .28f);
            Spray(rig.Flame, point, Vector3.up * 2.2f, Coal, .63f, .46f, 8, diameter * .25f);
            if (reduced) return;
            Spray(rig.Smoke, point, Vector3.up * .84f, Soot, .97f, .85f, 5, diameter * .40f);
            Spray(rig.Fragments, point, Vector3.up * 3.1f, new Color(.43f, .19f, .10f), .17f, .58f, 8, diameter * .18f);
        }

        private void DrawRipples(float clock)
        {
            for (int i = 0; i < rings.Length; i++)
            {
                var ring = ripples[i];
                float age = clock - ring.Started;
                rings[i].enabled = ring.Duration > 0 && age >= 0 && age < ring.Duration;
                if (!rings[i].enabled) continue;
                float t = age / ring.Duration;
                float travel = 1 - (1 - t) * (1 - t);
                DrawGround(rings[i], ring.Center, Quaternion.identity, Vector2.one * ring.Diameter, Footprint.Disc,
                    Surface.Ripple, ring.Color, 1 - t, travel);
            }
        }

        internal bool PlayHit(Vector3 point, Vector3 direction, HunterImpact impact)
        {
            if (rig == null || !isActiveAndEnabled) return false;
            bool heavy = impact >= HunterImpact.Heavy;
            Spray(rig.Sparks, point, direction * 2.3f + Vector3.up, heavy ? Gold : Amber, heavy ? .085f : .062f, .25f,
                heavy ? 10 : 5);
            if (!reduced)
                Spray(rig.Fragments, point, direction * 1.3f + Vector3.up, Coal, .095f, .39f, heavy ? 5 : 2);
            return true;
        }

        internal bool PlayDefense(Vector3 point, Vector3 direction, DamageOutcome outcome)
        {
            if (rig == null || !isActiveAndEnabled) return false;
            bool parried = outcome == DamageOutcome.Parried;
            Color color = parried ? Steel : outcome == DamageOutcome.Blocked ? Gold : Coal;
            if (parried && !reduced)
            {
                var side = Vector3.Cross(direction, Vector3.up);
                for (int i = -5; i <= 5; i++)
                {
                    float angle = i * .24f;
                    var ray = Vector3.up * Mathf.Cos(angle) + side * Mathf.Sin(angle);
                    Emit(rig.Sparks, point + ray * .16f, direction * 1.75f + ray * 3.8f, Steel, .095f, .29f);
                }
            }
            else
                Spray(rig.Sparks, point, direction * 2.35f + Vector3.up * .9f, color, .073f, .25f, 6);
            if (!reduced)
                Spray(rig.Flame, point, Vector3.up * .9f, color, parried ? .29f : .23f, .24f, parried ? 4 : 2);
            return true;
        }

        private void Spray(ParticleSystem particles, Vector3 point, Vector3 velocity, Color color, float size, float lifetime,
            int count, float radius = .16f)
        {
            for (int i = 0; i < (reduced ? Mathf.Min(count, 2) : count); i++)
            {
                Vector2 scatter = Random.insideUnitCircle;
                Vector3 radial = new Vector3(scatter.x, 0, scatter.y);
                Emit(particles, point + radial * radius + Vector3.up * .11f,
                    velocity + radial * Random.Range(.85f, 3.2f), color, size * Random.Range(.64f, 1.24f),
                    lifetime * Random.Range(.76f, 1.13f));
            }
        }

        private static void Emit(ParticleSystem particles, Vector3 point, Vector3 velocity, Color color, float size, float life) =>
            particles.Emit(new ParticleSystem.EmitParams
            {
                position = point, velocity = velocity, startColor = color, startSize = size, startLifetime = life,
                rotation = Random.Range(-65f, 65f)
            }, 1);

        private void CreatePool()
        {
            properties = new MaterialPropertyBlock();
            quad = new Mesh
            {
                name = "Ash Ground Quad",
                vertices = new[] { new Vector3(-.5f, 0, -.5f), new Vector3(-.5f, 0, .5f), new Vector3(.5f, 0, .5f), new Vector3(.5f, 0, -.5f) },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            quad.UploadMeshData(true);
            rig = Instantiate(effectsPrefab, transform);
            rig.ReflectedLight.range = lightRange;
            for (int i = 0; i < ground.Length; i++) ground[i] = Marker("Ash Warning", quad, groundMaterial);
            for (int i = 0; i < rings.Length; i++) rings[i] = Marker("Ash Shockwave", quad, groundMaterial);
            for (int i = 0; i < columns.Length; i++) columns[i] = Instantiate(eruptionPrefab, transform);
            for (int i = 0; i < waves.Length; i++) waves[i] = Instantiate(wavePrefab, transform);
            var sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            blastMeshRadius = sphere.bounds.extents.x;
            for (int i = 0; i < blastShells.Length; i++) blastShells[i] = Marker("Ash Blast Shell", sphere, blastShellMaterial);
        }

        private MeshRenderer Marker(string label, Mesh mesh, Material material)
        {
            var marker = new GameObject(label);
            marker.transform.SetParent(transform, false);
            marker.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = marker.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        private void ClearPresentation()
        {
            rig.Clear();
            Array.Clear(ripples, 0, ripples.Length);
            Array.Clear(volumes, 0, volumes.Length);
            volumeOwner = int.MinValue;
            nextRing = 0;
            nextEmission = 0;
        }

        private void Clear()
        {
            ClearPresentation();
            Array.Fill(ignited, int.MinValue);
            lastStrike = lastIgnition = lastStateCue = lastCollapse = int.MinValue;
            lastHeat = 0;
            lastState = BossState.Idle;
        }

        internal void Suspend()
        {
            if (bladeFire != null) bladeFire.enabled = false;
            if (rig == null || lastAttempt == -1) return;
            Clear();
            foreach (var marker in ground) marker.enabled = false;
            foreach (var ring in rings) ring.enabled = false;
            foreach (var column in columns) column.Hide();
            foreach (var wave in waves) wave.Hide();
            foreach (var shell in blastShells) shell.enabled = false;
            lastAttempt = -1;
        }

        private void OnDisable() => Suspend();

        private void OnDestroy()
        {
            if (quad != null) Destroy(quad);
        }
    }
}

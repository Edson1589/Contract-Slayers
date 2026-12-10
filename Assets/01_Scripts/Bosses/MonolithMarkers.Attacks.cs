using Fusion;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Cluster = ContractSlayers.MonolithAudio.Cluster;
using Cue = ContractSlayers.MonolithAudio.Cue;

namespace ContractSlayers
{
    public sealed partial class MonolithMarkers
    {
        private enum GroundMark { Impact, Pillar, Granite, Sweep, Stomp, Beam }

        private static readonly int Footprint = Shader.PropertyToID("_Footprint");
        private static readonly int Telegraph = Shader.PropertyToID("_Telegraph");
        private static readonly int Glyph = Shader.PropertyToID("_Glyph");
        private static readonly int Motion = Shader.PropertyToID("_Motion");
        private const int HazardViewCount = MonolithCombat.GraniteCapacity + MonolithCombat.PillarCapacity;
        private const int FractureStonesPerLane = 6;
        private const int RadialStoneRings = 3, RadialStonesPerRing = 10;
        private const float FractureVisualSeconds = .78f;
        private readonly MeshRenderer[] hazardTelegraphs = new MeshRenderer[HazardViewCount];
        private readonly MeshRenderer[] hazardVeins = new MeshRenderer[HazardViewCount];
        private readonly int[] hazardStamps = new int[HazardViewCount];
        private readonly int[] columnWarningStamps = new int[MonolithCombat.PillarCapacity];
        private readonly GameObject[] rocks = new GameObject[MonolithCombat.GraniteCapacity];
        private readonly Transform[] fractureLanes = new Transform[MonolithCombat.FractureDirections];
        private readonly Transform[] furrows = new Transform[MonolithCombat.FractureDirections];
        private readonly Transform[,] fractureStones = new Transform[MonolithCombat.FractureDirections, FractureStonesPerLane];
        private readonly GameObject[] projectiles = new GameObject[MonolithCombat.RocksPerVolley];
        private readonly TrailRenderer[] projectileTrails = new TrailRenderer[MonolithCombat.RocksPerVolley];
        private readonly GameObject[] radialStones = new GameObject[RadialStoneRings * RadialStonesPerRing];
        private readonly Vector3[] radialStoneCenters = new Vector3[RadialStoneRings * RadialStonesPerRing];
        private readonly bool[] radialStoneGrounded = new bool[RadialStoneRings * RadialStonesPerRing];
        private readonly BeamView[] beams = new BeamView[MonolithCombat.BeamDirections];
        private MeshRenderer front, waveWake, castSigil;
        private MeshRenderer attackTelegraph;
        private int impactStamp, extractionStamp, throwStamp, swipeStamp, radialStoneStamp = -1;

        internal bool HasGroundTelegraphs => attackTelegraph != null && isActiveAndEnabled;

        private void PrepareAttacks()
        {
            for (int i = 0; i < hazardTelegraphs.Length; i++)
            {
                hazardTelegraphs[i] = MakeMesh("Terrain telegraph", rig.telegraphQuad, rig.telegraphMaterial);
                hazardVeins[i] = MakeMesh("Growing cleft", rig.veins, rig.veinMaterial);
            }
            for (int i = 0; i < rocks.Length; i++)
                rocks[i] = MakeProp(granitePrefab);
            for (int i = 0; i < radialStones.Length; i++)
            {
                radialStones[i] = MakeProp(granitePrefab);
                foreach (var renderer in radialStones[i].GetComponentsInChildren<MeshRenderer>(true))
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            PrepareFractures();
            for (int i = 0; i < projectiles.Length; i++)
            {
                projectiles[i] = MakeProp(projectilePrefab);
                projectileTrails[i] = i == 0 ? rig.projectileTrail : Instantiate(rig.projectileTrail, rig.projectileTrail.transform.parent);
            }
            front = MakeMesh("Stomp front", rig.shockFront, rig.waveMaterial);
            waveWake = MakeMesh("Stomp wake", rig.shockFront, rig.waveMaterial);
            castSigil = MakeMesh("Gathering energy", rig.shockFront, rig.waveMaterial);
            attackTelegraph = MakeMesh("Attack telegraph", rig.telegraphQuad, rig.telegraphMaterial);
            for (int side = 0; side < beams.Length; side++)
            {
                var beam = beams[side] = new BeamView(
                    MakeMesh("Beam mineral mantle", rig.beamSleeve, rig.beamMaterial),
                    MakeMesh("Beam luminous core", rig.beamSleeve, rig.beamMaterial),
                    MakeMesh("Beam crystal connection", rig.beamSleeve, rig.beamMaterial),
                    MakeMesh("Beam refraction", rig.beamSleeve, rig.refractionMaterial));
                for (int i = 0; i < beam.Arcs.Length; i++)
                {
                    var arc = beam.Arcs[i] = MakeLine("Beam electrical helix", .037f, 16, false);
                    arc.sharedMaterial = rig.sparks.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                }
            }
        }

        private float WindupSeconds => CombatRules.Ticks(boss.AttackTiming.Windup, delta) * delta;

        private void DrawAttacks(BossState state, float elapsed)
        {
            bool active = state == BossState.Attacking, warning = state == BossState.Preparation;
            float charge = state == BossState.Preparation ? Mathf.Clamp01(elapsed / WindupSeconds) : 1;
            int count = boss.MonolithCastHazardCount;
            for (int i = 0; i < hazardTelegraphs.Length; i++)
            {
                int column = i - MonolithCombat.GraniteCapacity;
                bool isColumn = column >= 0;
                if (isColumn ? column >= boss.MonolithColumnCount : i >= count)
                {
                    hazardTelegraphs[i].enabled = hazardVeins[i].enabled = false;
                    if (i < rocks.Length) rocks[i].SetActive(false);
                    if (i < fractureLanes.Length) fractureLanes[i].gameObject.SetActive(false);
                    if (i < projectiles.Length) HideThrow(i);
                    continue;
                }

                var hazard = isColumn ? boss.MonolithColumn(column, delta) : boss.MonolithCastHazard(i, delta);
                var volume = hazard.Volume;
                float age = Age(volume.StartTick);
                int warningTicks = CombatRules.Ticks(boss.MonolithHazardWarning(hazard.Kind), delta);
                float windup = warningTicks * delta;
                bool armed = tick >= volume.StartTick && tick < volume.EndTick;
                bool visible = hazard.Kind is not (MonolithHazardKind.Pillar or MonolithHazardKind.Granite) || age >= -windup;
                float progress = Mathf.Clamp01(1 + age / windup);
                DrawHazardTelegraph(hazardTelegraphs[i], hazard, progress, armed, visible && (tick < volume.StartTick || armed));
                if (sound != null && isColumn && AcceptEvent(volume.StartTick - warningTicks, age + windup,
                    MonolithAudio.CueTolerance, ref columnWarningStamps[column]))
                    sound.Queue(Cluster.ColumnWarning, Cue.HeavyTell, volume.Origin, .64f, 1.08f);
                if (visible) DrawHazardVeins(i, hazard, age, progress);
                else hazardVeins[i].enabled = false;

                bool rockVisible = hazard.Kind == MonolithHazardKind.Granite && age is >= 0 and < .65f;
                if (i < rocks.Length) rocks[i].SetActive(rockVisible);
                if (i < rocks.Length && rockVisible)
                {
                    float rise = Mathf.SmoothStep(0, 1, Mathf.Clamp01(age / .16f));
                    float sink = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.36f, .65f, age));
                    var rock = rocks[i].transform;
                    rock.SetPositionAndRotation(volume.Origin + Vector3.up * (-.46f * (1 - rise) - .72f * sink),
                        volume.Rotation * Quaternion.Euler(-11 * (1 - rise) + 8 * sink, 0, 0));
                    rock.localScale = new Vector3(1, Mathf.Lerp(.4f, 1, rise) * (1 - .72f * sink), 1);
                }
                if (i < fractureLanes.Length)
                {
                    if (hazard.Kind == MonolithHazardKind.Fracture) DrawFracture(i, volume, age);
                    else fractureLanes[i].gameObject.SetActive(false);
                }

                if (i < projectiles.Length)
                {
                    if (hazard.Kind == MonolithHazardKind.Impact && age < 0) DrawThrow(i, volume, age, progress);
                    else HideThrow(i);
                }
                if (AcceptEvent(volume.StartTick, age, .19f, ref hazardStamps[i]))
                    PlayHazardImpact(hazard);
            }
            var action = boss.ActionPattern;
            bool sweep = action == BossPattern.Sweep && (active || warning && charge > .87f);
            if (sweep && swipeStamp != boss.StartedTick)
            {
                rig.armTrail.Clear();
                swipeStamp = boss.StartedTick;
            }
            rig.armTrail.transform.position = rightFist.position;
            rig.armTrail.emitting = sweep && !reduced;
            if (!sweep && state != BossState.Recovery) rig.armTrail.Clear();

            if (active && action == BossPattern.Stomp) DrawStomp();
            else
            {
                front.enabled = waveWake.enabled = false;
                DrawAttackTelegraph(action, warning, active, charge);
            }
            float impactAge = elapsed - WindupSeconds;
            int stamp = boss.StartedTick + CombatRules.Ticks(boss.AttackTiming.Windup, delta);
            if (active && AcceptEvent(stamp, impactAge, .19f, ref impactStamp))
                PlayBodyImpact(action);

            bool beam = action == BossPattern.CoreBeam;
            DrawBeams(beam && active, beam && warning, charge);
            DrawRadialStones(boss.Pattern == BossPattern.Stomp && (active || state == BossState.Recovery), elapsed);
            bool cast = warning && action is (BossPattern.LivingFragments or BossPattern.StoneArmor);
            if (cast)
            {
                float radius = Mathf.Lerp(2.8f, 1.45f, charge);
                Ring(castSigil, boss.MotionOrigin + Vector3.up * .054f, boss.MotionRotation, radius * .76f, radius,
                    360, action == BossPattern.StoneArmor ? Warning : Mineral, .32f + .28f * charge, .7f);
            }
            else castSigil.enabled = false;
        }

        private void DrawHazardTelegraph(MeshRenderer renderer, MonolithHazard hazard, float progress, bool active, bool visible)
        {
            if (!visible)
            {
                renderer.enabled = false;
                return;
            }
            var volume = hazard.Volume;
            var mark = hazard.Kind switch
            {
                MonolithHazardKind.Pillar => GroundMark.Pillar,
                MonolithHazardKind.Granite => GroundMark.Granite,
                _ => GroundMark.Impact
            };
            bool box = volume.Shape == ElementalShape.Box;
            var halfSize = (box ? volume.Size : Vector2.one * volume.Size.x) * .5f;
            DrawTelegraph(renderer, volume.Origin, volume.Rotation, halfSize, progress, active, mark, box: box);
        }

        private void DrawAttackTelegraph(BossPattern action, bool warning, bool active, float progress)
        {
            if (!warning && !active)
            {
                attackTelegraph.enabled = false;
                return;
            }

            var center = boss.MotionOrigin;
            float radius = boss.Attack.Range;
            float arc = 360;
            GroundMark mark;
            switch (action)
            {
                case BossPattern.Punch:
                case BossPattern.Sweep:
                    arc = boss.Attack.Arc;
                    mark = action == BossPattern.Sweep ? GroundMark.Sweep : GroundMark.Granite;
                    break;
                case BossPattern.DoubleSlam:
                    center = boss.MotionDestination;
                    mark = GroundMark.Impact;
                    break;
                case BossPattern.Stomp:
                    arc = boss.MonolithWaveArc;
                    mark = GroundMark.Stomp;
                    break;
                case BossPattern.CoreBeam when warning:
                    radius = Data.Beam.Range + Vector3.ProjectOnPlane(
                        MonolithCombat.BeamOrigin(center, boss.MotionRotation) - center, Vector3.up).magnitude;
                    mark = GroundMark.Beam;
                    break;
                default:
                    attackTelegraph.enabled = false;
                    return;
            }
            DrawTelegraph(attackTelegraph, center, boss.MotionRotation, Vector2.one * radius, progress, active, mark, arc);
        }

        private void DrawTelegraph(MeshRenderer renderer, Vector3 center, Quaternion rotation, Vector2 halfSize,
            float progress, bool active, GroundMark mark, float arc = 360, float innerRadius = 0, bool box = false)
        {
            renderer.enabled = halfSize.x > innerRadius && halfSize.y > 0;
            if (!renderer.enabled) return;
            float halfArc = arc * .5f * Mathf.Deg2Rad;
            renderer.transform.SetPositionAndRotation(center + Vector3.up * .068f, rotation);
            renderer.transform.localScale = new Vector3(halfSize.x * 2, 1, halfSize.y * 2);
            paint.Clear();
            paint.SetVector(Footprint, new Vector4(halfSize.x, halfSize.y, Mathf.Sin(halfArc), Mathf.Cos(halfArc)));
            paint.SetVector(Telegraph, new Vector4(active ? 1 : progress, active ? 1 : 0, innerRadius, box ? 1 : 0));
            paint.SetFloat(Glyph, (float)mark);
            paint.SetFloat(Motion, reduced ? 0 : 1);
            renderer.SetPropertyBlock(paint);
        }

        private void DrawHazardVeins(int index, MonolithHazard hazard, float age, float progress)
        {
            var renderer = hazardVeins[index];
            renderer.enabled = age < .58f;
            if (!renderer.enabled) return;
            var volume = hazard.Volume;
            bool box = volume.Shape == ElementalShape.Box;
            float flash = 1 - Mathf.Clamp01(age / .58f);
            Vector3 scale = new(volume.Size.x * .94f, 1, box ? volume.Size.y : volume.Size.x * .91f);
            var rotation = box ? volume.Rotation : volume.Rotation * Quaternion.Euler(0, 49 * index + 23, 0);
            MeshAt(renderer, volume.Origin + Vector3.up * .037f, rotation, scale, age < 0 ? Deep : Mineral,
                Mathf.Lerp(.22f, .65f, progress) * flash, (age < 0 ? .8f : 2.15f) * intensity, Mathf.SmoothStep(.06f, 1, progress));
        }

        private void PrepareFractures()
        {
            for (int lane = 0; lane < fractureLanes.Length; lane++)
            {
                var root = fractureLanes[lane] = new GameObject("Fracture eruption").transform;
                root.SetParent(rig.transform, false);
                root.gameObject.SetActive(false);
                propInstances.Add(root.gameObject);
                furrows[lane] = Instantiate(fracturePrefab, root).transform;
                for (int i = 0; i < FractureStonesPerLane; i++)
                {
                    var stone = fractureStones[lane, i] = Instantiate(granitePrefab, root).transform;
                    foreach (var renderer in stone.GetComponentsInChildren<MeshRenderer>(true))
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        private void DrawFracture(int lane, ElementalVolume volume, float age)
        {
            var root = fractureLanes[lane];
            bool visible = age >= 0 && age < FractureVisualSeconds;
            root.gameObject.SetActive(visible);
            if (!visible) return;
            root.SetPositionAndRotation(volume.Origin, volume.Rotation);

            float closing = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.42f, FractureVisualSeconds, age));
            var scar = furrows[lane];
            scar.localPosition = Vector3.up * (.012f - .12f * closing);
            scar.localScale = new Vector3(volume.Size.x * Mathf.SmoothStep(.66f, 1, Mathf.Clamp01(age / .09f)), 1, volume.Size.y);

            int count = Mathf.Clamp(Mathf.CeilToInt(volume.Size.y / 3.4f), 1, FractureStonesPerLane);
            for (int i = 0; i < FractureStonesPerLane; i++)
            {
                var stone = fractureStones[lane, i];
                float along = (i + .5f) / count;
                float localAge = age - along * .14f;
                bool emerged = i < count && localAge >= 0 && localAge < .64f;
                stone.gameObject.SetActive(emerged);
                if (!emerged) continue;

                // Stagger the uplift outwards from the slam, using the replicated footprint for placement.
                float side = ((lane + i) & 1) == 0 ? -1 : 1;
                float variation = ((lane * 3 + i * 7) % 5) * .25f;
                float rise = Mathf.SmoothStep(0, 1, Mathf.Clamp01(localAge / .16f));
                float sink = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.28f, .64f, localAge));
                float height = Mathf.Lerp(.46f, .86f, variation) * (reduced ? .72f : 1);
                float width = Mathf.Lerp(.46f, .68f, variation);
                stone.localPosition = new Vector3(side * volume.Size.x * Mathf.Lerp(.17f, .20f, variation),
                    -.38f * (1 - rise) - .65f * sink, (along - .5f) * volume.Size.y);
                stone.localRotation = Quaternion.Euler(-12 + variation * 24, side * (18 + 29 * variation),
                    -side * (17 + 13 * variation));
                stone.localScale = new Vector3(width, height * Mathf.Lerp(.2f, 1, rise) * (1 - .82f * sink), width * .84f);
            }
        }

        private void DrawThrow(int index, ElementalVolume volume, float age, float progress)
        {
            var projectile = projectiles[index];
            var trail = projectileTrails[index];
            if (!projectile.activeSelf) MonolithVfxRig.ClearTrail(trail);
            projectile.SetActive(true);
            Vector3 side = boss.MotionRotation * Vector3.right * ((index - 1) * 1.34f);
            Vector3 start = boss.MotionOrigin + boss.MotionRotation * projectileReleaseOffset + side;
            int flightTicks = CombatRules.Ticks(Data.ThrowFlight, delta);
            float flightSeconds = flightTicks * delta;
            float flight = 1 + age / flightSeconds;
            var ground = GroundPoint(boss.MotionOrigin + boss.MotionRotation * new Vector3(.67f, 0, 1.51f) + side);
            if (index == 1 && AcceptEvent(boss.StartedTick, Age(boss.StartedTick) - .16f, .24f, ref extractionStamp))
            {
                sound?.Play(Cue.RockExtract, ground, .69f, 48);
                Burst(ground, 1.6f, 1.2f, .62f, Deep, boss.MotionRotation);
                GroundDebris(ground, 1.4f, 3.6f, 13);
            }
            if (index == 1 && AcceptEvent(volume.StartTick - flightTicks, age + flightSeconds, .19f, ref throwStamp))
            {
                sound?.Play(Cue.RockRelease, start, .84f, 39);
                Vector3 direction = (volume.Origin - start).normalized;
                Emit(rig.sparks, start, direction * 2.7f, 1.9f, .09f, .33f, .14f, 9, Mineral);
                Emit(rig.chips, start, direction * 1.4f, 1.7f, .23f, .44f, .12f, 5, Slate);
            }

            float lift = Mathf.SmoothStep(0, 1, Mathf.Clamp01(1 + (age + flightSeconds) / Mathf.Max(delta, WindupSeconds - flightSeconds)));
            Vector3 position = flight < 0
                ? Vector3.Lerp(ground - Vector3.up * .55f, rightFist.position + side, lift)
                : MonolithCombat.Flight(start, volume.Origin + Vector3.up * .53f, Data.ThrowHeight, flight);
            projectile.transform.SetPositionAndRotation(position, boss.MotionRotation *
                Quaternion.Euler(Mathf.Max(0, flight) * 380, progress * 73, flight < 0 ? -15 : 20));
            trail.transform.position = position;
            trail.emitting = flight >= 0 && !reduced;
        }

        private void HideThrow(int index)
        {
            if (!projectiles[index].activeSelf) return;
            projectiles[index].SetActive(false);
            MonolithVfxRig.ClearTrail(projectileTrails[index]);
        }

        private void PlayHazardImpact(MonolithHazard hazard)
        {
            var volume = hazard.Volume;
            float radius = volume.Size.x * .5f;
            if (hazard.Kind == MonolithHazardKind.Fracture)
            {
                sound?.Queue(Cluster.Fracture, Cue.EarthFracture, volume.Origin, .92f);
                Vector3 path = volume.Rotation * Vector3.forward;
                for (int i = -1; i <= 1; i++)
                    GroundDebris(volume.Origin + path * (i * volume.Size.y * .31f), .72f, 4.8f, 5);
            }
            else
            {
                bool heavy = hazard.Kind == MonolithHazardKind.Impact;
                switch (hazard.Kind)
                {
                    case MonolithHazardKind.Impact:
                        sound?.Queue(Cluster.BoulderLanding, Cue.BoulderLanding, volume.Origin, .93f);
                        break;
                    case MonolithHazardKind.Pillar:
                        sound?.Queue(Cluster.ColumnRise, Cue.PillarRise, volume.Origin, .66f, .90f);
                        break;
                    default:
                        sound?.Queue(Cluster.Granite, Cue.PillarRise, volume.Origin, .54f, 1.23f);
                        break;
                }
                Burst(volume.Origin, radius * (heavy ? 1.25f : 1.17f), heavy ? 2.55f : 1.45f,
                    heavy ? .69f : .50f, heavy ? Ice : Mineral, volume.Rotation, cracks: heavy);
                GroundDebris(volume.Origin, radius, heavy ? 6.3f : 4.2f, heavy ? 24 : 9);
            }
        }

        private void DrawStomp()
        {
            int elapsed = boss.VisualElapsedTicks;
            float radius = GuardianRules.WaveRadius(boss.Definition, elapsed, delta, boss.Step, boss.AttackTiming);
            float previous = GuardianRules.WaveRadius(boss.Definition, elapsed - 1, delta, boss.Step, boss.AttackTiming);
            float halfWidth = boss.Definition.WaveThickness * .5f;
            float inner = Mathf.Max(0, previous - halfWidth);
            float outer = radius + halfWidth;
            float arc = boss.MonolithWaveArc;
            Color tint = boss.Step == 0 ? Mineral : Ice;
            DrawTelegraph(attackTelegraph, boss.MotionOrigin, boss.MotionRotation, Vector2.one * outer,
                1, true, GroundMark.Stomp, arc, inner);
            Ring(front, boss.MotionOrigin + Vector3.up * .032f, boss.MotionRotation, inner, outer, arc, tint, .72f, 2.06f * intensity);
            Ring(waveWake, boss.MotionOrigin + Vector3.up * .075f, boss.MotionRotation, Mathf.Max(0, inner - .36f),
                inner + .12f, arc, Deep, .35f, 1.3f * intensity);
        }

        private void DrawRadialStones(bool active, float elapsed)
        {
            if (active && radialStoneStamp != boss.StartedTick)
            {
                radialStoneStamp = boss.StartedTick;
                for (int i = 0; i < radialStones.Length; i++)
                {
                    int ring = i / RadialStonesPerRing;
                    var facing = boss.MotionRotation * Quaternion.Euler(0, RadialStoneAngle(i), 0);
                    float radius = Mathf.Lerp(boss.Definition.WaveStartRadius, boss.Definition.Stomp.Range, RadialStoneFraction(ring));
                    Vector3 point = boss.MotionOrigin + facing * (Vector3.forward * radius);
                    radialStoneGrounded[i] = boss.TryMonolithStoneGround(point, out radialStoneCenters[i]);
                }
            }
            DrawRadialStoneRise(active, active ? elapsed - WindupSeconds : 0,
                active ? CombatRules.Ticks(boss.AttackTiming.Active, delta) * delta : 0);
        }

        private static float RadialStoneFraction(int ring) => (ring + 1f) / (RadialStoneRings + 1);
        private static float RadialStoneAngle(int index) =>
            (index % RadialStonesPerRing) * (360f / RadialStonesPerRing) + (index / RadialStonesPerRing) * 13;

        private void DrawRadialStoneRise(bool active, float elapsed, float travelTime)
        {
            for (int i = 0; i < radialStones.Length; i++)
            {
                float age = elapsed - travelTime * RadialStoneFraction(i / RadialStonesPerRing);
                bool visible = active && radialStoneGrounded[i] && age is >= 0 and < .48f;
                var stone = radialStones[i];
                if (stone.activeSelf != visible) stone.SetActive(visible);
                if (!visible) continue;

                float rise = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .11f, age));
                float sink = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.18f, .48f, age));
                var rotation = Quaternion.Euler((i & 1) == 0 ? -24 : 19, RadialStoneAngle(i) + 17, (i % 3 - 1) * 16);
                float height = (reduced ? .58f : .95f) * Mathf.Lerp(.17f, 1, rise) * (1 - .8f * sink);
                stone.transform.SetPositionAndRotation(radialStoneCenters[i] + Vector3.up * (-.31f * (1 - rise) - .41f * sink), rotation);
                stone.transform.localScale = new Vector3(.72f, height, .63f);
            }
        }

        private void PlayBodyImpact(BossPattern action)
        {
            var origin = boss.MotionOrigin;
            var rotation = boss.MotionRotation;
            switch (action)
            {
                case BossPattern.Punch:
                    var fist = GroundPoint(rightFist.position);
                    sound?.Play(Cue.GraniteStrike, fist, .91f, 40, boss.Step % 2 == 0 ? .94f : 1.05f);
                    Burst(fist, 1.8f, 1.8f, .61f, Mineral, rotation);
                    GroundDebris(fist, 1.49f, 5.5f, 15);
                    break;
                case BossPattern.Sweep:
                    sound?.Play(Cue.StoneSweep, rightFist.position, .85f, 42, boss.Step % 2 == 0 ? 1 : .89f);
                    for (int i = -1; i <= 1; i++)
                    {
                        var direction = rotation * Quaternion.Euler(0, i * boss.Attack.Arc * .29f, 0) * Vector3.forward;
                        GroundDebris(origin + direction * (boss.Attack.Range * .66f), .76f, 3.9f, 5);
                    }
                    break;
                case BossPattern.Stomp:
                    bool secondRadial = boss.Pattern == BossPattern.Stomp && boss.Step == 1;
                    var foot = GroundPoint(secondRadial ? leftFoot.position : rightFoot.position);
                    sound?.Play(Cue.GroundShock, foot, .91f, 36, boss.Pattern == BossPattern.SectorStomp ? 1.11f : .91f);
                    GroundDebris(foot, 1.47f, 4.2f, boss.Step == 0 ? 12 : 18);
                    break;
                case BossPattern.DoubleSlam:
                    bool final = boss.Step == boss.StrikeCount - 1;
                    var impact = boss.MotionDestination;
                    sound?.Play(Cue.GroundShock, impact, final ? 1 : .86f, 32, final ? .76f : .91f);
                    GroundDebris(GroundPoint((leftFist.position + rightFist.position) * .5f), .9f, 4.9f, 9);
                    Burst(impact, boss.Attack.Range * (final ? 1.22f : 1.04f), final ? 2.8f : 1.85f,
                        final ? .81f : .59f, final ? Ice : Mineral, rotation);
                    GroundDebris(impact, boss.Attack.Range, final ? 7.2f : 5.2f, final ? 26 : 16);
                    break;
                case BossPattern.CoreBeam:
                    sound?.Play(Cue.CorePulse, CorePoint, .96f, 31, .92f);
                    Emit(rig.sparks, CorePoint, body.forward * 2.6f, 3.3f, .22f, .45f, .18f, 18, Ice);
                    break;
            }
        }

        private Vector3 GroundPoint(Vector3 point)
        {
            point.y = boss.MotionOrigin.y;
            return point;
        }

        private void DrawBeams(bool active, bool warning, float charge)
        {
            var lengths = boss.MonolithBeamLengths;
            if (!boss.HasStateAuthority && active)
            {
                var snapshots = new NetworkBehaviourBufferInterpolator(boss);
                if (snapshots.Valid) lengths = snapshots.Vector4(nameof(BossController.MonolithBeamLengths));
            }

            var rotation = active ? boss.transform.rotation : boss.MotionRotation;
            var camera = active && !reduced ? Camera.main : null;
            bool allowRefraction = active && !reduced && (camera != null && camera.TryGetComponent<UniversalAdditionalCameraData>(out var cameraData)
                ? cameraData.requiresColorTexture
                : GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp && urp.supportsCameraOpaqueTexture);
            for (int direction = 0; direction < beams.Length; direction++)
                DrawBeam(beams[direction], MonolithCombat.BeamFacing(rotation, direction), lengths[direction],
                    direction == 0, active, warning, charge, allowRefraction);
        }

        private void DrawBeam(BeamView beam, Quaternion rotation, float length, bool front, bool active, bool warning, float charge, bool allowRefraction)
        {
            beam.HitsSurface = false;
            if (!active || boss.State != BossState.Attacking || length < .1f)
            {
                beam.Body.enabled = beam.Heart.enabled = beam.Refraction.enabled = beam.Emitter.enabled = false;
                foreach (var arc in beam.Arcs) arc.enabled = false;
                beam.NextContact = 0;
                if (warning)
                {
                    Vector3 mount = MonolithCombat.BeamOrigin(boss.MotionOrigin, rotation);
                    Connect(beam.Emitter, mount, mount + MonolithCombat.BeamDirection(rotation) * Mathf.Lerp(.38f, 2.3f, charge),
                        .13f, Ice, Mathf.Lerp(.2f, .76f, charge), 1.35f);
                }
                return;
            }
            Vector3 from = MonolithCombat.BeamOrigin(boss.MotionOrigin, rotation);
            Vector3 to = from + MonolithCombat.BeamDirection(rotation) * length;
            Vector3 segment = to - from;
            float radius = Data.BeamHalfWidth;
            float pulse = reduced ? .88f : .88f + .12f * Mathf.Sin(clock * 29);
            Connect(beam.Body, from, to, radius, Mineral, .73f, 1.55f * pulse);
            Connect(beam.Heart, from, to, radius * .29f, Ice, .96f, 2.35f * pulse);
            // Join the animated crystal to the fixed, cover-tested beam path.
            Vector3 socket = front ? CorePoint : from - rotation * Vector3.forward * .38f;
            Connect(beam.Emitter, socket, from + segment.normalized * Mathf.Min(.24f, segment.magnitude),
                radius * .24f, Ice, .90f, 2.27f * pulse);
            if (allowRefraction) Connect(beam.Refraction, from, to, radius * 1.12f, Mineral, .6f, pulse);
            else beam.Refraction.enabled = false;
            if (!reduced) DrawBeamArcs(beam, from, segment, radius);
            else foreach (var arc in beam.Arcs) arc.enabled = false;

            beam.HitsSurface = length < Data.Beam.Range - .05f;
            if (!beam.HitsSurface) return;
            beam.Contact = to;
            if (clock < beam.NextContact) return;
            beam.NextContact = clock + .068f;
            sound?.Queue(Cluster.BeamContact, Cue.BossHit, to, .33f, 1.29f);
            Vector3 rebound = -segment.normalized;
            Emit(rig.sparks, to + rebound * .045f, rebound * 2.9f, 3.2f, .09f, .31f, .16f, 6, Ice);
            Emit(rig.chips, to + rebound * .065f, rebound * 1.3f, 2.6f, .13f, .46f, .12f, 3, Slate);
            Emit(rig.dust, to + rebound * .07f, rebound * .6f, 1.0f, .09f, .58f, .30f, 2, Clay);
        }

        private void DrawBeamArcs(BeamView beam, Vector3 from, Vector3 segment, float radius)
        {
            Vector3 right = Vector3.Cross(Vector3.up, segment.normalized).normalized;
            Vector3 up = Vector3.Cross(segment.normalized, right);
            for (int strand = 0; strand < beam.Arcs.Length; strand++)
            {
                var line = beam.Arcs[strand];
                line.enabled = true;
                line.startColor = new Color(.26f, 1, .89f, .82f);
                line.endColor = Ice;
                for (int i = 0; i < line.positionCount; i++)
                {
                    float t = i / (line.positionCount - 1f);
                    float phase = t * (14 + 6 * strand) - clock * (14 - 4 * strand) + strand * 2.1f;
                    float thickness = radius * Mathf.Sin(Mathf.PI * t) * (.62f + .25f * Mathf.Sin(clock * 35 + i * 7.4f));
                    line.SetPosition(i, from + segment * t + (right * Mathf.Cos(phase) + up * Mathf.Sin(phase)) * thickness);
                }
            }
        }

        private sealed class BeamView
        {
            internal readonly MeshRenderer Body, Heart, Emitter, Refraction;
            internal readonly LineRenderer[] Arcs = new LineRenderer[2];
            internal Vector3 Contact;
            internal float NextContact;
            internal bool HitsSurface;

            internal BeamView(MeshRenderer body, MeshRenderer heart, MeshRenderer emitter, MeshRenderer refraction)
            {
                Body = body;
                Heart = heart;
                Emitter = emitter;
                Refraction = refraction;
            }
        }
    }
}

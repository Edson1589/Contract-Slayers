using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ContractSlayers
{
    [DefaultExecutionOrder(50)]
    public sealed partial class MonolithMarkers : MonoBehaviour
    {
        [SerializeField] private BossController boss;
        [SerializeField] private Material signal;
        [SerializeField] private GameObject projectilePrefab, granitePrefab, fracturePrefab, armorPrefab, debrisPrefab;
        [SerializeField] private MonolithVfxRig rigPrefab;
        [SerializeField] private Transform body, coreAnchor, leftFist, rightFist, leftFoot, rightFoot;

        private static readonly int Tint = Shader.PropertyToID("_Tint");
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int Control = Shader.PropertyToID("_Control");
        private static readonly Color Mineral = new(.12f, .90f, .73f);
        private static readonly Color Deep = new(.07f, .52f, .51f);
        private static readonly Color Ice = new(.55f, 1, .96f);
        private static readonly Color Warning = new(1, .79f, .23f);
        private static readonly Color Slate = new(.40f, .48f, .55f);
        private static readonly Color Clay = new(.64f, .47f, .29f, .56f);
        private const float DefeatDuration = 2.5f;

        private readonly List<Renderer> effectRenderers = new(90);
        private readonly List<GameObject> propInstances = new(12);
        private readonly System.Random variation = new();
        private readonly BurstSlot[] bursts = new BurstSlot[12];
        private MaterialPropertyBlock paint;
        private MeshRenderer coreCrystal, coreHalo;
        private MonolithVfxRig rig;
        private MeshRenderer[] bodyPieces;
        private bool[] originalBodyVisibility;
        private LineRenderer coreMark;
        private BossState lastState;
        private int attempt, tick, nextBurst;
        private bool showing;
        private float clock, delta, intensity;
        private bool reduced;
        private MonolithCombat Data => boss.Definition.Monolith;
        private Vector3 CorePoint => coreAnchor.position + body.forward * .43f;

        public bool IsConfigured => boss != null && signal != null && rigPrefab != null && rigPrefab.IsConfigured &&
            body != null && coreAnchor != null && leftFist != null && rightFist != null && leftFoot != null && rightFoot != null &&
            projectilePrefab != null && granitePrefab != null && fracturePrefab != null && armorPrefab != null && debrisPrefab != null;

        internal static string Cue(BossController boss)
        {
            var state = boss.VisualState;
            if (state == BossState.PhaseTransition) return "FASE II · NÚCLEO INESTABLE";
            if (boss.MonolithCoreVisuallyExposed) return "NÚCLEO VULNERABLE · APUNTA AL PECHO";
            if (state == BossState.Recovery && boss.Pattern == BossPattern.DoubleSlam && boss.Step == boss.StrikeCount - 1)
                return "RECUPERACIÓN · CONTRAATACA";
            if (state is not (BossState.Preparation or BossState.Attacking))
                return boss.StoneArmored && (state is BossState.Idle or BossState.Approach) ? "ARMADURA PÉTREA · GOLPES PESADOS" :
                    GuardianVisuals.Cue(state, boss.Pattern, boss.Step, boss.StrikeCount);

            return boss.ActionPattern switch
            {
                BossPattern.MonolithThrow => "LANZAMIENTO DE MONOLITO · SAL DEL IMPACTO",
                BossPattern.MonolithColumns => "COLUMNAS DEL MONOLITO · SAL DE LAS MARCAS",
                BossPattern.CoreBeam => "RAYO DEL NÚCLEO · BUSCA COBERTURA",
                BossPattern.LivingFragments => "FRAGMENTOS VIVIENTES · INTERCÉPTALOS",
                BossPattern.EarthFracture => "FRACTURA TERRESTRE · SAL DE LAS GRIETAS",
                BossPattern.StoneArmor => "ARMADURA PÉTREA · GOLPES PESADOS",
                BossPattern.Punch when boss.Pattern is BossPattern.GraniteLine or BossPattern.GraniteSweep => "PUÑO DE GRANITO · SAL DE LA LÍNEA",
                BossPattern.Stomp when boss.MonolithWaveArc < 360 => "PISOTÓN SECTORIAL · SAL DEL ABANICO",
                _ => GuardianVisuals.Cue(state, boss.Pattern, boss.Step, boss.StrikeCount)
            };
        }

        private void LateUpdate()
        {
            if (boss == null || boss.Object == null || !boss.Object.IsValid || !boss.IsMonolith)
            {
                if (showing) Suspend();
                return;
            }
            if (rig == null && !EnsurePool()) return;
            if (!boss.EncounterEnabled || boss.Result is not (AttemptPhase.Combat or AttemptPhase.Victory))
            {
                if (showing) Suspend();
                return;
            }
            if (!showing || attempt != boss.Attempt)
            {
                Suspend();
                showing = true;
                attempt = boss.Attempt;
            }

            delta = boss.Runner.DeltaTime;
            clock = boss.HasStateAuthority ? boss.Runner.LocalRenderTime : boss.Runner.RemoteRenderTime;
            tick = Mathf.FloorToInt(clock / delta + .00001f);
            reduced = UiFeedback.ReducedMotion;
            intensity = boss.Phase == 2 ? 1.18f : 1;
            var state = boss.VisualState;
            float elapsed = Mathf.Max(0, Age(boss.StartedTick));

            if (state != lastState && state is (BossState.PhaseTransition or BossState.Dead))
            {
                ClearTransients();
                ResetActors();
            }

            if (state == BossState.Dead)
            {
                DrawDefeat(elapsed);
            }
            else
            {
                DrawAttacks(state, elapsed);
                DrawArmor(state, elapsed);
                DrawPillars();
                DrawFragments(state, elapsed);
                DrawStatus(state, elapsed);
                DrawCore(state, elapsed);
            }
            DrawBursts();
            lastState = state;
        }

        private bool EnsurePool()
        {
            if (rig != null) return true;
            if (!IsConfigured) return false;
            paint = new MaterialPropertyBlock();
            bodyPieces = body.GetComponentsInChildren<MeshRenderer>(true);
            originalBodyVisibility = new bool[bodyPieces.Length];
            for (int i = 0; i < bodyPieces.Length; i++) originalBodyVisibility[i] = bodyPieces[i].enabled;
            rig = Instantiate(rigPrefab, transform);
            rig.name = "Monolith presentation";
            rig.Clear();
            coreCrystal = MakeMesh("Core crystal", rig.crystal, rig.crystalMaterial);
            coreHalo = MakeMesh("Core halo", rig.shockFront, rig.waveMaterial);
            coreMark = MakeLine("Exposed core diamond", .065f, 4);
            for (int i = 0; i < bursts.Length; i++)
                bursts[i] = new BurstSlot(MakeMesh("Stone impulse", rig.shockFront, rig.waveMaterial),
                    MakeMesh("Terrain fracture", rig.veins, rig.veinMaterial));
            PrepareAttacks();
            PrepareEncounterEffects();
            return true;
        }

        private void ClearTransients()
        {
            rig.Clear();
            foreach (var renderer in effectRenderers) renderer.enabled = false;
            foreach (var prop in propInstances) prop.SetActive(false);
            foreach (var burst in bursts) burst.Duration = 0;
        }

        internal void Suspend()
        {
            if (rig == null) return;
            ClearTransients();
            ResetActors();
            RestoreBody();
            ResetEventStamps();
            lastState = BossState.Idle;
            showing = false;
        }

        private void OnDisable() => Suspend();
        private float Age(int stamp) => clock - stamp * delta;

        public static bool AcceptEvent(int stamp, float age, float window, ref int last)
        {
            if (stamp <= 0 || stamp <= last || age < 0 || age > window) return false;
            last = stamp;
            return true;
        }

        internal bool PlayHit(Vector3 point, Vector3 direction, HunterImpact impact, bool core)
        {
            if (!EnsurePool()) return false;
            bool heavy = impact >= HunterImpact.Heavy;
            Emit(rig.chips, point, direction * 1.65f, 1.15f, .12f, .46f, .13f, heavy ? 9 : 4, Slate);
            Emit(rig.sparks, point, direction * 2, 2.8f, .04f, .29f, core ? .20f : .10f,
                core ? 15 : heavy ? 8 : 3, core ? Ice : Warning);
            if (core)
            {
                coreHitUntil = Time.time + .23f;
                Emit(rig.sparks, point, Vector3.up * 1.1f, 2.3f, .09f, .32f, .15f, 7, Mineral);
            }
            return true;
        }

        internal bool PlayDefense(Vector3 point, Vector3 direction, DamageOutcome outcome)
        {
            if (!EnsurePool()) return false;
            bool parried = outcome == DamageOutcome.Parried;
            Emit(rig.sparks, point, direction * 2.8f, parried ? 4.0f : 2.25f, .045f, .27f, .12f,
                parried ? 15 : 6, parried ? Ice : Warning);
            Emit(rig.chips, point, direction * .8f + Vector3.up, 1.25f, .11f, .39f, .10f,
                outcome == DamageOutcome.GuardBroken ? 9 : 3, Slate);
            return true;
        }

        private MeshRenderer MakeMesh(string label, Mesh mesh, Material material)
        {
            var go = new GameObject(label);
            go.transform.SetParent(rig.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            ConfigureRenderer(renderer);
            return renderer;
        }

        private LineRenderer MakeLine(string label, float width, int points, bool closed = true)
        {
            var go = new GameObject(label);
            go.transform.SetParent(rig.transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.widthMultiplier = width;
            line.positionCount = points;
            line.loop = closed;
            line.sharedMaterial = signal;
            ConfigureRenderer(line);
            return line;
        }

        private void ConfigureRenderer(Renderer renderer)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            renderer.enabled = false;
            effectRenderers.Add(renderer);
        }

        private GameObject MakeProp(GameObject prefab)
        {
            var instance = Instantiate(prefab, rig.transform);
            instance.SetActive(false);
            propInstances.Add(instance);
            return instance;
        }

        private void Paint(Renderer renderer, Color tint, float alpha, float gain, float parameter = 1, float arc = 360)
        {
            paint.Clear();
            paint.SetColor(Tint, tint);
            paint.SetVector(Control, new Vector4(alpha, gain, parameter, arc));
            renderer.SetPropertyBlock(paint);
        }

        private void PaintLine(LineRenderer line, Color color)
        {
            paint.Clear();
            paint.SetColor(BaseColor, color);
            line.SetPropertyBlock(paint);
        }

        private void MeshAt(MeshRenderer renderer, Vector3 center, Quaternion rotation, Vector3 scale,
            Color tint, float alpha, float gain, float parameter = 1)
        {
            renderer.enabled = true;
            renderer.transform.SetPositionAndRotation(center, rotation);
            renderer.transform.localScale = scale;
            Paint(renderer, tint, alpha, gain, parameter);
        }

        private void Ring(MeshRenderer renderer, Vector3 center, Quaternion rotation, float inner, float outer,
            float arc, Color tint, float opacity, float glow)
        {
            renderer.enabled = outer > .025f && opacity > .01f;
            if (!renderer.enabled) return;
            renderer.transform.SetPositionAndRotation(center, rotation);
            renderer.transform.localScale = new Vector3(outer, 1, outer);
            Paint(renderer, tint, opacity, glow, Mathf.Clamp(inner / outer, 0, .999f), arc);
        }

        private bool Connect(MeshRenderer renderer, Vector3 from, Vector3 to, float width,
            Color tint, float opacity, float gain)
        {
            Vector3 vector = to - from;
            float length = vector.magnitude;
            renderer.enabled = length > .03f;
            if (!renderer.enabled) return false;
            MeshAt(renderer, from, Quaternion.FromToRotation(Vector3.up, vector / length),
                new Vector3(width, length, width), tint, opacity, gain);
            return true;
        }

        private void Burst(Vector3 position, float radius, float power, float duration, Color color,
            Quaternion rotation, float arc = 360, bool cracks = true)
        {
            var effect = bursts[nextBurst];
            nextBurst = (nextBurst + 1) % bursts.Length;
            effect.Origin = position;
            effect.Rotation = rotation;
            effect.Radius = radius;
            effect.Power = power * intensity;
            effect.Duration = duration;
            effect.Start = clock;
            effect.Color = color;
            effect.Arc = arc;
            effect.HasCracks = cracks;
        }

        private void DrawBursts()
        {
            foreach (var effect in bursts)
            {
                float age = clock - effect.Start;
                bool visible = effect.Duration > 0 && age >= 0 && age < effect.Duration;
                if (!visible)
                {
                    effect.Front.enabled = effect.Cracks.enabled = false;
                    continue;
                }
                float progress = age / effect.Duration;
                float opacity = (1 - progress) * Mathf.Clamp01(age * 48 + .36f);
                float reach = effect.Radius * Mathf.Lerp(.20f, 1, 1 - (1 - progress) * (1 - progress));
                Ring(effect.Front, effect.Origin + Vector3.up * .044f, effect.Rotation, reach * .74f,
                    reach, effect.Arc, effect.Color, opacity * .68f, effect.Power);
                effect.Cracks.enabled = effect.HasCracks && progress < .94f;
                if (effect.Cracks.enabled)
                    MeshAt(effect.Cracks, effect.Origin + Vector3.up * .027f, effect.Rotation,
                        new Vector3(effect.Radius * 1.5f, 1, effect.Radius * 1.66f),
                        effect.Color, opacity * .68f, effect.Power * .8f, Mathf.Clamp01(progress * 3.4f + .18f));
            }
        }

        private void GroundDebris(Vector3 point, float radius, float force, int count)
        {
            Vector3 raised = point + Vector3.up * .12f;
            Emit(rig.dust, raised, Vector3.up * .7f, force * .62f, radius * .29f, .73f, radius * .43f, count, Clay);
            Emit(rig.chips, raised, Vector3.up * (force * .55f), force, radius * .3f, .64f, radius * .16f, count, Slate);
            Emit(rig.sparks, raised, Vector3.up * (force * .7f), force * .85f, radius * .17f, .43f, .13f, count / 2, Mineral);
        }

        private void Emit(ParticleSystem particles, Vector3 origin, Vector3 direction, float scatter, float radius,
            float lifetime, float size, int count, Color tint)
        {
            count = reduced || UiFeedback.ReducedMotion ? Mathf.Max(1, count / 3) : count;
            for (int i = 0; i < count; i++)
            {
                float angle = RandomRange(0, Mathf.PI * 2);
                var outward = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
                particles.Emit(new ParticleSystem.EmitParams
                {
                    position = origin + outward * RandomRange(0, radius),
                    velocity = direction + (outward + Vector3.up * RandomRange(-.24f, .56f)) * RandomRange(.18f, scatter),
                    startColor = tint,
                    startSize = size * RandomRange(.57f, 1.30f),
                    startLifetime = lifetime * RandomRange(.64f, 1.04f),
                    rotation = RandomRange(-180, 180),
                    angularVelocity = RandomRange(-135, 135)
                }, 1);
            }
        }

        private float RandomRange(float min, float max) => min + (float)variation.NextDouble() * (max - min);

        private sealed class BurstSlot
        {
            internal readonly MeshRenderer Front, Cracks;
            internal Vector3 Origin;
            internal Quaternion Rotation;
            internal float Radius, Power, Start, Duration, Arc;
            internal Color Color;
            internal bool HasCracks;

            internal BurstSlot(MeshRenderer front, MeshRenderer cracks)
            {
                Front = front;
                Cracks = cracks;
            }
        }
    }
}

using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ContractSlayers
{
    [DefaultExecutionOrder(80), DisallowMultipleComponent]
    public sealed partial class CryptMarkers : MonoBehaviour
    {
        [SerializeField] private BossController boss;
        [SerializeField] private Renderer[] body;
        [SerializeField] private GameObject echo;
        [SerializeField] private GameObject soul;
        [SerializeField] private GameObject[] hands;
        [SerializeField] private GameObject debris;
        [SerializeField] private CryptVfxRig vfxPrefab;
        [SerializeField] private Transform axe, helm, chest, axeEdge, axeHeel, castingPalm;

        private static readonly Color Shadow = new(.042f, .014f, .08f);
        private static readonly Color Violet = new(.30f, .072f, .65f);
        private static readonly Color Lilac = new(.96f, .71f, 1.85f);
        private static readonly Color Soul = new(.56f, .83f, 1.55f);
        private static readonly Color Danger = new(1f, .48f, .23f);
        private static readonly Color Arrival = new(.36f, .89f, .91f);
        private static readonly Color Ivory = new(.82f, .68f, .47f);
        private const int HunterCapacity = 4;
        private const int BurstCapacity = 24;

        private static readonly int Tint = Shader.PropertyToID("_Tint");
        private static readonly int Core = Shader.PropertyToID("_Core");
        private static readonly int Fade = Shader.PropertyToID("_Fade");
        private static readonly int Progress = Shader.PropertyToID("_Progress");
        private static readonly int Mode = Shader.PropertyToID("_Mode");
        private static readonly int Reveal = Shader.PropertyToID("_Reveal");
        private static readonly int Height = Shader.PropertyToID("_CryptHeight");
        private static readonly int Refract = Shader.PropertyToID("_Refract");

        private enum Surface { Ribbon, Seal, Fissure, Veil, Eye }

        private readonly List<Layer> layers = new(100);
        private readonly Burst[] bursts = new Burst[BurstCapacity];
        private readonly System.Random noise = new();
        private MaterialPropertyBlock properties;
        private CryptVfxRig rig;
        private CryptAudio sound;
        private BodyLook bossLook;
        private Layer[] burstLayers;
        private TrailRenderer blade, heel;
        private float clock, delta;
        private int tick, frame, burstCursor, attempt, deathStamp, collapseStamp;
        private bool wasActive, won, illuminate;
        private float phasePower;
        private float Intensity => 1 + phasePower * .32f;
        private Vector3 Ground => transform.position;
        private Quaternion Facing => transform.rotation;

        public bool IsConfigured => vfxPrefab != null && vfxPrefab.IsConfigured && boss != null &&
            axe != null && axeEdge != null && axeHeel != null && castingPalm != null &&
            helm != null && chest != null && body != null && body.Length > 0 &&
            echo != null && soul != null && debris != null && hands != null && hands.Length > 0;

        private sealed class Layer
        {
            internal readonly MeshFilter Mesh;
            internal readonly MeshRenderer Renderer;
            internal int Frame;
            internal Layer(GameObject node, Material material)
            {
                Mesh = node.AddComponent<MeshFilter>();
                Renderer = node.AddComponent<MeshRenderer>();
                Renderer.sharedMaterial = material;
                Renderer.shadowCastingMode = ShadowCastingMode.Off;
                Renderer.receiveShadows = false;
                Renderer.lightProbeUsage = LightProbeUsage.Off;
                Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                Renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                Renderer.enabled = false;
            }
        }

        private readonly struct Burst
        {
            internal readonly Mesh Mesh;
            internal readonly Vector3 Origin, From, To, Drift;
            internal readonly Quaternion Rotation;
            internal readonly Surface Style;
            internal readonly Color Accent;
            internal readonly float Opacity, Started, Duration;
            internal Burst(Mesh mesh, Vector3 origin, Quaternion rotation, Vector3 from, Vector3 to,
                Vector3 drift, Surface style, Color accent, float opacity, float started, float duration)
            {
                Mesh = mesh; Origin = origin; Rotation = rotation; From = from; To = to; Drift = drift;
                Style = style; Accent = accent; Opacity = opacity; Started = started; Duration = duration;
            }
        }

        private sealed class BodyLook
        {
            private readonly Renderer[] renderers;
            private readonly Material[][] original, ghost;
            private readonly MaterialPropertyBlock[] originalBlocks;
            private readonly bool[] originalVisibility;
            private bool painted;

            internal BodyLook(Renderer[] renderers, Material spectral)
            {
                this.renderers = renderers;
                original = new Material[renderers.Length][];
                ghost = new Material[renderers.Length][];
                originalBlocks = new MaterialPropertyBlock[renderers.Length];
                originalVisibility = new bool[renderers.Length];
                for (int i = 0; i < renderers.Length; i++)
                {
                    var renderer = renderers[i];
                    original[i] = renderer.sharedMaterials;
                    originalBlocks[i] = new MaterialPropertyBlock();
                    ghost[i] = new Material[original[i].Length];
                    System.Array.Fill(ghost[i], spectral);
                }
            }

            internal void Paint(MaterialPropertyBlock block, bool visible)
            {
                for (int i = 0; i < renderers.Length; i++)
                {
                    var renderer = renderers[i];
                    if (renderer == null) continue;
                    if (!painted)
                    {
                        renderer.GetPropertyBlock(originalBlocks[i]);
                        originalVisibility[i] = renderer.forceRenderingOff;
                        renderer.sharedMaterials = ghost[i];
                    }
                    renderer.forceRenderingOff = !visible || originalVisibility[i];
                    renderer.SetPropertyBlock(block);
                }
                painted = true;
            }

            internal void Restore()
            {
                if (!painted) return;
                for (int i = 0; i < renderers.Length; i++)
                {
                    var renderer = renderers[i];
                    if (renderer == null) continue;
                    renderer.sharedMaterials = original[i];
                    renderer.SetPropertyBlock(originalBlocks[i]);
                    renderer.forceRenderingOff = originalVisibility[i];
                }
                painted = false;
            }
        }

        private void Awake()
        {
            if (!IsConfigured) return;
            TryGetComponent(out sound);
            properties = new MaterialPropertyBlock();
            rig = Instantiate(vfxPrefab, transform, false);
            rig.name = "Crypt combat VFX";
            bossLook = new BodyLook(body, rig.apparition);
            blade = NewTrail("Executioner's axe trail");
            heel = NewTrail("Executioner's second edge trail");
            burstLayers = new Layer[bursts.Length];
            for (int i = 0; i < bursts.Length; i++) burstLayers[i] = NewLayer("Crypt transient");
            WarmAttacks();
            WarmFissures();
            WarmEncounter();
        }

        private void LateUpdate()
        {
            if (rig == null) return;
            if (boss.Object == null || !boss.Object.IsValid)
            {
                sound?.Suspend();
                Clear();
                return;
            }

            delta = boss.Runner.DeltaTime;
            clock = boss.HasStateAuthority ? boss.Runner.LocalRenderTime : boss.Runner.RemoteRenderTime;
            tick = Mathf.FloorToInt(clock / delta);
            frame++;
            growthCount = 0;
            illuminate = false;
            if (attempt != boss.Attempt)
            {
                Clear();
                attempt = boss.Attempt;
                ResetStamps();
            }
            var state = boss.VisualState;
            sound?.BeginFrame(state, tick, delta, chest.position);
            if (boss.Result == AttemptPhase.Victory)
            {
                if (wasActive) Clear();
                won = true;
                DrawDeath();
            }
            else if (boss.EncounterEnabled && boss.Result == AttemptPhase.Combat)
            {
                if (won) Clear();
                wasActive = true;
                DrawPact(state);
                DrawAttacks(state);
                DrawEncounter(state);
            }
            else if (wasActive || won) Clear();
            sound?.EndFrame();

            if (!illuminate && rig.accent.enabled) rig.accent.enabled = false;
            DrawBursts();
            foreach (var layer in layers)
                if (layer.Renderer.enabled && layer.Frame != frame)
                    layer.Renderer.enabled = false;
        }

        private void OnDisable()
        {
            sound?.Suspend();
            if (rig != null) Clear();
        }

        private void Clear()
        {
            if (!wasActive && !won) return;
            wasActive = won = false;
            phasePower = 0;
            foreach (var layer in layers) layer.Renderer.enabled = false;
            System.Array.Clear(bursts, 0, bursts.Length);
            bossLook.Restore();
            ClearTrail(blade);
            ClearTrail(heel);
            rig.accent.enabled = false;
            ClearAttacks();
            ClearEncounter();
            rig.smoke.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            rig.souls.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            rig.sparks.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            rig.bones.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            rig.chips.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void ResetStamps()
        {
            deathStamp = collapseStamp = 0;
            ResetAttackStamps();
            ResetEncounterStamps();
        }

        internal static bool AcceptCue(int eventTick, float age, float window, ref int last)
        {
            if (eventTick <= 0 || eventTick <= last || age < 0) return false;
            last = eventTick;
            return age <= window;
        }

        private float Age(int startedTick) => (tick - startedTick) * delta;
        private int Ticks(float seconds) => CombatRules.Ticks(seconds, delta);

        private GameObject Node(string label)
        {
            var node = new GameObject(label) { layer = gameObject.layer };
            node.transform.SetParent(rig.transform, false);
            return node;
        }

        private GameObject Make(GameObject prefab, string label)
        {
            var node = Instantiate(prefab, rig.transform, false);
            node.name = label;
            node.SetActive(false);
            return node;
        }

        private Layer NewLayer(string label, Material material = null)
        {
            var layer = new Layer(Node(label), material != null ? material : rig.energy);
            layers.Add(layer);
            return layer;
        }

        private TrailRenderer NewTrail(string label)
        {
            var trail = Instantiate(rig.trail, rig.transform, false);
            trail.name = label;
            trail.gameObject.SetActive(true);
            ClearTrail(trail);
            return trail;
        }

        private static void ClearTrail(TrailRenderer trail)
        {
            trail.emitting = false;
            trail.Clear();
        }

        // Imported sockets use positive Z along the shaft and negative Y out of the surface.
        private static Quaternion SurfaceFacing(Transform socket) =>
            Quaternion.LookRotation(-socket.up, socket.forward);

        private static void DriveTrail(TrailRenderer trail, bool visible, Vector3 point, Color color, float width)
        {
            if (!visible) { trail.emitting = false; return; }
            trail.transform.position = point;
            if (trail.emitting) return;
            trail.Clear();
            trail.widthMultiplier = width;
            trail.startColor = color;
            trail.endColor = new Color(color.r * .42f, color.g * .42f, color.b * .65f, 0);
            trail.emitting = true;
        }

        private void Place(Layer slot, Mesh mesh, Vector3 at, Quaternion rotation, Vector3 scale)
        {
            if (slot.Mesh.sharedMesh != mesh) slot.Mesh.sharedMesh = mesh;
            slot.Mesh.transform.SetPositionAndRotation(at, rotation);
            slot.Mesh.transform.localScale = scale;
            slot.Frame = frame;
            if (!slot.Renderer.enabled) slot.Renderer.enabled = true;
        }

        private void Paint(Layer slot, Mesh mesh, Vector3 at, Quaternion rotation, Vector3 scale,
            Surface style, Color accent, float alpha, float progress = 0, Color? tint = null)
        {
            if (alpha <= 0) return;
            Place(slot, mesh, at, rotation, scale);
            properties.Clear();
            properties.SetColor(Tint, tint ?? Shadow);
            properties.SetColor(Core, accent * Intensity);
            properties.SetFloat(Fade, Mathf.Clamp01(alpha));
            properties.SetFloat(Progress, progress);
            properties.SetFloat(Mode, (int)style);
            slot.Renderer.SetPropertyBlock(properties);
        }

        private void SpectralBlock(float ground, float bodyHeight, float opacity, float reveal, Color edge, bool refraction)
        {
            properties.Clear();
            properties.SetColor(Tint, Shadow);
            properties.SetColor(Core, edge);
            properties.SetFloat(Fade, opacity);
            properties.SetFloat(Reveal, Mathf.Clamp01(reveal));
            properties.SetVector(Height, new Vector4(ground, 1f / bodyHeight, 0, 0));
            bool opaque = refraction && !UiFeedback.ReducedMotion &&
                GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp && urp.supportsCameraOpaqueTexture;
            properties.SetFloat(Refract, opaque ? .72f : 0);
        }

        private void Dissolve(BodyLook look, float ground, float bodyHeight, float opacity, float reveal, Color edge,
            bool refraction = false)
        {
            SpectralBlock(ground, bodyHeight, opacity, reveal, edge, refraction);
            look.Paint(properties, reveal > .02f);
        }

        private void AddBurst(Mesh mesh, Vector3 origin, Quaternion rotation, Vector3 from, Vector3 to,
            Surface style, Color accent, float opacity, float duration, Vector3 drift = default)
        {
            bursts[burstCursor] = new Burst(mesh, origin, rotation, from, to, drift,
                style, accent, opacity, clock, duration);
            burstCursor = (burstCursor + 1) % bursts.Length;
        }

        private void DrawBursts()
        {
            for (int i = 0; i < bursts.Length; i++)
            {
                ref var burst = ref bursts[i];
                if (burst.Mesh == null) continue;
                float life = Mathf.Max(0, clock - burst.Started) / burst.Duration;
                if (life >= 1) { burst = default; continue; }
                float ease = 1 - Mathf.Pow(1 - life, 3);
                float alpha = (1 - life) * (.55f + .45f * (1 - life)) * burst.Opacity;
                Paint(burstLayers[i], burst.Mesh, burst.Origin + burst.Drift * ease, burst.Rotation,
                    Vector3.Lerp(burst.From, burst.To, ease), burst.Style, burst.Accent, alpha, life);
            }
        }

        private void Scatter(ParticleSystem system, Vector3 at, Color color, int count, float spread, float speed,
            float lift, Vector2 size, Vector2 lifetime, Vector3 bias = default)
        {
            if (UiFeedback.ReducedMotion || QualitySettings.GetQualityLevel() == 0) count = Mathf.Max(1, count / 2);
            if (!system.isPlaying) system.Play(false);
            for (int i = 0; i < count; i++)
            {
                float angle = Between(0, Mathf.PI * 2);
                var direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                var p = new ParticleSystem.EmitParams
                {
                    position = at + direction * Between(0, spread),
                    velocity = direction * Between(.12f, speed) + Vector3.up * Between(lift * .55f, lift) + bias,
                    startColor = color,
                    startSize = Between(size.x, size.y),
                    startLifetime = Between(lifetime.x, lifetime.y),
                    rotation = Between(-180, 180),
                    angularVelocity = Between(-110, 110)
                };
                system.Emit(p, 1);
            }
        }

        private float Between(float first, float second) => Mathf.Lerp(first, second, (float)noise.NextDouble());

        private void Mist(Vector3 at, int count, float spread, float size)
        {
            Scatter(rig.smoke, at, new Color(.19f, .095f, .29f, .62f), count,
                spread, .65f, 1.2f, new Vector2(size * .48f, size), new Vector2(.8f, 1.65f));
        }

        private void Spirits(Vector3 at, int count, float spread, float lift, Color color)
        {
            Scatter(rig.souls, at, color, count, spread, 1.1f, lift, new Vector2(.075f, .22f), new Vector2(.6f, 1.5f));
        }

        private void Shards(Vector3 at, int count, float speed = 2.6f)
        {
            Scatter(rig.bones, at, Ivory, count, .23f, speed, speed * .8f, new Vector2(.07f, .22f), new Vector2(.46f, .94f));
        }

        private void ArmorChips(Vector3 at, int count, Color color)
        {
            Scatter(rig.chips, at, color, count, .38f, 3.4f, 2.5f,
                new Vector2(.075f, .24f), new Vector2(.48f, .86f));
        }

        private void Sparks(Vector3 at, Color color, int count, float speed = 3.6f, Vector3 direction = default)
        {
            Scatter(rig.sparks, at, color, count, .13f, speed, speed * .55f,
                new Vector2(.045f, .145f), new Vector2(.15f, .48f), direction);
        }

        private void Portal(Vector3 point, float radius, float duration, Color color)
        {
            var scale = new Vector3(radius, 1, radius);
            AddBurst(rig.seal, point + Vector3.up * .075f, Facing, scale * .54f, scale, Surface.Seal, color, .92f, duration);
            AddBurst(rig.veil, point, Facing, new Vector3(radius * .7f, .45f, radius * .7f),
                new Vector3(radius * 1.28f, 1.8f, radius * 1.28f), Surface.Veil, Lilac, .7f, duration);
        }
    }
}

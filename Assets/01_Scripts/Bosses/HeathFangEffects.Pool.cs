using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace ContractSlayers
{
    public sealed partial class HeathFangEffects
    {
        private enum Surface { Cut, Wave, Fissure, Eye, Aura }
        private const int BurstCapacity = 28;
        private const int HunterCapacity = 4;
        private static readonly int Tint = Shader.PropertyToID("_Tint");
        private static readonly int Core = Shader.PropertyToID("_Core");
        private static readonly int Fade = Shader.PropertyToID("_Fade");
        private static readonly int Progress = Shader.PropertyToID("_Progress");
        private static readonly int Phase = Shader.PropertyToID("_Phase");
        private static readonly int Style = Shader.PropertyToID("_Surface");
        private static readonly int Reveal = Shader.PropertyToID("_Reveal");
        private static readonly int Energy = Shader.PropertyToID("_Energy");

        private readonly MeshSlot[] burstSlots = new MeshSlot[BurstCapacity];
        private readonly Burst[] bursts = new Burst[BurstCapacity];
        private readonly MeshSlot[] groundedHunters = new MeshSlot[HunterCapacity];
        private readonly System.Random noise = new System.Random();
        private MaterialPropertyBlock properties;
        private int nextBurst;

        private readonly struct MeshSlot
        {
            internal readonly MeshFilter Filter;
            internal readonly MeshRenderer Renderer;
            internal Transform Transform => Filter.transform;

            internal MeshSlot(GameObject obj, Material material)
            {
                Filter = obj.AddComponent<MeshFilter>();
                Renderer = obj.AddComponent<MeshRenderer>();
                Renderer.sharedMaterial = material;
                Renderer.shadowCastingMode = ShadowCastingMode.Off;
                Renderer.receiveShadows = false;
                Renderer.lightProbeUsage = LightProbeUsage.Off;
                Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                Renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                Renderer.enabled = false;
            }
        }

        private struct Burst
        {
            internal Mesh Mesh;
            internal Material Material;
            internal Vector3 Origin, Scale, Drift;
            internal Quaternion Rotation;
            internal Surface Style;
            internal Color Color, Accent;
            internal float Started, Duration, Alpha;
        }

        private void Warm()
        {
            properties = new MaterialPropertyBlock();
            for (int i = 0; i < burstSlots.Length; i++) burstSlots[i] = CreateMesh("Heath burst", flowMaterial);
            for (int i = 0; i < groundedHunters.Length; i++) groundedHunters[i] = CreateMesh("Heath snare on hunter", flowMaterial);
            mantle = CreateMesh("Shoulder quills", barkMaterial);
            rump = CreateMesh("Haunch quills", barkMaterial);
            mantleVeil = CreateMesh("Mantle sap", flowMaterial);
            chargeVeil = CreateMesh("Gathering sap", flowMaterial);
            leftEye = CreateMesh("Left eye glint", flowMaterial);
            rightEye = CreateMesh("Right eye glint", flowMaterial);
            opening = CreateMesh("Vulnerability accent", flowMaterial);
            tailRibbon = CreateTrail("Tail sweep");
            leftRake = CreateTrail("Left paw rake");
            rightRake = CreateTrail("Right paw rake");
            leftWake = CreateTrail("Left charge wake");
            rightWake = CreateTrail("Right charge wake");
            attackTelegraph = CreateTelegraph("Heath attack telegraph");
            WarmHazards();
        }

        private MeshSlot CreateMesh(string name, Material material) => new MeshSlot(CreateChild(name), material);

        private GameObject CreateChild(string name)
        {
            var child = new GameObject(name) { layer = gameObject.layer };
            child.transform.SetParent(transform, false);
            return child;
        }

        private TrailRenderer CreateTrail(string name)
        {
            var trail = Instantiate(trailPrefab, transform);
            trail.name = name;
            trail.emitting = false;
            return trail;
        }

        private static void DriveTrail(TrailRenderer trail, bool active, Vector3 point, Color color, float width)
        {
            if (!active)
            {
                if (trail.emitting) trail.emitting = false;
                return;
            }
            trail.transform.position = point;
            if (trail.emitting) return;
            trail.Clear();
            trail.widthMultiplier = width;
            trail.startColor = color;
            trail.endColor = new Color(color.r, color.g, color.b, 0);
            trail.emitting = true;
        }

        private static void ClearTrail(TrailRenderer trail)
        {
            trail.emitting = false;
            trail.Clear();
        }

        private void StopMotion()
        {
            ClearTrail(tailRibbon);
            ClearTrail(leftRake);
            ClearTrail(rightRake);
            ClearTrail(leftWake);
            ClearTrail(rightWake);
        }

        private static void Place(MeshSlot slot, Mesh mesh, Vector3 position, Quaternion facing, Vector3 scale)
        {
            if (slot.Filter.sharedMesh != mesh) slot.Filter.sharedMesh = mesh;
            slot.Transform.SetPositionAndRotation(position, facing);
            slot.Transform.localScale = scale;
        }

        private void PaintFlow(MeshSlot slot, Mesh mesh, Vector3 position, Quaternion facing, Vector3 scale, Surface surface,
            Color hue, Color accent, float alpha, float age, float phase)
        {
            Place(slot, mesh, position, facing, scale);
            properties.Clear();
            properties.SetColor(Tint, hue);
            properties.SetColor(Core, accent);
            properties.SetFloat(Fade, alpha);
            properties.SetFloat(Progress, age);
            properties.SetFloat(Phase, phase);
            properties.SetFloat(Style, (float)surface);
            slot.Renderer.SetPropertyBlock(properties);
        }

        private void PaintBark(MeshSlot slot, Mesh mesh, Vector3 position, Quaternion facing, Vector3 scale,
            float reveal, float fade, Color hue, float energy, float phase)
        {
            Place(slot, mesh, position, facing, scale);
            PaintBark(slot.Renderer, reveal, fade, hue, energy, phase);
        }

        private void PaintBark(Renderer renderer, float reveal, float fade, Color hue, float energy, float phase)
        {
            properties.Clear();
            properties.SetColor(Tint, hue);
            properties.SetFloat(Reveal, reveal);
            properties.SetFloat(Fade, fade);
            properties.SetFloat(Energy, energy);
            properties.SetFloat(Phase, phase);
            renderer.SetPropertyBlock(properties);
        }

        private void Ring(Vector3 center, float radius, float duration, Color hue, Color accent, float alpha) =>
            PlaceBurst(wake, flowMaterial, center + Vector3.up * .045f, Quaternion.identity, Vector3.one * radius,
                duration, Surface.Wave, hue, accent, alpha);

        private void Crack(Vector3 center, float radius, float duration, Color hue, Color accent, Quaternion facing) =>
            PlaceBurst(fissure, flowMaterial, center + Vector3.up * .035f, facing, Vector3.one * radius,
                duration, Surface.Fissure, hue, accent, .86f);

        private void PlaceBurst(Mesh mesh, Material material, Vector3 origin, Quaternion facing, Vector3 scale,
            float seconds, Surface surface, Color hue, Color accent, float alpha, Vector3 drift = default)
        {
            int slot = nextBurst;
            for (int i = 0; i < bursts.Length; i++)
            {
                int index = (nextBurst + i) % bursts.Length;
                if (bursts[index].Mesh || burstSlots[index].Renderer.enabled) continue;
                slot = index;
                break;
            }
            nextBurst = (slot + 1) % bursts.Length;
            bursts[slot] = new Burst
            {
                Mesh = mesh, Material = material, Origin = origin, Rotation = facing, Scale = scale, Drift = drift,
                Started = Time.time, Duration = seconds, Style = surface, Color = hue, Accent = accent, Alpha = alpha
            };
        }

        private void PaintBursts()
        {
            float now = Time.time;
            bool reduced = Reduced;
            for (int i = 0; i < bursts.Length; i++)
            {
                ref var burst = ref bursts[i];
                if (!burst.Mesh) continue;
                MeshSlot slot = burstSlots[i];
                float age = (now - burst.Started) / burst.Duration;
                slot.Renderer.enabled = age < 1;
                if (age >= 1)
                {
                    burst = default;
                    continue;
                }
                if (slot.Renderer.sharedMaterial != burst.Material) slot.Renderer.sharedMaterial = burst.Material;
                float alpha = burst.Alpha * (1 - Mathf.SmoothStep(0, 1, (age - .18f) / .82f));
                float phase = reduced ? 0 : clock + i * .63f;
                if (burst.Material == flowMaterial)
                {
                    float scale = burst.Style == Surface.Wave ?
                        Mathf.SmoothStep(reduced ? .76f : .24f, 1, age) : Mathf.SmoothStep(.88f, 1, age);
                    PaintFlow(slot, burst.Mesh, burst.Origin + burst.Drift * age, burst.Rotation, burst.Scale * scale,
                        burst.Style, burst.Color, burst.Accent, alpha, reduced && burst.Style == Surface.Cut ? .44f : age, phase);
                }
                else
                {
                    var scale = burst.Scale;
                    scale.y *= Mathf.SmoothStep(.4f, 1, age * 6);
                    PaintBark(slot, burst.Mesh, burst.Origin, burst.Rotation, scale,
                        Mathf.SmoothStep(.25f, 1.14f, age * 5), alpha, burst.Color, .5f, phase);
                }
            }
        }

        private Vector3 Jitter() => new Vector3(Scatter(), Scatter(), Scatter());
        private float Scatter() => (float)noise.NextDouble() * 2 - 1;

        private void Spray(ParticleSystem system, Vector3 point, Vector3 direction, Color color, float size, float lifetime, int count)
        {
            bool reduced = Reduced;
            if (reduced) count = Mathf.Min(count, 2);
            if (!system.isPlaying) system.Play(false);
            for (int i = 0; i < count; i++)
            {
                Vector3 jitter = Jitter();
                system.Emit(new ParticleSystem.EmitParams
                {
                    position = point + jitter * size * .23f,
                    velocity = reduced ? direction * .42f : direction + jitter * Mathf.Max(.64f, direction.magnitude * .66f),
                    rotation3D = jitter * 180,
                    startColor = Color.Lerp(color * .70f, color, .5f + .5f * jitter.y),
                    startSize = size * (1 + .34f * jitter.z),
                    startLifetime = lifetime * (1 + .2f * jitter.x)
                }, 1);
            }
        }

        private void GroundSpray(Vector3 center, int count, float force, Color energy)
        {
            Spray(dust, center + Vector3.up * .21f, Vector3.up * force * .26f, Soil, .58f, .48f, Mathf.Min(8, count));
            Spray(scree, center + Vector3.up * .21f, Vector3.up * force, Soil, .205f, .49f, count);
            Spray(leaves, center + Vector3.up * .36f, Vector3.up * force * .78f, Moss, .16f, .54f, count * 2 / 3);
            Spray(sparks, center + Vector3.up * .34f, Vector3.up * force * .84f, energy, .088f, .40f, count / 2);
        }

        private void DrawAffectedHunters(BossController boss)
        {
            int i = 0;
            foreach (var player in boss.Runner.ActivePlayers)
            {
                if (!boss.Runner.TryGetPlayerObject(player, out var obj) || !obj.IsValid ||
                    !obj.TryGetComponent<HunterController>(out var hunter)) continue;
                float remaining = hunter.VisualMovementSlowRemaining;
                if (remaining <= 0) continue;
                float alpha = Mathf.Min(1, remaining * 4);
                var slot = groundedHunters[i++];
                slot.Renderer.enabled = true;
                float phase = Reduced ? 0 : clock;
                PaintFlow(slot, briarVeil, hunter.transform.position + Vector3.up * .045f, Quaternion.Euler(0, phase * -47, 0),
                    new Vector3(.84f, .91f, .84f), Surface.Aura, Moss, Lime, alpha * .78f, 0, phase);
                if (i == groundedHunters.Length) break;
            }
            for (; i < groundedHunters.Length; i++) groundedHunters[i].Renderer.enabled = false;
        }

        private void Clear()
        {
            if (properties == null) return;
            StopMotion();
            ClearHazards();
            HidePacklingExits();
            dust.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            scree.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            leaves.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            sparks.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach (var slot in burstSlots) slot.Renderer.enabled = false;
            foreach (var slot in groundedHunters) slot.Renderer.enabled = false;
            Array.Clear(bursts, 0, bursts.Length);
            attackTelegraph.Renderer.enabled = false;
            mantle.Renderer.enabled = rump.Renderer.enabled = mantleVeil.Renderer.enabled =
                chargeVeil.Renderer.enabled = leftEye.Renderer.enabled = rightEye.Renderer.enabled = opening.Renderer.enabled = false;
            showDeath = false;
            nextStride = 0;
        }

        internal void Stop()
        {
            Clear();
            attempt = -1;
            wasPresent = false;
        }

        private void OnDisable() => Stop();

        public static bool AcceptStamp(int tick, ref int last)
        {
            if (tick <= last) return false;
            last = tick;
            return true;
        }
    }
}

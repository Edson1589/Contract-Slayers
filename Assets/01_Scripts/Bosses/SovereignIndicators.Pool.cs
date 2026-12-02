
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class SovereignIndicators
    {
        private const int BurstCapacity = 32;
        private readonly BurstView[] bursts = new BurstView[BurstCapacity];
        private int nextBurst;
        private Layer refraction;
        private float distortionPriority;
        private uint particleNoise = 86239;

        private sealed class BurstView
        {
            internal Layer Layer;
            internal Vector3 Position, Small, Large;
            internal Quaternion Rotation;
            internal Color Body, Light;
            internal float Start, Lifetime, Profile, Arc, Strength;
            internal bool Ground;
        }

        private void BuildPool()
        {
            for (int i = 0; i < bursts.Length; i++)
                bursts[i] = new BurstView { Layer = new Layer(localRoot, "Ruin burst", rig.seal, rig.energy) };
            refraction = new Layer(localRoot, "Ruin mirage", rig.helix, rig.refraction);
        }

        private BurstView AcquireBurst()
        {
            for (int i = 0; i < bursts.Length; i++)
            {
                int index = (nextBurst + i) % bursts.Length;
                if (bursts[index].Lifetime > 0) continue;
                nextBurst = (index + 1) % bursts.Length;
                return bursts[index];
            }
            var oldest = bursts[nextBurst];
            nextBurst = (nextBurst + 1) % bursts.Length;
            return oldest;
        }

        private void Burst(Mesh mesh, Vector3 point, Quaternion rotation, Vector3 small, Vector3 large,
            float lifetime, Color bodyColor, Color edgeColor, float profile = 0, float opacity = .80f)
        {
            var effect = AcquireBurst();
            effect.Layer.Filter.sharedMesh = mesh;
            effect.Layer.Renderer.sharedMaterial = rig.energy;
            effect.Position = point;
            effect.Rotation = rotation;
            effect.Small = small;
            effect.Large = large;
            effect.Start = Time.time;
            effect.Lifetime = lifetime;
            effect.Body = bodyColor;
            effect.Light = edgeColor;
            effect.Profile = profile;
            effect.Strength = UiFeedback.ReducedMotion ? opacity * .67f : opacity;
            effect.Ground = false;
        }

        private void Ring(Vector3 point, Quaternion rotation, float from, float to, float arc, float lifetime, Color hue,
            float strength = 1)
        {
            var effect = AcquireBurst();
            effect.Layer.Filter.sharedMesh = rig.ground;
            effect.Layer.Renderer.sharedMaterial = rig.groundMaterial;
            effect.Position = point;
            effect.Rotation = rotation;
            effect.Small = new Vector3(from, 1, from);
            effect.Large = new Vector3(to, 1, to);
            effect.Start = Time.time;
            effect.Lifetime = lifetime;
            effect.Arc = arc;
            effect.Light = hue;
            effect.Strength = UiFeedback.ReducedMotion ? strength * .65f : strength;
            effect.Ground = true;
        }

        private void UpdatePool()
        {
            float now = Time.time;
            for (int i = 0; i < bursts.Length; i++)
            {
                var effect = bursts[i];
                if (effect.Lifetime <= 0) continue;
                float t = (now - effect.Start) / effect.Lifetime;
                if (t >= 1)
                {
                    effect.Lifetime = 0;
                    effect.Layer.Hide();
                    continue;
                }

                float tail = (1 - t) * (1 - t) * effect.Strength;
                float expansion = 1 - (1 - t) * (1 - t);
                var scale = Vector3.LerpUnclamped(effect.Small, effect.Large, expansion);
                if (effect.Ground)
                    GroundMark(effect.Layer, effect.Position, effect.Rotation, new Vector2(scale.x, scale.z), GroundPattern.Echo,
                        effect.Light, tail, t, true, effect.Arc, scale.x * .82f);
                else
                    Energy(effect.Layer, effect.Position, effect.Rotation, scale, effect.Body, effect.Light,
                        tail, 2.1f, effect.Profile, i * .149f);
            }
        }

        private void ClearPool()
        {
            foreach (var burst in bursts)
            {
                burst.Lifetime = 0;
                burst.Layer.Hide();
            }
            rig.sparks.Clear();
            rig.chips.Clear();
            rig.dust.Clear();
            refraction.Hide();
        }

        private void Emit(ParticleSystem emitter, Vector3 point, Vector3 velocity, Color color, float size,
            float lifetime, int count, float scatter = 1)
        {
            if (UiFeedback.ReducedMotion) count = Mathf.Max(2, count / 2);
            if (!emitter.isPlaying) emitter.Play(false);
            var particle = new ParticleSystem.EmitParams { startColor = color, applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                Vector3 spray = new(Noise() * 2 - 1, Noise() * 1.5f - .3f, Noise() * 2 - 1);
                particle.position = point;
                particle.velocity = velocity * (.54f + Noise() * .59f) + spray * scatter;
                particle.startLifetime = lifetime * (.66f + Noise() * .36f);
                particle.startSize = size * (.55f + Noise() * .58f);
                emitter.Emit(particle, 1);
            }
        }

        private float Noise()
        {
            particleNoise = unchecked(particleNoise * 1664525u + 1013904223u);
            return (particleNoise >> 8) / 16777216f;
        }

        private void Distort(Mesh mesh, Vector3 point, Quaternion rotation, Vector3 scale, float priority, float alpha)
        {
            if (!hasOpaqueTexture || distortionPriority >= priority || alpha <= .02f) return;
            distortionPriority = priority;
            refraction.Filter.sharedMesh = mesh;
            refraction.Place(point, rotation, scale);
            paint.Clear();
            paint.SetVector(Control, new Vector4(alpha, .78f, 1, 360));
            refraction.Renderer.SetPropertyBlock(paint);
        }

        private void GroundDebris(Vector3 point, Color color, int count, float strength)
        {
            Vector3 from = point + Vector3.up * .19f;
            Emit(rig.chips, from, Vector3.up * (2.6f * strength), Stone, .17f * strength, .78f, count, 3.4f * strength);
            Emit(rig.dust, from, Vector3.up * .67f, Opacity(Stone, .51f), .60f * strength, .58f, count / 2, 2.6f * strength);
            Emit(rig.sparks, from, Vector3.up * (2.1f * strength), color, .135f * strength, .37f, count, 3.1f * strength);
        }
    }
}

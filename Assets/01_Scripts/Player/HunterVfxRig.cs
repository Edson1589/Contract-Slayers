using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace ContractSlayers
{
    public enum HunterVfxSurface { Metal, Stone, Flesh, Spectral, Earth, Ash, Wood, Grass }
    public enum HunterVfxParticle { Spark, Mote, Dust, Chip }
    public enum HunterVfxLoop { Charge, Flask, Ability, Anchor, Rescue, Downed, FlaskMote }
    public enum HunterVfxCue
    {
        CutGlint, HeavyCharge, HeavyRelease, Contact, WeakPoint, PostureBreak, Block, Parry, GuardBreak,
        Evade, Flask, Heal, Critical, Exhausted, Slowed, Fall, Downed, Rescue, Revived,
        Impulso, Aliento, ReturnAnchor, ReturnStep, Brasa, Zarpazo, Bastion, BastionBreak, Corte, Juramento,
        AshSword, HeathAmulet, MonolithShield, CryptGauntlets, RuinArmor, FlaskMote, PerfectDodge,
        BladeFire, DashWake, HeavyImpact
    }

    public sealed partial class HunterVfxRig : MonoBehaviour
    {
        [Serializable]
        public struct Cue
        {
            public Mesh Mesh;
            [ColorUsage(true, true)] public Color Color;
            [ColorUsage(true, true)] public Color Accent;
            [Range(0, 1)] public float Flame;
            [Range(0, 1)] public float Rise;
            public Vector3 StartScale, EndScale;
            [Min(.01f)] public float Lifetime;
            [Min(0)] public float Strength;
            public int Priority;
        }

        [Serializable]
        public struct Surface
        {
            public Color Fleck, Dust;
            public HunterVfxParticle Particle;
        }

        [SerializeField] private Material energyMaterial;
        [SerializeField] private Cue[] cues;
        [SerializeField] private Surface[] surfaces;
        [SerializeField] private ParticleSystem[] emitters;
        private const int BurstCapacity = 9;
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly int AccentId = Shader.PropertyToID("_Accent");
        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int StrengthId = Shader.PropertyToID("_Strength");
        private static readonly int FlameId = Shader.PropertyToID("_Flame");
        private static readonly int MotionId = Shader.PropertyToID("_Motion");
        private static readonly int RiseId = Shader.PropertyToID("_Rise");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");
        private Slot[] bursts;
        private Slot[] loops;
        private MaterialPropertyBlock properties;
        private System.Random random;

        private sealed class Slot
        {
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public Cue Style;
            public Vector3 Point;
            public Quaternion Rotation;
            public float Started, Ends, Scale, Gain, Seed;
            public bool Follow;
        }

        public bool IsConfigured => energyMaterial != null && bladeMaterial != null && trailStyles?.Length == 5 &&
            cues?.Length == (int)HunterVfxCue.HeavyImpact + 1 && surfaces?.Length == (int)HunterVfxSurface.Grass + 1 &&
            emitters?.Length == (int)HunterVfxParticle.Chip + 1;
        public bool ReducedMotion { get; set; }

        private void Awake()
        {
            if (IsConfigured) Initialize();
        }

        public void Initialize()
        {
            if (bursts != null) return;
            properties = new MaterialPropertyBlock();
            random = new System.Random(GetEntityId().GetHashCode());
            bursts = new Slot[BurstCapacity];
            loops = new Slot[(int)HunterVfxLoop.FlaskMote + 1];
            for (int i = 0; i < bursts.Length; i++) bursts[i] = CreateSlot("Burst");
            for (int i = 0; i < loops.Length; i++) loops[i] = CreateSlot(((HunterVfxLoop)i).ToString());
            InitializeBlade();
        }

        private Slot CreateSlot(string label, Material material = null)
        {
            var item = new GameObject(label);
            item.layer = gameObject.layer;
            item.transform.SetParent(transform, false);
            var filter = item.AddComponent<MeshFilter>();
            var renderer = item.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material != null ? material : energyMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.enabled = false;
            return new Slot { Filter = filter, Renderer = renderer, Seed = (float)random.NextDouble() * 4 };
        }

        public Surface Look(HunterVfxSurface surface) => surfaces[(int)surface];

        public void Burst(HunterVfxCue cue, Vector3 point, Quaternion rotation, float now,
            float scale = 1, float gain = 1, bool follow = false)
        {
            if (bursts == null) return;
            var style = cues[(int)cue];
            Slot available = null;
            foreach (var slot in bursts)
            {
                if (slot.Ends <= now || !slot.Renderer.enabled) { available = slot; break; }
                if (slot.Style.Priority <= style.Priority &&
                    (available == null || slot.Style.Priority < available.Style.Priority ||
                     slot.Style.Priority == available.Style.Priority && slot.Ends < available.Ends))
                    available = slot;
            }
            if (available == null) return;
            SetStyle(available, style);
            available.Point = follow ? transform.InverseTransformPoint(point) : point;
            available.Rotation = follow ? Quaternion.Inverse(transform.rotation) * rotation : rotation;
            available.Started = now;
            available.Ends = now + style.Lifetime;
            available.Scale = scale;
            available.Gain = gain;
            available.Seed = (float)random.NextDouble() * 4;
            available.Follow = follow;
            Draw(available, point, rotation, style.StartScale * scale, 0, gain);
        }

        public void Hold(HunterVfxLoop loop, HunterVfxCue cue, Vector3 point, Quaternion rotation, float scale, float gain)
        {
            if (loops == null) return;
            var slot = loops[(int)loop];
            if (gain <= .003f) { slot.Renderer.enabled = false; return; }
            var style = cues[(int)cue];
            SetStyle(slot, style);
            Draw(slot, point, rotation, style.StartScale * scale, -1, gain);
        }

        private static void SetStyle(Slot slot, Cue style)
        {
            if (slot.Filter.sharedMesh != style.Mesh || slot.Style.Rise != style.Rise)
            {
                slot.Filter.sharedMesh = style.Mesh;
                if (style.Rise > 0 && style.Mesh != null)
                {
                    var bounds = style.Mesh.bounds;
                    bounds.Expand(new Vector3(0, style.Rise * 2, style.Rise));
                    slot.Renderer.localBounds = bounds;
                }
                else slot.Renderer.ResetLocalBounds();
            }
            slot.Style = style;
        }

        public void Hide(HunterVfxLoop loop)
        {
            if (loops != null) loops[(int)loop].Renderer.enabled = false;
        }

        public void Advance(float now)
        {
            if (bursts == null) return;
            foreach (var slot in bursts)
            {
                if (!slot.Renderer.enabled) continue;
                if (now >= slot.Ends) { slot.Renderer.enabled = false; continue; }
                float age = Mathf.Clamp01((now - slot.Started) / slot.Style.Lifetime);
                float expansion = 1 - (1 - age) * (1 - age);
                var scale = Vector3.LerpUnclamped(slot.Style.StartScale, slot.Style.EndScale, expansion) * slot.Scale;
                var point = slot.Follow ? transform.TransformPoint(slot.Point) : slot.Point;
                var rotation = slot.Follow ? transform.rotation * slot.Rotation : slot.Rotation;
                Draw(slot, point, rotation, scale, age, slot.Gain);
            }
            DrawBlade(now);
        }

        private void Draw(Slot slot, Vector3 point, Quaternion rotation, Vector3 scale, float age, float gain)
        {
            slot.Filter.transform.SetPositionAndRotation(point, rotation);
            slot.Filter.transform.localScale = scale;
            properties.SetColor(TintId, slot.Style.Color);
            properties.SetColor(AccentId, slot.Style.Accent);
            properties.SetFloat(ProgressId, age);
            properties.SetFloat(StrengthId, slot.Style.Strength * gain);
            properties.SetFloat(FlameId, slot.Style.Flame);
            properties.SetFloat(MotionId, ReducedMotion ? 0 : 1);
            properties.SetFloat(RiseId, slot.Style.Rise);
            properties.SetFloat(SeedId, slot.Seed);
            slot.Renderer.SetPropertyBlock(properties);
            slot.Renderer.enabled = true;
        }

        public void Spray(HunterVfxParticle kind, Vector3 point, Vector3 velocity, Color color, int count,
            float scatter, float size, float lifetime, bool reduced)
        {
            if (bursts == null) return;
            var emitter = emitters[(int)kind];
            if (!emitter.isPlaying) emitter.Play(false);
            if (reduced) count = Mathf.Min(count, kind == HunterVfxParticle.Dust ? 1 : 2);
            for (int i = 0; i < count; i++)
            {
                var jitter = new Vector3(Noise(), Noise(), Noise());
                emitter.Emit(new ParticleSystem.EmitParams
                {
                    position = point + jitter * size * .48f,
                    velocity = (velocity + jitter * scatter) * (reduced ? .4f : 1f),
                    startColor = color,
                    startSize = size * (1 + .42f * Noise()),
                    startLifetime = lifetime * (1 + .25f * Noise()),
                    rotation = 180 * Noise()
                }, 1);
            }
        }

        private float Noise() => (float)random.NextDouble() * 2 - 1;

        public void Clear()
        {
            if (bursts == null) return;
            foreach (var slot in bursts) slot.Renderer.enabled = false;
            foreach (var slot in loops) slot.Renderer.enabled = false;
            foreach (var emitter in emitters) emitter.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            ClearBlade();
        }

        private void OnDisable() => Clear();

        private void OnDestroy()
        {
            if (ribbonMesh == null) return;
            if (Application.isPlaying) Destroy(ribbonMesh);
            else DestroyImmediate(ribbonMesh);
        }
    }
}

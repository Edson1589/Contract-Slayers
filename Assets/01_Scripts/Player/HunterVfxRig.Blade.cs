using System;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class HunterVfxRig
    {
        [Serializable]
        public struct TrailStyle
        {
            [ColorUsage(true, true)] public Color Body, Edge;
            [Range(0, .9f)] public float Inner;
            [Range(.05f, .4f)] public float Lifetime;
            [Range(0, 2)] public float Strength;
        }

        [SerializeField] private Material bladeMaterial;
        [SerializeField] private TrailStyle[] trailStyles;
        [SerializeField] private TrailStyle ashBlade;
        private const int TrailSamples = 24;
        private readonly BladeSample[] samples = new BladeSample[TrailSamples];
        private readonly Vector3[] vertices = new Vector3[TrailSamples * 2];
        private readonly Vector2[] uv = new Vector2[TrailSamples * 2];
        private readonly Color[] colors = new Color[TrailSamples * 2];
        private readonly int[] triangles = new int[(TrailSamples - 1) * 6];
        private Slot ribbon;
        private Mesh ribbonMesh;
        private int firstSample, sampleCount, ribbonStamp;
        private TrailStyle ribbonStyle;
        private float trailGain;

        private struct BladeSample
        {
            public Vector3 Inner, Tip;
            public float Time;
        }

        private void InitializeBlade()
        {
            ribbon = CreateSlot("Blade sweep", bladeMaterial);
            ribbonMesh = new Mesh { name = "Hunter blade sweep" };
            ribbonMesh.MarkDynamic();
            ribbon.Filter.sharedMesh = ribbonMesh;
            for (int i = 0; i < TrailSamples - 1; i++)
            {
                int v = i * 2;
                int t = i * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v + 1;
                triangles[t + 4] = v + 3;
                triangles[t + 5] = v + 2;
            }
        }

        public void SampleBlade(HunterAction action, int stamp, Vector3 inner, Vector3 tip, float now,
            bool ashSword, bool empowered, bool reduced)
        {
            if (ribbon == null) return;
            var style = trailStyles[action switch
            {
                HunterAction.Light2 => 1, HunterAction.Light3 => 2, HunterAction.Heavy => 3,
                HunterAction.TechniqueCut => 4, _ => 0
            }];
            if (ashSword)
            {
                style.Body = Color.Lerp(style.Body, ashBlade.Body, .63f);
                style.Edge = ashBlade.Edge;
                style.Inner = Mathf.Lerp(style.Inner, ashBlade.Inner, .25f);
                style.Lifetime = Mathf.Lerp(style.Lifetime, ashBlade.Lifetime, .25f);
                style.Strength *= ashBlade.Strength;
            }
            if (empowered) style.Edge = Color.Lerp(style.Edge, new Color(2.3f, 1.54f, .72f), .40f);
            if (reduced) style.Lifetime *= .68f;
            var sample = new BladeSample { Inner = Vector3.Lerp(inner, tip, style.Inner), Tip = tip, Time = now };

            if (sampleCount > 0)
            {
                var previous = samples[(firstSample + sampleCount - 1) % TrailSamples];
                if (stamp != ribbonStamp || now - previous.Time > .085f || (tip - previous.Tip).sqrMagnitude > 2.25f)
                    ClearBlade();
                else if ((tip - previous.Tip).sqrMagnitude + (sample.Inner - previous.Inner).sqrMagnitude < .000035f)
                    return;
            }
            ribbonStamp = stamp;
            ribbonStyle = style;
            trailGain = (reduced ? .68f : 1) * (empowered ? 1.12f : 1);
            samples[(firstSample + sampleCount) % TrailSamples] = sample;
            if (sampleCount == TrailSamples) firstSample = (firstSample + 1) % TrailSamples;
            else sampleCount++;
        }

        private void DrawBlade(float now)
        {
            if (sampleCount == 0) return;
            float lifetime = ribbonStyle.Lifetime;
            while (sampleCount > 0 && now - samples[firstSample].Time >= lifetime)
            {
                firstSample = (firstSample + 1) % TrailSamples;
                sampleCount--;
            }
            if (sampleCount < 2) { ribbon.Renderer.enabled = false; return; }
            for (int i = 0; i < sampleCount; i++)
            {
                var sample = samples[(firstSample + i) % TrailSamples];
                float age = Mathf.Clamp01((now - sample.Time) / lifetime);
                int v = i * 2;
                vertices[v] = transform.InverseTransformPoint(Vector3.Lerp(sample.Inner, sample.Tip, age * .48f));
                Vector3 tip = sample.Tip;
                if (!ReducedMotion) tip += (sample.Tip - sample.Inner) * (.13f * (1 - age));
                vertices[v + 1] = transform.InverseTransformPoint(tip);
                uv[v] = new Vector2(1 - age, 0);
                uv[v + 1] = new Vector2(1 - age, 1);
                colors[v] = colors[v + 1] = new Color(1, 1, 1, 1 - age);
            }
            ribbonMesh.SetIndices(Array.Empty<int>(), MeshTopology.Triangles, 0, false);
            ribbonMesh.SetVertices(vertices, 0, sampleCount * 2);
            ribbonMesh.SetUVs(0, uv, 0, sampleCount * 2);
            ribbonMesh.SetColors(colors, 0, sampleCount * 2);
            ribbonMesh.SetTriangles(triangles, 0, (sampleCount - 1) * 6, 0, true);
            properties.SetColor(TintId, ribbonStyle.Body);
            properties.SetColor(AccentId, ribbonStyle.Edge);
            properties.SetFloat(StrengthId, ribbonStyle.Strength * trailGain);
            properties.SetFloat(MotionId, ReducedMotion ? 0 : 1);
            properties.SetFloat(RiseId, 0);
            properties.SetFloat(SeedId, (ribbonStamp & 63) * .17f);
            ribbon.Renderer.SetPropertyBlock(properties);
            ribbon.Renderer.enabled = true;
        }

        public void ClearBlade()
        {
            sampleCount = 0;
            firstSample = 0;
            if (ribbon != null) ribbon.Renderer.enabled = false;
        }
    }
}

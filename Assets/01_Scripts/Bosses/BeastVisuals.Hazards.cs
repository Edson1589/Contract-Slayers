using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BeastVisuals
    {
        [SerializeField] private Material thornMaterial;
        [SerializeField] private Material rootMaterial;
        private readonly LineRenderer[] hazardCircles = new LineRenderer[HeathFangCombat.HazardCapacity];
        private readonly GameObject[,] hazardModels = new GameObject[3, HeathFangCombat.HazardCapacity];
        private MaterialPropertyBlock circleProperties;

        private void DrawHeathHazards()
        {
            var heath = boss.Definition.Heath;
            var hazards = boss.BeastHazards;
            float clock = boss.HasStateAuthority ? boss.Runner.LocalRenderTime : boss.Runner.RemoteRenderTime;
            float tick = clock / boss.Runner.DeltaTime;
            for (int i = 0; i < hazardCircles.Length; i++)
            {
                bool visible = i < boss.BeastHazardCount;
                HeathHazard hazard = visible ? hazards[i] : default;
                bool impacted = visible && tick >= hazard.ImpactTick;
                if (visible)
                {
                    var circle = hazardCircles[i] != null ? hazardCircles[i] : CreateHazardCircle(i);
                    circle.enabled = true;
                    Color color = impacted ? new Color(1, .39f, .23f) : new Color(1, .85f, .33f);
                    circle.startColor = circle.endColor = color;
                    circleProperties ??= new MaterialPropertyBlock();
                    circleProperties.SetColor("_BaseColor", color);
                    circle.SetPropertyBlock(circleProperties);
                    float radius = heath.HazardAttack(hazard.Kind).Range;
                    for (int point = 0; point < circle.positionCount; point++)
                    {
                        float angle = point * Mathf.PI * 2 / circle.positionCount;
                        circle.SetPosition(point, hazard.Center + new Vector3(Mathf.Cos(angle) * radius, .07f, Mathf.Sin(angle) * radius));
                    }
                }
                else if (hazardCircles[i] != null) hazardCircles[i].enabled = false;

                for (int kind = 0; kind < hazardModels.GetLength(0); kind++)
                {
                    bool show = visible && kind == (int)hazard.Kind && (hazard.Kind == HeathHazardKind.Quill ? tick >= hazard.LaunchTick && !impacted : impacted);
                    GameObject model = hazardModels[kind, i];
                    if (show)
                    {
                        if (model == null) model = CreateHazardModel(hazard.Kind, i);
                        if (model != null)
                        {
                            if (hazard.Kind == HeathHazardKind.Quill)
                            {
                                float progress = Mathf.Clamp01((tick - hazard.LaunchTick) / Mathf.Max(1, hazard.ImpactTick - hazard.LaunchTick));
                                Vector3 velocity = hazard.Center - hazard.Launch + Vector3.up * (4 * heath.QuillHeight * (1 - 2 * progress));
                                Vector3 position = Vector3.Lerp(hazard.Launch, hazard.Center, progress) +
                                    Vector3.up * (4 * progress * (1 - progress) * heath.QuillHeight);
                                model.transform.SetPositionAndRotation(position, Quaternion.LookRotation(velocity, Vector3.up));
                            }
                            else model.transform.position = hazard.Center;
                        }
                    }
                    if (model != null && model.activeSelf != show) model.SetActive(show);
                }
            }
        }

        private LineRenderer CreateHazardCircle(int index)
        {
            var obj = new GameObject("Heath impact area");
            obj.transform.SetParent(transform, false);
            var circle = obj.AddComponent<LineRenderer>();
            circle.sharedMaterial = warning.sharedMaterial;
            circle.useWorldSpace = true;
            circle.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            circle.loop = true;
            circle.positionCount = 32;
            circle.widthMultiplier = .075f;
            hazardCircles[index] = circle;
            return circle;
        }

        private GameObject CreateHazardModel(HeathHazardKind kind, int index)
        {
            var heath = boss.Definition.Heath;
            var source = kind == HeathHazardKind.Roots ? heath.RootModel : kind == HeathHazardKind.Quill ? heath.QuillModel : heath.ThornModel;
            if (source == null) return null;
            var instance = Instantiate(source, transform);
            if (kind == HeathHazardKind.Roots) instance.transform.localScale *= heath.Roots.Range / .94f;
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
                renderer.sharedMaterial = kind == HeathHazardKind.Roots ? rootMaterial : thornMaterial;
            hazardModels[(int)kind, index] = instance;
            return instance;
        }
    }
}

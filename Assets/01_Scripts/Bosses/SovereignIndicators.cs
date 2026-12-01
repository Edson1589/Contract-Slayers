using UnityEngine;
using UnityEngine.Rendering;

namespace ContractSlayers
{
    public sealed class SovereignIndicators : MonoBehaviour
    {
        [SerializeField] private BossController boss;
        [SerializeField] private Material boundaryMaterial;
        private readonly LineRenderer[] boundaries = new LineRenderer[SovereignCombat.HazardCapacity];
        private readonly GameObject[] shown = new GameObject[SovereignCombat.HazardCapacity];
        private readonly GameObject[] shownModel = new GameObject[SovereignCombat.HazardCapacity];
        private readonly System.Collections.Generic.Dictionary<GameObject, System.Collections.Generic.Stack<GameObject>> models = new();
        private readonly Vector3[] points = new Vector3[35];

        private void Awake()
        {
            for (int i = 0; i < boundaries.Length; i++)
            {
                var line = new GameObject("Ruin danger boundary").AddComponent<LineRenderer>();
                line.transform.SetParent(transform, false);
                line.sharedMaterial = boundaryMaterial;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.widthMultiplier = .075f;
                line.enabled = false;
                boundaries[i] = line;
            }
        }

        private void LateUpdate()
        {
            if (boss.Object == null || !boss.Object.IsValid || !boss.EncounterEnabled || boss.AttemptFinished)
            {
                for (int i = 0; i < boundaries.Length; i++) Hide(i);
                return;
            }
            float clock = boss.HasStateAuthority ? boss.Runner.LocalRenderTime : boss.Runner.RemoteRenderTime;
            int tick = Mathf.FloorToInt(clock / boss.Runner.DeltaTime);
            for (int i = 0; i < boundaries.Length; i++) Draw(i, boss.RuinHazards[i], tick);
        }

        private void OnDisable()
        {
            for (int i = 0; i < boundaries.Length; i++) Hide(i);
        }

        private void Draw(int index, RuinHazard hazard, int tick)
        {
            var volume = hazard.Volume;
            if (hazard.Kind == RuinHazardKind.None || tick < hazard.WarningTick || tick >= volume.EndTick)
            {
                Hide(index);
                return;
            }

            bool active = tick >= volume.StartTick;
            var line = boundaries[index];
            line.startColor = line.endColor = active ? new Color(1, .22f, .16f) : new Color(1, .77f, .32f);
            Vector3 origin = volume.Origin + Vector3.up * .065f;
            bool projectile = volume.Shape == ElementalShape.Box;
            if (projectile)
            {
                Vector3 start = active ? volume.Position(tick - 1) : volume.Origin;
                Vector3 end = active ? volume.Position(tick) : volume.Destination;
                Vector3 side = volume.Rotation * Vector3.right * volume.Size.x * .5f;
                start += Vector3.up * .065f;
                end += Vector3.up * .065f;
                points[0] = start + side; points[1] = end + side; points[2] = end - side;
                points[3] = start - side; points[4] = points[0];
                DrawLine(line, 5);
            }
            else
            {
                bool sector = hazard.Kind == RuinHazardKind.Sector;
                DrawArc(line, origin, volume.Rotation, volume.Size.x, sector ? boss.Sovereign.SectorArc : 360);
            }

            var tuning = boss.Sovereign;
            GameObject model = hazard.Kind switch
            {
                RuinHazardKind.Sword when tuning.SwordModels is { Length: > 0 } => tuning.SwordModels[hazard.Variant % tuning.SwordModels.Length],
                RuinHazardKind.Wave or RuinHazardKind.Bolt when active => tuning.BoltModel,
                RuinHazardKind.Meteor => tuning.MeteorModel,
                RuinHazardKind.Vortex => tuning.VortexModel,
                _ => null
            };
            SetModel(index, model);
            if (shown[index] == null) return;
            if (projectile)
            {
                Vector3 position = active ? volume.Position(tick) : volume.Origin;
                float height = !active && hazard.Kind == RuinHazardKind.Sword ? 1.75f + (hazard.Variant % 3) * .30f : .92f;
                shown[index].transform.SetPositionAndRotation(position + Vector3.up * height, volume.Rotation * Quaternion.Euler(90, 0, 0));
            }
            else
            {
                float lift = hazard.Kind == RuinHazardKind.Meteor ?
                    Mathf.Lerp(6, .55f, Mathf.Clamp01(1 - (volume.StartTick - tick) * boss.Runner.DeltaTime / .65f)) : 1.1f;
                shown[index].transform.SetPositionAndRotation(volume.Origin + Vector3.up * lift, volume.Rotation);
            }
        }

        private void DrawArc(LineRenderer line, Vector3 center, Quaternion rotation, float radius, float arc)
        {
            bool sector = arc < 360;
            int start = sector ? 1 : 0;
            for (int i = 0; i <= 32; i++)
                points[i + start] = center + rotation * Quaternion.Euler(0, -arc * .5f + arc * i / 32, 0) * Vector3.forward * radius;
            if (sector) points[0] = points[34] = center;
            DrawLine(line, sector ? 35 : 33);
        }

        private void DrawLine(LineRenderer line, int count)
        {
            line.positionCount = count;
            for (int i = 0; i < count; i++) line.SetPosition(i, points[i]);
            line.enabled = true;
        }

        private void Hide(int index)
        {
            if (boundaries[index] != null) boundaries[index].enabled = false;
            SetModel(index, null);
        }

        private void SetModel(int index, GameObject prefab)
        {
            if (prefab == shownModel[index]) return;
            if (shown[index] != null)
            {
                shown[index].SetActive(false);
                models[shownModel[index]].Push(shown[index]);
            }
            shownModel[index] = prefab;
            shown[index] = null;
            if (prefab == null) return;
            if (!models.TryGetValue(prefab, out var free)) models.Add(prefab, free = new());
            shown[index] = free.Count > 0 ? free.Pop() : Instantiate(prefab, transform);
            shown[index].SetActive(true);
        }
    }
}

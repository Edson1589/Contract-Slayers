using UnityEngine;
using UnityEngine.Rendering;

namespace ContractSlayers
{
    // Temporary attack indicators read snapshots and never create damage or collision.
    public sealed class MonolithMarkers : MonoBehaviour
    {
        [SerializeField] private BossController boss;
        [SerializeField] private Material signal;
        [SerializeField] private GameObject projectilePrefab;
        [SerializeField] private GameObject granitePrefab;
        [SerializeField] private GameObject fracturePrefab;
        [SerializeField] private GameObject armorPrefab;
        [SerializeField] private GameObject debrisPrefab;

        private readonly LineRenderer[] outlines = new LineRenderer[MonolithCombat.HazardCapacity];
        private readonly GameObject[] rocks = new GameObject[MonolithCombat.HazardCapacity];
        private readonly GameObject[] fractures = new GameObject[MonolithCombat.HazardCapacity];
        private MaterialPropertyBlock color;
        private GameObject projectile, armor, debris;
        private LineRenderer beam;
        private MonolithCombat Data => boss.Definition.Monolith;
        private static readonly Color Warning = new(1, .82f, .23f);
        private static readonly Color Impact = new(1, .29f, .09f);
        private static readonly Color Opening = new(.34f, .95f, 1);

        internal static string Cue(BossController boss)
        {
            var state = boss.VisualState;
            if (state == BossState.PhaseTransition) return "FASE II · NÚCLEO INESTABLE";
            if (boss.CoreExposed) return "NÚCLEO VULNERABLE · APUNTA AL PECHO";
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
            if (!boss.IsMonolith) return;
            if (boss.Object == null || !boss.Object.IsValid) { Hide(); return; }
            float clock = boss.HasStateAuthority ? boss.Runner.LocalRenderTime : boss.Runner.RemoteRenderTime;
            float delta = boss.Runner.DeltaTime;
            int tick = Mathf.FloorToInt(clock / delta + .00001f);
            int count = boss.EncounterEnabled && !boss.AttemptFinished ? boss.MonolithHazardCount : 0;
            bool showProjectile = false;
            for (int i = 0; i < outlines.Length; i++)
            {
                if (i >= count)
                {
                    if (outlines[i] != null) outlines[i].enabled = false;
                    Show(rocks[i], false); Show(fractures[i], false);
                    continue;
                }
                var hazard = boss.MonolithHazards[i];
                var volume = hazard.Volume;
                bool warning = tick < volume.StartTick;
                bool active = tick >= volume.StartTick && tick < volume.EndTick;
                var line = outlines[i] ??= MakeLine("Ground indicator");
                line.enabled = warning || active;
                if (line.enabled)
                {
                    SetColor(line, warning ? Warning : Impact);
                    GroundOutline(line, volume);
                }

                bool granite = hazard.Kind == MonolithHazardKind.Granite && tick >= volume.StartTick &&
                    clock < volume.EndTick * delta + Data.GraniteRock.Timing.Recovery;
                if (granite)
                {
                    rocks[i] ??= Instantiate(granitePrefab, transform);
                    rocks[i].transform.SetPositionAndRotation(volume.Origin, volume.Rotation);
                }
                Show(rocks[i], granite);

                bool fracture = hazard.Kind == MonolithHazardKind.Fracture && (warning || active);
                if (fracture)
                {
                    fractures[i] ??= Instantiate(fracturePrefab, transform);
                    fractures[i].transform.SetPositionAndRotation(volume.Origin + Vector3.up * .026f, volume.Rotation);
                    fractures[i].transform.localScale = new Vector3(volume.Size.x, 1, volume.Size.y);
                }
                Show(fractures[i], fracture);

                if (hazard.Kind == MonolithHazardKind.Impact)
                {
                    float landing = volume.StartTick * delta;
                    float progress = (clock - landing + Data.ThrowFlight) / Data.ThrowFlight;
                    showProjectile = clock < landing;
                    if (showProjectile)
                    {
                        projectile ??= Instantiate(projectilePrefab, transform);
                        Vector3 start = boss.MotionOrigin + boss.MotionRotation * new Vector3(.8f, 0, 1.9f);
                        Vector3 position = MonolithCombat.Flight(start, volume.Origin + Vector3.up * .54f, Data.ThrowHeight, progress);
                        projectile.transform.SetPositionAndRotation(position, boss.MotionRotation);
                    }
                }
            }
            Show(projectile, showProjectile);
            DrawBeamOrCore();
            if (boss.StoneArmored && armor == null) armor = Instantiate(armorPrefab, transform);
            Show(armor, boss.StoneArmored);
            int broken = boss.StoneArmorBrokenTick;
            bool showDebris = broken > 0 && clock >= broken * delta && clock < broken * delta + Data.DebrisLifetime;
            if (showDebris)
            {
                debris ??= Instantiate(debrisPrefab, transform);
                debris.transform.SetPositionAndRotation(boss.StoneArmorBreakPosition, Quaternion.identity);
            }
            Show(debris, showDebris);
        }

        private void DrawBeamOrCore()
        {
            bool casting = boss.ActionPattern == BossPattern.CoreBeam && (boss.VisualState is BossState.Preparation or BossState.Attacking);
            bool core = boss.CoreExposed;
            if (!casting && !core) { if (beam != null) beam.enabled = false; return; }
            beam ??= MakeLine("Core indicator");
            beam.enabled = true;
            if (core)
            {
                SetColor(beam, Opening);
                beam.widthMultiplier = .045f;
                Vector3 center = boss.MonolithCoreCenter + boss.transform.forward * .38f;
                Vector3 right = boss.transform.right * .43f, up = Vector3.up * .45f;
                beam.positionCount = 5;
                beam.SetPosition(0, center + up);
                beam.SetPosition(1, center + right);
                beam.SetPosition(2, center - up);
                beam.SetPosition(3, center - right);
                beam.SetPosition(4, center + up);
                return;
            }
            if (boss.VisualState == BossState.Attacking)
            {
                SetColor(beam, Impact);
                beam.widthMultiplier = Data.BeamHalfWidth * 2;
                beam.positionCount = 2;
                beam.SetPosition(0, boss.MonolithChest);
                beam.SetPosition(1, boss.MonolithBeamEnd);
                return;
            }
            SetColor(beam, Warning);
            beam.widthMultiplier = .07f;
            beam.positionCount = 27;
            Vector3 origin = boss.MonolithChest; origin.y = boss.MotionOrigin.y + .075f;
            beam.SetPosition(0, origin);
            for (int i = 0; i < 25; i++)
                beam.SetPosition(i + 1, origin + boss.MotionRotation *
                    Quaternion.Euler(0, Mathf.Lerp(-Data.BeamHalfArc, Data.BeamHalfArc, i / 24f), 0) * Vector3.forward * Data.Beam.Range);
            beam.SetPosition(26, origin);
        }

        private static void GroundOutline(LineRenderer line, ElementalVolume volume)
        {
            Vector3 center = volume.Origin + Vector3.up * .065f;
            if (volume.Shape == ElementalShape.Box)
            {
                line.positionCount = 5;
                Vector3 right = volume.Rotation * Vector3.right * (volume.Size.x * .5f);
                Vector3 forward = volume.Rotation * Vector3.forward * (volume.Size.y * .5f);
                line.SetPosition(0, center - right - forward);
                line.SetPosition(1, center + right - forward);
                line.SetPosition(2, center + right + forward);
                line.SetPosition(3, center - right + forward);
                line.SetPosition(4, center - right - forward);
                return;
            }
            line.positionCount = 33;
            for (int i = 0; i <= 32; i++)
                line.SetPosition(i, center + Quaternion.Euler(0, i * (360f / 32), 0) * Vector3.forward * (volume.Size.x * .5f));
        }

        private LineRenderer MakeLine(string label)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            var line = child.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.widthMultiplier = .075f;
            line.sharedMaterial = signal;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private void SetColor(LineRenderer line, Color tint)
        {
            color ??= new MaterialPropertyBlock();
            color.SetColor("_BaseColor", tint);
            line.SetPropertyBlock(color);
            line.startColor = line.endColor = tint;
        }

        private static void Show(GameObject model, bool visible)
        {
            if (model != null && model.activeSelf != visible) model.SetActive(visible);
        }

        private void Hide()
        {
            for (int i = 0; i < outlines.Length; i++)
            {
                if (outlines[i] != null) outlines[i].enabled = false;
                Show(rocks[i], false); Show(fractures[i], false);
            }
            if (beam != null) beam.enabled = false;
            Show(projectile, false); Show(armor, false); Show(debris, false);
        }
    }
}

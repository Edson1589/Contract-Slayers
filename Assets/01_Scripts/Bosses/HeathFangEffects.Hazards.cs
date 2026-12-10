using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class HeathFangEffects
    {
        private static readonly Color WarningYellow = new Color(1, .85f, .33f);
        private readonly HazardSlot[] hazards = new HazardSlot[HeathFangCombat.HazardCapacity * 2];
        private readonly int[] summonExitTicks = new int[HeathFangCombat.SummonCapacity];
        private readonly PacklingExit[] packlingExits = new PacklingExit[HeathFangCombat.SummonCapacity];

        private sealed class PacklingExit
        {
            internal HeathPacklingVisual Visual;
            internal Quaternion? Facing;
            internal int Pose;
            internal float Phase;
        }

        private sealed class HazardSlot
        {
            internal HeathHazard Hazard;
            internal MeshSlot Telegraph, Silhouette, Crack;
            internal TrailRenderer Trail;
            internal bool Used, Impact, Launched;
            internal Vector3 LaunchOffset;
        }

        private HazardSlot CreateHazardSlot() => new HazardSlot
        {
            Telegraph = CreateTelegraph("Heath hazard telegraph"),
            Silhouette = CreateMesh("Heath hazard mesh", barkMaterial),
            Crack = CreateMesh("Heath hazard fissure", flowMaterial)
        };

        private void ResetHazardStamps()
        {
            System.Array.Fill(summonExitTicks, int.MinValue);
            foreach (var exit in packlingExits)
                if (exit != null) { exit.Facing = null; exit.Pose = 0; }
        }

        private void ClearHazards()
        {
            foreach (var slot in hazards) HideHazard(slot);
        }

        private static void HideHazard(HazardSlot slot)
        {
            if (slot == null || !slot.Used) return;
            slot.Used = slot.Impact = slot.Launched = false;
            slot.LaunchOffset = Vector3.zero;
            slot.Telegraph.Renderer.enabled = slot.Silhouette.Renderer.enabled = slot.Crack.Renderer.enabled = false;
            if (slot.Trail != null) ClearTrail(slot.Trail);
        }

        public static bool SameHazard(HeathHazard first, HeathHazard second) =>
            first.Kind == second.Kind && first.ImpactTick == second.ImpactTick && first.Center.Equals(second.Center);

        public static Vector3 QuillPosition(HeathHazard hazard, float tick, float height, out Vector3 direction,
            Vector3 cosmeticOffset = default)
        {
            float progress = Mathf.Clamp01((tick - hazard.LaunchTick) / Mathf.Max(1, hazard.ImpactTick - hazard.LaunchTick));
            Vector3 launch = hazard.Launch + cosmeticOffset;
            direction = hazard.Center - launch + Vector3.up * (4 * height * (1 - 2 * progress));
            return Vector3.Lerp(launch, hazard.Center, progress) + Vector3.up * (4 * progress * (1 - progress) * height);
        }

        private void DrawHazards(BossController boss, float tick, Color energy, HeathFangAudio audio)
        {
            float delta = boss.Runner.DeltaTime;
            var data = boss.Definition.Heath;
            audio?.BeginHazards(boss.transform.position);

            // Each cast keeps its point indices until it finishes, so expired waves need no lookup or trail migration.
            for (int i = 0; i < hazards.Length; i++)
            {
                var slot = hazards[i];
                const int phaseOffset = HeathFangCombat.HazardCapacity;
                if (i < phaseOffset ? i >= boss.BeastHazardCount : i >= phaseOffset + boss.BeastPhaseRootCount)
                {
                    HideHazard(slot);
                    continue;
                }
                var hazard = boss.BeastHazardAt(i, delta);
                var attack = data.HazardAttack(hazard.Kind);
                if (tick < hazard.WarningTick || tick >= hazard.ImpactTick + CombatRules.Ticks(attack.Timing.Active, delta) +
                    CombatRules.Ticks(attack.Timing.Recovery, delta))
                {
                    HideHazard(slot);
                    continue;
                }
                audio?.ObserveHazard(hazard, tick, delta);
                slot ??= hazards[i] = CreateHazardSlot();
                if (!slot.Used || !SameHazard(slot.Hazard, hazard))
                {
                    HideHazard(slot);
                    slot.Hazard = hazard;
                    slot.Used = true;
                }
                DrawHazard(slot, tick, delta, data.QuillHeight, attack, energy);
            }
            audio?.PlayHazards();
        }

        private void DrawHazard(HazardSlot slot, float tick, float delta, float height, AttackDefinition attack, Color energy)
        {
            HeathHazard hazard = slot.Hazard;
            bool roots = hazard.Kind == HeathHazardKind.Roots;
            bool projectile = hazard.Kind == HeathHazardKind.Quill;
            float age = (tick - hazard.ImpactTick) * delta;
            float phase = Reduced ? 0 : clock + hazard.Center.x * .19f + hazard.Center.z * .31f;
            float radius = attack.Range;
            Quaternion facing = Quaternion.Euler(0, hazard.Center.x * 31 + hazard.Center.z * 77, 0);
            var center = hazard.Center;
            bool warn = tick < hazard.ImpactTick + CombatRules.Ticks(attack.Timing.Active, delta);
            float close = Mathf.InverseLerp(hazard.WarningTick, hazard.ImpactTick, tick);
            if (warn)
                DrawTelegraph(slot.Telegraph.Renderer, properties, center, facing, Vector2.one * radius, TelegraphShape.Disc,
                    (int)hazard.Kind, close, age >= 0, phase);
            else slot.Telegraph.Renderer.enabled = false;
            slot.Crack.Renderer.enabled = !projectile || age >= 0;
            if (slot.Crack.Renderer.enabled)
            {
                float alpha = age < 0 ? Mathf.Lerp(.32f, .93f, close) :
                    1 - .75f * Mathf.Clamp01(age / (attack.Timing.Active + attack.Timing.Recovery));
                PaintFlow(slot.Crack, fissure, center + Vector3.up * .038f, facing, Vector3.one * (radius * .94f),
                    Surface.Fissure, age < 0 ? Gold : Jade, age < 0 ? WarningYellow : energy, alpha, 0, phase);
            }

            bool flying = projectile && tick >= hazard.LaunchTick && age < 0;
            slot.Silhouette.Renderer.enabled = flying || age >= 0;
            if (projectile)
            {
                if (flying && !slot.Launched)
                {
                    slot.Launched = true;
                    if ((tick - hazard.LaunchTick) * delta < .20f)
                        slot.LaunchOffset = shoulders.position - hazard.Launch;
                }
                Vector3 point = QuillPosition(hazard, tick, height, out var velocity, slot.LaunchOffset);
                Quaternion heading = velocity.sqrMagnitude > .001f ? Quaternion.LookRotation(velocity) : facing;
                if (flying && slot.Trail == null) slot.Trail = CreateTrail("Heath quill trail");
                if (slot.Trail != null) DriveTrail(slot.Trail, flying, point - heading * Vector3.forward * .18f, energy, .23f);
                if (flying && (tick - hazard.LaunchTick) * delta < .20f && AcceptStamp(hazard.LaunchTick, ref launchTick))
                    Spray(sparks, shoulders.position, Vector3.up * 3.2f, Ivory, .10f, .38f, 13);
                if (slot.Silhouette.Renderer.enabled)
                {
                    if (slot.Silhouette.Renderer.sharedMaterial != barkMaterial) slot.Silhouette.Renderer.sharedMaterial = barkMaterial;
                    float opacity = flying ? 1 : 1 - Mathf.Clamp01(age / .18f);
                    PaintBark(slot.Silhouette, quill, flying ? point : point + Vector3.up * .15f, heading,
                        Vector3.one * (flying ? .92f : .56f), 1.11f, opacity, energy, .43f, phase);
                }
            }
            else if (age >= 0)
            {
                float rise = Mathf.SmoothStep(roots ? .3f : .42f, 1, age / (roots ? .20f : .10f));
                float decay = 1 - Mathf.Clamp01((age - attack.Timing.Active) / Mathf.Max(.08f, attack.Timing.Recovery));
                var scale = new Vector3(radius, rise * (roots ? .98f : .86f), radius);
                var material = roots ? rootMaterial : barkMaterial;
                if (slot.Silhouette.Renderer.sharedMaterial != material) slot.Silhouette.Renderer.sharedMaterial = material;
                PaintBark(slot.Silhouette, roots ? rootSnare : thornGrove, center, facing, scale,
                    rise * 1.14f, decay, energy, roots ? .52f : .42f, phase);
            }

            if (age >= 0 && !slot.Impact)
            {
                slot.Impact = true;
                if (age > .24f) return;
                if (projectile) Ring(center, radius, .34f, Soil, energy, .64f);
                GroundSpray(center, roots ? 4 : projectile ? 7 : 5, roots ? 1.8f : projectile ? 2.8f : 3.15f, energy);
            }
        }

        internal void DrawPackling(Renderer renderer, float age, float remaining, bool winding, float phase)
        {
            if (properties == null || renderer == null) return;
            float emerge = Mathf.SmoothStep(0, 1, age / HeathPacklingVisual.FormSeconds);
            float life = Mathf.Lerp(.70f, 1, Mathf.Clamp01(remaining / .32f));
            PaintBark(renderer, Mathf.Lerp(.35f, 1.17f, emerge), emerge * life, Lime, winding ? .56f : .18f, Reduced ? 0 : phase);
        }

        internal void PlayPacklingArrival(Vector3 center)
        {
            if (properties == null) return;
            Ring(center, 1.18f, .59f, Moss, Lime, .84f);
            PlaceBurst(briarVeil, flowMaterial, center + Vector3.up * .06f, Quaternion.identity, Vector3.one * .87f,
                .54f, Surface.Aura, Jade, Lime, .68f);
            Spray(leaves, center + Vector3.up * .27f, Vector3.up * 1.8f, Moss, .13f, .58f, 8);
            Spray(sparks, center + Vector3.up * .21f, Vector3.up * 2.35f, Jade, .068f, .49f, 6);
        }

        internal void PlayPacklingStrike(Transform muzzle, float reach)
        {
            if (properties == null || muzzle == null) return;
            Vector3 point = muzzle.position + muzzle.forward * .08f;
            PlaceBurst(rake, flowMaterial, point, muzzle.rotation * Quaternion.Euler(0, 0, -16), Vector3.one * (reach * .48f),
                .22f, Surface.Cut, Moss, Ivory, .76f);
            Spray(sparks, point, muzzle.forward * 2.4f + Vector3.up * .55f, Jade, .058f, .22f, 4);
        }

        private void HidePacklingExits()
        {
            foreach (var exit in packlingExits)
                if (exit?.Visual != null && exit.Visual.gameObject.activeSelf) exit.Visual.gameObject.SetActive(false);
        }

        private void DrawSummonExits(BossController boss, float tick, HeathFangAudio audio)
        {
            var exits = boss.BeastSummonExits;
            float delta = boss.Runner.DeltaTime;
            for (int i = 0; i < exits.Length; i++)
            {
                var exit = exits[i];
                var slot = packlingExits[i];
                var actor = boss.BeastSummonAt(i);
                if (actor != null && actor.PacklingVisual != null && actor.VisualStartTick > exit.Tick)
                {
                    slot ??= packlingExits[i] = new PacklingExit();
                    slot.Facing = actor.transform.rotation;
                    slot.Pose = actor.PacklingVisual.Pose;
                    slot.Phase = actor.PacklingVisual.Phase;
                }
                float age = (tick - exit.Tick) * delta;
                float duration = exit.Killed ? HeathPacklingVisual.FallSeconds : HeathPacklingVisual.FadeSeconds;
                if (exit.Tick <= 0 || age < 0 || age >= duration || actor != null && actor.VisualStartTick <= exit.Tick)
                {
                    if (slot?.Visual != null && slot.Visual.gameObject.activeSelf) slot.Visual.gameObject.SetActive(false);
                    continue;
                }

                slot ??= packlingExits[i] = new PacklingExit();
                if (slot.Visual == null && boss.Definition.Heath.SummonPrefab != null &&
                    boss.Definition.Heath.SummonPrefab.TryGetComponent<EncounterSummon>(out var source) && source.PacklingVisual != null)
                    slot.Visual = Instantiate(source.PacklingVisual, transform);
                bool first = AcceptStamp(exit.Tick, ref summonExitTicks[i]);
                if (slot.Visual != null)
                {
                    if (first || !slot.Visual.gameObject.activeSelf)
                    {
                        slot.Visual.transform.SetPositionAndRotation(exit.Position, slot.Facing ?? boss.transform.rotation);
                        slot.Visual.gameObject.SetActive(true);
                        slot.Visual.ResetPose();
                    }
                    slot.Visual.DrawExit(exit.Killed, age, clock, slot.Pose, slot.Phase);
                    float fade = exit.Killed ? 1 - Mathf.SmoothStep(0, 1, (age - .16f) / (duration - .16f)) :
                        .70f * (1 - Mathf.SmoothStep(0, 1, age / duration));
                    PaintBark(slot.Visual.Skin, 1.17f, fade, Pale, .22f, Reduced ? 0 : clock);
                }
                if (!first || age > .37f) continue;
                if (age <= HeathFangAudio.CueTolerance) audio?.PacklingExit(exit.Position, exit.Killed);
                Color accent = exit.Killed ? Ivory : Pale;
                Ring(exit.Position, exit.Killed ? 1.3f : .94f, .47f, Moss, accent, .78f);
                PlaceBurst(briarVeil, flowMaterial, exit.Position, Quaternion.identity, Vector3.one * .82f,
                    .49f, Surface.Aura, Moss, accent, .62f, Vector3.up * .19f);
                Spray(leaves, exit.Position + Vector3.up * .38f, Vector3.up * (exit.Killed ? 1.75f : .93f), Moss, .12f, .55f, 8);
                if (exit.Killed) Spray(sparks, exit.Position + Vector3.up * .38f, Vector3.up * 1.9f, accent, .076f, .38f, 7);
            }
        }
    }
}

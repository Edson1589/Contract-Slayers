
using System.Collections.Generic;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class SovereignIndicators
    {
        private readonly HazardView[] hazards = new HazardView[SovereignCombat.HazardCapacity];
        private readonly Dictionary<GameObject, Stack<ModelView>> props = new();
        private readonly Layer[] vortexFragments = new Layer[6];

        private sealed class HazardView
        {
            internal Layer Floor, Sigil, Shape, Echo;
            internal LineRenderer Line;
            internal TrailRenderer Trail;
            internal RuinHazard Previous;
            internal int Played, Released, NextMote;
            internal Vector3 LastPosition;
            internal bool VisibleProjectile;
            internal GameObject Model;
            internal ModelView Prop;
        }

        private void BuildTelegraphs()
        {
            BuildAttack();
            for (int i = 0; i < hazards.Length; i++)
            {
                var go = new GameObject("Ruin cast trail");
                go.transform.SetParent(localRoot, false);
                var trail = go.AddComponent<TrailRenderer>();
                trail.sharedMaterial = rig.ribbon;
                trail.time = .22f;
                trail.minVertexDistance = .12f;
                trail.numCapVertices = 2;
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trail.receiveShadows = false;
                trail.emitting = trail.enabled = false;
                hazards[i] = new HazardView
                {
                    Floor = new Layer(localRoot, "Ruin warning face", rig.ground, rig.groundMaterial),
                    Sigil = new Layer(localRoot, "Ruin glyph", rig.seal, rig.energy),
                    Shape = new Layer(localRoot, "Ruin foreground", rig.helix, rig.energy),
                    Echo = new Layer(localRoot, "Ruin weave", rig.helix, rig.energy),
                    Line = MakeLine("Ruin hazard edge", boundaryMaterial, .077f),
                    Trail = trail
                };
            }
            for (int i = 0; i < vortexFragments.Length; i++)
                vortexFragments[i] = new Layer(localRoot, "Vortex orbiting ore", rig.lens, rig.energy);

            var tuning = boss.Sovereign;
            for (int i = 0; i < tuning.SwordModels.Length; i++)
                Prewarm(tuning.SwordModels[i], i < 2 ? 2 : 1);
            Prewarm(tuning.MeteorModel, 5);
            Prewarm(tuning.BoltModel, 1);
            Prewarm(tuning.VortexModel, 1);
        }

        private void Prewarm(GameObject prefab, int count)
        {
            if (prefab == null || props.ContainsKey(prefab)) return;
            var pool = new Stack<ModelView>(count);
            for (int i = 0; i < count; i++)
                pool.Push(new ModelView(Instantiate(prefab, localRoot), rig.mineral));
            props.Add(prefab, pool);
        }

        private void SetProp(HazardView view, GameObject prefab)
        {
            if (view.Model == prefab) return;
            if (view.Prop != null)
            {
                view.Prop.Root.SetActive(false);
                props[view.Model].Push(view.Prop);
                view.Prop = null;
            }
            view.Model = prefab;
            if (prefab != null && props.TryGetValue(prefab, out var pool) && pool.Count > 0)
            {
                view.Prop = pool.Pop();
                view.Prop.Root.SetActive(true);
            }
        }

        private void HideHazard(HazardView view)
        {
            view.Floor.Hide(); view.Sigil.Hide(); view.Shape.Hide(); view.Echo.Hide();
            view.Line.enabled = false;
            if (view.Trail.enabled)
            {
                view.Trail.emitting = view.Trail.enabled = false;
                view.Trail.Clear();
            }
            SetProp(view, null);
        }

        private void ClearTelegraphs()
        {
            HideAttack();
            foreach (var view in hazards)
            {
                HideHazard(view);
                view.Previous = default;
                view.Played = view.Released = int.MinValue;
                view.NextMote = int.MinValue;
                view.VisibleProjectile = false;
            }
            foreach (var fragment in vortexFragments) fragment.Hide();
            refraction.Hide();
            lastStrike = lastStagger = int.MinValue;
        }

        private static bool SameCast(RuinHazard a, RuinHazard b) =>
            a.Kind == b.Kind && a.Volume.StartTick == b.Volume.StartTick &&
            a.WarningTick == b.WarningTick && a.Variant == b.Variant;

        private void DrawHazards(bool interrupted)
        {
            foreach (var fragment in vortexFragments) fragment.Hide();
            for (int i = 0; i < hazards.Length; i++)
            {
                var view = hazards[i];
                var hazard = interrupted ? default : boss.RuinHazards[i];
                var previous = view.Previous;
                bool replaced = previous.Kind != RuinHazardKind.None && !SameCast(previous, hazard);
                if (replaced)
                {
                    if (!interrupted) EndHazard(view, previous);
                    HideHazard(view);
                    view.VisibleProjectile = false;
                    view.NextMote = int.MinValue;
                }
                view.Previous = hazard;
                if (hazard.Kind == RuinHazardKind.None || tick < hazard.WarningTick || tick >= hazard.Volume.EndTick)
                {
                    if (!interrupted && hazard.Kind != RuinHazardKind.None && tick >= hazard.Volume.EndTick)
                        EndHazard(view, hazard);
                    HideHazard(view);
                    continue;
                }

                view.Line.enabled = false;
                view.Floor.Hide(); view.Sigil.Hide(); view.Shape.Hide(); view.Echo.Hide();
                var volume = hazard.Volume;
                bool active = tick >= volume.StartTick;
                float charge = Mathf.Clamp01((tick - hazard.WarningTick) / (float)Mathf.Max(1, volume.StartTick - hazard.WarningTick));
                if (volume.Shape == ElementalShape.Box)
                    DrawProjectile(view, hazard, active, charge, i);
                else
                    DrawSite(view, hazard, active, charge, i);

                if (active) ImpactIfDue(view, hazard);
            }
        }

        private void DrawProjectile(HazardView view, RuinHazard hazard, bool active, float charge, int index)
        {
            var v = hazard.Volume;
            bool sword = hazard.Kind == RuinHazardKind.Sword;
            bool bolt = hazard.Kind == RuinHazardKind.Bolt;
            Color hue = bolt ? StaffTint : phase == 3 ? Magenta : Crimson;
            float half = v.Size.x * .5f;
            Vector3 forward = v.Rotation * Vector3.forward;
            float renderTick = clock / delta;
            Vector3 before = v.Position(tick - 1);
            Vector3 after = v.Position(tick);
            Vector3 center = active ? Vector3.Lerp(before, after, renderTick - tick) : v.Origin;
            if (!active)
            {
                Vector3 low = v.Origin - forward * v.Size.y * .5f;
                Vector3 high = v.Destination + forward * v.Size.y * .5f;
                Lane(view.Line, low, high, v.Rotation * Vector3.right * half, WarningGold, FloorLift);
                GroundMark(view.Floor, (low + high) * .5f, v.Rotation,
                    new Vector3(half, 1, Vector3.Distance(low, high) * .5f), 360, 0, 0, 1, WarningGold, 1, charge, false, 0);
            }
            else
            {
                Lane(view.Line, before - forward * v.Size.y * .5f, after + forward * v.Size.y * .5f,
                    v.Rotation * Vector3.right * half, Opacity(WarningRed, .58f), FloorLift);
            }

            float height = 2.08f + (hazard.Variant % 3) * .26f + (1 - charge) * .35f;
            float launchBlend = Mathf.Clamp01(-Age(v.StartTick) / .13f);
            float lift = sword && !active ? Mathf.SmoothStep(.99f, height, launchBlend) : .99f;
            Vector3 point = center + Vector3.up * lift;
            var versions = boss.Sovereign.SwordModels;
            SetProp(view, sword && versions.Length > 0 ? versions[hazard.Variant % versions.Length] :
                bolt && active ? boss.Sovereign.BoltModel : null);
            float wind = clock * (sword ? 63 : 117) + index * 59f;
            float scale = active ? 1 : Mathf.Lerp(.18f, 1, Mathf.SmoothStep(0, 1, charge * 1.35f));
            if (view.Prop != null)
                view.Prop.MineralPose(point, v.Rotation * Quaternion.AngleAxis(active ? wind : wind * .15f, Vector3.forward) *
                    Quaternion.Euler(90, 0, 0), Vector3.one * scale, hue, active ? 1 : .04f + charge * .96f,
                    0, (active ? 1.38f : .36f + charge * .97f) * Power, false, paint);

            if (!active)
            {
                view.Sigil.Filter.sharedMesh = rig.seal;
                Energy(view.Sigil, point - Vector3.up * .32f, v.Rotation * Quaternion.Euler(67, wind * .42f, 0),
                    Vector3.one * ((bolt ? .51f : .78f) * (.74f + charge * .32f)), Garnet, Gold, .33f + charge * .44f);
                view.Shape.Filter.sharedMesh = rig.helix;
                Energy(view.Shape, point, v.Rotation * Quaternion.Euler(90, wind, 0),
                    new Vector3(.47f, (bolt ? .6f : 1.10f) * scale, .47f), Garnet, hue, (.34f + charge * .42f) * Power, 1.4f);
                if (!reduced && sword && tick >= view.NextMote)
                {
                    view.NextMote = tick + CombatRules.Ticks(.16f, delta);
                    Emit(rig.sparks, point, forward * .47f + Vector3.up * .72f, hue, .075f, .32f, 2, .85f);
                }
                if (charge > .87f)
                {
                    view.Echo.Filter.sharedMesh = rig.lens;
                    Energy(view.Echo, point + forward * (sword ? .8f : .38f), v.Rotation, Vector3.one * .26f, Garnet, Ivory,
                        Mathf.SmoothStep(.03f, .78f, (charge - .87f) / .13f), 2, 2);
                }
                return;
            }

            if (!sword && !bolt)
            {
                view.Shape.Filter.sharedMesh = rig.waveFront;
                view.Echo.Filter.sharedMesh = rig.waveFront;
                Energy(view.Shape, point - Vector3.up * .81f, v.Rotation,
                    new Vector3(half, 1.14f, 1), Garnet, hue, .92f * Power, 2.5f);
                Energy(view.Echo, point - forward * .67f - Vector3.up * .65f, v.Rotation,
                    new Vector3(half * .92f, .81f, .7f), Garnet, Gold, .52f, -1.9f);
            }
            else
            {
                view.Shape.Filter.sharedMesh = rig.helix;
                Energy(view.Shape, point, v.Rotation * Quaternion.Euler(90, wind, 0),
                    new Vector3(.35f, sword ? 1.27f : .66f, .35f), Garnet, hue, .58f * Power, 2.2f);
            }
            DrawTrail(view, point, hue, sword ? .32f : bolt ? .19f : half * .71f);
            if (bolt && !reduced)
            {
                var staff = actors[^1];
                float releaseAge = Age(v.StartTick);
                if (staff.Visible && !staff.Ending && staff.LastStrike == v.StartTick && releaseAge is >= 0 and < .11f)
                    DrawLink(staff.Link, staff.Motion.WeaponPoint, point, index + 21, .47f,
                        .7f * (1 - releaseAge / .11f), hue);
            }
            if (Age(v.StartTick) < ContactLinger && ReachedNewStamp(v.StartTick, tick, ref view.Released))
            {
                Emit(rig.sparks, point, forward * 4.3f, hue, .12f, .35f, sword ? 9 : 6);
                Burst(rig.seal, v.Origin + Vector3.up * lift, v.Rotation * Quaternion.Euler(90, 0, 0),
                    Vector3.one * .22f, Vector3.one * .74f, .25f, Garnet, Gold);
            }
        }

        private void DrawTrail(HazardView view, Vector3 point, Color hue, float width)
        {
            var trail = view.Trail;
            trail.transform.position = point;
            trail.startWidth = width;
            trail.endWidth = .022f;
            trail.startColor = Opacity(hue, reduced ? .47f : .82f);
            trail.endColor = Opacity(Garnet, 0);
            if (!trail.enabled) trail.Clear();
            trail.enabled = trail.emitting = true;
            view.VisibleProjectile = true;
            view.LastPosition = point;
        }

        private void DrawSite(HazardView view, RuinHazard hazard, bool active, float charge, int index)
        {
            var v = hazard.Volume;
            var point = v.Origin;
            float radius = HazardRadius(hazard);
            float spin = clock * 57 + index * 53;
            var rotation = v.Rotation;
            bool formation = hazard.Kind is RuinHazardKind.Pillar or RuinHazardKind.Guardian;
            Color hue = active ? WarningRed : WarningGold;
            view.Sigil.Filter.sharedMesh = rig.seal;
            view.Shape.Filter.sharedMesh = rig.helix;
            view.Echo.Filter.sharedMesh = rig.spire;

            if (formation)
            {
                hue = hazard.Kind == RuinHazardKind.Pillar ? Gold : hazard.Variant == 0 ? BladeTint : StaffTint;
                Energy(view.Sigil, point + Vector3.up * .054f, rotation * Quaternion.Euler(0, spin * .48f, 0), Vector3.one * (1.05f + charge * .46f),
                    Garnet, hue, .53f + charge * .37f, .75f);
                Energy(view.Shape, point + Vector3.up * .63f, rotation * Quaternion.Euler(0, -spin, 0),
                    new Vector3(.86f, .68f + charge * .44f, .86f), Garnet, hue, charge * .61f, -1.25f);
                return;
            }

            float arc = hazard.Kind == RuinHazardKind.Sector ? boss.Sovereign.SectorArc : 360;
            float style = hazard.Kind == RuinHazardKind.Sector ? 3 : hazard.Kind == RuinHazardKind.Vortex ? 2 : 1;
            GroundMark(view.Floor, point, rotation, new Vector3(radius, 1, radius), arc, 0, 0, 0, hue, 1, charge, active, style);
            Arc(view.Line, point, rotation, radius, arc, arc < 360, hue);
            if (hazard.Kind == RuinHazardKind.Meteor)
                DrawMeteor(view, hazard, charge, active, index, spin, radius);
            else if (hazard.Kind == RuinHazardKind.Vortex)
                DrawVortex(view, hazard, charge, active, spin);
            else if (hazard.Kind == RuinHazardKind.Fracture)
            {
                view.Sigil.Filter.sharedMesh = rig.fissure;
                Energy(view.Sigil, point + Vector3.up * .053f, rotation * Quaternion.Euler(0, index * 63, 0),
                    Vector3.one * (radius * Mathf.Lerp(.26f, 1, charge)), Garnet, Crimson, .44f + charge * .48f);
            }
            else
            {
                float length = radius * .63f;
                Vector3 emblem = point + rotation * Vector3.forward * length + Vector3.up * .055f;
                Energy(view.Sigil, emblem, rotation, Vector3.one * (radius * .21f), Garnet, Gold,
                    .29f + .47f * charge, .68f, 0, index);
            }
        }

        private void DrawMeteor(HazardView view, RuinHazard hazard, float charge, bool active, int index, float spin, float radius)
        {
            var v = hazard.Volume;
            float remaining = -Age(v.StartTick);
            var sky = v.Origin + Vector3.up * (7.9f + index * .31f);
            var fall = Mathf.Clamp01(1 - remaining / .76f);
            fall *= fall;
            var point = Vector3.Lerp(sky, v.Origin + Vector3.up * .30f, fall);
            Energy(view.Sigil, sky, Quaternion.Euler(0, spin * .48f, 0), Vector3.one * (1.05f + charge * .60f),
                Garnet, Magenta, active ? 0 : .41f * (1 - fall * .69f), -1.1f);
            SetProp(view, active ? null : boss.Sovereign.MeteorModel);
            if (active) return;
            view.Prop?.MineralPose(point, Quaternion.Euler(180 + fall * 22, spin, index * 18),
                Vector3.one * Mathf.Lerp(.46f, .83f, charge), Crimson, .12f + charge * .88f, 0, charge * Power + .35f, false, paint);
            Energy(view.Shape, point + Vector3.up * .78f, Quaternion.Euler(0, -spin * 1.9f, 0),
                new Vector3(.58f, 1.05f + fall * 1.55f, .58f), Garnet, Crimson, (.24f + .72f * fall) * Power, -2.1f);
            if (fall > 0)
            {
                DrawTrail(view, point, Crimson, .41f);
                if (!reduced && tick >= view.NextMote)
                {
                    view.NextMote = tick + CombatRules.Ticks(.13f, delta);
                    Emit(rig.sparks, point + Vector3.up * .33f, Vector3.up * 1.10f, Crimson, .09f, .35f, 3, 1.2f);
                }
                if (fall > .64f)
                    Distort(rig.helix, point + Vector3.up * .53f, Quaternion.Euler(0, spin, 0),
                        new Vector3(radius * .67f, 1.05f, radius * .67f), 2, .45f);
            }
        }

        private void DrawVortex(HazardView view, RuinHazard hazard, float charge, bool active, float spin)
        {
            var center = hazard.Volume.Origin;
            if (active) { SetProp(view, null); return; }
            float squeeze = Mathf.SmoothStep(0, 1, Mathf.Clamp01((charge - .84f) / .16f));
            var eye = center + Vector3.up * Mathf.Lerp(1.36f, .95f, squeeze);
            float size = Mathf.Lerp(.65f + charge * .69f, .24f, squeeze * .86f);
            SetProp(view, boss.Sovereign.VortexModel);
            view.Prop?.MineralPose(eye, Quaternion.Euler(18, spin, 0), Vector3.one * size, Magenta,
                .51f + charge * .49f, charge * .22f, .7f + charge, false, paint);
            Energy(view.Sigil, center + Vector3.up * .050f, Quaternion.Euler(0, -spin * .32f, 0),
                Vector3.one * boss.Sovereign.PullRadius, Garnet, Magenta, .33f + charge * .18f, 1.15f);
            Energy(view.Shape, eye, Quaternion.Euler(24, spin * 2.4f, -35), Vector3.one * (size * 1.88f),
                Garnet, Crimson, .82f, -2.3f);
            view.Echo.Filter.sharedMesh = rig.helix;
            Energy(view.Echo, eye, Quaternion.Euler(-35, -spin * 3.1f, 46), Vector3.one * (size * 1.44f),
                Garnet, Magenta, .63f, 2.9f);
            Distort(rig.helix, eye, Quaternion.Euler(18, spin, 0), Vector3.one * (size * 1.66f), 3, .55f + charge * .27f);

            int count = reduced ? 3 : vortexFragments.Length;
            for (int j = 0; j < count; j++)
            {
                float t = Mathf.Repeat(clock * (.54f + charge * .43f) + j / (float)count, 1);
                float radius = Mathf.Lerp(boss.Sovereign.PullRadius * .67f, .3f, t);
                var orbit = Quaternion.Euler(0, spin * 2 + j * 59, 0);
                Vector3 point = eye + orbit * Vector3.forward * radius + Vector3.up * (.29f + t * .72f);
                Energy(vortexFragments[j], point, orbit * Quaternion.Euler(t * 230, 0, 37), Vector3.one * (.095f + t * .14f),
                    Stone, Magenta, Mathf.Sin(Mathf.PI * t) * .72f, 1.4f, 2);
            }
        }

        private void EndHazard(HazardView view, RuinHazard hazard)
        {
            ImpactIfDue(view, hazard);
            if (!view.VisibleProjectile || hazard.Volume.Shape != ElementalShape.Box) return;
            view.VisibleProjectile = false;
            var volume = hazard.Volume;
            var point = view.LastPosition;
            var ahead = volume.Position(Mathf.Min(tick, volume.EndTick - 1)) + Vector3.up * .99f;
            var travel = ahead - point;
            if (travel.sqrMagnitude > .002f && boss.Runner.GetPhysicsScene().Raycast(point, travel.normalized, out var hit,
                    Mathf.Min(travel.magnitude, 2.2f), 5, QueryTriggerInteraction.Ignore) && EncounterObstacle.BlocksPath(hit.collider))
                point = hit.point;
            var color = hazard.Kind == RuinHazardKind.Bolt ? StaffTint : Crimson;
            Emit(rig.sparks, point, Vector3.up * .72f, color, .11f, .32f, 7);
            Burst(rig.helix, point, volume.Rotation * Quaternion.Euler(90, 0, 0),
                Vector3.one * .26f, Vector3.one * .55f, .34f, Garnet, color);
        }

        private void ImpactIfDue(HazardView view, RuinHazard hazard)
        {
            if (hazard.Kind is not (RuinHazardKind.Meteor or RuinHazardKind.Fracture or RuinHazardKind.Vortex or RuinHazardKind.Sector)) return;
            var volume = hazard.Volume;
            if (Age(volume.StartTick) >= ContactLinger || !ReachedNewStamp(volume.StartTick, tick, ref view.Played)) return;

            var ground = volume.Origin;
            var rotation = volume.Rotation;
            float radius = HazardRadius(hazard);
            if (hazard.Kind == RuinHazardKind.Sector)
            {
                FinaleImpact(ground, rotation, radius);
                return;
            }
            if (hazard.Kind == RuinHazardKind.Vortex)
            {
                CameraPulse(ground, .035f);
                Burst(rig.helix, ground + Vector3.up * .87f, rotation, Vector3.one * 1.66f, Vector3.one * .12f, .27f, Garnet, Magenta);
                Burst(rig.spire, ground, rotation, new Vector3(.27f, 1, .27f), new Vector3(radius, 3.4f, radius), .64f, Garnet, Ivory);
                Ring(ground, rotation, .27f, radius, 360, .55f, Magenta);
                GroundDebris(ground, Ivory, 18, 1.15f * Power);
                return;
            }
            FractureBurst(ground, rotation, radius, hazard.Kind == RuinHazardKind.Meteor ? Ivory : Crimson, Power);
            if (hazard.Kind == RuinHazardKind.Meteor)
                Burst(rig.spire, ground, rotation, Vector3.one * .4f, new Vector3(radius, radius * 1.85f, radius),
                    .55f, Garnet, Crimson);
        }

        private void FinaleImpact(Vector3 ground, Quaternion rotation, float radius)
        {
            float arc = boss.Sovereign.SectorArc;
            CameraPulse(ground + rotation * Vector3.forward * (radius * .50f), .043f);
            Ring(ground, rotation, radius * .12f, radius, arc, .81f, Ivory, 1.30f);
            Ring(ground + Vector3.up * .045f, rotation, radius * .07f, radius * .91f, arc, .58f, Crimson, 1.10f);
            for (int i = -1; i <= 1; i++)
            {
                if (reduced && i != 0) continue;
                var facing = rotation * Quaternion.Euler(0, i * arc * .28f, 0);
                var point = ground + facing * Vector3.forward * (radius * (i == 0 ? .66f : .53f));
                float space = Mathf.Min(radius * .18f, 2.38f);
                FractureBurst(point, facing, space, i == 0 ? Ivory : Crimson, 1.10f * Power);
                Burst(rig.spire, point, facing, Vector3.one * .4f,
                    new Vector3(space, i == 0 ? 5.9f : 4.35f, space), .80f, Garnet, i == 0 ? Ivory : Magenta);
            }
            finaleFlashUntil = Time.time + .33f;
        }
    }
}

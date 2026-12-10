
using System.Collections.Generic;
using UnityEngine;
using Cue = ContractSlayers.SovereignAudio.Cue;

namespace ContractSlayers
{
    public sealed partial class SovereignIndicators
    {
        private readonly HazardView[] hazards = new HazardView[SovereignCombat.HazardCapacity];
        private readonly HazardView[] waves = new HazardView[SovereignCombat.WaveDirections];
        private readonly HazardView[] swords = new HazardView[SovereignCombat.SwordCapacity];
        private HazardView[] castRain, phaseRain, fractures;
        private int phaseRainTell;
        private readonly Dictionary<GameObject, Stack<ModelView>> props = new();

        private sealed class HazardView
        {
            internal Layer Floor, Sigil, Shape, Echo;
            internal Layer[] VortexFragments;
            internal TrailRenderer Trail;
            internal RuinHazard Previous;
            internal int Played, Released, Warned, NextMote, SwordLaunch;
            internal Vector3 LastPosition;
            internal bool VisibleProjectile;
            internal GameObject Model;
            internal ModelView Prop;
        }

        private void BuildTelegraphs()
        {
            BuildAttack();
            for (int i = 0; i < hazards.Length; i++)
                hazards[i] = BuildHazardView(i < SovereignCombat.CastSlots ? RuinHazardKind.None : RuinHazardKind.Vortex);
            for (int i = 0; i < waves.Length; i++)
                waves[i] = BuildHazardView(RuinHazardKind.None);
            for (int i = 0; i < swords.Length; i++)
                swords[i] = BuildHazardView(RuinHazardKind.Sword);

            var tuning = boss.Sovereign;
            castRain = BuildFieldViews(RuinHazardKind.Meteor, tuning.Rain.Timing.Windup + .18f, SovereignCombat.MeteorCapacity);
            phaseRain = BuildFieldViews(RuinHazardKind.Meteor, tuning.Rain.Timing.Windup + .18f, SovereignCombat.MeteorCapacity);
            fractures = BuildFieldViews(RuinHazardKind.Fracture,
                tuning.Fracture.Timing.Windup + tuning.Fracture.Timing.Active, SovereignCombat.ObstacleCapacity);

            int variants = tuning.SwordModels.Length;
            for (int i = 0; i < variants; i++)
                Prewarm(tuning.SwordModels[i], (SovereignCombat.SwordCapacity + variants - 1 - i) / variants);
            Prewarm(tuning.MeteorModel, castRain.Length + phaseRain.Length);
            Prewarm(tuning.BoltModel, 2);
            Prewarm(tuning.VortexModel, SovereignCombat.VortexCapacity);
        }

        private HazardView[] BuildFieldViews(RuinHazardKind kind, float duration, int capacity)
        {
            int simultaneous = Mathf.CeilToInt(duration / SovereignCombat.FieldInterval) + 2;
            var views = new HazardView[Mathf.Min(capacity, simultaneous)];
            for (int i = 0; i < views.Length; i++) views[i] = BuildHazardView(kind);
            return views;
        }

        private HazardView BuildHazardView(RuinHazardKind kind)
        {
            var view = new HazardView { Played = int.MinValue, Released = int.MinValue, NextMote = int.MinValue };
            if (kind != RuinHazardKind.Sword)
                view.Floor = new Layer(localRoot, "Ruin warning face", rig.ground, rig.groundMaterial);
            view.Sigil = new Layer(localRoot, "Ruin glyph", rig.seal, rig.energy);
            if (kind is not (RuinHazardKind.Sword or RuinHazardKind.Fracture))
                view.Shape = new Layer(localRoot, "Ruin foreground", rig.helix, rig.energy);
            if (kind is RuinHazardKind.None or RuinHazardKind.Vortex)
                view.Echo = new Layer(localRoot, "Ruin weave", rig.helix, rig.energy);
            if (kind is RuinHazardKind.None or RuinHazardKind.Sword or RuinHazardKind.Meteor)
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
                view.Trail = trail;
            }
            if (kind == RuinHazardKind.Vortex)
            {
                view.VortexFragments = new Layer[6];
                for (int i = 0; i < view.VortexFragments.Length; i++)
                    view.VortexFragments[i] = new Layer(localRoot, "Vortex orbiting ore", rig.lens, rig.energy);
            }
            return view;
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
            view.Floor?.Hide(); view.Sigil.Hide(); view.Shape?.Hide(); view.Echo?.Hide();
            if (view.VortexFragments != null)
                foreach (var fragment in view.VortexFragments) fragment.Hide();
            if (view.Trail != null && view.Trail.enabled)
            {
                view.Trail.emitting = view.Trail.enabled = false;
                view.Trail.Clear();
            }
            SetProp(view, null);
        }

        private void ClearTelegraphs()
        {
            HideAttack();
            ResetHazards(hazards);
            ResetHazards(waves);
            ResetHazards(swords);
            ResetHazards(castRain);
            ResetHazards(phaseRain);
            ResetHazards(fractures);
            refraction.Hide();
            lastTell = lastStrike = lastStagger = phaseRainTell = int.MinValue;

            void ResetHazards(HazardView[] views)
            {
                foreach (var view in views)
                {
                    HideHazard(view);
                    view.Previous = default;
                    view.Played = view.Released = view.Warned = view.NextMote = int.MinValue;
                    view.SwordLaunch = 0;
                    view.VisibleProjectile = false;
                }
            }
        }

        private static bool SameCast(RuinHazard a, RuinHazard b) =>
            a.Kind == b.Kind && a.Volume.StartTick == b.Volume.StartTick &&
            a.WarningTick == b.WarningTick && a.Variant == b.Variant;

        private void DrawHazards(bool interrupted)
        {
            RuinHazard wave = default;
            for (int i = 0; i < hazards.Length; i++)
            {
                var hazard = interrupted ? default : boss.RuinHazards[i];
                if (hazard.Kind == RuinHazardKind.Wave)
                {
                    wave = hazard;
                    hazard = default;
                }
                DrawHazard(hazards[i], hazard, interrupted, i);
            }
            DrawWaveLanes(wave, interrupted);
            DrawField(castRain, boss.RuinCastRain, RuinHazardKind.Meteor, false, interrupted);
            DrawField(phaseRain, boss.RuinPhaseRain, RuinHazardKind.Meteor, true, interrupted);
            DrawField(fractures, boss.RuinFractures, RuinHazardKind.Fracture, false, interrupted);
            DrawSwords(interrupted);
        }

        private void DrawWaveLanes(RuinHazard wave, bool interrupted)
        {
            for (int i = 0; i < waves.Length; i++)
                DrawHazard(waves[i], SovereignCombat.WaveLane(wave, i), interrupted, i);
        }

        private void DrawField(HazardView[] views, RuinField field, RuinHazardKind kind, bool phaseRainField, bool interrupted)
        {
            int interval = CombatRules.Ticks(SovereignCombat.FieldInterval, delta);
            int tail = boss.RuinFieldActive(kind, delta);
            int before = boss.RuinFieldWarning(kind, delta);
            int warning = field.FirstImpact - before;
            if (phaseRainField && !interrupted && field.Count > 0 && Age(warning) is >= 0 and < .32f &&
                ReachedNewStamp(warning, tick, ref phaseRainTell))
                audio?.Play(Cue.RainTell, Floor + Vector3.up * 2.5f, .77f, 21);
            int first = tick >= field.FirstImpact + tail ? (tick - field.FirstImpact - tail) / interval + 1 : 0;
            for (int i = 0; i < views.Length; i++)
            {
                int index = first + (i + views.Length - first % views.Length) % views.Length;
                var hazard = !interrupted && index < field.Count && tick >= field.Impact(index, interval) - before
                    ? boss.RuinFieldHazard(field, kind, index, phaseRainField, delta) : default;
                DrawHazard(views[i], hazard, interrupted, index);
            }
        }

        private void DrawHazard(HazardView view, RuinHazard hazard, bool interrupted, int index)
        {
            var previous = view.Previous;
            if (previous.Kind == RuinHazardKind.None && hazard.Kind == RuinHazardKind.None) return;
            if (previous.Kind != RuinHazardKind.None && !SameCast(previous, hazard))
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
                return;
            }

            view.Floor.Hide(); view.Sigil.Hide(); view.Shape?.Hide(); view.Echo?.Hide();
            var volume = hazard.Volume;
            bool active = tick >= volume.StartTick;
            float charge = Mathf.InverseLerp(hazard.WarningTick, volume.StartTick, tick);
            if (!active && Age(hazard.WarningTick) < .28f && ReachedNewStamp(hazard.WarningTick, tick, ref view.Warned))
                WarnHazard(hazard);
            if (hazard.Kind is RuinHazardKind.Wave or RuinHazardKind.Bolt)
                DrawProjectile(view, hazard, active, charge, index);
            else
                DrawSite(view, hazard, active, charge, index);

            if (active) ImpactIfDue(view, hazard);
        }

        private void WarnHazard(RuinHazard hazard)
        {
            var volume = hazard.Volume;
            switch (hazard.Kind)
            {
                case RuinHazardKind.Meteor:
                    audio?.Queue(Cue.MeteorFall, volume.Origin + Vector3.up * 2, .48f, 23, 11);
                    break;
                case RuinHazardKind.Fracture:
                    audio?.Queue(Cue.FractureTell, volume.Origin, .49f, 24, 14, 1.07f);
                    break;
                case RuinHazardKind.Sector:
                    var center = volume.Origin + volume.Rotation * Vector3.forward * (HazardRadius(hazard) * .38f);
                    audio?.Play(Cue.FinaleTell, center, .92f, 12, 1 - hazard.Variant * .06f);
                    break;
            }
        }

        private void DrawSwords(bool interrupted)
        {
            int warning = interrupted ? 0 : boss.RuinSwordWarning;
            if (!interrupted && boss.TryGetSnapshotsBuffers(out var from, out var to, out var alpha))
            {
                var reader = boss.GetArrayReader<RuinSword>(nameof(BossController.RuinSwords));
                var before = reader.Read(from);
                var after = reader.Read(to);
                for (int i = 0; i < swords.Length; i++)
                {
                    var sword = before[i];
                    var next = after[i];
                    if (sword.LaunchTick == next.LaunchTick)
                    {
                        sword.Position = Vector3.Lerp(sword.Position, next.Position, alpha);
                        sword.Direction = Vector3.Slerp(sword.Direction, next.Direction, alpha);
                    }
                    DrawSword(swords[i], sword, warning, i, false);
                }
                return;
            }

            for (int i = 0; i < swords.Length; i++)
                DrawSword(swords[i], interrupted ? default : boss.RuinSwords[i], warning, i, interrupted);
        }

        private void DrawSword(HazardView view, RuinSword sword, int warning, int index, bool interrupted)
        {
            if (view.SwordLaunch != sword.LaunchTick)
            {
                if (!interrupted && view.VisibleProjectile && Age(view.SwordLaunch) < boss.Sovereign.SwordFlight - delta)
                {
                    audio?.Queue(Cue.BladeContact, view.LastPosition, .52f, 55, 15);
                    Emit(rig.sparks, view.LastPosition, Vector3.up * 1.2f, Crimson, .10f, .24f, 4);
                }
                HideHazard(view);
                view.SwordLaunch = sword.LaunchTick;
                view.VisibleProjectile = false;
            }
            if (sword.LaunchTick == 0) return;
            view.Sigil.Hide();
            bool flying = tick >= sword.LaunchTick;
            int windup = CombatRules.Ticks(boss.TimingFor(BossPattern.RuinArsenal).Windup, delta);
            float reveal = Mathf.InverseLerp(warning, warning + windup, tick);
            var hue = phase == 3 ? Magenta : Crimson;
            var point = sword.Position;
            float launch = Mathf.InverseLerp(-.18f, .08f, Age(sword.LaunchTick));
            if (!flying && !reduced) point.y += Mathf.Sin(clock * 5.3f + index * 1.61f) * .12f * (1 - launch);
            var rotation = Quaternion.LookRotation(sword.Direction) * Quaternion.Euler(12 + launch * 78, 0, 0);
            var models = boss.Sovereign.SwordModels;
            if (models.Length > 0) SetProp(view, models[index % models.Length]);
            view.Prop?.MineralPose(point, rotation, Vector3.one * Mathf.Lerp(.38f, .85f, reveal), hue,
                Mathf.Lerp(.12f, 1, reveal), 0, .58f + launch * Power, false, paint);
            if (flying)
            {
                if (Age(sword.LaunchTick) < ContactLinger && ReachedNewStamp(sword.LaunchTick, tick, ref view.Released))
                    audio?.Queue(Cue.BladeRelease, point, .58f, 48, 23);
                DrawTrail(view, point, hue, .23f);
            }
            else if (launch > 0)
                Energy(view.Sigil, point, rotation, Vector3.one * .58f, Garnet, Gold, launch * .65f);
        }

        private void DrawProjectile(HazardView view, RuinHazard hazard, bool active, float charge, int index)
        {
            var v = hazard.Volume;
            bool bolt = hazard.Kind == RuinHazardKind.Bolt;
            Color hue = bolt ? StaffTint : phase == 3 ? Magenta : Crimson;
            float half = v.Size.x * .5f;
            Vector3 forward = v.Rotation * Vector3.forward;
            float renderTick = clock / delta;
            Vector3 before = v.Position(tick - 1);
            Vector3 after = v.Position(tick);
            Vector3 center = active ? Vector3.Lerp(before, after, renderTick - tick) : v.Origin;
            var from = active ? before : v.Origin;
            var to = active ? after : v.Destination;
            // The active mark follows the same swept box as ElementalVolume.Resolve.
            float halfLength = (v.Size.y + Vector3.Distance(from, to)) * .5f;
            GroundMark(view.Floor, (from + to) * .5f, v.Rotation, new Vector2(half, halfLength), GroundPattern.Lane,
                active ? WarningRed : WarningGold, active ? .76f : 1, charge, active);

            const float lift = .99f;
            Vector3 point = center + Vector3.up * lift;
            SetProp(view, bolt && active ? boss.Sovereign.BoltModel : null);
            float wind = clock * 117 + index * 59f;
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
                if (charge > .87f)
                {
                    view.Echo.Filter.sharedMesh = rig.lens;
                    Energy(view.Echo, point + forward * .38f, v.Rotation, Vector3.one * .26f, Garnet, Ivory,
                        Mathf.SmoothStep(.03f, .78f, (charge - .87f) / .13f), 2, 2);
                }
                return;
            }

            if (!bolt)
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
                    new Vector3(.35f, .66f, .35f), Garnet, hue, .58f * Power, 2.2f);
            }
            DrawTrail(view, point, hue, bolt ? .19f : half * .71f);
            if (bolt && !reduced)
            {
                var staff = actors[SovereignCombat.ObstacleCapacity + PillarCount + hazard.Variant];
                float releaseAge = Age(v.StartTick);
                if (staff.Visible && !staff.Ending && staff.LastStrike == v.StartTick && releaseAge is >= 0 and < .11f)
                    DrawLink(staff.Link, staff.Motion.WeaponPoint, point, index + 21, .47f,
                        .7f * (1 - releaseAge / .11f), hue);
            }
            if (Age(v.StartTick) < ContactLinger && ReachedNewStamp(v.StartTick, tick, ref view.Released))
            {
                audio?.Queue(bolt ? Cue.GuardianBolt : Cue.WaveRelease, point, bolt ? .62f : .72f, 44, 24);
                Emit(rig.sparks, point, forward * 4.3f, hue, .12f, .35f, 6);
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
            if (hazard.Kind == RuinHazardKind.Fracture)
            {
                Vector2 half = v.Size * .5f;
                GroundMark(view.Floor, point, v.Rotation, half, GroundPattern.Fracture,
                    active ? WarningRed : WarningGold, 1, charge, active);
                view.Sigil.Filter.sharedMesh = rig.fissure;
                Energy(view.Sigil, point + Vector3.up * FloorLift, v.Rotation, new Vector3(half.x, 1, half.y),
                    Garnet, Crimson, .22f + charge * .26f);
                return;
            }

            float radius = HazardRadius(hazard);
            float spin = clock * 57 + index * 53;
            var rotation = v.Rotation;
            bool formation = hazard.Kind is RuinHazardKind.Pillar or RuinHazardKind.Guardian;
            Color hue = active ? WarningRed : WarningGold;
            view.Sigil.Filter.sharedMesh = rig.seal;
            view.Shape.Filter.sharedMesh = rig.helix;
            if (view.Echo != null) view.Echo.Filter.sharedMesh = rig.spire;

            if (formation)
            {
                hue = hazard.Kind == RuinHazardKind.Pillar ? Gold : SovereignCombat.IsStaffGuardian(hazard.Variant) ? StaffTint : BladeTint;
                Energy(view.Sigil, point + Vector3.up * FloorLift, rotation * Quaternion.Euler(0, spin * .48f, 0), Vector3.one * (1.05f + charge * .46f),
                    Garnet, hue, .53f + charge * .37f, .75f);
                Energy(view.Shape, point + Vector3.up * .63f, rotation * Quaternion.Euler(0, -spin, 0),
                    new Vector3(.86f, .68f + charge * .44f, .86f), Garnet, hue, charge * .61f, -1.25f);
                return;
            }

            float arc = hazard.Kind == RuinHazardKind.Sector ? boss.Sovereign.SectorArc : 360;
            var pattern = hazard.Kind switch
            {
                RuinHazardKind.Vortex => GroundPattern.Vortex,
                RuinHazardKind.Sector => GroundPattern.Finale,
                _ => GroundPattern.Meteor
            };
            GroundMark(view.Floor, point, rotation, Vector2.one * radius, pattern, hue, 1, charge, active, arc);
            if (hazard.Kind == RuinHazardKind.Meteor)
                DrawMeteor(view, hazard, charge, active, index, spin, radius);
            else if (hazard.Kind == RuinHazardKind.Vortex)
                DrawVortex(view, hazard, charge, active, spin);
            else
            {
                float length = radius * .63f;
                Vector3 emblem = point + rotation * Vector3.forward * length + Vector3.up * FloorLift;
                Energy(view.Sigil, emblem, rotation, Vector3.one * (radius * .21f), Garnet, Gold,
                    .29f + .47f * charge, .68f, 0, index);
            }
        }

        private void DrawMeteor(HazardView view, RuinHazard hazard, float charge, bool active, int index, float spin, float radius)
        {
            var v = hazard.Volume;
            float remaining = -Age(v.StartTick);
            var sky = v.Origin + Vector3.up * (7.9f + index % 5 * .31f);
            var fall = Mathf.Clamp01(1 - remaining / .76f);
            fall *= fall;
            var point = Vector3.Lerp(sky, v.Origin + Vector3.up * .30f, fall);
            Energy(view.Sigil, sky, Quaternion.Euler(0, spin * .48f, 0), Vector3.one * (1.05f + charge * .60f),
                Garnet, Magenta, active ? 0 : .41f * (1 - fall * .69f), -1.1f);
            SetProp(view, active ? null : boss.Sovereign.MeteorModel);
            if (active) { view.Trail.emitting = false; return; }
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
                    Emit(rig.sparks, point + Vector3.up * .33f, Vector3.up * 1.10f, Crimson, .09f, .35f, 2, 1.2f);
                }
                if (fall > .64f)
                    Distort(rig.helix, point + Vector3.up * .53f, Quaternion.Euler(0, spin, 0),
                        new Vector3(radius * .67f, 1.05f, radius * .67f), 2, .45f);
            }
        }

        private void DrawVortex(HazardView view, RuinHazard hazard, float charge, bool active, float spin)
        {
            var center = hazard.Volume.Origin;
            if (active)
            {
                SetProp(view, null);
                foreach (var fragment in view.VortexFragments) fragment.Hide();
                return;
            }
            float squeeze = Mathf.SmoothStep(0, 1, Mathf.Clamp01((charge - .84f) / .16f));
            var eye = center + Vector3.up * Mathf.Lerp(1.36f, .95f, squeeze);
            audio?.FollowVortex(eye);
            if (Age(hazard.Volume.StartTick) is >= -.48f and < 0 && ReachedNewStamp(hazard.WarningTick, tick, ref view.Released))
                audio?.Queue(Cue.VortexTell, eye, .59f, 21, 12, 1.16f);
            float size = Mathf.Lerp(.65f + charge * .69f, .24f, squeeze * .86f);
            SetProp(view, boss.Sovereign.VortexModel);
            view.Prop?.MineralPose(eye, Quaternion.Euler(18, spin, 0), Vector3.one * size, Magenta,
                .51f + charge * .49f, charge * .22f, .7f + charge, false, paint);
            Energy(view.Sigil, center + Vector3.up * FloorLift, Quaternion.Euler(0, -spin * .32f, 0),
                Vector3.one * boss.Sovereign.PullRadius, Garnet, Magenta, .33f + charge * .18f, 1.15f);
            Energy(view.Shape, eye, Quaternion.Euler(24, spin * 2.4f, -35), Vector3.one * (size * 1.88f),
                Garnet, Crimson, .82f, -2.3f);
            view.Echo.Filter.sharedMesh = rig.helix;
            Energy(view.Echo, eye, Quaternion.Euler(-35, -spin * 3.1f, 46), Vector3.one * (size * 1.44f),
                Garnet, Magenta, .63f, 2.9f);
            Distort(rig.helix, eye, Quaternion.Euler(18, spin, 0), Vector3.one * (size * 1.66f), 3, .55f + charge * .27f);

            int count = reduced ? 3 : view.VortexFragments.Length;
            for (int j = 0; j < view.VortexFragments.Length; j++)
            {
                var fragment = view.VortexFragments[j];
                if (j >= count) { fragment.Hide(); continue; }
                float t = Mathf.Repeat(clock * (.54f + charge * .43f) + j / (float)count, 1);
                float radius = Mathf.Lerp(boss.Sovereign.PullRadius * .67f, .3f, t);
                var orbit = Quaternion.Euler(0, spin * 2 + j * 59, 0);
                Vector3 point = eye + orbit * Vector3.forward * radius + Vector3.up * (.29f + t * .72f);
                Energy(fragment, point, orbit * Quaternion.Euler(t * 230, 0, 37), Vector3.one * (.095f + t * .14f),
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
            audio?.Queue(hazard.Kind == RuinHazardKind.Bolt ? Cue.BoltImpact : Cue.BladeContact, point, .43f, 58, 14);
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
                var center = ground + rotation * Vector3.forward * (radius * .35f);
                audio?.Play(Cue.FinaleImpact, center, hazard.Variant == 2 ? 1 : .86f, 25, 1 - hazard.Variant * .055f);
                FinaleImpact(ground, rotation, radius);
                if (hazard.Variant == 2)
                    Ring(ground + Vector3.up * .09f, rotation, radius * .16f, radius, boss.Sovereign.SectorArc, .65f, Magenta, .65f);
                return;
            }
            if (hazard.Kind == RuinHazardKind.Vortex)
            {
                audio?.Queue(Cue.VortexDetonate, ground, .87f, 27, 25);
                CameraPulse(ground, .035f);
                Burst(rig.helix, ground + Vector3.up * .87f, rotation, Vector3.one * 1.66f, Vector3.one * .12f, .27f, Garnet, Magenta);
                Burst(rig.spire, ground, rotation, new Vector3(.27f, 1, .27f), new Vector3(radius, 3.4f, radius), .64f, Garnet, Ivory);
                Ring(ground, rotation, .27f, radius, 360, .55f, Magenta);
                GroundDebris(ground, Ivory, 18, 1.15f * Power);
                return;
            }
            if (hazard.Kind == RuinHazardKind.Fracture)
            {
                audio?.Queue(Cue.CrystalRise, ground, .67f, 42, 18);
                var half = volume.Size * .5f;
                var scale = new Vector3(half.x, 1, half.y);
                Burst(rig.fissure, ground + Vector3.up * FloorLift, rotation, scale * .83f, scale,
                    .53f, Garnet, Crimson, opacity: Power);
                GroundDebris(ground, Crimson, 6, Power);
                return;
            }
            audio?.Queue(Cue.MeteorImpact, ground, .67f, 43, 18);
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

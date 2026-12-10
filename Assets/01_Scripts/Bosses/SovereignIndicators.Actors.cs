
using Fusion;
using UnityEngine;
using Cue = ContractSlayers.SovereignAudio.Cue;

namespace ContractSlayers
{
    public sealed partial class SovereignIndicators
    {
        private const int PillarCount = 3;
        private readonly ActorView[] actors = new ActorView[SovereignCombat.ObstacleCapacity + PillarCount + SovereignCombat.GuardianCapacity];
        private int activePillars;

        private sealed class ActorView
        {
            internal RuinHazardKind Kind;
            internal int Slot;
            internal NetworkObject Source;
            internal NetworkId Id;
            internal EncounterObstacle Obstacle;
            internal EncounterFocus Focus;
            internal EncounterSummon Guardian;
            internal SovereignGuardianVisual Motion;
            internal Renderer[] Original;
            internal bool[] OriginalHidden;
            internal ModelView Model;
            internal Layer Portal, Aura, Cut, Strike;
            internal LineRenderer Link;
            internal Color Hue;
            internal Vector3 Point;
            internal Quaternion Rotation;
            internal float Age, Wear, Exit, Expiry;
            internal int LastTell, LastStrike;
            internal bool Visible, Ending, Departed, Broken;
            internal bool IsGuardian => Kind == RuinHazardKind.Guardian;
            internal bool IsPillar => Kind == RuinHazardKind.Pillar;
            internal bool IsStaff => IsGuardian && SovereignCombat.IsStaffGuardian(Slot);

            internal void RestoreOriginal()
            {
                if (Original == null) return;
                for (int i = 0; i < Original.Length; i++)
                    if (Original[i] != null) Original[i].forceRenderingOff = OriginalHidden[i];
                Original = null;
                OriginalHidden = null;
            }
        }

        private sealed class ModelView
        {
            internal readonly GameObject Root;
            private readonly Renderer[] renderers;
            private readonly Material[][] original, skin;
            private readonly Color[][] tones;
            private bool overridden;

            internal ModelView(GameObject root, Material surface, bool useImmediately = true)
            {
                Root = root;
                renderers = root.GetComponentsInChildren<Renderer>();
                original = new Material[renderers.Length][];
                skin = new Material[renderers.Length][];
                tones = new Color[renderers.Length][];
                for (int i = 0; i < renderers.Length; i++)
                {
                    original[i] = renderers[i].sharedMaterials;
                    skin[i] = new Material[original[i].Length];
                    tones[i] = new Color[original[i].Length];
                    for (int j = 0; j < original[i].Length; j++)
                    {
                        var material = original[i][j];
                        skin[i][j] = surface;
                        tones[i][j] = material != null && material.HasProperty(BaseColor) ? material.GetColor(BaseColor) : Stone;
                    }
                }
                if (useImmediately)
                {
                    SetSurface(true);
                    root.SetActive(false);
                }
            }

            internal void SetSurface(bool enable)
            {
                if (overridden == enable) return;
                overridden = enable;
                for (int i = 0; i < renderers.Length; i++)
                {
                    renderers[i].sharedMaterials = enable ? skin[i] : original[i];
                    if (!enable)
                        for (int j = 0; j < original[i].Length; j++) renderers[i].SetPropertyBlock(null, j);
                }
            }

            internal void MineralPose(Vector3 point, Quaternion rotation, Vector3 scale, Color hue, float reveal,
                float wear, float heat, bool pillar, MaterialPropertyBlock paint)
            {
                Root.transform.SetPositionAndRotation(point, rotation);
                Root.transform.localScale = scale;
                paint.Clear();
                paint.SetColor(Edge, hue);
                paint.SetVector(Mineral, new Vector4(reveal, wear, heat, pillar ? 1 : 0));
                for (int i = 0; i < renderers.Length; i++)
                    for (int j = 0; j < tones[i].Length; j++)
                    {
                        paint.SetColor(Tint, Color.Lerp(tones[i][j], pillar ? Stone : Garnet, .17f));
                        renderers[i].SetPropertyBlock(paint, j);
                    }
            }

            internal void Spectral(Color hue, float floor, float height, float reveal, float opacity, MaterialPropertyBlock paint,
                float ruinTint = .58f)
            {
                paint.Clear();
                paint.SetColor(SpectralEdge, hue);
                paint.SetFloat(Reveal, reveal);
                paint.SetFloat(Fade, opacity);
                paint.SetVector(Height, new Vector4(floor, 1 / height, 0, 0));
                for (int i = 0; i < renderers.Length; i++)
                    for (int j = 0; j < tones[i].Length; j++)
                    {
                        paint.SetColor(Tint, Color.Lerp(tones[i][j], Garnet * .70f, ruinTint));
                        renderers[i].SetPropertyBlock(paint, j);
                    }
            }
        }

        private void BuildActors()
        {
            var data = boss.Sovereign;
            int i = 0;
            for (int j = 0; j < SovereignCombat.ObstacleCapacity; j++)
                actors[i++] = BuildActor(RuinHazardKind.Fracture, j, data.FracturePrefab, Crimson);
            for (int j = 0; j < PillarCount; j++)
                actors[i++] = BuildActor(RuinHazardKind.Pillar, j, data.PillarPrefab, Gold);
            for (int j = 0; j < SovereignCombat.GuardianCapacity; j++)
            {
                bool staff = SovereignCombat.IsStaffGuardian(j);
                actors[i++] = BuildActor(RuinHazardKind.Guardian, j,
                    staff ? data.StaffGuardian : data.BladeGuardian, staff ? StaffTint : BladeTint);
            }
        }

        private ActorView BuildActor(RuinHazardKind kind, int slot, NetworkObject source, Color hue)
        {
            var model = VisualModel(source);
            var mount = new GameObject(model.name + " presentation").transform;
            mount.SetParent(localRoot, false);
            var clone = Instantiate(model, mount, false);
            var view = new ActorView
            {
                Kind = kind,
                Slot = slot,
                Hue = hue,
                Model = new ModelView(mount.gameObject, kind == RuinHazardKind.Guardian ? rig.apparition : rig.mineral),
                Motion = clone.GetComponent<SovereignGuardianVisual>(),
                Portal = new Layer(localRoot, "Ruin emergence seal", rig.seal, rig.energy),
                Aura = new Layer(localRoot, "Ruin actor aura", rig.helix, rig.energy),
                Cut = new Layer(localRoot, "Ruin actor filament", rig.fissure, rig.energy)
            };
            if (view.IsPillar) view.Link = MakeLine("Pillar to core", rig.ribbon, .095f);
            if (view.IsStaff) view.Link = MakeLine("Staff discharge", rig.ribbon, .045f);
            if (view.IsGuardian && !view.IsStaff)
                view.Strike = new Layer(localRoot, "Throne guardian warning", rig.ground, rig.groundMaterial);
            return view;
        }

        // The combat prefabs own the hit boxes. These clones use only their imported art.
        internal static GameObject VisualModel(NetworkObject obj) =>
            obj.TryGetComponent<EncounterObstacle>(out var obstacle) ? obstacle.StandingVisual : obj.transform.GetChild(0).gameObject;

        private void DrawActors(bool dismiss)
        {
            activePillars = 0;
            foreach (var view in actors)
            {
                var source = dismiss ? null : boss.SovereignVisualActor(view.Kind, view.Slot);
                if (source != null && (view.Source != source || view.Id != source.Id))
                    TrackActor(view, source);

                bool exists = source != null && source.IsValid && !view.Departed;
                bool alive = exists && (view.IsGuardian ? view.Guardian.Health > 0 : !view.Obstacle.Destroyed && !view.Focus.Broken);
                if (alive)
                    DrawActor(view);
                else if (view.Visible)
                    FadeActor(view, dismiss, view.IsGuardian && GuardianBreaks(dismiss, exists, view.Expiry - clock,
                        exists && view.Guardian.Health <= 0));
            }
        }

        // Remote peers can receive the despawn before seeing the final health value.
        internal static bool GuardianBreaks(bool dismiss, bool exists, float remaining, bool lethal) =>
            !dismiss && (lethal || !exists && remaining > .12f);

        private void TrackActor(ActorView view, NetworkObject obj)
        {
            view.RestoreOriginal();
            view.Source = obj;
            view.Id = obj.Id;
            view.Ending = view.Departed = view.Broken = false;
            view.Expiry = 0;
            view.Visible = true;
            view.LastTell = view.LastStrike = int.MinValue;
            view.Wear = 0;
            view.Point = obj.transform.position;
            view.Rotation = obj.transform.rotation;
            view.Original = VisualModel(obj).GetComponentsInChildren<Renderer>(true);
            if (view.IsGuardian)
            {
                view.Guardian = obj.GetComponent<EncounterSummon>();
                var fallback = view.Strike != null ? view.Guardian.VisualWarning : null;
                if (fallback != null && System.Array.IndexOf(view.Original, fallback) < 0)
                {
                    System.Array.Resize(ref view.Original, view.Original.Length + 1);
                    view.Original[^1] = fallback;
                }
            }
            else
            {
                view.Obstacle = obj.GetComponent<EncounterObstacle>();
                view.Focus = obj.GetComponent<EncounterFocus>();
            }
            view.OriginalHidden = new bool[view.Original.Length];
            for (int i = 0; i < view.Original.Length; i++)
            {
                view.OriginalHidden[i] = view.Original[i].forceRenderingOff;
                view.Original[i].forceRenderingOff = true;
            }
            view.Model.Root.SetActive(true);

            float lifetime = view.IsPillar ? boss.Sovereign.PillarLifetime : boss.Sovereign.FractureLifetime;
            float age = view.IsGuardian ? Age(view.Guardian.VisualStartTick) : Age(view.Obstacle.EndTick) + lifetime;
            if (age is < -.12f or > .4f) return;
            if (view.IsGuardian) audio?.Queue(Cue.GuardianSpawn, view.Point, .71f, 48, 26);
            else if (view.IsPillar) audio?.Queue(Cue.PillarRise, view.Point, .76f, 40, 28);
            Ring(view.Point, view.Rotation, .23f, view.IsPillar ? 1.8f : view.IsGuardian ? 1.4f : .93f,
                360, .42f, view.Hue, .64f);
            if (view.IsGuardian)
                Emit(rig.dust, view.Point + Vector3.up * .30f, Vector3.up * 1.23f, Opacity(Garnet, .64f), .66f, .79f, 7, 1.6f);
            else if (view.IsPillar) GroundDebris(view.Point, Gold, 8, .91f);
        }

        private void DrawActor(ActorView view)
        {
            var obj = view.Source;
            view.Point = obj.transform.position;
            view.Rotation = obj.transform.rotation;
            view.Cut.Hide();
            if (view.IsGuardian)
            {
                DrawGuardian(view);
                return;
            }
            float age = Age(view.Obstacle.EndTick) + (view.IsPillar ? boss.Sovereign.PillarLifetime : boss.Sovereign.FractureLifetime);
            view.Age = Mathf.Max(0, age);
            float rise = Mathf.SmoothStep(0, 1, Mathf.Clamp01((age + .04f) / .23f));
            float flare = 1 - Mathf.Clamp01(age / .52f);
            view.Wear = 1 - Mathf.Clamp01(view.Focus.Health / Mathf.Max(1, view.Focus.MaxHealth));
            var point = view.Point;
            var rotation = view.Rotation;
            float pulse = .74f + .26f * Mathf.Sin(clock * 4.8f);
            view.Model.MineralPose(point + Vector3.down * ((1 - rise) * .24f), rotation,
                new Vector3(1, Mathf.Lerp(.30f, 1, rise), 1), view.Hue, .57f + rise * .43f,
                view.Wear, view.IsPillar ? .54f * pulse + flare * .72f : .11f + flare * .85f, view.IsPillar, paint);

            if (view.IsPillar)
            {
                activePillars++;
                var crown = point + Vector3.up * 2.44f;
                audio?.FollowPillar(point + Vector3.up * 1.23f);
                Energy(view.Portal, crown, rotation * Quaternion.Euler(0, clock * 31, 0),
                    Vector3.one * (.72f + flare * .32f), Garnet, Gold, (.42f + flare * .38f) * pulse, .88f);
                Energy(view.Aura, point + Vector3.up * 1.23f, rotation * Quaternion.Euler(0, -clock * 49, 0),
                    new Vector3(.83f, 1.26f, .83f), Garnet, Gold, (.31f + flare * .44f) * pulse, 1.4f);
                DrawLink(view.Link, crown, CorePoint, view.Slot, pulse, Mathf.Max(.25f, 1 - view.Wear * .72f), Gold);
            }
            else
            {
                view.Portal.Hide();
                Energy(view.Aura, point + Vector3.up * .91f, rotation * Quaternion.Euler(0, clock * 56, 0),
                    new Vector3(.76f, 1.05f, .76f), Garnet, Crimson, flare * .72f, 1.7f);
            }
            if (flare > .06f || view.Wear > .15f)
            {
                float width = view.IsPillar ? .98f : .73f;
                Energy(view.Cut, point + Vector3.up * FloorLift, rotation, Vector3.one * width, Garnet, view.Hue,
                    .73f * flare + view.Wear * .30f);
            }
        }

        private void DrawGuardian(ActorView view)
        {
            if (view.Link != null) view.Link.enabled = false;
            var actor = view.Guardian;
            view.Age = Mathf.Max(0, Age(actor.VisualStartTick));
            float rise = Mathf.SmoothStep(0, 1, Mathf.Clamp01(view.Age / SovereignGuardianVisual.FormSeconds));
            float remaining = actor.VisualRemaining(clock);
            view.Expiry = clock + remaining;
            float fade = Mathf.Clamp01(remaining / .48f);
            int elapsed = CombatRules.RenderElapsedTicks(actor.VisualStrikeTick, clock, delta);
            var attack = actor.VisualAttack;
            var timing = attack.Timing;
            var window = CombatRules.Window(timing, elapsed, delta);
            bool ready = actor.VisualStriking && window == ActionWindow.Windup;
            bool active = actor.VisualStriking && window == ActionWindow.Active;
            float warm = ready ? Mathf.Clamp01(elapsed * delta / timing.Windup) : active ? 1 : 0;
            var point = view.Point;
            var facing = view.Rotation;
            var front = facing * Vector3.forward;
            if (view.Strike != null)
            {
                if (ready)
                    GroundMark(view.Strike, point, facing, Vector2.one * attack.Range, GroundPattern.Strike,
                        attack.Parryable ? WarningParry : WarningGold, .86f, warm, false, attack.Arc);
                else
                    view.Strike.Hide();
            }
            view.Model.Root.transform.SetPositionAndRotation(point + Vector3.down * (.21f * (1 - rise)), facing);
            var color = view.Hue;
            float recentHit = Age(actor.FeedbackTick - CombatRules.Ticks(.65f, delta));
            if (actor.FeedbackTick <= 0) recentHit = float.NegativeInfinity;
            if (recentHit is >= 0 and < .15f)
                color = Color.Lerp(color, Ivory, 1 - recentHit / .15f);
            var sole = view.Motion.Draw(actor, view.Age, clock, delta, recentHit);
            if (sole != null)
            {
                Vector3 plant = sole.position;
                plant.y = point.y + .042f;
                audio?.Queue(Cue.GuardianStep, plant, .39f, 96, 11, view.IsStaff ? 1.12f : 1);
                if (!reduced) Emit(rig.dust, plant, Vector3.up * .64f, Opacity(view.Hue, .29f), .14f, .33f, 3);
            }
            view.Model.Spectral(color, point.y, 2.48f, Mathf.Min(.13f + .87f * rise, .09f + .91f * fade),
                (.75f + .18f * rise) * fade, paint, .24f);

            Energy(view.Portal, point + Vector3.up * FloorLift, facing * Quaternion.Euler(0, clock * 33, 0),
                Vector3.one * (view.IsStaff ? 1.30f : 1.05f), Garnet, view.Hue, (1 - rise) * .94f, 1.3f);
            var center = view.Motion.HeartPoint;
            var tip = view.Motion.WeaponPoint;
            if (ready && warm < .85f && ReachedNewStamp(actor.VisualStrikeTick, tick, ref view.LastTell))
                audio?.Queue(view.IsStaff ? Cue.GuardianBoltTell : Cue.GuardianTell, tip, .63f, 24, 20);
            Energy(view.Aura, center, facing * Quaternion.Euler(view.IsStaff ? 16 : -11, clock * (view.IsStaff ? 131 : 64), 0),
                new Vector3(.37f + warm * .18f, .49f + warm * .25f, .37f + warm * .18f), Garnet, view.Hue,
                (.17f + warm * .30f) * fade, view.IsStaff ? -1.8f : 1.35f);
            if (ready || active)
            {
                view.Cut.Filter.sharedMesh = view.IsStaff ? rig.lens : rig.crescent;
                var position = view.IsStaff ? tip : Vector3.Lerp(center, tip, .81f);
                Energy(view.Cut, position, facing * Quaternion.Euler(0, view.IsStaff ? clock * 86 : warm * 33, view.IsStaff ? 18 : 14),
                    Vector3.one * (view.IsStaff ? .12f + warm * .20f : .25f + warm * .62f),
                    Garnet, view.Hue, active ? .82f : warm * .49f, 2.1f, view.IsStaff ? 2 : 0);
            }
            int impact = actor.VisualStrikeTick + CombatRules.Ticks(timing.Windup, delta);
            if (active && Age(impact) < ContactLinger && ReachedNewStamp(impact, tick, ref view.LastStrike))
            {
                if (!view.IsStaff) audio?.Queue(Cue.GuardianBlade, tip, .68f, 45, 19);
                Emit(rig.sparks, tip, front * (view.IsStaff ? 2.2f : 3), view.Hue, .10f, .29f, 7);
            }
        }

        private void FadeActor(ActorView view, bool dismiss, bool broken)
        {
            if (!view.Ending)
            {
                view.Exit = Time.time;
                view.Ending = view.Departed = true;
                view.Broken = broken;
                view.Strike?.Hide();
                if (view.Link != null) view.Link.enabled = false;
                var point = view.Point + Vector3.up * (view.IsGuardian ? .91f : .52f);
                if (!dismiss)
                {
                    var cue = view.IsGuardian ? broken ? Cue.GuardianDeath : Cue.GuardianFade :
                        view.IsPillar ? Cue.PillarBreak : Cue.CrystalBreak;
                    audio?.Queue(cue, point, view.IsPillar ? .83f : .61f, 43, 24);
                }
                Emit(rig.sparks, point, Vector3.up * 1.65f, view.Hue, .13f, .40f, view.IsPillar ? 14 : 8);
                if (view.IsGuardian)
                    Emit(rig.dust, point, Vector3.up * .9f, Opacity(Garnet, .56f), .44f, .58f, 5);
                else
                {
                    GroundDebris(view.Point, view.Hue, view.IsPillar ? 12 : 7, view.IsPillar ? 1 : .65f);
                    Ring(view.Point, view.Rotation, .23f, view.IsPillar ? 1.85f : 1.05f, 360, .46f, view.Hue, .77f);
                }
            }

            float age = Time.time - view.Exit;
            float fade = 1 - Mathf.Clamp01(age / (view.IsGuardian ? SovereignGuardianVisual.ExitSeconds : .57f));
            if (fade <= 0)
            {
                HideActor(view);
                return;
            }
            if (view.IsGuardian)
            {
                view.Motion.DrawExit(view.Broken, age, clock);
                view.Model.Spectral(view.Hue, view.Point.y - .13f, 2.48f, fade, fade * .88f, paint, .24f);
            }
            else
                view.Model.MineralPose(view.Point, view.Rotation, new Vector3(1, .55f + fade * .45f, 1),
                    view.Hue, fade, Mathf.Max(view.Wear, .72f), fade * .55f, view.IsPillar, paint);
            Energy(view.Portal, view.Point + Vector3.up * FloorLift, view.Rotation, Vector3.one * (1.12f + (1 - fade) * .24f),
                Garnet, view.Hue, fade * .54f);
            view.Aura.Hide();
            view.Cut.Hide();
        }

        private void ClearActors()
        {
            activePillars = 0;
            foreach (var view in actors)
            {
                HideActor(view);
                view.Source = null;
                view.Id = default;
                view.Departed = false;
            }
        }

        private void HideActor(ActorView view)
        {
            view.RestoreOriginal();
            view.Model.Root.SetActive(false);
            view.Portal.Hide(); view.Aura.Hide(); view.Cut.Hide();
            view.Strike?.Hide();
            if (view.Link != null) view.Link.enabled = false;
            view.Visible = view.Ending = false;
        }

        private ActorView ActorAt(Vector3 point)
        {
            foreach (var view in actors)
            {
                if (!view.Visible || view.Ending) continue;
                if ((view.Point + Vector3.up * 1.12f - point).sqrMagnitude < (view.IsPillar ? 2.05f : 1.49f)) return view;
            }
            return null;
        }

        private void DrawLink(LineRenderer line, Vector3 from, Vector3 to, int seed, float pulse, float opacity, Color hue)
        {
            Vector3 direction = to - from;
            Vector3 side = Vector3.Cross(Vector3.up, direction).normalized;
            line.positionCount = 11;
            for (int i = 0; i < line.positionCount; i++)
            {
                float t = i / 10f;
                float sine = Mathf.Sin(t * Mathf.PI);
                var bend = side * Mathf.Sin(t * 14 - clock * 10 + seed * 1.92f) + Vector3.up * Mathf.Cos(t * 11 - clock * 13);
                line.SetPosition(i, Vector3.Lerp(from, to, t) + bend * (sine * .19f * pulse));
            }
            line.widthMultiplier = .035f + pulse * .039f;
            line.startColor = Opacity(hue, opacity * .67f);
            line.endColor = Opacity(Ivory, opacity);
            line.enabled = true;
        }
    }
}


using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class SovereignIndicators
    {
        private const int PillarCount = 3;
        private readonly ActorView[] actors = new ActorView[SovereignCombat.ObstacleCapacity + PillarCount + 2];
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
            internal Renderer[] Original;
            internal bool[] OriginalHidden;
            internal ModelView Model;
            internal Layer Portal, Aura, Cut;
            internal LineRenderer Link;
            internal Color Hue;
            internal Vector3 Point;
            internal Quaternion Rotation;
            internal float Age, Wear, Exit;
            internal int LastStrike;
            internal bool Visible, Ending, Departed;
            internal bool IsGuardian => Kind == RuinHazardKind.Guardian;
            internal bool IsPillar => Kind == RuinHazardKind.Pillar;
            internal bool IsStaff => IsGuardian && Slot == 1;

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

            internal void Spectral(Color hue, float floor, float height, float reveal, float opacity, MaterialPropertyBlock paint)
            {
                paint.Clear();
                paint.SetColor(SpectralEdge, hue);
                paint.SetFloat(Reveal, reveal);
                paint.SetFloat(Fade, opacity);
                paint.SetVector(Height, new Vector4(floor, 1 / height, 0, 0));
                for (int i = 0; i < renderers.Length; i++)
                    for (int j = 0; j < tones[i].Length; j++)
                    {
                        paint.SetColor(Tint, Color.Lerp(tones[i][j], Garnet * .70f, .58f));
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
            actors[i++] = BuildActor(RuinHazardKind.Guardian, 0, data.BladeGuardian, BladeTint);
            actors[i] = BuildActor(RuinHazardKind.Guardian, 1, data.StaffGuardian, StaffTint);
        }

        private ActorView BuildActor(RuinHazardKind kind, int slot, NetworkObject source, Color hue)
        {
            var model = VisualModel(source);
            var clone = Instantiate(model, localRoot);
            var view = new ActorView
            {
                Kind = kind,
                Slot = slot,
                Hue = hue,
                Model = new ModelView(clone, kind == RuinHazardKind.Guardian ? rig.apparition : rig.mineral),
                Portal = new Layer(localRoot, "Ruin emergence seal", rig.seal, rig.energy),
                Aura = new Layer(localRoot, "Ruin actor aura", rig.helix, rig.energy),
                Cut = new Layer(localRoot, "Ruin actor filament", rig.fissure, rig.energy)
            };
            if (view.IsPillar) view.Link = MakeLine("Pillar to core", rig.ribbon, .095f);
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
                    FadeActor(view);
            }
        }

        private void TrackActor(ActorView view, NetworkObject obj)
        {
            view.RestoreOriginal();
            view.Source = obj;
            view.Id = obj.Id;
            view.Ending = view.Departed = false;
            view.Visible = true;
            view.LastStrike = int.MinValue;
            view.Wear = 0;
            view.Point = obj.transform.position;
            view.Rotation = obj.transform.rotation;
            view.Original = VisualModel(obj).GetComponentsInChildren<Renderer>(true);
            view.OriginalHidden = new bool[view.Original.Length];
            for (int i = 0; i < view.Original.Length; i++)
            {
                view.OriginalHidden[i] = view.Original[i].forceRenderingOff;
                view.Original[i].forceRenderingOff = true;
            }
            view.Model.Root.SetActive(true);
            if (view.IsGuardian) view.Guardian = obj.GetComponent<EncounterSummon>();
            else
            {
                view.Obstacle = obj.GetComponent<EncounterObstacle>();
                view.Focus = obj.GetComponent<EncounterFocus>();
            }

            float lifetime = view.IsPillar ? boss.Sovereign.PillarLifetime : boss.Sovereign.FractureLifetime;
            float age = view.IsGuardian ? Age(view.Guardian.VisualStartTick) : Age(view.Obstacle.EndTick) + lifetime;
            if (age is < -.12f or > .4f) return;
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
                Energy(view.Cut, point + Vector3.up * .058f, rotation, Vector3.one * width, Garnet, view.Hue,
                    .73f * flare + view.Wear * .30f);
            }
        }

        private void DrawGuardian(ActorView view)
        {
            var actor = view.Guardian;
            view.Age = Mathf.Max(0, Age(actor.VisualStartTick));
            float rise = Mathf.SmoothStep(0, 1, Mathf.Clamp01(view.Age / .57f));
            float remaining = actor.VisualRemaining(clock);
            float fade = Mathf.Clamp01(remaining / .48f);
            int elapsed = tick - actor.VisualStrikeTick;
            var timing = actor.VisualAttack.Timing;
            var window = CombatRules.Window(timing, elapsed, delta);
            bool ready = actor.VisualStriking && window == ActionWindow.Windup;
            bool active = actor.VisualStriking && window == ActionWindow.Active;
            float warm = ready ? Mathf.Clamp01(elapsed * delta / timing.Windup) : active ? 1 : 0;
            var point = view.Point;
            var facing = view.Rotation;
            var front = facing * Vector3.forward;
            view.Model.Root.transform.SetPositionAndRotation(point + Vector3.down * (.32f * (1 - rise)), facing);
            view.Model.Root.transform.localScale = Vector3.one;
            var color = view.Hue;
            float recentHit = Age(actor.FeedbackTick - CombatRules.Ticks(.65f, delta));
            if (actor.FeedbackTick > 0 && recentHit is >= 0 and < .15f)
                color = Color.Lerp(color, Ivory, 1 - recentHit / .15f);
            view.Model.Spectral(color, point.y, 2.25f, Mathf.Min(.13f + .87f * rise, .09f + .91f * fade),
                (.64f + .22f * rise) * fade, paint);

            Energy(view.Portal, point + Vector3.up * .053f, facing * Quaternion.Euler(0, clock * 33, 0),
                Vector3.one * (view.IsStaff ? 1.30f : 1.05f), Garnet, view.Hue, (1 - rise) * .94f, 1.3f);
            var center = point + Vector3.up * (view.IsStaff ? 1.36f : 1.05f);
            Energy(view.Aura, center, facing * Quaternion.Euler(view.IsStaff ? 16 : -11, clock * (view.IsStaff ? 131 : 64), 0),
                new Vector3(.53f + warm * .23f, .68f + warm * .31f, .53f + warm * .23f), Garnet, view.Hue,
                (.26f + warm * .34f) * fade, view.IsStaff ? -1.8f : 1.35f);
            if (ready || active)
            {
                view.Cut.Filter.sharedMesh = view.IsStaff ? rig.lens : rig.crescent;
                var position = center + front * (view.IsStaff ? .43f : .22f);
                Energy(view.Cut, position, facing * Quaternion.Euler(0, view.IsStaff ? clock * 86 : warm * 33, view.IsStaff ? 18 : 14),
                    Vector3.one * (view.IsStaff ? .13f + warm * .30f : .45f + warm * 1.14f),
                    Garnet, view.Hue, active ? .88f : warm * .69f, 2.1f, view.IsStaff ? 2 : 0);
            }
            int impact = actor.VisualStrikeTick + CombatRules.Ticks(timing.Windup, delta);
            if (active && !view.IsStaff && Age(impact) < ContactLinger && ReachedNewStamp(impact, tick, ref view.LastStrike))
                Emit(rig.sparks, center + front * 1.1f, front * 3, view.Hue, .10f, .29f, 7);
        }

        private void FadeActor(ActorView view)
        {
            if (!view.Ending)
            {
                view.Exit = Time.time;
                view.Ending = view.Departed = true;
                if (view.IsPillar) view.Link.enabled = false;
                var point = view.Point + Vector3.up * (view.IsGuardian ? .91f : .52f);
                Emit(rig.sparks, point, Vector3.up * 1.65f, view.Hue, .13f, .40f, view.IsPillar ? 14 : 8);
                if (view.IsGuardian)
                    Emit(rig.dust, point, Vector3.up * .9f, Opacity(Garnet, .56f), .44f, .58f, 5);
                else
                {
                    GroundDebris(view.Point, view.Hue, view.IsPillar ? 12 : 7, view.IsPillar ? 1 : .65f);
                    Ring(view.Point, view.Rotation, .23f, view.IsPillar ? 1.85f : 1.05f, 360, .46f, view.Hue, .77f);
                }
            }

            float fade = 1 - Mathf.Clamp01((Time.time - view.Exit) / (view.IsGuardian ? .65f : .57f));
            if (fade <= 0)
            {
                HideActor(view);
                return;
            }
            if (view.IsGuardian)
                view.Model.Spectral(view.Hue, view.Point.y - .13f, 2.24f, fade, fade * .82f, paint);
            else
                view.Model.MineralPose(view.Point, view.Rotation, new Vector3(1, .55f + fade * .45f, 1),
                    view.Hue, fade, Mathf.Max(view.Wear, .72f), fade * .55f, view.IsPillar, paint);
            Energy(view.Portal, view.Point + Vector3.up * .053f, view.Rotation, Vector3.one * (1.12f + (1 - fade) * .24f),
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
            if (view.IsPillar) view.Link.enabled = false;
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

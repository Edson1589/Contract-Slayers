using Fusion;
using UnityEngine;
using CryptCue = ContractSlayers.CryptAudio.Cue;

namespace ContractSlayers
{
    public sealed partial class CryptMarkers
    {
        private readonly SummonView[] summons = new SummonView[CryptCombat.SummonCapacity];
        private readonly FocusView[] foci = new FocusView[CryptCombat.CircleCapacity];
        private readonly HunterView[] hunters = new HunterView[HunterCapacity];
        private readonly Layer[] orbit = new Layer[3];
        private Layer armorGlow, eyeGlow, axeRune, crown, outerFog, innerFog;
        private int pactStamp, atmosphericBeat, pactImpactStamp;
        private Vector3 auraOrigin;

        private sealed class FocusView
        {
            internal Layer Seal, Inner, Plume, Damage, Warning;
            internal GameObject Fragments;
            internal BodyLook DebrisLook;
            internal int BreakStamp, Beat;
            internal NetworkId Id, LastArrival, LastExit;
            internal CryptPropVisual Visual;
            internal Vector3 LastPoint;
            internal float LastRadius;
        }

        private sealed class SummonView
        {
            internal NetworkId Id, LastExit;
            internal BodyLook Look, ExitLook;
            internal CryptSkeletonVisual Actor, Exit;
            internal Layer Aura, Glyph, Warning;
            internal LineRenderer Link;
            internal Vector3 Position;
            internal Quaternion Rotation;
            internal int SpawnStamp, TellStamp, StrikeStamp, LastPose;
            internal float Remaining, GoneAt, LastPhase;
            internal bool Violent, WasLinked;
        }

        private sealed class HunterView
        {
            internal NetworkObject Object;
            internal Layer Snare;
            internal int Frame;
        }

        private void WarmEncounter()
        {
            armorGlow = NewLayer("Pact sigils");
            eyeGlow = NewLayer("Pact eyes");
            axeRune = NewLayer("Pact axe runes");
            crown = NewLayer("Pact mantle");
            outerFog = NewLayer("Outer crypt mists");
            innerFog = NewLayer("Inner crypt mists");
            for (int i = 0; i < orbit.Length; i++) orbit[i] = NewLayer("Orbiting soul");
            for (int i = 0; i < foci.Length; i++)
            {
                var fragments = Make(debris, "Ritual fragments");
                foci[i] = new FocusView
                {
                    Seal = NewLayer("Necromantic outer circle"), Inner = NewLayer("Necromantic inner circle"),
                    Plume = NewLayer("Necromantic conduit"), Damage = NewLayer("Necromantic focus cracks"),
                    Warning = NewLayer("Necromantic warning", rig.warning), Fragments = fragments,
                    DebrisLook = new BodyLook(fragments.GetComponentsInChildren<Renderer>(true), rig.apparition)
                };
            }

            for (int i = 0; i < summons.Length; i++)
            {
                var view = summons[i] = new SummonView
                {
                    Aura = NewLayer("Linked skeleton aura"),
                    Glyph = NewLayer("Skeleton materialization"),
                    Warning = NewLayer("Skeleton attack warning", rig.warning),
                    Link = NewTether(),
                    GoneAt = float.NegativeInfinity
                };
            }
            for (int i = 0; i < hunters.Length; i++) hunters[i] = new HunterView { Snare = NewLayer("Slow on hunter") };
        }

        private void ResetEncounterStamps()
        {
            pactStamp = atmosphericBeat = pactImpactStamp = 0;
            foreach (var view in foci)
            {
                view.BreakStamp = view.Beat = 0;
                view.LastArrival = view.LastExit = default;
            }
            foreach (var view in summons)
            {
                view.SpawnStamp = view.TellStamp = view.StrikeStamp = 0;
                view.LastExit = default;
            }
            foreach (var view in hunters) view.Object = null;
        }

        private void ClearEncounter()
        {
            foreach (var view in foci)
            {
                view.Id = default;
                view.Visual = null;
                view.DebrisLook.Restore();
                view.Fragments.SetActive(false);
            }
            foreach (var view in summons)
            {
                view.Link.enabled = false;
                view.Look?.Restore();
                HideRemnant(view);
                view.Actor = null;
                view.Id = default;
                view.GoneAt = float.NegativeInfinity;
            }
        }

        private void DrawPact(BossState state)
        {
            if (boss.Phase < 2 || boss.CryptPactTick <= 0) return;

            int started = boss.CryptPactTick;
            float age = Age(started);
            float transition = boss.Definition.TransitionDuration;
            if (started > pactStamp && age >= 0)
            {
                pactStamp = started;
                auraOrigin = Ground;
                ClearEncounter();
                if (age < .45f)
                {
                    if (age <= .23f) sound?.Play(CryptCue.RitualTell, chest.position, .83f, EncounterAudio.WarningPriority, .76f);
                    Portal(Ground, 2.7f, Mathf.Max(.38f, transition), Violet);
                    Mist(Ground + Vector3.up * .27f, 12, 1.8f, 1.12f);
                    Spirits(Ground + Vector3.up * .4f, 20, 1.34f, 2.2f, Soul);
                }
            }
            phasePower = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, transition, age));
            int peak = CryptAnimations.PactImpactTick(started, transition, delta);
            if (AcceptCue(peak, Age(peak), .43f, ref pactImpactStamp))
            {
                if (Age(peak) <= .26f) sound?.Play(CryptCue.PactSurge, chest.position, .97f, 28);
                Portal(Ground, 5.8f, 1.42f, Lilac);
                AddBurst(rig.seal, Ground + Vector3.up * .144f, Facing,
                    new Vector3(.8f, 1, .8f), new Vector3(7.1f, 1, 7.1f), Surface.Seal, Soul, .87f, .94f);
                Sparks(chest.position, Lilac, 23, 4.0f);
                Spirits(Ground + Vector3.up * .9f, 18, 1.4f, 3.2f, Soul);
                ArmorChips(chest.position, 10, new Color(.39f, .29f, .58f));
            }

            if (!boss.CryptVanished)
            {
                float glow = (.42f + .36f * phasePower) * (.88f + .12f * Mathf.Sin(clock * 5));
                var sigilSize = new Vector3(.50f, 1, .45f) * (.75f + .25f * phasePower);
                Paint(armorGlow, rig.seal, chest.position, SurfaceFacing(chest) * Quaternion.Euler(90, clock * -17, 0),
                    sigilSize, Surface.Seal, Lilac, glow);
                Paint(eyeGlow, rig.eyes, helm.position, SurfaceFacing(helm), Vector3.one * .38f,
                    Surface.Eye, Soul, Mathf.Clamp01((phasePower - .18f) * 2));
                var face = SurfaceFacing(axe);
                Paint(axeRune, rig.seal, axe.position + face * Vector3.forward * .038f,
                    face * Quaternion.Euler(85, clock * -18, 0), Vector3.one * (.36f + phasePower * .18f),
                    Surface.Seal, Lilac, phasePower * .72f);
                Paint(crown, rig.veil, Ground, Quaternion.Euler(0, clock * -44, 0),
                    new Vector3(1.15f, 2.58f, 1.15f), Surface.Veil, Lilac, glow * .65f);
                for (int i = 0; i < orbit.Length; i++)
                {
                    float a = clock * (UiFeedback.ReducedMotion ? .86f : 1.65f) + i * Mathf.PI * 2 / orbit.Length;
                    var point = Ground + new Vector3(Mathf.Sin(a) * 1.22f, 1.34f + Mathf.Sin(a * 2.1f) * .47f, Mathf.Cos(a) * 1.22f);
                    Paint(orbit[i], rig.wisp, point, Quaternion.Euler(20, -a * Mathf.Rad2Deg, 25),
                        Vector3.one * (.29f + i * .06f), Surface.Veil, Soul, phasePower * .82f);
                }
                SetAccent(chest.position - transform.forward * .54f, Lilac, state == BossState.PhaseTransition ?
                    .8f + phasePower * 1.55f : .75f, 3.9f);
            }
            Paint(outerFog, rig.veil, auraOrigin, Quaternion.Euler(0, 14 + clock * 2.8f, 0),
                new Vector3(7.7f, 1.55f, 7.7f), Surface.Veil, Violet, phasePower * .30f, tint: new Color(.115f, .066f, .21f));
            Paint(innerFog, rig.veil, auraOrigin, Quaternion.Euler(0, 84 - clock * 1.8f, 0),
                new Vector3(5.1f, .95f, 5.1f), Surface.Veil, Lilac, phasePower * .19f);
            if (phasePower > .18f && tick >= atmosphericBeat)
            {
                atmosphericBeat = tick + Ticks(.68f);
                var edge = auraOrigin + Quaternion.Euler(0, tick % 360, 0) * Vector3.forward * Between(3.4f, 8.1f);
                Mist(edge + Vector3.up * .18f, 2, .85f, 1.61f);
                Spirits(edge + Vector3.up * .33f, 3, .77f, .75f, Soul);
                if (!boss.CryptVanished && state == BossState.PhaseTransition)
                {
                    Sparks(helm.position, Soul, 5, 1.28f);
                    Sparks(chest.position, Lilac, 7, 1.46f);
                }
            }
        }

        private void SetAccent(Vector3 at, Color color, float intensity, float radius)
        {
            if (intensity <= .035f) return;
            illuminate = true;
            rig.accent.transform.position = at;
            rig.accent.color = color / Mathf.Max(1, color.maxColorComponent);
            rig.accent.intensity = UiFeedback.ReducedMotion ? intensity * .5f : intensity;
            rig.accent.range = radius;
            if (!rig.accent.enabled) rig.accent.enabled = true;
        }

        private void DrawEncounter(BossState state)
        {
            if (state == BossState.PhaseTransition)
            {
                ClearEncounter();
                return;
            }

            for (int i = 0; i < foci.Length; i++)
            {
                var ritual = boss.CryptRitualAt(i);
                DrawFocus(foci[i], ritual, boss.CryptFocus(ritual.FocusId), i);
            }
            for (int i = 0; i < summons.Length; i++) DrawSummon(summons[i], boss.CryptSummonAt(i));
            DrawHunters();
        }

        private void DrawRitualWarnings(float weight)
        {
            float radius = boss.Crypt.CircleRadius;
            for (int i = 0; i < boss.CryptRitualCount; i++)
            {
                var center = boss.CryptRitualAt(i).Center;
                Paint(foci[i].Seal, rig.seal, center + Vector3.up * .061f, Quaternion.Euler(0, -clock * 32, 0),
                    new Vector3(radius, 1, radius), Surface.Seal, Lilac, .45f + .45f * weight);
                Sector(foci[i].Warning, center, Vector3.forward, radius, 360, Sigil.Ritual, Lilac, weight, false);
            }
        }

        private void DrawFocus(FocusView view, CryptRitual ritual, EncounterFocus focus, int slot)
        {
            int broken = ritual.BreakTick;
            float breakAge = Age(broken);
            if (AcceptCue(broken, breakAge, .44f, ref view.BreakStamp))
            {
                Vector3 impact = ritual.Center;
                if (breakAge <= .24f) sound?.Queue(CryptCue.RitualBreak, impact + Vector3.up, .88f, 35);
                float radius = boss.Crypt.CircleRadius;
                var size = new Vector3(radius, 1, radius);
                AddBurst(rig.seal, impact + Vector3.up * .078f, Facing, size, size * .13f,
                    Surface.Seal, Lilac, 1, .42f);
                AddBurst(rig.veil, impact, Facing, new Vector3(.4f, .56f, .4f), new Vector3(1.75f, 3.1f, 1.75f),
                    Surface.Veil, Soul, .94f, .96f);
                GroundImpact(impact, radius * .67f, 8, true);
                ArmorChips(impact + Vector3.up * .71f, 20, new Color(.55f, .27f, .82f));
                Spirits(impact + Vector3.up, 20, 1.3f, 2.85f, Soul);
            }
            float fade = broken > 0 && breakAge < boss.Crypt.CircleHoldout ? 1 - Mathf.InverseLerp(.05f, 1.15f, breakAge) : 0;
            if (fade > .03f)
            {
                SetModel(view.Fragments, ritual.Center, Quaternion.identity);
                Dissolve(view.DebrisLook, ritual.Center.y - .2f, 1.1f, fade, fade, Lilac);
            }
            else view.Fragments.SetActive(false);

            if (focus == null || !focus.Active)
            {
                if (view.Id != default && view.Id != view.LastExit && (broken <= 0 || breakAge > .65f))
                {
                    view.LastExit = view.Id;
                    sound?.Queue(CryptCue.StepVanish, view.LastPoint, .32f, 86, .81f);
                    var size = new Vector3(view.LastRadius, 1, view.LastRadius);
                    AddBurst(rig.seal, view.LastPoint + Vector3.up * .08f, Facing, size, size * .43f,
                        Surface.Seal, Lilac, .72f, .82f);
                    Mist(view.LastPoint + Vector3.up * .24f, 4, 1.5f, .8f);
                }
                view.Id = default;
                view.Visual = null;
                return;
            }

            var ground = focus.transform.position;
            var center = ground + Vector3.up * .96f;
            var radiusNow = focus.VisualRadius;
            float weak = 1 - Mathf.Clamp01(focus.Health / Mathf.Max(1, focus.MaxHealth));
            float beat = .88f + Mathf.Sin(clock * (4 + weak * 6)) * .12f;
            var scale = new Vector3(radiusNow, 1, radiusNow);
            if (view.Id != focus.Object.Id)
            {
                view.Id = focus.Object.Id;
                view.Visual = focus.GetComponentInChildren<CryptPropVisual>();
            }
            view.Visual?.Loop(clock);
            if (view.Id != view.LastArrival)
            {
                Portal(ground, radiusNow, .92f, Lilac);
                if (boss.Pattern == BossPattern.CryptCircle && boss.InSequence)
                    sound?.Queue(CryptCue.RitualTell, center, .64f, 46, 1.12f);
                view.LastArrival = view.Id;
                view.Beat = tick + Ticks(.12f * (slot + 1));
            }
            view.LastPoint = ground;
            view.LastRadius = radiusNow;
            Paint(view.Seal, rig.seal, ground + Vector3.up * .068f, Quaternion.Euler(0, clock * 19, 0),
                scale, Surface.Seal, Lilac, (.92f - weak * .22f) * beat, tint: Violet);
            Paint(view.Inner, rig.seal, ground + Vector3.up * .084f, Quaternion.Euler(0, 36 - clock * 29, 0),
                scale * .61f, Surface.Seal, Soul, .70f * beat);
            Paint(view.Plume, rig.veil, ground, Quaternion.Euler(0, clock * 64, 0),
                new Vector3(.94f, 2.2f, .94f), Surface.Veil, Lilac, (.69f - weak * .25f) * beat);
            if (weak > .04f)
                Paint(view.Damage, rig.fracture, ground + Vector3.up * .38f + transform.forward * .35f,
                    Quaternion.Euler(72, clock * 18, 0), Vector3.one * (.28f + weak * .87f),
                    Surface.Fissure, Color.Lerp(Violet, Lilac, weak), weak * .95f, 1 - weak);
            if (tick >= view.Beat)
            {
                view.Beat = tick + Ticks(.48f);
                float angle = clock * 2.3f;
                var point = ground + new Vector3(Mathf.Cos(angle), .16f, Mathf.Sin(angle)) * radiusNow * .72f;
                Spirits(point, 2, .24f, .78f, Lilac);
                if ((tick / Mathf.Max(1, Ticks(.26f)) & 1) == 0) Mist(center, 2, .38f, 1.0f);
            }
        }

        private void DrawSummon(SummonView view, EncounterSummon summon)
        {
            if (summon == null || view.Id != summon.Object.Id)
            {
                if (view.Id != default) EndSummon(view);
                if (summon == null) { DrawRemnant(view); return; }
                view.Id = summon.Object.Id;
                view.Actor = summon.GetComponentInChildren<CryptSkeletonVisual>();
                view.Look = new BodyLook(summon.GetComponentsInChildren<SkinnedMeshRenderer>(), rig.apparition);
                HideRemnant(view);
                if (view.Actor != null && (view.Exit == null || view.Exit.Controller != view.Actor.Controller))
                {
                    if (view.Exit != null) Destroy(view.Exit.gameObject);
                    var exit = Make(view.Actor.gameObject, "Skeleton remnant");
                    view.Exit = exit.GetComponent<CryptSkeletonVisual>();
                    view.ExitLook = new BodyLook(exit.GetComponentsInChildren<SkinnedMeshRenderer>(true), rig.apparition);
                }
                view.TellStamp = view.StrikeStamp = view.LastPose = 0;
                view.GoneAt = float.NegativeInfinity;
            }

            var ground = summon.transform.position;
            view.Position = ground;
            view.Rotation = summon.transform.rotation;
            view.Remaining = summon.VisualRemaining(clock);
            float age = Age(summon.VisualStartTick);
            var step = view.Actor != null ? view.Actor.Draw(summon, age, clock, delta) : null;
            if (view.Actor != null)
            {
                view.LastPose = view.Actor.State;
                view.LastPhase = view.Actor.Phase;
            }
            float rise = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, CryptSkeletonVisual.FormSeconds, age));
            if (age < CryptSkeletonVisual.FormSeconds)
            {
                Dissolve(view.Look, ground.y, 1.98f, .77f + rise * .2f, rise, Lilac);
                Paint(view.Glyph, rig.seal, ground + Vector3.up * .074f, view.Rotation * Quaternion.Euler(0, -clock * 54, 0),
                    new Vector3(.83f, 1, .83f), Surface.Seal, Lilac, 1 - rise * .65f);
            }
            else view.Look.Restore();
            if (AcceptCue(summon.VisualStartTick, age, .65f, ref view.SpawnStamp))
            {
                if (age <= .24f) sound?.Queue(CryptCue.BoneForm, ground, .69f, 59);
                Portal(ground, .95f, .74f, Lilac);
                Mist(ground + Vector3.up * .2f, 5, .49f, .73f);
                Spirits(ground + Vector3.up * .6f, 7, .48f, 1.41f, Soul);
                Shards(ground, 7);
            }

            var focus = boss.CryptFocus(summon.LinkedFocus);
            view.Link.enabled = false;
            bool linked = view.WasLinked = focus is { Active: true };
            if (linked)
            {
                Paint(view.Aura, rig.veil, ground, Quaternion.Euler(0, clock * 77, 0),
                    new Vector3(.59f, 1.74f, .59f), Surface.Veil, Lilac, .82f);
                DrawLink(view.Link, focus.transform.position + Vector3.up * .91f,
                    view.Actor != null ? view.Actor.SpiritPoint : ground + Vector3.up * 1.01f);
            }

            if (step != null)
            {
                sound?.Queue(CryptCue.BoneStep, step.position, .45f, 114, linked ? .88f : 1.08f, 11);
                if (!UiFeedback.ReducedMotion)
                    Spirits(step.position + Vector3.up * .04f, linked ? 3 : 1, .28f, .75f, linked ? Lilac : Soul);
            }

            var strike = summon.VisualAttack;
            int release = summon.VisualStrikeTick + Ticks(strike.Timing.Windup);
            if (summon.VisualStriking && CombatRules.Window(strike.Timing,
                CombatRules.RenderElapsedTicks(summon.VisualStrikeTick, clock, delta), delta) == ActionWindow.Windup)
            {
                if (AcceptCue(summon.VisualStrikeTick, Age(summon.VisualStrikeTick), .20f, ref view.TellStamp))
                    sound?.Queue(CryptCue.ArmorDrag, ground + Vector3.up, .52f, 38, 1.28f, 12);
                Sector(view.Warning, ground, summon.transform.forward, strike.Range, strike.Arc, Sigil.Crescent,
                    Danger, Mathf.InverseLerp(-strike.Timing.Windup, 0, Age(release)), false);
                if (summon.VisualWarning != null) summon.VisualWarning.enabled = false;
            }
            if (summon.VisualStriking && AcceptCue(release, Age(release), .22f, ref view.StrikeStamp))
            {
                var impact = view.Actor != null ? view.Actor.WeaponPoint : ground + Vector3.up * .91f + summon.transform.forward * .52f;
                sound?.Queue(CryptCue.SkeletonCut, impact, linked ? .74f : .63f, 48, linked ? .91f : 1.05f, 16);
                float height = Mathf.Clamp(impact.y - ground.y, .44f, 1.18f);
                Slash(ground, view.Rotation, summon.VisualAttack.Range, height, linked ? Lilac : Soul, .46f);
                Sparks(impact, linked ? Lilac : Ivory, 7, 2.1f);
            }
        }

        private void EndSummon(SummonView view)
        {
            view.Link.enabled = false;
            view.Look?.Restore();
            view.Actor = null;
            var id = view.Id;
            view.Id = default;
            if (id == view.LastExit) return;
            view.LastExit = id;
            view.GoneAt = clock;
            var ground = view.Position;
            bool violent = view.Violent = view.Remaining > .24f;
            sound?.Queue(CryptCue.BoneBreak, ground, violent ? .65f : .34f, 76, violent ? 1 : .83f, 18);
            Spirits(ground + Vector3.up * .65f, violent ? 10 : 4, .55f, 1.52f, Soul);
            if (violent) Shards(ground + Vector3.up * .41f, 11);
            Mist(ground + Vector3.up * .21f, 4, .55f, .72f);
            if (view.WasLinked && boss.CryptFocusBreakTick > 0 && Age(boss.CryptFocusBreakTick) < .75f)
                Portal(ground, .83f, .60f, Soul);
        }

        private void DrawRemnant(SummonView view)
        {
            float age = clock - view.GoneAt;
            if (view.Exit == null) return;
            if (age >= CryptSkeletonVisual.ExitSeconds) { HideRemnant(view); return; }
            float fade = 1 - Mathf.InverseLerp(0, CryptSkeletonVisual.ExitSeconds, age);
            SetModel(view.Exit.gameObject, view.Position, view.Rotation);
            view.Exit.DrawExit(view.Violent, age, clock, view.LastPose, view.LastPhase);
            Dissolve(view.ExitLook, view.Position.y - .05f, 2, .76f * fade, fade, Soul);
        }

        private static void HideRemnant(SummonView view)
        {
            if (view.Exit == null || !view.Exit.gameObject.activeSelf) return;
            view.ExitLook.Restore();
            view.Exit.gameObject.SetActive(false);
        }

        private void DrawLink(LineRenderer line, Vector3 source, Vector3 subject)
        {
            float span = Vector3.Distance(source, subject);
            var side = Vector3.Cross(Vector3.up, (subject - source).normalized);
            const int samples = 8;
            for (int i = 0; i <= samples; i++)
            {
                float t = i / (float)samples;
                float arc = Mathf.Sin(t * Mathf.PI);
                var point = Vector3.Lerp(source, subject, t);
                point += Vector3.up * (arc * Mathf.Min(1.25f, span * .35f));
                point += side * (Mathf.Sin(t * 8 - clock * 8) * arc * .13f);
                line.SetPosition(i, point);
            }
            line.startColor = new Color(.64f, .24f, 1, .74f);
            line.endColor = new Color(.67f, .69f, 1, .31f);
            line.widthMultiplier = .065f;
            line.enabled = true;
        }

        private void DrawHunters()
        {
            foreach (var player in boss.Runner.ActivePlayers)
            {
                if (!boss.Runner.TryGetPlayerObject(player, out var obj) || obj == null || !obj.IsValid ||
                    !obj.TryGetComponent<HunterController>(out var hunter)) continue;
                HunterView view = null;
                foreach (var slot in hunters) if (slot.Object == obj) { view = slot; break; }
                if (view == null)
                    foreach (var slot in hunters)
                        if (slot.Frame != frame && (slot.Object == null || !slot.Object.IsValid))
                        { view = slot; view.Object = obj; break; }
                if (view == null) continue;
                view.Frame = frame;
                float slow = hunter.VisualMovementSlowRemaining;
                if (hunter.IsStanding && slow > 0)
                {
                    Vector3 ground = hunter.transform.position;
                    Paint(view.Snare, rig.veil, ground, Quaternion.Euler(0, -clock * 83, 0),
                        new Vector3(.65f, .82f, .65f), Surface.Veil, Lilac,
                        .88f * Mathf.InverseLerp(0, .37f, slow), tint: Violet * .6f);
                }
            }
            foreach (var slot in hunters)
                if (slot.Frame != frame) slot.Object = null;
        }

        internal bool PlayHit(Vector3 point, Vector3 direction, HunterImpact impact)
        {
            if (!isActiveAndEnabled || rig == null || !wasActive) return false;
            bool heavy = impact >= HunterImpact.Heavy;
            Sparks(point, Lilac, heavy ? 13 : 7, heavy ? 3.7f : 2.1f, direction * 1.75f);
            if (heavy) Spirits(point, 4, .28f, 1.24f, Soul);
            return true;
        }

        internal bool PlayDefense(Vector3 point, Vector3 direction, DamageOutcome outcome)
        {
            if (!isActiveAndEnabled || rig == null || !wasActive) return false;
            switch (outcome)
            {
                case DamageOutcome.Parried:
                    Sparks(point, Soul, 19, 4.2f, direction * 2.65f);
                    AddBurst(rig.eyes, point, Quaternion.LookRotation(direction),
                        Vector3.one * .44f, Vector3.one * 1.2f, Surface.Eye, Color.white * 2, .9f, .22f);
                    break;
                case DamageOutcome.Blocked:
                case DamageOutcome.GuardBroken:
                    Sparks(point, Ivory, outcome == DamageOutcome.GuardBroken ? 16 : 9, 3.2f, direction * 1.74f);
                    break;
                case DamageOutcome.Hit:
                    Sparks(point, Lilac, 8, 2.8f, direction * .84f);
                    break;
                default: return false;
            }
            return true;
        }

        private void DrawDeath()
        {
            float age = Age(boss.AttemptEndedTick);
            if (AcceptCue(boss.AttemptEndedTick, age, .54f, ref deathStamp))
            {
                if (age <= .26f) sound?.Play(CryptCue.SoulWail, chest.position, .84f, 38, .74f);
                Portal(Ground, 4.5f, 1.5f, Lilac);
                Mist(Ground + Vector3.up * .6f, 12, 1.1f, 1.6f);
                Spirits(chest.position, 28, 1.02f, 3.1f, Soul);
                Sparks(chest.position, Lilac, 20, 4.5f);
            }
            float fall = CryptAnimations.DeathSeconds * CryptAnimations.Collapse;
            int collapse = boss.AttemptEndedTick + Ticks(fall);
            if (AcceptCue(collapse, Age(collapse), .35f, ref collapseStamp))
            {
                var impact = Ground + Facing * Vector3.forward * .78f;
                if (Age(collapse) <= .24f) sound?.Play(CryptCue.Collapse, impact, .94f, 34);
                GroundImpact(impact, 1.35f, 12, true);
                Spirits(axe.position, 12, .68f, 1.8f, Lilac);
            }
            if (age < fall - .15f) return;
            float remaining = 1 - Mathf.InverseLerp(fall - .15f, 3.05f, age);
            Dissolve(bossLook, Ground.y, 2.96f, remaining, remaining, Lilac, true);
            if (remaining > 0 && tick >= atmosphericBeat)
            {
                atmosphericBeat = tick + Ticks(.24f);
                Spirits(chest.position, 5, .68f, 2.2f, Soul);
                if (remaining > .48f) ArmorChips(Ground + Vector3.up * .68f, 5, new Color(.38f, .29f, .57f));
            }
        }
    }
}

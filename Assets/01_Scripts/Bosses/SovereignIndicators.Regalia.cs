
using UnityEngine;
using Cue = ContractSlayers.SovereignAudio.Cue;

namespace ContractSlayers
{
    public sealed partial class SovereignIndicators
    {
        private Layer crystalCore, coreSigil, coreVanes, shell, bodyAura, royalMark, leftEdge, rightEdge;
        private readonly Layer[] scars = new Layer[3];
        private readonly Layer[] weather = new Layer[4];
        private readonly Layer[] regalia = new Layer[5];
        private readonly ModelView[] plates = new ModelView[5];
        private readonly LineRenderer[] joints = new LineRenderer[3];
        private ModelView dyingBody;
        private int phaseStamp, phaseBurstStamp, brokenStamp, coreState, pillarLast, deathBeat, footfall, nextAmbient;
        private bool introducing;
        private float coreHitUntil, finaleFlashUntil, phaseFade, shieldLevel, deathAge;

        private void BuildRegalia()
        {
            crystalCore = new Layer(localRoot, "Ruin heart", rig.lens, rig.energy);
            coreSigil = new Layer(localRoot, "Ruin heart seal", rig.seal, rig.energy);
            coreVanes = new Layer(localRoot, "Ruin heart vanes", rig.aegis, rig.energy);
            shell = new Layer(localRoot, "Corruption aegis", rig.aegis, rig.energy);
            bodyAura = new Layer(localRoot, "Royal wake", rig.helix, rig.energy);
            royalMark = new Layer(localRoot, "Royal ground resonance", rig.seal, rig.energy);
            leftEdge = new Layer(localRoot, "Left gauntlet vein", rig.helix, rig.energy);
            rightEdge = new Layer(localRoot, "Right gauntlet vein", rig.helix, rig.energy);
            dyingBody = new ModelView(body.gameObject, rig.apparition, false);

            for (int i = 0; i < joints.Length; i++)
            {
                scars[i] = new Layer(localRoot, "Ruin armor fissure", rig.fissure, rig.energy);
                joints[i] = MakeLine("Ruin armor discharge", rig.ribbon, .052f);
            }
            for (int i = 0; i < weather.Length; i++)
                weather[i] = new Layer(localRoot, "Throne hall corruption", rig.helix, rig.energy);
            for (int i = 0; i < regalia.Length; i++)
            {
                regalia[i] = new Layer(localRoot, "Royal garnet", rig.lens, rig.energy);
                plates[i] = new ModelView(Instantiate(boss.Sovereign.ArmorShard, localRoot), rig.mineral);
            }
        }

        private void ClearRegalia()
        {
            crystalCore.Hide(); coreSigil.Hide(); coreVanes.Hide(); shell.Hide();
            bodyAura.Hide(); royalMark.Hide(); leftEdge.Hide(); rightEdge.Hide();
            foreach (var scar in scars) scar.Hide();
            foreach (var wisp in weather) wisp.Hide();
            foreach (var crystal in regalia) crystal.Hide();
            foreach (var plate in plates) plate.Root.SetActive(false);
            foreach (var joint in joints) joint.enabled = false;
            dyingBody.SetSurface(false);
            modelSkin.SetPropertyBlock(null);
            rig.keyLight.enabled = false;
            rig.bloom.weight = 0;
            coreHitUntil = finaleFlashUntil = phaseFade = shieldLevel = deathAge = 0;
            coreState = pillarLast = deathBeat = 0;
            phaseStamp = phaseBurstStamp = brokenStamp = nextAmbient = int.MinValue;
            introducing = false;
        }

        private void UpdatePhase()
        {
            float duration = boss.Definition.TransitionDuration;
            bool final = boss.Phase == 3;
            float burstTime = SovereignAudio.TransitionBurstTime(boss.Phase, duration);
            if (boss.Phase > phase && ReachedNewStamp(boss.SovereignPhaseTick, tick, ref phaseStamp))
            {
                phase = boss.Phase;
                ClearPool();
                if (Age(phaseStamp) < burstTime)
                {
                    audio?.Play(final ? Cue.PhaseThreeCharge : Cue.PhaseTwoCharge, CorePoint, .90f, 16);
                    Ring(Ground, body.rotation, final ? 5.4f : 3.8f, .48f, 360, burstTime, Crimson, .58f);
                }
            }
            float age = Age(phaseStamp);
            if (phase < 2 || age < burstTime || age > duration + .12f || phaseBurstStamp == phaseStamp) return;
            phaseBurstStamp = phaseStamp;
            audio?.Play(final ? Cue.PhaseThreeBurst : Cue.PhaseTwoBurst, Ground, final ? 1 : .92f, 18);
            float radius = final ? 9.2f : 6.2f;
            CameraPulse(Ground, final ? .042f : .028f);
            Ring(Ground, body.rotation, .48f, radius, 360, .83f, final ? Ivory : Gold, .96f);
            if (final) Ring(Ground + Vector3.up * .035f, body.rotation, 1.15f, radius * .76f, 360, .66f, Magenta, .74f);
            Burst(rig.spire, Ground, transform.rotation, new Vector3(.68f, 1.3f, .68f), new Vector3(2.4f, 5.9f, 2.4f),
                final ? .82f : .59f, Garnet, final ? Crimson : Gold);
            Emit(rig.sparks, CorePoint, Vector3.up * 4.3f, final ? Ivory : Crimson, .19f, .69f, final ? 28 : 16, 4.3f);
            Emit(rig.chips, CorePoint, Vector3.up * 3.5f, Stone, .21f, .86f, final ? 20 : 9, 3.4f);
        }

        private void DrawIntroduction()
        {
            introducing = true;
            float charge = Mathf.SmoothStep(0, 1, Mathf.Clamp01(boss.PresentationAge / 2.4f));
            DrawCore(Color.Lerp(Garnet, Gold, charge), .18f + .43f * charge, .34f + .20f * charge, 0, charge * .4f, charge);
            DrawAtmosphere(.58f, charge * .42f, 0);
            Energy(royalMark, crownAnchor.position + Vector3.up * .27f, crownAnchor.rotation,
                Vector3.one * (.25f + charge * .39f), Garnet, Gold, charge * .63f, .73f);
        }

        private void EndIntroduction()
        {
            if (!introducing) return;
            introducing = false;
            if (boss.AttemptSeconds > .5f) return;
            Ring(Ground, body.rotation, .72f, 3.85f, 360, .61f, Gold, .66f);
            Emit(rig.sparks, CorePoint, Vector3.up * 2.2f, Gold, .14f, .38f, 11, 2.8f);
        }

        private void DrawRegalia(BossState state)
        {
            bool open = boss.CoreVisuallyExposed;
            bool casting = boss.InSequence && SovereignCombat.Ultimate(boss.ActionPattern) &&
                state is BossState.Preparation or BossState.Attacking;
            bool stagger = state == BossState.Staggered;
            float breakAge = Age(boss.SovereignProtectionBrokenTick);
            bool weakened = boss.SovereignProtectionBrokenTick > 0 && breakAge >= 0 && breakAge < boss.Sovereign.BrokenProtectionDuration;
            float charge = casting
                ? Mathf.Clamp01(boss.VisualElapsedTicks * delta / Mathf.Max(.1f, boss.AttackTiming.Windup))
                : 0;
            float clockWave = .5f + .5f * Mathf.Sin(clock * (phase == 3 ? 8.2f : 4.3f));
            float transition = state == BossState.PhaseTransition ? Mathf.Clamp01(Age(phaseStamp) / boss.Definition.TransitionDuration) : 1;
            float transitionPulse = state == BossState.PhaseTransition ? Mathf.Sin(transition * Mathf.PI) : 0;
            float hit = Mathf.Clamp01((coreHitUntil - Time.time) / .34f);
            float finale = Mathf.Clamp01((finaleFlashUntil - Time.time) / .33f);
            phaseFade = Mathf.MoveTowards(phaseFade, (phase - 1) * .5f, Time.deltaTime * 1.45f);

            int sign = open ? 1 : casting ? 2 : phase == 3 || stagger || weakened ? 3 : 0;
            var edge = sign == 1 ? Color.Lerp(Gold, Ivory, .57f + hit * .43f) :
                sign == 2 ? Color.Lerp(Crimson, Ivory, charge * .67f + finale * .31f) :
                sign == 3 ? Color.Lerp(Crimson, Magenta, clockWave * .65f) : Color.Lerp(Garnet, Gold, .36f + clockWave * .17f);
            float energy = .27f + phaseFade * .32f + transitionPulse * .37f + hit * .43f;
            float reveal = open ? 1 : casting ? .49f + charge * .43f : .38f;
            DrawCore(edge, energy, reveal, sign, charge, clockWave);

            if (sign != coreState)
            {
                if (open) audio?.Play(Cue.CoreOpen, CorePoint, .76f, 29);
                if (open || coreState == 1 || coreState == 2)
                {
                    Burst(rig.seal, CorePoint, coreAnchor.rotation * Quaternion.Euler(90, 0, 0),
                        Vector3.one * .24f, Vector3.one * (open ? .96f : .53f), open ? .48f : .30f,
                        Garnet, open ? Ivory : Crimson);
                    Emit(rig.sparks, CorePoint, coreAnchor.forward * (open ? 2.6f : 1.2f), edge, .11f, .43f, open ? 10 : 5);
                }
                coreState = sign;
            }
            if (weakened && breakAge < .25f && ReachedNewStamp(boss.SovereignProtectionBrokenTick, tick, ref brokenStamp))
            {
                audio?.Play(Cue.CoreOpen, CorePoint, .91f, 26, .84f);
                Ring(Ground, transform.rotation, 2.3f, 4.85f, 360, .61f, Ivory);
                Burst(rig.aegis, CorePoint, body.rotation, Vector3.one * 2.5f, Vector3.one * .32f, .46f, Garnet, Gold);
                Emit(rig.sparks, CorePoint, -Vector3.up * 1.4f, Gold, .15f, .64f, 20, 3.7f);
            }

            DrawShield(clockWave);
            DrawArmor(edge, energy + charge * .38f, transition, 1);
            DrawAtmosphere(1, charge, finale + transitionPulse * .37f);
            DrawFeet(state);
        }

        private void DrawCore(Color hue, float strength, float openness, int mode, float charge, float wave)
        {
            var point = CorePoint;
            var rotation = coreAnchor.rotation;
            float pulse = .88f + wave * .18f;
            float size = (.16f + .20f * openness + .20f * charge) * pulse;
            if (!victory)
            {
                paint.Clear();
                paint.SetColor(EmissionColor, Color.Lerp(Crimson, hue, openness) * (.48f + strength + charge * .65f));
                modelSkin.SetPropertyBlock(paint);
            }
            Energy(crystalCore, point, rotation * Quaternion.Euler(25, clock * (34 + charge * 49), 12),
                new Vector3(size, size * 1.17f, size * .48f), Garnet, hue, strength * .61f + openness * .23f, 1.26f + charge * 2, 2);
            var sealFacing = rotation * Quaternion.AngleAxis(clock * (32 + 40 * charge), Vector3.forward) * Quaternion.Euler(90, 0, 0);
            Energy(coreSigil, point + coreAnchor.forward * .095f, sealFacing,
                Vector3.one * (size * 1.91f), Garnet, mode == 1 ? Ivory : Gold, (.16f + openness * .44f) * pulse);
            Energy(coreVanes, point + coreAnchor.forward * .05f, rotation * Quaternion.Euler(0, -clock * 64, 0),
                new Vector3(.42f + charge * .31f, .55f + charge * .46f, .29f),
                Garnet, mode == 1 ? Crimson : hue, ((1 - openness) * .47f + charge * .39f) * pulse, -1.5f);
        }

        private void DrawShield(float wave)
        {
            if (activePillars < pillarLast && activePillars > 0)
                Ring(Ground, body.rotation, 1.8f, 3.16f, 360, .43f, Gold, .69f);
            pillarLast = activePillars;
            shieldLevel = Mathf.MoveTowards(shieldLevel, activePillars / 3f, Time.deltaTime * 3.6f);
            var center = Vector3.Lerp(Ground, CorePoint, .86f);
            float radius = 2.45f + shieldLevel * .78f;
            Energy(shell, center, transform.rotation * Quaternion.Euler(0, clock * 31, 0),
                new Vector3(radius, radius * 1.55f, radius), Garnet, Gold, shieldLevel * (.18f + wave * .18f), 1.42f);
        }

        private void DrawArmor(Color hue, float energy, float transition, float presence)
        {
            var rotation = body.rotation;
            Color heated = phase == 1 ? Garnet : phase == 2 ? Crimson : Magenta;
            float fists = (.16f + phaseFade * .24f) * presence;
            Energy(leftEdge, leftFist.position, leftFist.rotation * Quaternion.Euler(0, -clock * 39, 0),
                new Vector3(.45f, .62f, .45f), Garnet, heated, fists, 1.16f);
            Energy(rightEdge, rightFist.position, rightFist.rotation * Quaternion.Euler(0, clock * 46, 0),
                new Vector3(.53f, .67f, .53f), Garnet, heated, fists + phaseFade * .05f, -1.37f);
            float fracture = phase == 3 ? transition : 0;
            float flicker = .78f + .22f * Mathf.Sin(clock * 7.1f + Mathf.Sin(clock * 5.5f));
            for (int i = 0; i < scars.Length; i++)
            {
                float side = i - 1;
                var anchor = i == 0 ? leftPauldron : i == 1 ? coreAnchor : rightPauldron;
                var point = anchor.position + anchor.forward * .075f;
                Energy(scars[i], point, anchor.rotation * Quaternion.Euler(89, 0, side * 37),
                    Vector3.one * (i == 1 ? .57f : .43f), Garnet, hue, phaseFade * flicker * (.36f + energy * .37f) * presence, 1.45f);
                if (fracture * presence > .08f && (!reduced || i == 1))
                    DrawLink(joints[i], point, crownAnchor.position + crownAnchor.right * (side * .46f),
                        i + 8, flicker, .66f * fracture * presence, Magenta);
                else joints[i].enabled = false;
            }

            for (int i = 0; i < regalia.Length; i++)
            {
                bool visible = phase > 1 && phaseFade > .05f && presence > .08f && (!reduced || i < 3);
                if (!visible)
                {
                    plates[i].Root.SetActive(false);
                    regalia[i].Hide();
                    continue;
                }
                float angle = clock * (phase == 3 ? 34 : 22) + i * 72;
                var orbit = rotation * Quaternion.Euler(0, angle, 0);
                float radius = (phase == 3 ? 2.40f : 1.90f) + Mathf.Sin(clock * 2 + i * 2.03f) * .25f;
                var position = Ground + orbit * Vector3.forward * radius + Vector3.up * (2.46f + Mathf.Sin(clock * 2.7f + i * 1.92f) * .75f);
                var spin = orbit * Quaternion.Euler(clock * (32 + i * 3.7f), 0, 28 + 20 * i);
                bool armor = fracture > .15f && i % 2 == 0;
                plates[i].Root.SetActive(armor);
                if (armor)
                {
                    plates[i].MineralPose(position, spin, Vector3.one * (.38f + i * .041f),
                        Crimson, presence, .62f, .57f + energy * .41f, false, paint);
                    regalia[i].Hide();
                }
                else Energy(regalia[i], position, spin, Vector3.one * (.15f + i * .022f), Garnet, heated,
                    (.39f + .28f * phaseFade) * presence, 1.72f, 2, i);
            }
            var bodyCenter = Vector3.Lerp(Ground, CorePoint - coreAnchor.forward * .28f, .94f);
            Energy(bodyAura, bodyCenter, rotation * Quaternion.Euler(0, -clock * 49, 12),
                new Vector3(2.01f + energy * .87f, 2.72f, 2.01f + energy * .87f),
                Garnet, heated, phaseFade * (.14f + energy * .33f) * presence, -1.56f);
            float basePulse = .4f + .6f * Mathf.Pow(.5f + .5f * Mathf.Sin(clock * 2.5f), 3);
            Energy(royalMark, Ground + Vector3.up * .047f, transform.rotation * Quaternion.Euler(0, clock * 14, 0),
                Vector3.one * (2.2f + phaseFade * .72f), Garnet, Magenta, (phase == 3 ? .38f : .13f) * basePulse * presence, .60f);
        }

        private void DrawAtmosphere(float presence, float charge, float peak)
        {
            float strength = phaseFade * presence;
            for (int i = 0; i < weather.Length; i++)
            {
                float angle = 29 + 93 * i;
                var orientation = Quaternion.Euler(0, angle, 0);
                float radius = 10.6f + i * .94f;
                Vector3 point = Floor + orientation * Vector3.forward * radius + Vector3.up * (1.32f + .24f * Mathf.Sin(clock + i));
                Energy(weather[i], point, orientation * Quaternion.Euler(0, clock * 18f, 19 - i * 13),
                    new Vector3(.72f, 1.4f, .72f), Garnet, Magenta, (reduced ? .09f : .24f) * strength, .74f, 0, i);
            }
            if (!victory && !reduced && tick >= nextAmbient)
            {
                int index = Mathf.Abs(tick % weather.Length);
                var point = strength > .15f ? weather[index].Transform.position : CorePoint;
                Emit(rig.sparks, point, Vector3.up * .58f, Opacity(phase == 1 ? Crimson : Magenta, .58f),
                    .084f, .69f, 2, .65f);
                nextAmbient = tick + CombatRules.Ticks(strength > .15f ? .42f : .73f, delta);
            }

            var accent = rig.keyLight;
            accent.transform.position = Vector3.Lerp(CorePoint, crownAnchor.position, .48f) + coreAnchor.forward * (.57f + charge * .55f);
            accent.color = Color.Lerp(new Color(.94f, .34f, .25f), new Color(.93f, .17f, .48f), phaseFade);
            accent.range = 7.2f + phaseFade * 6.6f + charge * 1.9f;
            accent.intensity = presence * (.23f + phaseFade * .61f + charge * .61f + peak * .7f) * (reduced ? .54f : 1);
            accent.enabled = accent.intensity > .029f;
            rig.bloom.weight = hasOpaqueTexture ? Mathf.Clamp01(presence * (.09f + phaseFade * .23f + charge * .34f + peak * .57f)) : 0;
        }

        private void DrawFeet(BossState state)
        {
            if (footfall == visuals.Footfall || state != BossState.Approach) return;
            footfall = visuals.Footfall;
            var foot = (visuals.LeftFootfall ? leftFoot : rightFoot).position;
            foot.y = Ground.y;
            audio?.Play(Cue.ArmoredStep, foot, .56f, 89, visuals.LeftFootfall ? .97f : 1.03f);
            if (footfall % 3 == 0) audio?.Play(Cue.ArmorMotion, CorePoint, .32f, 104);
            Emit(rig.dust, foot + Vector3.up * .10f, Vector3.up * .8f, Opacity(Stone, .57f), .33f, .48f, 5, .97f);
            if (phase > 1)
                Ring(foot, transform.rotation, .18f, .92f, 360, .37f, Magenta, .44f);
        }

        private void DrawDefeat()
        {
            deathAge = Mathf.Max(deathAge, Age(boss.StartedTick));
            float after = Mathf.Clamp01((deathAge - .42f) / (DefeatDuration - .42f));
            float presence = 1 - after;
            float sputter = .45f + .55f * Mathf.Abs(Mathf.Sin(deathAge * (17 + deathAge * 10)));
            float reveal = 1 - Mathf.Clamp01((deathAge - .55f) / 1.06f);
            if (deathAge >= .48f)
            {
                dyingBody.SetSurface(true);
                dyingBody.Spectral(Color.Lerp(Crimson, Ivory, sputter), Ground.y - .20f, 4.8f,
                    reveal, Mathf.Clamp01(reveal * 1.4f), paint);
            }
            if (presence > 0)
                DrawCore(deathAge < 1.12f ? Magenta : Ivory, presence * sputter * .92f, presence, 3, sputter * .37f, sputter);
            else { crystalCore.Hide(); coreSigil.Hide(); coreVanes.Hide(); }
            if (presence > 0)
                DrawArmor(Ivory, sputter * .96f, Mathf.Clamp01(deathAge * 1.28f), presence * sputter);
            else
            {
                bodyAura.Hide(); royalMark.Hide(); leftEdge.Hide(); rightEdge.Hide();
                foreach (var scar in scars) scar.Hide();
                foreach (var piece in regalia) piece.Hide();
                foreach (var plate in plates) plate.Root.SetActive(false);
                foreach (var line in joints) line.enabled = false;
            }
            shieldLevel = Mathf.MoveTowards(shieldLevel, 0, Time.deltaTime * 3.8f);
            if (shieldLevel > 0) DrawShield(sputter);
            else shell.Hide();
            DrawAtmosphere(presence, 0, sputter * .26f + Mathf.Clamp01((finaleFlashUntil - Time.time) / .33f));
            if (deathBeat == 0 && deathAge >= .18f)
            {
                deathBeat = 1;
                if (deathAge < .52f)
                {
                    audio?.Play(Cue.Death, CorePoint, .92f, 25);
                    Emit(rig.chips, CorePoint, Vector3.up * 3, Stone, .21f, 1.06f, 16, 3.8f);
                    Burst(rig.fissure, CorePoint, body.rotation * Quaternion.Euler(90, 0, 0),
                        Vector3.one * .45f, Vector3.one * 1.98f, .56f, Garnet, Crimson);
                }
            }
            if (deathBeat == 1 && deathAge >= .57f)
            {
                deathBeat = 2;
                if (deathAge < .92f)
                {
                    Burst(rig.helix, CorePoint, body.rotation, Vector3.one * 2.65f, Vector3.one * .32f, .54f, Garnet, Magenta);
                    Emit(rig.sparks, CorePoint, Vector3.up * 4.1f, Gold, .13f, .82f, 20, 4f);
                }
            }
            if (deathBeat == 2 && deathAge >= SovereignAudio.DeathReleaseTime)
            {
                deathBeat = 3;
                if (deathAge >= 1.54f) return;
                audio?.Play(Cue.Dissipate, Ground, .95f, 25);
                CameraPulse(Ground, .044f);
                finaleFlashUntil = Time.time + .33f;
                Ring(Ground, transform.rotation, .42f, 10.2f, 360, .75f, Ivory, 1.18f);
                Ring(Ground + Vector3.up * .038f, transform.rotation, .62f, 7.76f, 360, .98f, Crimson);
                Burst(rig.spire, Ground, transform.rotation, new Vector3(.66f, 1.1f, .66f), new Vector3(2.65f, 7.3f, 2.65f),
                    .88f, Garnet, Ivory);
                GroundDebris(Ground, Ivory, 23, 1.21f);
            }
        }
    }
}

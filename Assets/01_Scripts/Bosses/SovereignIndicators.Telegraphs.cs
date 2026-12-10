
using UnityEngine;
using Cue = ContractSlayers.SovereignAudio.Cue;

namespace ContractSlayers
{
    public sealed partial class SovereignIndicators
    {
        private enum GroundPattern { Strike, Lane, Meteor, Fracture, Vortex, Collapse, Pulse, Finale, Echo }

        private static readonly int Footprint = Shader.PropertyToID("_Footprint");
        // The throne court has decorative inlays up to .08 m above its collision floor.
        private const float FloorLift = .115f;
        private Layer attackMark, weaponCut, secondaryCut, attackCharge;
        private int lastTell, lastStrike, lastStagger;

        private void BuildAttack()
        {
            attackMark = new Layer(localRoot, "Committed attack face", rig.ground, rig.groundMaterial);
            weaponCut = new Layer(localRoot, "Royal weapon arc", rig.crescent, rig.energy);
            secondaryCut = new Layer(localRoot, "Royal weapon echo", rig.crescent, rig.energy);
            attackCharge = new Layer(localRoot, "Royal casting sigil", rig.seal, rig.energy);
        }

        private void HideAttack()
        {
            attackMark.Hide();
            weaponCut.Hide();
            secondaryCut.Hide();
            attackCharge.Hide();
        }

        internal static float HazardRadius(RuinHazard hazard) =>
            hazard.Kind == RuinHazardKind.Sector ? hazard.Volume.Size.x : hazard.Volume.Size.x * .5f;

        internal static Vector2 PulseBand(BossCombatDefinition definition, int elapsed, float deltaTime, int step, ActionTiming timing)
        {
            float halfWidth = definition.WaveThickness * .5f;
            return new Vector2(Mathf.Max(0, GuardianRules.WaveRadius(definition, elapsed - 1, deltaTime, step, timing) - halfWidth),
                GuardianRules.WaveRadius(definition, elapsed, deltaTime, step, timing) + halfWidth);
        }

        private void GroundMark(Layer layer, Vector3 point, Quaternion facing, Vector2 halfSize, GroundPattern pattern,
            Color color, float opacity, float charge, bool active, float arc = 360, float inner = 0)
        {
            float halfArc = arc * .5f * Mathf.Deg2Rad;
            float corridor = pattern == GroundPattern.Collapse ? LaterBossRules.CorridorHalfWidth : 0;
            layer.Place(point + Vector3.up * FloorLift, facing, new Vector3(halfSize.x, 1, halfSize.y));
            layer.Renderer.sortingOrder = active && pattern != GroundPattern.Echo ? 1 : 0;
            paint.Clear();
            paint.SetColor(Tint, color);
            paint.SetColor(Edge, Color.Lerp(color, Ivory, active ? .48f : .24f));
            paint.SetVector(Footprint, new Vector4(halfSize.x, halfSize.y, Mathf.Sin(halfArc), Mathf.Cos(halfArc)));
            paint.SetVector(Rule, new Vector4(inner, corridor, reduced ? 0 : 1, 0));
            paint.SetVector(Control, new Vector4(opacity, charge, active ? 1 : 0, (float)pattern));
            layer.Renderer.SetPropertyBlock(paint);
        }

        private void DrawAttack(BossState state)
        {
            HideAttack();
            if (state == BossState.Staggered && Age(boss.StartedTick) is >= 0 and < .24f &&
                ReachedNewStamp(boss.StartedTick, tick, ref lastStagger))
            {
                ClearPool();
                audio?.Play(Cue.PostureBreak, Ground, .85f, 29);
                Ring(Ground, transform.rotation, .45f, 3.45f, 360, .54f, Ivory);
                GroundDebris(Ground, Ivory, 13, .87f);
            }
            if (!boss.InSequence || state is not (BossState.Preparation or BossState.Attacking)) return;

            var attack = boss.Attack;
            var action = boss.ActionPattern;
            int elapsed = boss.VisualElapsedTicks;
            int contact = CombatRules.Ticks(boss.AttackTiming.Windup, delta);
            int activeTicks = Mathf.Max(1, CombatRules.Ticks(boss.AttackTiming.Active, delta));
            bool active = state == BossState.Attacking;
            float charge = Mathf.Clamp01((float)elapsed / Mathf.Max(1, contact));
            float swing = Mathf.Clamp01((elapsed - contact + 1f) / activeTicks);
            var origin = boss.MotionOrigin;
            var facing = boss.MotionRotation;
            float radius = attack.Range;
            bool special = boss.Sovereign.Cast(action) != null;
            Color cue = active ? WarningRed : attack.Parryable ? WarningParry : WarningGold;
            if (!active && charge < .82f && ReachedNewStamp(boss.StartedTick, tick, ref lastTell))
            {
                bool critical = SovereignCombat.Ultimate(action) || action is BossPattern.DoubleSlam or BossPattern.Stomp;
                audio?.Play(SovereignAudio.AttackTell(action), special ? CorePoint : origin, critical ? .81f : .68f,
                    critical ? 19 : EncounterAudio.WarningPriority, action == BossPattern.Punch && boss.Step > 0 ? .88f : 1);
            }

            if (special)
            {
                bool ultimate = SovereignCombat.Ultimate(action);
                float size = Mathf.Lerp(1.1f, ultimate ? 3.35f : 2.05f, charge);
                Energy(attackCharge, Ground + Vector3.up * FloorLift, facing * Quaternion.Euler(0, clock * 18, 0),
                    Vector3.one * size, Garnet, Gold, (ultimate ? .58f : .29f) * (1 - (active ? swing * .7f : 0)), .72f);
                if (!active && !ultimate)
                {
                    var hand = action == BossPattern.RuinFracture ? leftFist : rightFist;
                    weaponCut.Filter.sharedMesh = rig.helix;
                    Energy(weaponCut, hand.position, hand.rotation, Vector3.one * (.24f + .35f * charge),
                        Garnet, Crimson, .48f * charge, 1.75f);
                }
                return;
            }

            if (action == BossPattern.DoubleSlam)
            {
                DrawCollapse(origin, facing, radius, charge, active, elapsed == contact);
            }
            else if (action == BossPattern.Stomp)
            {
                float arc = boss.SovereignPulseArc(boss.Pattern, boss.Step);
                var band = PulseBand(boss.Definition, elapsed, delta, boss.Step, boss.AttackTiming);
                float outer = active ? band.y : boss.Definition.Stomp.Range + boss.Definition.WaveThickness * .5f;
                float inner = active ? band.x : 0;
                GroundMark(attackMark, origin, facing, Vector2.one * outer, GroundPattern.Pulse,
                    cue, 1, charge, active, arc, inner);
                if (active && swing < .37f)
                    Distort(rig.helix, origin + Vector3.up * .48f, facing, new Vector3(1.2f, .52f, 1.2f),
                        1, (1 - swing) * .47f);
            }
            else
            {
                GroundMark(attackMark, origin, facing, Vector2.one * radius, GroundPattern.Strike,
                    cue, active ? .73f : .92f, charge, active, attack.Arc);
                DrawPhysicalCut(action, facing, active, swing, charge, attack.Parryable);
            }

            int strikeTick = boss.StartedTick + contact;
            if (active && Age(strikeTick) < ContactLinger && ReachedNewStamp(strikeTick, tick, ref lastStrike))
                PhysicalImpact(action, origin, facing, radius);
        }

        private void DrawCollapse(Vector3 point, Quaternion rotation, float radius, float charge, bool active, bool contact)
        {
            if (radius <= LaterBossRules.CorridorHalfWidth) return;
            var cue = active ? WarningRed : WarningGold;
            float opacity = active && !contact ? .38f : 1;
            GroundMark(attackMark, point, rotation, Vector2.one * radius, GroundPattern.Collapse,
                cue, opacity, charge, active);
        }

        private void DrawPhysicalCut(BossPattern action, Quaternion facing, bool active, float swing,
            float charge, bool parryable)
        {
            bool sweep = action == BossPattern.Sweep;
            bool offhand = action == BossPattern.Punch && boss.Step > 0;
            var hand = offhand ? leftFist : rightFist;
            var other = offhand ? rightFist : leftFist;
            Quaternion rotation = sweep ? facing * Quaternion.Euler(0, Mathf.Lerp(-56, 54, swing), -12) :
                facing * Quaternion.Euler(65, offhand ? -15 : 15, 0);
            float size = sweep ? 1.36f : 1.07f;
            Color hue = parryable && !active ? WarningParry : phase == 3 ? Magenta : Crimson;
            Vector3 center = hand.position;
            weaponCut.Filter.sharedMesh = rig.crescent;
            if (active)
            {
                Energy(weaponCut, center, rotation, new Vector3(size, 1.03f, size), Garnet, hue,
                    (1 - swing * .65f) * Power, 2.1f, 0, boss.Step * .19f);
                Energy(secondaryCut, center + Vector3.up * .12f, rotation * Quaternion.Euler(0, -21, 5),
                    new Vector3(size * .84f, .6f, size * .84f), Garnet, Gold, (1 - swing) * .58f * Power, -1.3f);
            }
            else
            {
                Energy(weaponCut, hand.position, hand.rotation, Vector3.one * (.42f + charge * .31f), Garnet, hue, .25f + charge * .30f);
                if (!sweep)
                    Energy(secondaryCut, other.position, other.rotation, Vector3.one * (.36f + charge * .28f), Garnet, hue, charge * .41f);
            }
        }

        private void PhysicalImpact(BossPattern action, Vector3 origin, Quaternion facing, float radius)
        {
            Color hue = phase == 3 ? Magenta : Crimson;
            if (action == BossPattern.DoubleSlam)
            {
                float half = LaterBossRules.CorridorHalfWidth;
                if (radius <= half) return;
                audio?.Play(Cue.CollapseImpact, origin, .88f, 34);
                CameraPulse(origin, .032f);
                float room = (radius - half) * .44f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 at = origin + facing * Vector3.forward * (side * (half + room * 1.10f));
                    FractureBurst(at, facing, room, hue, 1.02f);
                }
                return;
            }
            var groundHit = origin + facing * Vector3.forward * (action == BossPattern.Stomp ? .22f : Mathf.Min(radius * .72f, 2.75f));
            if (action == BossPattern.Stomp)
            {
                audio?.Play(Cue.Shockwave, groundHit, .83f, 36);
                GroundDebris(groundHit, hue, 11, .93f);
                return;
            }
            bool second = action == BossPattern.Punch && boss.Step > 0;
            var fist = second ? leftFist : rightFist;
            audio?.Play(action == BossPattern.Sweep ? Cue.Sweep : Cue.HeavyStrike,
                action == BossPattern.Sweep ? fist.position : groundHit, second ? .90f : .74f, 44, second ? .89f : 1);
            Emit(rig.sparks, fist.position, facing * Vector3.forward * 2.8f, second ? Ivory : hue, .12f, .36f, second ? 10 : 7);
            GroundDebris(groundHit, second ? Ivory : hue, second ? 12 : 7, second ? 1.03f : .66f);
            Ring(groundHit, facing, .15f, second ? 1.63f : .98f, 360, .34f, second ? Gold : hue, .63f);
        }

        private void FractureBurst(Vector3 point, Quaternion facing, float radius, Color color, float strength)
        {
            if (radius <= .09f) return;
            Burst(rig.fissure, point + Vector3.up * .058f, facing,
                new Vector3(radius * .6f, 1, radius * .6f), new Vector3(radius, 1, radius),
                .69f, Garnet, color, opacity: strength);
            Ring(point, facing, radius * .15f, radius, 360, .48f, color, .84f * strength);
            GroundDebris(point, color, 8, strength);
        }
    }
}

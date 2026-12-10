using UnityEngine;
using Cluster = ContractSlayers.MonolithAudio.Cluster;
using Cue = ContractSlayers.MonolithAudio.Cue;

namespace ContractSlayers
{
    public sealed partial class MonolithMarkers
    {
        private readonly PillarView[] pillars = new PillarView[MonolithCombat.PillarCapacity];
        private readonly FragmentView[] fragments = new FragmentView[MonolithCombat.SummonCapacity];
        private readonly MeshRenderer[] orbit = new MeshRenderer[6];
        private readonly GameObject[] armorPlates = new GameObject[4];
        private readonly MeshRenderer[] armorPlateSeams = new MeshRenderer[4];
        private readonly MeshRenderer[] armorBands = new MeshRenderer[2];
        private GameObject armor, armorDebris;
        private MeshRenderer armorSeams;
        private MaterialPropertyBlock coreEmission;
        private Vector3 armorScale, armorDebrisScale;
        private int transitionStamp, stunStamp, fatigueStamp, summonStamp, armorStamp, breakStamp, deathStamp, collapseStamp, footBeat;
        private bool woreArmor, exposed;
        private float exposedChanged, coreHitUntil;

        private void PrepareEncounterEffects()
        {
            armor = MakeProp(armorPrefab);
            armorDebris = MakeProp(debrisPrefab);
            armor.transform.SetParent(chestMount, false);
            armor.transform.localPosition = Vector3.down * 2.57f;
            armor.transform.localScale = new Vector3(.80f, .86f, .71f);
            armorScale = armor.transform.localScale;
            armorDebrisScale = armorDebris.transform.localScale;
            var armorMesh = armor.GetComponentInChildren<MeshFilter>(true);
            if (armorMesh != null) armorSeams = MakeSeams("Armor fissures", armorMesh);
            for (int i = 0; i < armorPlates.Length; i++)
            {
                var plate = armorPlates[i] = MakeProp(granitePrefab);
                plate.name = i < 2 ? "Stone shoulder plate" : "Stone forearm plate";
                var mesh = plate.GetComponentInChildren<MeshFilter>(true);
                if (mesh != null) armorPlateSeams[i] = MakeSeams("Plate fissures", mesh);
            }
            for (int i = 0; i < armorBands.Length; i++)
                armorBands[i] = MakeMesh("Armor energy band", rig.shockFront, rig.waveMaterial);

            for (int i = 0; i < orbit.Length; i++)
                orbit[i] = MakeMesh("Suspended mineral", rig.slate, rig.stoneMaterial);
            for (int i = 0; i < pillars.Length; i++)
                pillars[i] = new PillarView(MakeMesh("Pillar ring", rig.shockFront, rig.waveMaterial),
                    MakeMesh("Pillar surface cracks", rig.slate, rig.fissureMaterial));
            var fragmentModel = Data.FragmentPrefab.GetComponentInChildren<MonolithFragmentVisual>(true);
            for (int i = 0; i < fragments.Length; i++)
            {
                var view = fragments[i] = new FragmentView(MakeMesh("Fragment wake", rig.shockFront, rig.waveMaterial),
                    MakeMesh("Fragment transfer", rig.beamSleeve, rig.beamMaterial),
                    MakeProp(fragmentModel.gameObject).GetComponent<MonolithFragmentVisual>());
                for (int j = 0; j < view.Shards.Length; j++)
                    view.Shards[j] = MakeMesh("Forming fragment", rig.crystal, rig.crystalMaterial);
            }
        }

        private MeshRenderer MakeSeams(string name, MeshFilter mesh)
        {
            var layer = MakeMesh(name, mesh.sharedMesh, rig.fissureMaterial);
            layer.transform.SetParent(mesh.transform, false);
            return layer;
        }

        private void ResetEventStamps()
        {
            System.Array.Clear(hazardStamps, 0, hazardStamps.Length);
            System.Array.Clear(columnWarningStamps, 0, columnWarningStamps.Length);
            impactStamp = extractionStamp = throwStamp = swipeStamp = 0;
            transitionStamp = stunStamp = fatigueStamp = summonStamp = armorStamp = breakStamp = deathStamp = collapseStamp = 0;
            nextBurst = 0;
            radialStoneStamp = -1;
            foreach (var beam in beams)
            {
                beam.NextContact = 0;
                beam.HitsSurface = false;
            }
            woreArmor = exposed = false;
            exposedChanged = -10;
            coreHitUntil = 0;
            footBeat = visual.Footfall;
            foreach (var fragment in fragments) fragment.ExitStamp = 0;
        }

        private void ResetActors()
        {
            foreach (var pillar in pillars) pillar.Reset();
            foreach (var fragment in fragments) fragment.Reset();
        }

        private void DrawPillars()
        {
            for (int i = 0; i < pillars.Length; i++)
            {
                var view = pillars[i];
                if (!boss.TryPillar(i, out var pillar))
                {
                    view.Reset();
                    view.Ring.enabled = view.Seams.enabled = false;
                    continue;
                }

                float remaining = Mathf.Max(0, -Age(pillar.EndTick));
                bool standing = pillar.ProvidesCover;
                float age = (standing ? Data.PillarLifetime : Data.DebrisLifetime) - remaining;
                if (view.Actor != pillar || view.Id != pillar.Object.Id) view.Attach(pillar);
                Vector3 point = pillar.transform.position;
                bool beamContacting = standing && TouchingBeam(pillar.CoverCollider);
                view.Stress = Mathf.MoveTowards(view.Stress, beamContacting ? 1 : 0, Time.deltaTime * (beamContacting ? 4 : .45f));
                if (standing)
                {
                    float rise = Mathf.SmoothStep(0, 1, Mathf.Clamp01(age / .25f));
                    view.Standing.localPosition = view.StandPosition - Vector3.up * (.43f * (1 - rise));
                    view.Standing.localScale = Vector3.Scale(view.StandScale, new Vector3(1, Mathf.Lerp(.84f, 1, rise), 1));
                    bool expiring = remaining < 3;
                    float lifePulse = expiring ? .32f + .27f * Mathf.Pow(Mathf.Sin(clock * (remaining < 1 ? 11 : 6)), 2) : 0;
                    float shimmer = .64f * (1 - rise) + lifePulse + view.Stress * .44f;
                    Ring(view.Ring, point + Vector3.up * .044f, pillar.transform.rotation, 1.06f, 1.24f, 360,
                        expiring ? Deep : Mineral, shimmer, expiring ? .58f : 1.36f);
                    DrawPillarCracks(view, shimmer, expiring ? Deep : Mineral, beamContacting ? 1.55f : .83f);
                    if (remaining <= .14f && !view.Expired)
                    {
                        view.Expired = true;
                        sound?.Queue(Cluster.Debris, Cue.StoneShatter, point, .35f, 1.04f);
                        Burst(point, 1.65f, .77f, .49f, Deep, pillar.transform.rotation, cracks: false);
                        GroundDebris(point, 1.02f, 2.8f, 8);
                    }
                }
                else
                {
                    view.Ring.enabled = view.Seams.enabled = false;
                    float fade = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.35f, Data.DebrisLifetime, age));
                    view.Debris.localScale = view.DebrisScale * Mathf.Lerp(1, .35f, fade);
                    view.Debris.localPosition = view.DebrisPosition - Vector3.up * .27f * fade;
                    if (!view.Broken && age is >= -.07f and < .31f)
                    {
                        view.Broken = true;
                        sound?.Queue(Cluster.Debris, Cue.StoneShatter, point, .72f, .85f);
                        Burst(point, 2.05f, 1.55f, .65f, Mineral, pillar.transform.rotation);
                        GroundDebris(point, 1.12f, 6.2f, 16);
                        Emit(rig.chips, point + Vector3.up * 2.03f, Vector3.up * .9f, 5.15f, .72f, .93f, .36f, 12, Slate);
                    }
                }
            }
        }

        private bool TouchingBeam(Collider cover)
        {
            foreach (var beam in beams)
                if (beam.HitsSurface && (cover.ClosestPoint(beam.Contact) - beam.Contact).sqrMagnitude < .045f) return true;
            return false;
        }

        private void DrawPillarCracks(PillarView view, float opacity, Color tint, float glow)
        {
            view.Seams.enabled = view.Surface != null && opacity > .025f;
            if (!view.Seams.enabled) return;
            var surface = view.Surface.transform;
            MeshAt(view.Seams, surface.position, surface.rotation, surface.lossyScale, tint, opacity, glow, .71f);
        }

        private void DrawFragments(BossState state, float elapsed)
        {
            bool gathering = state == BossState.Preparation && boss.ActionPattern == BossPattern.LivingFragments;
            if (gathering && AcceptEvent(boss.StartedTick, elapsed - .24f, .26f, ref summonStamp))
            {
                sound?.Play(Cue.CorePulse, CorePoint, .42f, 62, 1.28f);
                Emit(rig.chips, CorePoint, -body.forward, 2.6f, .58f, .58f, .18f, 12, Slate);
                Emit(rig.sparks, CorePoint, Vector3.up * 1.17f, 3.0f, .39f, .43f, .16f, 11, Mineral);
            }

            for (int i = 0; i < fragments.Length; i++)
            {
                var view = fragments[i];
                if (boss.TryMonolithFragment(i, out var fragment))
                    DrawFragment(view, fragment, i);
                else
                {
                    view.Actor = null;
                    view.Ring.enabled = false;
                    foreach (var shard in view.Shards) shard.enabled = false;
                }

                var gone = boss.MonolithFragmentExit(i);
                float age = Age(gone.Tick);
                if (gone.Tick <= 0 || age < 0 || age >= MonolithFragmentVisual.ExitSeconds)
                {
                    view.Exit.gameObject.SetActive(false);
                    view.Transfer.enabled = false;
                    continue;
                }
                view.Exit.transform.SetPositionAndRotation(gone.Position, view.Facing);
                view.Exit.gameObject.SetActive(true);
                view.Exit.DrawExit(gone.Killed, age, clock);
                Vector3 point = view.Exit.CorePoint;
                if (AcceptEvent(gone.Tick, age, .30f, ref view.ExitStamp))
                {
                    if (gone.Killed)
                    {
                        sound?.Queue(Cluster.Debris, Cue.StoneShatter, gone.Position, .62f, 1.25f);
                        GroundDebris(gone.Position, .61f, 3.4f, 8);
                        Burst(gone.Position, .95f, .8f, .45f, Deep, Quaternion.identity, cracks: false);
                    }
                    else
                    {
                        sound?.Queue(Cluster.FragmentReturn, Cue.CorePulse, CorePoint, .61f, 1.18f);
                        Emit(rig.sparks, point, (CorePoint - point).normalized * 4.4f, 1.5f, .12f, .43f, .18f, 12, Mineral);
                        Emit(rig.sparks, CorePoint, Vector3.up * .72f, 2.0f, .13f, .39f, .17f, 8, Ice);
                    }
                }
                if (!gone.Killed)
                {
                    float transfer = Mathf.Clamp01(age / MonolithFragmentVisual.ExitSeconds);
                    Connect(view.Transfer, Vector3.Lerp(point, CorePoint, transfer * .86f), CorePoint,
                        .20f * (1 - transfer) + .025f, Mineral, .84f * (1 - transfer), 1.6f);
                }
                else view.Transfer.enabled = false;
            }
        }

        private void DrawFragment(FragmentView view, EncounterSummon fragment, int index)
        {
            if (view.Actor != fragment || view.Id != fragment.Object.Id) view.Attach(fragment);
            float age = Mathf.Max(0, Age(fragment.VisualStartTick));
            float formation = Mathf.SmoothStep(0, 1, Mathf.Clamp01(age / MonolithFragmentVisual.FormSeconds));
            var point = fragment.transform.position;
            view.Facing = fragment.transform.rotation;
            float traveled = Vector3.ProjectOnPlane(point - view.LastPosition, Vector3.up).magnitude;
            view.LastPosition = point;
            float previous = view.Gait;
            if (age >= MonolithFragmentVisual.FormSeconds && traveled > .001f)
            {
                view.Gait += Mathf.Min(.20f, traveled) / MonolithFragmentVisual.Stride;
                view.LastMove = clock;
            }
            if (fragment.Health < view.Health)
            {
                view.Hit = clock;
                sound?.Queue(Cluster.Debris, Cue.BossHit, point, .39f, 1.24f);
            }
            view.Health = fragment.Health;
            view.Body.Draw(age, clock, view.Gait, clock - view.LastMove < .10f, clock - view.Hit, reduced);
            if (age < .28f && !view.Arrived)
            {
                view.Arrived = true;
                sound?.Queue(Cluster.FragmentForm, Cue.StoneBind, point, .61f, 1.19f);
                GroundDebris(point, .69f, 3.3f, 7);
            }
            Ring(view.Ring, point + Vector3.up * .044f, fragment.transform.rotation,
                Mathf.Lerp(.71f, .24f, formation), Mathf.Lerp(1.07f, .47f, formation), 360,
                Deep, Mathf.Lerp(.65f, .27f, formation), 1.06f);

            for (int i = 0; i < view.Shards.Length; i++)
            {
                var shard = view.Shards[i];
                shard.enabled = formation < (reduced ? .70f : .99f);
                if (!shard.enabled) continue;
                float turn = i * 120 + (reduced ? 0 : clock * 207) + index * 35;
                Vector3 orbitPoint = point + Vector3.up * (.54f + .19f * Mathf.Sin(turn * Mathf.Deg2Rad * 2)) +
                    Quaternion.Euler(0, turn, 0) * Vector3.forward * Mathf.Lerp(1.25f, .55f, formation);
                MeshAt(shard, orbitPoint, Quaternion.Euler(35, turn, -18), Vector3.one * Mathf.Lerp(.23f, .105f, formation),
                    Mineral, .7f, 1.1f);
            }

            bool left = MonolithVisuals.CrossedFootContact(previous, view.Gait, 0);
            if (!left && !MonolithVisuals.CrossedFootContact(previous, view.Gait, .5f)) return;
            Vector3 sole = view.Body.SolePoint(left);
            sound?.Queue(Cluster.FragmentStep, Cue.FragmentStep, sole, .42f);
            if (reduced) return;
            Emit(rig.dust, sole + Vector3.up * .04f, -fragment.transform.forward * .32f + Vector3.up * .23f,
                .7f, .14f, .36f, .21f, 2, Clay);
        }

        private void DrawArmor(BossState state, float elapsed)
        {
            bool armored = boss.StoneArmorIntegrity > 0 && tick < boss.StoneArmorEndTick;
            armor.SetActive(armored);
            if (armorSeams != null) armorSeams.enabled = armored;
            foreach (var plate in armorPlates)
                if (plate.activeSelf != armored) plate.SetActive(armored);
            if (armored)
            {
                float age = Data.ArmorDuration + Age(boss.StoneArmorEndTick);
                float integrity = Mathf.Clamp01(boss.StoneArmorIntegrity / Data.ArmorResistance);
                DrawArmorPlates(age, integrity);
                DrawArmorBands(age, integrity);
                if (!woreArmor && age < .29f)
                {
                    sound?.Play(Cue.StoneBind, chestMount.position, .86f, 43, .85f);
                    Burst(boss.transform.position, 2.2f, 1.2f, .57f, Mineral, boss.transform.rotation);
                    GroundDebris(boss.transform.position, 1.55f, 3.8f, 11);
                    Emit(rig.chips, chestMount.position, Vector3.up * 1.3f, 2.4f, .66f, .48f, .19f, 10, Slate);
                }
            }
            else
            {
                foreach (var band in armorBands) band.enabled = false;
            }

            int broken = boss.StoneArmorBrokenTick;
            float breakAge = Age(broken);
            bool breaking = broken > 0 && breakAge >= 0 && breakAge < Data.DebrisLifetime;
            armorDebris.SetActive(breaking);
            if (breaking)
            {
                float fade = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.14f, Data.DebrisLifetime, breakAge));
                var point = boss.StoneArmorBreakPosition;
                armorDebris.transform.SetPositionAndRotation(point - Vector3.up * .34f * fade, boss.transform.rotation);
                armorDebris.transform.localScale = armorDebrisScale * Mathf.Lerp(1.26f, .25f, fade);
                if (AcceptEvent(broken, breakAge, .28f, ref breakStamp))
                {
                    sound?.Play(Cue.StoneShatter, point, .94f, 33, .90f);
                    Burst(point, 2.62f, 2.2f, .62f, Ice, boss.transform.rotation);
                    GroundDebris(point, 1.65f, 5.9f, 15);
                    Emit(rig.chips, CorePoint, Vector3.up * 1.2f, 5.3f, 1.02f, .82f, .24f, 18, Slate);
                }
            }
            else if (woreArmor && !armored && state is not (BossState.PhaseTransition or BossState.Dead))
            {
                sound?.Play(Cue.StoneShatter, CorePoint, .46f, 77, 1.15f);
                Emit(rig.chips, CorePoint, Vector3.down * 1.1f, 1.8f, 1.02f, .61f, .14f, 13, Slate);
            }
            woreArmor = armored;

            bool forging = state == BossState.Preparation && boss.ActionPattern == BossPattern.StoneArmor;
            if (forging && AcceptEvent(boss.StartedTick, elapsed - .11f, .31f, ref armorStamp))
            {
                GroundDebris(boss.MotionOrigin, 1.35f, 3.4f, 8);
                Burst(boss.MotionOrigin, 2.8f, .7f, .68f, Deep, boss.MotionRotation);
            }
        }

        private void DrawArmorBands(float age, float integrity)
        {
            float presence = Mathf.SmoothStep(0, 1, Mathf.Clamp01(Mathf.Min(age, Data.ArmorDuration - age) / .28f));
            float spin = reduced ? 0 : age;
            float opacity = presence * Mathf.Lerp(.48f, .86f, integrity);
            float glow = Mathf.Lerp(.84f, 1.55f, integrity);
            var rotation = chestMount.rotation;
            Vector3 center = chestMount.position;
            Quaternion lower = rotation * Quaternion.Euler(10, 0, 13) * Quaternion.AngleAxis(spin * 43, Vector3.up);
            Quaternion upper = rotation * Quaternion.Euler(4, 0, -13) * Quaternion.AngleAxis(17 - spin * 57, Vector3.up);
            Ring(armorBands[0], center - chestMount.up * .57f, lower, 1.47f, 1.68f, 360,
                Mineral, opacity, glow, armorBand: true);
            Ring(armorBands[1], center + chestMount.up * .27f, upper, 1.58f, 1.76f, 360,
                Color.Lerp(Mineral, Ice, .45f), opacity * .88f, glow, armorBand: true);
        }

        private void DrawArmorPlates(float age, float integrity)
        {
            float form = Mathf.Lerp(.62f, 1, Mathf.SmoothStep(0, 1, Mathf.Clamp01(age / .29f)));
            armor.transform.localScale = armorScale * form;
            var seam = Color.Lerp(Ice, Mineral, integrity);
            float glow = Mathf.Lerp(2.1f, 1.3f, integrity) * intensity;
            if (armorSeams != null) Paint(armorSeams, seam, .72f, glow, 1);

            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1 : 1;
                Vector3 shoulder = chestMount.position + chestMount.rotation * new Vector3(side * 1.02f, .13f, -.31f);
                Quaternion cap = chestMount.rotation * Quaternion.Euler(7, side * 25, side * -28);
                Place(i, shoulder, cap, new Vector3(.76f, .34f, .81f));

                var fist = i == 0 ? leftFist : rightFist;
                var wrist = fist.parent;
                Vector3 elbow = wrist.parent.position;
                Vector3 along = wrist.position - elbow;
                Vector3 outward = chestMount.right * side;
                Quaternion guard = Quaternion.FromToRotation(Vector3.up, along.sqrMagnitude < .001f ? chestMount.up : along);
                Place(i + 2, elbow + along * .15f + outward * .19f, guard, new Vector3(.46f, .43f, .42f));
            }

            void Place(int index, Vector3 position, Quaternion rotation, Vector3 scale)
            {
                var plate = armorPlates[index].transform;
                plate.SetPositionAndRotation(position, rotation);
                plate.localScale = scale * form;
                if (armorPlateSeams[index] != null)
                {
                    armorPlateSeams[index].enabled = true;
                    Paint(armorPlateSeams[index], seam, .80f, glow, 1);
                }
            }
        }

        private void DrawStatus(BossState state, float elapsed)
        {
            bool transition = state == BossState.PhaseTransition;
            bool unstable = boss.Phase == 2;
            bool forging = state == BossState.Preparation && boss.ActionPattern == BossPattern.StoneArmor;
            bool calling = state == BossState.Preparation && boss.ActionPattern == BossPattern.LivingFragments;
            float rise = transition ? Mathf.Clamp01(elapsed / boss.Definition.TransitionDuration) :
                forging || calling ? Mathf.Clamp01(elapsed / WindupSeconds) : 1;
            if (transition && AcceptEvent(boss.StartedTick, elapsed - boss.Definition.TransitionDuration * visual.PhaseSurge, .28f, ref transitionStamp))
            {
                sound?.Play(Cue.PhaseFracture, CorePoint, 1, EncounterAudio.WarningPriority);
                Burst(boss.transform.position, 5.5f, 2.45f, .8f, Mineral, boss.transform.rotation);
                Burst(boss.transform.position, 3.2f, 1.62f, .56f, Ice, boss.transform.rotation * Quaternion.Euler(0, 74, 0));
                GroundDebris(boss.transform.position, 2.9f, 6.5f, 23);
                Emit(rig.sparks, CorePoint, Vector3.up * 2.23f, 4.0f, 1.28f, .66f, .20f, 24, Ice);
                Emit(rig.chips, CorePoint, Vector3.up * 1.1f, 4.9f, 1.67f, .91f, .27f, 19, Slate);
            }

            bool staggered = state == BossState.Staggered;
            var root = boss.transform.position;
            if (staggered && AcceptEvent(boss.StartedTick, elapsed, .28f, ref stunStamp))
            {
                sound?.Play(Cue.StoneShatter, root, .91f, 31, .78f);
                Burst(root, 2.6f, 1.72f, .63f, Mineral, boss.transform.rotation);
                GroundDebris(root, 1.4f, 4.1f, 11);
                Emit(rig.sparks, CorePoint, Vector3.down * .6f, 3.1f, .42f, .54f, .19f, 16, Ice);
            }
            if (lastState == BossState.Staggered && state == BossState.Idle)
                Emit(rig.dust, root + Vector3.up * .24f, Vector3.up * .52f, 1.1f, .72f, .5f, .57f, 7, Clay);

            bool tired = boss.MonolithCoreVisuallyExposed;
            float recoveryAge = elapsed - (CombatRules.Ticks(boss.AttackTiming.Windup, delta) +
                CombatRules.Ticks(boss.AttackTiming.Active, delta)) * delta;
            if (tired && AcceptEvent(boss.StartedTick, recoveryAge, .22f, ref fatigueStamp))
            {
                sound?.Play(Cue.CorePulse, CorePoint, .65f, 36, .93f);
                Emit(rig.dust, CorePoint, -body.forward * .2f + Vector3.up * .75f, .7f, .25f, .59f, .58f, 5, Clay);
                Emit(rig.sparks, CorePoint, Vector3.down * 1.0f, 1.7f, .31f, .44f, .13f, 11, Ice);
            }

            for (int i = 0; i < orbit.Length; i++)
            {
                var shard = orbit[i];
                shard.enabled = (forging || calling || unstable) && (!reduced || i < 3) && (transition ? rise > .18f : rise > .08f);
                if (!shard.enabled) continue;
                float angle = i * 60 + (reduced ? 0 : clock * (forging ? 115 : calling ? 96 : 64));
                float radius = forging ? Mathf.Lerp(2.93f, 1.55f, rise) : 1.31f + i % 2 * .56f;
                float height = forging ? Mathf.Lerp(.05f, 2.69f + i % 2 * .6f, rise) :
                    transition ? Mathf.Lerp(.42f, 2.75f + .2f * i, rise) : 2.28f + .48f * Mathf.Sin(angle * Mathf.Deg2Rad * 2);
                if (calling) height = Mathf.Lerp(2.72f, 1.65f, rise);
                Vector3 center = root + Vector3.up * height + Quaternion.Euler(0, angle, 0) * Vector3.forward * radius;
                float size = forging ? .39f : transition ? .31f : .18f;
                MeshAt(shard, center, Quaternion.Euler(angle * .67f, angle, 36 + i * 17), Vector3.one * size,
                    Slate, .94f, .85f + rise * .15f);
            }
            DrawFootsteps();
        }

        private void DrawFootsteps()
        {
            if (visual.Footfall == footBeat) return;
            footBeat = visual.Footfall;
            var foot = visual.LeftFootfall ? leftFoot : rightFoot;
            var point = foot.position;
            point.y = boss.transform.position.y;
            sound?.Play(Cue.StoneStep, point, .66f, 105, visual.LeftFootfall ? .95f : 1.03f);
            Emit(rig.dust, point + Vector3.up * .12f, -body.forward * .53f + Vector3.up * .30f,
                1.07f, .36f, .55f, .53f, 6, Clay);
            Burst(point, .89f, .57f, .37f, Deep, boss.transform.rotation, cracks: false);
        }

        private void DrawCore(BossState state, float elapsed)
        {
            bool open = boss.MonolithCoreVisuallyExposed;
            if (open != exposed)
            {
                exposedChanged = clock;
                exposed = open;
            }
            bool casting = boss.ActionPattern == BossPattern.CoreBeam && state is (BossState.Preparation or BossState.Attacking);
            bool instability = state == BossState.PhaseTransition;
            bool hit = coreHitUntil > Time.time;
            bool transfer = false;
            for (int i = 0; i < fragments.Length; i++) transfer |= fragments[i].Transfer.enabled;
            float wave = Mathf.Sin(clock * (casting ? 23 : 7.2f));
            float pulse = reduced ? .56f : .53f + .47f * wave;
            if (boss.Phase == 2 && wave > .91f && state is (BossState.Idle or BossState.Approach))
                sound?.Pulse(CorePoint);
            float charge = instability ? Mathf.Clamp01(elapsed / boss.Definition.TransitionDuration) :
                casting ? Mathf.Clamp01(elapsed / WindupSeconds) : 0;
            float envelope = Mathf.SmoothStep(0, 1, Mathf.Clamp01((clock - exposedChanged) / .25f));
            float spread = open ? envelope : 1 - envelope;
            var center = CorePoint;
            Color tint = open || hit ? Ice : casting ? Color.Lerp(Mineral, Ice, charge) : boss.Phase == 2 ? Mineral : Deep;
            float brightness = hit ? 2.8f : casting || instability ? Mathf.Lerp(.84f, 2.6f, charge) :
                open ? 1.96f : transfer ? 1.74f : boss.Phase == 2 ? .95f : .52f;

            SetCoreEmission(tint, brightness * (.84f + .16f * pulse));
            float halo = .30f + .20f * spread + .25f * charge;
            var vertical = Quaternion.LookRotation(coreAnchor.up, coreAnchor.forward);
            Ring(coreHalo, center + coreAnchor.forward * .055f, vertical, halo * .77f, halo, 360, tint,
                .09f + .42f * Mathf.Max(spread, charge) + (boss.Phase == 2 ? .09f : 0), brightness);

            coreMark.enabled = open;
            if (open)
            {
                // The diamond frames the replicated weak point; the crystal follows the animated chest.
                var target = boss.MonolithCoreCenter + boss.transform.forward * .37f;
                PaintLine(coreMark, Ice);
                coreMark.SetPosition(0, target + Vector3.up * .51f);
                coreMark.SetPosition(1, target + boss.transform.right * .47f);
                coreMark.SetPosition(2, target - Vector3.up * .51f);
                coreMark.SetPosition(3, target - boss.transform.right * .47f);
            }

            rig.coreLight.enabled = casting || instability || open || hit || transfer;
            if (rig.coreLight.enabled)
            {
                rig.coreLight.transform.position = center;
                rig.coreLight.color = tint;
                rig.coreLight.intensity = brightness * (.59f + pulse * (reduced ? .04f : .19f));
            }
        }

        private void SetCoreEmission(Color tint, float brightness)
        {
            coreEmission ??= new MaterialPropertyBlock();
            coreEmission.SetColor(EmissionColor, tint * brightness);
            stone.SetPropertyBlock(coreEmission);
        }

        private void DrawDefeat(float elapsed)
        {
            float collapse = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / .77f));
            var center = CorePoint;
            if (AcceptEvent(boss.StartedTick, elapsed - .22f, .30f, ref deathStamp))
            {
                sound?.Play(Cue.CorePulse, center, .80f, 33, .63f);
                Emit(rig.sparks, center, Vector3.up * 1.7f, 5.1f, .42f, .71f, .23f, 26, Ice);
            }
            if (AcceptEvent(boss.StartedTick, elapsed - visual.CollapseSeconds, .27f, ref collapseStamp))
            {
                var point = (leftFist.position + rightFist.position) * .5f;
                point.y = boss.transform.position.y;
                sound?.Play(Cue.StoneCollapse, point, 1, 30);
                Burst(point, 3.2f, 2.43f, .84f, Mineral, boss.transform.rotation);
                GroundDebris(point, 2.4f, 6.4f, 22);
            }
            SetCoreEmission(Ice, 1.7f * (1 - collapse));
            if (elapsed < .77f)
                Ring(coreHalo, center, Quaternion.LookRotation(coreAnchor.up, coreAnchor.forward), .27f * (1 - collapse),
                    .63f * (1 - collapse), 360, Ice, .65f * (1 - collapse), 1.9f);
            else coreHalo.enabled = false;
            rig.coreLight.enabled = elapsed < .77f;
            if (rig.coreLight.enabled)
            {
                rig.coreLight.transform.position = center;
                rig.coreLight.color = Mineral;
                rig.coreLight.intensity = 2.3f * (1 - collapse);
            }

        }

        private sealed class PillarView
        {
            internal readonly MeshRenderer Ring, Seams;
            internal EncounterObstacle Actor;
            internal Fusion.NetworkId Id;
            internal MeshFilter Surface;
            internal Transform Standing, Debris;
            internal Vector3 StandPosition, StandScale, DebrisPosition, DebrisScale;
            internal bool Broken, Expired;
            internal float Stress;

            internal PillarView(MeshRenderer ring, MeshRenderer seams)
            {
                Ring = ring;
                Seams = seams;
            }

            internal void Attach(EncounterObstacle actor)
            {
                Reset();
                Actor = actor;
                Id = actor.Object.Id;
                Standing = actor.StandingVisual.transform;
                Debris = actor.DebrisVisual.transform;
                StandPosition = Standing.localPosition;
                StandScale = Standing.localScale;
                DebrisPosition = Debris.localPosition;
                DebrisScale = Debris.localScale;
                Surface = Standing.GetComponentInChildren<MeshFilter>(true);
                if (Surface != null) Seams.GetComponent<MeshFilter>().sharedMesh = Surface.sharedMesh;
            }

            internal void Reset()
            {
                if (Standing != null)
                {
                    Standing.localPosition = StandPosition;
                    Standing.localScale = StandScale;
                    Debris.localPosition = DebrisPosition;
                    Debris.localScale = DebrisScale;
                }
                Standing = Debris = null;
                Actor = null;
                Surface = null;
                Broken = Expired = false;
                Stress = 0;
            }
        }

        private sealed class FragmentView
        {
            internal readonly MeshRenderer Ring, Transfer;
            internal readonly MeshRenderer[] Shards = new MeshRenderer[3];
            internal readonly MonolithFragmentVisual Exit;
            internal EncounterSummon Actor;
            internal Fusion.NetworkId Id;
            internal MonolithFragmentVisual Body;
            internal Vector3 LastPosition;
            internal Quaternion Facing = Quaternion.identity;
            internal float Gait, Hit, Health, LastMove;
            internal int ExitStamp;
            internal bool Arrived;

            internal FragmentView(MeshRenderer ring, MeshRenderer transfer, MonolithFragmentVisual exit)
            {
                Ring = ring;
                Transfer = transfer;
                Exit = exit;
            }

            internal void Attach(EncounterSummon actor)
            {
                Reset();
                Actor = actor;
                Id = actor.Object.Id;
                LastPosition = actor.transform.position;
                Facing = actor.transform.rotation;
                Health = actor.Health;
                Body = actor.VisualBody.GetComponentInParent<MonolithFragmentVisual>();
            }

            internal void Reset()
            {
                Exit.gameObject.SetActive(false);
                Body = null;
                Actor = null;
                Arrived = false;
                Gait = 0;
                Hit = LastMove = float.NegativeInfinity;
                Facing = Quaternion.identity;
            }
        }
    }
}

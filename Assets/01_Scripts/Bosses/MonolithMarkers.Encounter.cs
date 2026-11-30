using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class MonolithMarkers
    {
        private readonly PillarView[] pillars = new PillarView[MonolithCombat.PillarCapacity];
        private readonly FragmentView[] fragments = new FragmentView[MonolithCombat.SummonCapacity];
        private readonly MeshRenderer[] orbit = new MeshRenderer[6];
        private MeshRenderer[] seams;
        private float[] breakupOrder;
        private GameObject armor, armorDebris;
        private MeshRenderer armorSeams;
        private Vector3 armorScale, armorDebrisScale;
        private int transitionStamp, stunStamp, fatigueStamp, summonStamp, armorStamp, breakStamp, deathStamp, footBeat;
        private bool woreArmor, exposed;
        private float exposedChanged, coreHitUntil;
        private Vector3 footOrigin;

        private void PrepareEncounterEffects()
        {
            armor = MakeProp(armorPrefab);
            armorDebris = MakeProp(debrisPrefab);
            armorScale = armor.transform.localScale;
            armorDebrisScale = armorDebris.transform.localScale;
            var armorMesh = armor.GetComponentInChildren<MeshFilter>(true);
            if (armorMesh != null) armorSeams = MakeSeams("Armor fissures", armorMesh);

            seams = new MeshRenderer[bodyPieces.Length];
            breakupOrder = new float[bodyPieces.Length];
            for (int i = 0; i < bodyPieces.Length; i++)
            {
                var piece = bodyPieces[i];
                if (!piece.TryGetComponent<MeshFilter>(out var filter)) continue;
                breakupOrder[i] = Mathf.Clamp01(.90f - piece.transform.localPosition.y * .07f + i * .011f);
                if (piece.name is "Torso" or "ShoulderMantle" or "Waist" or "StoneFist" or "Shin")
                    seams[i] = MakeSeams("Unstable mineral seams", filter);
            }
            for (int i = 0; i < orbit.Length; i++)
                orbit[i] = MakeMesh("Suspended mineral", rig.slate, rig.stoneMaterial);
            for (int i = 0; i < pillars.Length; i++)
                pillars[i] = new PillarView(MakeMesh("Pillar ring", rig.shockFront, rig.waveMaterial),
                    MakeMesh("Pillar surface cracks", rig.slate, rig.fissureMaterial));
            for (int i = 0; i < fragments.Length; i++)
            {
                var view = fragments[i] = new FragmentView(MakeMesh("Fragment wake", rig.shockFront, rig.waveMaterial),
                    MakeMesh("Fragment transfer", rig.beamSleeve, rig.beamMaterial));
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
            impactStamp = extractionStamp = swipeStamp = 0;
            transitionStamp = stunStamp = fatigueStamp = summonStamp = armorStamp = breakStamp = deathStamp = 0;
            nextBurst = 0;
            nextBeamContact = 0;
            beamHitsSurface = false;
            woreArmor = exposed = false;
            exposedChanged = -10;
            coreHitUntil = 0;
            footBeat = int.MinValue;
            footOrigin = boss != null ? boss.transform.position : Vector3.zero;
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
                bool beamContacting = standing && beamHitsSurface &&
                    (pillar.CoverCollider.ClosestPoint(beamContact) - beamContact).sqrMagnitude < .045f;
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
                        Burst(point, 2.05f, 1.55f, .65f, Mineral, pillar.transform.rotation);
                        GroundDebris(point, 1.12f, 6.2f, 16);
                        Emit(rig.chips, point + Vector3.up * 2.03f, Vector3.up * .9f, 5.15f, .72f, .93f, .36f, 12, Slate);
                    }
                }
            }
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
                    view.Reset();
                    view.Ring.enabled = false;
                    foreach (var shard in view.Shards) shard.enabled = false;
                }

                var gone = boss.MonolithFragmentExit(i);
                float age = Age(gone.Tick);
                if (gone.Tick <= 0 || age < 0 || age >= .48f)
                {
                    view.Transfer.enabled = false;
                    continue;
                }
                Vector3 point = gone.Position + Vector3.up * .5f;
                if (AcceptEvent(gone.Tick, age, .30f, ref view.ExitStamp))
                {
                    if (gone.Killed)
                    {
                        GroundDebris(gone.Position, .61f, 3.4f, 8);
                        Burst(gone.Position, .95f, .8f, .45f, Deep, Quaternion.identity, cracks: false);
                    }
                    else
                    {
                        Emit(rig.sparks, point, (CorePoint - point).normalized * 4.4f, 1.5f, .12f, .43f, .18f, 12, Mineral);
                        Emit(rig.sparks, CorePoint, Vector3.up * .72f, 2.0f, .13f, .39f, .17f, 8, Ice);
                    }
                }
                if (!gone.Killed)
                {
                    float transfer = Mathf.Clamp01(age / .48f);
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
            float formation = Mathf.SmoothStep(0, 1, Mathf.Clamp01(age / .58f));
            var point = fragment.transform.position;
            if (view.Body != null) view.Body.localScale = view.BodyScale * Mathf.Lerp(.32f, 1, formation);
            if (age < .28f && !view.Arrived)
            {
                view.Arrived = true;
                GroundDebris(point, .69f, 3.3f, 7);
            }
            Ring(view.Ring, point + Vector3.up * .044f, fragment.transform.rotation,
                Mathf.Lerp(.71f, .24f, formation), Mathf.Lerp(1.07f, .47f, formation), 360,
                Deep, Mathf.Lerp(.65f, .27f, formation), 1.06f);

            for (int i = 0; i < view.Shards.Length; i++)
            {
                var shard = view.Shards[i];
                shard.enabled = !reduced || formation < .7f;
                if (!shard.enabled) continue;
                float turn = i * 120 + (reduced ? 0 : clock * 207) + index * 35;
                Vector3 orbitPoint = point + Vector3.up * (.54f + .19f * Mathf.Sin(turn * Mathf.Deg2Rad * 2)) +
                    Quaternion.Euler(0, turn, 0) * Vector3.forward * Mathf.Lerp(1.25f, .55f, formation);
                MeshAt(shard, orbitPoint, Quaternion.Euler(35, turn, -18), Vector3.one * Mathf.Lerp(.23f, .105f, formation),
                    Mineral, .7f, 1.1f);
            }

            if ((point - view.LastPosition).sqrMagnitude < .14f || clock < view.NextFoot || reduced) return;
            view.LastPosition = point;
            view.NextFoot = clock + .17f;
            Emit(rig.dust, point + Vector3.up * .08f, -fragment.transform.forward * .32f + Vector3.up * .23f,
                .7f, .18f, .45f, .26f, 2, Clay);
            Emit(rig.sparks, point + Vector3.up * .55f, -fragment.transform.forward * 1.0f, .8f, .18f, .32f, .09f, 3, Mineral);
        }

        private void DrawArmor(BossState state, float elapsed)
        {
            bool armored = boss.StoneArmorIntegrity > 0 && tick < boss.StoneArmorEndTick;
            armor.SetActive(armored);
            if (armorSeams != null) armorSeams.enabled = armored;
            if (armored)
            {
                float age = Data.ArmorDuration + Age(boss.StoneArmorEndTick);
                float integrity = Mathf.Clamp01(boss.StoneArmorIntegrity / Data.ArmorResistance);
                float rise = Mathf.SmoothStep(0, 1, Mathf.Clamp01(age / .29f));
                armor.transform.localScale = armorScale * Mathf.Lerp(.75f, 1, rise);
                if (armorSeams != null)
                    Paint(armorSeams, Color.Lerp(Ice, Deep, integrity), Mathf.Lerp(.82f, .30f, integrity),
                        Mathf.Lerp(2.0f, .64f, integrity), integrity);
                if (!woreArmor && age < .29f)
                {
                    Burst(boss.transform.position, 2.2f, 1.2f, .57f, Mineral, boss.transform.rotation);
                    GroundDebris(boss.transform.position, 1.55f, 3.8f, 11);
                }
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
                    Burst(point, 2.62f, 2.2f, .62f, Ice, boss.transform.rotation);
                    GroundDebris(point, 1.65f, 5.9f, 15);
                    Emit(rig.chips, CorePoint, Vector3.up * 1.2f, 5.3f, 1.02f, .82f, .24f, 18, Slate);
                }
            }
            else if (woreArmor && !armored && state is not (BossState.PhaseTransition or BossState.Dead))
            {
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

        private void DrawStatus(BossState state, float elapsed)
        {
            bool transition = state == BossState.PhaseTransition;
            bool unstable = boss.Phase == 2;
            bool forging = state == BossState.Preparation && boss.ActionPattern == BossPattern.StoneArmor;
            bool calling = state == BossState.Preparation && boss.ActionPattern == BossPattern.LivingFragments;
            float rise = transition ? Mathf.Clamp01(elapsed / boss.Definition.TransitionDuration) :
                forging || calling ? Mathf.Clamp01(elapsed / WindupSeconds) : 1;
            if (transition && AcceptEvent(boss.StartedTick, elapsed - boss.Definition.TransitionDuration * .62f, .28f, ref transitionStamp))
            {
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
                Burst(root, 2.6f, 1.72f, .63f, Mineral, boss.transform.rotation);
                GroundDebris(root, 1.4f, 4.1f, 11);
                Emit(rig.sparks, CorePoint, Vector3.down * .6f, 3.1f, .42f, .54f, .19f, 16, Ice);
            }
            if (lastState == BossState.Staggered && state == BossState.Idle)
                Emit(rig.dust, root + Vector3.up * .24f, Vector3.up * .52f, 1.1f, .72f, .5f, .57f, 7, Clay);

            bool tired = boss.MonolithCoreVisuallyExposed;
            float recoveryAge = elapsed - (CombatRules.Ticks(boss.Attack.Timing.Windup, delta) +
                CombatRules.Ticks(boss.Attack.Timing.Active, delta)) * delta;
            if (tired && AcceptEvent(boss.StartedTick, recoveryAge, .22f, ref fatigueStamp))
            {
                Emit(rig.dust, CorePoint, -body.forward * .2f + Vector3.up * .75f, .7f, .25f, .59f, .58f, 5, Clay);
                Emit(rig.sparks, CorePoint, Vector3.down * 1.0f, 1.7f, .31f, .44f, .13f, 11, Ice);
            }

            for (int i = 0; i < seams.Length; i++)
            {
                var seam = seams[i];
                if (seam == null) continue;
                seam.enabled = unstable || staggered;
                if (!seam.enabled) continue;
                float pulse = reduced ? .5f : .5f + .5f * Mathf.Sin(clock * 5.5f - i * .76f);
                Paint(seam, transition || staggered ? Mineral : Deep,
                    transition ? rise * (.32f + pulse * .54f) : .23f + pulse * .18f,
                    transition ? Mathf.Lerp(.48f, 2.05f, rise) : .94f + .28f * pulse, 1);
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
            DrawFootsteps(state, elapsed);
        }

        private void DrawFootsteps(BossState state, float elapsed)
        {
            int beat = Mathf.FloorToInt((elapsed * 7 + Mathf.PI * .5f) / Mathf.PI);
            if (state == BossState.Approach && lastState == BossState.Approach && beat > footBeat &&
                (boss.transform.position - footOrigin).sqrMagnitude > .17f)
            {
                var foot = beat % 2 == 0 ? leftFoot : rightFoot;
                var point = foot.position;
                point.y = boss.transform.position.y;
                Emit(rig.dust, point + Vector3.up * .12f, -body.forward * .53f + Vector3.up * .30f,
                    1.07f, .36f, .55f, .53f, 6, Clay);
                Burst(point, .89f, .57f, .37f, Deep, boss.transform.rotation, cracks: false);
                footOrigin = boss.transform.position;
            }
            if (state != BossState.Approach || lastState != BossState.Approach) footOrigin = boss.transform.position;
            footBeat = beat;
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
            float pulse = reduced ? .56f : .53f + .47f * Mathf.Sin(clock * (casting ? 23 : 7.2f));
            float charge = instability ? Mathf.Clamp01(elapsed / boss.Definition.TransitionDuration) :
                casting ? Mathf.Clamp01(elapsed / WindupSeconds) : 0;
            float envelope = Mathf.SmoothStep(0, 1, Mathf.Clamp01((clock - exposedChanged) / .25f));
            float spread = open ? envelope : 1 - envelope;
            var center = CorePoint;
            Color tint = open || hit ? Ice : casting ? Color.Lerp(Mineral, Ice, charge) : boss.Phase == 2 ? Mineral : Deep;
            float brightness = hit ? 2.8f : casting || instability ? Mathf.Lerp(.84f, 2.6f, charge) :
                open ? 1.96f : transfer ? 1.74f : boss.Phase == 2 ? .95f : .52f;

            MeshAt(coreCrystal, center, Quaternion.LookRotation(body.forward, body.up) * Quaternion.Euler(0, clock * (reduced ? 0 : 37), 18),
                Vector3.one * (.40f + .15f * spread + .15f * charge), tint, .72f, brightness * (.84f + .16f * pulse));
            float halo = .52f + .30f * spread + .26f * charge;
            var vertical = Quaternion.LookRotation(body.up, body.forward);
            Ring(coreHalo, center + body.forward * .08f, vertical, halo * .69f, halo, 360, tint,
                .18f + .48f * Mathf.Max(spread, charge) + (boss.Phase == 2 ? .10f : 0), brightness);

            coreMark.enabled = open;
            if (open)
            {
                // The diamond frames the replicated weak point; the crystal follows the animated chest.
                var target = boss.MonolithCoreCenter + boss.transform.forward * .415f;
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

        private void DrawDefeat(float elapsed)
        {
            float collapse = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / .77f));
            var center = CorePoint;
            if (AcceptEvent(boss.StartedTick, elapsed - .22f, .30f, ref deathStamp))
            {
                Emit(rig.sparks, center, Vector3.up * 1.7f, 5.1f, .42f, .71f, .23f, 26, Ice);
                Burst(boss.transform.position, 4.5f, 2.43f, .92f, Mineral, boss.transform.rotation);
                GroundDebris(boss.transform.position, 2.7f, 6.4f, 22);
            }
            coreCrystal.enabled = elapsed < .77f;
            if (coreCrystal.enabled)
                MeshAt(coreCrystal, center, body.rotation * Quaternion.Euler(14, 90 * collapse, 0),
                    Vector3.one * Mathf.Lerp(.77f, .07f, collapse), Ice, 1 - collapse * .48f, Mathf.Lerp(2.9f, .3f, collapse));
            Ring(coreHalo, center, Quaternion.LookRotation(body.up, body.forward), .79f * (1 - collapse),
                1.17f * (1 - collapse), 360, Ice, .75f * (1 - collapse), 1.9f);
            rig.coreLight.enabled = elapsed < .77f;
            if (rig.coreLight.enabled)
            {
                rig.coreLight.transform.position = center;
                rig.coreLight.color = Mineral;
                rig.coreLight.intensity = 2.3f * (1 - collapse);
            }

            for (int i = 0; i < bodyPieces.Length; i++)
            {
                var piece = bodyPieces[i];
                if (!originalBodyVisibility[i] || !piece.TryGetComponent<MeshFilter>(out _)) continue;
                float threshold = Mathf.Lerp(.45f, 1.68f, breakupOrder[i]);
                bool visible = elapsed < threshold;
                if (piece.enabled && !visible && elapsed < DefeatDuration && elapsed - threshold < .24f)
                {
                    Emit(rig.chips, piece.bounds.center, Vector3.up * .78f, 4.1f, .31f, .71f, .23f, 6, Slate);
                    Emit(rig.dust, piece.bounds.center, Vector3.up * .47f, 1.4f, .34f, .63f, .69f, 3, Clay);
                }
                piece.enabled = visible;
                if (seams[i] == null) continue;
                seams[i].enabled = visible;
                if (visible) Paint(seams[i], Mineral, .64f, Mathf.Lerp(1.2f, 2.1f, collapse), .4f);
            }
        }

        private void RestoreBody()
        {
            for (int i = 0; i < bodyPieces.Length; i++)
                if (bodyPieces[i] != null) bodyPieces[i].enabled = originalBodyVisibility[i];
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
            internal EncounterSummon Actor;
            internal Fusion.NetworkId Id;
            internal Transform Body;
            internal Vector3 BodyScale, LastPosition;
            internal float NextFoot;
            internal int ExitStamp;
            internal bool Arrived;

            internal FragmentView(MeshRenderer ring, MeshRenderer transfer)
            {
                Ring = ring;
                Transfer = transfer;
            }

            internal void Attach(EncounterSummon actor)
            {
                Reset();
                Actor = actor;
                Id = actor.Object.Id;
                LastPosition = actor.transform.position;
                Body = actor.VisualBody != null ? actor.VisualBody.transform : null;
                if (Body != null) BodyScale = Body.localScale;
            }

            internal void Reset()
            {
                if (Body != null) Body.localScale = BodyScale;
                Body = null;
                Actor = null;
                Arrived = false;
                NextFoot = 0;
            }
        }
    }
}

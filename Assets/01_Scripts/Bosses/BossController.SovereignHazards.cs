using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossController
    {
        private int RuinTicks(float seconds) => CombatRules.Ticks(seconds, Runner.DeltaTime);

        private void PrepareSovereignStrike()
        {
            CloseSovereignCore();
            var config = Sovereign;
            int impact = StartedTick + RuinTicks(Attack.Timing.Windup);
            Vector3 target = LivingTarget() ? Target.transform.position : MotionOrigin + MotionRotation * Vector3.forward * 4;
            Vector3 forward = MotionRotation * Vector3.forward;
            Vector3 right = MotionRotation * Vector3.right;
            int targets;
            switch (ActionPattern)
            {
                case BossPattern.RuinArsenal:
                    targets = CollectRuinTargets(target);
                    int swords = Mathf.Clamp(config.Swords, 3, 5);
                    for (int i = 0; i < swords; i++)
                    {
                        float angle = Mathf.Lerp(-104, 104, (float)i / (swords - 1));
                        Vector3 from = MotionOrigin + MotionRotation * Quaternion.Euler(0, angle, 0) * Vector3.forward * 2.1f;
                        Vector3 direction = FlatDirection(from, ruinTargets[i % targets]);
                        if (direction == Vector3.zero) direction = forward;
                        StartRuinProjectile(RuinHazardKind.Sword, from, direction, config.SwordSpeed,
                            15, config.Arsenal.Range, impact + RuinTicks(i * config.SwordInterval), StartedTick, i);
                    }
                    break;
                case BossPattern.RuinWave:
                    StartRuinProjectile(RuinHazardKind.Wave, MotionOrigin + forward * 2, forward,
                        config.WaveSpeed, 11, config.Wave.Range * 2, impact, StartedTick, 0);
                    break;
                case BossPattern.RuinRain:
                    targets = CollectRuinTargets(target);
                    int rainCount = ParticipantCount >= 3 ? 5 : 4;
                    for (int i = 0; i < rainCount; i++)
                    {
                        Vector3 aim = ruinTargets[i % targets];
                        for (int sample = 0; sample < 9; sample++)
                        {
                            float radius = sample == 0 && i < targets ? 0 : 5.3f + .35f * (sample % 3);
                            Vector3 point = aim + MotionRotation * Quaternion.Euler(0, 45 * (i + sample), 0) * Vector3.forward * radius;
                            if (!TryCryptGround(point, out var floor) || !RuinSpace(floor, config.Rain.Range * 2 + 1)) continue;
                            AddRuinHazard(RuinHazardKind.Meteor, floor, MotionRotation, config.Rain.Range, 0,
                                impact + RuinTicks(i * config.RainInterval), RuinTicks(.18f), StartedTick);
                            break;
                        }
                    }
                    break;
                case BossPattern.RuinFracture:
                    var line = Pattern == BossPattern.RuinFractureChain ? MotionOrigin + forward * 5.1f : target + forward * 2.25f;
                    if (!RuinWallHasExit(line, right, forward)) break;
                    for (int i = 0; i < RuinWalls.Length; i++)
                    {
                        float side = 2.05f * (i - 1.5f);
                        if (TryRuinPlacement(line + right * side, out var floor))
                            AddRuinHazard(RuinHazardKind.Fracture, floor, MotionRotation, config.Fracture.Range, 0,
                                impact, RuinTicks(.2f), StartedTick);
                    }
                    break;
                case BossPattern.RuinPillars:
                    QueueRuinFormation(RuinHazardKind.Pillar, 3, 5.4f, impact);
                    break;
                case BossPattern.RuinGuardians:
                    QueueRuinFormation(RuinHazardKind.Guardian, 2, 5.2f, impact);
                    break;
                case BossPattern.RuinVortex:
                    if (TryCryptGround(target, out var vortex))
                        AddRuinHazard(RuinHazardKind.Vortex, vortex, MotionRotation, config.Vortex.Range, 0,
                            impact, RuinTicks(.18f), StartedTick);
                    break;
                case BossPattern.RuinFinale:
                    for (int i = 0; i < 3; i++)
                    {
                        int release = impact + RuinTicks(i * config.FinaleInterval);
                        AddRuinHazard(RuinHazardKind.Sector, SpawnPosition, MotionRotation * Quaternion.Euler(0, 120 * i, 0),
                            config.KingdomEnd.Range, 0, release, RuinTicks(.20f),
                            i == 0 ? StartedTick : release - RuinTicks(Mathf.Min(config.KingdomEnd.Timing.Windup, config.FinaleInterval)));
                    }
                    break;
            }
        }

        private int CollectRuinTargets(Vector3 first)
        {
            int count = 1;
            ruinTargets[0] = first;
            foreach (var player in Runner.ActivePlayers)
                if (count < ruinTargets.Length && Runner.TryGetPlayerObject(player, out var obj) && obj != Target &&
                    obj.TryGetComponent<HunterController>(out var hunter) && hunter.IsStanding)
                    ruinTargets[count++] = obj.transform.position;
            return count;
        }

        private bool RuinSpace(Vector3 point, float separation)
        {
            for (int i = 0; i < RuinHazards.Length; i++)
                if (RuinHazards[i].Kind != RuinHazardKind.None &&
                    (RuinHazards[i].Volume.Origin - point).sqrMagnitude < separation * separation) return false;
            return true;
        }

        private bool TryRuinPlacement(Vector3 point, out Vector3 ground) =>
            TryCryptGround(point, out ground) && (ground - MotionOrigin).sqrMagnitude > 10 &&
            CryptClear(ground);

        private bool RuinWallHasExit(Vector3 center, Vector3 right, Vector3 forward)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 end = center + sign * right * 5.2f;
                if (!TryCryptGround(end - forward * 1.6f, out var entrance) ||
                    !TryCryptGround(end + forward * 1.6f, out var exit)) continue;
                ashHitbox.transform.position = entrance;
                if (!ashHitbox.AreaHasCover(Runner.GetPhysicsScene(), exit + Vector3.up)) return true;
            }
            return false;
        }

        private bool CanCastRuinVortex(Vector3 proposed)
        {
            if (!TryCryptGround(proposed, out var center)) return false;
            foreach (var player in Runner.ActivePlayers)
            {
                if (!Runner.TryGetPlayerObject(player, out var obj) || !obj.TryGetComponent<HunterController>(out var hunter) || !hunter.IsStanding) continue;
                Vector3 origin = obj.transform.position;
                if (Vector3.ProjectOnPlane(origin - center, Vector3.up).sqrMagnitude > Sovereign.PullRadius * Sovereign.PullRadius) continue;
                Vector3 away = FlatDirection(center, origin);
                if (away == Vector3.zero) away = transform.right;
                bool escape = false;
                ashHitbox.transform.position = origin;
                for (int i = 0; i < 8 && !escape; i++)
                {
                    var direction = Quaternion.Euler(0, 45 * i, 0) * away;
                    var end = origin + direction * (Sovereign.Vortex.Range + 1.3f);
                    escape = (end - center).sqrMagnitude > Mathf.Pow(Sovereign.Vortex.Range + .85f, 2) &&
                        TryCryptGround(origin + (end - origin) * .5f, out _) && TryCryptGround(end, out var ground) &&
                        !ashHitbox.AreaHasCover(Runner.GetPhysicsScene(), ground + Vector3.up);
                }
                if (!escape) return false;
            }
            return true;
        }

        private void QueueRuinFormation(RuinHazardKind kind, int count, float radius, int impact)
        {
            int placed = 0;
            for (int i = 0; i < 10 && placed < count; i++)
            {
                var point = MotionOrigin + MotionRotation * Quaternion.Euler(0, 45 + i * 97, 0) * Vector3.forward * (radius + i * .22f);
                if (TryRuinPlacement(point, out var floor) && RuinSpace(floor, 3.2f) &&
                    AddRuinHazard(kind, floor, MotionRotation, .9f, 0, impact, 1, StartedTick, placed)) placed++;
            }
            if (placed >= 2) return;
            for (int i = 0; i < RuinHazards.Length; i++)
                if (RuinHazards[i].Kind == kind) RuinHazards.Set(i, default);
        }

        private bool StartRuinProjectile(RuinHazardKind kind, Vector3 from, Vector3 direction, float speed,
            float distance, float width, int launch, int warning, int variant)
        {
            var rotation = Quaternion.LookRotation(direction);
            return AddRuinHazard(kind, from, rotation, width, .44f, launch,
                RuinTicks(distance / speed), warning, variant, from + direction * distance);
        }

        private bool AddRuinHazard(RuinHazardKind kind, Vector3 point, Quaternion facing, float width, float length,
            int impact, int ticks, int warning, int variant = 0, Vector3? destination = null)
        {
            for (int i = 0; i < RuinHazards.Length; i++)
            {
                if (RuinHazards[i].Kind != RuinHazardKind.None) continue;
                RuinHazards.Set(i, new RuinHazard
                {
                    Kind = kind, WarningTick = warning, Variant = variant,
                    Volume = new ElementalVolume
                    {
                        Origin = point, Destination = destination ?? point, Rotation = facing,
                        Size = new Vector2(width, length), StartTick = impact, EndTick = impact + ticks,
                        Shape = destination.HasValue ? ElementalShape.Box : ElementalShape.Disc
                    }
                });
                ruinHitboxes[i].BeginStrike();
                return true;
            }
            return false;
        }

        private void ResolveSovereignEncounter()
        {
            if (ruinHitboxes == null || ruinHitboxes.Length != RuinHazards.Length) return;
            int tick = Runner.Tick.Raw;
            MeleeHitbox fractureStrike = null;
            for (int i = 0; i < RuinHazards.Length; i++)
            {
                var hazard = RuinHazards[i];
                if (hazard.Kind == RuinHazardKind.None) continue;
                var volume = hazard.Volume;
                if (hazard.Kind == RuinHazardKind.Vortex && tick < volume.StartTick)
                    PullRuinHunters(volume);
                if (hazard.Kind == RuinHazardKind.Bolt && tick <= volume.StartTick &&
                    (!Runner.TryFindObject(RuinGuardians[1], out var caster) || caster.GetComponent<EncounterSummon>().Health <= 0))
                {
                    RuinHazards.Set(i, default);
                    continue;
                }
                if (tick < volume.StartTick) continue;
                if (hazard.Kind == RuinHazardKind.Fracture && tick == volume.StartTick)
                {
                    // A hunter between two crystals takes at most one hit from the line.
                    fractureStrike ??= ruinHitboxes[i];
                    volume.Resolve(fractureStrike, Sovereign.Fracture, tick);
                    continue;
                }
                if (tick >= volume.EndTick || !ResolveRuinHazard(ruinHitboxes[i], hazard, tick))
                    RuinHazards.Set(i, default);
            }
            if (fractureStrike != null)
                for (int i = 0; i < RuinHazards.Length; i++)
                {
                    var hazard = RuinHazards[i];
                    if (hazard.Kind == RuinHazardKind.Fracture && hazard.Volume.StartTick == tick)
                        SpawnRuinCrystal(RuinWalls, Sovereign.FracturePrefab, hazard.Volume, Sovereign.FractureLifetime);
                }
            UpdateRuinCrystals(RuinWalls);
            UpdateRuinCrystals(RuinPillars);
            ResolveProtectionBreak();
            for (int i = 0; i < RuinGuardians.Length; i++)
                if (Runner.TryFindObject(RuinGuardians[i], out var summon) && summon.IsValid)
                    summon.GetComponent<EncounterSummon>().ResolveEncounterTick();
        }

        private bool ResolveRuinHazard(MeleeHitbox strike, RuinHazard hazard, int tick)
        {
            var volume = hazard.Volume;
            if (hazard.Kind is RuinHazardKind.Sword or RuinHazardKind.Wave or RuinHazardKind.Bolt)
            {
                Vector3 from = volume.Position(tick - 1), to = volume.Position(tick);
                strike.transform.SetPositionAndRotation(from, volume.Rotation);
                if (!TryCryptGround(to, out var floor) || strike.AreaHasCover(Runner.GetPhysicsScene(), floor + Vector3.up)) return false;
                volume.Resolve(strike, hazard.Kind == RuinHazardKind.Sword ? Sovereign.Arsenal :
                    hazard.Kind == RuinHazardKind.Wave ? Sovereign.Wave : Sovereign.StaffGuardian.GetComponent<EncounterSummon>().VisualAttack, tick);
                return hazard.Kind == RuinHazardKind.Wave || strike.LastOutcome == DamageOutcome.Rejected;
            }
            if (hazard.Kind == RuinHazardKind.Pillar)
            {
                SpawnRuinCrystal(RuinPillars, Sovereign.PillarPrefab, volume, Sovereign.PillarLifetime);
                return false;
            }
            if (hazard.Kind == RuinHazardKind.Guardian)
            {
                SpawnRuinGuardian(hazard.Variant, volume);
                return false;
            }
            if (hazard.Kind == RuinHazardKind.Fracture) return true;
            if (hazard.Kind == RuinHazardKind.Sector)
            {
                strike.transform.SetPositionAndRotation(volume.Origin, volume.Rotation);
                strike.ResolveRing(Sovereign.KingdomEnd, 0, 0, volume.Size.x * 2, Sovereign.SectorArc);
                return true;
            }
            if (hazard.Kind == RuinHazardKind.Vortex && tick == volume.StartTick) ClearRuinPull();
            volume.Resolve(strike, hazard.Kind == RuinHazardKind.Meteor ? Sovereign.Rain : Sovereign.Vortex, tick);
            return true;
        }

        private void PullRuinHunters(ElementalVolume volume)
        {
            float progress = Mathf.Clamp01(1 - (float)(volume.StartTick - Runner.Tick.Raw) / RuinTicks(Sovereign.Vortex.Timing.Windup));
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter) && hunter.IsStanding)
                {
                    var offset = Vector3.ProjectOnPlane(volume.Origin - obj.transform.position, Vector3.up);
                    float distance = offset.magnitude;
                    float proximity = Mathf.Clamp01((Sovereign.PullRadius - distance) / 2f);
                    float force = Sovereign.PullSpeed * SovereignCombat.PullStrength(progress) * proximity;
                    hunter.ApplyEncounterPull(offset.normalized * force);
                }
        }

        private void SpawnRuinCrystal(NetworkArray<NetworkId> slots, NetworkObject prefab, ElementalVolume volume, float lifetime)
        {
            if (prefab == null || !CryptClear(volume.Origin)) return;
            for (int i = 0; i < slots.Length; i++)
            {
                if (Runner.TryFindObject(slots[i], out _)) continue;
                Runner.TrySpawn(prefab, out var crystal, volume.Origin, volume.Rotation, onBeforeSpawned: (runner, obj) =>
                {
                    obj.GetComponent<EncounterObstacle>().Initialize(runner, Object, lifetime);
                    obj.GetComponent<EncounterFocus>().Initialize(runner, ParticipantCount, lifetime, 0);
                });
                if (crystal == null) return;
                slots.Set(i, crystal.Id);
                if (prefab == Sovereign.PillarPrefab) RuinProtectionEnd = TickTimer.CreateFromSeconds(Runner, lifetime);
                return;
            }
        }

        private void UpdateRuinCrystals(NetworkArray<NetworkId> slots)
        {
            for (int i = 0; i < slots.Length; i++)
                if (Runner.TryFindObject(slots[i], out var obj) && obj.GetComponent<EncounterFocus>().Broken)
                    obj.GetComponent<EncounterObstacle>().Break(.10f);
        }

        private void ResolveProtectionBreak()
        {
            if (RuinProtectionEnd.ExpiredOrNotRunning(Runner) || ActiveRuinPillarCount() != 0) return;
            RuinProtectionEnd = TickTimer.None;
            SovereignProtectionBrokenTick = Runner.Tick.Raw;
            ClearSovereignStrike();
            if (InSequence) CancelSequence();
            RuinVulnerability = Pause = TickTimer.CreateFromSeconds(Runner, Sovereign.BrokenProtectionDuration);
        }

        private void SpawnRuinGuardian(int slot, ElementalVolume volume)
        {
            var prefab = slot == 0 ? Sovereign.BladeGuardian : Sovereign.StaffGuardian;
            if (prefab == null || Runner.TryFindObject(RuinGuardians[slot], out _)) return;
            Runner.TrySpawn(prefab, out var guardian, volume.Origin, volume.Rotation, onBeforeSpawned: (runner, obj) =>
                obj.GetComponent<EncounterSummon>().Initialize(runner, Object, slot, Sovereign.GuardianLifetime, 2.3f + slot * .6f));
            if (guardian != null) RuinGuardians.Set(slot, guardian.Id);
        }

        internal bool ReserveRuinGuardianAttack(ActionTiming timing)
        {
            if (!EncounterEnabled || AttemptFinished || State is BossState.PhaseTransition or BossState.Staggered ||
                InSequence && !SovereignCombat.AllowsGuardianAttack(Pattern) ||
                !RuinGuardianLock.ExpiredOrNotRunning(Runner) || HasRuinHazards()) return false;
            RuinGuardianLock = TickTimer.CreateFromSeconds(Runner, timing.Windup + timing.Active + .95f);
            return true;
        }

        internal bool QueueRuinGuardianBolt(Vector3 origin, Vector3 forward, AttackDefinition attack)
        {
            if (!ReserveRuinGuardianAttack(attack.Timing)) return false;
            return StartRuinProjectile(RuinHazardKind.Bolt, origin, forward, Sovereign.BoltSpeed, attack.Range + 2,
                Sovereign.BoltWidth, Runner.Tick.Raw + RuinTicks(attack.Timing.Windup), Runner.Tick.Raw, 0);
        }
    }
}

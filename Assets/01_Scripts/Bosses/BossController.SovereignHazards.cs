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
            Vector3 forward = MotionRotation * Vector3.forward;
            switch (ActionPattern)
            {
                case BossPattern.RuinArsenal:
                    QueueRuinArsenal(impact);
                    break;
                case BossPattern.RuinWave:
                    StartRuinProjectile(RuinHazardKind.Wave, MotionOrigin + forward * SovereignCombat.WaveOriginOffset, forward,
                        config.WaveSpeed, 11, config.Wave.Range * 2, impact, StartedTick, SovereignCombat.AllWaveLanes);
                    break;
                case BossPattern.RuinRain:
                    RuinCastRain = QueueRuinField(RuinHazardKind.Meteor, impact);
                    break;
                case BossPattern.RuinFracture:
                    if (CanQueueRuinFractures()) RuinFractures = QueueRuinField(RuinHazardKind.Fracture, impact);
                    break;
                case BossPattern.RuinPillars:
                    QueueRuinFormation(RuinHazardKind.Pillar, 3, 5.4f, impact);
                    break;
                case BossPattern.RuinGuardians:
                    int guardians = new System.Random(RuinSeed(impact, 677)).Next(2, SovereignCombat.GuardianCapacity + 1);
                    QueueRuinFormation(RuinHazardKind.Guardian, guardians, 5.2f, impact);
                    break;
                case BossPattern.RuinVortex:
                    QueueRuinVortices(impact);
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

        private void QueueRuinVortices(int impact)
        {
            int seed = RuinSeed(impact, 563);
            int wanted = new System.Random(seed).Next(3, SovereignCombat.VortexCapacity + 1);
            int count = PlanRuinSites(Runner.GetPhysicsScene(), BeastArena(), RuinHazardKind.Vortex, wanted, seed, transform.position, out var facing);
            if (count < 3) return;
            for (int i = 0; i < count; i++)
                AddRuinHazard(RuinHazardKind.Vortex, plannedRuinSites[i], facing, Sovereign.Vortex.Range, 0,
                    impact + RuinTicks(Sovereign.VortexHold + i * .32f), RuinTicks(.18f), StartedTick, i);
        }

        private bool HasRuinVortex()
        {
            for (int i = SovereignCombat.CastSlots; i < RuinHazards.Length; i++)
                if (RuinHazards[i].Kind == RuinHazardKind.Vortex && Runner.Tick.Raw < RuinHazards[i].Volume.EndTick) return true;
            return false;
        }

        private bool RuinSpace(Vector3 point, float separation)
        {
            for (int i = 0; i < RuinHazards.Length; i++)
                if (RuinHazards[i].Kind != RuinHazardKind.None &&
                    (RuinHazards[i].Volume.Origin - point).sqrMagnitude < separation * separation) return false;
            return true;
        }

        private bool TryRuinPlacement(Vector3 point, out Vector3 ground) =>
            TryArenaGround(point, out ground) && (ground - MotionOrigin).sqrMagnitude > 10 &&
            CryptClear(ground);

        private void QueueRuinFormation(RuinHazardKind kind, int count, float radius, int impact)
        {
            var arena = kind == RuinHazardKind.Guardian ? BeastArena() : null;
            int samples = arena != null ? 24 : 10;
            int placed = 0;
            for (int i = 0; i < samples && placed < count; i++)
            {
                var point = MotionOrigin + MotionRotation * Quaternion.Euler(0, 45 + i * 97, 0) * Vector3.forward * (radius + i * .22f);
                if ((arena == null || arena.IsInsideArena(point, 1)) &&
                    TryRuinPlacement(point, out var floor) && RuinSpace(floor, 3.2f) &&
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
            bool vortex = kind == RuinHazardKind.Vortex;
            int end = vortex ? RuinHazards.Length : SovereignCombat.CastSlots;
            for (int i = vortex ? SovereignCombat.CastSlots : 0; i < end; i++)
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
                if (!vortex) ruinHitboxes[i].BeginStrike();
                return true;
            }
            return false;
        }

        private void ResolveSovereignEncounter()
        {
            if (ruinHitboxes == null || ruinHitboxes.Length != SovereignCombat.CastSlots || terrainHitbox == null) return;
            int tick = Runner.Tick.Raw;
            ResolveRuinArsenal(tick);
            ResolveRuinFields(tick);
            if (HasRuinVortex()) PullRuinHunters(tick);
            for (int i = 0; i < RuinHazards.Length; i++)
            {
                var hazard = RuinHazards[i];
                if (hazard.Kind == RuinHazardKind.None) continue;
                var volume = hazard.Volume;
                if (hazard.Kind == RuinHazardKind.Bolt && tick <= volume.StartTick &&
                    (!Runner.TryFindObject(RuinGuardians[hazard.Variant], out var caster) || caster.GetComponent<EncounterSummon>().Health <= 0))
                {
                    RuinHazards.Set(i, default);
                    continue;
                }
                if (tick < volume.StartTick) continue;
                var strike = i < SovereignCombat.CastSlots ? ruinHitboxes[i] : terrainHitbox;
                if (tick >= volume.EndTick)
                    RuinHazards.Set(i, default);
                else if (hazard.Kind == RuinHazardKind.Wave)
                    ResolveRuinWave(i, strike, hazard, tick);
                else if (!ResolveRuinHazard(strike, hazard, tick))
                    RuinHazards.Set(i, default);
            }
            UpdateRuinCrystals(RuinWalls);
            UpdateRuinCrystals(RuinPillars);
            ResolveProtectionBreak();
            for (int i = 0; i < RuinGuardians.Length; i++)
                if (Runner.TryFindObject(RuinGuardians[i], out var summon) && summon.IsValid)
                    summon.GetComponent<EncounterSummon>().ResolveEncounterTick();
        }

        private void ResolveRuinWave(int slot, MeleeHitbox strike, RuinHazard wave, int tick)
        {
            int survivors = wave.Variant;
            // The cast's hit registry is shared where lanes overlap near the boss.
            for (int i = 0; i < SovereignCombat.WaveDirections; i++)
            {
                var lane = SovereignCombat.WaveLane(wave, i);
                if (lane.Kind == RuinHazardKind.None) continue;
                var from = tick == lane.Volume.StartTick ? SovereignCombat.WavePivot(wave) : lane.Volume.Position(tick - 1);
                if (!ResolveRuinProjectile(strike, lane.Volume, Sovereign.Wave, from, tick)) survivors &= ~(1 << i);
            }
            if (survivors == wave.Variant) return;
            wave.Variant = survivors;
            RuinHazards.Set(slot, survivors == 0 ? default : wave);
        }

        private bool ResolveRuinProjectile(MeleeHitbox strike, ElementalVolume volume, AttackDefinition attack, Vector3 from, int tick)
        {
            strike.transform.SetPositionAndRotation(from, volume.Rotation);
            if (!TryArenaGround(volume.Position(tick), out var floor) ||
                strike.AreaHasCover(Runner.GetPhysicsScene(), floor + Vector3.up)) return false;
            volume.Resolve(strike, attack, tick);
            return true;
        }

        private bool ResolveRuinHazard(MeleeHitbox strike, RuinHazard hazard, int tick)
        {
            var volume = hazard.Volume;
            if (hazard.Kind == RuinHazardKind.Bolt)
            {
                var attack = Sovereign.StaffGuardian.GetComponent<EncounterSummon>().VisualAttack;
                return ResolveRuinProjectile(strike, volume, attack, volume.Position(tick - 1), tick) &&
                    strike.LastOutcome == DamageOutcome.Rejected;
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
            if (hazard.Kind == RuinHazardKind.Sector)
            {
                strike.transform.SetPositionAndRotation(volume.Origin, volume.Rotation);
                strike.ResolveRing(Sovereign.KingdomEnd, 0, 0, volume.Size.x * 2, Sovereign.SectorArc);
                return true;
            }
            if (hazard.Kind == RuinHazardKind.Vortex && tick == volume.StartTick)
            {
                strike.BeginStrike();
                volume.Resolve(strike, Sovereign.Vortex, tick);
            }
            return true;
        }

        private void PullRuinHunters(int tick)
        {
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter) && hunter.IsStanding)
                {
                    var pull = Vector3.zero;
                    for (int i = SovereignCombat.CastSlots; i < RuinHazards.Length; i++)
                    {
                        var hazard = RuinHazards[i];
                        if (hazard.Kind != RuinHazardKind.Vortex || tick >= hazard.Volume.StartTick) continue;
                        float progress = Mathf.InverseLerp(hazard.WarningTick, hazard.Volume.StartTick, tick);
                        var offset = Vector3.ProjectOnPlane(hazard.Volume.Origin - obj.transform.position, Vector3.up);
                        float proximity = Mathf.Clamp01((Sovereign.PullRadius - offset.magnitude) / 2f);
                        pull += offset.normalized * (Sovereign.PullSpeed * SovereignCombat.PullStrength(progress) * proximity);
                    }
                    hunter.ApplyEncounterPull(Vector3.ClampMagnitude(pull, Sovereign.PullSpeed));
                }
        }

        private void SpawnRuinCrystal(NetworkArray<NetworkId> slots, NetworkObject prefab, ElementalVolume volume, float lifetime)
        {
            if (prefab == null || !(prefab == Sovereign.FracturePrefab ? RuinWallIsClear(volume) : CryptClear(volume.Origin))) return;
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
            var prefab = SovereignCombat.IsStaffGuardian(slot) ? Sovereign.StaffGuardian : Sovereign.BladeGuardian;
            if (prefab == null || Runner.TryFindObject(RuinGuardians[slot], out _)) return;
            Runner.TrySpawn(prefab, out var guardian, volume.Origin, volume.Rotation, onBeforeSpawned: (runner, obj) =>
                obj.GetComponent<EncounterSummon>().Initialize(runner, Object, slot, Sovereign.GuardianLifetime, .9f + slot * .33f));
            if (guardian != null) RuinGuardians.Set(slot, guardian.Id);
        }

        private bool HasRuinGuardianTurn(EncounterSummon requester)
        {
            for (int i = 0; i < RuinGuardians.Length; i++)
                if (i != requester.Ordinal && Runner.TryFindObject(RuinGuardians[i], out var actor) && actor.IsValid &&
                    actor.GetComponent<EncounterSummon>().HasEarlierRuinGuardianTurn(requester)) return false;
            return true;
        }

        internal bool QueueRuinGuardianBolt(EncounterSummon caster, Vector3 forward)
        {
            var attack = caster.VisualAttack;
            if (!ReserveSummonAttack(attack.Timing, guardian: caster)) return false;
            int now = Runner.Tick.Raw;
            if (StartRuinProjectile(RuinHazardKind.Bolt, caster.transform.position, forward, Sovereign.BoltSpeed, attack.Range + 2,
                    Sovereign.BoltWidth, now + RuinTicks(attack.Timing.Windup), now, caster.Ordinal)) return true;
            SummonAttackWindow = TickTimer.None;
            return false;
        }
    }
}

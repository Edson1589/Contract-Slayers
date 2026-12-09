using System;
using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossController
    {
        [Networked] private TickTimer SummonAttackWindow { get; set; }

        private void ScheduleArenaHazards()
        {
            var ready = TickTimer.CreateFromSeconds(Runner, Aggression.ArenaHazardDelay);
            if (IsAshGuardian) AshPhaseColumnCooldown = ready;
            if (IsBeast) BeastPhaseRootCooldown = ready;
            if (IsMonolith) MonolithPhaseColumnsReady = ready;
            if (IsExecutioner) CryptPhaseHandsReady = ready;
            if (IsSovereign)
            {
                RuinNextPhaseRain = ready;
                RuinNextPhaseFractures = TickTimer.CreateFromSeconds(Runner, Aggression.ArenaHazardDelay + 2);
            }
        }

        private bool ArenaHazardReady(TickTimer ready) =>
            ready.ExpiredOrNotRunning(Runner) && !AttacksSuspended && SummonAttackWindow.ExpiredOrNotRunning(Runner) &&
            (!InSequence || InFinalRecovery && !definition.PreservesRecovery(Pattern, Step, StrikeCount)) &&
            (ReadThreats(out _) & (BossThreat.Area | BossThreat.Projectile | BossThreat.Control | BossThreat.Ultimate)) == 0;

        private TickTimer NextArenaHazard(int endTick) => TickTimer.CreateFromTicks(Runner,
            Mathf.Max(0, endTick - Runner.Tick.Raw) + CombatRules.Ticks(Aggression.ArenaHazardDelay, Runner.DeltaTime));

        private BossThreat ReadThreats(out int pressure)
        {
            var threats = BossThreat.None;
            pressure = 0;
            int tick = Runner.Tick.Raw;
            if (AshVolumeCount > 0 || AshPresent || TerrainMask != 0)
            {
                threats |= BossThreat.Area;
                pressure += AshVolumeCount + (AshPresent ? 2 : 0) + (TerrainMask != 0 ? 1 : 0);
            }
            if (IsAshGuardian && AshPhaseColumnCount > 0)
            {
                threats |= BossThreat.Area;
                pressure++;
            }

            if (IsBeast)
            {
                if (HasLiveBeastHazards())
                {
                    for (int i = 0; i < BeastHazardCount; i++)
                    {
                        var point = BeastHazardPoints[i];
                        int active = CombatRules.Ticks(Heath.HazardAttack(point.Kind).Timing.Active, Runner.DeltaTime);
                        if (tick >= point.ImpactTick + active) continue;
                        threats |= point.Kind == HeathHazardKind.Quill ? BossThreat.Projectile : BossThreat.Area;
                        pressure++;
                    }
                }
                if (HasLiveBeastPhaseRoots())
                {
                    threats |= BossThreat.Area;
                    pressure++;
                }
                AddActors(BeastSummons, BossThreat.Summon, ref threats, ref pressure);
            }
            if (IsMonolith)
            {
                for (int i = 0; i < MonolithCastHazardCount; i++)
                {
                    if (tick >= MonolithCastHazard(i, Runner.DeltaTime).Volume.EndTick) continue;
                    threats |= BossThreat.Area;
                    pressure++;
                    break;
                }
                if (MonolithColumnCount > 0 && tick < MonolithColumnsEndTick(Runner.DeltaTime))
                {
                    threats |= BossThreat.Area;
                    pressure++;
                }
                // A field of solid cover still leaves room for the boss to attack.
                for (int i = 0; i < MonolithPillars.Length; i++)
                {
                    if (!TryPillar(i, out var pillar) || !pillar.ProvidesCover) continue;
                    threats |= BossThreat.Obstacle;
                    pressure++;
                    break;
                }
                // Returning fragments heal the boss and leave the attack window available.
            }
            if (IsExecutioner)
            {
                int hazardPressure = CryptEchoesRemaining > 0 ? 1 : 0;
                if (CryptEchoesRemaining > 0) threats |= BossThreat.Area;
                for (int i = 0; i < CryptHazards.Length; i++)
                {
                    var hazard = CryptHazards[i];
                    if (hazard.Kind == CryptHazardKind.None || tick >= hazard.EndTick) continue;
                    threats |= hazard.Kind is CryptHazardKind.Soul or CryptHazardKind.Wave ? BossThreat.Projectile : BossThreat.Area;
                    hazardPressure++;
                }
                // Keep the original pressure ceiling for larger Crypt waves and legions.
                pressure += Math.Min(hazardPressure, 3);
                if (CryptHandCount > 0 && tick < CryptHandsActiveEnd(Runner.DeltaTime))
                {
                    threats |= BossThreat.Area;
                    pressure++;
                }
                int summonPressure = 0;
                AddActors(CryptSummons, BossThreat.Summon, ref threats, ref summonPressure);
                pressure += Math.Min(summonPressure, 3);
                if (CryptFocusId != default) { threats |= BossThreat.Summon; pressure++; }
            }
            if (IsSovereign)
            {
                for (int i = 0; i < SovereignCombat.CastSlots; i++)
                {
                    var hazard = RuinHazards[i];
                    if (hazard.Kind == RuinHazardKind.None || tick >= hazard.Volume.EndTick) continue;
                    threats |= hazard.Kind switch
                    {
                        RuinHazardKind.Wave or RuinHazardKind.Bolt => BossThreat.Projectile,
                        RuinHazardKind.Sector => BossThreat.Ultimate,
                        RuinHazardKind.Guardian => BossThreat.Summon,
                        RuinHazardKind.Pillar => BossThreat.Obstacle,
                        _ => BossThreat.Area
                    };
                    pressure++;
                }
                if (RuinSwordWarning != 0)
                {
                    threats |= BossThreat.Projectile;
                    pressure++;
                }
                if (RuinCastRain.Count > 0 || RuinPhaseRain.Count > 0 || HasRuinVortex())
                {
                    threats |= BossThreat.Area;
                    pressure++;
                }
                if (HasRuinWallField())
                {
                    threats |= BossThreat.Obstacle;
                    pressure++;
                }
                if (RuinFractures.Count > 0) threats |= BossThreat.Area;
                AddActors(RuinPillars, BossThreat.Obstacle, ref threats, ref pressure);
                int guardianPressure = 0;
                AddActors(RuinGuardians, BossThreat.Summon, ref threats, ref guardianPressure);
                pressure += Math.Min(guardianPressure, 2);
            }
            if (IsBeast || IsExecutioner)
                foreach (var player in Runner.ActivePlayers)
                    if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter) &&
                        hunter.IsStanding && hunter.EncounterSlowed)
                    {
                        threats |= BossThreat.Control;
                        pressure++;
                    }
            if (!SummonAttackWindow.ExpiredOrNotRunning(Runner))
            {
                if (!IsSovereign) threats |= BossThreat.SummonStrike;
                pressure++;
            }
            return threats;
        }

        private void AddActors(NetworkArray<NetworkId> ids, BossThreat kind, ref BossThreat threats, ref int pressure)
        {
            for (int i = 0; i < ids.Length; i++)
            {
                if (!Runner.TryFindObject(ids[i], out var actor) || !actor.IsValid) continue;
                if (actor.TryGetComponent<EncounterObstacle>(out var obstacle) && !obstacle.ProvidesCover ||
                    actor.TryGetComponent<EncounterSummon>(out var summon) && summon.Health <= 0) continue;
                threats |= kind;
                pressure++;
            }
        }

        internal bool ReserveSummonAttack(ActionTiming timing, bool cryptLegion = false, EncounterSummon guardian = null)
        {
            if (SummonAttacksSuspended || !SummonAttackWindow.ExpiredOrNotRunning(Runner)) return false;
            if (guardian != null)
            {
                if (!HasRuinGuardianTurn(guardian) || (ReadThreats(out _) & (BossThreat.Area | BossThreat.Control | BossThreat.Ultimate)) != 0)
                    return false;
            }
            else if (!CanReserveSummonAttack(cryptLegion)) return false;

            // Leave one readable warning before another summon can commit damage.
            SummonAttackWindow = TickTimer.CreateFromSeconds(Runner, timing.Windup + timing.Active + .3f);
            return true;
        }

        private bool CanReserveSummonAttack(bool cryptLegion)
        {
            if (IsBeast)
            {
                // Pack bites take turns during a boss sequence and leave a decision tick between warnings.
                int bossDecisionTicks = State == BossState.BeastExhausted ? 0 :
                    CombatRules.Ticks(Aggression.DecisionInterval, Runner.DeltaTime);
                return BeastRules.PackBiteWindowOpen(Runner.Tick.Raw, SummonAttackWindow.TargetTick, bossDecisionTicks);
            }
            if (InSequence && !InFinalRecovery) return false;
            // Give the Executioner a decision between turns in a full legion.
            if (cryptLegion && SummonAttackWindow.TargetTick is int end &&
                Runner.Tick.Raw < end + CombatRules.Ticks(Aggression.DecisionInterval, Runner.DeltaTime)) return false;

            var threats = ReadThreats(out int pressure);
            if ((threats & ~(BossThreat.Summon | BossThreat.Obstacle)) != 0) return false;
            int standing = 0;
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter) && hunter.IsStanding)
                    standing++;
            return pressure + 1 <= Aggression.PressureBudget(standing);
        }
    }
}

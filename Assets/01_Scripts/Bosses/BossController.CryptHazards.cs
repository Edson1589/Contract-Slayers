using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossController
    {
        private readonly PlayerRef[] cryptSoulTargets = new PlayerRef[4];

        private bool HasCryptHazards()
        {
            for (int i = 0; i < CryptHazards.Length; i++)
                if (CryptHazards[i].Kind != CryptHazardKind.None) return true;
            return false;
        }

        private void AddCryptHazard(CryptHazardKind kind, Vector3 position, Vector3 direction,
            float delay, float life, PlayerRef target = default)
        {
            for (int i = 0; i < CryptHazards.Length; i++)
            {
                if (CryptHazards[i].Kind != CryptHazardKind.None) continue;
                int release = Runner.Tick.Raw + CombatRules.Ticks(delay, Runner.DeltaTime);
                CryptHazards.Set(i, new CryptHazard
                {
                    Kind = kind, Position = position, Direction = direction, Target = target,
                    ReleaseTick = release, EndTick = release + CombatRules.Ticks(life, Runner.DeltaTime)
                });
                cryptHitboxes[i].BeginStrike();
                return;
            }
        }

        private bool FindCryptEchoes(bool replay)
        {
            var center = Target.transform.position;
            if (!TryCryptPlacement(center, 3.15f, 2, out cryptFormation[0], transform.position, 2.35f)) return false;
            return replay || TryCryptPlacement(center, 3.15f, 6, out cryptFormation[1], cryptFormation[0], 3.5f);
        }

        private void PrepareCryptEchoes(bool replay)
        {
            if (!FindCryptEchoes(replay)) return;
            var center = Target.transform.position;
            int count = replay ? 1 : 2;
            for (int i = 0; i < count; i++)
            {
                var point = cryptFormation[i];
                float delay = Attack.Timing.Windup + Attack.Timing.Active + Crypt.EchoWarning + i * Crypt.EchoInterval;
                if (replay && AshPresent)
                    delay = Mathf.Max(delay, AshWarningSeconds + definition.AshDuration - AshElapsed + Crypt.EchoWarning);
                AddCryptHazard(CryptHazardKind.Echo, point, FlatDirection(point, center), delay,
                    Crypt.Echo.Timing.Active + Crypt.Echo.Timing.Recovery);
            }
        }

        private void PrepareCryptHands()
        {
            float delay = Mathf.Max(Crypt.Cast.Timing.Windup, Crypt.Hands.Timing.Windup);
            if (TryCryptGround(Target.transform.position, out var first))
                AddCryptHazard(CryptHazardKind.Hands, first, transform.forward, delay, Crypt.Hands.Timing.Active + .4f);
            if (ParticipantCount < 2) return;
            foreach (var player in Runner.ActivePlayers)
            {
                if (!Runner.TryGetPlayerObject(player, out var obj) || obj == Target ||
                    !obj.TryGetComponent<HunterController>(out var hunter) || !hunter.IsStanding ||
                    Vector3.Distance(obj.transform.position, transform.position) > 11 ||
                    !CryptCombat.HasSpace(obj.transform.position, Target.transform.position, Crypt.HandRadius * 2 + 1) ||
                    !TryCryptGround(obj.transform.position, out var point)) continue;
                AddCryptHazard(CryptHazardKind.Hands, point, -transform.forward, delay + .85f, Crypt.Hands.Timing.Active + .4f);
                break;
            }
        }

        private void PrepareCryptSouls()
        {
            float delay = Mathf.Max(Crypt.Cast.Timing.Windup, Crypt.Soul.Timing.Windup);
            var direction = FlatDirection(transform.position, Target.transform.position);
            var side = Vector3.Cross(Vector3.up, direction);
            int targetCount = 1;
            cryptSoulTargets[0] = Target.InputAuthority;
            foreach (var player in Runner.ActivePlayers)
                if (targetCount < cryptSoulTargets.Length && player != Target.InputAuthority &&
                    Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter) &&
                    hunter.IsStanding && Vector3.Distance(obj.transform.position, transform.position) <= 13)
                    cryptSoulTargets[targetCount++] = player;
            for (int i = 0; i < CryptCombat.HazardCapacity; i++)
            {
                var position = transform.position + direction * 1.35f + side * ((i - 1) * .85f);
                AddCryptHazard(CryptHazardKind.Soul, position, direction, delay + i * Crypt.SoulSpacing, Crypt.SoulLifetime,
                    cryptSoulTargets[i % targetCount]);
            }
        }

        private void ResolveCryptHazards()
        {
            var physics = Runner.GetPhysicsScene();
            for (int i = 0; i < CryptHazards.Length; i++)
            {
                var hazard = CryptHazards[i];
                if (hazard.Kind == CryptHazardKind.None || Runner.Tick.Raw < hazard.ReleaseTick) continue;
                if (Runner.Tick.Raw >= hazard.EndTick) { CryptHazards.Set(i, default); continue; }
                var strike = cryptHitboxes[i];
                strike.transform.SetPositionAndRotation(hazard.Position, Quaternion.LookRotation(hazard.Direction));
                int age = Runner.Tick.Raw - hazard.ReleaseTick;
                if (hazard.Kind == CryptHazardKind.Hands)
                {
                    if (age < CombatRules.Ticks(Crypt.Hands.Timing.Active, Runner.DeltaTime))
                        strike.ResolveDisc(Crypt.Hands, Crypt.HandRadius, SlowCryptHunter);
                    continue;
                }
                if (hazard.Kind == CryptHazardKind.Echo)
                {
                    if (age < CombatRules.Ticks(Crypt.Echo.Timing.Active, Runner.DeltaTime)) strike.Resolve(Crypt.Echo);
                    continue;
                }
                bool soul = hazard.Kind == CryptHazardKind.Soul;
                if (soul && Runner.TryGetPlayerObject(hazard.Target, out var obj) &&
                    obj.TryGetComponent<HunterController>(out var hunter) && hunter.IsStanding)
                {
                    var toward = FlatDirection(hazard.Position, obj.transform.position);
                    if (toward != Vector3.zero)
                        hazard.Direction = Vector3.RotateTowards(hazard.Direction, toward,
                            Mathf.Deg2Rad * Crypt.SoulTurnSpeed * Runner.DeltaTime, 0);
                }
                var attack = soul ? Crypt.Soul : Crypt.Wave;
                var next = hazard.Position + hazard.Direction * ((soul ? Crypt.SoulSpeed : Crypt.WaveSpeed) * Runner.DeltaTime);
                if (!TryCryptGround(next, out var ground) ||
                    strike.AreaHasCover(physics, ground + hazard.Direction * .28f + Vector3.up))
                {
                    CryptHazards.Set(i, default);
                    continue;
                }
                strike.ResolveDisc(attack, attack.Range);
                hazard.Position = ground;
                CryptHazards.Set(i, soul && strike.LastOutcome != DamageOutcome.Rejected ? default : hazard);
            }
        }

        private void SlowCryptHunter(HunterController hunter) => hunter.ApplyMovementSlow(Crypt.SlowSpeedMultiplier, Crypt.SlowDuration);

        private void ResolveCryptSummons()
        {
            for (int i = 0; i < CryptSummons.Length; i++)
                if (Runner.TryFindObject(CryptSummons[i], out var obj)) obj.GetComponent<EncounterSummon>().ResolveEncounterTick();
        }
    }
}

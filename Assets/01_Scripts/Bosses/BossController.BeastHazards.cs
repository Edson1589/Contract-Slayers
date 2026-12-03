using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossController
    {
        private readonly Collider[] heathFloorOverlaps = new Collider[1];
        private System.Action<HunterController> applyBeastRoots;
        [Networked] public int BeastHazardCount { get; private set; }
        [Networked, Capacity(HeathFangCombat.HazardCapacity)] public NetworkArray<HeathHazard> BeastHazards => default;
        [Networked, Capacity(HeathFangCombat.SummonCapacity)] private NetworkArray<NetworkId> BeastSummons => default;
        [Networked, Capacity(HeathFangCombat.SummonCapacity)] public NetworkArray<HeathSummonExit> BeastSummonExits => default;

        private void PrepareBeastHazards()
        {
            if (!CreatesBeastHazards(ActionPattern) || HasLiveBeastHazards()) return;
            ClearBeastHazards();
            int tick = Runner.Tick.Raw;
            Vector3 forward = MotionRotation * Vector3.forward;
            Vector3 right = MotionRotation * Vector3.right;
            int windup = CombatRules.Ticks(Attack.Timing.Windup, Runner.DeltaTime);
            if (ActionPattern == BossPattern.Leap)
            {
                int landing = tick + windup + CombatRules.Ticks(Heath.LandingThornDelay, Runner.DeltaTime);
                for (int i = 0; i < 6; i++)
                    AddBeastHazard(HeathHazardKind.Thorns, MotionDestination + Quaternion.Euler(0, i * 60, 0) *
                        forward * Heath.LandingThornRadius, landing);
            }
            else if (Pattern == BossPattern.Thorns || Pattern == BossPattern.Charge && Step == 0)
            {
                bool linked = Pattern == BossPattern.Charge;
                int first = tick + (linked ? windup + CombatRules.Ticks(Attack.Timing.Active + Heath.LandingThornDelay, Runner.DeltaTime) :
                    CombatRules.Ticks(Heath.Thorns.Timing.Windup, Runner.DeltaTime));
                Vector3 start = MotionOrigin + forward * 1.8f + (linked ? right * (3.2f * BeastOrbitSign) : Vector3.zero);
                for (int i = 0; i < Mathf.Min(Heath.ThornCount, BeastHazards.Length); i++)
                {
                    int impact = first + (i == 0 ? 0 : CombatRules.Ticks(i * Heath.ThornInterval, Runner.DeltaTime));
                    if (!AddBeastHazard(HeathHazardKind.Thorns, start + forward * (i * Heath.ThornSpacing), impact)) break;
                }
            }
            else if (Pattern == BossPattern.QuillRain && LivingTarget())
            {
                int impact = tick + CombatRules.Ticks(Heath.Quill.Timing.Windup, Runner.DeltaTime);
                int launch = Mathf.Max(tick, impact - CombatRules.Ticks(Heath.QuillFlight, Runner.DeltaTime));
                Vector3 center = BeastRules.Destination(MotionOrigin, Target.transform.position, 14);
                AddBeastHazard(HeathHazardKind.Quill, center, impact, launch);
                for (int i = 1; i < Mathf.Min(Heath.QuillCount, BeastHazards.Length); i++)
                    AddBeastHazard(HeathHazardKind.Quill, center + Quaternion.Euler(0, (i - 1) * 360f / (Heath.QuillCount - 1), 0) *
                        right * Heath.QuillSpread, impact, launch);
            }
            else if (Pattern == BossPattern.TrappingRoots && LivingTarget())
            {
                int impact = tick + CombatRules.Ticks(Heath.Roots.Timing.Windup, Runner.DeltaTime);
                var center = Target.transform.position;
                AddBeastHazard(HeathHazardKind.Roots, center, impact);
                foreach (var player in Runner.ActivePlayers)
                {
                    if (BeastHazardCount >= 3) break;
                    if (Runner.TryGetPlayerObject(player, out var obj) && obj != Target &&
                        obj.TryGetComponent<HunterController>(out var hunter) && hunter.IsStanding &&
                        Vector3.Distance(MotionOrigin, obj.transform.position) < 18)
                        AddBeastHazard(HeathHazardKind.Roots, obj.transform.position, impact);
                }
                for (int sign = -1; sign <= 1 && BeastHazardCount < 3; sign += 2)
                    AddBeastHazard(HeathHazardKind.Roots, center + (right * sign + forward * .8f) * (Heath.Roots.Range * 2.6f), impact);
            }
        }

        private static bool CreatesBeastHazards(BossPattern move) => move is BossPattern.Leap or BossPattern.Charge or
            BossPattern.Thorns or BossPattern.QuillRain or BossPattern.TrappingRoots;

        private bool BeastHazardLive(HeathHazard hazard, int now) =>
            now < hazard.ImpactTick + CombatRules.Ticks(Heath.HazardAttack(hazard.Kind).Timing.Active, Runner.DeltaTime);

        private bool HasLiveBeastHazards()
        {
            for (int i = 0; i < BeastHazardCount; i++)
                if (BeastHazardLive(BeastHazards[i], Runner.Tick.Raw)) return true;
            return false;
        }

        private bool AddBeastHazard(HeathHazardKind kind, Vector3 position, int impact, int launch = 0)
        {
            if (BeastHazardCount >= BeastHazards.Length || !BeastFloor(position, out var grounded)) return false;
            float radius = Heath.HazardAttack(kind).Range;
            for (int i = 0; i < BeastHazardCount; i++)
                if ((BeastHazards[i].Center - grounded).sqrMagnitude < radius * radius * 2.56f) return false;
            if (BeastHazardCount == 0) terrainHitbox.BeginStrike();
            BeastHazards.Set(BeastHazardCount++, new HeathHazard
            {
                Kind = kind, Center = grounded, ImpactTick = impact,
                Launch = MotionOrigin + Vector3.up * 1.65f, LaunchTick = launch
            });
            return true;
        }

        private bool BeastFloor(Vector3 position, out Vector3 grounded)
        {
            var physics = Runner.GetPhysicsScene();
            grounded = default;
            Vector3 baseline = new Vector3(position.x, SpawnPosition.y, position.z);
            int count = physics.Raycast(baseline + Vector3.up * 2.5f, Vector3.down, motionHits, 3.25f, 5, QueryTriggerInteraction.Ignore);
            if (count == motionHits.Length) return false;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = motionHits[i];
                if (hit.distance >= nearest || hit.collider.GetComponentInParent<Combatant>() != null) continue;
                nearest = hit.distance;
                grounded = hit.point;
            }
            return Mathf.Abs(grounded.y - SpawnPosition.y) < .3f && nearest < float.PositiveInfinity &&
                physics.OverlapSphere(grounded + Vector3.up * .55f, .28f, heathFloorOverlaps, 1, QueryTriggerInteraction.Ignore) == 0;
        }

        private void ResolveBeastHazards()
        {
            int now = Runner.Tick.Raw;
            int remaining = 0;
            for (int i = 0; i < BeastHazardCount; i++)
            {
                HeathHazard hazard = BeastHazards[i];
                var attack = Heath.HazardAttack(hazard.Kind);
                if (now >= hazard.ImpactTick + CombatRules.Ticks(attack.Timing.Active + attack.Timing.Recovery, Runner.DeltaTime)) continue;
                BeastHazards.Set(remaining++, hazard);
                var volume = new ElementalVolume
                {
                    Origin = hazard.Center, Destination = hazard.Center, Rotation = Quaternion.identity,
                    Shape = ElementalShape.Disc, Size = new Vector2(attack.Range * 2, 0), StartTick = hazard.ImpactTick,
                    EndTick = hazard.ImpactTick + CombatRules.Ticks(attack.Timing.Active, Runner.DeltaTime)
                };
                volume.Resolve(terrainHitbox, attack, now, hazard.Kind == HeathHazardKind.Roots ?
                    applyBeastRoots ??= ApplyBeastRoots : null);
            }
            BeastHazardCount = remaining;
        }

        private void ApplyBeastRoots(HunterController hunter) => hunter.ApplyMovementSlow(Heath.RootMoveMultiplier, Heath.RootDuration);
        private void ClearBeastSlow()
        {
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter))
                    hunter.ClearMovementSlow();
        }
        private void ClearBeastHazards()
        {
            BeastHazardCount = 0;
            terrainHitbox.BeginStrike();
        }

        private int OpenBeastSummonSlots()
        {
            if (Heath.SummonPrefab == null) return 0;
            int free = 0;
            for (int i = 0; i < Mathf.Clamp(Heath.MaxSummons, 2, BeastSummons.Length); i++)
                if (!Runner.TryFindObject(BeastSummons[i], out var summon) || !summon.IsValid) free++;
            return free;
        }

        private void SpawnBeastSummons()
        {
            if (OpenBeastSummonSlots() < 2) return;
            Vector3 left = SummonPoint(-1), right = SummonPoint(1);
            if (float.IsNaN(left.x) || float.IsNaN(right.x)) return;
            int leftIndex = -1;
            for (int i = 0; i < Mathf.Clamp(Heath.MaxSummons, 2, BeastSummons.Length); i++)
            {
                if (Runner.TryFindObject(BeastSummons[i], out var existing) && existing.IsValid) continue;
                int ordinal = leftIndex < 0 ? 0 : 1;
                Runner.TrySpawn(Heath.SummonPrefab, out var obj, ordinal == 0 ? left : right, transform.rotation,
                    onBeforeSpawned: (runner, summon) => summon.GetComponent<EncounterSummon>().Initialize(
                        runner, Object, ordinal, Heath.SummonLifetime, Heath.SummonFirstAttackDelay + ordinal * .45f));
                if (obj == null)
                {
                    if (leftIndex >= 0 && Runner.TryFindObject(BeastSummons[leftIndex], out var first))
                    {
                        Runner.Despawn(first);
                        BeastSummons.Set(leftIndex, default);
                    }
                    return;
                }
                BeastSummons.Set(i, obj.Id);
                if (leftIndex >= 0) return;
                leftIndex = i;
            }
        }

        private bool CanCallPack() => OpenBeastSummonSlots() >= 2 &&
            !float.IsNaN(SummonPoint(-1).x) && !float.IsNaN(SummonPoint(1).x);

        private Vector3 SummonPoint(int side)
        {
            for (int i = 0; i < 3; i++)
                if (BeastFloor(transform.position + transform.right * (side * 2.1f) + transform.forward * (i - 1) * 1.25f, out var point))
                    return point;
            return new Vector3(float.NaN, 0, 0);
        }

        private void ClearBeastSummons()
        {
            for (int i = 0; i < BeastSummons.Length; i++)
            {
                if (Runner.TryFindObject(BeastSummons[i], out var obj) && obj.IsValid) Runner.Despawn(obj);
                BeastSummons.Set(i, default);
                BeastSummonExits.Set(i, default);
            }
        }

        internal void RecordBeastSummonExit(NetworkId id, Vector3 position, bool killed) =>
            RecordSummonExit(BeastSummons, id, position, killed);

        internal EncounterSummon BeastVisualSummon(int index) =>
            Runner.TryFindObject(BeastSummons[index], out var obj) && obj.IsValid ? obj.GetComponent<EncounterSummon>() : null;

        private void RecordSummonExit(NetworkArray<NetworkId> summons, NetworkId id, Vector3 position, bool killed)
        {
            if (!HasStateAuthority || !EncounterEnabled || AttemptFinished) return;
            for (int i = 0; i < summons.Length; i++)
            {
                if (summons[i] != id) continue;
                // Keep the presentation event on the boss after the summon leaves Fusion.
                BeastSummonExits.Set(i, new HeathSummonExit { Position = position, Tick = Runner.Tick.Raw, Killed = killed });
                return;
            }
        }

        private void ResolveBeastSummons()
        {
            for (int i = 0; i < BeastSummons.Length; i++)
                if (Runner.TryFindObject(BeastSummons[i], out var obj) && obj.IsValid && obj.TryGetComponent<EncounterSummon>(out var summon))
                    summon.ResolveEncounterTick();
        }
    }
}

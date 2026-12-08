using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossController
    {
        [Networked, Capacity(SovereignCombat.SwordCapacity)] internal NetworkArray<RuinSword> RuinSwords => default;
        [Networked] internal int RuinSwordWarning { get; private set; }

        private void QueueRuinArsenal(int impact)
        {
            var arena = BeastArena();
            if (arena == null || !LivingTarget()) return;
            var physics = Runner.GetPhysicsScene();
            var config = Sovereign;
            int count = new System.Random(RuinSeed(impact, 491)).Next(20, SovereignCombat.SwordCapacity + 1);
            System.Span<PlayerRef> hunters = stackalloc PlayerRef[4];
            int targets = 0;
            hunters[targets++] = Target.InputAuthority;
            foreach (var player in Runner.ActivePlayers)
                if (targets < hunters.Length && player != Target.InputAuthority &&
                    Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter) && hunter.IsStanding)
                    hunters[targets++] = player;

            RuinSwordWarning = StartedTick;
            for (int i = 0; i < count; i++)
            {
                var offset = MotionRotation * SovereignCombat.SwordOffset(i, count);
                var side = Vector3.ProjectOnPlane(offset, Vector3.up);
                var outward = side.normalized;
                float reach = CryptGroundReach(physics, arena, MotionOrigin, outward, side.magnitude, SpawnPosition.y);
                var point = MotionOrigin + outward * Mathf.Max(.65f, reach);
                RuinSwords.Set(i, new RuinSword
                {
                    Position = point + Vector3.up * offset.y, Direction = outward,
                    Target = hunters[i % targets], LaunchTick = impact + RuinTicks(i * config.SwordInterval)
                });
            }
        }

        private void ResolveRuinArsenal(int tick)
        {
            if (RuinSwordWarning == 0) return;
            bool remains = false;
            var physics = Runner.GetPhysicsScene();
            var arena = BeastArena();
            int flight = RuinTicks(Sovereign.SwordFlight);
            int age = tick - RuinSwordWarning;
            int windup = RuinTicks(TimingFor(BossPattern.RuinArsenal).Windup);
            float spread = SovereignCombat.SwordSpreadProgress(age, windup);
            float stride = SovereignCombat.SwordSpreadDistance * (SovereignCombat.SwordSpreadProgress(age + 1, windup) - spread);
            for (int i = 0; i < RuinSwords.Length; i++)
            {
                var sword = RuinSwords[i];
                if (sword.LaunchTick == 0) continue;
                int elapsed = tick - sword.LaunchTick;
                if (elapsed < 0)
                {
                    if (stride > 0)
                    {
                        var next = sword.Position + sword.Direction * stride;
                        if (RuinSwordStepIsClear(physics, arena, sword.Position, next, out _))
                        {
                            sword.Position = next;
                            RuinSwords.Set(i, sword);
                        }
                    }
                    else if (spread >= 1)
                    {
                        var aim = RuinSwordAim(sword).normalized;
                        if (aim != Vector3.zero && aim != sword.Direction)
                        {
                            sword.Direction = Vector3.RotateTowards(sword.Direction, aim, 630 * Mathf.Deg2Rad * Runner.DeltaTime, 0);
                            RuinSwords.Set(i, sword);
                        }
                    }
                    remains = true;
                    continue;
                }
                bool alive = elapsed < flight && AdvanceRuinSword(ref sword, physics, arena, elapsed, i);
                RuinSwords.Set(i, alive ? sword : default);
                remains |= alive;
            }
            if (!remains) RuinSwordWarning = 0;
        }

        private bool AdvanceRuinSword(ref RuinSword sword, PhysicsScene physics, ExpeditionScene arena, int elapsed, int index)
        {
            float delta = Runner.DeltaTime;
            var from = sword.Position;
            sword.Direction = SovereignCombat.SteerSword(sword.Direction, RuinSwordAim(sword), elapsed * delta,
                index + sword.LaunchTick % 31, delta);
            float stride = Sovereign.SwordSpeed * delta;
            var next = from + sword.Direction * stride;
            if (!RuinSwordStepIsClear(physics, arena, from, next, out var floor)) return false;
            next.y = Mathf.MoveTowards(from.y, floor.y + .99f, delta * 9);
            sword.Position = next;
            if (next.y > floor.y + 1.8f) return true;

            terrainHitbox.transform.SetPositionAndRotation(
                new Vector3((from.x + next.x) * .5f, floor.y, (from.z + next.z) * .5f), Quaternion.LookRotation(sword.Direction));
            terrainHitbox.BeginStrike();
            terrainHitbox.ResolveBox(Sovereign.Arsenal, new Vector2(Sovereign.Arsenal.Range, .44f + stride));
            return !terrainHitbox.HasContact;
        }

        private Vector3 RuinSwordAim(RuinSword sword) =>
            Runner.TryGetPlayerObject(sword.Target, out var obj) && obj.TryGetComponent<HunterController>(out var hunter) && hunter.IsStanding
                ? Vector3.ProjectOnPlane(obj.transform.position - sword.Position, Vector3.up) : Vector3.zero;

        private bool RuinSwordStepIsClear(PhysicsScene physics, ExpeditionScene arena, Vector3 from, Vector3 to, out Vector3 floor)
        {
            floor = default;
            var probe = new Vector3(to.x, SpawnPosition.y, to.z);
            if (arena == null || !arena.IsInsideArena(probe) || !TryArenaGround(physics, probe, SpawnPosition.y, out floor)) return false;
            terrainHitbox.transform.position = new Vector3(from.x, floor.y, from.z);
            return !terrainHitbox.AreaHasCover(physics, floor + Vector3.up);
        }
    }
}

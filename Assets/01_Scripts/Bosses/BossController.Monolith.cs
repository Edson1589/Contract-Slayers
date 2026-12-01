using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class BossController
    {
        [SerializeField] private BoxCollider monolithCore;
        [Networked] public TickTimer CoreExposure { get; private set; }
        [Networked] private TemporaryArmor MonolithArmor { get; set; }
        [Networked] public int MonolithHazardCount { get; private set; }
        [Networked, Capacity(MonolithCombat.HazardCapacity)] public NetworkArray<MonolithHazard> MonolithHazards => default;
        [Networked, Capacity(MonolithCombat.PillarCapacity)] private NetworkArray<NetworkId> MonolithPillars => default;
        [Networked, Capacity(MonolithCombat.SummonCapacity)] private NetworkArray<NetworkId> MonolithSummons => default;
        [Networked] public Vector3 MonolithBeamEnd { get; private set; }

        private readonly Collider[] monolithOverlaps = new Collider[24];
        public bool IsMonolith => definition.IsMonolith;
        public bool StoneArmored => IsMonolith && MonolithArmor.Active(Runner);
        public float StoneArmorIntegrity => MonolithArmor.Integrity;
        internal int StoneArmorEndTick => MonolithArmor.Expiry.TargetTick.GetValueOrDefault();
        public int StoneArmorBrokenTick => MonolithArmor.BreakTick;
        public Vector3 StoneArmorBreakPosition => MonolithArmor.BreakPoint;
        internal override BoxCollider ActiveWeakPoint => (IsMonolith || IsSovereign) && CoreExposed ? monolithCore : null;
        public Vector3 MonolithCoreCenter => monolithCore.transform.TransformPoint(monolithCore.center);
        internal bool MonolithCoreVisuallyExposed => VisualState == BossState.Recovery && CoreExposure.TargetTick is int end &&
            VisualElapsedTicks < end - StartedTick;
        private MonolithCombat Monolith => definition.Monolith;
        public Vector3 MonolithChest => MotionOrigin + MotionRotation * new Vector3(0, 2.55f, 1.24f);
        public float MonolithWaveArc => Pattern == BossPattern.SectorStomp ? Monolith.SectorArc : 360;

        public AttackDefinition MonolithHazardAttack(MonolithHazardKind kind) => kind switch
        {
            MonolithHazardKind.Impact => Monolith.Throw,
            MonolithHazardKind.Pillar => Monolith.Columns,
            MonolithHazardKind.Fracture => Monolith.Fracture,
            _ => Monolith.GraniteRock
        };

        private void PrepareMonolithStrike()
        {
            ClearMonolithHazards();
            int impact = Runner.Tick.Raw + CombatRules.Ticks(Attack.Timing.Windup, Runner.DeltaTime);
            switch (ActionPattern)
            {
                case BossPattern.MonolithThrow:
                    if (BeastFloor(Target.transform.position, out var destination))
                        AddMonolithHazard(MonolithHazardKind.Impact, destination, Quaternion.identity, Monolith.Throw.Range * 2, 0, impact);
                    break;
                case BossPattern.MonolithColumns:
                    PrepareMonolithColumns(impact);
                    break;
                case BossPattern.EarthFracture:
                    for (int i = 0; i < (Phase == 2 ? 4 : 3); i++)
                    {
                        var facing = MotionRotation * Quaternion.Euler(0, 40 + i * 360f / (Phase == 2 ? 4 : 3), 0);
                        Vector3 forward = facing * Vector3.forward;
                        float length = Monolith.Fracture.Range;
                        while (length > 3 && !BeastFloor(MotionOrigin + forward * length, out _)) length -= 1;
                        if (length <= 3) continue;
                        Vector3 center = MotionOrigin + forward * (length * .5f + .55f);
                        AddMonolithHazard(MonolithHazardKind.Fracture, center, facing, Monolith.FractureWidth, length - 1.1f, impact);
                    }
                    break;
                case BossPattern.Punch when Pattern == BossPattern.GraniteLine:
                    int first = impact + CombatRules.Ticks(Monolith.GraniteRock.Timing.Windup, Runner.DeltaTime);
                    for (int i = 0; i < Mathf.Clamp(Monolith.GraniteCount, 2, 4); i++)
                    {
                        Vector3 point = MotionOrigin + MotionRotation * Vector3.forward * (2.55f + i * Monolith.GraniteSpacing);
                        if (!BeastFloor(point, out var ground)) break;
                        AddMonolithHazard(MonolithHazardKind.Granite, ground, MotionRotation, Monolith.GraniteRock.Range * 2, 0,
                            first + CombatRules.Ticks(i * Monolith.GraniteInterval, Runner.DeltaTime));
                    }
                    break;
            }
        }

        private void AddMonolithHazard(MonolithHazardKind kind, Vector3 center, Quaternion rotation, float width, float length, int impact)
        {
            if (MonolithHazardCount >= MonolithHazards.Length) return;
            MonolithHazards.Set(MonolithHazardCount++, new MonolithHazard
            {
                Kind = kind,
                Volume = new ElementalVolume
                {
                    Origin = center, Destination = center, Rotation = rotation, Size = new Vector2(width, length),
                    Shape = length > 0 ? ElementalShape.Box : ElementalShape.Disc, StartTick = impact,
                    EndTick = impact + CombatRules.Ticks(MonolithHazardAttack(kind).Timing.Active, Runner.DeltaTime)
                }
            });
        }

        private void PrepareMonolithColumns(int impact)
        {
            Vector3 center = Target.transform.position;
            int limit = Mathf.Min(FreePillarSlots(), ParticipantCount >= 3 ? 4 : 2);
            for (int i = 0; i < 10 && MonolithHazardCount < limit; i++)
            {
                if (!CanPlacePillar(ColumnCandidate(center, MotionRotation, i), out var ground)) continue;
                bool overlaps = false;
                for (int j = 0; j < MonolithHazardCount; j++)
                    if ((MonolithHazards[j].Volume.Origin - ground).sqrMagnitude < Monolith.PillarSpacing * Monolith.PillarSpacing) overlaps = true;
                if (!overlaps) AddMonolithHazard(MonolithHazardKind.Pillar, ground, MotionRotation, Monolith.Columns.Range * 2, 0, impact);
            }
        }

        private bool CanPlaceColumns()
        {
            for (int i = 0; i < 10; i++)
                if (CanPlacePillar(ColumnCandidate(Target.transform.position, transform.rotation, i), out _)) return true;
            return false;
        }

        private static Vector3 ColumnCandidate(Vector3 center, Quaternion facing, int index) => index == 0 ? center :
            center + facing * Quaternion.Euler(0, (index - 1) * 45, 0) * Vector3.forward * (index == 9 ? 3 : 5.3f);

        private bool CanPlacePillar(Vector3 point, out Vector3 ground)
        {
            if (!BeastFloor(point, out ground) || (ground - transform.position).sqrMagnitude < 16) return false;
            // Sample clearance above the floor, including non-convex arena meshes.
            var clearance = new Vector3(Monolith.PillarClearance, 1.68f, Monolith.PillarClearance);
            int count = Runner.GetPhysicsScene().OverlapBox(ground + Vector3.up * 1.92f, clearance, monolithOverlaps,
                Quaternion.identity, MonolithCombat.SolidLayers, QueryTriggerInteraction.Ignore);
            if (count == monolithOverlaps.Length) return false;
            for (int i = 0; i < count; i++)
                if (monolithOverlaps[i].GetComponentInParent<Combatant>() == null) return false;
            for (int i = 0; i < MonolithPillars.Length; i++)
                if (TryPillar(i, out var pillar) && pillar.ProvidesCover &&
                    (pillar.transform.position - ground).sqrMagnitude < Monolith.PillarSpacing * Monolith.PillarSpacing) return false;
            return true;
        }

        internal bool TryPillar(int index, out EncounterObstacle pillar)
        {
            pillar = null;
            return Runner.TryFindObject(MonolithPillars[index], out var obj) && obj.IsValid && obj.TryGetComponent(out pillar);
        }

        private int FreePillarSlots()
        {
            if (Monolith.Pillars == null || Monolith.Pillars.Length == 0) return 0;
            int count = 0;
            for (int i = 0; i < Mathf.Clamp(Monolith.MaxPillars, 1, MonolithPillars.Length); i++)
                if (!TryPillar(i, out _)) count++;
            return count;
        }

        private void SpawnMonolithPillar(Vector3 point)
        {
            if (!CanPlacePillar(point, out var ground)) return;
            int count = Runner.GetPhysicsScene().OverlapCapsule(ground + Vector3.up * 1.05f, ground + Vector3.up * 2.65f,
                1.05f, monolithOverlaps, MonolithCombat.SolidLayers, QueryTriggerInteraction.Ignore);
            if (count == monolithOverlaps.Length) return;
            for (int i = 0; i < count; i++)
                if (monolithOverlaps[i].GetComponentInParent<Combatant>() != null) return;
            for (int i = 0; i < Mathf.Clamp(Monolith.MaxPillars, 1, MonolithPillars.Length); i++)
            {
                if (TryPillar(i, out _)) continue;
                var prefab = Monolith.Pillars[(SequenceNumber + i) % Monolith.Pillars.Length];
                Runner.TrySpawn(prefab, out var obj, ground, Quaternion.Euler(0, (SequenceNumber * 47 + i * 71) % 360, 0),
                    onBeforeSpawned: (runner, spawned) => spawned.GetComponent<EncounterObstacle>().Initialize(runner, Object, Monolith.PillarLifetime));
                if (obj != null) MonolithPillars.Set(i, obj.Id);
                return;
            }
        }

        private void BreakMonolithPillars()
        {
            for (int i = 0; i < MonolithPillars.Length; i++)
                if (TryPillar(i, out var pillar) && pillar.ProvidesCover)
                {
                    var offset = pillar.transform.position - MotionOrigin;
                    if (offset.sqrMagnitude <= Mathf.Pow(Attack.Range + .55f, 2) &&
                        MonolithCombat.InSector(MotionRotation * Vector3.forward, offset, Attack.Arc))
                        pillar.Break(Monolith.DebrisLifetime);
                }
        }

        private void ResolveMonolithHazards()
        {
            int tick = Runner.Tick.Raw;
            for (int i = 0; i < MonolithHazardCount; i++)
            {
                var hazard = MonolithHazards[i];
                hazard.Volume.Resolve(terrainHitbox, MonolithHazardAttack(hazard.Kind), tick);
                if (hazard.Kind == MonolithHazardKind.Pillar && hazard.Volume.StartTick == tick &&
                    Monolith.Pillars != null && Monolith.Pillars.Length > 0) SpawnMonolithPillar(hazard.Volume.Origin);
            }
        }

        private bool ResolveMonolithAttack()
        {
            bool first = ElapsedTicks == CombatRules.Ticks(Attack.Timing.Windup, Runner.DeltaTime);
            switch (ActionPattern)
            {
                case BossPattern.CoreBeam: ResolveMonolithBeam(); return true;
                case BossPattern.MonolithThrow:
                case BossPattern.MonolithColumns:
                case BossPattern.EarthFracture: return true;
                case BossPattern.LivingFragments:
                    if (first) SpawnMonolithFragments();
                    return true;
                case BossPattern.StoneArmor:
                    if (first)
                    {
                        var armor = MonolithArmor;
                        armor.Raise(Runner, Monolith.ArmorResistance, Monolith.ArmorDuration);
                        MonolithArmor = armor;
                    }
                    return true;
                case BossPattern.Sweep:
                    if (first) BreakMonolithPillars();
                    return false;
                default: return false;
            }
        }

        private void ResolveMonolithBeam()
        {
            int start = CombatRules.Ticks(Attack.Timing.Windup, Runner.DeltaTime);
            int active = CombatRules.Ticks(Attack.Timing.Active, Runner.DeltaTime);
            float t = Mathf.Clamp01((float)(ElapsedTicks - start) / Mathf.Max(1, active - 1));
            Vector3 chest = MonolithChest;
            Vector3 forward = MotionRotation * Quaternion.Euler(0, Mathf.Lerp(-Monolith.BeamHalfArc, Monolith.BeamHalfArc, t), 0) * Vector3.forward;
            var direction = (forward - Vector3.up * .085f).normalized;
            float length = Monolith.Beam.Range;
            int count = Runner.GetPhysicsScene().Raycast(chest, direction, motionHits, length, MonolithCombat.SolidLayers, QueryTriggerInteraction.Ignore);
            if (count == motionHits.Length) length = 0;
            else for (int i = 0; i < count; i++)
                if (motionHits[i].collider.GetComponentInParent<Combatant>() == null) length = Mathf.Min(length, motionHits[i].distance);
            MonolithBeamEnd = chest + direction * length;
            if (length < .1f) return;
            float horizontal = Vector3.ProjectOnPlane(MonolithBeamEnd - chest, Vector3.up).magnitude;
            Vector3 center = chest + forward * (horizontal * .5f);
            center.y = MotionOrigin.y;
            ashHitbox.transform.SetPositionAndRotation(center, Quaternion.LookRotation(forward));
            ashHitbox.ResolveBeam(Attack, chest, new Vector2(2 * Monolith.BeamHalfWidth, horizontal));
        }

        private int FreeFragmentSlots()
        {
            int count = 0;
            for (int i = 0; i < Mathf.Clamp(Monolith.MaxFragments, 1, MonolithSummons.Length); i++)
                if (!Runner.TryFindObject(MonolithSummons[i], out var obj) || !obj.IsValid) count++;
            return count;
        }

        private void SpawnMonolithFragments()
        {
            if (Monolith.FragmentPrefab == null) return;
            int limit = Mathf.Min(FreeFragmentSlots(), ParticipantCount >= 3 ? 3 : 2);
            int spawned = 0;
            int slot = 0;
            for (int i = 0; i < 8 && spawned < limit; i++)
            {
                Vector3 direction = MotionRotation * Quaternion.Euler(0, 60 + i * 45, 0) * Vector3.forward;
                if (!BeastFloor(MotionOrigin + direction * 8.3f, out var point) &&
                    !BeastFloor(MotionOrigin + direction * 6.1f, out point)) continue;
                while (slot < MonolithSummons.Length && Runner.TryFindObject(MonolithSummons[slot], out var existing) && existing.IsValid) slot++;
                if (slot >= MonolithSummons.Length) return;
                int ordinal = slot;
                Runner.TrySpawn(Monolith.FragmentPrefab, out var obj, point, Quaternion.LookRotation(-direction),
                    onBeforeSpawned: (runner, summon) => summon.GetComponent<EncounterSummon>().Initialize(
                        runner, Object, ordinal, Monolith.FragmentLifetime, .7f));
                if (obj == null) return;
                MonolithSummons.Set(slot++, obj.Id);
                spawned++;
            }
        }

        internal bool TryMonolithFragment(int index, out EncounterSummon fragment)
        {
            fragment = null;
            return Runner.TryFindObject(MonolithSummons[index], out var obj) && obj.IsValid && obj.TryGetComponent(out fragment);
        }

        // Each boss uses these existing snapshot slots for its own summons.
        internal HeathSummonExit MonolithFragmentExit(int index) => BeastSummonExits[index];

        internal void RecordMonolithFragmentExit(NetworkId id, Vector3 position, bool disintegrates) =>
            RecordSummonExit(MonolithSummons, id, position, disintegrates);

        internal void ApplyMonolithFragment(NetworkId id, Vector3 position)
        {
            if (!HasStateAuthority || !IsMonolith || !EncounterEnabled || AttemptFinished || State == BossState.PhaseTransition) return;
            float previousHealth = Health;
            Health = Monolith.HealthAfterFragment(Health, MaxHealth);
            RecordMonolithFragmentExit(id, position, Health <= previousHealth);
        }

        private void AbradeMonolithArmor(HitResolution hit, HunterController hunter, MeleeHitbox source)
        {
            if (!StoneArmored || hit.Damage <= 0) return;
            float wear = hit.PostureContribution +
                (hunter != null && hunter.IsHeavySword(source) ? Monolith.HeavyArmorBonus : 0);
            var armor = MonolithArmor;
            armor.Wear(wear, Runner.Tick.Raw, transform.position);
            MonolithArmor = armor;
        }

        private void ExpireMonolithArmor()
        {
            var armor = MonolithArmor;
            if (armor.Expire(Runner)) MonolithArmor = armor;
        }

        private void ClearMonolithHazards()
        {
            MonolithHazardCount = 0;
            MonolithBeamEnd = transform.position;
            CoreExposure = TickTimer.None;
            if (monolithCore != null) monolithCore.enabled = false;
            terrainHitbox.BeginStrike();
        }

        private void ClearMonolithEncounter()
        {
            MonolithArmor = default;
            CoreExposure = TickTimer.None;
            for (int i = 0; i < MonolithPillars.Length; i++)
            {
                if (Runner.TryFindObject(MonolithPillars[i], out var obj) && obj.IsValid) Runner.Despawn(obj);
                MonolithPillars.Set(i, default);
            }
            for (int i = 0; i < MonolithSummons.Length; i++)
            {
                if (Runner.TryFindObject(MonolithSummons[i], out var obj) && obj.IsValid) Runner.Despawn(obj);
                MonolithSummons.Set(i, default);
                BeastSummonExits.Set(i, default);
            }
        }
    }
}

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
        [Networked, Capacity(MonolithCombat.MoveCount)] private NetworkArray<TickTimer> MonolithCooldowns => default;
        [Networked, Capacity(MonolithCombat.PillarCapacity)] private NetworkArray<NetworkId> MonolithPillars => default;
        [Networked, Capacity(MonolithCombat.SummonCapacity)] private NetworkArray<NetworkId> MonolithSummons => default;
        [Networked] private BossPattern LastMonolithMove { get; set; }
        [Networked] private BossPattern PreviousMonolithMove { get; set; }
        [Networked] public Vector3 MonolithBeamEnd { get; private set; }

        private readonly float[] monolithWeights = new float[MonolithCombat.MoveCount];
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
        public float MonolithWaveArc => Pattern is BossPattern.SectorStomp or BossPattern.StompFracture ? Monolith.SectorArc : 360;

        public AttackDefinition MonolithHazardAttack(MonolithHazardKind kind) => kind switch
        {
            MonolithHazardKind.Impact => Monolith.Throw,
            MonolithHazardKind.Pillar => Monolith.Columns,
            MonolithHazardKind.Fracture => Monolith.Fracture,
            _ => Monolith.GraniteRock
        };

        private void ApproachMonolith(Vector3 offset, float distance)
        {
            if (Vector3.Angle(transform.forward, offset) <= 8 && ChooseMonolithMove(distance, out var pattern))
            {
                BeginSequence(pattern);
                return;
            }
            if (distance < definition.PreferredDistance) { State = BossState.Idle; return; }
            Vector3 origin = transform.position;
            Vector3 forward = offset.normalized;
            float stride = Mathf.Min(definition.MoveSpeed * Runner.DeltaTime, distance - definition.PreferredDistance);
            Vector3 direction = forward;
            if ((ClipBossDestination(origin + forward * 1.8f) - origin).sqrMagnitude < 1.2f)
            {
                Vector3 left = Quaternion.Euler(0, -62, 0) * forward;
                Vector3 right = Quaternion.Euler(0, 62, 0) * forward;
                direction = (ClipBossDestination(origin + left * 2) - origin).sqrMagnitude >=
                    (ClipBossDestination(origin + right * 2) - origin).sqrMagnitude ? left : right;
            }
            State = BossState.Approach;
            transform.position = ClipBossDestination(origin + direction * stride);
        }

        private bool ChooseMonolithMove(float distance, out BossPattern pattern)
        {
            pattern = default;
            float total = 0;
            int count = Mathf.Min(Monolith.Moves.Length, MonolithCooldowns.Length);
            int cover = 0, nearby = 0;
            for (int i = 0; i < MonolithPillars.Length; i++)
                if (TryPillar(i, out var pillar) && pillar.ProvidesCover &&
                    (pillar.transform.position - transform.position).sqrMagnitude < definition.Sweep.Range * definition.Sweep.Range) cover++;
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var hunter) &&
                    hunter.IsStanding && (obj.transform.position - transform.position).sqrMagnitude < 49) nearby++;

            for (int i = 0; i < count; i++)
            {
                var move = Monolith.Moves[i];
                float weight = MonolithCooldowns[i].ExpiredOrNotRunning(Runner) && move.Pattern != LastMonolithMove ?
                    move.Weight * (move.Pattern == PreviousMonolithMove ? .25f : 1) : 0;
                if (weight > 0)
                    weight *= move.Pattern switch
                    {
                        BossPattern.Punch => distance <= definition.Punch.Range + .25f ? 1 : 0,
                        BossPattern.Sweep => distance <= definition.Sweep.Range || cover > 0 ? 1 + cover * 1.2f : 0,
                        BossPattern.Stomp => distance <= definition.Stomp.Range * .78f ? (nearby > 1 ? 1.3f : 1) : 0,
                        BossPattern.DoubleSlam => distance <= 5.4f ? 1 : 0,
                        BossPattern.GraniteLine => distance <= 8.2f ? 1 : 0,
                        BossPattern.SectorStomp => distance is > 2.5f and <= 10.5f ? 1 : 0,
                        BossPattern.MonolithThrow => distance >= Monolith.ThrowMinDistance && distance <= Monolith.ThrowMaxDistance &&
                            BeastFloor(Target.transform.position, out _) ? 1 : 0,
                        BossPattern.MonolithColumns => distance <= 15 && FreePillarSlots() > 0 ? (Phase == 2 ? Monolith.PhaseTwoColumnWeight : 1) : 0,
                        BossPattern.CoreBeam => Phase == 2 && distance >= Monolith.BeamMinDistance && distance <= Monolith.Beam.Range ?
                            (cover > 0 ? 1.3f : .8f) : 0,
                        BossPattern.LivingFragments => Phase == 2 && Posture >= MaxPosture * Monolith.FragmentCastThreshold &&
                            Monolith.FragmentPrefab != null && FreeFragmentSlots() > 0 ? 1 : 0,
                        BossPattern.EarthFracture => distance <= Monolith.Fracture.Range ? (Phase == 2 ? 1.4f : 1) : 0,
                        BossPattern.StoneArmor => !StoneArmored && distance <= 9 && Posture < MaxPosture * .72f ? 1 : 0,
                        _ => 0
                    };
                monolithWeights[i] = weight;
                total += weight;
            }

            if (total <= 0) return false;
            float roll = MonolithCombat.Roll(Runner.Tick.Raw, SequenceNumber, Attempt) * total;
            for (int i = 0; i < count; i++)
            {
                if (monolithWeights[i] <= 0) continue;
                roll -= monolithWeights[i];
                if (roll > 0) continue;
                var move = Monolith.Moves[i];
                float cooldown = move.Pattern == BossPattern.MonolithColumns && Phase == 2 ?
                    move.Cooldown * Monolith.PhaseTwoColumnCooldownMultiplier : move.Cooldown;
                MonolithCooldowns.Set(i, TickTimer.CreateFromSeconds(Runner, cooldown));
                PreviousMonolithMove = LastMonolithMove;
                LastMonolithMove = move.Pattern;
                pattern = move.Pattern;
                float branch = MonolithCombat.Roll(Runner.Tick.Raw + 193, SequenceNumber, Attempt);
                if (Phase == 2 && move.Pattern == BossPattern.SectorStomp && distance <= Monolith.Fracture.Range &&
                    branch < Monolith.PhaseTwoStompFractureChance && CommitMonolithLink(BossPattern.EarthFracture))
                    pattern = BossPattern.StompFracture;
                if (Phase == 2 && move.Pattern == BossPattern.GraniteLine && distance <= definition.Sweep.Range &&
                    branch < Monolith.PhaseTwoGraniteSweepChance && CommitMonolithLink(BossPattern.Sweep))
                    pattern = BossPattern.GraniteSweep;
                return true;
            }
            return false;
        }

        private bool CommitMonolithLink(BossPattern followUp)
        {
            if (followUp == PreviousMonolithMove) return false;
            for (int i = 0; i < Mathf.Min(Monolith.Moves.Length, MonolithCooldowns.Length); i++)
            {
                var move = Monolith.Moves[i];
                if (move.Pattern != followUp || move.Weight <= 0 || !MonolithCooldowns[i].ExpiredOrNotRunning(Runner)) continue;
                MonolithCooldowns.Set(i, TickTimer.CreateFromSeconds(Runner, move.Cooldown));
                return true;
            }
            return false;
        }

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
                case BossPattern.Punch when Pattern is BossPattern.GraniteLine or BossPattern.GraniteSweep:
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
            int limit = Mathf.Min(FreePillarSlots(), Phase == 1 ? 2 : ParticipantCount >= 3 ? 4 : 3);
            for (int i = 0; i < 10 && MonolithHazardCount < limit; i++)
            {
                Vector3 offset = i == 0 ? Vector3.zero : MotionRotation * Quaternion.Euler(0, (i - 1) * 45, 0) *
                    Vector3.forward * (i == 9 ? 3 : 5.3f);
                if (!CanPlacePillar(center + offset, out var ground)) continue;
                bool overlaps = false;
                for (int j = 0; j < MonolithHazardCount; j++)
                    if ((MonolithHazards[j].Volume.Origin - ground).sqrMagnitude < Monolith.PillarSpacing * Monolith.PillarSpacing) overlaps = true;
                if (!overlaps) AddMonolithHazard(MonolithHazardKind.Pillar, ground, MotionRotation, Monolith.Columns.Range * 2, 0, impact);
            }
        }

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

        private void ResetMonolithCadence()
        {
            for (int i = 0; i < MonolithCooldowns.Length; i++) MonolithCooldowns.Set(i, TickTimer.None);
            LastMonolithMove = PreviousMonolithMove = default;
        }
    }
}

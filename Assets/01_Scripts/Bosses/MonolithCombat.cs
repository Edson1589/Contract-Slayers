using System;
using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    [Serializable]
    public sealed class MonolithCombat
    {
        public const int MinColumns = 45, PillarCapacity = 60, MinFragments = 3, SummonCapacity = 5;
        public const int RocksPerVolley = 4, MinThrowVolleys = 4, MaxThrowVolleys = 6, FractureDirections = 10;
        public const int GraniteDirections = 8, MaxGraniteRocks = 10;
        public const int GraniteCapacity = GraniteDirections * MaxGraniteRocks, HazardCapacity = FractureDirections;
        public const int MaxMeleeStrikes = 4;
        public const int BeamDirections = 4;
        public const int SolidLayers = 5;
        public const float ThrowLinkRecovery = .1f, PhaseColumnInterval = .1f;
        internal const float MeleeLinkRecovery = .16f;
        internal const float ColumnVisualTail = .6f;
        internal const float FractureStart = 2f;
        internal const float GraniteStart = 2.55f;
        private static readonly Vector3 ChestOffset = new(0, 2.55f, 1.24f);

        [Header("Timing, damage and defense")]
        public AttackDefinition Throw = Area(27, 3f, .92f, .20f, 1.65f, true);
        public AttackDefinition Columns = Area(22, 1.18f, 1.65f, .18f, 1.65f, true);
        public AttackDefinition Beam = Area(32, 17, .95f, 8.5f, 2.6f, true);
        public AttackDefinition Fragments = Area(0, 0, 1.5f, .13f, 1.15f, false);
        public AttackDefinition Fracture = Area(26, 20, 1.22f, .24f, 1.8f, true);
        public AttackDefinition Armor = Area(0, 0, 1.3f, .12f, 1.25f, false);
        public AttackDefinition GraniteRock = Area(21, .85f, .56f, .16f, .48f, false);
        [Min(1)] public float ThrowMinDistance = 2.25f;
        [Min(1)] public float ThrowMaxDistance = 19;
        [Min(.1f)] public float ThrowFlight = .38f;
        [Min(.1f)] public float ThrowHeight = 3.2f;
        [Range(MinColumns, PillarCapacity)] public int MaxPillars = PillarCapacity;
        [Min(.1f)] public float PillarLifetime = 20;
        [Min(1)] public float PillarSpacing = 3.5f;
        [Min(1)] public float PillarClearance = 2.25f;
        [Min(.1f)] public float DebrisLifetime = 2.2f;
        [Min(.1f)] public float BeamHalfWidth = .66f;
        [Min(0)] public float BeamMinDistance = 2.65f;
        [Range(30, 240)] public float SectorArc = 154;
        [Min(.1f)] public float FractureWidth = 3;
        [Range(2, MaxGraniteRocks)] public int GraniteCount = MaxGraniteRocks;
        [Min(.1f)] public float GraniteSpacing = 1.18f;
        [Min(.1f)] public float GraniteInterval = .12f;
        [Min(.1f)] public float ArmorDuration = 10;
        [Min(1)] public float ArmorResistance = 41;
        [Range(.1f, 1)] public float ArmoredDamageMultiplier = .5f;
        [Min(0)] public float HeavyArmorBonus = 10;
        [Min(1)] public float CoreDamageMultiplier = 1.45f;
        [Min(1)] public float CorePostureMultiplier = 1.55f;
        [Min(.1f)] public float CoreExposureDuration = 2.25f;

        [Header("Returning fragments")]
        public NetworkObject FragmentPrefab;
        [Range(MinFragments, SummonCapacity)] public int MaxFragments = SummonCapacity;
        [Min(.1f)] public float FragmentLifetime = 13;
        [Min(1)] public float FragmentSpawnDistance = 12;
        [Min(1)] public float FragmentMinSpawnDistance = 9.5f;
        [Range(0, .1f)] public float FragmentHealthFraction = .05f;
        [Range(0, 1)] public float FragmentCastThreshold = .24f;

        [Header("Pillar prefab variants")]
        public NetworkObject[] Pillars;

        public static BossPattern Action(BossPattern pattern) => pattern switch
        {
            BossPattern.GraniteLine => BossPattern.Punch,
            BossPattern.SectorStomp => BossPattern.Stomp,
            _ => pattern
        };

        public static int MinimumStrikes(BossPattern pattern) => pattern switch
        {
            BossPattern.Punch or BossPattern.Sweep => 2,
            BossPattern.SectorStomp => 3,
            BossPattern.MonolithThrow => MinThrowVolleys,
            _ => 1
        };

        public static bool Exposes(BossPattern pattern, int step, int count) =>
            step == count - 1 && pattern is BossPattern.DoubleSlam or BossPattern.CoreBeam or BossPattern.EarthFracture;

        public static bool InSector(Vector3 forward, Vector3 offset, float arc) =>
            arc >= 360 || CombatRules.InArc(forward, offset, arc);

        public static int BatchCount(float roll, int min, int max) =>
            Mathf.Min(max, min + (int)(Mathf.Clamp01(roll) * (max - min + 1)));

        public static int ColumnImpactTick(int first, int index, int interval) => first + index * interval;

        public static Quaternion BeamRotation(Quaternion facing, float activeTick, int activeTicks) =>
            facing * Quaternion.AngleAxis(360 * Mathf.Clamp01(activeTick / Mathf.Max(1, activeTicks - 1)), Vector3.up);

        internal static Quaternion BeamFacing(Quaternion rotation, int direction) =>
            rotation * Quaternion.AngleAxis(direction * (360f / BeamDirections), Vector3.up);
        internal static Vector3 BeamOrigin(Vector3 origin, Quaternion rotation) => origin + rotation * ChestOffset;
        internal static Vector3 BeamDirection(Quaternion rotation) => (rotation * Vector3.forward - Vector3.up * .085f).normalized;

        // Overlap successive beam samples at maximum reach, even on a lower tick rate.
        public int BeamSamples(int activeTicks) => Mathf.Max(1, Mathf.CeilToInt(
            (Beam.Range + ChestOffset.z) * 2 * Mathf.PI / (Mathf.Max(1, activeTicks - 1) * 2 * BeamHalfWidth)));

        public float HealthAfterFragment(float health, float maximum) => health <= 0 ? health :
            Mathf.Min(maximum, health + CombatRules.RoundApplied(maximum * Mathf.Clamp(FragmentHealthFraction, 0, .1f)));

        public static Vector3 Flight(Vector3 start, Vector3 target, float height, float progress)
        {
            float t = Mathf.Clamp01(progress);
            return Vector3.Lerp(start, target, t) + Vector3.up * (4 * height * t * (1 - t));
        }

        private static AttackDefinition Area(float damage, float range, float windup, float active, float recovery, bool unblockable) =>
            new()
            {
                Damage = damage, Range = range, Arc = 360, BlockCost = 27, IsArea = true, Unblockable = unblockable,
                Timing = new ActionTiming { Windup = windup, Active = active, Recovery = recovery }
            };
    }

    public enum MonolithHazardKind { Impact, Pillar, Fracture, Granite }

    internal struct MonolithGranitePoint : INetworkStruct
    {
        public Vector3 Center;
        public int Slot;
    }

    public struct MonolithHazard : INetworkStruct
    {
        public ElementalVolume Volume;
        public MonolithHazardKind Kind;
    }
}

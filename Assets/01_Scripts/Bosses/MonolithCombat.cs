using System;
using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    [Serializable]
    public sealed class MonolithCombat
    {
        public const int HazardCapacity = 8, PillarCapacity = 4, SummonCapacity = 3, MoveCount = 12;
        public const int SolidLayers = 5;
        [Serializable]
        public struct Cadence
        {
            public BossPattern Pattern;
            [Min(0)] public float Weight;
            [Min(0)] public float Cooldown;
            public Cadence(BossPattern pattern, float weight, float cooldown)
            { Pattern = pattern; Weight = weight; Cooldown = cooldown; }
        }

        public Cadence[] Moves =
        {
            new(BossPattern.Punch, 5, 3), new(BossPattern.Sweep, 4, 4.5f),
            new(BossPattern.Stomp, 4, 9), new(BossPattern.DoubleSlam, 4, 10),
            new(BossPattern.GraniteLine, 4, 7), new(BossPattern.SectorStomp, 4, 7),
            new(BossPattern.MonolithThrow, 8, 8), new(BossPattern.MonolithColumns, 6, 13),
            new(BossPattern.CoreBeam, 6, 16), new(BossPattern.LivingFragments, 7, 20),
            new(BossPattern.EarthFracture, 5, 10), new(BossPattern.StoneArmor, 3, 23)
        };

        [Header("Timing, damage and defense")]
        public AttackDefinition Throw = Area(27, 2.65f, 2.05f, .20f, 1.65f, true);
        public AttackDefinition Columns = Area(22, 1.18f, 1.65f, .18f, 1.65f, true);
        public AttackDefinition Beam = Area(32, 17, 1.6f, 1.95f, 2.6f, true);
        public AttackDefinition Fragments = Area(0, 0, 1.5f, .13f, 1.15f, false);
        public AttackDefinition Fracture = Area(26, 8, 1.35f, .24f, 1.8f, true);
        public AttackDefinition Armor = Area(0, 0, 1.3f, .12f, 1.25f, false);
        public AttackDefinition GraniteRock = Area(21, .85f, .85f, .16f, .48f, false);
        [Min(.2f)] public float Pause = .45f;
        [Min(1)] public float ThrowMinDistance = 6;
        [Min(1)] public float ThrowMaxDistance = 18;
        [Min(.1f)] public float ThrowFlight = .85f;
        [Min(.1f)] public float ThrowHeight = 3.2f;
        [Range(1, 4)] public int MaxPillars = 4;
        [Min(.1f)] public float PillarLifetime = 20;
        [Min(1)] public float PillarSpacing = 5;
        [Min(1)] public float PillarClearance = 3.15f;
        [Min(.1f)] public float DebrisLifetime = 2.2f;
        [Min(.1f)] public float BeamHalfWidth = .66f;
        [Min(0)] public float BeamMinDistance = 2.65f;
        [Range(0, 90)] public float BeamHalfArc = 53;
        [Range(30, 240)] public float SectorArc = 132;
        [Min(.1f)] public float FractureWidth = 1.2f;
        [Range(2, 4)] public int GraniteCount = 4;
        [Min(.1f)] public float GraniteSpacing = 1.65f;
        [Min(.1f)] public float GraniteInterval = .13f;
        [Min(.1f)] public float ArmorDuration = 8;
        [Min(1)] public float ArmorResistance = 41;
        [Range(.1f, 1)] public float ArmoredDamageMultiplier = .60f;
        [Min(0)] public float HeavyArmorBonus = 10;
        [Min(1)] public float CoreDamageMultiplier = 1.45f;
        [Min(1)] public float CorePostureMultiplier = 1.55f;
        [Min(.1f)] public float CoreExposureDuration = 2.25f;
        [Range(0, 1)] public float PhaseTwoGraniteSweepChance = .55f;
        [Range(0, 1)] public float PhaseTwoStompFractureChance = .65f;
        [Min(1)] public float PhaseTwoColumnWeight = 2;
        [Range(.1f, 1)] public float PhaseTwoColumnCooldownMultiplier = .72f;

        [Header("Returning fragments")]
        public NetworkObject FragmentPrefab;
        [Range(1, 3)] public int MaxFragments = 3;
        [Min(.1f)] public float FragmentLifetime = 10;
        [Range(0, .1f)] public float FragmentHealthFraction = .03f;
        [Range(0, 1)] public float FragmentCastThreshold = .24f;

        [Header("Pillar prefab variants")]
        public NetworkObject[] Pillars;

        public static BossPattern CooldownPattern(BossPattern pattern) => pattern switch
        {
            BossPattern.GraniteSweep => BossPattern.GraniteLine,
            BossPattern.StompFracture => BossPattern.SectorStomp,
            _ => pattern
        };

        public static BossPattern Action(BossPattern pattern, int step) => pattern switch
        {
            BossPattern.GraniteSweep => step == 0 ? BossPattern.Punch : BossPattern.Sweep,
            BossPattern.GraniteLine => BossPattern.Punch,
            BossPattern.SectorStomp => BossPattern.Stomp,
            BossPattern.StompFracture => step == 0 ? BossPattern.Stomp : BossPattern.EarthFracture,
            _ => pattern
        };

        public static bool Exposes(BossPattern pattern, int step, int count) =>
            step == count - 1 && pattern is BossPattern.DoubleSlam or BossPattern.CoreBeam or BossPattern.EarthFracture or BossPattern.StompFracture;

        public static bool InSector(Vector3 forward, Vector3 offset, float arc) =>
            arc >= 360 || CombatRules.InArc(forward, offset, arc);

        public float HealthAfterFragment(float health, float maximum) => health <= 0 ? health :
            Mathf.Min(maximum, health + CombatRules.RoundApplied(maximum * Mathf.Clamp(FragmentHealthFraction, 0, .1f)));

        public static Vector3 Flight(Vector3 start, Vector3 target, float height, float progress)
        {
            float t = Mathf.Clamp01(progress);
            return Vector3.Lerp(start, target, t) + Vector3.up * (4 * height * t * (1 - t));
        }

        internal static float Roll(int tick, int sequence, int attempt)
        {
            uint seed = unchecked((uint)(tick * 73856093 ^ sequence * 19349663 ^ attempt * 83492791));
            seed ^= seed >> 16; seed = unchecked(seed * 0x7feb352d); seed ^= seed >> 15;
            return (seed & 0x00ffffff) / 16777216f;
        }

        private static AttackDefinition Area(float damage, float range, float windup, float active, float recovery, bool unblockable) =>
            new()
            {
                Damage = damage, Range = range, Arc = 360, BlockCost = 27, IsArea = true, Unblockable = unblockable,
                Timing = new ActionTiming { Windup = windup, Active = active, Recovery = recovery }
            };
    }

    public enum MonolithHazardKind { Impact, Pillar, Fracture, Granite }

    public struct MonolithHazard : INetworkStruct
    {
        public ElementalVolume Volume;
        public MonolithHazardKind Kind;
    }
}

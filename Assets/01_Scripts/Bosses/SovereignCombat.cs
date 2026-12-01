using System;
using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public enum RuinHazardKind { None, Sword, Wave, Meteor, Fracture, Vortex, Sector, Bolt, Pillar, Guardian }

    public struct RuinHazard : INetworkStruct
    {
        public RuinHazardKind Kind;
        public ElementalVolume Volume;
        public int WarningTick;
        public int Variant;
    }

    [Serializable]
    public sealed class SovereignMove
    {
        public BossPattern Pattern;
        [Range(1, 3)] public int Phase;
        [Min(0)] public float Weight;
        [Min(0)] public float Cooldown;
        [Min(1)] public float Reach;

        public SovereignMove(BossPattern pattern, int phase, float weight, float cooldown, float reach)
        {
            Pattern = pattern;
            Phase = phase;
            Weight = weight;
            Cooldown = cooldown;
            Reach = reach;
        }
    }

    [Serializable]
    public sealed class SovereignCombat
    {
        public const int HazardCapacity = 8, ObstacleCapacity = 4, MoveCapacity = 16;

        public SovereignMove[] Moves =
        {
            new(BossPattern.Sweep, 1, 5, 1.3f, 4.3f),
            new(BossPattern.FrontalPair, 1, 5, 2, 4.2f),
            new(BossPattern.Stomp, 1, 3, 5, 7),
            new(BossPattern.DoubleSlam, 1, 2, 7, 7),
            new(BossPattern.RuinSweep, 1, 3.5f, 6, 8),
            new(BossPattern.RuinPairMagic, 1, 3, 8, 4.2f),
            new(BossPattern.RuinSectorPulse, 1, 2.4f, 5, 8),
            new(BossPattern.RuinArsenal, 1, 3, 9, 14),
            new(BossPattern.RuinRain, 2, 4, 10, 21),
            new(BossPattern.RuinFracture, 2, 3, 13, 12),
            new(BossPattern.RuinFractureChain, 2, 2, 16, 6.5f),
            new(BossPattern.RuinGuardians, 2, 5, 24, 15),
            new(BossPattern.RuinPillars, 2, 5, 24, 15),
            new(BossPattern.RoyalWaveChain, 2, 4, 10, 4.3f),
            new(BossPattern.RoyalAreaChain, 3, 4, 10, 4.2f),
            new(BossPattern.RuinVortex, 3, 6, 16, 14),
        };

        public SovereignMove Finale = new(BossPattern.RuinFinale, 3, 7, 22, 19);

        public AttackDefinition Arsenal = Spell(15, .95f, 2.25f, 1.25f, 1, false);
        public AttackDefinition Rain = Spell(23, 1.15f, 1.75f, 1.25f, 2.25f);
        public AttackDefinition Fracture = Spell(18, 1.25f, .24f, 1.2f, 1.15f);
        public AttackDefinition Guardians = Spell(0, 1.35f, .25f, 1.35f, 1);
        public AttackDefinition Pillars = Spell(0, 1.35f, .25f, 1.05f, 1);
        public AttackDefinition Vortex = Spell(30, 2.55f, .24f, 3.25f, 4.4f);
        public AttackDefinition KingdomEnd = Spell(34, 1.55f, 2.60f, 4.0f, 13);
        public AttackDefinition Wave = Spell(16, .68f, 1.1f, 1.15f, .95f, false);

        [Range(3, 5)] public int Swords = 4;
        [Min(.16f)] public float SwordInterval = .30f;
        [Min(1)] public float SwordSpeed = 15;
        [Min(1)] public float WaveSpeed = 11;
        [Min(1)] public float BoltSpeed = 11;
        [Min(.1f)] public float BoltWidth = .65f;
        [Min(.1f)] public float RainInterval = .37f;
        [Min(.1f)] public float FinaleInterval = .95f;
        [Range(45, 180)] public float SectorArc = 120;
        [Min(1)] public float PullRadius = 7;
        [Min(0)] public float PullSpeed = 2.75f;
        [Min(.1f)] public float CoreDuration = 2.9f;
        [Min(1)] public float CoreDamage = 1.45f;
        [Min(1)] public float CorePosture = 1.6f;
        [Min(.1f)] public float GuardianLifetime = 16;
        [Min(.1f)] public float FractureLifetime = 7;
        [Min(.1f)] public float PillarLifetime = 12;
        [Range(0, .22f)] public float ProtectionPerPillar = .16f;
        [Min(.1f)] public float BrokenProtectionDuration = 2.6f;
        [Min(1)] public float BrokenProtectionDamage = 1.2f;
        [Min(0)] public float CalmPause = .48f;
        [Min(0)] public float LastPhasePause = .28f;
        [Min(.1f)] public float UltimateBreather = 6;

        public NetworkObject FracturePrefab, PillarPrefab, BladeGuardian, StaffGuardian;
        public GameObject[] SwordModels;
        public GameObject MeteorModel, BoltModel, VortexModel, ArmorShard;

        public AttackDefinition Cast(BossPattern action) => action switch
        {
            BossPattern.RuinArsenal => Arsenal,
            BossPattern.RuinRain => Rain,
            BossPattern.RuinFracture => Fracture,
            BossPattern.RuinGuardians => Guardians,
            BossPattern.RuinPillars => Pillars,
            BossPattern.RuinVortex => Vortex,
            BossPattern.RuinFinale => KingdomEnd,
            BossPattern.RuinWave => Wave,
            _ => null
        };

        public static bool Ultimate(BossPattern action) => action is BossPattern.RuinVortex or BossPattern.RuinFinale;
        public static bool AllowsSecondary(BossPattern pattern) => pattern is BossPattern.Punch or BossPattern.FrontalPair or
            BossPattern.Sweep or BossPattern.Stomp or BossPattern.RuinSectorPulse or BossPattern.DoubleSlam;
        public static bool AllowsGuardianAttack(BossPattern pattern) => pattern is BossPattern.Punch or BossPattern.FrontalPair or
            BossPattern.Sweep;
        public static float PullStrength(float progress) => Mathf.SmoothStep(0, 1, progress);
        public float Protection(int pillars) => 1 - Mathf.Clamp(pillars, 0, 3) * ProtectionPerPillar;

        public static AttackDefinition Spell(float damage, float windup, float active, float recovery, float range,
            bool unblockable = true) => new()
        {
            Damage = damage, Range = range, Arc = 360, BlockCost = 24, PostureContribution = 0,
            Parryable = false, Unblockable = unblockable, IsArea = true,
            Timing = new ActionTiming { Windup = windup, Active = active, Recovery = recovery }
        };
    }
}

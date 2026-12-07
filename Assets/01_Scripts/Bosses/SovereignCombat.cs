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

    public struct RuinSword : INetworkStruct
    {
        public Vector3 Position, Direction;
        public PlayerRef Target;
        public int LaunchTick;
    }

    public struct RuinField : INetworkStruct
    {
        public int Count, FirstImpact;

        public int Impact(int index, int interval) => FirstImpact + index * interval;
        public int LastImpact(int interval) => Impact(Count - 1, interval);
    }

    [Serializable]
    public sealed class SovereignCombat
    {
        public const int CastSlots = 8, VortexCapacity = 5, HazardCapacity = CastSlots + VortexCapacity;
        public const int SwordCapacity = 25, MinMeteors = 80, MeteorCapacity = 95, ObstacleCapacity = 20, GuardianCapacity = 4;
        public const int WaveDirections = 10;
        internal const int AllWaveLanes = (1 << WaveDirections) - 1;
        internal const float WaveOriginOffset = 2;
        public const float FieldInterval = .1f;
        public const float SwordSpreadDistance = 2.3f;
        public const int FractureCrystals = 6;
        public const float CrystalSpacing = 1.62f;
        public static readonly Vector2 FractureSize = new(1.25f, 1.72f + (FractureCrystals - 1) * CrystalSpacing);

        public AttackDefinition Arsenal = Spell(15, .95f, 2.25f, 1.25f, 1, false);
        public AttackDefinition Rain = Spell(23, 1.15f, 1.75f, 1.25f, 2.25f);
        public AttackDefinition Fracture = Spell(18, 1.25f, .24f, 1.2f, 1.15f);
        public AttackDefinition Guardians = Spell(0, 1.35f, .25f, 1.35f, 1);
        public AttackDefinition Pillars = Spell(0, 1.35f, .25f, 1.05f, 1);
        public AttackDefinition Vortex = Spell(30, 2.55f, .24f, 3.25f, 4.4f);
        public AttackDefinition KingdomEnd = Spell(34, 1.55f, 2.60f, 4.0f, 13);
        public AttackDefinition Wave = Spell(16, .68f, 1.1f, 1.15f, .95f, false);

        [Min(.05f)] public float SwordInterval = .09f;
        [Min(1)] public float SwordSpeed = 8.6f;
        [Min(.5f)] public float SwordFlight = 2.35f;
        [Min(1)] public float WaveSpeed = 11;
        [Min(1)] public float BoltSpeed = 11;
        [Min(.1f)] public float BoltWidth = .65f;
        [Min(1)] public float VortexHold = 7.5f;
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
        public static float PullStrength(float progress) => Mathf.SmoothStep(0, 1, progress);
        internal static bool IsStaffGuardian(int slot) => slot % 2 != 0;
        internal static bool EarlierGuardianTurn(int readyTick, int slot, int otherReadyTick, int otherSlot) =>
            readyTick < otherReadyTick || readyTick == otherReadyTick && slot < otherSlot;

        internal static Vector3 SwordOffset(int index, int count)
        {
            int tier = index % 3;
            int column = index / 3;
            int columns = (count + 2 - tier) / 3;
            int around = column % 2 == 0 ? column / 2 : columns - 1 - column / 2;
            float angle = Mathf.Lerp(92, 268, (around + .36f + tier * .14f) / columns);
            return Quaternion.Euler(0, angle, 0) * Vector3.forward * (2.15f + tier * .80f) +
                Vector3.up * (1.65f + tier * .77f);
        }

        internal static Vector3 SteerSword(Vector3 direction, Vector3 toTarget, float elapsed, int index, float delta)
        {
            float distance = toTarget.magnitude;
            if (distance < .02f) return direction;
            float wave = Mathf.Sin(elapsed * (9.5f + index % 5) + index * 2.13f) * 47 +
                Mathf.Sin(elapsed * 23.7f + index * 3.71f) * 17;
            var aim = Quaternion.AngleAxis(wave * Mathf.InverseLerp(.55f, 3.6f, distance), Vector3.up) *
                (toTarget / distance);
            return Vector3.RotateTowards(direction, aim, 360 * Mathf.Deg2Rad * delta, 0);
        }

        internal static float SwordSpreadProgress(int elapsed, int windup) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(windup * .22f, windup * .62f, elapsed));

        internal static Vector3 WavePivot(RuinHazard wave) =>
            wave.Volume.Origin - wave.Volume.Rotation * Vector3.forward * WaveOriginOffset;

        internal static RuinHazard WaveLane(RuinHazard wave, int lane)
        {
            // One replicated wave stores the live lane mask. Each displayed lane has a stable index.
            if (wave.Kind != RuinHazardKind.Wave || (wave.Variant & (1 << lane)) == 0) return default;
            var pivot = WavePivot(wave);
            var turn = Quaternion.Euler(0, lane * (360f / WaveDirections), 0);
            wave.Volume.Origin = pivot + turn * (wave.Volume.Origin - pivot);
            wave.Volume.Destination = pivot + turn * (wave.Volume.Destination - pivot);
            wave.Volume.Rotation = turn * wave.Volume.Rotation;
            wave.Variant = lane;
            return wave;
        }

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

using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public enum CryptHazardKind { None, Echo, Soul, Wave, ReplayEcho }

    public struct CryptHazard : INetworkStruct
    {
        public CryptHazardKind Kind;
        public int ReleaseTick;
        public int EndTick;
        public Vector3 Position;
        public Vector3 Direction;
        public PlayerRef Target;
    }

    public struct CryptRitual : INetworkStruct
    {
        public Vector3 Center;
        public Vector3 Skeleton;
        public NetworkId FocusId;
        public int BreakTick;
    }

    [System.Serializable]
    public sealed class CryptCombat
    {
        public const int MinLegion = 6, SummonCapacity = 8;
        public const int MinCircleFoci = 2, CircleCapacity = 4;
        public const int MinSteps = 6, MaxSteps = 8;
        public const int MinEchoes = 8, MaxEchoes = 10;
        public const int SoulCount = 25, HazardCapacity = SoulCount;
        public const int MinHands = 80, HandCapacity = 95;
        public const int HandsDamageSlot = HazardCapacity, SentenceDamageSlot = HazardCapacity + 1, DamageSlotCount = HazardCapacity + 2;
        public const float StepLinkRecovery = .12f, ReplayEchoWarning = 1.1f, ReplayEchoSpacing = .32f;
        public const float CastHandInterval = .06f, PhaseHandInterval = .1f, HandTail = .4f, HandScale = 1.28f;
        public const int LaneCount = 8;
        public const float LongLaneReach = 25f, SentenceWidth = 1.8f;
        public const float WaveLaunchDelay = .30f;

        [Min(.1f)] public float LandingDistance = 2.75f;
        [Min(.1f)] public float ArrivalWarning = .28f;
        [Min(.1f)] public float EchoWarning = .28f;
        [Min(.1f)] public float EchoSpacing = .28f;
        [Min(.1f)] public float SoulSpacing = .16f;
        [Min(.1f)] public float SoulSpeed = 4;
        [Min(0)] public float SoulTurnSpeed = 82;
        [Min(.1f)] public float SoulLifetime = 4.1f;
        [Min(.1f)] public float WaveSpeed = 10.6f;
        [Min(.1f)] public float WaveLifetime = 1.25f;
        [Min(.1f)] public float HandRadius = 1.45f;
        [Range(.25f, 1)] public float SlowSpeedMultiplier = .64f;
        [Min(.1f)] public float SlowDuration = 2.4f;

        [Header("Circle and legion")]
        public NetworkObject[] Skeletons = new NetworkObject[2];
        public NetworkObject Focus;
        [Range(MinLegion, SummonCapacity)] public int MaxSummons = SummonCapacity;
        [Min(1)] public float LegionSpeed = 1.38f;
        [Min(.1f)] public float SummonLifetime = 15;
        [Min(.1f)] public float CircleLifetime = 19;
        [Min(1)] public float CircleHoldout = 2.5f;
        [Min(1)] public float CircleRadius = 4.2f;
        [Min(1)] public float LinkedDamage = 1.2f;
        [Range(.1f, 1)] public float LinkedIncomingDamage = .8f;
        [Min(1)] public float LinkedSpeed = 1.32f;
        [Min(.1f)] public float WeakenDuration = 5;
        [Min(1)] public float WeakenDamage = 1.18f;
        [Min(1)] public float WeakenPosture = 1.35f;
        [Min(1)] public float SentencePosture = 37;

        [Header("Attack definitions")]
        public Vector2 FeintStrips = new(2.65f, 27);
        public AttackDefinition Cast = Move(0, 0, 360, 1.05f, .12f, 1.3f);
        public AttackDefinition StepThrust = LowThrust();
        public AttackDefinition Feint = Move(37, 4.8f, 55, 2.12f, .22f, 2.05f, unblockable: true);
        public AttackDefinition Echo = Move(19, 3.55f, 80, .28f, .17f, .33f);
        public AttackDefinition Soul = Move(13, .52f, 360, 1.15f, .12f, 1.35f, area: true);
        public AttackDefinition Wave = Move(15, 1.25f, 360, .7f, .12f, 1.1f, area: true);
        public AttackDefinition Hands = Move(12, 1.45f, 360, 1.3f, .2f, 1.4f, area: true, unblockable: true);
        public AttackDefinition Sentence = Move(46, LongLaneReach, 360, 1.72f, .21f, 2.5f, unblockable: true);

        private static AttackDefinition LowThrust()
        {
            var move = Move(26, 4.2f, 30, .63f, .18f, 1.35f);
            move.Parryable = true;
            move.BlockCost = 28;
            return move;
        }

        public static AttackDefinition Move(float damage, float range, float arc, float windup, float active,
            float recovery, bool area = false, bool unblockable = false) => new AttackDefinition
        {
            Damage = damage, Range = range, Arc = arc, BlockCost = 22, IsArea = area, Unblockable = unblockable,
            Parryable = false, StaminaCost = 0, PostureContribution = 0,
            Timing = new ActionTiming { Windup = windup, Active = active, Recovery = recovery }
        };

        public static BossPattern Action(BossPattern pattern, int step) => pattern switch
        {
            BossPattern.CryptWave => BossPattern.Combo,
            BossPattern.CryptStep => BossPattern.Thrust,
            BossPattern.CryptRiposte => step == 0 ? BossPattern.Combo : BossPattern.Thrust,
            BossPattern.CryptFeint or BossPattern.CryptReplay => step == 0 ? BossPattern.Overhead : BossPattern.Sweep,
            BossPattern.CryptSentence => BossPattern.Overhead,
            _ => LaterBossRules.ActionPattern(pattern, step)
        };

        public static bool DescendingChain(BossPattern pattern) =>
            pattern is BossPattern.Execution or BossPattern.CryptFeint or BossPattern.CryptReplay;

        public static bool FeaturedMove(BossPattern pattern) => pattern == BossPattern.CryptSentence || DescendingChain(pattern);

        public static bool FitsPressure(int budget, int pressure, BossThreat active, BossMoveTuning move)
        {
            // A walking skeleton does not own the attack window. A committed strike still does.
            if (FeaturedMove(move.Pattern) && active == BossThreat.Summon)
                return BossTacticsRules.FitsPressure(budget, 0, BossThreat.None, move);
            return BossTacticsRules.FitsPressure(budget, pressure, active, move);
        }

        public static float FeaturedWeight(BossPattern pattern, int readyTick, int tick, float delta) =>
            !FeaturedMove(pattern) ? 1 : readyTick == 0 ? 2.6f : Mathf.Lerp(1, 2.6f, (tick - readyTick) * delta / 12f);

        public static bool SkeletonInReach(Vector3 skeleton, Vector3 hunter, float reach) =>
            (hunter - skeleton).sqrMagnitude <= reach * reach;

        public static float StepArrival(float warning, float windup) => Mathf.Min(warning, Mathf.Max(.1f, windup - .20f));

        public float EchoInterval => Mathf.Max(EchoSpacing, Echo.Timing.Active + .10f);
        public float HandWarning => Mathf.Max(Cast.Timing.Windup, Hands.Timing.Windup);

        public static int BatchCount(float roll, int min, int max) => Mathf.Min(max, min + (int)(roll * (max - min + 1)));

        public static float HandInterval(bool environmental, int phase) => environmental || phase >= 2 ? PhaseHandInterval : CastHandInterval;

        public static int HandReleaseTick(int first, int index, int interval) => first + index * interval;

        public static Quaternion LaneRotation(Quaternion facing, int index) => facing * Quaternion.Euler(0, index * (360f / LaneCount), 0);

        public float WaveReach(int lane, float meleeReach) => lane == 0 ? LongLaneReach :
            Mathf.Min(LongLaneReach, meleeReach + 2 * Wave.Range + WaveSpeed * WaveLifetime);

        public float WaveStart(float meleeReach, float laneLength) =>
            Mathf.Min(meleeReach + Wave.Range, Mathf.Max(0, laneLength - Wave.Range * 2 - .15f));

        public Vector3 WavePosition(Vector3 origin, Vector3 direction, float age) => origin + direction * (WaveSpeed * Mathf.Max(0, age));

        public static int EchoSector(int initial, int ordinal) => (initial + ordinal * 3) % 8;

        public static Vector3 SoulSpawnOffset(Vector3 forward, int slot, int count, int seed)
        {
            float sector = 360f / count;
            float rotation = BossTacticsRules.Roll(seed, 0, 503) * 360;
            float jitter = Mathf.Lerp(-.24f, .24f, BossTacticsRules.Roll(seed, slot, 509));
            float radius = Mathf.Lerp(2.75f, 4.05f, BossTacticsRules.Roll(seed, slot, 521));
            return Quaternion.AngleAxis(rotation + (slot + jitter) * sector, Vector3.up) * forward * radius;
        }

        public static Vector3 SoulLaunch(Vector3 toward, int releaseTick, int slot)
        {
            float angle = Mathf.Lerp(32, 64, BossTacticsRules.Roll(releaseTick, slot, 467));
            return Quaternion.AngleAxis(slot % 2 == 0 ? angle : -angle, Vector3.up) * toward;
        }

        public Vector3 SteerSoul(Vector3 heading, Vector3 toward, float age, int releaseTick, int slot, float delta)
        {
            float distance = toward.magnitude;
            if (distance < .001f) return heading;
            float weave = Mathf.InverseLerp(1.35f, 5.5f, distance);
            var desired = Quaternion.AngleAxis(WeaveAngle(age, releaseTick, slot, 64) * weave, Vector3.up) * (toward / distance);
            float turn = Mathf.Lerp(SoulTurnSpeed * 1.4f, SoulTurnSpeed, weave);
            return Vector3.RotateTowards(heading, desired, turn * Mathf.Deg2Rad * delta, 0);
        }

        public static Vector3 SkeletonHeading(Vector3 toward, float distance, float range, float age, int createdTick, int slot)
        {
            float weave = Mathf.InverseLerp(range + .25f, 5.8f, distance);
            float flank = slot % 2 == 0 ? 16 : -16;
            float angle = (flank + WeaveAngle(age, createdTick, slot, 30)) * weave;
            return Quaternion.AngleAxis(angle, Vector3.up) * toward;
        }

        private static float WeaveAngle(float age, int releaseTick, int slot, float maxAngle)
        {
            float pace = Mathf.Lerp(1.9f, 3.25f, BossTacticsRules.Roll(releaseTick, slot, 491));
            float moment = age * pace + BossTacticsRules.Roll(releaseTick, slot, 479);
            int turnStep = Mathf.FloorToInt(moment);
            float from = Mathf.Lerp(-maxAngle, maxAngle, BossTacticsRules.Roll(releaseTick, slot, 541 + turnStep));
            float to = Mathf.Lerp(-maxAngle, maxAngle, BossTacticsRules.Roll(releaseTick, slot, 542 + turnStep));
            return Mathf.SmoothStep(from, to, moment - turnStep);
        }

        public static bool ShouldInterrupt(float chargePosture, float hitPosture, float threshold) =>
            hitPosture > 0 && chargePosture + hitPosture >= threshold;

        public static bool HasSpace(Vector3 position, Vector3 hunter, float clearance)
        {
            var delta = Vector3.ProjectOnPlane(position - hunter, Vector3.up);
            return delta.sqrMagnitude >= clearance * clearance;
        }
    }
}

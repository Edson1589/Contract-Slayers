using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public enum CryptHazardKind { None, Echo, Soul, Wave, Hands }

    public struct CryptHazard : INetworkStruct
    {
        public CryptHazardKind Kind;
        public int ReleaseTick;
        public int EndTick;
        public Vector3 Position;
        public Vector3 Direction;
        public PlayerRef Target;
    }

    [System.Serializable]
    public sealed class CryptMoveTuning
    {
        public BossPattern Pattern;
        [Min(0)] public float Weight;
        [Min(.1f)] public float Cooldown;

        public CryptMoveTuning(BossPattern pattern, float weight, float cooldown)
        {
            Pattern = pattern; Weight = weight; Cooldown = cooldown;
        }
    }

    [System.Serializable]
    public sealed class CryptCombat
    {
        public const int HazardCapacity = 3;
        public const int SummonCapacity = 3;
        public const int MoveCount = 14;

        [Header("Cadence")]
        [Min(.5f)] public float RecoveryBreather = .85f;
        [Min(.1f)] public float PhaseTwoStepCooldown = 11;
        public CryptMoveTuning[] Moves =
        {
            new(BossPattern.Combo, 6, 4), new(BossPattern.Thrust, 5, 5),
            new(BossPattern.Execution, 4, 7), new(BossPattern.CryptWave, 3.5f, 8),
            new(BossPattern.CryptFeint, 3, 9), new(BossPattern.CryptStep, 2.5f, 18),
            new(BossPattern.CryptSouls, 2.5f, 10), new(BossPattern.CryptHands, 3, 8),
            new(BossPattern.CryptEchoes, 4, 12), new(BossPattern.CryptLegion, 4, 19),
            new(BossPattern.CryptSentence, 5, 14), new(BossPattern.CryptCircle, 6, 37),
            new(BossPattern.CryptReplay, 4, 14), new(BossPattern.CryptRiposte, 4, 9)
        };
        [Min(.1f)] public float LandingDistance = 2.75f;
        [Min(.1f)] public float ArrivalWarning = 1.15f;
        [Min(.1f)] public float EchoWarning = 1.1f;
        [Min(.5f)] public float EchoSpacing = 1.1f;
        [Min(.1f)] public float SoulSpacing = .95f;
        [Min(.1f)] public float SoulSpeed = 3.45f;
        [Min(0)] public float SoulTurnSpeed = 82;
        [Min(.1f)] public float SoulLifetime = 3.1f;
        [Min(.1f)] public float WaveSpeed = 9;
        [Min(.1f)] public float WaveLifetime = 1.25f;
        [Min(.1f)] public float HandRadius = 1.45f;
        [Range(.25f, 1)] public float SlowSpeedMultiplier = .64f;
        [Min(.1f)] public float SlowDuration = 2.4f;

        [Header("Circle and legion")]
        public NetworkObject[] Skeletons = new NetworkObject[2];
        public NetworkObject Focus;
        [Range(2, SummonCapacity)] public int MaxSummons = SummonCapacity;
        [Min(.1f)] public float SummonLifetime = 15;
        [Min(.1f)] public float CircleLifetime = 19;
        [Min(1)] public float CircleHoldout = 2.5f;
        [Min(1)] public float CircleRadius = 4.2f;
        [Min(1)] public float LinkedDamage = 1.2f;
        [Range(.1f, 1)] public float LinkedIncomingDamage = .8f;
        [Min(1)] public float LinkedSpeed = 1.16f;
        [Min(.1f)] public float WeakenDuration = 5;
        [Min(1)] public float WeakenDamage = 1.18f;
        [Min(1)] public float WeakenPosture = 1.35f;
        [Min(1)] public float SentencePosture = 37;

        [Header("Attack definitions")]
        public AttackDefinition Cast = Move(0, 0, 360, 1.05f, .12f, 1.3f);
        public AttackDefinition StepThrust = LowThrust();
        public AttackDefinition Feint = Move(37, 4.25f, 46, 2.25f, .22f, 2.05f, unblockable: true);
        public AttackDefinition Echo = Move(19, 3.55f, 80, 1.1f, .19f, .35f);
        public AttackDefinition Soul = Move(13, .52f, 360, 1.15f, .12f, 1.35f, area: true);
        public AttackDefinition Wave = Move(15, 1.25f, 360, .7f, .12f, 1.1f, area: true);
        public AttackDefinition Hands = Move(12, 1.45f, 360, 1.3f, .2f, 1.4f, area: true, unblockable: true);
        public AttackDefinition Sentence = Move(46, 4.35f, 110, 2.65f, .21f, 2.5f, unblockable: true);

        private static AttackDefinition LowThrust()
        {
            var move = Move(26, 4.2f, 30, 2.1f, .18f, 1.35f);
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

        public static bool PhaseAllows(BossPattern pattern, int phase) => phase >= 2 ||
            pattern is not (BossPattern.CryptEchoes or BossPattern.CryptSentence or BossPattern.CryptCircle or
                BossPattern.CryptReplay or BossPattern.CryptRiposte);

        public float StepReappearTime => Mathf.Min(ArrivalWarning, Mathf.Max(.1f, StepThrust.Timing.Windup - .65f));

        public float EchoInterval => Mathf.Max(EchoSpacing, Echo.Timing.Active + .7f);

        public static bool ShouldInterrupt(float chargePosture, float hitPosture, float threshold) =>
            hitPosture > 0 && chargePosture + hitPosture >= threshold;

        public static bool HasSpace(Vector3 position, Vector3 hunter, float clearance)
        {
            var delta = Vector3.ProjectOnPlane(position - hunter, Vector3.up);
            return delta.sqrMagnitude >= clearance * clearance;
        }
    }
}

using System;
using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public enum HeathHazardKind { Thorns, Roots, Quill }

    public struct HeathHazard : INetworkStruct
    {
        public HeathHazardKind Kind;
        public Vector3 Center;
        public Vector3 Launch;
        public int LaunchTick;
        public int ImpactTick;
    }

    public struct HeathSummonExit : INetworkStruct
    {
        public Vector3 Position;
        public int Tick;
        public NetworkBool Killed;
    }

    [Serializable]
    public sealed class HeathMove
    {
        public BossPattern Pattern;
        [Range(1, 2)] public int FirstPhase = 1;
        [Min(0)] public float MinRange;
        [Min(1)] public float MaxRange;
        [Min(0)] public float Weight = 1;
        [Min(0)] public float Cooldown;
        [Min(0)] public float ExtraHunterWeight;

        public HeathMove(BossPattern pattern, float minRange, float maxRange, float cooldown,
            float weight = 1, int phase = 1, float extraHunterWeight = 0)
        {
            Pattern = pattern; MinRange = minRange; MaxRange = maxRange; Cooldown = cooldown;
            Weight = weight; FirstPhase = phase; ExtraHunterWeight = extraHunterWeight;
        }
    }

    [Serializable]
    public sealed class HeathFangCombat
    {
        public const int HazardCapacity = 8;
        public const int MoveCapacity = 10;
        public const int SummonCapacity = 4;
        public HeathMove[] Moves =
        {
            new HeathMove(BossPattern.Bite, 0, 3.6f, 1.7f, 3),
            new HeathMove(BossPattern.Charge, 4, 14, 4.5f, 3),
            new HeathMove(BossPattern.Leap, 4, 10, 5, 1.7f),
            new HeathMove(BossPattern.Thorns, 2.5f, 12, 5.5f, 2.1f),
            new HeathMove(BossPattern.QuillRain, 3.5f, 17, 8, 2, extraHunterWeight: .3f),
            new HeathMove(BossPattern.TrappingRoots, 3, 14, 9, 1.8f, extraHunterWeight: .2f),
            new HeathMove(BossPattern.PackCall, 3, 14, 17, 3.2f, 2, .25f),
            new HeathMove(BossPattern.PredatorStalk, 0, 8, 8, 2),
            new HeathMove(BossPattern.SavageRend, 0, 5, 5, 2.6f),
            new HeathMove(BossPattern.Tail, 0, 5, 3.5f, 0)
        };
        public AttackDefinition Cast = Strike(0, 1, 360, .95f, .12f, 1.15f);
        public AttackDefinition Stalk = Strike(0, 1, 360, 1.45f, .04f, .15f);
        public AttackDefinition[] Rend =
        {
            Strike(14, 3.5f, 100, .62f, .16f, .15f, parryable: true),
            Strike(17, 3.55f, 115, .46f, .16f, .22f, parryable: true),
            Strike(29, 3.15f, 125, .86f, .18f, 1.65f, unblockable: true)
        };
        public AttackDefinition BiteFinisher = Strike(23, 3.7f, 115, .7f, .18f, 1.4f, parryable: true);
        public AttackDefinition Thorns = Strike(18, 1.18f, 360, .9f, .10f, .18f, unblockable: true, area: true);
        public AttackDefinition Quill = Strike(20, 1.65f, 360, 1.35f, .08f, .18f, unblockable: true, area: true);
        public AttackDefinition Roots = Strike(0, 1.7f, 360, 1.05f, .38f, .15f, unblockable: true, area: true);

        [Range(0, 1)] public float DoubleChargeChance = .30f;
        [Range(0, 1)] public float FuryDoubleChargeChance = .75f;
        [Range(0, 1)] public float BiteFinisherChance = .45f;
        [Range(0, 1)] public float FuryDoubleLeapChance = .55f;
        [Min(.1f)] public float BiteLinkRecovery = .18f;
        [Min(.1f)] public float LeapLinkRecovery = .75f;
        [Min(.05f)] public float FuryPause = .18f;
        [Min(.1f)] public float CalmPause = .4f;
        [Min(1)] public int SequencesBeforeExhaustion = 4;
        [Min(.1f)] public float ExhaustionDuration = 2.65f;
        [Min(1)] public float ExhaustionDamageMultiplier = 1.15f;
        [Min(1)] public float FuryMoveMultiplier = 1.23f;
        [Min(0)] public float StalkRetreatDistance = 4.6f;
        [Min(.1f)] public float StalkSpeed = 5.1f;
        [Min(.1f)] public float RendAdvance = 1.55f;

        [Min(1)] public int ThornCount = 6;
        [Min(.5f)] public float ThornSpacing = 1.9f;
        [Min(.05f)] public float ThornInterval = .12f;
        [Min(2)] public float LandingThornRadius = 4.65f;
        [Min(.15f)] public float LandingThornDelay = .52f;
        [Range(3, HazardCapacity)] public int QuillCount = 5;
        [Min(1)] public float QuillSpread = 4.2f;
        [Min(.1f)] public float QuillFlight = .65f;
        [Min(.1f)] public float QuillHeight = 4.5f;
        [Min(.1f)] public float RootDuration = 2.1f;
        [Range(.25f, 1)] public float RootMoveMultiplier = .66f;

        [Min(.1f)] public float CollisionStun = 2.2f;
        [Min(.1f)] public float CollisionCooldown = 15;
        [Min(.1f)] public float CollisionPosture = 48;
        [Min(.1f)] public float MinimumCollisionTravel = 2;
        [Range(2, SummonCapacity)] public int MaxSummons = 2;
        [Min(.1f)] public float SummonLifetime = 18;
        [Min(.1f)] public float SummonFirstAttackDelay = 1.2f;
        public NetworkObject SummonPrefab;
        public GameObject ThornModel;
        public GameObject RootModel;
        public GameObject QuillModel;

        public AttackDefinition HazardAttack(HeathHazardKind kind) => kind == HeathHazardKind.Roots ? Roots :
            kind == HeathHazardKind.Quill ? Quill : Thorns;

        public static AttackDefinition Strike(float damage, float range, float arc, float windup, float active, float recovery,
            bool parryable = false, bool unblockable = false, bool area = false) => new AttackDefinition
        {
            Damage = damage, Range = range, Arc = arc, StaminaCost = 0, BlockCost = 22, PostureContribution = 0,
            Parryable = parryable, Unblockable = unblockable, IsArea = area,
            Timing = new ActionTiming { Windup = windup, Active = active, Recovery = recovery, AllowDodgeCancel = false }
        };
    }
}

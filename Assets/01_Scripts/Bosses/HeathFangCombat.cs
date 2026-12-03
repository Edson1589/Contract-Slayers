using System;
using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public enum HeathHazardKind { Thorns, Roots, Quill }

    public struct HeathHazard
    {
        public HeathHazardKind Kind;
        public Vector3 Center;
        public Vector3 Launch;
        public int LaunchTick;
        public int WarningTick;
        public int ImpactTick;
    }

    internal struct HeathHazardPoint : INetworkStruct
    {
        public Vector3 Center;
        public int ImpactTick;
    }

    public struct HeathSummonExit : INetworkStruct
    {
        public Vector3 Position;
        public int Tick;
        public NetworkBool Killed;
    }

    [Serializable]
    public sealed class HeathFangCombat
    {
        public const int MinimumArenaHazards = 50;
        public const int HazardCapacity = 65;
        public const int PhaseRootCount = 55;
        public const int PackSize = 3;
        public const int SummonCapacity = 4;
        internal const float PhaseRootInterval = .1f;
        internal const float PhaseRootPause = .1f;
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

        [Range(0, 1)] public float DoubleChargeChance = .75f;
        [Range(0, 1)] public float BiteFinisherChance = .45f;
        [Range(0, 1)] public float DoubleLeapChance = .55f;
        [Min(.1f)] public float BiteLinkRecovery = .18f;
        [Min(.1f)] public float LeapLinkRecovery = .75f;
        [Min(.1f)] public float ExhaustionDuration = 2.65f;
        [Min(1)] public float ExhaustionDamageMultiplier = 1.15f;
        [Min(0)] public float StalkRetreatDistance = 4.6f;
        [Min(.1f)] public float StalkSpeed = 5.1f;
        [Min(.1f)] public float RendAdvance = 1.55f;

        [Min(1)] public int ThornCount = 6;
        [Min(.5f)] public float ThornSpacing = 1.9f;
        [Min(.05f)] public float ThornInterval = .12f;
        [Min(2)] public float LandingThornRadius = 4.65f;
        [Min(.15f)] public float LandingThornDelay = .52f;
        [Min(.1f)] public float QuillFlight = .65f;
        [Min(.1f)] public float QuillHeight = 4.5f;
        [Min(.1f)] public float RootDuration = 2.1f;
        [Range(.25f, 1)] public float RootMoveMultiplier = .66f;

        [Min(.1f)] public float CollisionStun = 2.2f;
        [Min(.1f)] public float CollisionCooldown = 15;
        [Min(.1f)] public float CollisionPosture = 48;
        [Min(.1f)] public float MinimumCollisionTravel = 2;
        [Range(PackSize, SummonCapacity)] public int MaxSummons = PackSize;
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

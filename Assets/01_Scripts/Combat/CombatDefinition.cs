using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace ContractSlayers
{
    public enum HunterAction { Ready, Light1, Light2, Light3, Heavy, Dodge, Block, Heal, Staggered, Dead, BlockRecovery, TechniqueCut }
    public enum ActionWindow { None, Windup, Active, Recovery }
    public enum DamageOutcome { Rejected, Hit, Blocked, Parried, Evaded, GuardBroken, Absorbed }
    public enum HunterImpact { Light, Finisher, Heavy, PostureBreak, WeakPoint = 4 }
    public enum TrainingAttack { None, Normal, Parryable, Unblockable, Area }
    public enum CombatTeam { Hunters, Enemies }

    [Serializable]
    public sealed class ActionTiming
    {
        [Min(0)] public float Windup = 0.22f;
        [Min(0.01f)] public float Active = 0.12f;
        [Min(0.01f)] public float Recovery = 0.35f;
        [HideInInspector] public bool AllowDodgeCancel = true;
        [HideInInspector] public float DodgeCancelFrom = 0.5f;
    }

    [Serializable]
    public sealed class AttackDefinition
    {
        public ActionTiming Timing = new ActionTiming();
        [Min(0)] public float StaminaCost = 12f;
        [Min(0)] public float StaminaOnHit;
        [Min(0)] public float Damage = 20f;
        [Min(0)] public float BlockCost = 30f;
        [Min(0)] public float PostureContribution = 5f;
        [Min(0.1f)] public float Range = 2.4f;
        [Range(1, 360)] public float Arc = 110f;
        public bool Parryable = true;
        public bool Unblockable;
        public bool IsArea;
    }

    [CreateAssetMenu(menuName = "Contract Slayers/Combat Definition")]
    public sealed class CombatDefinition : ScriptableObject
    {
        public AttackDefinition[] LightAttacks =
        {
            new AttackDefinition { StaminaCost = 9f, StaminaOnHit = 5f, PostureContribution = 6f,
                Timing = new ActionTiming { Windup = .125f, Active = .085f, Recovery = .15f, DodgeCancelFrom = 0 } },
            new AttackDefinition { StaminaCost = 10f, StaminaOnHit = 6f, Damage = 22f, PostureContribution = 7f,
                Timing = new ActionTiming { Windup = .135f, Active = .10f, Recovery = .135f, DodgeCancelFrom = 0 } },
            new AttackDefinition { StaminaOnHit = 9f, Damage = 26f, PostureContribution = 9f,
                Timing = new ActionTiming { Windup = .18f, Active = .105f, Recovery = .15f, DodgeCancelFrom = 0 } }
        };
        public AttackDefinition HeavyAttack = new AttackDefinition
        {
            StaminaCost = 22f, StaminaOnHit = 14f, Damage = 40f, PostureContribution = 22f, Range = 2.7f,
            Timing = new ActionTiming { Windup = .42f, Active = .155f, Recovery = .215f, DodgeCancelFrom = 0 }
        };
        [FormerlySerializedAs("DodgeBufferSeconds"), Range(.1f, .15f)] public float InputBufferSeconds = .13f;
        [Min(0)] public float FirstLightStepDistance = .34f;
        [Range(0, 1)] public float AttackMoveMultiplier = .24f;
        [Min(0)] public float AttackTurnSpeed = 300f;
        [Range(0, 25)] public float AttackAssistAngle = 12f;
        [Min(0)] public float AttackAssistReach = .4f;
        [Min(0)] public float AttackAssistTurnSpeed = 180f;
        public ActionTiming Dodge = new ActionTiming { Windup = 0, Active = .20f, Recovery = .08f, AllowDodgeCancel = false };
        [Min(0)] public float DodgeCost = 18f;
        [Min(0.1f)] public float DodgeSpeed = 13.65f;
        [Min(0)] public float PerfectDodgeWindow = .075f;
        [Range(0, 1)] public float PerfectDodgeStaminaFraction = .15f;
        [Min(0)] public float AttackBlendSeconds = .04f;
        [Min(0)] public float LightHitstop = .02f;
        [Min(0)] public float HeavyHitstop = .045f;
        [Min(0)] public float ParryWindow = 0.15f;
        [Min(0)] public float ParryCost = 12f;
        [Min(0)] public float ParryPostureContribution = 35f;
        [Range(1, 180)] public float BlockArc = 120f;
        [Range(0, 1)] public float BlockDamageMultiplier = 0.2f;
        [Range(0, 1)] public float BlockMoveMultiplier = 0.45f;
        [Min(0)] public float BlockReleaseRecovery = 0.10f;
        [Min(0.01f)] public float GuardBreakDuration = 1f;
        public ActionTiming Heal = new ActionTiming { Windup = 1.1f, Active = 0.1f, Recovery = 0.4f, AllowDodgeCancel = false };
        [Min(0)] public int HealingCharges = 3;
        [Range(0, 1)] public float HealingFraction = 0.4f;
        [Min(0.01f)] public float HealInterruptRecovery = 0.4f;
        [Min(1)] public float DummyHealth = 300f;
        public AttackDefinition TestNormal = TestAttack(false, false, false);
        public AttackDefinition TestParryable = TestAttack(true, false, false);
        public AttackDefinition TestUnblockable = TestAttack(false, true, false);
        public AttackDefinition TestArea = TestAttack(false, true, true);

        private static AttackDefinition TestAttack(bool parryable, bool unblockable, bool area) => new AttackDefinition
        {
            StaminaCost = 0, Damage = 20, BlockCost = 30, Range = 4.5f, Arc = area ? 360 : 100,
            Parryable = parryable, Unblockable = unblockable, IsArea = area,
            Timing = new ActionTiming { Windup = 1.2f, Active = 0.12f, Recovery = 0.5f, AllowDodgeCancel = false }
        };

        public AttackDefinition GetAttack(HunterAction action) => action == HunterAction.Heavy ? HeavyAttack :
            CombatRules.IsLight(action) ? LightAttacks[(int)action - (int)HunterAction.Light1] : null;

        public AttackDefinition GetTrainingAttack(TrainingAttack attack) => attack switch
        {
            TrainingAttack.Normal => TestNormal, TrainingAttack.Parryable => TestParryable,
            TrainingAttack.Unblockable => TestUnblockable, TrainingAttack.Area => TestArea, _ => null
        };
    }
}

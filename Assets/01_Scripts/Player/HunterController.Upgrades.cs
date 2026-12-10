using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class HunterController
    {
        [Networked] public TreeAllocation Tree { get; private set; }
        [Networked] public NetworkBool AshSword { get; private set; }
        [Networked] public NetworkBool HeathAmulet { get; private set; }
        [Networked] public NetworkBool MonolithShield { get; private set; }
        [Networked] public NetworkBool CryptGauntlets { get; private set; }
        [Networked] public int GauntletsRank { get; private set; }
        [Networked] public int ArmorRank { get; private set; }
        [Networked] public int BootsRank { get; private set; }
        [Networked] public int FlaskRank { get; private set; }
        [Networked] public NetworkBool RuinArmor { get; private set; }
        [Networked] private int ReactiveCharge { get; set; }
        [Networked] private int ReactiveUntilTick { get; set; }
        [Networked] private NetworkBool ReactiveParry { get; set; }
        [Networked] private int NextEvasionRestoreTick { get; set; }

        [Networked] private float DodgeStaminaRestored { get; set; }

        public HunterStats Stats => new HunterStats(definition, Tree, EquippedTechnique);
        private bool ReactiveHit => Runner.Tick.Raw < ReactiveUntilTick;

        public float SwordPosture(AttackDefinition attack, bool finalRecovery) =>
            Stats.SwordPosture(attack.PostureContribution, attack == combat.HeavyAttack, CryptGauntlets, finalRecovery, GauntletsRank);

        public override float ResolveOutgoingDamage(AttackDefinition attack, float damage) =>
            damage * Stats.SwordDamage(SwordRank, Action, ReactiveHit, AshSword, ReactiveHit && ReactiveParry, HeathAmulet, Health / MaxHealth);

        private void RestoreDodgeStamina(float requested)
        {
            float refund = HunterStats.ActionRefund(Stats.DodgeCost(combat.DodgeCost, HeathAmulet), DodgeStaminaRestored, requested);
            DodgeStaminaRestored += refund;
            Stamina = Mathf.Min(MaxStamina, Stamina + refund);
        }

        private void AcceptDefenseUpgrade(DamageOutcome outcome)
        {
            if (outcome != DamageOutcome.Parried && outcome != DamageOutcome.Evaded) return;
            ReactiveUntilTick = Runner.Tick.Raw + CombatRules.Ticks(2, Runner.DeltaTime);
            ReactiveParry = outcome == DamageOutcome.Parried;
            ReactiveCharge = 0;
            if (!ReactiveParry && Tree.Rank(14) > 0 && Runner.Tick.Raw >= NextEvasionRestoreTick)
            {
                RestoreDodgeStamina(6);
                NextEvasionRestoreTick = Runner.Tick.Raw + CombatRules.Ticks(4, Runner.DeltaTime);
            }
        }
    }
}

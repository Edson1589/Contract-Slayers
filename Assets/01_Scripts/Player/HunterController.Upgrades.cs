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
        [Networked] private int LastParryTick { get; set; }
        [Networked] private NetworkBool HasRecentParry { get; set; }
        [Networked] private int LastEvasionTick { get; set; }
        [Networked] private NetworkBool HasRecentEvasion { get; set; }
        [Networked] private int ReactiveCharge { get; set; }
        [Networked] private int ReactiveUntilTick { get; set; }
        [Networked] private NetworkBool ReactiveParry { get; set; }
        [Networked] private int NextEvasionRestoreTick { get; set; }

        private bool ReactiveHit => Runner.Tick.Raw < ReactiveUntilTick;
        private bool ReplicaHit => EquippedAbility == ActiveAbility.Replica && AbilityState.IsActive(Runner.Tick.Raw);
        private bool ZarpazoHit => EquippedAbility == ActiveAbility.Zarpazo && AbilityState.IsActive(Runner.Tick.Raw);
        public float TechniqueBaseCooldown => CampaignRules.AbilityCooldown(EquippedAbility);
        public float TechniqueCooldown => TechniqueBaseCooldown * UpgradeTreeRules.Cooldown(Tree);
        private bool CorteHit => EquippedAbility == ActiveAbility.Corte && AbilityState.IsActive(Runner.Tick.Raw) && Action == HunterAction.Heavy;
        public bool JuramentoHit(bool opening) => opening && EquippedAbility == ActiveAbility.Juramento && AbilityState.IsActive(Runner.Tick.Raw);
        public float SwordPosture(float basis, bool finalRecovery = false, bool staggered = false) => UpgradeTreeRules.Posture(Tree, basis, Action == HunterAction.Heavy, ReplicaHit,
            CorteHit, CryptGauntlets, finalRecovery, GauntletsRank, JuramentoHit(finalRecovery || staggered));
        public override float DamageMultiplierAgainst(Combatant target) => UpgradeTreeRules.Damage(Tree, SwordRank, Action, ReactiveHit,
            AshSword, ReactiveHit && ReactiveParry, Impulso.CanBoost(Action, Runner.Tick.Raw), HeathAmulet, ZarpazoHit,
            target is BossController boss && JuramentoHit(boss.InFinalRecovery || boss.State == BossState.Staggered));
        internal void ConsumeJuramento(bool opening)
        {
            if (!JuramentoHit(opening)) return;
            var state = AbilityState; state.TryConsumeReplica(Runner.Tick.Raw); AbilityState = state;
        }

        private void ActivateTechnique()
        {
            if (EquippedAbility == ActiveAbility.Impulso)
            {
                var state = Impulso;
                if (!state.TryActivate(ImpulsoEquipped, Action, Runner.Tick.Raw, Runner.DeltaTime, Tree)) return;
                Impulso = state;
            }
            else
            {
                var state = AbilityState;
                if (!state.TryActivate(EquippedAbility, Action, Runner.Tick.Raw, Runner.DeltaTime, Tree,
                    HasRecentParry && Runner.Tick.Raw - LastParryTick <= CombatRules.Ticks(2, Runner.DeltaTime), Stamina < MaxStamina,
                    HasRecentEvasion && Runner.Tick.Raw - LastEvasionTick <= CombatRules.Ticks(2, Runner.DeltaTime))) return;
                AbilityState = state;
                if (EquippedAbility == ActiveAbility.Aliento) Stamina = Mathf.Min(MaxStamina, Stamina + 30 * UpgradeTreeRules.Magnitude(Tree));
                else if (EquippedAbility == ActiveAbility.Desafio && HasStateAuthority && trial != null && trial.Boss != null && trial.Boss.ParticipantCount > 1)
                    trial.Boss.RequestChallenge(this);
            }
            Stamina = Mathf.Min(MaxStamina, Stamina + 3 * Tree.Rank(17));
        }

        private void AcceptDefenseUpgrade(DamageOutcome outcome)
        {
            if (outcome != DamageOutcome.Parried && outcome != DamageOutcome.Evaded) return;
            ReactiveUntilTick = Runner.Tick.Raw + CombatRules.Ticks(2, Runner.DeltaTime);
            ReactiveParry = outcome == DamageOutcome.Parried;
            ReactiveCharge = 0;
            if (ReactiveParry) { LastParryTick = Runner.Tick.Raw; HasRecentParry = true; }
            else
            {
                LastEvasionTick = Runner.Tick.Raw; HasRecentEvasion = true;
                if (Tree.Rank(14) > 0 && Runner.Tick.Raw >= NextEvasionRestoreTick)
                {
                    Stamina = Mathf.Min(MaxStamina, Stamina + 6);
                    NextEvasionRestoreTick = Runner.Tick.Raw + CombatRules.Ticks(4, Runner.DeltaTime);
                }
            }
        }
    }
}

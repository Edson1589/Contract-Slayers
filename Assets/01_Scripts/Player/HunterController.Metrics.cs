using Fusion;

namespace ContractSlayers
{
    public sealed partial class HunterController
    {
        [Networked] public HuntMetrics Metrics { get; private set; }
        private bool Recording => HasStateAuthority && trial != null && trial.Boss != null && trial.Boss.Object.IsValid &&
            trial.Boss.EncounterEnabled && trial.Boss.Result == AttemptPhase.Combat;

        internal void RecordContribution(float damage, float posture, bool rescue = false)
        {
            if (!Recording) return;
            var metrics = Metrics;
            metrics.Contribute(damage, posture, Runner.Tick.Raw, trial.Boss.Phase, rescue);
            metrics.Phases |= 1 << (trial.Boss.Phase - 1);
            Metrics = metrics;
        }

        internal void RecordHealing(float restored, bool flask = false)
        {
            if (!Recording) return;
            var metrics = Metrics; metrics.HealingReceived += restored;
            if (flask) metrics.Flasks++;
            Metrics = metrics;
        }

        internal void RecordDefense(DamageOutcome outcome, BossController boss, float posture, AttackDefinition attack)
        {
            if (!Recording || boss != trial.Boss) return;
            var metrics = Metrics;
            if (outcome == DamageOutcome.Parried)
            { metrics.Parries++; metrics.LastParrySequence = boss.SequenceId; if (boss.ActionPattern is BossPattern.Thrust or BossPattern.ChargedThrust) metrics.ThrustParries++; }
            if (outcome == DamageOutcome.Evaded)
            {
                metrics.Evasions++; metrics.LastEvasionSequence = boss.SequenceId;
                if (boss.IsBeast && boss.Pattern == BossPattern.Charge && attack == boss.Attack) ReactiveCharge = boss.SequenceId * 2 + boss.Step;
                if (boss.Definition.IsMonolith && boss.Pattern == BossPattern.Stomp && boss.Phase == 2)
                    metrics.EvadeWave(boss.SequenceId, boss.Step, ActionStartedTick);
                if (boss.IsExecutioner && CryptCombat.DescendingChain(boss.Pattern) && boss.Step == 0 && boss.Phase == 2 && attack == boss.Attack)
                    metrics.CryptEvasionSequence = boss.SequenceId;
            }
            Metrics = metrics;
            RecordContribution(0, posture);
        }

        internal void RecordChargeCounterattack(BossController boss)
        {
            if (!Recording || boss != trial.Boss || !ReactiveHit || ReactiveParry) return;
            var metrics = Metrics;
            metrics.CounterCharge(ReactiveCharge);
            Metrics = metrics;
        }

        internal void RecordCoreHit()
        {
            if (!Recording) return;
            var metrics = Metrics; metrics.CoreHits++; metrics.LastCoreSequence = trial.Boss.SequenceId; Metrics = metrics;
        }

        internal void RecordCryptRecovery(int sequence)
        {
            if (!Recording) return;
            var metrics = Metrics; metrics.PunishCrypt(sequence); Metrics = metrics;
        }

        internal void RecordRoyalRecovery(BossPattern pattern)
        {
            if (!Recording) return;
            var metrics = Metrics; metrics.PunishRoyal(pattern); Metrics = metrics;
        }
    }
}

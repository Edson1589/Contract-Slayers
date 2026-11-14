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

        internal void RecordDefense(DamageOutcome outcome, BossController boss, float posture)
        {
            if (!Recording || boss != trial.Boss) return;
            var metrics = Metrics;
            if (outcome == DamageOutcome.Parried)
            { metrics.Parries++; metrics.LastParrySequence = boss.SequenceId; if (boss.ActionPattern == BossPattern.Thrust) metrics.ThrustParries++; }
            if (outcome == DamageOutcome.Evaded)
            {
                metrics.Evasions++; metrics.LastEvasionSequence = boss.SequenceId;
                if (boss.IsBeast && boss.Pattern == BossPattern.Charge) ReactiveCharge = boss.SequenceId * 2 + boss.Step;
            }
            Metrics = metrics;
            RecordContribution(0, posture);
        }

        internal void RecordCoreHit()
        {
            if (!Recording) return;
            var metrics = Metrics; metrics.CoreHits++; metrics.LastCoreSequence = trial.Boss.SequenceId; Metrics = metrics;
        }
    }
}

using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class HunterController
    {
        [Networked] public HunterCooperation Cooperation { get; private set; }
        [Networked] public NetworkObject Rescuer { get; private set; }
        [Networked] public NetworkObject RescueTarget { get; private set; }
        [Networked] public int RescueStartedTick { get; private set; }
        [Networked] private NetworkBool RescueHeld { get; set; }
        [Networked] private NetworkBool RescueReleaseRequired { get; set; }
        public bool IsStanding => Health > 0 && Cooperation.Life == HunterLifeState.Standing;
        public bool HealthRestorationBlocked => trial != null && trial.Boss != null && trial.Boss.Object != null && trial.Boss.Object.IsValid &&
            trial.Boss.ActiveCondition == EncounterCondition.NoAid;
        public bool IsDowned => Cooperation.Life == HunterLifeState.Downed;
        public bool IsSpectating => Cooperation.Life == HunterLifeState.Spectating;
        public bool IsRescuing => RescueTarget != null && RescueTarget.IsValid;
        public float DownedSeconds => IsDowned ? Mathf.Max(0, Cooperation.DownedUntilTick - Runner.Tick.Raw) * Runner.DeltaTime : 0;
        public float RescueProgress => IsRescuing ? Mathf.Clamp01((float)(Runner.Tick.Raw - RescueStartedTick) /
            Mathf.Max(1, CombatRules.Ticks(CooperationRules.RescueSeconds, Runner.DeltaTime))) : 0;

        internal void BeginCooperativeAttempt()
        {
            if (!HasStateAuthority) return;
            ResetResources();
            Metrics = new HuntMetrics { Phases = 1 };
            Phase = AttemptPhase.Combat;
            kcc.ResetVelocity();
        }

        internal void ExpireDowned()
        {
            if (!HasStateAuthority || !IsDowned) return;
            var state = Cooperation; state.Expire(Runner.Tick.Raw); Cooperation = state;
            if (!IsDowned) ReleaseRescuer();
        }

        private HunterController RescueCandidate()
        {
            HunterController closest = null;
            float distance = definition.RescueRange;
            foreach (var player in Runner.ActivePlayers)
                if (Runner.TryGetPlayerObject(player, out var obj) && obj != null && obj.IsValid && obj != Object &&
                    obj.TryGetComponent<HunterController>(out var hunter) &&
                    hunter.IsDowned && (hunter.Rescuer == null || !hunter.Rescuer.IsValid || hunter.Rescuer == Object))
                {
                    float current = Vector3.Distance(transform.position, hunter.transform.position);
                    if (current <= distance && ClearRescuePath(hunter)) { distance = current; closest = hunter; }
                }
            return closest;
        }

        private bool ClearRescuePath(HunterController target)
        {
            Vector3 sight = target.AimPoint - AimPoint;
            return !Runner.GetPhysicsScene().Raycast(AimPoint, sight.normalized, out var hit, sight.magnitude, 5, QueryTriggerInteraction.Ignore) ||
                hit.collider.GetComponentInParent<HunterController>() == target;
        }

        internal void ResolveRescue()
        {
            if (!HasStateAuthority) return;
            bool active = Phase == AttemptPhase.Combat && trial != null && trial.Boss != null && trial.Boss.EncounterEnabled &&
                trial.Boss.Result != AttemptPhase.Victory && trial.Boss.Result != AttemptPhase.Defeat;
            if (!active || HealthRestorationBlocked || !IsStanding || !RescueHeld || RescueReleaseRequired) { CancelRescue(); return; }
            var target = IsRescuing ? RescueTarget.GetComponent<HunterController>() : RescueCandidate();
            bool available = target != null && !target.HealthRestorationBlocked && target.Runner == Runner && target.Object != Object &&
                (target.Rescuer == null || !target.Rescuer.IsValid || target.Rescuer == Object);
            if (!available || !CooperationRules.CanChannel(IsStanding, target.IsDowned, RescueHeld, Action == HunterAction.Ready,
                ClearRescuePath(target), Vector3.Distance(transform.position, target.transform.position), definition.RescueRange))
            { CancelRescue(); return; }
            if (!IsRescuing)
            {
                RescueTarget = target.Object; target.Rescuer = Object; RescueStartedTick = Runner.Tick.Raw;
                hitbox.BeginStrike(); kcc.ResetVelocity();
                return;
            }
            if (!CooperationRules.RescueFinished(RescueStartedTick, Runner.Tick.Raw, Runner.DeltaTime)) return;
            var state = target.Cooperation;
            if (state.TryRescue(Runner.Tick.Raw))
            {
                target.Cooperation = state;
                RecordContribution(0, 0, true);
                float health = CooperationRules.RescueHealth(target.MaxHealth) * target.Stats.Modifier(TechniqueStat.Healing);
                target.RecordHealing(health - target.Health);
                target.Health = health;
                target.Enter(HunterAction.Ready);
                target.RevivePoseTick = Runner.Tick.Raw;
                target.HealApplied = false; target.ClearFeedback(); target.hitbox.BeginStrike(); target.kcc.ResetVelocity();
            }
            CancelRescue();
            RescueReleaseRequired = true;
        }

        private void CancelRescue()
        {
            if (RescueTarget != null && RescueTarget.IsValid && HasStateAuthority &&
                RescueTarget.TryGetComponent<HunterController>(out var target) && target.Rescuer == Object) target.Rescuer = null;
            RescueTarget = null; RescueStartedTick = 0;
        }
        private void ReleaseRescuer()
        {
            if (Rescuer != null && Rescuer.IsValid && HasStateAuthority && Rescuer.TryGetComponent<HunterController>(out var hunter)) hunter.CancelRescue();
            Rescuer = null;
        }
        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            if (hasState && HasStateAuthority) { CancelRescue(); ReleaseRescuer(); }
        }

        public string CooperationHint()
        {
            if (HealthRestorationBlocked && IsStanding) return "CAZA SIN AUXILIO · Sin curaciones ni rescates. Cero vida: espectador.";
            if (IsDowned) return $"DERRIBADO · {DownedSeconds:0.0}s · Un aliado puede mantener F para rescatarte.";
            if (IsSpectating) return "ESPECTADOR · Observando un aliado. No puedes combatir. Esc: menú.";
            if (IsRescuing) return $"RESCATANDO · {RescueProgress * 100:0}% · Mantén F sin moverte. El daño interrumpe.";
            return IsStanding && RescueCandidate() != null
                ? $"Mantén F durante {CooperationRules.RescueSeconds:0.#} s para rescatar al aliado."
                : null;
        }
    }
}

using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    [RequireComponent(typeof(MeleeHitbox))]
    public sealed class TrainingEmitter : NetworkBehaviour
    {
        [SerializeField] private CombatDefinition definition;
        [SerializeField] private MeleeHitbox hitbox;
        [SerializeField] private LineRenderer telegraph;
        [Networked] public TrainingAttack Mode { get; private set; }
        [Networked] private int StartedTick { get; set; }
        private int ElapsedTicks => Runner.Tick.Raw - StartedTick;
        private AttackDefinition Attack => definition.GetTrainingAttack(Mode);
        private MaterialPropertyBlock properties;
        public ActionWindow Window => Mode == TrainingAttack.None ? ActionWindow.None : CombatRules.Window(Attack.Timing, ElapsedTicks, Runner.DeltaTime);
        public float SecondsUntilImpact => Mode == TrainingAttack.None ? 0 : Mathf.Max(0, Attack.Timing.Windup - ElapsedTicks * Runner.DeltaTime);
        public bool TryEmit(TrainingAttack mode)
        {
            if (!HasStateAuthority || Runner.GameMode != GameMode.Single || Mode != TrainingAttack.None || definition.GetTrainingAttack(mode) == null) return false;
            Mode = mode;
            StartedTick = Runner.Tick.Raw;
            hitbox.BeginStrike();
            return true;
        }
        public void ResetEmitter() { if (HasStateAuthority) Mode = TrainingAttack.None; }
        public void ResolveTick()
        {
            if (!HasStateAuthority || Mode == TrainingAttack.None) return;
            if (Window == ActionWindow.Active) hitbox.Resolve(Attack);
            if (ElapsedTicks >= CombatRules.TotalTicks(Attack.Timing, Runner.DeltaTime)) Mode = TrainingAttack.None;
        }
        public override void Render()
        {
            telegraph.enabled = Mode != TrainingAttack.None && Window != ActionWindow.Recovery;
            if (!telegraph.enabled) return;
            var attack = Attack;
            float arc = attack.IsArea ? 360 : attack.Arc;
            telegraph.positionCount = 19;
            telegraph.SetPosition(0, Vector3.up * 0.06f);
            for (int i = 0; i <= 16; i++)
                telegraph.SetPosition(i + 1, Quaternion.Euler(0, -arc * 0.5f + arc * i / 16f, 0) * Vector3.forward * attack.Range + Vector3.up * 0.06f);
            telegraph.SetPosition(18, Vector3.up * 0.06f);
            var color = Window == ActionWindow.Active ? Color.white : Mode == TrainingAttack.Parryable ? Color.cyan :
                Mode == TrainingAttack.Normal ? Color.yellow : new Color(1, 0.25f, 0.2f);
            telegraph.startColor = telegraph.endColor = color;
            properties ??= new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", color);
            telegraph.SetPropertyBlock(properties);
        }
    }
}

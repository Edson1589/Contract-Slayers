using UnityEngine;

namespace ContractSlayers
{
    public sealed class HunterCombatVisuals : MonoBehaviour
    {
        [SerializeField] private HunterController hunter;
        [SerializeField] private Transform swordPivot;
        [SerializeField] private Transform shieldPivot;
        [SerializeField] private Renderer actionRing;
        [SerializeField] private AudioSource parryAudio;
        private Quaternion swordRest;
        private Quaternion shieldRest;
        private MaterialPropertyBlock properties;
        private int lastParrySequence = -1;

        private void Awake()
        {
            swordRest = swordPivot.localRotation;
            shieldRest = shieldPivot.localRotation;
            properties = new MaterialPropertyBlock();
        }

        private void LateUpdate()
        {
            if (hunter.Object == null || !hunter.Object.IsValid) return;
            if (AcceptParry(hunter.ParrySequence) && parryAudio != null && parryAudio.clip != null)
                parryAudio.PlayOneShot(parryAudio.clip);
            var action = hunter.Action;
            float swing = 0;
            if (CombatRules.IsAttack(action))
            {
                float elapsed = hunter.VisualElapsedTicks * hunter.Runner.DeltaTime;
                var timing = hunter.Timing;
                swing = hunter.VisualWindow == ActionWindow.Windup ? -Mathf.Clamp01(elapsed / Mathf.Max(0.01f, timing.Windup)) :
                    hunter.VisualWindow == ActionWindow.Active ? Mathf.Lerp(-1, 1, Mathf.Clamp01((elapsed - timing.Windup) / timing.Active)) :
                    1 - CombatRules.RecoveryProgress(timing, hunter.VisualElapsedTicks, hunter.Runner.DeltaTime);
            }
            // Presentation reads simulation state; these pivots never move the KCC root or authorize hits.
            bool overhead = action == HunterAction.Light3 || action == HunterAction.Heavy;
            swordPivot.localRotation = swordRest * (overhead ? Quaternion.Euler(swing * 85, 0, 0) :
                Quaternion.Euler(0, swing * (action == HunterAction.Light2 ? -85 : 85), -25));
            shieldPivot.localRotation = shieldRest * Quaternion.Euler(action == HunterAction.Block ? -25 : 0, 0, 0);
            bool feedback = hunter.HasFeedback;
            actionRing.enabled = action != HunterAction.Ready || feedback;
            Color color = action == HunterAction.Dodge && hunter.VisualWindow == ActionWindow.Active ? Color.cyan : hunter.IsVisuallyParrying ? Color.white : action == HunterAction.Heal ? Color.green :
                action == HunterAction.Heavy ? new Color(1, 0.35f, 0.1f) : action == HunterAction.Block ? Color.blue : Color.yellow;
            if (feedback && hunter.LastOutcome == DamageOutcome.Parried) color = Color.white;
            else if (feedback && (hunter.LastOutcome == DamageOutcome.Hit || hunter.LastOutcome == DamageOutcome.GuardBroken)) color = Color.red;
            properties.SetColor("_BaseColor", color);
            actionRing.SetPropertyBlock(properties);
        }

        public bool AcceptParry(int sequence)
        {
            if (lastParrySequence < 0) { lastParrySequence = sequence; return false; }
            if (sequence <= lastParrySequence) return false;
            lastParrySequence = sequence;
            return true;
        }
    }
}

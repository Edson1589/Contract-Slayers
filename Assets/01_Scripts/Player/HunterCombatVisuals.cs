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
        [SerializeField] private AudioClip lightImpact;
        [SerializeField] private AudioClip finisherImpact;
        [SerializeField] private AudioClip heavyImpact;
        [SerializeField] private Material impactMaterial;
        private Quaternion swordRest;
        private Quaternion shieldRest;
        private MaterialPropertyBlock properties;
        private int lastParrySequence = -1;
        private int lastImpactSequence = -1;
        private ParticleSystem impactParticles;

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
            if (AcceptSequence(ref lastImpactSequence, hunter.ImpactSequence))
                PlayImpact(hunter.Impact, hunter.ImpactPoint);
            var action = hunter.Action;
            float swing = 0;
            if (CombatRules.IsAttack(action))
            {
                float delta = hunter.Runner.DeltaTime;
                int elapsed = hunter.VisualElapsedTicks;
                var timing = hunter.Timing;
                int contact = CombatRules.Ticks(timing.Windup, delta);
                int active = Mathf.Max(1, CombatRules.Ticks(timing.Active, delta));
                swing = hunter.VisualWindow switch
                {
                    ActionWindow.Windup => -Mathf.Sin(Mathf.PI * elapsed / contact),
                    ActionWindow.Active => Mathf.Clamp01((float)(elapsed - contact) / active),
                    _ => 1 - CombatRules.RecoveryProgress(timing, elapsed, delta)
                };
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

        private void PlayImpact(HunterImpact impact, Vector3 point)
        {
            var clip = impact switch
            {
                HunterImpact.Light => lightImpact,
                HunterImpact.Finisher => finisherImpact,
                _ => heavyImpact
            };
            if (parryAudio != null && clip != null)
                parryAudio.PlayOneShot(clip, impact == HunterImpact.Light ? 0.65f : 0.85f);
            if (impactMaterial == null) return;
            if (impactParticles == null)
            {
                var effect = new GameObject("Sword Impact");
                effect.transform.SetParent(transform, false);
                impactParticles = effect.AddComponent<ParticleSystem>();
                impactParticles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = impactParticles.main;
                main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 32;
                var emission = impactParticles.emission;
                emission.enabled = false;
                var shape = impactParticles.shape;
                shape.enabled = false;
                var renderer = impactParticles.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = impactMaterial;
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.lengthScale = 1.6f;
                renderer.velocityScale = 0.12f;
                impactParticles.Play(false);
            }

            bool reducedMotion = UiFeedback.ReducedMotion;
            int count = reducedMotion ? 1 : impact switch
            {
                HunterImpact.PostureBreak => 14,
                HunterImpact.Heavy => 10,
                HunterImpact.Finisher => 6,
                _ => 4
            };
            var towardHunter = (hunter.AimPoint - point).normalized;
            for (int i = 0; i < count; i++)
            {
                impactParticles.Emit(new ParticleSystem.EmitParams
                {
                    position = point + towardHunter * 0.04f,
                    velocity = reducedMotion ? Vector3.zero : (towardHunter + Vector3.up + Random.insideUnitSphere) * 1.8f,
                    startColor = impact == HunterImpact.PostureBreak ? new Color(1, 0.82f, 0.42f) : new Color(1, 0.91f, 0.74f),
                    startSize = impact >= HunterImpact.Heavy ? 0.11f : 0.075f,
                    startLifetime = impact >= HunterImpact.Heavy ? 0.18f : 0.12f
                }, 1);
            }
        }

        public bool AcceptParry(int sequence) => AcceptSequence(ref lastParrySequence, sequence);

        public static bool AcceptSequence(ref int lastSequence, int sequence)
        {
            if (lastSequence < 0) { lastSequence = sequence; return false; }
            if (sequence <= lastSequence) return false;
            lastSequence = sequence;
            return true;
        }
    }
}

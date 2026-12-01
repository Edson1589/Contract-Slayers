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
        private int lastTechniqueSequence = -1;
        private int lastDefenseTick;
        private int lastWaveTick = int.MinValue;
        private bool bastionActive;
        private float nextTrail;
        private ParticleSystem impactParticles;
        private LineRenderer returnMarker;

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
                PlayImpact(hunter.ImpactKind, hunter.ImpactPoint);
            if (hunter.FeedbackTick > lastDefenseTick)
            {
                lastDefenseTick = hunter.FeedbackTick;
                if (hunter.HasFeedback)
                {
                    var outcome = hunter.LastOutcome;
                    bool shield = outcome is DamageOutcome.Blocked or DamageOutcome.Parried or DamageOutcome.GuardBroken;
                    Vector3 point = shield ? shieldPivot.position : hunter.AimPoint;
                    bool specialized = (shield || outcome == DamageOutcome.Hit) &&
                        (AshEffects()?.PlayDefense(point, transform.forward, outcome) == true ||
                         HeathEffects()?.PlayDefense(point, transform.forward, outcome) == true ||
                         MonolithEffects()?.PlayDefense(point, transform.forward, outcome) == true ||
                         CryptEffects()?.PlayDefense(point, transform.forward, outcome) == true ||
                         SovereignEffects()?.PlayDefense(point, transform.forward, outcome) == true);
                    if (shield && !specialized)
                    {
                        bool parried = outcome == DamageOutcome.Parried;
                        EmitTechnique(shieldPivot.position, transform.forward * 1.9f, parried ? Color.white : new Color(.75f, .83f, .96f),
                            .18f, parried ? 8 : 4);
                    }
                }
            }
            DrawTechnique();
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
            else if (action == HunterAction.TechniqueCut)
                swing = 1f - Mathf.Clamp01(hunter.VisualElapsedTicks * hunter.Runner.DeltaTime / .25f);
            // Presentation reads simulation state; these pivots never move the KCC root or authorize hits.
            bool overhead = action == HunterAction.Light3 || action == HunterAction.Heavy;
            swordPivot.localRotation = swordRest * (overhead ? Quaternion.Euler(swing * 85, 0, 0) :
                Quaternion.Euler(0, swing * (action == HunterAction.Light2 ? -85 : 85), -25));
            shieldPivot.localRotation = shieldRest * Quaternion.Euler(action == HunterAction.Block ? -25 : 0, 0, 0);
            bool feedback = hunter.HasFeedback;
            actionRing.enabled = action != HunterAction.Ready || feedback || hunter.AbilityActiveSeconds > 0;
            Color color = action == HunterAction.Dodge && hunter.VisualWindow == ActionWindow.Active ? Color.cyan : hunter.IsVisuallyParrying ? Color.white : action == HunterAction.Heal ? Color.green :
                action == HunterAction.Heavy ? new Color(1, 0.35f, 0.1f) : action == HunterAction.Block ? Color.blue : Color.yellow;
            if (hunter.AbilityActiveSeconds > 0) color = TechniqueColor(hunter.EquippedAbility);
            if (feedback && hunter.LastOutcome == DamageOutcome.Absorbed) color = new Color(.68f, .92f, 1f);
            else if (feedback && hunter.LastOutcome == DamageOutcome.Parried) color = Color.white;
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
            var towardHunter = (hunter.AimPoint - point).normalized;
            if (AshEffects()?.PlayHit(point, towardHunter, impact) == true ||
                HeathEffects()?.PlayHit(point, towardHunter, impact) == true ||
                MonolithEffects()?.PlayHit(point, towardHunter, impact, hunter.ImpactWasWeakPoint) == true ||
                CryptEffects()?.PlayHit(point, towardHunter, impact) == true ||
                SovereignEffects()?.PlayHit(point, towardHunter, impact, hunter.ImpactWasWeakPoint) == true) return;
            if (!EnsureParticles()) return;

            bool reducedMotion = UiFeedback.ReducedMotion;
            int count = reducedMotion ? 1 : impact switch
            {
                HunterImpact.PostureBreak => 14,
                HunterImpact.Heavy => 10,
                HunterImpact.Finisher => 6,
                _ => 4
            };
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

        private BossController ActiveBoss()
        {
            var boss = TrialSession.Active?.Boss;
            return boss != null && boss.Object != null && boss.Object.IsValid && boss.Runner == hunter.Runner ? boss : null;
        }

        private AshGuardianEffects AshEffects()
        {
            var boss = ActiveBoss();
            return boss != null && boss.IsAshGuardian && boss.TryGetComponent<AshGuardianEffects>(out var effects) ? effects : null;
        }

        private HeathFangEffects HeathEffects()
        {
            var boss = ActiveBoss();
            return boss != null && boss.IsBeast && boss.EncounterEnabled && !boss.AttemptFinished &&
                boss.TryGetComponent<BeastVisuals>(out var visuals) ? visuals.Effects : null;
        }

        private MonolithMarkers MonolithEffects()
        {
            var boss = ActiveBoss();
            return boss != null && boss.IsMonolith && boss.EncounterEnabled && !boss.AttemptFinished &&
                boss.TryGetComponent<MonolithMarkers>(out var effects) ? effects : null;
        }

        private CryptMarkers CryptEffects()
        {
            var boss = ActiveBoss();
            return boss != null && boss.IsExecutioner && boss.EncounterEnabled && !boss.AttemptFinished &&
                boss.TryGetComponent<CryptMarkers>(out var effects) ? effects : null;
        }

        private SovereignIndicators SovereignEffects()
        {
            var boss = ActiveBoss();
            return boss != null && boss.IsSovereign && boss.TryGetComponent<SovereignIndicators>(out var effects) ? effects : null;
        }

        private bool EnsureParticles()
        {
            if (impactMaterial == null) return false;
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

            return true;
        }

        private static Color TechniqueColor(ActiveAbility ability) => ability switch
        {
            ActiveAbility.Bastion => new Color(.40f, .74f, 1f),
            ActiveAbility.Aliento or ActiveAbility.Replica => new Color(.47f, 1f, .68f),
            ActiveAbility.Zarpazo => new Color(.78f, .94f, .60f),
            ActiveAbility.Juramento or ActiveAbility.ReturnStep => new Color(.82f, .65f, 1f),
            _ => new Color(1f, .69f, .36f)
        };

        private void DrawTechnique()
        {
            var ability = hunter.EquippedAbility;
            bool active = hunter.AbilityActiveSeconds > 0;
            DrawReturnMarker();
            var color = TechniqueColor(ability);
            if (AcceptSequence(ref lastTechniqueSequence, hunter.TechniqueSequence))
            {
                if (parryAudio != null && lightImpact != null) parryAudio.PlayOneShot(lightImpact, .32f);
                if (ability == ActiveAbility.Corte) EmitSlash(2.4f, color);
                else EmitTechnique(hunter.AimPoint, Vector3.up * 1.2f, color, .24f, 6);
            }
            if (bastionActive && !active && ability == ActiveAbility.Bastion)
            {
                for (int i = 0; i < (UiFeedback.ReducedMotion ? 1 : 6); i++)
                {
                    var outward = Quaternion.Euler(0, i * 60, 0) * transform.forward;
                    EmitTechnique(hunter.AimPoint + outward * .65f, outward * 2f, color, .3f, 1);
                }
            }
            bastionActive = ability == ActiveAbility.Bastion && active;

            if (hunter.JuramentoSwing && hunter.VisualWindow == ActionWindow.Active)
            {
                int strikeTick = hunter.Runner.Tick.Raw - hunter.ActionElapsedTicks;
                if (strikeTick > lastWaveTick)
                {
                    lastWaveTick = strikeTick;
                    EmitSlash(hunter.Combat.GetAttack(hunter.Action).Range + ActiveAbilityState.JuramentoReach(hunter.Tree), color);
                }
            }

            if (ability == ActiveAbility.Zarpazo && active && !UiFeedback.ReducedMotion &&
                hunter.PlanarSpeed > 2 && Time.unscaledTime >= nextTrail)
            {
                nextTrail = Time.unscaledTime + .06f;
                EmitTechnique(hunter.AimPoint - transform.forward * .35f, -transform.forward, color, .22f, 2);
            }
        }

        private void DrawReturnMarker()
        {
            bool show = hunter.HasInputAuthority && hunter.ReturnStepOpen;
            if (show && returnMarker == null)
            {
                var marker = new GameObject("Return Step Marker");
                marker.transform.SetParent(transform, false);
                returnMarker = marker.AddComponent<LineRenderer>();
                returnMarker.sharedMaterial = actionRing.sharedMaterial;
                returnMarker.useWorldSpace = false;
                returnMarker.loop = true;
                returnMarker.widthMultiplier = .065f;
                returnMarker.positionCount = 16;
                for (int i = 0; i < returnMarker.positionCount; i++)
                {
                    float angle = i * (Mathf.PI * 2 / returnMarker.positionCount);
                    float radius = i % 4 == 0 ? .68f : .50f;
                    returnMarker.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius));
                }
                properties.SetColor("_BaseColor", TechniqueColor(ActiveAbility.ReturnStep));
                returnMarker.SetPropertyBlock(properties);
            }
            if (returnMarker == null) return;
            returnMarker.enabled = show;
            if (show) returnMarker.transform.SetPositionAndRotation(hunter.ReturnStepAnchor + Vector3.up * .09f,
                Quaternion.identity);
        }

        private void EmitSlash(float reach, Color color)
        {
            if (UiFeedback.ReducedMotion)
            {
                EmitTechnique(hunter.AimPoint + transform.forward * reach * .7f, Vector3.zero, color, .18f, 2);
                return;
            }
            for (int i = -4; i <= 4; i++)
            {
                var radial = Quaternion.Euler(0, i * 13.75f, 0) * transform.forward;
                EmitTechnique(hunter.AimPoint + radial * (reach * .30f), radial * (reach * 3.3f), color, .20f, 2);
            }
        }

        private void EmitTechnique(Vector3 position, Vector3 velocity, Color color, float seconds, int count)
        {
            if (!EnsureParticles()) return;
            impactParticles.Emit(new ParticleSystem.EmitParams
            {
                position = position,
                velocity = UiFeedback.ReducedMotion ? Vector3.zero : velocity,
                startColor = color,
                startSize = .13f,
                startLifetime = seconds
            }, UiFeedback.ReducedMotion ? 1 : count);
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

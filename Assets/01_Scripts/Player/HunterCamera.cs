using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ContractSlayers
{
    public sealed class HunterCamera : MonoBehaviour
    {
        [SerializeField] private HunterInput input;
        [SerializeField] private CinemachineCamera virtualCamera;
        [SerializeField] private CinemachineBrain brain;
        [SerializeField] private Transform pivot;
        [SerializeField] private Transform lockTarget;
        [SerializeField] private LayerMask obstructionMask = 1;
        [SerializeField, Min(0.01f)] private float sensitivity = 0.12f;
        [SerializeField, Min(0.01f)] private float verticalSensitivity = 0.12f;
        [SerializeField] private bool invertY;
        [SerializeField, Min(1)] private float lockRange = 25f;
        [SerializeField, Min(0.1f)] private float rotationSmoothing = 10f;
        private HunterController hunter;
        private HunterController viewedHunter;
        public HunterController SpectatedHunter => hunter != null && hunter.IsSpectating ? viewedHunter : null;
        private float yaw;
        private float pitch = 15f;
        private int lastImpactSequence = -1;
        private int lastParrySequence = -1;
        private int lastAshImpactTick;
        private int lastMonolithImpactTick;
        private BossController ashGuardian;
        private BossController monolith;
        private SovereignIndicators sovereign;
        private UniversalAdditionalCameraData sovereignCamera;
        private LayerMask previousVolumeMask;
        private bool previousPostProcessing;
        private int lastSovereignCue;
        private float shakeStarted;
        private float shakeStrength;
        private float shakeDuration;
        public bool IsLocked { get; private set; }
        public float Yaw => pivot.eulerAngles.y;
        public float Sensitivity { get => sensitivity; set => sensitivity = Mathf.Clamp(value, 0.01f, 1f); }
        public float VerticalSensitivity { get => verticalSensitivity; set => verticalSensitivity = Mathf.Clamp(value, 0.01f, 1f); }
        public bool InvertY { get => invertY; set => invertY = value; }
        internal event System.Action<Camera, LayerMask> ViewUpdated;

        public void SetLockTarget(Transform target)
        {
            lockTarget = target;
            IsLocked = false;
            var boss = target != null ? target.GetComponentInParent<BossController>() : null;
            ashGuardian = boss != null && boss.IsAshGuardian ? boss : null;
            monolith = boss != null && boss.IsMonolith ? boss : null;
            var nextSovereign = boss != null && boss.IsSovereign ? boss.GetComponent<SovereignIndicators>() : null;
            if (sovereign != nextSovereign)
            {
                UpdateSovereignPost(false);
                sovereign = nextSovereign;
                lastSovereignCue = 0;
            }
            lastAshImpactTick = 0;
            lastMonolithImpactTick = 0;
        }

        public void Bind(HunterController localHunter)
        {
            if (localHunter != null && !localHunter.HasInputAuthority) return;
            hunter = localHunter;
            viewedHunter = localHunter;
            lastImpactSequence = lastParrySequence = -1;
            shakeStrength = 0;
            input.CombatBlocked = false;
            IsLocked = false;
            if (hunter == null) return;
            yaw = hunter.transform.eulerAngles.y;
            pitch = 15f;
            pivot.SetPositionAndRotation(hunter.transform.position + Vector3.up * 1.4f, Quaternion.Euler(pitch, yaw, 0));
            virtualCamera.PreviousStateIsValid = false;
        }

        private bool CanLock()
        {
            if (viewedHunter == null || lockTarget == null) return false;
            var origin = viewedHunter.transform.position + Vector3.up * 1.4f;
            var offset = lockTarget.position - origin;
            return offset.sqrMagnitude <= lockRange * lockRange &&
                (!Physics.Raycast(origin, offset.normalized, out var hit, offset.magnitude, obstructionMask, QueryTriggerInteraction.Ignore) ||
                 hit.collider.transform.root == lockTarget.root);
        }

        private void LateUpdate()
        {
            UpdateSovereignPost(hunter != null && sovereign != null && sovereign.HasCameraBloom && !UiFeedback.ReducedMotion);
            if (hunter != null)
            {
                input.CombatBlocked = !hunter.IsStanding;
                var desired = hunter;
                if (hunter.IsSpectating)
                {
                    if (viewedHunter != null && viewedHunter != hunter && viewedHunter.Object.IsValid && viewedHunter.IsStanding) desired = viewedHunter;
                    else foreach (var player in hunter.Runner.ActivePlayers)
                        if (hunter.Runner.TryGetPlayerObject(player, out var obj) && obj.TryGetComponent<HunterController>(out var ally) && ally.IsStanding)
                        { desired = ally; break; }
                }
                if (viewedHunter != desired) { viewedHunter = desired; IsLocked = false; virtualCamera.PreviousStateIsValid = false; }
                if (!hunter.IsStanding) IsLocked = false;
                else if (input.LockPressed) IsLocked = !IsLocked && CanLock();
                if (IsLocked && !CanLock()) IsLocked = false;
                pivot.position = viewedHunter.transform.position + Vector3.up * 1.4f;
                if (IsLocked)
                {
                    var direction = lockTarget.position - pivot.position;
                    yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                    pitch = Mathf.Clamp(-Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg, -35f, 65f);
                }
                else if (input.GameplayEnabled)
                {
                    var look = Vector2.Scale(input.Look, new Vector2(sensitivity, verticalSensitivity));
                    // Mouse delta is already per-frame; multiplying by deltaTime makes sensitivity FPS-dependent.
                    yaw = Mathf.Repeat(yaw + look.x, 360f);
                    pitch = Mathf.Clamp(pitch + look.y * (invertY ? 1f : -1f), -35f, 65f);
                }
                pivot.rotation = Quaternion.Slerp(pivot.rotation, Quaternion.Euler(pitch, yaw, 0f),
                    1f - Mathf.Exp(-rotationSmoothing * Time.deltaTime));
                ApplyImpactShake();
            }
            // KCC renders in Fusion's Update; evaluate Cinemachine after the rendered target and local pivot.
            brain.ManualUpdate();
            ViewUpdated?.Invoke(brain.OutputCamera, obstructionMask);
        }

        private void OnDisable() => UpdateSovereignPost(false);

        private void UpdateSovereignPost(bool enabled)
        {
            if (enabled && sovereignCamera == null)
            {
                var camera = brain.GetComponent<Camera>();
                if (camera == null) return;
                sovereignCamera = camera.GetUniversalAdditionalCameraData();
                previousVolumeMask = sovereignCamera.volumeLayerMask;
                previousPostProcessing = sovereignCamera.renderPostProcessing;
                sovereignCamera.volumeLayerMask = previousVolumeMask.value | (1 << LayerMask.NameToLayer("TransparentFX"));
                sovereignCamera.renderPostProcessing = true;
            }
            else if (!enabled && sovereignCamera != null)
            {
                sovereignCamera.volumeLayerMask = previousVolumeMask;
                sovereignCamera.renderPostProcessing = previousPostProcessing;
                sovereignCamera = null;
            }
        }

        private void ApplyImpactShake()
        {
            bool newImpact = HunterCombatVisuals.AcceptSequence(ref lastImpactSequence, hunter.ImpactSequence);
            bool parry = HunterCombatVisuals.AcceptSequence(ref lastParrySequence, hunter.ParrySequence);
            if (UiFeedback.ReducedMotion || viewedHunter != hunter || !hunter.IsStanding)
            {
                shakeStrength = 0;
                return;
            }
            bool strongImpact = newImpact && hunter.ImpactKind >= HunterImpact.Heavy;
            if (newImpact)
            {
                switch (hunter.ImpactKind)
                {
                    case HunterImpact.PostureBreak: Shake(.085f, .14f); break;
                    case HunterImpact.Heavy: Shake(.065f, .13f); break;
                    case HunterImpact.Finisher: Shake(.033f, .10f); break;
                    default: Shake(.017f, .085f); break;
                }
            }
            if (parry && !strongImpact) Shake(.032f);
            if (ashGuardian != null && ashGuardian.Object != null && ashGuardian.Object.IsValid &&
                ashGuardian.AshHeavyImpactTick > lastAshImpactTick && ashGuardian.AshRenderTick >= ashGuardian.AshHeavyImpactTick)
            {
                lastAshImpactTick = ashGuardian.AshHeavyImpactTick;
                float distance = Vector3.Distance(pivot.position, ashGuardian.AimPoint);
                if (!parry && !strongImpact && distance < 12 &&
                    ashGuardian.AshRenderTick - lastAshImpactTick <= CombatRules.Ticks(.15f, ashGuardian.Runner.DeltaTime))
                    Shake(.057f * (1 - distance / 12));
            }
            if (monolith != null && monolith.Object != null && monolith.Object.IsValid && monolith.EncounterEnabled &&
                !monolith.AttemptFinished && monolith.Pattern == BossPattern.DoubleSlam && monolith.VisualState == BossState.Attacking)
            {
                float delta = monolith.Runner.DeltaTime;
                int contact = CombatRules.Ticks(monolith.Attack.Timing.Windup, delta);
                int stamp = monolith.StartedTick + contact;
                int age = monolith.VisualElapsedTicks - contact;
                if (MonolithMarkers.AcceptEvent(stamp, age * delta, .14f, ref lastMonolithImpactTick))
                {
                    float strength = (monolith.Step == 0 ? .041f : .066f) *
                        Mathf.Clamp01(1 - Vector3.Distance(pivot.position, monolith.MotionDestination) / 10);
                    if (strength > 0 && !parry && !strongImpact) Shake(strength);
                }
            }
            if (sovereign != null && sovereign.TakeCameraPulse(pivot.position, ref lastSovereignCue, out float ruinStrength) &&
                !parry && !strongImpact) Shake(ruinStrength);
            if (shakeStrength <= 0) return;
            float progress = (Time.unscaledTime - shakeStarted) / shakeDuration;
            if (progress >= 1) return;
            float weight = (1 - progress) * shakeStrength;
            pivot.position += pivot.right * (Mathf.Sin(progress * 4 * Mathf.PI) * weight) +
                pivot.up * (Mathf.Sin(progress * 2 * Mathf.PI) * weight * .22f);
        }

        private void Shake(float strength, float duration = .14f)
        {
            shakeStarted = Time.unscaledTime;
            shakeStrength = strength;
            shakeDuration = duration;
        }
    }
}

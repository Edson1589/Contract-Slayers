using Fusion;
using Fusion.Addons.SimpleKCC;
using UnityEngine;

namespace ContractSlayers
{
    [RequireComponent(typeof(NetworkObject), typeof(SimpleKCC))]
    public sealed class HunterController : NetworkBehaviour
    {
        [SerializeField] private HunterDefinition definition;
        [SerializeField] private SimpleKCC kcc;
        [SerializeField] private Animator animator;
        [Networked] public float Health { get; private set; }
        [Networked] public float Stamina { get; private set; }
        [Networked] public NetworkBool IsSprinting { get; private set; }
        [Networked] public AttemptPhase Phase { get; private set; }
        [Networked] private TickTimer RegenerationTimer { get; set; }
        [Networked] private NetworkBool SprintExhausted { get; set; }
        [Networked] private Vector3 SpawnPosition { get; set; }
        [Networked] private float SpawnYaw { get; set; }
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int PlaybackId = Animator.StringToHash("PlaybackSpeed");
        public HunterDefinition Definition => definition;

        public override void Spawned()
        {
            animator.applyRootMotion = false;
            if (HasStateAuthority)
            {
                SpawnPosition = transform.position;
                SpawnYaw = transform.eulerAngles.y;
                ResetHunter();
                Phase = AttemptPhase.Preparation;
            }
        }

        public override void FixedUpdateNetwork()
        {
            // Single-player is authoritative. Remote intent can use this same server simulation later.
            if (!HasStateAuthority) return;
            if (!GetInput(out HunterNetworkInput input)) input = default;
            if (input.Presses.IsSet(HunterButton.Reset))
            {
                ResetHunter();
                kcc.Move(Vector3.zero);
                return;
            }
            if (!HunterResourceRules.IsFinite(input.CameraYaw) ||
                !HunterResourceRules.IsFinite(input.Move.x) || !HunterResourceRules.IsFinite(input.Move.y))
                input = default;
            var move = Vector2.ClampMagnitude(input.Move, 1f);
            var direction = Quaternion.Euler(0f, input.CameraYaw, 0f) * new Vector3(move.x, 0f, move.y);
            bool sprintHeld = input.Buttons.IsSet(HunterButton.Sprint);
            if (!sprintHeld) SprintExhausted = false;
            IsSprinting = false;
            if (sprintHeld && move.sqrMagnitude > 0.01f && !SprintExhausted)
            {
                float remaining = Stamina;
                if (HunterResourceRules.TrySpend(ref remaining, definition.SprintCostPerSecond * Runner.DeltaTime))
                {
                    Stamina = remaining;
                    RegenerationTimer = TickTimer.CreateFromSeconds(Runner, definition.RegenerationDelay);
                    IsSprinting = true;
                }
                else SprintExhausted = true;
            }
            if (!IsSprinting && RegenerationTimer.ExpiredOrNotRunning(Runner))
                Stamina = HunterResourceRules.Regenerate(Stamina, definition.MaxStamina, definition.StaminaRegeneration, Runner.DeltaTime);
            if (direction.sqrMagnitude > 0.001f)
            {
                float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                float facing = Mathf.MoveTowardsAngle(kcc.GetLookRotation().y, yaw, definition.TurnSpeed * Runner.DeltaTime);
                kcc.SetLookRotation(0f, facing);
            }
            kcc.Move(direction * (IsSprinting ? definition.SprintSpeed : definition.WalkSpeed));
        }

        private void ResetHunter()
        {
            Health = definition.MaxHealth;
            Stamina = definition.MaxStamina;
            IsSprinting = false;
            SprintExhausted = false;
            RegenerationTimer = TickTimer.None;
            kcc.SetPosition(SpawnPosition);
            kcc.SetLookRotation(0f, SpawnYaw);
            kcc.ResetVelocity();
        }

        public override void Render()
        {
            float speed = new Vector2(kcc.RealVelocity.x, kcc.RealVelocity.z).magnitude;
            animator.SetFloat(SpeedId, speed, 0.12f, Time.deltaTime);
            // shortcut: Walk also presents sprinting, replace when the run clip is supplied.
            animator.SetFloat(PlaybackId, Mathf.Clamp(speed / definition.WalkAnimationSpeed, 0.3f, 2.5f));
        }
    }
}

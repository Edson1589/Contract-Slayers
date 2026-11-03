using UnityEngine;

namespace ContractSlayers
{
    [CreateAssetMenu(menuName = "Contract Slayers/Hunter Definition")]
    public sealed class HunterDefinition : ScriptableObject
    {
        [Min(1)] public float MaxHealth = 100f;
        [Min(1)] public float MaxStamina = 100f;
        [Min(0)] public float StaminaRegeneration = 25f;
        [Min(0)] public float RegenerationDelay = 0.8f;
        [Min(0.1f)] public float WalkSpeed = 3f;
        [Min(0.1f)] public float SprintSpeed = 5.5f;
        [Min(0.1f)] public float SprintCostPerSecond = 20f;
        [Min(1)] public float TurnSpeed = 540f;
        [Min(0.1f)] public float WalkAnimationSpeed = 3f;
        [Min(0.1f)] public float RescueRange = 3f;
    }
}

using UnityEngine;

namespace ContractSlayers
{
    [CreateAssetMenu(menuName = "Contract Slayers/Hunter Definition")]
    public sealed class HunterDefinition : ScriptableObject
    {
        [Min(1)] public float MaxHealth = 100f;
        [Min(1)] public float MaxStamina = 120f;
        [Min(0)] public float StaminaRegeneration = 30f;
        [Min(0)] public float RegenerationDelay = 0.45f;
        [Min(0.1f)] public float WalkSpeed = 4.05f;
        [Min(0.1f)] public float SprintSpeed = 6.75f;
        [Min(0.1f)] public float SprintCostPerSecond = 11f;
        [Min(1)] public float TurnSpeed = 600f;
        [Min(0.1f)] public float WalkAnimationSpeed = 3f;
        [Min(0.1f)] public float RescueRange = 3f;
    }
}

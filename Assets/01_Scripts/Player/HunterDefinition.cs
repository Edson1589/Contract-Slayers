using System;
using UnityEngine;

namespace ContractSlayers
{
    [CreateAssetMenu(menuName = "Contract Slayers/Hunter Definition")]
    public sealed class HunterDefinition : ScriptableObject
    {
        [Min(1)] public float MaxHealth = 200f;
        [Min(1)] public float MaxStamina = 200f;
        [Min(0)] public float StaminaRegeneration = 36f;
        [Min(0)] public float RegenerationDelay = .30f;
        [Min(0.1f)] public float WalkSpeed = 4.95f;
        [Min(0.1f)] public float SprintSpeed = 8.50f;
        [Min(0.1f)] public float SprintCostPerSecond = 8f;
        [Min(0)] public float SprintStartStamina = 5f;
        [Min(1)] public float MoveAcceleration = 75f;
        [Min(1)] public float MoveDeceleration = 96f;
        [Min(1)] public float TurnSpeed = 825f;
        [Min(0.1f)] public float WalkAnimationSpeed = 3f;
        [Min(0.1f)] public float SprintAnimationSpeed = 6.75f;
        [Min(0.1f)] public float RescueRange = 3f;
        public TechniqueDefinition[] Techniques = Array.Empty<TechniqueDefinition>();

        public TechniqueDefinition GetTechnique(HunterTechnique technique)
        {
            if (technique == HunterTechnique.None) return null;
            foreach (var entry in Techniques)
                if (entry != null && entry.Technique == technique) return entry;
            return null;
        }
    }
}

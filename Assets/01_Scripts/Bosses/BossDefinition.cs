using UnityEngine;

namespace ContractSlayers
{
    [CreateAssetMenu(menuName = "Contract Slayers/Boss Definition")]
    public sealed class BossDefinition : ScriptableObject
    {
        public string DisplayName = "Objetivo de prueba";
        [Min(1)] public float MaxHealth = 1000f;
        [Min(1)] public float MaxPosture = 100f;
    }
}

using UnityEngine;

namespace ContractSlayers
{
    [CreateAssetMenu(menuName = "Contract Slayers/Contract Definition")]
    public sealed class ContractDefinition : ScriptableObject
    {
        public string DisplayName = "Prueba del cazador";
        public BossDefinition Boss;
        public string ArenaScenePath = "Assets/00_Scenes/Arenas/TestArena.unity";
    }
}

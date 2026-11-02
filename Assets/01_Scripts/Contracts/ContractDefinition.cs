using UnityEngine;
using Fusion;

namespace ContractSlayers
{
    [CreateAssetMenu(menuName = "Contract Slayers/Contract Definition")]
    public sealed class ContractDefinition : ScriptableObject
    {
        public string DisplayName = "Prueba del cazador";
        public BossDefinition Boss;
        public string ArenaScenePath = "Assets/00_Scenes/Arenas/TestArena.unity";
        public string Id = "";
        public string Difficulty = "Normal";
        public string ArenaDisplayName = "Patio de las cenizas";
        public NetworkObject EncounterPrefab;
        public int PhaseCount = 2;
        public bool AvailableFromStart = true;
        public string Requirements = "Sin requisitos; disponible desde el inicio.";
        public string Conditions = "Ninguna";
        [Min(0)] public int ExpectedCoins = 100;
        [Min(0)] public int ExpectedIron = 2;
        [Min(0)] public int ExpectedExperience = 100;
        public bool IsAvailable => !string.IsNullOrWhiteSpace(Id) && Boss != null && EncounterPrefab != null &&
            !string.IsNullOrWhiteSpace(ArenaScenePath) && Difficulty == "Normal" && PhaseCount == 2 && AvailableFromStart;
        public string ExpectedReward => $"{ExpectedCoins} monedas · {ExpectedIron} fragmentos de hierro · {ExpectedExperience} XP";
    }
}

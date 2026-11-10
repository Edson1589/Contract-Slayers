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
        [Min(0)] public int ExpectedFangs;
        [Min(0)] public int ExpectedCores;
        [Min(0)] public int ExpectedExperience = 100;
        public int BossNumber = 1;
        public int DifficultyIndex;
        public bool IsAshGuardian => BossNumber == 1;
        public bool IsAvailable => !string.IsNullOrWhiteSpace(Id) && Boss != null && EncounterPrefab != null &&
            (!IsAshGuardian || DifficultyIndex == 0) &&
            !string.IsNullOrWhiteSpace(ArenaScenePath) && PhaseCount == 2 && DifficultyIndex >= 0 && DifficultyIndex <= 2 &&
            CampaignRules.TryContract(Id, out int boss, out int difficulty) && boss == BossNumber && difficulty == DifficultyIndex;
        public string ExpectedReward => RewardFor(EncounterCondition.None);
        public string RewardFor(EncounterCondition condition) => $"{EncounterConditionRules.Coins(ExpectedCoins, DifficultyIndex, condition)} monedas · " + (ExpectedIron > 0 ? $"{ExpectedIron} fragmentos de hierro" :
            ExpectedFangs > 0 ? $"{ExpectedFangs} colmillos endurecidos" : $"{ExpectedCores} núcleos de piedra") + $" · {ExpectedExperience} XP";
    }
}

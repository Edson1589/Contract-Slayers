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
        [Min(0)] public int ExpectedCoins = 120;
        [Min(0)] public int ExpectedGuildFragments = 1;
        [Min(0)] public int ExpectedCryptSteel;
        [Min(0)] public int ExpectedRuinShards;
        [Min(0)] public int ExpectedIron = 2;
        [Min(0)] public int ExpectedFangs;
        [Min(0)] public int ExpectedCores;
        [Min(0)] public int ExpectedExperience;
        public int BossNumber = 1;
        public int DifficultyIndex;
        public bool IsAshGuardian => BossNumber == 1;
        public bool IsAvailable => !string.IsNullOrWhiteSpace(Id) && Boss != null && EncounterPrefab != null &&
            !string.IsNullOrWhiteSpace(ArenaScenePath) && PhaseCount >= 2 && PhaseCount <= 3 && DifficultyIndex == 0 &&
            CampaignRules.TryContract(Id, out int boss, out int difficulty) && boss == BossNumber && difficulty == DifficultyIndex;
        public string ExpectedReward => RewardFor(EncounterCondition.None);
        public string RewardFor(EncounterCondition condition) => $"{ExpectedCoins} monedas · {ExpectedGuildFragments} fragmento de gremio · 2 {HuntResultRules.Materials[BossNumber - 1]}";
    }
}

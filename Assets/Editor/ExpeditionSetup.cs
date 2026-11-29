using UnityEditor;

namespace ContractSlayers.Editor
{
    public static class ExpeditionSetup
    {
        public const string MenuPath = TrialSession.MenuScenePath;
        public const string RefugePath = TrialSession.RefugeScenePath;
        public const string ArenaPath = "Assets/00_Scenes/Arenas/AshGuardianArena.unity";
        public const string SystemsPath = "Assets/02_Prefabs/UI/ExpeditionSystems.prefab";
        public const string ContractPath = "Assets/09_Data/Contracts/AshGuardianNormal.asset";

        [MenuItem("Contract Slayers/Validate Phase 4 (Edit Mode)")]
        public static void Validate() => ExpeditionRuleChecks.Run();
    }
}

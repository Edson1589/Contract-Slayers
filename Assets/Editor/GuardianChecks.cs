using UnityEditor;

namespace ContractSlayers.Editor
{
    public static class GuardianChecks
    {
        [MenuItem("Contract Slayers/Validate Phase 10 (Edit Mode)")]
        public static void Run() => Phase4BChecks.Run();
    }
}

using UnityEditor;

namespace ContractSlayers.Editor
{
    public static class FinalBossChecks
    {
        [MenuItem("Contract Slayers/Validate Final Encounters (Edit Mode)")]
        public static void Run()
        {
            Phase4BChecks.Run();
            Phase4CChecks.Run();
        }
    }
}

using UnityEditor;

namespace ContractSlayers.Editor
{
    public static class CampaignChecks
    {
        [MenuItem("Contract Slayers/Validate Campaign Progression (Edit Mode)")]
        public static void Run()
        {
            Phase2AChecks.Run();
            Phase2BChecks.Run();
        }
    }
}

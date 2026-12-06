using System;
using UnityEngine;

namespace ContractSlayers
{
    public enum HuntRank { Locked, Apprentice, Hunter, Veteran, Master }

    [Flags]
    public enum HuntMerit { None = 0, NoDamage = 1, NoHealing = 2, Identity = 4, FastTime = 8 }

    public static class HuntMasteryRules
    {
        public const string FastTimeId = "fast-time";
        public const int VeteranVictories = 3, VeteranMerits = 1;
        public const int MasterVictories = 5, MasterMerits = 2;
        private static readonly int[] FastTimes = { 330, 360, 390, 390, 480 };
        private static readonly string[] IdentityIds = { "perfect-guard", "trajectory-hunter", "between-waves", "crypt-step", "siege-end" };

        public static int FastTimeLimit(int boss) => FastTimes[boss - 1];
        public static string IdentityId(int boss) => IdentityIds[boss - 1];

        public static bool IsFastVictory(RewardReceipt receipt, int boss)
        {
            int limit = FastTimeLimit(boss);
            // Converting ticks with Fusion's float delta can round an exact limit upward.
            return receipt.Result == AttemptPhase.Victory && receipt.Eligible && receipt.FeatEligible && receipt.Seconds > 0 &&
                (receipt.Seconds <= limit || Mathf.Approximately(receipt.Seconds, limit));
        }

        public static bool CompletedIdentity(int boss, HuntMetrics metrics) => boss switch
        {
            1 => metrics.ThrustParries >= 2,
            2 => metrics.ChargeCounterattacks >= 2,
            3 => metrics.PairedWaves > 0,
            4 => metrics.CryptPunishes > 0,
            5 => metrics.RoyalRecoveryMask == 3,
            _ => false
        };

        public static HuntMerit Merits(PlayerProfile profile, int boss)
        {
            string bossId = CampaignRules.BossIds[boss - 1];
            var merits = HuntMerit.None;
            if (HuntResultRules.HasAchievement(profile, bossId, "no-damage")) merits |= HuntMerit.NoDamage;
            if (HuntResultRules.HasAchievement(profile, bossId, "no-healing")) merits |= HuntMerit.NoHealing;
            if (HuntResultRules.HasAchievement(profile, bossId, IdentityId(boss))) merits |= HuntMerit.Identity;
            if (HuntResultRules.HasAchievement(profile, bossId, FastTimeId)) merits |= HuntMerit.FastTime;
            return merits;
        }

        public static HuntRank Rank(PlayerProfile profile, int boss)
        {
            int victories = profile.Hunts.Find(hunt => hunt.BossId == CampaignRules.BossIds[boss - 1])?.Victories ?? 0;
            if (victories == 0)
                return CampaignRules.Eligible(profile, CampaignRules.ContractId(boss, 0)) ? HuntRank.Apprentice : HuntRank.Locked;

            int merits = CampaignRules.CountBits((int)Merits(profile, boss));
            if (victories >= MasterVictories && merits >= MasterMerits) return HuntRank.Master;
            if (victories >= VeteranVictories && merits >= VeteranMerits) return HuntRank.Veteran;
            return HuntRank.Hunter;
        }
    }
}

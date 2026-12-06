using System;
using Fusion;

namespace ContractSlayers
{
    [Flags]
    public enum HuntEligibilityFailure
    {
        None = 0, ContributionWindow = 1, BaseMinimum = 2, Presence = 4,
        Falls = 8, PhaseContribution = 16, FeatMinimum = 32, Standing = 64
    }

    [Serializable]
    public struct HuntMetrics : INetworkStruct
    {
        public float Damage, Posture, LifeLost, HealingReceived;
        public int Flasks, Falls, Rescues, Phases, PhaseContributions;
        public int Contributions, FirstContributionTick, LastContributionTick;
        public int Parries, ThrustParries, Evasions, CoreHits;
        public int LastParrySequence, LastEvasionSequence, LastCoreSequence;
        public int ChargeCounterattacks, LastCounteredCharge;
        public int WaveSequence, WavePulseMask, FirstWaveDodgeTick, PairedWaves;
        public int CryptEvasionSequence, CryptPunishes;
        public int RoyalRecoveryMask;

        public void PunishRoyal(BossPattern pattern)
        {
            if (pattern == BossPattern.RoyalWaveChain) RoyalRecoveryMask |= 1;
            if (pattern == BossPattern.RoyalAreaChain) RoyalRecoveryMask |= 2;
        }

        public void EvadeWave(int sequence, int pulse, int dodgeTick)
        {
            if (sequence <= 0 || pulse < 0 || pulse > 1) return;
            if (WaveSequence != sequence) { WaveSequence = sequence; WavePulseMask = 0; FirstWaveDodgeTick = 0; }
            if (pulse == 0) { FirstWaveDodgeTick = dodgeTick; WavePulseMask |= 1; }
            else if (WavePulseMask == 1 && dodgeTick != FirstWaveDodgeTick) { WavePulseMask = 3; PairedWaves++; }
        }

        public void PunishCrypt(int sequence)
        {
            if (sequence <= 0 || CryptEvasionSequence != sequence) return;
            CryptPunishes++; CryptEvasionSequence = 0;
        }

        public void CounterCharge(int charge)
        {
            if (charge <= 0 || charge <= LastCounteredCharge) return;
            LastCounteredCharge = charge;
            ChargeCounterattacks++;
        }

        public void Contribute(float damage, float posture, int tick, int phase, bool rescue = false)
        {
            Damage += damage; Posture += posture;
            if (rescue) Rescues++;
            if (damage <= 0 && posture <= 0 && !rescue) return;
            if (Contributions == 0) FirstContributionTick = tick;
            LastContributionTick = tick;
            Contributions++;
            PhaseContributions |= 1 << (phase - 1);
        }

        public bool IsValid => Finite(Damage) && Finite(Posture) && Finite(LifeLost) && Finite(HealingReceived) &&
            Flasks >= 0 && Falls >= 0 && Rescues >= 0 && Contributions >= 0 && Parries >= 0 && ThrustParries >= 0 &&
            ThrustParries <= Parries && Evasions >= 0 && CoreHits >= 0 && ChargeCounterattacks >= 0 && ChargeCounterattacks <= Evasions &&
            LastCounteredCharge >= 0 && (ChargeCounterattacks == 0) == (LastCounteredCharge == 0) && Phases >= 0 && Phases <= 7 &&
            PhaseContributions >= 0 && (PhaseContributions & ~Phases) == 0 && LastContributionTick >= FirstContributionTick &&
            WaveSequence >= 0 && (WavePulseMask == 0 || WavePulseMask == 1 || WavePulseMask == 3) && PairedWaves >= 0 &&
            PairedWaves <= Evasions / 2 && CryptEvasionSequence >= 0 && CryptPunishes >= 0 && CryptPunishes <= Evasions &&
            RoyalRecoveryMask >= 0 && RoyalRecoveryMask <= 3;
        private static bool Finite(float value) => HunterResourceRules.IsFinite(value) && value >= 0;
    }

    [Serializable]
    public sealed class HuntRecord
    {
        public string BossId;
        public int Victories, Defeats;
        public int NoDamageWins, NoHealingWins;
        public float[] BestSeconds = new float[4];
    }

    public struct HuntResultMessage : INetworkStruct
    {
        public NetworkString<_32> Owner, Attempt;
        public int Boss, GroupSize;
        public AttemptPhase Result;
        public HuntMetrics Metrics;
        public float Seconds;
        public NetworkBool Eligible;
        public NetworkBool FeatEligible;
        public HuntEligibilityFailure EligibilityFailures;
        public long ConfirmedAt;

        public static HuntResultMessage From(RewardReceipt receipt) => new HuntResultMessage
        {
            Owner = receipt.OwnerId, Attempt = receipt.AttemptId, Boss = Array.IndexOf(CampaignRules.BossIds, receipt.BossId) + 1,
            GroupSize = receipt.InitialGroupSize, Result = receipt.Result, Metrics = receipt.Metrics, Seconds = receipt.Seconds,
            Eligible = receipt.Eligible, FeatEligible = receipt.FeatEligible,
            EligibilityFailures = receipt.EligibilityFailures, ConfirmedAt = receipt.ConfirmedAt
        };
        public RewardReceipt Receipt()
        {
            if (Boss < 1 || Boss > 5) return null;
            var receipt = HuntResultRules.Create(Owner.ToString(), Attempt.ToString(), Boss, Result, Metrics, GroupSize, Seconds, Eligible);
            receipt.ConfirmedAt = ConfirmedAt;
            receipt.FeatEligible = FeatEligible;
            receipt.EligibilityFailures = EligibilityFailures;
            return receipt;
        }
    }

    public static class HuntResultRules
    {
        public static readonly int[] Coins = { 120, 150, 175, 200, 250 };
        public static readonly string[] Materials = { "Hierros de ceniza", "Colmillos endurecidos", "Núcleos de piedra", "Aceros de cripta", "Esquirlas de la ruina" };
        public static readonly string[] PmAchievementIds = { "first-victory", "three-victories", "ten-victories", "no-healing", "no-damage" };

        public static int AchievementPm(string id) => id switch
        {
            "first-victory" => 2,
            "three-victories" or "ten-victories" or "no-healing" or "no-damage" => 1,
            _ => 0
        };

        public static bool HasAchievement(PlayerProfile profile, string bossId, string achievement) =>
            profile.Achievements.Contains(bossId + ":" + achievement);

        public static int EarnedPm(PlayerProfile profile, string bossId)
        {
            int points = 0;
            foreach (string achievement in PmAchievementIds)
                if (HasAchievement(profile, bossId, achievement)) points += AchievementPm(achievement);
            return points;
        }

        private static bool MeetsCombatMinimum(HuntMetrics metrics, float health, float posture) =>
            metrics.Damage * 50 >= health || metrics.Posture * 20 >= posture;
        public static HuntEligibilityFailure ParticipationFailures(HuntMetrics metrics, int size, float health, float posture, float delta)
        {
            if (size == 1) return HuntEligibilityFailure.None;
            var failures = HuntEligibilityFailure.None;
            if (metrics.Contributions < 2 || metrics.LastContributionTick - metrics.FirstContributionTick < CombatRules.Ticks(2, delta))
                failures |= HuntEligibilityFailure.ContributionWindow;
            if (!MeetsCombatMinimum(metrics, health, posture) && metrics.Rescues <= 0)
                failures |= HuntEligibilityFailure.BaseMinimum;
            return failures;
        }

        public static bool Participated(HuntMetrics metrics, int size, float health, float posture, float delta) =>
            ParticipationFailures(metrics, size, health, posture, delta) == HuntEligibilityFailure.None;

        public static HuntEligibilityFailure FeatFailures(HuntMetrics metrics, int size, float health, float posture, int phases, bool standing, bool present)
        {
            var failures = HuntEligibilityFailure.None;
            if (!present || metrics.Phases != phases) failures |= HuntEligibilityFailure.Presence;
            if (!standing) failures |= HuntEligibilityFailure.Standing;
            if (metrics.Falls != 0) failures |= HuntEligibilityFailure.Falls;
            if (size > 1)
            {
                if ((metrics.PhaseContributions & phases) != phases) failures |= HuntEligibilityFailure.PhaseContribution;
                if (!MeetsCombatMinimum(metrics, health, posture)) failures |= HuntEligibilityFailure.FeatMinimum;
            }
            return failures;
        }

        public static bool QualifiedForFeats(HuntMetrics metrics, int size, float health, float posture, int phases, bool standing, bool present) =>
            FeatFailures(metrics, size, health, posture, phases, standing, present) == HuntEligibilityFailure.None;

        public static RewardReceipt Create(string owner, string attempt, int boss, AttemptPhase result, HuntMetrics metrics,
            int size, float seconds, bool eligible)
        {
            bool paid = result == AttemptPhase.Victory && eligible;
            return new RewardReceipt { OwnerId = owner, AttemptId = attempt, ContractId = CampaignRules.ContractId(boss, 0),
                BossId = CampaignRules.BossIds[boss - 1], RewardId = attempt + ":" + owner, Result = result, Metrics = metrics,
                InitialGroupSize = size, Seconds = seconds, Eligible = eligible, ConfirmedAt = DateTime.UtcNow.Ticks,
                Coins = paid ? Coins[boss - 1] : 0, GuildFragments = paid ? 1 : 0,
                Iron = paid && boss == 1 ? 2 : 0, Fangs = paid && boss == 2 ? 2 : 0, Cores = paid && boss == 3 ? 2 : 0,
                CryptSteel = paid && boss == 4 ? 2 : 0, RuinShards = paid && boss == 5 ? 2 : 0 };
        }

        public static bool Valid(RewardReceipt receipt, string owner)
        {
            if (receipt == null || receipt.OwnerId != owner || !Guid.TryParseExact(owner, "N", out _) ||
                !Guid.TryParseExact(receipt.AttemptId, "N", out _) || receipt.RewardId != receipt.AttemptId + ":" + owner ||
                !CampaignRules.TryContract(receipt.ContractId, out int boss, out int difficulty) || difficulty != 0 ||
                receipt.BossId != CampaignRules.BossIds[boss - 1] || receipt.InitialGroupSize < 1 || receipt.InitialGroupSize > 4 ||
                !HunterResourceRules.IsFinite(receipt.Seconds) || receipt.Seconds < 0 || !receipt.Metrics.IsValid ||
                ((int)receipt.EligibilityFailures & ~127) != 0 ||
                receipt.Eligible && (receipt.EligibilityFailures & (HuntEligibilityFailure.ContributionWindow | HuntEligibilityFailure.BaseMinimum)) != 0 ||
                receipt.FeatEligible && receipt.EligibilityFailures != HuntEligibilityFailure.None ||
                receipt.FeatEligible && (!receipt.Eligible || receipt.Result != AttemptPhase.Victory || receipt.Metrics.Falls != 0) ||
                receipt.ConfirmedAt <= 0 || receipt.Result != AttemptPhase.Victory && receipt.Result != AttemptPhase.Defeat &&
                receipt.Result != AttemptPhase.Abandoned) return false;
            var expected = Create(owner, receipt.AttemptId, boss, receipt.Result, receipt.Metrics, receipt.InitialGroupSize, receipt.Seconds, receipt.Eligible);
            return receipt.Coins == expected.Coins && receipt.GuildFragments == expected.GuildFragments && receipt.Iron == expected.Iron &&
                receipt.Fangs == expected.Fangs && receipt.Cores == expected.Cores && receipt.CryptSteel == expected.CryptSteel &&
                receipt.RuinShards == expected.RuinShards && receipt.Experience == 0;
        }
    }
}

using System;
using System.Collections.Generic;
using Fusion;

namespace ContractSlayers
{
    public struct RoomMember : INetworkStruct
    {
        public NetworkBool ProfileReceived;
        public NetworkBool CanSave;
        public NetworkBool Ready;
        public NetworkBool Participant;
        public NetworkBool RewardEligible;
        public NetworkBool Saved;
        public int SwordRank;
        public int ShieldRank;
        public int Experience;
        public int HealthPoints;
        public int StaminaPoints;
        public int SpeedPoints;
        public ActiveAbility Ability;
        public int NormalVictories;
        public int DifficultVictories;
        public int Seals;
        public int ProfileRevision;
        public int SceneGeneration;
    }

    public static class PrivateRoomRules
    {
        public const int Capacity = 4;
        public const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        public const string Protocol = "CS10:1";
        public static string NormalizeCode(string code) => (code ?? "").Trim().ToUpperInvariant();
        public static bool ValidCode(string code)
        {
            if (code == null || code.Length != 6) return false;
            foreach (char letter in code) if (Alphabet.IndexOf(letter) < 0) return false;
            return true;
        }
        public static string CreateCode()
        {
            var bytes = Guid.NewGuid().ToByteArray();
            var code = new char[6];
            for (int i = 0; i < code.Length; i++) code[i] = Alphabet[bytes[i] % Alphabet.Length];
            return new string(code);
        }
        public static bool ValidLoadout(int sword, int shield) => sword >= 0 && sword <= 3 && shield >= 0 && shield <= 3;
        public static bool ValidLoadout(RoomMember member) => ValidLoadout(member.SwordRank, member.ShieldRank) &&
            CampaignRules.ValidPoints(member.Experience, member.HealthPoints, member.StaminaPoints, member.SpeedPoints) &&
            CampaignRules.ValidProgress(member.NormalVictories, member.DifficultVictories, member.Seals) &&
            CampaignRules.AbilityUnlocked(member.Ability, member.NormalVictories);
        public static bool Eligible(RoomMember member, int boss, int difficulty) => ValidLoadout(member) &&
            CampaignRules.Eligible(boss, difficulty, member.NormalVictories, member.DifficultVictories, member.Seals);
        public static RoomMember Loadout(PlayerProfile profile) => new RoomMember
        {
            SwordRank = profile.SwordRank, ShieldRank = profile.ShieldRank, Experience = profile.Experience,
            HealthPoints = profile.HealthPoints, StaminaPoints = profile.StaminaPoints, SpeedPoints = profile.SpeedPoints,
            Ability = CampaignRules.Ability(profile.EquippedAbility), NormalVictories = CampaignRules.VictoryMask(profile, 0),
            DifficultVictories = CampaignRules.VictoryMask(profile, 1), Seals = CampaignRules.SealMask(profile)
        };
        public static bool CanDepart(IEnumerable<RoomMember> members, bool proposed, int boss = 1, int difficulty = 0)
        {
            int count = 0;
            foreach (var member in members)
            {
                count++;
                if (!member.ProfileReceived || !member.CanSave || !member.Ready || !Eligible(member, boss, difficulty)) return false;
            }
            return proposed && count > 0 && count <= Capacity;
        }
        public static RoomMember ClearReady(RoomMember member) { member.Ready = false; return member; }
        public static bool CanPay(RoomMember member, bool victory) => victory && member.Participant && member.RewardEligible;
        public static bool FreshInput(int sequence, int previous) => unchecked(sequence - previous) > 0;
    }
}

using System;
using System.Collections.Generic;
using System.Text;
using Fusion;

namespace ContractSlayers
{
    public struct RoomMember : INetworkStruct
    {
        public NetworkString<_64> ProfileId;
        public NetworkBool Introduction;
        public NetworkBool ProfileReceived;
        public NetworkBool CanSave;
        public NetworkBool Ready;
        public NetworkBool Participant;
        public NetworkBool RewardEligible;
        public NetworkBool Saved;
        public NetworkBool FeatEligible;
        public HuntEligibilityFailure EligibilityFailures;
        public int SwordRank;
        public int ShieldRank;
        public int CreditedPm;
        public TreeAllocation Tree;
        public NetworkBool AshSword;
        public NetworkBool HeathAmulet;
        public NetworkBool MonolithShield;
        public NetworkBool CryptGauntlets;
        public int GauntletsRank;
        public int ArmorRank, BootsRank, FlaskRank;
        public NetworkBool RuinArmor;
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
        public const int HunterNameLimit = 24;
        public const float DepartureSeconds = 3f;
        public const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        // Peers must share scene indices, Fusion state layouts and authored combat timings.
        public const string Protocol = "CS04C:41";
        public const string SessionPrefix = "CS04C41-";
        public static string NormalizeHunterName(string name)
        {
            var valid = new StringBuilder(HunterNameLimit);
            foreach (char character in (name ?? "").Trim())
            {
                if (char.IsLetterOrDigit(character) || character is ' ' or '-' or '\'' or '’')
                    valid.Append(character);
                if (valid.Length == HunterNameLimit) break;
            }
            return valid.ToString().TrimEnd();
        }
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
            Guid.TryParseExact(member.ProfileId.ToString(), "N", out _) && member.Experience == 0 &&
            member.HealthPoints == 0 && member.StaminaPoints == 0 && member.SpeedPoints == 0 &&
            UpgradeTreeRules.Valid(member.Tree, member.CreditedPm) && (!member.AshSword || (member.Seals & 1) != 0) &&
            (!member.HeathAmulet || (member.Seals & 2) != 0) &&
            (!member.MonolithShield || (member.Seals & 4) != 0) && (!member.CryptGauntlets || (member.Seals & 8) != 0) &&
            member.GauntletsRank >= 0 && member.GauntletsRank <= 2 &&
            member.ArmorRank >= 0 && member.ArmorRank <= 2 && member.BootsRank >= 0 && member.BootsRank <= 2 &&
            member.FlaskRank >= 0 && member.FlaskRank <= 1 && (!member.RuinArmor || (member.Seals & 16) != 0) &&
            CampaignRules.ValidProgress(member.NormalVictories, member.DifficultVictories, member.Seals) &&
            CampaignRules.AbilityUnlocked(member.Ability, member.NormalVictories);
        public static bool Eligible(RoomMember member, int boss, int difficulty) => ValidLoadout(member) &&
            CampaignRules.Eligible(boss, difficulty, member.NormalVictories, member.DifficultVictories, member.Seals, member.Introduction);
        public static string AccessBlocker(RoomMember member, ContractDefinition contract, int sceneGeneration)
        {
            if (!member.ProfileReceived || member.SceneGeneration != sceneGeneration) return "Sincronizando cazador…";
            if (!member.CanSave) return "Perfil no disponible para guardar";
            return Eligible(member, contract.BossNumber, contract.DifficultyIndex) ? null :
                CampaignRules.MissingRequirements(contract.BossNumber, contract.DifficultyIndex,
                    member.NormalVictories, member.DifficultVictories, member.Seals, member.Introduction);
        }
        public static RoomMember Loadout(PlayerProfile profile) => new RoomMember
        {
            ProfileId = profile.ProfileId, Introduction = profile.TutorialCompleted || profile.TutorialSkipped,
            SwordRank = profile.SwordRank, ShieldRank = profile.ShieldRank,
            Tree = profile.Tree, CreditedPm = profile.CreditedPm, AshSword = profile.AshSwordEquipped,
            HeathAmulet = profile.HeathAmuletEquipped,
            MonolithShield = profile.MonolithShieldEquipped, CryptGauntlets = profile.CryptGauntletsEquipped, GauntletsRank = profile.GauntletsRank,
            ArmorRank = profile.ArmorRank, BootsRank = profile.BootsRank, FlaskRank = profile.FlaskRank, RuinArmor = profile.RuinArmorEquipped,
            Ability = CampaignRules.Ability(profile.EquippedAbility), NormalVictories = CampaignRules.VictoryMask(profile, 0),
            DifficultVictories = CampaignRules.VictoryMask(profile, 1), Seals = CampaignRules.SealMask(profile)
        };
        public static bool CanDepart(IEnumerable<RoomMember> members, bool proposed, int boss = 1, int difficulty = 0)
        {
            int count = 0;
            foreach (var member in members)
            {
                count++;
                if (!ReadyFor(member, boss, difficulty)) return false;
            }
            return proposed && count > 0 && count <= Capacity;
        }
        public static bool ReadyFor(RoomMember member, int boss, int difficulty) =>
            member.ProfileReceived && member.CanSave && member.Ready && Eligible(member, boss, difficulty);
        public static RoomMember ClearReady(RoomMember member) { member.Ready = false; return member; }
        public static bool CanConfirm(RoomMember member, int profileRevision, int requestedRevision, int roomRevision) =>
            member.ProfileReceived && member.CanSave && member.ProfileRevision == profileRevision && requestedRevision == roomRevision;
        public static bool CanReplaceProposal(bool proposed, string activeId, string requestedId, int requestedRevision, int roomRevision) =>
            requestedRevision == roomRevision && (!proposed || activeId != requestedId);
        public static bool CanPay(RoomMember member, bool victory) => victory && member.Participant && member.RewardEligible;
        public static bool FreshInput(int sequence, int previous) => unchecked(sequence - previous) > 0;
    }
}

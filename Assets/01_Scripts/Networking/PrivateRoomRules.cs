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
        public NetworkBool Impulso;
        public int ProfileRevision;
        public int SceneGeneration;
    }

    public static class PrivateRoomRules
    {
        public const int Capacity = 4;
        public const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        public const string Protocol = "CS6:1";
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
        public static bool CanDepart(IEnumerable<RoomMember> members, bool proposed)
        {
            int count = 0;
            foreach (var member in members)
            {
                count++;
                if (!member.ProfileReceived || !member.CanSave || !member.Ready || !ValidLoadout(member.SwordRank, member.ShieldRank)) return false;
            }
            return proposed && count > 0 && count <= Capacity;
        }
        public static RoomMember ClearReady(RoomMember member) { member.Ready = false; return member; }
        public static bool CanPay(RoomMember member, bool victory) => victory && member.Participant && member.RewardEligible;
        public static bool FreshInput(int sequence, int previous) => unchecked(sequence - previous) > 0;
    }
}

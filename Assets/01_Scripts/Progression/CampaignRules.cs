using System;
using System.Collections.Generic;
using System.Linq;

namespace ContractSlayers
{
    public static class CampaignRules
    {
        public static readonly string[] BossIds = { "ash-guardian", "heath-fang", "monolith-sentinel", "crypt-executioner", "ruin-sovereign" };
        public static readonly string[] BossNames = { "Guardián de Ceniza", "Colmillo del Brezal", "Centinela del Monolito", "Verdugo de la Cripta", "Soberano de la Ruina" };
        public static readonly string[] Difficulties = { "Normal", "Difícil", "Legendario" };
        public static readonly string[] SealNames = { "Sello de la Ceniza", "Sello del Brezal", "Sello del Monolito", "Sello de la Cripta", "Sello de la Ruina" };
        public static string ContractId(int boss, int difficulty) => BossIds[boss - 1] + new[] { "-normal", "-difficult", "-legendary" }[difficulty];
        public static bool TryContract(string id, out int boss, out int difficulty)
        {
            for (boss = 1; boss <= 5; boss++)
                for (difficulty = 0; difficulty < 3; difficulty++)
                    if (ContractId(boss, difficulty) == id) return true;
            boss = 0; difficulty = -1; return false;
        }
        public static int VictoryMask(PlayerProfile profile, int difficulty)
        {
            if (difficulty != 0) return 0;
            int mask = 0;
            for (int boss = 1; boss <= 5; boss++) if (profile.Victories.Contains(ContractId(boss, difficulty))) mask |= 1 << (boss - 1);
            return mask;
        }
        public static int SealMask(PlayerProfile profile)
        {
            int mask = 0;
            for (int boss = 1; boss <= 5; boss++) if (profile.Seals.Contains(BossIds[boss - 1])) mask |= 1 << (boss - 1);
            return mask;
        }
        public static bool Eligible(int boss, int difficulty, int normals, int difficult, int seals, bool introduction = true)
        {
            if (boss < 1 || boss > 5 || difficulty != 0 || !introduction) return false;
            int required = RequiredSeals(boss);
            return (seals & required) == required;
        }
        private static int RequiredSeals(int boss) => boss == 5 ? 15 : boss > 1 ? 1 : 0;
        public static bool Eligible(PlayerProfile profile, string id) => TryContract(id, out int boss, out int difficulty) &&
            Eligible(boss, difficulty, VictoryMask(profile, 0), 0, SealMask(profile), profile.TutorialCompleted || profile.TutorialSkipped);
        public static int CountBits(int mask) { int count = 0; for (; mask > 0; mask >>= 1) count += mask & 1; return count; }
        public static bool ValidProgress(int normals, int difficult, int seals) => normals >= 0 && normals <= 31 && difficult == 0 && seals == normals;
        public static string Requirements(int boss, int difficulty) => difficulty != 0 ? "Contrato retirado." : boss == 1 ?
            "Completar u omitir la introducción." : boss == 5 ? "Reunir los cuatro sellos anteriores." : "Sello de la Ceniza.";
        public static string MissingRequirements(int boss, int difficulty, int normals, int difficult, int seals, bool introduction = true)
        {
            if (boss < 1 || boss > 5 || difficulty != 0) return "Contrato retirado.";
            if (Eligible(boss, difficulty, normals, difficult, seals, introduction)) return "Requisitos cumplidos";
            var missing = new List<string>();
            if (!introduction) missing.Add("Introducción");
            int missingSeals = RequiredSeals(boss) & ~seals;
            for (int i = 0; i < SealNames.Length; i++)
                if ((missingSeals & (1 << i)) != 0) missing.Add(SealNames[i]);
            return string.Join(" · ", missing);
        }
        public static float BossHealthMultiplier(int difficulty) => 1;
        public static float BossDamageMultiplier(int difficulty) => 1;
        public static void Synchronize(PlayerProfile profile)
        {
            profile.SupremeGuild = SealMask(profile) == 31;
            profile.Victories = profile.Seals.Select(id => id + "-normal").ToList();
            profile.Recipes = profile.Seals.ToList();
            profile.UnlockedContracts.Clear();
            for (int boss = 1; boss <= 5; boss++)
                if (Eligible(profile, ContractId(boss, 0))) profile.UnlockedContracts.Add(ContractId(boss, 0));
        }
    }
}

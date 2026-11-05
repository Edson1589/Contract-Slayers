using System;
using System.Linq;

namespace ContractSlayers
{
    public enum ActiveAbility { Impulso, Aliento, Desafio }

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
        public static int LevelForExperience(int experience)
        {
            int level = 1;
            for (int cost = 100; level < 10 && experience >= cost; cost += 25) { experience -= cost; level++; }
            return level;
        }
        public static int ExperienceForLevel(int level) => (level - 1) * 100 + (level - 1) * (level - 2) * 25 / 2;
        public static float HealthMultiplier(int points) => 1 + 0.10f * points;
        public static float StaminaMultiplier(int points) => 1 + 0.08f * points;
        public static float SpeedMultiplier(int points) => 1 + 0.03f * points;
        public static bool ValidPoints(int experience, int health, int stamina, int speed) => experience >= 0 &&
            health >= 0 && health <= 3 && stamina >= 0 && stamina <= 3 && speed >= 0 && speed <= 3 &&
            health + stamina + speed <= LevelForExperience(experience) - 1;
        public static string AbilityId(ActiveAbility ability) => ability switch
        { ActiveAbility.Impulso => "impulso", ActiveAbility.Aliento => "aliento", ActiveAbility.Desafio => "desafio", _ => "" };
        public static string AbilityName(ActiveAbility ability) => ability == ActiveAbility.Desafio ? "Desafío" : ability.ToString();
        public static ActiveAbility Ability(string id) => id == "aliento" ? ActiveAbility.Aliento : id == "desafio" ? ActiveAbility.Desafio : ActiveAbility.Impulso;
        public static bool AbilityUnlocked(ActiveAbility ability, int normals) => ability == ActiveAbility.Impulso ||
            ability == ActiveAbility.Aliento && (normals & 2) != 0 || ability == ActiveAbility.Desafio && (normals & 4) != 0;
        public static int VictoryMask(PlayerProfile profile, int difficulty)
        {
            int mask = 0;
            for (int boss = 1; boss <= 5; boss++) if (profile.Victories.Contains(ContractId(boss, difficulty))) mask |= 1 << (boss - 1);
            return mask;
        }
        public static int SealMask(PlayerProfile profile)
        {
            int mask = 0;
            for (int boss = 1; boss <= 5; boss++) if (profile.LegendarySeals.Contains(BossIds[boss - 1])) mask |= 1 << (boss - 1);
            return mask;
        }
        public static bool Eligible(int boss, int difficulty, int normals, int difficult, int seals)
        {
            if (boss < 1 || boss > 5 || difficulty < 0 || difficulty > 2) return false;
            int bit = 1 << (boss - 1);
            if (difficulty == 0) return boss == 1 || (normals & (bit >> 1)) != 0;
            if (difficulty == 1) return (normals & bit) != 0;
            return (difficult & bit) != 0 && (boss == 5 ? (seals & 15) == 15 : CountBits(normals) >= 3);
        }
        public static bool Eligible(PlayerProfile profile, string id) => TryContract(id, out int boss, out int difficulty) &&
            Eligible(boss, difficulty, VictoryMask(profile, 0), VictoryMask(profile, 1), SealMask(profile));
        public static int CountBits(int mask) { int count = 0; for (; mask > 0; mask >>= 1) count += mask & 1; return count; }
        public static bool ValidProgress(int normals, int difficult, int seals) => normals >= 0 && normals <= 31 &&
            (normals & (normals + 1)) == 0 && difficult >= 0 && difficult <= 31 && (difficult & ~normals) == 0 &&
            seals >= 0 && seals <= 31 && (seals & ~difficult) == 0 && (seals == 0 || CountBits(normals) >= 3) &&
            ((seals & 16) == 0 || (seals & 15) == 15);
        public static string Requirements(int boss, int difficulty) => difficulty == 0 ?
            (boss == 1 ? "Sin requisitos." : "Vencer al jefe " + (boss - 1) + " en Normal.") : difficulty == 1 ?
            "Vencer a este jefe en Normal." : boss == 5 ? "Vencer a V en Difícil y reunir los cuatro sellos anteriores." :
            "Vencer a este jefe en Difícil y a tres jefes distintos en Normal.";
        public static string MissingRequirements(int boss, int difficulty, int normals, int difficult, int seals)
        {
            if (Eligible(boss, difficulty, normals, difficult, seals)) return "Requisitos cumplidos";
            if (difficulty == 0) return "Falta Normal " + (boss - 1);
            if (difficulty == 1) return "Falta Normal " + boss;
            string missing = (difficult & (1 << (boss - 1))) == 0 ? "Falta Difícil " + boss + ". " : "";
            return missing + (boss == 5 ? "Sellos previos " + CountBits(seals & 15) + "/4" : "Normales distintos " + CountBits(normals) + "/3");
        }
        public static float BossHealthMultiplier(int difficulty) => difficulty == 1 ? 1.35f : difficulty == 2 ? 1.65f : 1;
        public static float BossDamageMultiplier(int difficulty) => difficulty == 1 ? 1.20f : difficulty == 2 ? 1.35f : 1;
        public static void Synchronize(PlayerProfile profile)
        {
            profile.SupremeGuild = SealMask(profile) == 31;
            profile.Level = LevelForExperience(profile.Experience);
            profile.UnlockedAbilities = Enum.GetValues(typeof(ActiveAbility)).Cast<ActiveAbility>()
                .Where(a => AbilityUnlocked(a, VictoryMask(profile, 0))).Select(AbilityId).ToList();
            profile.UnlockedContracts.Clear();
            for (int boss = 1; boss <= 5; boss++)
                for (int difficulty = 0; difficulty < 3; difficulty++)
                    if (Eligible(profile, ContractId(boss, difficulty))) profile.UnlockedContracts.Add(ContractId(boss, difficulty));
        }
    }
}

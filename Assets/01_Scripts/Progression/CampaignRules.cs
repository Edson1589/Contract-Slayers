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
            return boss == 1 || (boss == 5 ? (seals & 15) == 15 : (seals & 1) != 0);
        }
        public static bool Eligible(PlayerProfile profile, string id) => TryContract(id, out int boss, out int difficulty) &&
            Eligible(boss, difficulty, VictoryMask(profile, 0), 0, SealMask(profile), profile.TutorialCompleted || profile.TutorialSkipped);
        public static int CountBits(int mask) { int count = 0; for (; mask > 0; mask >>= 1) count += mask & 1; return count; }
        public static bool ValidProgress(int normals, int difficult, int seals) => normals >= 0 && normals <= 31 && difficult == 0 && seals == normals;
        public static string Requirements(int boss, int difficulty) => difficulty != 0 ? "Contrato retirado." : boss == 1 ?
            "Completar u omitir la introducción." : boss == 5 ? "Reunir los cuatro sellos anteriores." : "Sello de la Ceniza.";
        public static string MissingRequirements(int boss, int difficulty, int normals, int difficult, int seals, bool introduction = true)
        {
            if (!introduction) return "Falta completar u omitir la introducción.";
            return Eligible(boss, difficulty, normals, difficult, seals, introduction) ? "Requisitos cumplidos" : Requirements(boss, difficulty);
        }
        public static float BossHealthMultiplier(int difficulty) => difficulty == 1 ? 1.35f : difficulty == 2 ? 1.65f : 1;
        public static float BossDamageMultiplier(int difficulty) => difficulty == 1 ? 1.20f : difficulty == 2 ? 1.35f : 1;
        public static void Synchronize(PlayerProfile profile)
        {
            profile.SupremeGuild = SealMask(profile) == 31;
            profile.Victories = profile.Seals.Select(id => id + "-normal").ToList();
            profile.UnlockedAbilities = Enum.GetValues(typeof(ActiveAbility)).Cast<ActiveAbility>()
                .Where(a => AbilityUnlocked(a, VictoryMask(profile, 0))).Select(AbilityId).ToList();
            if (!profile.UnlockedAbilities.Contains(profile.EquippedAbility)) profile.EquippedAbility = PlayerProfile.ImpulsoId;
            profile.Recipes = profile.Seals.ToList();
            profile.Techniques = new System.Collections.Generic.List<string> { PlayerProfile.ImpulsoId };
            string[][] techniques = { new[] { "replica-de-ceniza" }, new[] { "zarpazo-de-brezal", "aliento" },
                new[] { "bastion-del-monolito", "desafio" }, new[] { "corte-de-la-cripta" }, new[] { "juramento-de-la-ruina" } };
            for (int i = 0; i < BossIds.Length; i++) if (profile.Seals.Contains(BossIds[i])) profile.Techniques.AddRange(techniques[i]);
            profile.UnlockedContracts.Clear();
            for (int boss = 1; boss <= 5; boss++)
                if (Eligible(profile, ContractId(boss, 0))) profile.UnlockedContracts.Add(ContractId(boss, 0));
        }
    }
}

using System;
using System.Linq;

namespace ContractSlayers
{
    public enum ActiveAbility { Impulso, Aliento, Desafio, Replica, Zarpazo, Bastion, Corte, Juramento }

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
        public static string AbilityId(ActiveAbility ability) => ability switch
        { ActiveAbility.Impulso => "impulso", ActiveAbility.Aliento => "aliento", ActiveAbility.Desafio => "desafio", ActiveAbility.Replica => "replica-de-ceniza", ActiveAbility.Zarpazo => "zarpazo-de-brezal", ActiveAbility.Bastion => "bastion-del-monolito", ActiveAbility.Corte => "corte-de-la-cripta", ActiveAbility.Juramento => "juramento-de-la-ruina", _ => "" };
        public static string AbilityName(ActiveAbility ability) => ability == ActiveAbility.Juramento ? "Juramento de la Ruina" : ability == ActiveAbility.Bastion ? "Bastión del Monolito" : ability == ActiveAbility.Corte ? "Corte de la Cripta" : ability == ActiveAbility.Zarpazo ? "Zarpazo de Brezal" : ability == ActiveAbility.Replica ? "Réplica de Ceniza" : ability == ActiveAbility.Desafio ? "Desafío" : ability.ToString();
        public static ActiveAbility Ability(string id) => id == "juramento-de-la-ruina" ? ActiveAbility.Juramento : id == "bastion-del-monolito" ? ActiveAbility.Bastion : id == "corte-de-la-cripta" ? ActiveAbility.Corte : id == "zarpazo-de-brezal" ? ActiveAbility.Zarpazo : id == "replica-de-ceniza" ? ActiveAbility.Replica : id == "aliento" ? ActiveAbility.Aliento : id == "desafio" ? ActiveAbility.Desafio : ActiveAbility.Impulso;
        public static bool AbilityUnlocked(ActiveAbility ability, int normals) => ability == ActiveAbility.Juramento && (normals & 16) != 0 || ability == ActiveAbility.Impulso ||
            (ability == ActiveAbility.Aliento || ability == ActiveAbility.Zarpazo) && (normals & 2) != 0 || (ability == ActiveAbility.Desafio || ability == ActiveAbility.Bastion) && (normals & 4) != 0 || ability == ActiveAbility.Corte && (normals & 8) != 0 || ability == ActiveAbility.Replica && (normals & 1) != 0;
        public static float AbilityCooldown(ActiveAbility ability) => ability == ActiveAbility.Juramento ? 40 : ability == ActiveAbility.Corte ? 32 : ability == ActiveAbility.Impulso ? 25 : ability == ActiveAbility.Replica ? 26 : ability == ActiveAbility.Zarpazo ? 24 : ability == ActiveAbility.Aliento ? 30 : 35;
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
        public static float BossHealthMultiplier(int difficulty) => 1;
        public static float BossDamageMultiplier(int difficulty) => 1;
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

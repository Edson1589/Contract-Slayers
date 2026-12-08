using System;
using System.Collections.Generic;
using System.Linq;

namespace ContractSlayers
{
    public enum ActiveAbility { Impulso, Aliento, ReturnStep, Replica, Zarpazo, Bastion, Corte, Juramento }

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
        // Persisted technique IDs survive changes to display names and effects.
        public static string AbilityId(ActiveAbility ability) => ability switch
        { ActiveAbility.Impulso => "impulso", ActiveAbility.Aliento => "aliento", ActiveAbility.ReturnStep => "desafio", ActiveAbility.Replica => "replica-de-ceniza", ActiveAbility.Zarpazo => "zarpazo-de-brezal", ActiveAbility.Bastion => "bastion-del-monolito", ActiveAbility.Corte => "corte-de-la-cripta", ActiveAbility.Juramento => "juramento-de-la-ruina", _ => "" };
        public static string AbilityName(ActiveAbility ability) => ability == ActiveAbility.Juramento ? "Juramento de la Ruina" : ability == ActiveAbility.Bastion ? "Bastión del Monolito" : ability == ActiveAbility.Corte ? "Corte de la Cripta" : ability == ActiveAbility.Zarpazo ? "Zarpazo de Brezal" : ability == ActiveAbility.Replica ? "Brasa Vital" : ability == ActiveAbility.ReturnStep ? "Paso de retorno" : ability.ToString();
        public static ActiveAbility Ability(string id) => id == "juramento-de-la-ruina" ? ActiveAbility.Juramento : id == "bastion-del-monolito" ? ActiveAbility.Bastion : id == "corte-de-la-cripta" ? ActiveAbility.Corte : id == "zarpazo-de-brezal" ? ActiveAbility.Zarpazo : id == "replica-de-ceniza" ? ActiveAbility.Replica : id == "aliento" ? ActiveAbility.Aliento : id == "desafio" ? ActiveAbility.ReturnStep : ActiveAbility.Impulso;
        public static bool AbilityUnlocked(ActiveAbility ability, int normals) => ability switch
        {
            ActiveAbility.Impulso or ActiveAbility.Aliento => true,
            ActiveAbility.Replica => (normals & 1) != 0,
            ActiveAbility.Zarpazo => (normals & 2) != 0,
            ActiveAbility.ReturnStep or ActiveAbility.Bastion => (normals & 4) != 0,
            ActiveAbility.Corte => (normals & 8) != 0,
            ActiveAbility.Juramento => (normals & 16) != 0,
            _ => false
        };
        public static float AbilityCooldown(ActiveAbility ability, TreeAllocation tree = default)
        {
            float seconds = ability switch
            {
                ActiveAbility.Impulso => 25, ActiveAbility.Zarpazo => 26, ActiveAbility.Corte => 28,
                ActiveAbility.Aliento or ActiveAbility.ReturnStep => 30, ActiveAbility.Juramento => 34,
                ActiveAbility.Replica => 36, ActiveAbility.Bastion => 40, _ => 0
            };
            return seconds == 0 ? 0 : seconds - (tree.Rank(UpgradeTreeRules.TechniqueRhythm) > 0 ? 4 : 0);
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
            profile.UnlockedAbilities = Enum.GetValues(typeof(ActiveAbility)).Cast<ActiveAbility>()
                .Where(a => AbilityUnlocked(a, VictoryMask(profile, 0))).Select(AbilityId).ToList();
            if (!profile.UnlockedAbilities.Contains(profile.EquippedAbility)) profile.EquippedAbility = PlayerProfile.ImpulsoId;
            profile.Recipes = profile.Seals.ToList();
            profile.Techniques = profile.UnlockedAbilities.ToList();
            profile.UnlockedContracts.Clear();
            for (int boss = 1; boss <= 5; boss++)
                if (Eligible(profile, ContractId(boss, 0))) profile.UnlockedContracts.Add(ContractId(boss, 0));
        }
    }
}

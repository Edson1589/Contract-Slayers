using System;
using System.Linq;

namespace ContractSlayers
{
    public sealed class PlayerProgression
    {
        private readonly ProfileStore store;
        public PlayerProfile Profile { get; private set; }
        public bool CanSave => store.CanWrite;
        public string Message { get; private set; }
        public string SavePath => store.Path;
        public int Revision { get; private set; }

        public PlayerProgression(ProfileStore storage)
        {
            store = storage;
            Profile = store.Load();
            Message = store.Notice;
        }

        public RewardReceipt FindReward(string attemptId) => Profile.Rewards.FirstOrDefault(receipt => receipt.AttemptId == attemptId);

        public bool TryReward(RewardReceipt reward, out RewardReceipt applied)
        {
            applied = null;
            if (reward == null || string.IsNullOrWhiteSpace(reward.AttemptId) || string.IsNullOrWhiteSpace(reward.ContractId) ||
                string.IsNullOrWhiteSpace(reward.RewardId) || reward.Coins < 0 || reward.Iron < 0 || reward.Fangs < 0 ||
                reward.Cores < 0 || reward.Experience < 0)
            { Message = "Recompensa inválida."; return false; }
            var previous = FindReward(reward.AttemptId);
            if (previous != null)
            {
                if (previous.ContractId != reward.ContractId || previous.RewardId != reward.RewardId)
                { Message = "El intento ya tiene otra liquidación; no se volvió a pagar."; return false; }
                applied = previous;
                return true;
            }
            var candidate = Profile.Copy();
            try
            {
                checked
                {
                    candidate.Coins += reward.Coins;
                    candidate.Iron += reward.Iron;
                    candidate.Fangs += reward.Fangs;
                    candidate.Cores += reward.Cores;
                    candidate.Experience += reward.Experience;
                }
            }
            catch (OverflowException) { Message = "La recompensa supera el límite de recursos; no se aplicó."; return false; }
            var recorded = new RewardReceipt { AttemptId = reward.AttemptId, ContractId = reward.ContractId, RewardId = reward.RewardId,
                Coins = reward.Coins, Iron = reward.Iron, Fangs = reward.Fangs, Cores = reward.Cores, Experience = reward.Experience };
            candidate.Rewards.Add(recorded);
            if (!candidate.Victories.Contains(reward.ContractId)) candidate.Victories.Add(reward.ContractId);
            if (!CampaignRules.TryContract(reward.ContractId, out int boss, out int difficulty))
            { Message = "Contrato desconocido; no se aplicó el pago."; return false; }
            if (difficulty == 2 && !candidate.LegendarySeals.Contains(CampaignRules.BossIds[boss - 1]))
            {
                recorded.GrantedSeal = CampaignRules.BossIds[boss - 1];
                candidate.LegendarySeals.Add(recorded.GrantedSeal);
            }
            CampaignRules.Synchronize(candidate);
            recorded.GrantedSupremeGuild = !Profile.SupremeGuild && candidate.SupremeGuild;
            if (!Commit(candidate, "Recompensa guardada.")) return false;
            applied = FindReward(reward.AttemptId);
            return true;
        }

        public bool TryUpgrade(EquipmentSlot slot)
        {
            if (slot != EquipmentSlot.Sword && slot != EquipmentSlot.Shield) { Message = "Objeto inválido."; return false; }
            int rank = slot == EquipmentSlot.Sword ? Profile.SwordRank : Profile.ShieldRank;
            if (rank >= 3) { Message = "Rango máximo adquirido."; return false; }
            if (!EquipmentRules.CanBuy(Profile, slot))
            { Message = "Recursos insuficientes para el siguiente rango."; return false; }
            var candidate = Profile.Copy();
            int next = rank + 1;
            candidate.Coins -= EquipmentRules.Coins(next);
            if (next == 1) candidate.Iron -= 2;
            else if (next == 2) candidate.Fangs -= 3;
            else candidate.Cores -= 4;
            if (slot == EquipmentSlot.Sword) candidate.SwordRank = next;
            else candidate.ShieldRank = next;
            return Commit(candidate, "Mejora comprada y guardada.");
        }

        public bool TryEquipAbility(ActiveAbility ability)
        {
            string id = CampaignRules.AbilityId(ability);
            if (!Profile.UnlockedAbilities.Contains(id)) { Message = "Habilidad bloqueada."; return false; }
            if (Profile.EquippedAbility == id) return true;
            var candidate = Profile.Copy();
            candidate.EquippedAbility = id;
            return Commit(candidate, "Habilidad equipada y guardada.");
        }

        public bool TryAssignPoints(int health, int stamina, int speed)
        {
            if (!CampaignRules.ValidPoints(Profile.Experience, health, stamina, speed))
            { Message = "Asignación inválida: máximo tres por atributo y un punto por nivel ganado."; return false; }
            var candidate = Profile.Copy();
            candidate.HealthPoints = health; candidate.StaminaPoints = stamina; candidate.SpeedPoints = speed;
            return Commit(candidate, "Atributos guardados. Reasignación gratuita.");
        }

        public bool TryCompleteTutorial()
        {
            if (Profile.TutorialCompleted) return true;
            var candidate = Profile.Copy();
            candidate.TutorialCompleted = true;
            return Commit(candidate, "Práctica completada y guardada.");
        }

        private bool Commit(PlayerProfile candidate, string success)
        {
            if (!store.TrySave(candidate, out string error)) { Message = error; Revision++; return false; }
            Profile = candidate;
            Message = string.IsNullOrEmpty(store.Notice) ? success : success + " " + store.Notice;
            Revision++;
            return true;
        }
    }
}

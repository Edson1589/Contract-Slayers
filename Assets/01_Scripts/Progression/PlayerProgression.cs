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
            candidate.Rewards.Add(new RewardReceipt { AttemptId = reward.AttemptId, ContractId = reward.ContractId, RewardId = reward.RewardId,
                Coins = reward.Coins, Iron = reward.Iron, Fangs = reward.Fangs, Cores = reward.Cores, Experience = reward.Experience });
            if (!candidate.Victories.Contains(reward.ContractId)) candidate.Victories.Add(reward.ContractId);
            if (!Commit(candidate, "Recompensa guardada.")) return false;
            applied = FindReward(reward.AttemptId);
            return true;
        }

        public bool TryUpgrade(EquipmentSlot slot)
        {
            if (slot != EquipmentSlot.Sword && slot != EquipmentSlot.Shield) { Message = "Objeto inválido."; return false; }
            int rank = slot == EquipmentSlot.Sword ? Profile.SwordRank : Profile.ShieldRank;
            if (rank != 0) { Message = "Rango 1 ya adquirido. Rangos posteriores aún no disponibles."; return false; }
            if (Profile.Coins < EquipmentRules.FirstRankCoins || Profile.Iron < EquipmentRules.FirstRankIron)
            { Message = "Recursos insuficientes. Necesitas 150 monedas y 2 fragmentos de hierro."; return false; }
            var candidate = Profile.Copy();
            candidate.Coins -= EquipmentRules.FirstRankCoins;
            candidate.Iron -= EquipmentRules.FirstRankIron;
            if (slot == EquipmentSlot.Sword) candidate.SwordRank = 1;
            else candidate.ShieldRank = 1;
            return Commit(candidate, "Mejora comprada y guardada.");
        }

        public bool TryEquipImpulso(bool equip)
        {
            string id = equip ? PlayerProfile.ImpulsoId : "";
            if (Profile.EquippedAbility == id) return true;
            var candidate = Profile.Copy();
            candidate.EquippedAbility = id;
            return Commit(candidate, equip ? "Impulso equipado y guardado." : "Habilidad retirada y guardada.");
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

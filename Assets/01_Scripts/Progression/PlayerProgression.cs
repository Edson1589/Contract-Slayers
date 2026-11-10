using System;
using System.Linq;

namespace ContractSlayers
{
    public sealed class PlayerProgression
    {
        private readonly ProfileStore store;
        public PlayerProfile Profile { get; private set; }
        public bool CanSave => store.CanWrite && PendingReceipt == null;
        public RewardReceipt PendingReceipt { get; private set; }
        public string Message { get; private set; }
        public string SavePath => store.Path;
        public int Revision { get; private set; }

        public PlayerProgression(ProfileStore storage)
        {
            store = storage;
            Profile = store.Load();
            Message = store.Notice;
            RecoverPending();
            if (!store.CanWrite) Message = store.Notice;
        }

        public bool RecoverPending()
        {
            if (PendingReceipt != null && !TryReward(PendingReceipt, out _)) return false;
            foreach (var receipt in store.ReadJournal(Profile.ProfileId))
                if (!TryReward(receipt, out _)) return false;
            return store.CanWrite;
        }

        public RewardReceipt FindReward(string attemptId) => Profile.Rewards.FirstOrDefault(receipt => receipt.AttemptId == attemptId);

        public bool TryReward(RewardReceipt reward, out RewardReceipt applied)
        {
            applied = null;
            if (!HuntResultRules.Valid(reward, Profile.ProfileId))
            { Message = "Recompensa inválida."; return false; }
            reward = UnityEngine.JsonUtility.FromJson<RewardReceipt>(UnityEngine.JsonUtility.ToJson(reward));
            reward.GrantedPm = 0; reward.GrantedSeal = null; reward.GrantedSupremeGuild = false;
            if (PendingReceipt != null && UnityEngine.JsonUtility.ToJson(PendingReceipt) != UnityEngine.JsonUtility.ToJson(reward))
            { Message = "Hay un resultado pendiente anterior. Reintenta guardarlo primero."; return false; }
            var previous = FindReward(reward.AttemptId);
            if (previous != null)
            {
                var original = UnityEngine.JsonUtility.FromJson<RewardReceipt>(UnityEngine.JsonUtility.ToJson(previous));
                original.GrantedPm = 0; original.GrantedSeal = null; original.GrantedSupremeGuild = false;
                if (UnityEngine.JsonUtility.ToJson(original) != UnityEngine.JsonUtility.ToJson(reward))
                { Message = "El intento ya tiene otra liquidación; no se volvió a pagar."; return false; }
                applied = previous;
                PendingReceipt = null;
                return true;
            }
            PendingReceipt = reward;
            if (!store.TryJournal(reward, Profile.ProfileId, out string journalError)) { Message = journalError; Revision++; return false; }
            var candidate = Profile.Copy();
            var recorded = UnityEngine.JsonUtility.FromJson<RewardReceipt>(UnityEngine.JsonUtility.ToJson(reward));
            try
            {
                checked
                {
                    candidate.Coins += reward.Coins;
                    candidate.Iron += reward.Iron;
                    candidate.Fangs += reward.Fangs;
                    candidate.Cores += reward.Cores;
                    candidate.GuildFragments += reward.GuildFragments;
                    candidate.CryptSteel += reward.CryptSteel;
                    candidate.RuinShards += reward.RuinShards;
                    var hunt = candidate.Hunts.FirstOrDefault(h => h.BossId == reward.BossId);
                    if (hunt == null) { hunt = new HuntRecord { BossId = reward.BossId }; candidate.Hunts.Add(hunt); }
                    if (reward.Eligible && reward.Result == AttemptPhase.Defeat) hunt.Defeats++;
                    if (reward.Eligible && reward.Result == AttemptPhase.Victory)
                    {
                        hunt.Victories++;
                        int size = reward.InitialGroupSize - 1;
                        if (hunt.BestSeconds[size] == 0 || reward.Seconds < hunt.BestSeconds[size]) hunt.BestSeconds[size] = reward.Seconds;
                        if (!candidate.Seals.Contains(reward.BossId)) { candidate.Seals.Add(reward.BossId); recorded.GrantedSeal = reward.BossId; }
                        if (!candidate.Achievements.Contains(reward.BossId + ":first-victory"))
                        { candidate.Achievements.Add(reward.BossId + ":first-victory"); candidate.CreditedPm += 2; recorded.GrantedPm = 2; }
                    }
                }
            }
            catch (OverflowException) { Message = "La recompensa supera el límite de recursos; no se aplicó."; return false; }
            candidate.Rewards.Add(recorded);
            CampaignRules.Synchronize(candidate);
            recorded.GrantedSupremeGuild = !Profile.SupremeGuild && candidate.SupremeGuild;
            if (!Commit(candidate, "Resultado guardado.")) return false;
            applied = FindReward(reward.AttemptId);
            PendingReceipt = null;
            return true;
        }

        public bool TryUpgrade(EquipmentSlot slot)
        {
            if (!CanSave) { Message = "Resuelve el guardado pendiente antes de comprar."; return false; }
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
            if (!CanSave) { Message = "Resuelve el guardado pendiente antes de equipar."; return false; }
            string id = CampaignRules.AbilityId(ability);
            if (!Profile.UnlockedAbilities.Contains(id)) { Message = "Habilidad bloqueada."; return false; }
            if (Profile.EquippedAbility == id) return true;
            var candidate = Profile.Copy();
            candidate.EquippedAbility = id;
            return Commit(candidate, "Habilidad equipada y guardada.");
        }

        public bool TryAssignPoints(int health, int stamina, int speed)
        {
            Message = "La progresión por niveles fue retirada. El árbol de PM corresponde a la fase 2B.";
            return false;
        }

        public bool TryCompleteTutorial()
        {
            if (!CanSave) return false;
            if (Profile.TutorialCompleted) return true;
            var candidate = Profile.Copy();
            candidate.TutorialCompleted = true;
            CampaignRules.Synchronize(candidate);
            return Commit(candidate, "Práctica completada y guardada.");
        }

        public bool TrySkipTutorial()
        {
            if (!CanSave) return false;
            if (Profile.TutorialCompleted || Profile.TutorialSkipped) return true;
            var candidate = Profile.Copy(); candidate.TutorialSkipped = true;
            CampaignRules.Synchronize(candidate);
            return Commit(candidate, "Introducción omitida y guardada.");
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

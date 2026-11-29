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
            reward.GrantedPm = 0; reward.GrantedSeal = null; reward.GrantedSupremeGuild = false; reward.GrantedAchievements = null;
            if (PendingReceipt != null && UnityEngine.JsonUtility.ToJson(PendingReceipt) != UnityEngine.JsonUtility.ToJson(reward))
            { Message = "Hay un resultado pendiente anterior. Reintenta guardarlo primero."; return false; }
            var previous = FindReward(reward.AttemptId);
            if (previous != null)
            {
                var original = UnityEngine.JsonUtility.FromJson<RewardReceipt>(UnityEngine.JsonUtility.ToJson(previous));
                original.GrantedPm = 0; original.GrantedSeal = null; original.GrantedSupremeGuild = false; original.GrantedAchievements = null;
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
                        GrantAchievement(candidate, recorded, "first-victory", 2);
                        if (hunt.Victories >= 3) GrantAchievement(candidate, recorded, "three-victories", 1);
                        if (hunt.Victories >= 10) GrantAchievement(candidate, recorded, "ten-victories", 1);
                        if (reward.FeatEligible)
                        {
                            if (reward.Metrics.Flasks == 0 && reward.Metrics.HealingReceived == 0)
                            { hunt.NoHealingWins++; GrantAchievement(candidate, recorded, "no-healing", 1); }
                            if (reward.Metrics.LifeLost == 0)
                            { hunt.NoDamageWins++; GrantAchievement(candidate, recorded, "no-damage", 1); }
                            if (reward.BossId == CampaignRules.BossIds[0] && reward.Metrics.ThrustParries >= 2)
                                GrantAchievement(candidate, recorded, "perfect-guard", 0);
                            if (reward.BossId == CampaignRules.BossIds[1] && reward.Metrics.ChargeCounterattacks >= 2)
                                GrantAchievement(candidate, recorded, "trajectory-hunter", 0);
                            if (reward.BossId == CampaignRules.BossIds[2] && reward.Metrics.PairedWaves > 0)
                                GrantAchievement(candidate, recorded, "between-waves", 0);
                            if (reward.BossId == CampaignRules.BossIds[3] && reward.Metrics.CryptPunishes > 0)
                                GrantAchievement(candidate, recorded, "crypt-step", 0);
                            if (reward.BossId == CampaignRules.BossIds[4] && reward.Metrics.RoyalRecoveryMask == 3)
                                GrantAchievement(candidate, recorded, "siege-end", 0);
                        }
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
            => TryUpgrade(slot, EquipmentRules.Rank(Profile, slot) + 1);

        public bool TryUpgrade(EquipmentSlot slot, int requestedRank)
        {
            if (!CanSave) { Message = "Resuelve el guardado pendiente antes de comprar."; return false; }
            if (!Enum.IsDefined(typeof(EquipmentSlot), slot) || requestedRank < 1) { Message = "Objeto o rango inválido."; return false; }
            int rank = EquipmentRules.Rank(Profile, slot);
            if (requestedRank <= rank) { Message = "Rango ya adquirido; sin cargo."; return true; }
            if (requestedRank != rank + 1 || rank >= EquipmentRules.MaxRank(slot)) { Message = "Rango no disponible."; return false; }
            if (!EquipmentRules.CanBuy(Profile, slot))
            { Message = "Recursos insuficientes para el siguiente rango."; return false; }
            var candidate = Profile.Copy();
            int next = rank + 1;
            candidate.Coins -= EquipmentRules.Coins(next);
            candidate.GuildFragments -= next;
            EquipmentRules.SetRank(candidate, slot, next);
            return Commit(candidate, "Mejora comprada y guardada.");
        }

        private static void GrantAchievement(PlayerProfile profile, RewardReceipt receipt, string achievement, int pm)
        {
            string id = receipt.BossId + ":" + achievement;
            if (profile.Achievements.Contains(id)) return;
            profile.Achievements.Add(id);
            profile.CreditedPm = checked(profile.CreditedPm + pm);
            receipt.GrantedPm += pm;
            receipt.GrantedAchievements = string.IsNullOrEmpty(receipt.GrantedAchievements) ? achievement : receipt.GrantedAchievements + "," + achievement;
        }

        public bool TryBuyNode(int node, int requestedRank)
        {
            if (!CanSave || node < 0 || node >= UpgradeTreeRules.Ids.Length || requestedRank < 1) { Message = "Nodo, rango o guardado no disponible."; return false; }
            if (requestedRank <= Profile.Tree.Rank(node)) { Message = "Rango ya adquirido; sin cargo."; return true; }
            var candidate = Profile.Copy();
            if (requestedRank != candidate.Tree.Rank(node) + 1 || requestedRank > UpgradeTreeRules.MaxRank(node))
            { Message = "Rango no disponible."; return false; }
            int alternative = UpgradeTreeRules.TechniqueAlternative(node);
            bool switching = alternative >= 0 && candidate.Tree.Rank(alternative) > 0;
            if (switching) candidate.Tree.Set(alternative, 0);
            candidate.Tree.Set(node, requestedRank);
            if (!UpgradeTreeRules.Valid(candidate.Tree, candidate.CreditedPm))
            { Message = "Revisa requisitos, PM disponibles y límite de 30 PM activos."; return false; }
            return Commit(candidate, switching ? "Mejora de técnica reasignada gratis." : "Nodo comprado y guardado.");
        }

        public bool TryResetTree()
        {
            if (!CanSave) return false;
            var candidate = Profile.Copy(); candidate.Tree = default;
            return Commit(candidate, "Árbol reasignado gratis. Todos los PM invertidos están disponibles.");
        }

        public bool TryCraftAshSword()
        {
            if (!CanSave) return false;
            if (Profile.AshSwordOwned) { Message = "Variante ya fabricada; sin cargo."; return true; }
            if (!Profile.Recipes.Contains(CampaignRules.BossIds[0]) || Profile.Coins < 140 || Profile.Iron < 2)
            { Message = "Requiere receta, 140 monedas y 2 Hierros de ceniza."; return false; }
            var candidate = Profile.Copy(); candidate.Coins -= 140; candidate.Iron -= 2; candidate.AshSwordOwned = true;
            return Commit(candidate, "Espada de ceniza fabricada y guardada.");
        }

        public bool TryEquipSword(bool ash)
        {
            if (!CanSave || ash && !Profile.AshSwordOwned) { Message = "Variante no disponible."; return false; }
            if (Profile.AshSwordEquipped == ash) return true;
            var candidate = Profile.Copy(); candidate.AshSwordEquipped = ash;
            return Commit(candidate, "Espada equipada; rango conservado.");
        }

        public bool TryCraftHeathAmulet()
        {
            if (!CanSave) return false;
            if (Profile.HeathAmuletOwned) { Message = "Variante ya fabricada; sin cargo."; return true; }
            if (!Profile.Recipes.Contains(CampaignRules.BossIds[1]) || Profile.Coins < 140 || Profile.Fangs < 2)
            { Message = "Requiere receta, 140 monedas y 2 Colmillos endurecidos."; return false; }
            var candidate = Profile.Copy(); candidate.Coins -= 140; candidate.Fangs -= 2; candidate.HeathAmuletOwned = true;
            return Commit(candidate, "Amuleto del brezal fabricado y guardado.");
        }

        public bool TryEquipAmulet(bool heath)
        {
            if (!CanSave || heath && !Profile.HeathAmuletOwned) { Message = "Variante no disponible."; return false; }
            if (Profile.HeathAmuletEquipped == heath) return true;
            var candidate = Profile.Copy(); candidate.HeathAmuletEquipped = heath;
            return Commit(candidate, "Amuleto equipado y guardado.");
        }

        public bool TryCraftBossPiece(int boss)
        {
            if (boss == 1) return TryCraftAshSword();
            if (boss == 2) return TryCraftHeathAmulet();
            if (!CanSave || boss < 3 || boss > 5) return false;
            if (EquipmentRules.PieceOwned(Profile, boss)) { Message = "Variante ya fabricada; sin cargo."; return true; }
            if (!Profile.Recipes.Contains(CampaignRules.BossIds[boss - 1]) || Profile.Coins < 140 || EquipmentRules.Material(Profile, boss) < 2)
            { Message = "Requiere receta, 140 monedas y 2 " + HuntResultRules.Materials[boss - 1] + "."; return false; }
            var candidate = Profile.Copy(); candidate.Coins -= 140;
            if (boss == 3) { candidate.Cores -= 2; candidate.MonolithShieldOwned = true; }
            else if (boss == 4) { candidate.CryptSteel -= 2; candidate.CryptGauntletsOwned = true; }
            else { candidate.RuinShards -= 2; candidate.RuinArmorOwned = true; }
            return Commit(candidate, EquipmentRules.PieceNames[boss - 1] + ": fabricación guardada.");
        }

        public bool TryEquipBossPiece(int boss, bool special)
        {
            if (boss == 1) return TryEquipSword(special);
            if (boss == 2) return TryEquipAmulet(special);
            if (!CanSave || boss < 3 || boss > 5 || special && !EquipmentRules.PieceOwned(Profile, boss)) return false;
            if (EquipmentRules.PieceEquipped(Profile, boss) == special) return true;
            var candidate = Profile.Copy();
            if (boss == 3) candidate.MonolithShieldEquipped = special;
            else if (boss == 4) candidate.CryptGauntletsEquipped = special;
            else candidate.RuinArmorEquipped = special;
            return Commit(candidate, "Pieza equipada; rango conservado.");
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

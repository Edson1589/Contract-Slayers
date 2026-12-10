using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class Phase5AMasteryChecks
    {
        [MenuItem("Contract Slayers/Validate v0.2 T061-T062 (Edit Mode)")]
        public static void Run()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Mastery checks require Edit Mode.");
            string directory = Path.GetFullPath(Path.Combine("Temp", "cs-mastery-" + Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(directory);
            try
            {
                var store = new ProfileStore(Path.Combine(directory, "hunter.json"));
                var progression = new PlayerProgression(store);
                Require(HuntMasteryRules.Rank(progression.Profile, 1) == HuntRank.Locked && progression.TrySkipTutorial(),
                    "A fresh profile opens the Guardian after the introduction.");
                CheckHunts(progression);
                var reopened = new PlayerProgression(store);
                Require(JsonUtility.ToJson(reopened.Profile) == JsonUtility.ToJson(progression.Profile),
                    "Reopen preserves all counters, merits, seals and payments.");
                CheckHistoricalReceipts(directory, reopened.Profile);
                CheckRefuge(reopened.Profile);
            }
            finally { Directory.Delete(directory, true); }
            Debug.Log("T061-T062 PASS: five bosses, four initial sizes, independent merits, PM, duplicate receipts, historical saves and personal refuge display.");
        }

        private static void CheckHunts(PlayerProgression progression)
        {
            const int tickRate = 60;
            const float deltaTime = 1f / tickRate;
            int[] timeLimits = { 330, 360, 390, 390, 480 };
            for (int boss = 1; boss <= timeLimits.Length; boss++)
            {
                int limit = timeLimits[boss - 1];
                string id = CampaignRules.BossIds[boss - 1];
                Require(HuntMasteryRules.FastTimeLimit(boss) == limit &&
                    HuntMasteryRules.Rank(progression.Profile, boss) == HuntRank.Apprentice, "Rank starts at contract access.");

                var baseWin = Receipt(progression, boss, 1, limit - 30, feats: false);
                Require(progression.TryReward(baseWin, out var first) && first.GrantedPm == 2 &&
                    HuntMasteryRules.Rank(progression.Profile, boss) == HuntRank.Hunter &&
                    HuntMasteryRules.Merits(progression.Profile, boss) == HuntMerit.None, "A base victory sets a record and Hunter without any merit.");

                var identityWin = Receipt(progression, boss, 2, (limit * tickRate + 1) * deltaTime, identity: true);
                Require(progression.TryReward(identityWin, out var second) && second.GrantedPm == 0 &&
                    HuntMasteryRules.Rank(progression.Profile, boss) == HuntRank.Hunter &&
                    HuntMasteryRules.Merits(progression.Profile, boss) == HuntMerit.Identity, "A slow eligible victory can earn only identity.");

                var fastWin = Receipt(progression, boss, 3, limit * tickRate * deltaTime);
                Require(progression.TryReward(fastWin, out var third) && third.GrantedPm == 1 &&
                    HuntMasteryRules.Rank(progression.Profile, boss) == HuntRank.Veteran &&
                    HuntMasteryRules.Merits(progression.Profile, boss) == (HuntMerit.Identity | HuntMerit.FastTime),
                    "The exact threshold earns the fast merit once, and the third win grants Veteran.");
                var fourthWin = Receipt(progression, boss, 4, limit + 10);
                Require(progression.TryReward(fourthWin, out _) && HuntMasteryRules.Rank(progression.Profile, boss) == HuntRank.Veteran,
                    "Two merits and four victories are still Veteran.");
                var lastWin = Receipt(progression, boss, 2, limit - 10);
                Require(progression.TryReward(lastWin, out var fifth) && fifth.GrantedPm == 0 && string.IsNullOrEmpty(fifth.GrantedAchievements) &&
                    HuntMasteryRules.Rank(progression.Profile, boss) == HuntRank.Master, "Identity and fast time suffice for Master on the fifth win.");

                var defeat = Receipt(progression, boss, 4, limit - 50, AttemptPhase.Defeat, feats: false);
                var ineligible = Receipt(progression, boss, 4, limit - 60, feats: false, eligible: false);
                Require(progression.TryReward(defeat, out _) && progression.TryReward(ineligible, out _), "Accept confirmed defeat and no-participation results.");
                string snapshot = JsonUtility.ToJson(progression.Profile);
                Require(progression.TryReward(fastWin, out var repeated) && repeated.GrantedPm == 1 &&
                    JsonUtility.ToJson(progression.Profile) == snapshot, "Duplicate delivery returns the saved receipt unchanged.");
                var hunt = progression.Profile.Hunts.Single(entry => entry.BossId == id);
                Require(hunt.Victories == 5 && hunt.Defeats == 1 && hunt.NoDamageWins == 0 && hunt.NoHealingWins == 0 &&
                    hunt.BestSeconds.SequenceEqual(new float[] { limit - 30, limit - 10, fastWin.Seconds, limit + 10 }),
                    "Records use initial group size and only valid victory times.");
                Require(HuntResultRules.EarnedPm(progression.Profile, id) == 3, "Identity and marks add no PM.");
            }
            Require(progression.Profile.CreditedPm == 15 && progression.Profile.SupremeGuild, "Mastery can coexist with Gremio Supremo.");
        }

        private static RewardReceipt Receipt(PlayerProgression progression, int boss, int size, float seconds,
            AttemptPhase result = AttemptPhase.Victory, bool feats = true, bool eligible = true, bool identity = false)
        {
            var metrics = new HuntMetrics { LifeLost = 1, Flasks = 1 };
            if (identity)
            {
                metrics.Parries = metrics.ThrustParries = metrics.Evasions = metrics.ChargeCounterattacks = metrics.LastCounteredCharge = 2;
                metrics.PairedWaves = metrics.CryptPunishes = 1;
                metrics.RoyalRecoveryMask = 3;
            }
            var receipt = HuntResultRules.Create(progression.Profile.ProfileId, Guid.NewGuid().ToString("N"),
                boss, result, metrics, size, seconds, eligible);
            receipt.FeatEligible = feats;
            return HuntResultMessage.From(receipt).Receipt();
        }

        private static void CheckHistoricalReceipts(string directory, PlayerProfile profile)
        {
            var store = new ProfileStore(Path.Combine(directory, "historical.json"));
            store.Load();
            var old = profile.Copy();
            old.Achievements.RemoveAll(id => id.EndsWith(":" + HuntMasteryRules.FastTimeId, StringComparison.Ordinal));
            foreach (var receipt in old.Rewards)
            {
                receipt.GrantedAchievements = receipt.GrantedAchievements?.Replace("," + HuntMasteryRules.FastTimeId, "");
                if (receipt.BossId == CampaignRules.BossIds[1] && HuntMasteryRules.IsFastVictory(receipt, 2))
                    receipt.FeatEligible = false;
            }
            Require(store.TrySave(old, out _), "Create a legacy snapshot with ordinary records and no fast-time entries.");
            var restored = new PlayerProgression(store).Profile;
            Require(HuntMasteryRules.Rank(restored, 1) == HuntRank.Master && HuntMasteryRules.Rank(restored, 2) == HuntRank.Veteran &&
                restored.Achievements.Count(id => id.EndsWith(":" + HuntMasteryRules.FastTimeId, StringComparison.Ordinal)) == 4 &&
                restored.Coins == profile.Coins && restored.CreditedPm == profile.CreditedPm &&
                JsonUtility.ToJson(restored) == JsonUtility.ToJson(new PlayerProgression(store).Profile),
                "Old feat-eligible receipts restore merit once; a faster ordinary record alone does not.");
        }

        private static void CheckRefuge(PlayerProfile complete)
        {
            var scene = EditorSceneManager.OpenPreviewScene(TrialSession.RefugeScenePath);
            try
            {
                var display = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<RefugeTrophies>()).Single();
                var data = new SerializedObject(display);
                var slots = data.FindProperty("slots");
                Require(slots.arraySize == CampaignRules.BossIds.Length && !display.GetComponentsInChildren<Collider>(true).Any(),
                    "The cabinet holds five nonblocking displays.");
                var context = ExpeditionScene.RequireContext(scene);
                var services = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<RefugeInteraction>());
                Require(services.Select(service => service.Service).OrderBy(service => service)
                    .SequenceEqual(new[] { RefugeService.Contracts, RefugeService.Smith, RefugeService.Record, RefugeService.Preparation }),
                    "The four refuge services remain available after removing the permanent training station.");
                Require(context.PracticeSpawn != null && context.TrainingFocus != null && context.DummySpawn != null && context.EmitterSpawn != null &&
                    Vector3.Distance(context.PracticeSpawn.position, context.DummySpawn.position) > 3f,
                    "Solo practice retains valid anchors outside the removed station.");
                var fresh = new PlayerProfile { TutorialSkipped = true };
                var savedSeal = new PlayerProfile { TutorialSkipped = true };
                savedSeal.Seals.Add(CampaignRules.BossIds[0]);
                var progress = complete.Copy();
                progress.Hunts[0].Victories = 1;
                progress.Hunts[1].Victories = 3;
                progress.Achievements.Remove(CampaignRules.BossIds[0] + ":" + HuntMasteryRules.IdentityId(1));
                int hierarchySize = display.GetComponentsInChildren<Transform>(true).Length;
                string[] rankNames = { "Bloqueado", "Aprendiz", "Cazador", "Veterano", "Maestro" };
                foreach (var profile in new[] { complete, fresh, savedSeal, progress, complete })
                {
                    display.Draw(profile);
                    var title = (TMP_Text)data.FindProperty("display").objectReferenceValue;
                    Require(title.text.Contains("GREMIO SUPREMO") == profile.SupremeGuild, "Show the local campaign title.");
                    for (int i = 0; i < slots.arraySize; i++)
                    {
                        var slot = slots.GetArrayElementAtIndex(i);
                        var rank = HuntMasteryRules.Rank(profile, i + 1);
                        GameObject Item(string field) => (GameObject)slot.FindPropertyRelative(field).objectReferenceValue;
                        bool Active(string field) => Item(field).activeInHierarchy;
                        bool ownsSeal = profile.Seals.Contains(CampaignRules.BossIds[i]);
                        Require(Active("Seal") == ownsSeal && Active("MasterBadge") == (ownsSeal && rank == HuntRank.Master) &&
                            Active("VeteranTrim") == (ownsSeal && rank >= HuntRank.Veteran) &&
                            Active("Emblem") == (ownsSeal && (HuntMasteryRules.Merits(profile, i + 1) & HuntMerit.Identity) != 0),
                            "Seals and rank decorations follow the local saved record.");
                        var label = (TMP_Text)slot.FindPropertyRelative("RankLabel").objectReferenceValue;
                        Require(Item("Plaque").GetComponent<TMP_Text>().text == CampaignRules.BossNames[i] &&
                            label.text.Contains(rankNames[(int)rank]) &&
                            label.text.Contains(ownsSeal ? CampaignRules.SealNames[i] : "Sin sello"),
                            "Every alcove names the boss, seal state and mastery rank.");
                        var exhibit = Item("Exhibit");
                        Require(exhibit.activeInHierarchy == ownsSeal && exhibit.GetComponentInChildren<MeshFilter>(true)?.sharedMesh != null &&
                            exhibit.GetComponentInChildren<MeshRenderer>(true).bounds.size.y is > .45f and < 1.9f &&
                            exhibit.GetComponentInChildren<Fusion.NetworkObject>(true) == null,
                            "The first personal seal unlocks a full-size local 3D trophy with no network object.");
                    }
                }
                Require(display.GetComponentsInChildren<Transform>(true).Length == hierarchySize, "Redrawing never duplicates an award object.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }
    }
}

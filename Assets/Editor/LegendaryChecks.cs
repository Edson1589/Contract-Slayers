using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using ContractSlayers;
using Fusion;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class LegendaryChecks
    {
        [MenuItem("Contract Slayers/Validate Phase 13 (Edit Mode)")]
        public static void Run()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Legendary checks are edit-mode only.");
            CheckEncounters(); CheckFury(); CheckAccess(); CheckTrophies();
            string directory = Path.Combine(Path.GetTempPath(), "ContractSlayersPhase13Checks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                for (int peer = 0; peer < 4; peer++) CheckCampaign(Path.Combine(directory, "peer-" + peer + ".json"));
                CheckMigration(Path.Combine(directory, "v2.json"));
            }
            finally
            {
                Check(Path.GetDirectoryName(directory).TrimEnd(Path.DirectorySeparatorChar) == Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar) &&
                    Path.GetFileName(directory).StartsWith("ContractSlayersPhase13Checks-", StringComparison.Ordinal), "Unsafe fixture cleanup path.");
                Directory.Delete(directory, true);
            }
            ConditionChecks.Run();
            Check(UnityEngine.Object.FindObjectsByType<NetworkRunner>().Length == 0, "Checks must not start peers.");
            Debug.Log("Phase 13 edit-mode checks passed: 15 configured contracts, fixed Legendary conditions, alternating combos, fury thresholds/queue, all personal access masks, four independent fresh-profile campaign ledgers, repeat rewards, seal/title deduplication, failed final payment, v2 migration, trophies and phase 4-12 regressions. Gameplay, multiplayer, latency and builds NOT RUN.");
        }

        private static void CheckEncounters()
        {
            for (int boss = 1; boss <= 5; boss++)
            {
                var c = LegendarySetup.Contract(boss, 2); var normal = LegendarySetup.Contract(boss, 0);
                Check(c.IsAvailable && c.EncounterPrefab == normal.EncounterPrefab && c.Boss == normal.Boss && c.ArenaScenePath == normal.ArenaScenePath,
                    "Legendary reuses its own family encounter and arena.");
                var preparation = new SoloPreparation(); preparation.Propose(c);
                Check(preparation.Condition == EncounterConditionRules.Legendary(boss) && !preparation.SelectCondition(EncounterCondition.None) &&
                    preparation.Confirm() && preparation.TryStart(), "The mandatory condition is proposed automatically and cannot be removed.");
                for (int condition = 0; condition <= 4; condition++)
                    Check(EncounterConditionRules.Compatible(boss, 2, (EncounterCondition)condition) ==
                        ((EncounterCondition)condition == EncounterConditionRules.Legendary(boss)), "No generic condition can replace the fixed legendary modifier.");
                for (int count = 1; count <= 4; count++)
                {
                    float expected = 1 + .7f * (count - 1);
                    Check(Mathf.Approximately(c.Boss.MaxHealth * CampaignRules.BossHealthMultiplier(2) * CooperationRules.ParticipantScale(count), c.Boss.MaxHealth * 1.65f * expected) &&
                        CampaignRules.BossDamageMultiplier(2) == 1.35f, "Legendary health scales from Normal; damage never scales with group size.");
                }
                Check(c.ExpectedCoins == 250 && c.ExpectedExperience == 200 && c.ExpectedIron + c.ExpectedFangs + c.ExpectedCores == 4 &&
                    EncounterConditionRules.Coins(c.ExpectedCoins, 2, preparation.Condition) == 250, "Mandatory conditions have no optional-condition bonus.");
            }
            var ash = LegendarySetup.Contract(1, 2).EncounterPrefab.GetComponent<BossController>().Definition;
            int combos = 0;
            for (int sequence = 0; sequence < 24; sequence++)
                if (ash.Sequence(sequence, 1, 2) == BossPattern.Combo)
                { Check(BossRules.LegendaryComboStrikes(sequence) == 2 + combos % 2, "Consecutive legendary combos alternate two and three hits."); combos++; }
            Check(ash.LegendaryTripleOpener.Timing.Windup > ash.Combo[0].Timing.Windup &&
                BossVisuals.Cue(BossState.Preparation, BossPattern.Combo, 0, 1, 2) != BossVisuals.Cue(BossState.Preparation, BossPattern.Combo, 0, 1, 3),
                "Triple combo announces its count with a longer first anticipation.");
            Check(ash.Strikes(BossPattern.Combo, 1, 0) == 2 && ash.Strikes(BossPattern.Combo, 2, 0) == 3 && ash.Strikes(BossPattern.Combo, 1, 1) == 3,
                "Normal and Difficult combos retain their rules.");
            var beast = LegendarySetup.Contract(2, 2).EncounterPrefab.GetComponent<BossController>().Definition;
            Check(EncounterConditionRules.ChargeRecovery(EncounterCondition.ContinuousStalking, BossPattern.Charge, 0, 2, beast.ChargeLinkRecovery) < beast.ChargeLinkRecovery &&
                EncounterConditionRules.ChargeRecovery(EncounterCondition.ContinuousStalking, BossPattern.Charge, 1, 2, beast.Charge.Timing.Recovery) == beast.Charge.Timing.Recovery,
                "Stalking retains the final counterattack window after each pair.");
        }

        private static void CheckFury()
        {
            foreach (int rate in new[] { 30, 60, 120 })
            {
                float dt = 1f / rate; int start = 100, duration = CombatRules.Ticks(25, dt), exhaustion = CombatRules.Ticks(4, dt);
                var fury = new EncounterFury(); fury.ObserveHealth(51, 100, true);
                Check(!fury.TryStartPending(start, dt), "Fury cannot activate before its threshold.");
                fury.ObserveHealth(50, 100, true);
                Check(fury.TryStartPending(start, dt) && fury.StartedThresholds == 1 && fury.PendingThresholds == 0, "50 percent triggers once.");
                fury.ObserveHealth(20, 100, true);
                Check(fury.PendingThresholds == 2 && !fury.TryStartPending(start + 1, dt), "20 percent queues without overlapping active fury.");
                Check(!fury.Advance(start + duration - 1, dt, 4) && fury.Advance(start + duration, dt, 4), "First fury lasts exactly 25 seconds.");
                Check(!fury.TryStartPending(start + duration, dt) && fury.Stage == FuryStage.Exhausted, "Queued fury cannot consume the counterattack opening.");
                fury.Advance(start + duration + exhaustion - 1, dt, 4);
                Check(!fury.TryStartPending(start + duration + exhaustion - 1, dt), "All four seconds of exhaustion are retained.");
                fury.Advance(start + duration + exhaustion, dt, 4);
                Check(fury.TryStartPending(start + duration + exhaustion, dt) && fury.StartedThresholds == 3, "Second fury begins after exhaustion.");
                fury.ObserveHealth(1, 100, true);
                Check(fury.PendingThresholds == 0, "Repeated low-health observations never requeue a used threshold.");
                fury.Advance(start + duration * 2 + exhaustion, dt, 4);
                fury.Advance(start + duration * 2 + exhaustion * 2, dt, 4);
                Check(!fury.TryStartPending(int.MaxValue, dt) && fury.Stage == FuryStage.Finished, "Exactly two furies, with no third phase.");
                fury = default; fury.ObserveHealth(19, 100, true);
                Check(fury.PendingThresholds == 3 && fury.TryStartPending(start, dt) && fury.StartedThresholds == 1 && fury.PendingThresholds == 2,
                    "One hit crossing both thresholds schedules 50 percent before 20 percent.");
                fury = default; fury.ObserveHealth(0, 100, true);
                Check(!fury.TryStartPending(start, dt), "Lethal damage grants victory before any new fury.");
                fury = default; fury.ObserveHealth(19, 100, false); fury.TryStartPending(start, dt);
                fury.Advance(start + duration, dt, 4); fury.Advance(start + duration + exhaustion, dt, 4); fury.ObserveHealth(1, 100, false);
                Check(!fury.TryStartPending(start + duration + exhaustion, dt), "Centinela and Difficult fury trigger only once.");
                fury = default; Check(fury.Stage == FuryStage.None && fury.PendingThresholds == 0 && fury.StartedThresholds == 0, "Cleanup/retry clears the complete schedule.");
            }
        }

        private static void CheckAccess()
        {
            for (int normals = 0; normals < 32; normals++) for (int difficult = 0; difficult < 32; difficult++) for (int seals = 0; seals < 32; seals++)
            {
                if (!CampaignRules.ValidProgress(normals, difficult, seals)) continue;
                for (int boss = 1; boss <= 5; boss++) for (int level = 0; level < 3; level++)
                {
                    int bit = 1 << (boss - 1);
                    bool expected = level == 0 ? boss == 1 || (normals & (bit >> 1)) != 0 : level == 1 ? (normals & bit) != 0 :
                        (difficult & bit) != 0 && (boss == 5 ? (seals & 15) == 15 : CampaignRules.CountBits(normals) >= 3);
                    var member = new RoomMember { ProfileReceived = true, CanSave = true, Ready = true, NormalVictories = normals,
                        DifficultVictories = difficult, Seals = seals, Ability = ActiveAbility.Impulso };
                    for (int count = 1; count <= 4; count++)
                    {
                        var party = Enumerable.Repeat(member, count).ToArray();
                        Check(PrivateRoomRules.CanDepart(party, true, boss, level) == expected, "Every valid individual progression state obeys all fifteen access rules.");
                        party[count - 1].Ready = false;
                        Check(!PrivateRoomRules.CanDepart(party, true, boss, level), "One unconfirmed participant blocks departure.");
                    }
                    if (!expected)
                    {
                        var host = member; host.NormalVictories = host.DifficultVictories = 31; host.Seals = 15;
                        Check(!PrivateRoomRules.CanDepart(new[] { host, member }, true, boss, level), "An advanced host cannot bypass another hunter's prerequisite.");
                    }
                }
            }
        }

        private static void CheckCampaign(string path)
        {
            var progression = new PlayerProgression(new ProfileStore(path));
            int coins = 0, iron = 0, fangs = 0, cores = 0, xp = 0;
            for (int difficulty = 0; difficulty < 3; difficulty++) for (int boss = 1; boss <= 5; boss++)
            {
                var c = LegendarySetup.Contract(boss, difficulty);
                Check(CampaignRules.Eligible(progression.Profile, c.Id), "Fresh-profile route has no circular prerequisite or dead end.");
                if (difficulty == 0 && boss == 3) Check(!CampaignRules.Eligible(progression.Profile, CampaignRules.ContractId(1, 2)), "Two distinct Normals do not unlock a Legendary.");
                var receipt = Reward(c, "first-" + c.Id);
                if (difficulty == 2 && boss == 5)
                {
                    string before = JsonUtility.ToJson(progression.Profile);
                    using (var locked = new FileStream(path + ".tmp", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                        Check(!progression.TryReward(receipt, out _) && JsonUtility.ToJson(progression.Profile) == before && !progression.Profile.SupremeGuild,
                            "A failed final save grants neither payout, fifth seal nor title.");
                }
                Check(progression.TryReward(receipt, out var applied), "Earned completion is saved atomically.");
                Check(applied.GrantedSeal == (difficulty == 2 ? CampaignRules.BossIds[boss - 1] : null) &&
                    applied.GrantedSupremeGuild == (difficulty == 2 && boss == 5), "Only first Legendary victories grant their seal; only the fifth grants the title.");
                coins += c.ExpectedCoins; iron += c.ExpectedIron; fangs += c.ExpectedFangs; cores += c.ExpectedCores; xp += c.ExpectedExperience;
                string snapshot = JsonUtility.ToJson(progression.Profile);
                Check(progression.TryReward(receipt, out _) && JsonUtility.ToJson(progression.Profile) == snapshot, "Repeated delivery does not duplicate a payment or grant.");
                progression = new PlayerProgression(new ProfileStore(path));
                Check(progression.TryReward(receipt, out _) && JsonUtility.ToJson(progression.Profile) == snapshot &&
                    progression.Profile.Coins == coins && progression.Profile.Iron == iron && progression.Profile.Fangs == fangs && progression.Profile.Cores == cores && progression.Profile.Experience == xp,
                    "Reload preserves exact personal balances and payment deduplication.");
            }
            Check(progression.Profile.LegendarySeals.Count == 5 && progression.Profile.SupremeGuild && progression.Profile.UnlockedContracts.Count == 15 &&
                ExpeditionHud.RecordDescription(progression.Profile).Contains("TÍTULO: Gremio Supremo"), "Campaign completion persists while all fifteen contracts remain open.");
            for (int boss = 1; boss <= 5; boss++)
            {
                var receipt = Reward(LegendarySetup.Contract(boss, 2), "repeat-" + boss);
                Check(progression.TryReward(receipt, out var applied) && string.IsNullOrEmpty(applied.GrantedSeal) && !applied.GrantedSupremeGuild,
                    "A new Legendary attempt pays normally without granting another seal/title.");
            }
            progression = new PlayerProgression(new ProfileStore(path));
            Check(progression.Profile.Coins == coins + 1250 && progression.Profile.Experience == xp + 1000 && progression.Profile.LegendarySeals.Count == 5 &&
                progression.Profile.Rewards.Count == 20 && progression.Profile.Rewards.Count(r => r.GrantedSupremeGuild) == 1 && progression.Profile.Rewards.Count(r => !string.IsNullOrEmpty(r.GrantedSeal)) == 5,
                "Five repeat victories preserve exactly five seal grants and one title grant.");
            Check(progression.TryUpgrade(EquipmentSlot.Sword), "The smith remains usable after the final title.");
        }

        private static void CheckMigration(string path)
        {
            foreach (int seals in new[] { 0, 15, 31 })
            {
                var legacy = new PlayerProfile { Coins = 79 };
                for (int boss = 1; boss <= 5; boss++)
                {
                    legacy.Victories.Add(CampaignRules.ContractId(boss, 0)); legacy.Victories.Add(CampaignRules.ContractId(boss, 1));
                    if ((seals & (1 << (boss - 1))) != 0) { legacy.Victories.Add(CampaignRules.ContractId(boss, 2)); legacy.LegendarySeals.Add(CampaignRules.BossIds[boss - 1]); }
                }
                CampaignRules.Synchronize(legacy); legacy.Version = 2;
                string payload = JsonUtility.ToJson(legacy).Replace("\"SupremeGuild\":true", "\"SupremeGuild\":false");
                string checksum;
                using (var sha = SHA256.Create()) checksum = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(payload)));
                string original = JsonUtility.ToJson(new LegacyEnvelope { Version = 2, Payload = payload, Checksum = checksum });
                File.WriteAllText(path, original);
                var store = new ProfileStore(path); var restored = store.Load();
                Check(store.CanWrite && restored.Version == PlayerProfile.CurrentVersion && restored.SupremeGuild == (seals == 31) && restored.Coins == 79 &&
                    restored.Rewards.Count == 0 && File.ReadAllText(path) == original, "V2 migration derives title from saved seals without paying or eagerly overwriting.");
                Check(store.TrySave(restored, out _) && File.ReadAllText(path + ".bak") == original, "V2 migration preserves the old recoverable snapshot.");
            }
        }

        private static void CheckTrophies()
        {
            var scene = EditorSceneManager.OpenPreviewScene(TrialSession.RefugeScenePath);
            try
            {
                var trophies = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RefugeTrophies>()).Single();
                var profile = new PlayerProfile();
                for (int i = 0; i < 5; i++) profile.LegendarySeals.Add(CampaignRules.BossIds[i]);
                profile.SupremeGuild = true; trophies.Draw(profile);
                var text = trophies.GetComponent<TMP_Text>(); text.ForceMeshUpdate(true);
                Check(!text.isTextOverflowing && CampaignRules.SealNames.All(name => text.text.Contains("[X] " + name)) && text.text.Contains("TÍTULO: Gremio Supremo"),
                    "Refuge displays all five owned seals and the personal title without overflow.");
                trophies.Draw(new PlayerProfile());
                Check(!text.text.Contains("[X]") && !text.text.Contains("TÍTULO:"), "A different personal profile does not inherit the host's trophies.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static RewardReceipt Reward(ContractDefinition c, string attempt) => new RewardReceipt { AttemptId = attempt, ContractId = c.Id,
            RewardId = c.Id + ":" + attempt, Coins = c.ExpectedCoins, Iron = c.ExpectedIron, Fangs = c.ExpectedFangs, Cores = c.ExpectedCores, Experience = c.ExpectedExperience };
        [Serializable] private sealed class LegacyEnvelope { public int Version; public string Payload; public string Checksum; }
        private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}

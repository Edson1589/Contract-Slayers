using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Fusion;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class Phase2BChecks
    {
        [Serializable] private sealed class Envelope { public int Version; public string Payload, Checksum; }

        [MenuItem("Contract Slayers/Validate v0.2 Phase 2B (Edit Mode)")]
        public static void Run()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Phase 2B requires Edit Mode.");
            var scene = SceneManager.GetActiveScene(); bool dirty = scene.isDirty;
            string directory = Path.Combine(Path.GetTempPath(), "ContractSlayersPhase2BChecks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                CheckTreeAndCombat();
                CheckAchievements(Path.Combine(directory, "achievements.json"));
                CheckLocalLoop(Path.Combine(directory, "loop.json"));
                CheckV4Recovery(Path.Combine(directory, "v4.json"));
                Check(SceneManager.GetActiveScene() == scene && scene.isDirty == dirty, "Checks must preserve the active scene.");
                Debug.Log("Phase2B: PASS - unique 3/10-win and feat PM, 20-node/48-PM catalog, 2/10/30-PM configurations, caps, Replica, atomic purchases/reset, slot variants, journal/reload and v4 recovery. Edit Mode only; no runner or personal profile used.");
            }
            finally
            {
                string absolute = Path.GetFullPath(directory);
                Check(Path.GetDirectoryName(absolute).TrimEnd(Path.DirectorySeparatorChar) == Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar) &&
                    Path.GetFileName(absolute).StartsWith("ContractSlayersPhase2BChecks-", StringComparison.Ordinal), "Cleanup must stay inside this disposable fixture.");
                Directory.Delete(absolute, true);
            }
        }

        private static void CheckTreeAndCombat()
        {
            Check(UpgradeTreeRules.Ids.Length == 20 && UpgradeTreeRules.Ids.Distinct().Count() == 20, "Twenty stable node IDs.");
            var full = new TreeAllocation();
            for (int i = 0; i < 20; i++) full.Set(i, UpgradeTreeRules.MaxRank(i));
            Check(UpgradeTreeRules.Spent(full) == 48 && !UpgradeTreeRules.Valid(full, 100), "Full catalog costs 48 but active spending cannot exceed 30.");
            for (int branch = 0; branch < 4; branch++)
            {
                var tree = new TreeAllocation();
                for (int i = branch * 5; i < branch * 5 + 5; i++) tree.Set(i, UpgradeTreeRules.MaxRank(i));
                Check(UpgradeTreeRules.Spent(tree) == 12 && UpgradeTreeRules.Valid(tree, 12), "Each complete branch costs twelve and satisfies its prerequisites.");
                for (int offset = 2; offset < 5; offset++)
                { var orphan = new TreeAllocation(); orphan.Set(branch * 5 + offset, 1); Check(!UpgradeTreeRules.Valid(orphan, 30), "Dependent nodes require their named prerequisites."); }
            }
            var two = new TreeAllocation(); two.Set(0, 2);
            Check(UpgradeTreeRules.Valid(two, 2) && !UpgradeTreeRules.Valid(two, 1), "Two-PM configuration and insufficient balance.");
            var ten = new TreeAllocation(); ten.Set(0, 2); ten.Set(1, 2); ten.Set(2, 1); ten.Set(3, 1); ten.Set(4, 1);
            Check(UpgradeTreeRules.Valid(ten, 10) && UpgradeTreeRules.Spent(ten) == 10, "Ten-PM offensive configuration.");
            var thirty = Thirty();
            Check(UpgradeTreeRules.Spent(thirty) == 30 && UpgradeTreeRules.Valid(thirty, 30) && UpgradeTreeRules.Valid(thirty, 90), "Historical PM and active cap remain separate.");
            var invalid = thirty; invalid.Set(5, 1); invalid.Set(7, 2);
            Check(UpgradeTreeRules.Spent(invalid) == 31 && !UpgradeTreeRules.Valid(invalid, 31), "Thirty-one active PM are rejected.");
            invalid = default; invalid.Bits = 1UL << 50; Check(!UpgradeTreeRules.Valid(invalid, 30), "Unknown wire bits are rejected.");
            Near(UpgradeTreeRules.Damage(full, 3, HunterAction.Heavy, true, true, true, true), 1.30f, "Combined damage cap.");
            Near(UpgradeTreeRules.Damage(default, 0, HunterAction.Light1, false, true, false, false), .98f, "Ash sword tradeoff outside the reactive parry window.");
            Near(UpgradeTreeRules.Damage(default, 0, HunterAction.Light1, true, true, true, false), 1.06f, "Ash sword benefit replaces its ordinary-hit penalty.");
            Near(UpgradeTreeRules.Posture(full, 22, true, true), 22 * 1.14f + 17.6f, "Flat Replica posture follows percentage modifiers on the original base.");
            Near(UpgradeTreeRules.Magnitude(full), 1.10f, "Technique magnitude cap.");
            Near(UpgradeTreeRules.Cooldown(full), .90f, "Technique cooldown floor.");
            Near(UpgradeTreeRules.Block(default, 3, true) * 40, 27.2f, "GDD shield R3/solo Desafio example.");
            Near(UpgradeTreeRules.Block(full, 3, true), .65f, "Combined block reduction floor.");
            Near(UpgradeTreeRules.Mitigation(full), .04f, "Defense mitigation uses the confirmed base.");
            var attack = new AttackDefinition { Damage = 100, BlockCost = 40 };
            var blocked = CombatRules.ResolveDefense(attack, false, true, true, false, 100, .2f, 35, 1, .12f);
            Near(CombatRules.RoundApplied(blocked.Damage), 18, "Mitigation precedes shield absorption and final rounding.");
            Near(CombatRules.RoundApplied(16.5f), 17, "Halves round up.");
            var metrics = new HuntMetrics { Damage = 48, Phases = 3, PhaseContributions = 3 };
            Check(HuntResultRules.QualifiedForFeats(metrics, 2, 2400, 160, 3, true, true), "Group feat damage and phase boundary.");
            metrics.Damage = 0; metrics.Rescues = 1;
            Check(!HuntResultRules.QualifiedForFeats(metrics, 2, 2400, 160, 3, true, true), "Rescue alone does not qualify feats.");
            metrics.Damage = 48; metrics.Falls = 1;
            Check(!HuntResultRules.QualifiedForFeats(metrics, 2, 2400, 160, 3, true, true), "Any fall invalidates feats.");
            var replica = new ActiveAbilityState();
            Check(!replica.TryActivate(ActiveAbility.Replica, HunterAction.Ready, 100, .01f) && replica.ReadyTick == 0, "Replica without a validated parry starts no cooldown.");
            Check(replica.TryActivate(ActiveAbility.Replica, HunterAction.Ready, 100, .01f, full, true), "Recent parry permits Replica.");
            Check(replica.ReadyTick == 2440 && replica.ExpiresTick == 550 && replica.IsActive(549) && !replica.IsActive(550), "Tree scales cooldown and follow-up deadline.");
            Check(replica.TryConsumeReplica(549) && !replica.TryConsumeReplica(549), "Replica consumes its connecting-hit window once.");
            var breath = new ActiveAbilityState();
            Check(!breath.TryActivate(ActiveAbility.Aliento, HunterAction.Ready, 100, .01f, default, false, false) && breath.ReadyTick == 0, "Full stamina rejects Aliento without a cooldown.");
            var impulso = new ImpulsoState();
            Check(impulso.TryActivate(true, HunterAction.Ready, 100, .01f, full) && impulso.ReadyTick == 2350 && impulso.ExpiresTick == 650, "Impulso uses the same confirmed tree.");
            var challenge = new ChallengeState(); challenge.Request(PlayerRef.FromIndex(0), 1000, .01f, UpgradeTreeRules.UsageExtension(full));
            Check(challenge.ExpiresTick == 1550 && challenge.AtBoundary(1549, .01f, true) && !challenge.AtBoundary(1549, .01f, true),
                "H4 extends the activation deadline and the next sequence consumes the reservation once.");
            var member = PrivateRoomRules.Loadout(new PlayerProfile { CreditedPm = 30, Tree = thirty });
            Check(PrivateRoomRules.ValidLoadout(member), "Confirmed tree crosses the shared loadout boundary.");
            member.CreditedPm = 29; Check(!PrivateRoomRules.ValidLoadout(member), "Authority rejects an unearned tree.");
            Check(Marshal.SizeOf(typeof(RoomMember)) + 32 <= RpcAttribute.MaxPayloadSize && Marshal.SizeOf(typeof(HuntResultMessage)) + 32 <= RpcAttribute.MaxPayloadSize,
                "Both messages fit Fusion's installed RPC payload budget.");
        }

        private static TreeAllocation Thirty()
        {
            var tree = new TreeAllocation();
            for (int branch = 0; branch < 4; branch++)
            { tree.Set(branch * 5, 2); tree.Set(branch * 5 + 1, 2); tree.Set(branch * 5 + 2, branch == 0 ? 2 : 1); }
            tree.Set(3, 1); tree.Set(4, 1);
            return tree;
        }

        private static RewardReceipt Win(PlayerProfile profile, int boss = 1, bool feats = true)
        {
            var receipt = HuntResultRules.Create(profile.ProfileId, Guid.NewGuid().ToString("N"), boss, AttemptPhase.Victory,
                new HuntMetrics { Damage = 100, Phases = 3, PhaseContributions = 3, Parries = 2, ThrustParries = 2 }, 1, 90, true);
            receipt.FeatEligible = feats;
            return receipt;
        }

        private static void CheckAchievements(string path)
        {
            var p = new PlayerProgression(new ProfileStore(path));
            var receipt = Win(p.Profile);
            Check(p.TryReward(receipt, out var saved) && saved.GrantedPm == 4 && p.Profile.CreditedPm == 4 &&
                p.Profile.Achievements.Contains("ash-guardian:perfect-guard"), "First flawless win grants four PM and the zero-PM identity emblem.");
            Check(p.TryReward(receipt, out _) && p.TryReward(saved, out _) && p.Profile.Hunts.Single().Victories == 1, "Raw/saved duplicates do not repeat counters or PM.");
            for (int i = 2; i <= 11; i++)
            {
                receipt = Win(p.Profile);
                Check(p.TryReward(receipt, out saved) && saved.GrantedPm == (i == 3 || i == 10 ? 1 : 0), "Only exact unique milestone rewards pay.");
            }
            Check(p.Profile.CreditedPm == 6 && p.Profile.Hunts.Single().NoDamageWins == 11 && p.Profile.Hunts.Single().NoHealingWins == 11,
                "Repeat feats increase counters without exceeding six unique boss PM.");
            for (int boss = 2; boss <= 5; boss++) for (int i = 0; i < 10; i++) Check(p.TryReward(Win(p.Profile, boss), out _), "Disposable campaign milestone fixture.");
            Check(p.Profile.CreditedPm == 30, "Five bosses award at most thirty campaign PM.");
            var reload = new PlayerProgression(new ProfileStore(path));
            Check(reload.Profile.CreditedPm == 30 && reload.TryReward(receipt, out _) && reload.Profile.CreditedPm == 30, "Unique PM persist across reload.");
            var bad = Win(p.Profile); bad.Result = AttemptPhase.Defeat;
            Check(!p.TryReward(bad, out _), "A forged feat defeat is rejected.");
            var q = new PlayerProgression(new ProfileStore(path + ".flags"));
            var flags = Win(q.Profile); flags.Metrics.Flasks = 1; flags.Metrics.LifeLost = .1f;
            Check(q.TryReward(flags, out saved) && saved.GrantedPm == 2 && q.Profile.Hunts.Single().NoDamageWins == 0 && q.Profile.Hunts.Single().NoHealingWins == 0,
                "Full-health flask application and block chip each invalidate their feat.");
            flags = Win(q.Profile); flags.Metrics.HealingReceived = 1;
            Check(q.TryReward(flags, out _) && q.Profile.Hunts.Single().NoDamageWins == 1 && q.Profile.Hunts.Single().NoHealingWins == 0, "Received healing invalidates only no-healing.");
        }

        private static void CheckLocalLoop(string path)
        {
            var p = new PlayerProgression(new ProfileStore(path));
            Check(p.TrySkipTutorial() && p.TryReward(Win(p.Profile, feats: false), out _) && p.Profile.CreditedPm == 2, "Fresh profile receives Guardian payment and two first-win PM.");
            Check(p.TryBuyNode(5, 1) && p.TryBuyNode(5, 1) && p.Profile.AvailablePoints == 1, "Duplicate node confirmation charges once.");
            string before = JsonUtility.ToJson(p.Profile);
            Check(!p.TryBuyNode(9, 1) && JsonUtility.ToJson(p.Profile) == before, "Missing prerequisites leave the profile unchanged.");
            Check(p.TryUpgrade(EquipmentSlot.Sword, 1) && p.TryUpgrade(EquipmentSlot.Sword, 1) && p.Profile.Coins == 20 && p.Profile.GuildFragments == 0 && p.Profile.Iron == 2,
                "R1 costs exactly 100 coins and one fragment, and duplicate requests do not charge again.");
            Check(p.TryReward(Win(p.Profile, feats: false), out _) && p.TryCraftAshSword() && p.TryCraftAshSword() && p.Profile.Coins == 0 && p.Profile.Iron == 2, "Second win affords the unique sword recipe; duplicate craft is free.");
            Check(p.TryEquipSword(true) && p.TryEquipAbility(ActiveAbility.Replica) && p.Profile.SwordRank == 1 && p.TryEquipSword(false) && p.Profile.SwordRank == 1 && p.TryEquipSword(true), "Variant changes preserve slot rank and Replica unlocks on first victory.");
            Directory.CreateDirectory(path + ".tmp"); before = JsonUtility.ToJson(p.Profile);
            Check(!p.TryResetTree() && JsonUtility.ToJson(p.Profile) == before, "Failed reset commit preserves allocation and balance.");
            Directory.Delete(path + ".tmp");
            Check(p.TryResetTree() && p.Profile.AvailablePoints == 2 && p.TryBuyNode(10, 2) == false && p.TryBuyNode(10, 1), "Free reset refunds every invested PM and rejects skipped ranks.");
            var reload = new PlayerProgression(new ProfileStore(path));
            Check(reload.Profile.AshSwordOwned && reload.Profile.AshSwordEquipped && reload.Profile.SwordRank == 1 && reload.Profile.Tree.Rank(10) == 1 &&
                reload.Profile.EquippedAbility == "replica-de-ceniza" && CampaignRules.Eligible(reload.Profile, PlayerProfile.InitialContractId), "Reload preserves equipment, allocation, rewards and repeatable access.");
            var storage = new ProfileStore(path + ".ranks"); var seed = storage.Load(); seed.Coins = 5000; seed.GuildFragments = 40;
            seed.CreditedPm = 30; seed.Tree = Thirty();
            Check(storage.TrySave(seed, out _), "Rank fixture uses isolated resources.");
            var ranks = new PlayerProgression(new ProfileStore(path + ".ranks"));
            Check(ranks.TryResetTree() && ranks.Profile.AvailablePoints == 30 && ranks.Profile.Coins == 5000 && ranks.Profile.GuildFragments == 40,
                "Reset refunds all thirty invested PM without changing currency.");
            var allocation = Thirty();
            for (int node = 0; node < 20; node++)
                for (int rank = 1; rank <= allocation.Rank(node); rank++) Check(ranks.TryBuyNode(node, rank), "Thirty-PM configuration buys through the transaction API.");
            Check(ranks.Profile.AvailablePoints == 0 && ranks.Profile.Tree.Bits == allocation.Bits, "All thirty PM and their configuration commit coherently.");
            foreach (EquipmentSlot slot in Enum.GetValues(typeof(EquipmentSlot)))
            {
                for (int rank = 1; rank <= EquipmentRules.MaxRank(slot); rank++) Check(ranks.TryUpgrade(slot, rank), "Sequential slot rank purchase.");
                Check(!ranks.TryUpgrade(slot, EquipmentRules.MaxRank(slot) + 1), "Every slot enforces its cap.");
            }
        }

        private static void CheckV4Recovery(string path)
        {
            var profile = new PlayerProfile { Version = 4, Coins = 37, SwordRank = 2, TutorialSkipped = true };
            var receipt = Win(profile, feats: false);
            WriteEnvelope(path, 4, JsonUtility.ToJson(profile));
            Directory.CreateDirectory(path + ".receipts");
            WriteEnvelope(Path.Combine(path + ".receipts", receipt.AttemptId + ".json"), 4, JsonUtility.ToJson(receipt));
            var p = new PlayerProgression(new ProfileStore(path));
            Check(p.CanSave && p.Profile.Version == PlayerProfile.CurrentVersion && p.Profile.ProfileId == profile.ProfileId && p.Profile.Coins == 157 && p.Profile.SwordRank == 2 && p.Profile.CreditedPm == 2,
                "V4 migration preserves identity/ranks and replays a pending old journal once.");
            Check(Directory.GetFiles(Path.GetDirectoryName(path), Path.GetFileName(path) + ".legacy-*.json").Length == 1, "Original v4 envelope is archived.");
            p = new PlayerProgression(new ProfileStore(path));
            Check(p.Profile.Coins == 157 && p.Profile.Hunts.Single().Victories == 1, "Second load does not repeat migration or payment.");
            File.WriteAllText(path, "truncated");
            p = new PlayerProgression(new ProfileStore(path));
            Check(p.CanSave && p.Profile.Coins == 157 && p.Profile.ProfileId == profile.ProfileId, "Migrated backup and old journal recover without duplication.");
            var malformed = new PlayerProfile { Version = 4, Seals = new System.Collections.Generic.List<string> { "unknown-boss" } };
            string badPath = path + ".malformed"; WriteEnvelope(badPath, 4, JsonUtility.ToJson(malformed));
            string original = File.ReadAllText(badPath);
            var invalidStore = new ProfileStore(badPath); invalidStore.Load();
            Check(!invalidStore.CanWrite && File.ReadAllText(badPath) == original, "Malformed v4 IDs are preserved and block writes without crashing.");
        }

        private static void WriteEnvelope(string path, int version, string payload)
        {
            string checksum;
            using (var hash = SHA256.Create()) checksum = Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(payload)));
            File.WriteAllText(path, JsonUtility.ToJson(new Envelope { Version = version, Payload = payload, Checksum = checksum }));
        }
        private static void Near(float actual, float expected, string message) => Check(Mathf.Abs(actual - expected) < .0001f, message + $" ({actual} != {expected})");
        private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}

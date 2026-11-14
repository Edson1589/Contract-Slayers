using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class Phase4CChecks
    {
        [MenuItem("Contract Slayers/Validate v0.2 Phase 4C (Edit Mode)")]
        public static void Run()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode && !NetworkRunner.Instances.Any(), "Edit Mode without peers required.");
            var active = SceneManager.GetActiveScene(); bool dirty = active.isDirty;
            var data = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(FinalBossSetup.SovereignData);
            CheckEncounter(data); CheckTechniques(); CheckAssets(data);
            string directory = Path.Combine(Path.GetTempPath(), "cs-phase4c-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                int[][] orders = { new[] { 2, 3, 4 }, new[] { 2, 4, 3 }, new[] { 3, 2, 4 }, new[] { 3, 4, 2 }, new[] { 4, 2, 3 }, new[] { 4, 3, 2 } };
                for (int order = 0; order < orders.Length; order++)
                    for (int size = 1; size <= 4; size++) CheckRoute(Path.Combine(directory, order + "-" + size + ".json"), orders[order], size);
                CheckEquipment(Path.Combine(directory, "equipment.json"));
                CheckMigration(Path.Combine(directory, "v7.json"));
                CheckIdentity(Path.Combine(directory, "identity"));
            }
            finally
            {
                Check(Path.GetDirectoryName(Path.GetFullPath(directory)).TrimEnd(Path.DirectorySeparatorChar) == Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar) &&
                    Path.GetFileName(directory).StartsWith("cs-phase4c-", StringComparison.Ordinal), "Safe disposable fixture cleanup.");
                Directory.Delete(directory, true);
            }
            Check(SceneManager.GetActiveScene() == active && active.isDirty == dirty && !NetworkRunner.Instances.Any(), "Preserve scene and zero peers.");
            Debug.Log("Phase4C: PASS - Sovereign data/chains/55%-20% thresholds, 30/60/120-Hz timing, collapse geometry, seven slots/five recipes/eight techniques, caps, 24 independent campaign fixtures, personal receipts/identity/deduplication/reload/v7 migration, original heavy-family prefab/arena. Edit Mode only; gameplay, peers, latency and base-gear victories NOT RUN.");
        }

        private static void CheckEncounter(BossCombatDefinition d)
        {
            Check(d != null && d.Variant == BossVariant.Sovereign && d.Family == BossFamily.Guardian, "Existing heavy family.");
            Near(d.Boss.MaxHealth, 3600); Near(d.Boss.MaxPosture, 230); Near(d.TransitionDuration, 1.2f); Near(d.PostureBreakDuration, 3);
            Near(d.CoreDamageMultiplier, 1); Near(d.VulnerableDamageMultiplier, 1);
            Strike(d.Sweep, 28, .74f, .95f); Strike(d.Punch, 25, .86f, 0); Strike(d.SecondPunch, 33, .44f, 1.45f);
            Strike(d.Stomp, 27, 1.05f, 1.35f); Strike(d.DoubleSlam, 40, 1.10f, 2.20f);
            Check(!d.Sweep.Unblockable && !d.Punch.Unblockable && d.SecondPunch.Unblockable && d.Stomp.Unblockable && d.DoubleSlam.Unblockable, "B/B-U/U/U defenses.");
            Check(!LaterBossRules.ShouldTransition(0, 100, 1) && !LaterBossRules.ShouldTransition(56, 100, 1) &&
                LaterBossRules.ShouldTransition(55, 100, 1) && !LaterBossRules.ShouldTransition(21, 100, 2) &&
                LaterBossRules.ShouldTransition(20, 100, 2) && !LaterBossRules.ShouldTransition(1, 100, 3), "Inclusive latched thresholds and lethal precedence.");
            int phase = 1; while (LaterBossRules.ShouldTransition(10, 100, phase)) phase++;
            Check(phase == 3, "A nonlethal multi-threshold hit queues both transitions in order.");
            var first = BossPattern.RoyalWaveChain; var second = BossPattern.RoyalAreaChain;
            Check(d.ActionPattern(first, 0) == BossPattern.Sweep && d.ActionPattern(first, 1) == BossPattern.Stomp && d.ActionPattern(first, 2) == BossPattern.DoubleSlam &&
                d.Attack(second, 0) == d.Punch && d.Attack(second, 1) == d.SecondPunch && d.ActionPattern(second, 2) == BossPattern.DoubleSlam && d.ActionPattern(second, 3) == BossPattern.Stomp, "Both exact chains retain the frontal pair.");
            for (int n = 0; n < 12; n++)
            {
                Check(d.Sequence(n, 1, 0) == new[] { BossPattern.Sweep, BossPattern.FrontalPair, BossPattern.Stomp }[n % 3], "Phase-one rotation.");
                Check(d.Sequence(n, 3, 0) == (n % 2 == 0 ? first : second), "Last phase alternates both chains.");
            }
            foreach (var pattern in new[] { first, second })
                for (int step = 0; step < d.Strikes(pattern, 3, 0); step++)
                {
                    int count = d.Strikes(pattern, 3, 0);
                    Check(LaterBossRules.CoreOpen(BossState.Recovery, pattern, step, count) == (step == count - 1) &&
                        !LaterBossRules.CoreOpen(BossState.Preparation, pattern, step, count), "Only final recovery exposes core.");
                    Near(d.Recovery(pattern, step, 3, 0), step == count - 1 ? (pattern == first ? 2.20f : 2.35f) : pattern == second && step == 0 ? 0 : .30f);
                }
            foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                Near((CombatRules.Ticks(d.Punch.Timing.Active, delta) + CombatRules.Ticks(d.SecondPunch.Timing.Windup, delta)) * delta, .62f, 2 * delta);
                Near(GuardianRules.WaveRadius(d, CombatRules.Ticks(d.Stomp.Timing.Windup, delta) + CombatRules.Ticks(d.Stomp.Timing.Active, delta) - 1, delta), d.Stomp.Range);
            }
            for (int x = -8; x <= 8; x++) for (int z = -8; z <= 8; z++)
            {
                var point = new Vector3(x, 0, z);
                bool danger = LaterBossRules.InCollapse(point, Vector3.zero, Quaternion.identity, d.DoubleSlam.Range);
                Check(danger == (point.sqrMagnitude <= d.DoubleSlam.Range * d.DoubleSlam.Range && Mathf.Abs(z) > LaterBossRules.CorridorHalfWidth), "Continuous lateral corridor and outer exit.");
                Check(danger == LaterBossRules.InCollapse(Quaternion.Euler(0, 73, 0) * point, Vector3.zero, Quaternion.Euler(0, 73, 0), d.DoubleSlam.Range), "Committed orientation preserves safe geometry.");
            }
        }

        private static void CheckTechniques()
        {
            Check(Enum.GetValues(typeof(ActiveAbility)).Length == 8 && Enum.GetValues(typeof(EquipmentSlot)).Length == 7, "Complete catalogs.");
            foreach (ActiveAbility ability in Enum.GetValues(typeof(ActiveAbility)))
                Check(CampaignRules.Ability(CampaignRules.AbilityId(ability)) == ability && CampaignRules.AbilityUnlocked(ability, 31), "Stable ability IDs and full unlocks.");
            var state = new ActiveAbilityState();
            Check(state.TryActivate(ActiveAbility.Juramento, HunterAction.Ready, 0, .01f) && state.ExpiresTick == 600 && state.ReadyTick == 4000 &&
                !state.TryActivate(ActiveAbility.Juramento, HunterAction.Ready, 1, .01f), "Juramento six-second window and forty-second cooldown.");
            Check(state.TryConsumeReplica(599) && !state.TryConsumeReplica(599), "One connecting use, no second payment of effect.");
            state = new ActiveAbilityState(); state.TryActivate(ActiveAbility.Juramento, HunterAction.Ready, 0, .01f);
            Check(!state.TryConsumeReplica(600), "Expired techniques do not consume a hit bonus.");
            Near(UpgradeTreeRules.Damage(default, 0, HunterAction.Light1, false, false, false, false, juramento: true), 1.15f);
            Near(UpgradeTreeRules.Posture(default, 22, true, false, juramento: true), 25.3f);
            Near(UpgradeTreeRules.Damage(default, 3, HunterAction.Heavy, false, false, false, true, juramento: true), 1.30f);
            var tree = new TreeAllocation(); tree.Set(1, 2); tree.Set(2, 2); tree.Set(6, 2); tree.Set(11, 2);
            Near(UpgradeTreeRules.Posture(tree, 22, true, false, crypt: true, finalRecovery: true, gauntlets: 2, juramento: true), 22 * 1.35f);
            Near(UpgradeTreeRules.Mitigation(tree, true, 2, true), .12f); Near(UpgradeTreeRules.Speed(tree, 2, false), 1.07f);
            Near(UpgradeTreeRules.Speed(default, 0, true), .98f); Near(UpgradeTreeRules.FlaskFraction(0), .40f); Near(UpgradeTreeRules.FlaskFraction(1), .44f);
            float health = 1; int charges = 3;
            Check(CombatRules.TryApplyFlask(ref health, ref charges, 100, UpgradeTreeRules.FlaskFraction(1)) && charges == 2 && health == 45, "Upgraded flask restores 44 health with one charge.");
            Check(PrivateRoomRules.Protocol == "CS04C:1" && Marshal.SizeOf(typeof(RoomMember)) < 512 && Marshal.SizeOf(typeof(HuntResultMessage)) < 512, "Versioned RPC payloads fit Fusion budget.");
        }

        private static void CheckRoute(string path, int[] order, int size)
        {
            var p = new PlayerProgression(new ProfileStore(path));
            Check(p.TrySkipTutorial() && p.Profile.UnlockedContracts.SequenceEqual(new[] { PlayerProfile.InitialContractId }), "Fresh profile opens Guardian only.");
            int[] route = new[] { 1 }.Concat(order).Concat(new[] { 5 }).ToArray();
            foreach (int boss in route)
            {
                Check(CampaignRules.Eligible(p.Profile, CampaignRules.ContractId(boss, 0)), "Personal seal access.");
                var receipt = Reward(p.Profile, boss, size); var wire = HuntResultMessage.From(receipt).Receipt();
                Check(p.TryReward(wire, out _), "Personal receipt wire round trip and save.");
                string snapshot = JsonUtility.ToJson(p.Profile);
                p = new PlayerProgression(new ProfileStore(path));
                Check(p.TryReward(wire, out _) && snapshot == JsonUtility.ToJson(p.Profile), "Reload and duplicate result never repay.");
                if (boss == 1) Check(new[] { 2, 3, 4 }.All(b => CampaignRules.Eligible(p.Profile, CampaignRules.ContractId(b, 0))), "Guardian opens intermediates in parallel.");
                Check(CampaignRules.Eligible(p.Profile, CampaignRules.ContractId(5, 0)) == ((CampaignRules.SealMask(p.Profile) & 15) == 15), "Four personal seals open Sovereign.");
                Check(p.Profile.Tree.Bits == 0 && p.Profile.SwordRank == 0 && p.Profile.ShieldRank == 0 && p.Profile.EquippedAbility == PlayerProfile.ImpulsoId, "Progress never forces purchases, PM or boss technique.");
            }
            Check(p.Profile.SupremeGuild && p.Profile.Seals.Count == 5 && p.Profile.Coins == 895 && p.Profile.GuildFragments == 5 &&
                p.Profile.UnlockedAbilities.Count == 8 && p.Profile.Recipes.Count == 5 && p.Profile.CreditedPm == 10, "Full personal campaign totals/title/catalog.");
            Check(p.TryReward(Reward(p.Profile, 5, size), out var repeat) && string.IsNullOrEmpty(repeat.GrantedSeal) && !repeat.GrantedSupremeGuild && repeat.GrantedPm == 0 &&
                p.Profile.Coins == 1145 && p.Profile.RuinShards == 4, "Repeat pays resources without duplicate first rewards.");
            var member = PrivateRoomRules.Loadout(p.Profile); member.ProfileReceived = member.CanSave = member.Ready = true;
            var guest = PrivateRoomRules.Loadout(new PlayerProfile { TutorialSkipped = true }); guest.ProfileReceived = guest.CanSave = guest.Ready = true;
            Check(!PrivateRoomRules.CanDepart(new[] { member, guest }, true, 5), "An advanced host cannot unlock an ineligible guest.");
        }

        private static void CheckEquipment(string path)
        {
            var profile = new PlayerProfile { TutorialSkipped = true, Coins = 10000, GuildFragments = 100, Iron = 2, Fangs = 2, Cores = 2, CryptSteel = 2, RuinShards = 2 };
            profile.Seals.AddRange(CampaignRules.BossIds); CampaignRules.Synchronize(profile);
            var store = new ProfileStore(path); store.Load(); Check(store.TrySave(profile, out _), "Disposable equipped profile.");
            var p = new PlayerProgression(store);
            foreach (EquipmentSlot slot in Enum.GetValues(typeof(EquipmentSlot)))
            {
                for (int rank = 1; rank <= EquipmentRules.MaxRank(slot); rank++)
                {
                    int coins = p.Profile.Coins, fragments = p.Profile.GuildFragments;
                    Check(p.TryUpgrade(slot, rank) && p.Profile.Coins == coins - EquipmentRules.Coins(rank) && p.Profile.GuildFragments == fragments - rank, "Exact slot cost.");
                    string snapshot = JsonUtility.ToJson(p.Profile);
                    Check(p.TryUpgrade(slot, rank) && snapshot == JsonUtility.ToJson(p.Profile), "Repeated purchase is free and unchanged.");
                }
                string maximum = JsonUtility.ToJson(p.Profile);
                Check(!p.TryUpgrade(slot, EquipmentRules.MaxRank(slot) + 1) && maximum == JsonUtility.ToJson(p.Profile), "Each rank cap including unranked amulet.");
            }
            for (int boss = 1; boss <= 5; boss++)
            {
                int coins = p.Profile.Coins;
                Check(p.TryCraftBossPiece(boss) && p.Profile.Coins == coins - 140 && EquipmentRules.Material(p.Profile, boss) == 0 &&
                    p.TryCraftBossPiece(boss) && p.Profile.Coins == coins - 140 && p.TryEquipBossPiece(boss, true), "Five recipes consume only their exclusive material once.");
                Check(p.TryEquipBossPiece(boss, false) && p.TryEquipBossPiece(boss, true), "Guild and special variant switch free.");
            }
            Check(p.TryEquipAbility(ActiveAbility.Juramento) && p.TryEquipAbility(ActiveAbility.Corte) && p.TryEquipAbility(ActiveAbility.Juramento), "Exactly one equipped technique.");
            string saved = JsonUtility.ToJson(p.Profile); p = new PlayerProgression(new ProfileStore(path));
            Check(saved == JsonUtility.ToJson(p.Profile) && p.Profile.IsValid(), "All slots/pieces/technique persist together.");
            var member = PrivateRoomRules.Loadout(p.Profile);
            Check(PrivateRoomRules.ValidLoadout(member) && member.ArmorRank == 2 && member.BootsRank == 2 && member.FlaskRank == 1 && member.RuinArmor, "Full confirmed network loadout.");
            member.FlaskRank = 2; Check(!PrivateRoomRules.ValidLoadout(member), "Reject forged flask rank.");
            member = PrivateRoomRules.Loadout(p.Profile); member.Seals = member.NormalVictories = 15;
            Check(!PrivateRoomRules.ValidLoadout(member), "Ruin armor and Juramento require personal access.");
            var empty = new PlayerProgression(new ProfileStore(path + ".empty"));
            string before = JsonUtility.ToJson(empty.Profile);
            Check(!empty.TryCraftBossPiece(5) && !empty.TryUpgrade(EquipmentSlot.Armor) && before == JsonUtility.ToJson(empty.Profile), "Failed purchases do not mutate resources.");
        }

        private static void CheckIdentity(string path)
        {
            for (int mask = 0; mask <= 3; mask++)
            {
                var p = new PlayerProgression(new ProfileStore(path + mask)); var r = Reward(p.Profile, 5, 1);
                r.Metrics.RoyalRecoveryMask = mask; r.Metrics.Flasks = 1; r.Metrics.LifeLost = 1; r.FeatEligible = true;
                Check(p.TryReward(r, out var paid) && p.Profile.Achievements.Contains(CampaignRules.BossIds[4] + ":siege-end") == (mask == 3) && paid.GrantedPm == 2, "Both final chains in one apt victory, zero extra PM.");
                r = Reward(p.Profile, 5, 1); r.Metrics.RoyalRecoveryMask = 3; r.Metrics.Falls = 1;
                Check(p.TryReward(r, out _) && p.Profile.Achievements.Contains(CampaignRules.BossIds[4] + ":siege-end") == (mask == 3), "A fall cannot grant a new identity emblem.");
            }
            var metrics = new HuntMetrics(); metrics.PunishRoyal(BossPattern.RoyalWaveChain); metrics.PunishRoyal(BossPattern.RoyalWaveChain);
            Check(metrics.RoyalRecoveryMask == 1, "Repeated hits on one chain cannot fill both bits.");
            metrics.PunishRoyal(BossPattern.RoyalAreaChain); Check(metrics.RoyalRecoveryMask == 3, "Distinct final chains complete identity.");
        }

        private static void CheckMigration(string path)
        {
            var profile = new PlayerProfile { Version = 7, TutorialSkipped = true, Coins = 432, SwordRank = 2, ShieldRank = 1, CreditedPm = 2 };
            profile.Seals.Add(CampaignRules.BossIds[0]); CampaignRules.Synchronize(profile);
            string payload = JsonUtility.ToJson(profile), digest;
            using (var hash = System.Security.Cryptography.SHA256.Create()) digest = Convert.ToBase64String(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(payload)));
            File.WriteAllText(path, JsonUtility.ToJson(new Envelope { Version = 7, Payload = payload, Checksum = digest }));
            var p = new PlayerProgression(new ProfileStore(path));
            Check(p.CanSave && p.Profile.Version == 8 && p.Profile.ProfileId == profile.ProfileId && p.Profile.Coins == 432 && p.Profile.SwordRank == 2 &&
                p.Profile.ShieldRank == 1 && p.Profile.Seals.SequenceEqual(profile.Seals) && p.Profile.ArmorRank == 0 && p.Profile.BootsRank == 0 && p.Profile.FlaskRank == 0 && !p.Profile.RuinArmorOwned,
                "v7 copy migration preserves identity/progress and defaults new slots.");
            Check(new PlayerProgression(new ProfileStore(path)).Profile.Coins == 432, "Migration does not pay again.");
        }

        private static void CheckAssets(BossCombatDefinition data)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FinalBossSetup.SovereignPrefab); var obj = prefab.GetComponent<NetworkObject>();
            Check(PrefabUtility.GetPrefabAssetType(prefab) == PrefabAssetType.Variant && prefab.GetComponents<BossController>().Length == 1 && prefab.GetComponent<GuardianVisuals>() != null &&
                prefab.GetComponent<NetworkTransform>() != null && new SerializedObject(prefab.GetComponent<BossController>()).FindProperty("definition").objectReferenceValue == data &&
                prefab.GetComponentsInChildren<NetworkBehaviour>(true).All(b => obj.NetworkedBehaviours.Contains(b)), "Original baked heavy-family prefab and authoritative root.");
            Check(Fusion.Editor.NetworkProjectConfigUtilities.TryGetPrefabId(FinalBossSetup.SovereignPrefab, out var id) && id.IsValid, "Existing Fusion registration.");
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, preview); var visuals = root.GetComponent<GuardianVisuals>();
                visuals.DrawWarning(BossState.Preparation, BossPattern.RoyalWaveChain, Vector3.zero, Vector3.zero, Quaternion.identity, 0, 1f / 60, 2);
                var lines = new[] { root.transform.Find("AttackBoundary").GetComponent<LineRenderer>(), root.transform.Find("InnerWaveFront").GetComponent<LineRenderer>() };
                Check(lines.All(l => l.enabled && l.positionCount == 34), "Two bounded collapse sectors expose corridor through shape.");
                visuals.DrawWarning(BossState.Preparation, BossPattern.RoyalAreaChain, Vector3.zero, Vector3.zero, Quaternion.identity, 0, 1f / 60, 3);
                Check(lines[0].positionCount == 65 && !lines[1].enabled, "Following pulse replaces collapse with no residual floor.");
                visuals.ApplyPose(BossState.Recovery, BossPattern.Stomp, 3, 1, 1, true, 0);
                Check(root.transform.Find("GuardianVisualRoot/CoreCoverPivot").localScale.x < .5f && root.transform.position == Vector3.zero, "Open core does not move root.");
                visuals.ApplyPose(BossState.Preparation, BossPattern.Stomp, 1, 1, 0, false, 0);
                Check(root.transform.Find("GuardianVisualRoot/CoreCoverPivot").localScale.x < .5f, "Pulse windup reveals the lit core before impact.");
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
            var previous = SceneManager.GetActiveScene(); var scene = EditorSceneManager.OpenScene(FinalBossSetup.ThronePath, OpenSceneMode.Additive);
            try
            {
                var context = ExpeditionScene.RequireContext(scene); var roots = scene.GetRootGameObjects();
                Check(!context.IsAtThreshold(context.HunterSpawn.position) && context.Threshold.isTrigger && !context.ArenaGate.enabled &&
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(roots.Single(r => r.name == "ModularRuins")) == GuardianSetup.RuinsPath, "Retained safe vestibule and modular chamber.");
                var colliders = roots.SelectMany(r => r.GetComponentsInChildren<Collider>()).Where(c => c.enabled && !c.isTrigger).ToArray();
                foreach (int side in new[] { -1, 1 }) for (int z = -10; z <= 16; z += 2)
                    Check(!colliders.Any(c => c.bounds.Intersects(new Bounds(new Vector3(side * 10, 1, z), new Vector3(2, 1.6f, 1.6f)))), "Sampled continuous lateral camera/hunter routes.");
            }
            finally { EditorSceneManager.CloseScene(scene, true); SceneManager.SetActiveScene(previous); }
        }

        private static RewardReceipt Reward(PlayerProfile p, int boss, int size)
        {
            var metrics = new HuntMetrics { Damage = 500, Posture = 50, Contributions = 2, LastContributionTick = 180,
                Phases = boss == 5 ? 7 : 3, PhaseContributions = boss == 5 ? 7 : 3, LifeLost = 1, Flasks = 1 };
            return HuntResultRules.Create(p.ProfileId, Guid.NewGuid().ToString("N"), boss, AttemptPhase.Victory, metrics, size, 180, true);
        }
        [Serializable] private sealed class Envelope { public int Version; public string Payload, Checksum; }
        private static void Strike(AttackDefinition a, float damage, float windup, float recovery) { Near(a.Damage, damage); Near(a.Timing.Windup, windup); Near(a.Timing.Recovery, recovery); }
        private static void Near(float actual, float expected, float tolerance = .001f) => Check(Mathf.Abs(actual - expected) < tolerance, "Expected " + expected + ", got " + actual);
        private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}

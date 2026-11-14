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
    public static class Phase4BChecks
    {
        [MenuItem("Contract Slayers/Validate v0.2 Phase 4B (Edit Mode)")]
        public static void Run()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Phase 4B requires Edit Mode.");
            var active = SceneManager.GetActiveScene(); bool dirty = active.isDirty;
            var monolith = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(GuardianSetup.DataPath);
            var crypt = AssetDatabase.LoadAssetAtPath<BossCombatDefinition>(FinalBossSetup.ExecutionerData);
            CheckData(monolith, crypt); CheckOptions(); CheckIdentity();
            CheckAssets(GuardianSetup.PrefabPath, monolith, 3, GuardianSetup.ArenaPath);
            CheckAssets(FinalBossSetup.ExecutionerPrefab, crypt, 4, FinalBossSetup.CryptPath);
            CheckArena(GuardianSetup.ArenaPath); CheckArena(FinalBossSetup.CryptPath);
            string directory = Path.Combine(Path.GetTempPath(), "cs-phase4b-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                foreach (int boss in new[] { 3, 4 }) CheckProgression(Path.Combine(directory, boss + ".json"), boss);
                CheckMigration(Path.Combine(directory, "v6.json"));
            }
            finally
            {
                Check(Path.GetDirectoryName(Path.GetFullPath(directory)).TrimEnd(Path.DirectorySeparatorChar) == Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar) &&
                    Path.GetFileName(directory).StartsWith("cs-phase4b-", StringComparison.Ordinal), "Safe fixture cleanup path.");
                Directory.Delete(directory, true);
            }
            Check(SceneManager.GetActiveScene() == active && active.isDirty == dirty && !NetworkRunner.Instances.Any(), "Preserve scene and zero peers.");
            Debug.Log("Phase4B: PASS - exact encounter data, 30/60/120-Hz paired waves, defenses/caps/techniques, sequence identities, four personal rewards, crafting/reload/v6 migration, original prefabs/rig/arenas and corridor samples. Edit Mode only; gameplay, peers, latency and starting-gear victories NOT RUN.");
        }

        private static void CheckData(BossCombatDefinition m, BossCombatDefinition c)
        {
            Check(m.IsMonolith && c.Variant == BossVariant.Executioner && c.Family == BossFamily.Humanoid, "Existing family identities.");
            Check(m.Boss.MaxHealth == 3000 && m.Boss.MaxPosture == 200 && c.Boss.MaxHealth == 2850 && c.Boss.MaxPosture == 175, "GDD base health/posture.");
            foreach (var data in new[] { m, c })
            {
                Near(data.TransitionDuration, 1.2f); Near(data.SequencePause, 0); Near(data.PostureBreakDuration, 3);
                Near(data.HeavyPostureMultiplier, 1); Near(data.VulnerableDamageMultiplier, 1); Near(data.CoreDamageMultiplier, 1);
                foreach (int size in Enumerable.Range(1, 4))
                    Near(CooperationRules.ScaledStat(data.Boss.MaxHealth, size), CombatRules.RoundApplied(data.Boss.MaxHealth * CooperationRules.ParticipantScale(size)));
                Check(BossRules.ShouldTransition(data.Boss.MaxHealth * .5f, data.Boss.MaxHealth, 1) &&
                    !BossRules.ShouldTransition(0, data.Boss.MaxHealth, 1) && !BossRules.ShouldTransition(1, data.Boss.MaxHealth, 2), "One nonlethal 50% transition.");
            }
            Strike(m.Punch, 28, .88f, 1); Strike(m.Sweep, 25, .72f, .95f); Strike(m.Stomp, 23, .95f, 1.25f);
            Strike(m.DoubleSlam, 38, 1.15f, 2.05f); Check(m.DoubleSlam.Unblockable && !m.Stomp.Unblockable && !m.Stomp.Parryable && m.Stomp.BlockCost == 50, "Hammer and special wave defense.");
            Check(Enumerable.Range(0, 4).Select(i => m.Sequence(i, 1, 0)).Distinct().Count() == 4, "All four Monolith patterns in phase one.");
            Check(m.Strikes(BossPattern.Stomp, 1, 0) == 1 && m.Strikes(BossPattern.Stomp, 2, 0) == 2 &&
                GuardianRules.CoreOpen(BossState.Recovery, BossPattern.DoubleSlam, 1, 2), "Paired pulse and final core window.");
            Strike(c.Combo[0], 22, .56f, .85f); Strike(c.Thrust, 26, .72f, 1.05f); Strike(c.Overhead, 37, 1.35f, 1.45f); Strike(c.Sweep, 25, .70f, 1.75f);
            Check(c.Thrust.Parryable && c.Overhead.Unblockable && !c.Sweep.Unblockable && c.Strikes(BossPattern.Execution, 1, 0) == 1 &&
                c.Strikes(BossPattern.Execution, 2, 0) == 2 && c.Strikes(BossPattern.Combo, 2, 0) == 1, "Distinct Crypt sequence, thrust and delayed sweep.");
            Near(c.AshWarning, c.Overhead.Timing.Windup); Near(c.AshDuration, 2.2f); Near(c.AshDamage.Damage, 14);
            var blocked = CombatRules.ResolveDefense(m.Stomp, false, true, true, true, 100, .2f, 35);
            Check(blocked.Outcome == DamageOutcome.Blocked && blocked.StaminaCost == 50, "Waves block at base 50 and never parry.");
            Check(CombatRules.ResolveDefense(m.Stomp, false, true, true, false, 50, .2f, 35).Outcome == DamageOutcome.GuardBroken, "Equal stamina breaks guard.");
            Check(CombatRules.ResolveDefense(c.Overhead, false, true, true, true, 100, .2f, 35, mitigation: .08f).Outcome == DamageOutcome.Hit, "Bastion never makes overhead blockable.");
            foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                float period = (CombatRules.Ticks(m.Stomp.Timing.Active, delta) + CombatRules.Ticks(m.Attack(BossPattern.Stomp, 1).Timing.Windup, delta)) * delta;
                Check(Mathf.Abs(period - .95f) <= 2 * delta, "Second pulse starts 0.95 seconds after first, within tick quantization.");
                for (int step = 0; step < 2; step++)
                {
                    var attack = m.Attack(BossPattern.Stomp, step); int start = CombatRules.Ticks(attack.Timing.Windup, delta);
                    int count = CombatRules.Ticks(attack.Timing.Active, delta); float previous = m.WaveStartRadius;
                    for (int tick = start; tick < start + count; tick++)
                    {
                        float current = GuardianRules.WaveRadius(m, tick, delta, step);
                        Check(current >= previous && current <= attack.Range, "Radial front is monotonic."); previous = current;
                    }
                    Near(previous, attack.Range);
                }
                var reservation = new ChallengeState(); reservation.Request(PlayerRef.FromIndex(1), 100, delta);
                Check(!reservation.AtBoundary(100 + CombatRules.Ticks(5, delta), delta, true), "Expired Desafio never redirects a later sequence.");
                reservation.Request(PlayerRef.FromIndex(1), 100, delta);
                Check(reservation.AtBoundary(101, delta, true) && !reservation.AtBoundary(102, delta, true), "Only the next sequence consumes Desafio.");
            }
        }

        private static void CheckOptions()
        {
            foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
                foreach (var ability in new[] { ActiveAbility.Bastion, ActiveAbility.Corte })
                {
                    var state = new ActiveAbilityState();
                    Check(state.TryActivate(ability, HunterAction.Ready, 100, delta) && !state.TryActivate(ability, HunterAction.Ready, 101, delta), "Technique has one valid activation/cooldown.");
                    Check(state.ExpiresTick == 100 + CombatRules.Ticks(5, delta) && state.ReadyTick == 100 + CombatRules.Ticks(CampaignRules.AbilityCooldown(ability), delta), "Exact technique deadlines.");
                    Check(state.IsActive(state.ExpiresTick - 1) && !state.IsActive(state.ExpiresTick), "Expired technique contributes nothing.");
                    if (ability == ActiveAbility.Corte) Check(state.TryConsumeReplica(101) && !state.TryConsumeReplica(101), "Connected heavy consumes Corte once.");
                }
            Near(UpgradeTreeRules.Posture(default, 22, true, false, corte: true), 40);
            Near(UpgradeTreeRules.Posture(default, 22, false, false, corte: true), 22);
            Near(UpgradeTreeRules.Posture(default, 22, true, false, crypt: true, finalRecovery: true), 23.76f);
            Near(UpgradeTreeRules.Posture(default, 22, true, false, crypt: true), 21.34f);
            Near(UpgradeTreeRules.Block(default, 0, false, true, true) * 50, 46);
            Near(UpgradeTreeRules.Block(default, 0, false, true, false) * 30, 31.2f);
            Near(UpgradeTreeRules.Block(default, 3, true) * 40, 27.2f);
            Near(UpgradeTreeRules.Block(default, 3, true, true, true), .65f);
            var tree = new TreeAllocation(); tree.Set(6, 2); tree.Set(16, 2); tree.Set(19, 1);
            Near(UpgradeTreeRules.Mitigation(default, true), .08f); Near(UpgradeTreeRules.Mitigation(tree, true), .12f);
            Check(Marshal.SizeOf(typeof(RoomMember)) + 32 <= RpcAttribute.MaxPayloadSize && Marshal.SizeOf(typeof(HuntResultMessage)) + 32 <= RpcAttribute.MaxPayloadSize, "Wire payload stays within Fusion RPC limit.");
        }

        private static void CheckIdentity()
        {
            var m = new HuntMetrics(); m.EvadeWave(1, 0, 20); m.EvadeWave(2, 1, 21); Check(m.PairedWaves == 0, "Different sequences cannot pair.");
            m.EvadeWave(3, 0, 30); m.EvadeWave(3, 1, 30); Check(m.PairedWaves == 0, "One dodge cannot count twice.");
            m.EvadeWave(3, 1, 31); m.EvadeWave(3, 1, 32); Check(m.PairedWaves == 1, "Same pair credits once with distinct dodges.");
            m.CryptEvasionSequence = 4; m.PunishCrypt(5); Check(m.CryptPunishes == 0, "Crypt must punish the evaded sequence.");
            m.PunishCrypt(4); m.PunishCrypt(4); Check(m.CryptPunishes == 1, "One Crypt opening credits once.");
        }

        private static void CheckProgression(string path, int boss)
        {
            var p = new PlayerProgression(new ProfileStore(path)); Check(p.TrySkipTutorial(), "Disposable introduction.");
            Check(!p.TryCraftBossPiece(boss) && !p.TryEquipBossPiece(boss, true), "Locked pieces cannot be crafted/equipped.");
            Check(p.TryReward(Reward(p.Profile, 1, false), out _), "Guardian seal opens intermediate bosses.");
            var receipt = Reward(p.Profile, boss, true);
            Check(p.TryReward(receipt, out var first) && first.GrantedPm == 4 && first.GrantedSeal == CampaignRules.BossIds[boss - 1], "First win grants ordinary PM/seal.");
            string emblem = CampaignRules.BossIds[boss - 1] + (boss == 3 ? ":between-waves" : ":crypt-step");
            Check(p.Profile.Achievements.Contains(emblem) && first.GrantedAchievements.Contains(boss == 3 ? "between-waves" : "crypt-step"), "Identity emblem gives no extra PM.");
            int coins = p.Profile.Coins;
            Check(p.TryReward(receipt, out _) && p.Profile.Coins == coins, "Duplicate receipt cannot pay again.");
            Check(p.TryCraftBossPiece(boss) && p.TryCraftBossPiece(boss) && p.Profile.Coins == coins - 140 && EquipmentRules.Material(p.Profile, boss) == 0, "One craft spends two exclusive materials and 140 coins.");
            Check(p.TryEquipBossPiece(boss, true) && p.TryEquipAbility(boss == 3 ? ActiveAbility.Bastion : ActiveAbility.Corte), "Earned equipment and technique.");
            var reload = new PlayerProgression(new ProfileStore(path));
            Check(EquipmentRules.PieceEquipped(reload.Profile, boss) && reload.Profile.Achievements.Contains(emblem) && reload.Profile.ProfileId == p.Profile.ProfileId, "Reload preserves independent progress.");
            var member = PrivateRoomRules.Loadout(reload.Profile); Check(PrivateRoomRules.ValidLoadout(member), "Actual equipped loadout validates.");
            member.Seals = member.NormalVictories = 0; Check(!PrivateRoomRules.ValidLoadout(member), "Missing seals reject forged loadout.");
            Check(reload.TryEquipBossPiece(boss, false) && reload.Profile.Coins == coins - 140, "Guild replacement is free.");
            var repeated = Reward(reload.Profile, boss, true); Check(reload.TryReward(repeated, out var repeat) && repeat.GrantedPm == 0 && string.IsNullOrEmpty(repeat.GrantedSeal), "Repeat pays without duplicating identity/PM/seal.");
            if (boss == 4)
            {
                Check(reload.TryUpgrade(EquipmentSlot.Gauntlets, 1) && reload.TryUpgrade(EquipmentSlot.Gauntlets, 1) &&
                    reload.TryEquipBossPiece(4, true) && reload.TryEquipBossPiece(4, false) && reload.Profile.GauntletsRank == 1, "Gauntlet slot rank survives free variant switches and duplicate purchase.");
                Check(!reload.TryUpgrade(EquipmentSlot.Gauntlets, 3) && new PlayerProgression(new ProfileStore(path)).Profile.GauntletsRank == 1, "Gauntlet rank cap and reload.");
            }
            for (int size = 1; size <= 4; size++)
            {
                var personal = new PlayerProgression(new ProfileStore(path + ".peer" + size));
                var r = Reward(personal.Profile, boss, false); r.InitialGroupSize = size;
                Check(personal.TryReward(HuntResultMessage.From(r).Receipt(), out var payment) && payment.Coins == HuntResultRules.Coins[boss - 1] &&
                    EquipmentRules.Material(personal.Profile, boss) == 2 && !personal.Profile.Achievements.Contains(emblem), "Independent full payments; base-only results cannot earn emblems.");
            }
        }

        private static void CheckMigration(string path)
        {
            var old = new PlayerProfile { Version = 6, TutorialSkipped = true, Coins = 432, ShieldRank = 2 };
            old.Seals.AddRange(CampaignRules.BossIds.Take(4)); CampaignRules.Synchronize(old);
            old.UnlockedAbilities.Remove("bastion-del-monolito"); old.UnlockedAbilities.Remove("corte-de-la-cripta");
            string payload = JsonUtility.ToJson(old), digest;
            using (var hash = System.Security.Cryptography.SHA256.Create()) digest = Convert.ToBase64String(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(payload)));
            File.WriteAllText(path, JsonUtility.ToJson(new Envelope { Version = 6, Payload = payload, Checksum = digest }));
            var migrated = new PlayerProgression(new ProfileStore(path));
            Check(migrated.CanSave && migrated.Profile.ProfileId == old.ProfileId && migrated.Profile.Coins == 432 && migrated.Profile.ShieldRank == 2 &&
                !migrated.Profile.MonolithShieldOwned && !migrated.Profile.CryptGauntletsOwned && migrated.Profile.UnlockedAbilities.Contains("corte-de-la-cripta") &&
                migrated.Profile.UnlockedAbilities.Contains("bastion-del-monolito"), "v6 migrates without retroactive payment or fabricated pieces.");
            Check(new PlayerProgression(new ProfileStore(path)).Profile.Coins == 432, "Migration remains idempotent.");
        }

        private static void CheckAssets(string path, BossCombatDefinition data, int boss, string arena)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(path); var obj = root.GetComponent<NetworkObject>();
            var references = new SerializedObject(root.GetComponent<BossController>());
            foreach (string field in new[] { "definition", "hitbox", "ashHitbox", "terrainHitbox", "lockPoint" })
                Check(references.FindProperty(field).objectReferenceValue != null, "Preserved combat reference: " + field);
            Check(root.GetComponents<BossController>().Length == 1 && root.GetComponent<BossController>().Definition == data && root.GetComponent<NetworkTransform>() != null &&
                root.GetComponentsInChildren<NetworkBehaviour>(true).All(b => obj.NetworkedBehaviours.Contains(b)), "Single existing baked controller and correct data.");
            Check(Fusion.Editor.NetworkProjectConfigUtilities.TryGetPrefabId(path, out var id) && id.IsValid, "Original prefab registered in Fusion.");
            var c = AssetDatabase.LoadAssetAtPath<ContractDefinition>("Assets/09_Data/Contracts/" + CampaignRules.ContractId(boss, 0) + ".asset");
            Check(c.IsAvailable && c.EncounterPrefab == obj && c.Boss == data.Boss && c.ArenaScenePath == arena, "One definitive active encounter.");
            if (boss == 4)
            {
                var animator = root.GetComponentInChildren<Animator>();
                var axe = root.GetComponentsInChildren<Transform>().Single(t => t.name == "ExecutionAxeHead");
                Near(axe.lossyScale.x, 1.35f); Near(axe.lossyScale.y, .55f); Near(axe.lossyScale.z, .25f);
                Check(animator != null && !animator.applyRootMotion && AssetDatabase.GetAssetPath(animator.runtimeAnimatorController) == AshGuardianAnimationSetup.ControllerPath &&
                    axe.parent.name == "SwordSocket", "Crypt reuses Guardian rig/controller and preserves axe.");
                var visual = new SerializedObject(root.GetComponent<BossVisuals>());
                Check(visual.FindProperty("secondAshLine").objectReferenceValue != null && visual.FindProperty("secondAshSurface").objectReferenceValue != null,
                    "Both independent Crypt strips have visual bindings.");
            }
        }

        private static void CheckArena(string path)
        {
            Check(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == path), "Existing arena enabled.");
            var active = SceneManager.GetActiveScene(); var loaded = SceneManager.GetSceneByPath(path); bool existing = loaded.IsValid() && loaded.isLoaded;
            var scene = existing ? loaded : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var context = ExpeditionScene.RequireContext(scene); var roots = scene.GetRootGameObjects();
                Check(context.BossSpawn != null && context.Threshold.isTrigger && !context.ArenaGate.enabled && !context.IsAtThreshold(context.HunterSpawn.position), "Safe vestibule and encounter gate.");
                var geometry = roots.Single(r => r.name == "ModularRuins");
                Check(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(geometry) == GuardianSetup.RuinsPath, "Original modular ruins reused.");
                var colliders = roots.SelectMany(r => r.GetComponentsInChildren<Collider>()).Where(c => c.enabled && !c.isTrigger).ToArray();
                foreach (int side in new[] { -1, 1 })
                    for (int z = -10; z <= 16; z += 2)
                        Check(!colliders.Any(c => c.bounds.Intersects(new Bounds(new Vector3(side * 10, 1, z), new Vector3(2, 1.6f, 1.6f)))), "Continuous two-meter lateral corridor sample for four hunters.");
            }
            finally { if (!existing) EditorSceneManager.CloseScene(scene, true); SceneManager.SetActiveScene(active); }
        }

        private static RewardReceipt Reward(PlayerProfile p, int boss, bool feats)
        {
            var metrics = new HuntMetrics { Damage = 200, Evasions = 2, Phases = 3, PhaseContributions = 3, Contributions = 2, LastContributionTick = 180 };
            if (boss == 3) { metrics.EvadeWave(1, 0, 10); metrics.EvadeWave(1, 1, 70); }
            if (boss == 4) { metrics.CryptEvasionSequence = 1; metrics.PunishCrypt(1); }
            var r = HuntResultRules.Create(p.ProfileId, Guid.NewGuid().ToString("N"), boss, AttemptPhase.Victory, metrics, 1, 90, true);
            r.FeatEligible = feats; return r;
        }
        [Serializable] private sealed class Envelope { public int Version; public string Payload, Checksum; }
        private static void Strike(AttackDefinition a, float damage, float windup, float recovery) { Near(a.Damage, damage); Near(a.Timing.Windup, windup); Near(a.Timing.Recovery, recovery); }
        private static void Near(float actual, float expected) => Check(Mathf.Abs(actual - expected) < .001f, "Expected " + expected + ", got " + actual);
        private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using ContractSlayers;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class Phase3BChecks
    {
        [MenuItem("Contract Slayers/Validate v0.2 Phase 3B (Edit Mode)")]
        public static void Run()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Phase 3B requires Edit Mode.");
            var scene = SceneManager.GetActiveScene();
            bool dirty = scene.isDirty;
            string directory = Path.Combine(Path.GetTempPath(), "ContractSlayersPhase3BChecks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                CheckEligibility();
                CheckPersonalResults(directory);
                CheckClosure(Path.Combine(directory, "closure.json"));
                CheckPresentation();
                CheckResultScroll(Path.Combine(directory, "ui.json"));
                Check(Marshal.SizeOf(typeof(HuntResultMessage)) + 32 <= RpcAttribute.MaxPayloadSize &&
                    Marshal.SizeOf(typeof(RoomMember)) + 32 <= RpcAttribute.MaxPayloadSize, "Result and loadout must fit Fusion RPCs.");
                CooperationChecks.ValidatePhase3A();
                Phase2AChecks.Run();
                Phase2BChecks.Run();
                Check(SceneManager.GetActiveScene() == scene && scene.isDirty == dirty &&
                    UnityEngine.Object.FindObjectsByType<NetworkRunner>().Length == 0,
                    "Checks must preserve the active scene and never create a runner.");
                Debug.Log("Phase3B: PASS - scaled participation/feat boundaries, four independent receipts, wire round-trip, duplicate ownership/payment, per-profile flags, closure before/after receipt, pending save recovery and result text. Edit Mode only; zero gameplay peers, no latency run, build or personal saves.");
            }
            finally
            {
                string absolute = Path.GetFullPath(directory);
                Check(Path.GetDirectoryName(absolute).TrimEnd(Path.DirectorySeparatorChar) == Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar) &&
                    Path.GetFileName(absolute).StartsWith("ContractSlayersPhase3BChecks-", StringComparison.Ordinal), "Unsafe fixture cleanup path.");
                Directory.Delete(absolute, true);
            }
        }

        private static HuntMetrics Contributor(int size, float delta)
        {
            var metrics = new HuntMetrics { Phases = 3 };
            float minimum = Mathf.Ceil(CooperationRules.ScaledStat(2400, size) / 50f);
            float first = Mathf.Floor(minimum / 2);
            metrics.Contribute(first, 0, 10, 1);
            metrics.Contribute(minimum - first, 0, 10 + CombatRules.Ticks(2, delta), 2);
            return metrics;
        }

        private static void CheckEligibility()
        {
            foreach (float delta in new[] { 1f / 30, 1f / 60, 1f / 120 })
            for (int size = 1; size <= 4; size++)
            {
                float health = CooperationRules.ScaledStat(2400, size), posture = CooperationRules.ScaledStat(160, size);
                var metrics = Contributor(size, delta);
                Check(HuntResultRules.Participated(metrics, size, health, posture, delta) &&
                    HuntResultRules.QualifiedForFeats(metrics, size, health, posture, 3, true, true), "Minimum integer damage, exact time and every-phase contribution qualify.");
                if (size == 1) continue;
                metrics.LastContributionTick--;
                Check(HuntResultRules.ParticipationFailures(metrics, size, health, posture, delta) == HuntEligibilityFailure.ContributionWindow,
                    "One tick short must reject base participation even with sufficient damage.");
                metrics.LastContributionTick++; metrics.Damage--;
                Check(HuntResultRules.ParticipationFailures(metrics, size, health, posture, delta) == HuntEligibilityFailure.BaseMinimum,
                    "Damage below the scaled minimum must fail.");
                metrics.Damage = 0; metrics.Posture = Mathf.Ceil(posture / 20);
                Check(HuntResultRules.Participated(metrics, size, health, posture, delta), "Minimum integer posture at the scaled threshold qualifies.");
                metrics.Posture = 0; metrics.Rescues = 1;
                Check(HuntResultRules.Participated(metrics, size, health, posture, delta) &&
                    !HuntResultRules.QualifiedForFeats(metrics, size, health, posture, 3, true, true), "Rescue-only qualifies base payment, never the feat minimum.");
                metrics.Contributions = 1;
                Check(!HuntResultRules.Participated(metrics, size, health, posture, delta), "One rescue still needs a second separated contribution.");
                metrics = Contributor(size, delta); metrics.Falls = 1;
                Check(HuntResultRules.Participated(metrics, size, health, posture, delta) &&
                    !HuntResultRules.QualifiedForFeats(metrics, size, health, posture, 3, false, true), "A present contributor spectator retains base payment but loses feats.");
                metrics.Falls = 0; metrics.PhaseContributions = 1;
                Check(!HuntResultRules.QualifiedForFeats(metrics, size, health, posture, 3, true, true), "Missing one phase rejects feats.");
                metrics.Contribute(0, 0, metrics.LastContributionTick + 1, 2, true);
                Check(HuntResultRules.QualifiedForFeats(metrics, size, health, posture, 3, true, true), "Rescue supplies the missing phase when damage already meets the minimum.");
                Check(!HuntResultRules.QualifiedForFeats(metrics, size, health, posture, 3, true, false) &&
                    !HuntResultRules.Participated(default, size, health, posture, delta), "Absence rejects feats; idle survivors receive no payment.");
            }
        }

        private static RewardReceipt Receipt(PlayerProfile profile, string attempt, HuntMetrics metrics)
        {
            const int size = 4;
            float health = CooperationRules.ScaledStat(2400, size), posture = CooperationRules.ScaledStat(160, size);
            bool eligible = HuntResultRules.Participated(metrics, size, health, posture, 1f / 60);
            var receipt = HuntResultRules.Create(profile.ProfileId, attempt, 1, AttemptPhase.Victory, metrics, size, 180, eligible);
            receipt.FeatEligible = eligible && HuntResultRules.QualifiedForFeats(metrics, size, health, posture, 3, metrics.Falls == 0, true);
            receipt.EligibilityFailures = HuntResultRules.ParticipationFailures(metrics, size, health, posture, 1f / 60) |
                HuntResultRules.FeatFailures(metrics, size, health, posture, 3, metrics.Falls == 0, true);
            return receipt;
        }

        private static void CheckPersonalResults(string directory)
        {
            string attempt = Guid.NewGuid().ToString("N");
            var players = Enumerable.Range(0, 4).Select(i => new PlayerProgression(new ProfileStore(Path.Combine(directory, i + ".json")))).ToArray();
            for (int i = 0; i < players.Length; i++)
            {
                var p = players[i];
                var metrics = i == 3 ? default : Contributor(4, 1f / 60);
                if (i == 0) { metrics.Parries = 2; metrics.ThrustParries = 2; }
                if (i == 1) { metrics.Flasks = 1; metrics.LifeLost = 1; }
                if (i == 2) { metrics.Falls = 1; metrics.HealingReceived = 35; }
                var receipt = Receipt(p.Profile, attempt, metrics);
                var delivered = HuntResultMessage.From(receipt).Receipt();
                Check(JsonUtility.ToJson(delivered) == JsonUtility.ToJson(receipt), "Wire delivery preserves personal metrics, reasons, owner and confirmation.");
                if (i == 0)
                {
                    var legacy = JsonUtility.FromJson<RewardReceipt>(JsonUtility.ToJson(receipt).Replace("\"EligibilityFailures\":0,", ""));
                    Check(HuntResultRules.Valid(legacy, p.Profile.ProfileId) && legacy.EligibilityFailures == HuntEligibilityFailure.None,
                        "Existing v4 receipts without diagnostic fields remain valid.");
                    legacy.EligibilityFailures = (HuntEligibilityFailure)128;
                    Check(!p.TryReward(legacy, out _), "Unknown diagnostic bits must be rejected before journaling.");
                }
                Check(!players[(i + 1) % 4].TryReward(delivered, out _), "Another profile must reject this receipt.");
                Check(p.TryReward(delivered, out var saved) && p.TryReward(receipt, out _) && p.TryReward(saved, out _), "Raw and credited duplicate delivery succeeds once.");
                var reload = new PlayerProgression(new ProfileStore(p.SavePath));
                Check(reload.TryReward(delivered, out var original) && original.GrantedPm == (i == 0 ? 4 : i == 3 ? 0 : 2) &&
                    reload.Profile.Coins == (i == 3 ? 0 : 120) && reload.Profile.Rewards.Count == 1 &&
                    reload.Profile.Hunts.Single().Victories == (i == 3 ? 0 : 1) && reload.Profile.Seals.Count == (i == 3 ? 0 : 1),
                    "Each profile keeps its full personal payment, counter, seal and unique PM across reload.");
                Check(reload.Profile.Hunts.Single().NoHealingWins == (i == 0 ? 1 : 0) &&
                    reload.Profile.Hunts.Single().NoDamageWins == (i == 0 ? 1 : 0) &&
                    reload.Profile.Achievements.Contains("ash-guardian:perfect-guard") == (i == 0), "Flasks, chip damage, rescue healing and falls affect only their owner.");
            }
        }

        private static void CheckClosure(string path)
        {
            var root = new GameObject("Phase3B-ReceiptFixture");
            root.SetActive(false);
            var previous = TrialSession.Active;
            try
            {
                var session = root.AddComponent<TrialSession>();
                var progression = new PlayerProgression(new ProfileStore(path));
                typeof(TrialSession).GetProperty(nameof(TrialSession.Progression)).SetValue(session, progression);
                var receipt = Receipt(progression.Profile, Guid.NewGuid().ToString("N"), Contributor(4, 1f / 60));
                Set(session, "attemptReward", HuntResultRules.Create(progression.Profile.ProfileId, receipt.AttemptId, 1,
                    AttemptPhase.Abandoned, default, 4, 0, false));
                Call(session, "ReceiveResult", receipt);
                using (var locked = new FileStream(path + ".tmp", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                {
                    Check(!(bool)Call(session, "SettleVictory") && session.PendingVictory && progression.Profile.Coins == 0,
                        "Failed local save must retain the received result without crediting money.");
                    Call(session, "CaptureLocalAbandonment");
                    Check(session.ConfirmedResult == receipt && File.Exists(Path.Combine(path + ".receipts", receipt.AttemptId + ".json")),
                        "Room closure must preserve the received confirmed victory and its pending journal.");
                    Check(session.ResultDescription.Contains("CONFIRMADO") && session.ResultDescription.Contains("PENDIENTE") &&
                        session.ResultDescription.Contains("+120"), "Pending UI keeps the personal confirmed payment visible.");
                }
                session.RetryProfileSave();
                Check(!session.PendingVictory && session.AppliedReward.Coins == 120 &&
                    new PlayerProgression(new ProfileStore(path)).Profile.Coins == 120, "Received result can settle after closure without a runner.");
                ((System.Threading.Tasks.Task)Call(session, "CleanupRunner")).GetAwaiter().GetResult();
                Check(!session.PendingVictory && session.AppliedReward.Coins == 120,
                    "Runner cleanup must keep the durable personal result marked saved.");
                typeof(TrialSession).GetProperty(nameof(TrialSession.ConfirmedResult)).SetValue(session, null);
                Set(session, "attemptReward", HuntResultRules.Create(progression.Profile.ProfileId, Guid.NewGuid().ToString("N"), 1,
                    AttemptPhase.Abandoned, default, 4, 0, false));
                Call(session, "CaptureLocalAbandonment");
                Check(session.ConfirmedResult.Result == AttemptPhase.Abandoned && (bool)Call(session, "SettleVictory") &&
                    progression.Profile.Coins == 120 && progression.Profile.Hunts.Single().Defeats == 0 &&
                    progression.Profile.Hunts.Single().Victories == 1, "Disconnect before receipt arrival records abandonment without payment or counters.");
                Set(session, "busy", true);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
            Check(TrialSession.Active == previous, "Inactive fixtures must not replace the active session.");
        }

        private static void CheckPresentation()
        {
            Check(ExpeditionHud.EligibilityDescription(HuntEligibilityFailure.ContributionWindow, false).Contains("2 s") &&
                !ExpeditionHud.EligibilityDescription(HuntEligibilityFailure.ContributionWindow, false).Contains("Falta daño"), "Report the actual failed base criterion.");
            Check(ExpeditionHud.EligibilityDescription(HuntEligibilityFailure.FeatMinimum, true).Contains("rescatar"), "Explain why rescue alone cannot grant feats.");
            var member = new RoomMember { Participant = true, RewardEligible = true };
            Check(ExpeditionHud.MemberResultDescription(member, AttemptPhase.Victory).Contains("GUARDADO PENDIENTE"), "Each member has a distinct pending save state.");
            member.Saved = true;
            Check(!ExpeditionHud.MemberResultDescription(member, AttemptPhase.Victory).Contains("PENDIENTE"), "Saved acknowledgement updates only that member.");
            Check(TrialHud.AllyDescription("Ágata VII", 0, 100, HunterLifeState.Downed, 12, .5f, 2, "IMPULSO").Contains("RESCATE 50%"),
                "Retain the existing ally and rescue HUD.");
        }

        private static void CheckResultScroll(string path)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var preview = EditorSceneManager.NewPreviewScene();
            GameObject root = null;
            try
            {
                root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionSetup.SystemsPath), preview);
                var session = root.GetComponentInChildren<TrialSession>(true);
                var progression = new PlayerProgression(new ProfileStore(path));
                typeof(TrialSession).GetProperty(nameof(TrialSession.Progression)).SetValue(session, progression);
                var receipt = Receipt(progression.Profile, Guid.NewGuid().ToString("N"), Contributor(4, 1f / 60));
                typeof(TrialSession).GetProperty(nameof(TrialSession.ConfirmedResult)).SetValue(session, receipt);
                var canvas = root.GetComponentInChildren<Canvas>(true);
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.GetComponent<UnityEngine.UI.CanvasScaler>().enabled = false;
                var canvasRect = (RectTransform)canvas.transform;
                canvasRect.sizeDelta = new Vector2(1920, 1080);
                canvasRect.localScale = Vector3.one;
                var hud = canvas.GetComponent<ExpeditionHud>();
                var view = canvas.GetComponent<UiUpgradeView>();
                typeof(ExpeditionHud).GetField("screen", flags).SetValue(hud, ExpeditionScreen.Result);
                typeof(ExpeditionHud).GetField("presentation", flags).SetValue(hud, view);
                typeof(UiUpgradeView).GetField("hud", flags).SetValue(view, hud);
                foreach (Transform child in canvas.transform) child.gameObject.SetActive(child.name == "ExpeditionMenu");
                var member = new RoomMember { Participant = true, EligibilityFailures = HuntEligibilityFailure.ContributionWindow | HuntEligibilityFailure.BaseMinimum };
                typeof(TrialSession).GetProperty(nameof(TrialSession.Status)).SetValue(session,
                    string.Join("\n\n", Enumerable.Range(1, 4).Select(i => "Cazador " + i + "\n" +
                        ExpeditionHud.MemberResultDescription(member, AttemptPhase.Victory) + "\n" +
                        ExpeditionHud.EligibilityDescription(member.EligibilityFailures, true))));
                typeof(ExpeditionHud).GetMethod("RenderScreen", flags).Invoke(hud, null);
                canvas.transform.Find("ExpeditionMenu").GetComponent<UiPanelMotion>().Advance(1);
                var details = canvas.transform.Find("ExpeditionMenu/ScreenContent/Result/Receipt/Details");
                var log = details.GetComponent<UnityEngine.UI.ScrollRect>();
                var label = log.content.GetComponentInChildren<TMP_Text>();
                var buttons = (UnityEngine.UI.Button[])typeof(ExpeditionHud).GetField("actions", flags).GetValue(hud);
                Canvas.ForceUpdateCanvases();
                Check(label.text.Contains("Cazador 4") && log.content.rect.height > log.viewport.rect.height &&
                    log.viewport.GetComponent<UnityEngine.UI.RectMask2D>() != null && log.verticalScrollbar != null,
                    "Four personal result explanations must be accessible in the scrolling receipt.");
                log.verticalNormalizedPosition = 0;
                Check(!buttons[0].interactable && buttons[2].interactable,
                    "Pending-save action stays accessible after room closure.");
                Check(log.verticalNormalizedPosition < .01f,
                    "The final result detail must be reachable. Scroll position: " + log.verticalNormalizedPosition);
                Check((bool)typeof(ExpeditionHud).GetMethod("IsFinished", flags).Invoke(hud, null), "A received result stays visible without a runner or boss.");
            }
            finally { UiArtDirectionChecks.ReleasePreview(root); EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static void Set(object target, string name, object value) =>
            typeof(TrialSession).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        private static object Call(object target, string name, params object[] arguments) =>
            typeof(TrialSession).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, arguments);
        private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}

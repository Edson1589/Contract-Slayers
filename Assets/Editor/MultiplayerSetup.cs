using System;
using System.IO;
using System.Linq;
using ContractSlayers;
using Fusion;
using TMPro;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class MultiplayerSetup
    {
        public const string RoomPrefabPath = "Assets/02_Prefabs/Player/PrivateRoom.prefab";
        [MenuItem("Contract Slayers/Configure Phase 6 Private Rooms")]
        public static void Apply()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Private room setup is edit-mode only.");
            var room = AssetDatabase.LoadAssetAtPath<NetworkObject>(RoomPrefabPath);
            if (room == null)
            {
                var root = new GameObject("PrivateRoom");
                try
                {
                    root.AddComponent<NetworkObject>(); root.AddComponent<PrivateRoomState>();
                    new Fusion.Editor.NetworkObjectBakerEditTime().Bake(root);
                    room = PrefabUtility.SaveAsPrefabAsset(root, RoomPrefabPath).GetComponent<NetworkObject>();
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            }
            var systems = PrefabUtility.LoadPrefabContents(ExpeditionSetup.SystemsPath);
            try
            {
                TrialSetup.Set(systems.GetComponentInChildren<TrialSession>(true), "privateRoomPrefab", room);
                var hud = systems.GetComponentInChildren<ExpeditionHud>(true);
                var serialized = new SerializedObject(hud);
                var panel = ((GameObject)serialized.FindProperty("panel").objectReferenceValue).transform;
                if (panel.Find("RoomCode") == null)
                {
                    var rect = TrialSetup.Rect("RoomCode", panel, new Vector2(1, 1), new Vector2(-35, -110), new Vector2(450, 70));
                    var background = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
                    background.color = new Color(0.12f, 0.15f, 0.2f);
                    var viewport = TrialSetup.Rect("Viewport", rect, new Vector2(0, 1), new Vector2(15, -5), new Vector2(420, 60));
                    viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
                    var label = TrialSetup.Text("Text", "", viewport, new Vector2(0, 1), Vector2.zero, new Vector2(420, 60), 30);
                    var placeholder = TrialSetup.Text("Placeholder", "CÓDIGO DE SALA", viewport, new Vector2(0, 1), Vector2.zero, new Vector2(420, 60), 24);
                    label.alignment = placeholder.alignment = TextAlignmentOptions.MidlineLeft;
                    placeholder.color = new Color(0.8f, 0.82f, 0.86f);
                    var field = rect.gameObject.AddComponent<TMP_InputField>();
                    field.targetGraphic = background; field.textViewport = viewport; field.textComponent = label; field.placeholder = placeholder;
                    field.characterLimit = 6; field.lineType = TMP_InputField.LineType.SingleLine;
                    field.characterValidation = TMP_InputField.CharacterValidation.Alphanumeric;
                    TrialSetup.Set(hud, "roomCodeInput", field);
                    rect.gameObject.SetActive(false);
                }
                panel.Find("RoomCode").GetComponent<RectTransform>().anchoredPosition = new Vector2(-35, -110);
                PrefabUtility.SaveAsPrefabAsset(systems, ExpeditionSetup.SystemsPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(systems); }
            Fusion.Editor.NetworkProjectConfigUtilities.RebuildPrefabTable();
            AssetDatabase.SaveAssets();
            Run();
        }

        [MenuItem("Contract Slayers/Validate Phase 6 (Edit Mode)")]
        public static void Run()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Phase 6 checks must not enter Play Mode.");
            CheckRules();
            CheckPersonalPayments();
            ProgressionChecks.ValidateBuildConfiguration();
            var room = AssetDatabase.LoadAssetAtPath<NetworkObject>(RoomPrefabPath);
            Require(room != null && room.NetworkedBehaviours.Contains(room.GetComponent<PrivateRoomState>()), "Room behaviours must be baked.");
            var roomId = NetworkProjectConfig.Global.PrefabTable.GetId(NetworkObjectGuid.Parse(AssetDatabase.AssetPathToGUID(RoomPrefabPath)));
            Require(room.IsSpawnable && roomId.IsValid, "Room prefab must be registered for network spawning in player builds.");
            var systems = AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionSetup.SystemsPath);
            var session = new SerializedObject(systems.GetComponentInChildren<TrialSession>(true));
            Require(session.FindProperty("privateRoomPrefab").objectReferenceValue == room, "Session must reference the registered room prefab.");
            var hud = new SerializedObject(systems.GetComponentInChildren<ExpeditionHud>(true));
            var field = hud.FindProperty("roomCodeInput").objectReferenceValue as TMP_InputField;
            Require(field != null && field.textComponent != null && field.placeholder != null && field.characterLimit == 6,
                "Join screen needs an accessible code field.");
            Require(hud.FindProperty("actions").arraySize == 5, "Reuse the five existing menu actions.");
            Require(Fusion.Photon.Realtime.PhotonAppSettings.Global.AppSettings.FixedRegion == "sa" &&
                !string.IsNullOrWhiteSpace(Fusion.Photon.Realtime.PhotonAppSettings.Global.AppSettings.AppIdFusion), "Photon app and matching region are required.");
            Require(NetworkProjectConfig.Global.PeerMode == NetworkProjectConfig.PeerModes.Single, "Phase 6 must retain the existing single-peer configuration.");
            Require(UnityEngine.Object.FindObjectsByType<NetworkRunner>().Length == 0, "Edit-mode checks must not create runners.");
            Debug.Log("Phase 6 edit-mode checks passed: code validation, capacity/readiness, profile bounds, frozen eligibility, input deduplication, independent full payments/reload, prefab baking, UI references and build configuration. No runtime peers or personal saves were used.");
        }

        private static void CheckRules()
        {
            Require(PrivateRoomRules.ValidCode(PrivateRoomRules.NormalizeCode(" ab2xyz ")) &&
                !PrivateRoomRules.ValidCode("AB0I12") && !PrivateRoomRules.ValidCode("ABCDE") && !PrivateRoomRules.ValidCode(null), "Invalid room codes must fail locally.");
            Require(PrivateRoomRules.ValidCode(PrivateRoomRules.CreateCode()), "Generated code must be joinable.");
            var member = PrivateRoomRules.Loadout(new PlayerProfile { SwordRank = 1, TutorialSkipped = true });
            member.ProfileReceived = true; member.CanSave = true; member.Ready = true;
            Require(PrivateRoomRules.CanDepart(new[] { member }, true) && PrivateRoomRules.CanDepart(Enumerable.Repeat(member, 4), true), "One through four ready players must depart.");
            Require(!PrivateRoomRules.CanDepart(Array.Empty<RoomMember>(), true) && !PrivateRoomRules.CanDepart(Enumerable.Repeat(member, 5), true) &&
                !PrivateRoomRules.CanDepart(new[] { member }, false), "Empty, over-capacity and unproposed rooms must not depart.");
            var waiting = PrivateRoomRules.ClearReady(member);
            Require(!PrivateRoomRules.CanDepart(new[] { member, waiting }, true), "One unready participant must block departure after proposal changes.");
            waiting = member; waiting.CanSave = false;
            Require(!PrivateRoomRules.CanDepart(new[] { member, waiting }, true), "One unsafe local profile must block departure.");
            waiting = member; waiting.ProfileReceived = false;
            Require(!PrivateRoomRules.CanDepart(new[] { waiting }, true) && !PrivateRoomRules.ValidLoadout(-1, 0) &&
                !PrivateRoomRules.ValidLoadout(0, 4), "Missing or invalid loadouts must fail validation.");
            member.Participant = true; member.RewardEligible = true;
            Require(PrivateRoomRules.CanPay(member, true) && !PrivateRoomRules.CanPay(member, false), "Only confirmed victories pay.");
            member.RewardEligible = false;
            Require(!PrivateRoomRules.CanPay(member, true), "A participant absent at victory must not receive a new payment.");
            member.RewardEligible = true; member.Participant = false;
            Require(!PrivateRoomRules.CanPay(member, true), "A late nonparticipant must not receive payment.");
            Require(PrivateRoomRules.FreshInput(1, 0) && !PrivateRoomRules.FreshInput(7, 7) && !PrivateRoomRules.FreshInput(6, 7) &&
                PrivateRoomRules.FreshInput(int.MinValue, int.MaxValue), "Repeated/stale one-shot input must be rejected, including sequence wrap.");
        }

        private static void CheckPersonalPayments()
        {
            string directory = Path.Combine(Path.GetTempPath(), "ContractSlayersPhase6Checks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string hostPath = Path.Combine(directory, "host.json"), clientPath = Path.Combine(directory, "client.json");
                var host = new PlayerProgression(new ProfileStore(hostPath));
                var client = new PlayerProgression(new ProfileStore(clientPath));
                string attempt = Guid.NewGuid().ToString("N");
                var reward = HuntResultRules.Create(host.Profile.ProfileId, attempt, 1, AttemptPhase.Victory, default, 1, 90, true);
                Require(host.TryReward(reward, out _) && client.Profile.Coins == 0, "Host payment must never write the client profile.");
                var clientReward = HuntResultRules.Create(client.Profile.ProfileId, attempt, 1, AttemptPhase.Victory, default, 1, 90, true);
                Require(client.TryReward(clientReward, out _) && client.TryReward(clientReward, out _) && host.TryReward(reward, out _), "Each player must accept one full personal reward.");
                var reloadedHost = new PlayerProgression(new ProfileStore(hostPath));
                var reloadedClient = new PlayerProgression(new ProfileStore(clientPath));
                Require(reloadedHost.Profile.Coins == 120 && reloadedClient.Profile.Coins == 120 &&
                    reloadedHost.Profile.Rewards.Count == 1 && reloadedClient.Profile.Rewards.Count == 1,
                    "Shared attempt must pay in full once per independent profile across reload.");
                Require(reloadedClient.TryBuyNode(5, 1) && reloadedHost.Profile.Tree.Rank(5) == 0,
                    "Client loadout preparation must not change host progress.");
            }
            finally
            {
                Require(Path.GetDirectoryName(directory).TrimEnd(Path.DirectorySeparatorChar) == Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar) &&
                    Path.GetFileName(directory).StartsWith("ContractSlayersPhase6Checks-", StringComparison.Ordinal), "Unsafe fixture cleanup path.");
                Directory.Delete(directory, true);
            }
        }

        [MenuItem("Contract Slayers/Build Phase 6 Windows Player")]
        public static void BuildWindows()
        {
            Run();
            Directory.CreateDirectory("Builds/Phase6");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { TrialSession.MenuScenePath, TrialSession.RefugeScenePath, ExpeditionSetup.ArenaPath },
                locationPathName = "Builds/Phase6/ContractSlayers.exe", target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            });
            Require(report.summary.result == BuildResult.Succeeded, "Phase 6 build failed; inspect the Console.");
            Debug.Log("Phase 6 Windows player built at Builds/Phase6/ContractSlayers.exe. The executable was not launched.");
        }
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class UiJournalChecks
    {
        public enum Fixture { New, Progress, Complete, Blocked }
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [MenuItem("Contract Slayers/UI/Validate Hunter Journal (Edit Mode)")]
        public static void Run()
        {
            if (UiPresentationSetup.UsesGuildPresentation())
            {
                UiPresentationChecks.Run(ExpeditionScreen.Record);
                UiPresentationChecks.Run(ExpeditionScreen.Attributes);
                return;
            }
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Journal checks require Edit Mode.");
            var scene = SceneManager.GetActiveScene(); bool dirty = scene.isDirty;
            var profile = new PlayerProfile();
            Require(UiUpgradeView.NodeAvailability(profile, 0, true) == "PM INSUFICIENTES", "Show insufficient PM.");
            Require(UiUpgradeView.NodeAvailability(profile, 2, true).StartsWith("REQUIERE"), "Show prerequisites.");
            profile.CreditedPm = 2;
            Require(UiUpgradeView.NodeAvailability(profile, 0, true) == "LISTO PARA MEJORAR", "Entry rank is affordable.");
            Require(UiUpgradeView.NodeAvailability(profile, 0, false) == "GUARDADO BLOQUEADO", "Funds cannot bypass save blocking.");
            profile.Tree.Set(0, 2);
            Require(UiUpgradeView.NodeAvailability(profile, 0, true) == "COMPLETADO", "Show completed nodes.");
            foreach (var size in new[] { new Vector2(1920, 1080), new Vector2(1024, 768), new Vector2(2560, 1080) })
                foreach (Fixture fixture in Enum.GetValues(typeof(Fixture)))
                {
                    Preview(ExpeditionScreen.Record, fixture, size);
                    Preview(ExpeditionScreen.Attributes, fixture, size);
                }
            Require(SceneManager.GetActiveScene() == scene && scene.isDirty == dirty, "Preserve the user's open scene.");
            Debug.Log("Hunter journal: PASS - record/tree, four disposable profile states, three aspect ratios, all 17 nodes/five bosses/eight implemented techniques, focus controls, text bounds, prerequisites, cap/save blocking, reset confirmation, unchanged profiles and shared-menu restoration. No Play Mode or peers.");
        }

        public static void Preview(ExpeditionScreen screen, Fixture fixture, Vector2 resolution, string capturePath = null, int selected = 0, int selectedTechnique = 0)
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Journal preview requires Edit Mode.");
            var scene = EditorSceneManager.NewPreviewScene();
            string directory = Path.Combine(Path.GetTempPath(), "cs-journal-preview-" + Guid.NewGuid().ToString("N"));
            GameObject root = null;
            Directory.CreateDirectory(directory);
            try
            {
                string path = Path.Combine(directory, "hunter.json");
                if (fixture == Fixture.Blocked) File.WriteAllText(path, "unreadable fixture");
                var progression = new PlayerProgression(new ProfileStore(path));
                var profile = progression.Profile;
                if (fixture == Fixture.Progress || fixture == Fixture.Complete)
                {
                    profile.TutorialSkipped = true; profile.Coins = 942; profile.GuildFragments = 12;
                    profile.CreditedPm = 8; profile.Seals.Add(CampaignRules.BossIds[0]);
                    profile.Tree.Set(0, 2); profile.Tree.Set(1, 2);
                    profile.Iron = 3; profile.Fangs = 10; profile.Cores = 2; profile.CryptSteel = 1; profile.RuinShards = 7;
                    profile.Hunts.Add(new HuntRecord { BossId = CampaignRules.BossIds[0], Victories = 3, Defeats = 2,
                        NoDamageWins = 1, NoHealingWins = 1, BestSeconds = new[] { 183.3f, 202.7f, 0, 4032.5f } });
                    foreach (string id in new[] { "first-victory", "three-victories", "no-damage", "no-healing", "perfect-guard" }) profile.Achievements.Add("ash-guardian:" + id);
                }
                if (fixture == Fixture.Complete)
                {
                    profile.Seals = CampaignRules.BossIds.ToList(); profile.CreditedPm = 30;
                    profile.Coins = profile.GuildFragments = int.MaxValue;
                    profile.ArchivedIron = 10;
                    for (int node = 0; node < 5; node++) profile.Tree.Set(node, UpgradeTreeRules.MaxRank(node));
                    foreach (int branch in new[] { 5, 10 })
                    { profile.Tree.Set(branch, 2); profile.Tree.Set(branch + 1, 2); profile.Tree.Set(branch + 2, 2); }
                    profile.Tree.Set(UpgradeTreeRules.TechniquePower, 1);
                }
                if (fixture != Fixture.Blocked) CampaignRules.Synchronize(profile);
                string before = JsonUtility.ToJson(profile);
                root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionSetup.SystemsPath), scene);
                foreach (var camera in root.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                var session = root.GetComponentInChildren<TrialSession>(true);
                typeof(TrialSession).GetProperty("Progression").SetValue(session, progression);
                var canvas = root.GetComponentInChildren<Canvas>(true);
                var hud = canvas.GetComponent<ExpeditionHud>(); var view = canvas.GetComponent<UiUpgradeView>();
                typeof(ExpeditionHud).GetField("screen", Private).SetValue(hud, screen);
                typeof(ExpeditionHud).GetField("presentation", Private).SetValue(hud, view);
                typeof(UiUpgradeView).GetField("hud", Private).SetValue(view, hud);
                typeof(UiUpgradeView).GetMethod("BindJournalControls", Private).Invoke(view, null);
                foreach (Transform child in canvas.transform) child.gameObject.SetActive(child.name == "ExpeditionMenu");
                typeof(ExpeditionHud).GetMethod("RenderScreen", Private).Invoke(hud, null);
                var menu = canvas.transform.Find("ExpeditionMenu"); menu.GetComponent<UiPanelMotion>().Advance(1);
                var cameraObject = new GameObject("JournalPreviewCamera", typeof(Camera)); SceneManager.MoveGameObjectToScene(cameraObject, scene);
                var previewCamera = cameraObject.GetComponent<Camera>(); previewCamera.enabled = false;
                previewCamera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(scene);
                previewCamera.orthographic = true; previewCamera.nearClipPlane = .01f; previewCamera.farClipPlane = 1000;
                previewCamera.transform.position = new Vector3(0, 0, -100); previewCamera.clearFlags = CameraClearFlags.SolidColor;
                previewCamera.backgroundColor = new Color(.035f, .043f, .055f);
                canvas.renderMode = RenderMode.WorldSpace; canvas.worldCamera = previewCamera;
                canvas.GetComponent<UnityEngine.UI.CanvasScaler>().enabled = false;
                var canvasRect = (RectTransform)canvas.transform; float scale = Mathf.Min(resolution.x / 1920, resolution.y / 1080);
                canvasRect.sizeDelta = resolution / scale; canvasRect.position = Vector3.zero; canvasRect.rotation = Quaternion.identity; canvasRect.localScale = Vector3.one;
                previewCamera.orthographicSize = canvasRect.rect.height / 2; previewCamera.aspect = resolution.x / resolution.y;
                var controls = (UnityEngine.UI.Button[])typeof(ExpeditionHud).GetField("actions", Private).GetValue(hud);
                string panelName = screen == ExpeditionScreen.Record ? "RecordPanel" : "TreePanel";
                var panel = (RectTransform)menu.Find(panelName);
                Require(panel.gameObject.activeSelf && !menu.Find("Description").gameObject.activeSelf, "Use the dedicated journal panel.");
                Require(panel.GetSiblingIndex() < menu.Find("Actions").GetSiblingIndex(), "Action dock must remain above the cards.");
                if (screen == ExpeditionScreen.Attributes)
                {
                    var nodes = (UiUpgradeView.TreeNodeView[])typeof(UiUpgradeView).GetField("treeNodes", Private).GetValue(view);
                    Require(nodes.Length >= UpgradeTreeRules.Ids.Length, "Legacy prefab bindings include every current node.");
                    foreach (var node in nodes)
                    {
                        UiSmithChecks.Inset((RectTransform)node.Choice.Button.transform, node.Choice.Caption.rectTransform, 12);
                        UiSmithChecks.Inset((RectTransform)node.Choice.Button.transform, node.Choice.State.rectTransform, 12);
                    }
                    for (int i = 0; i < UpgradeTreeRules.Ids.Length; i++)
                    {
                        nodes[i].Choice.Button.onClick.Invoke();
                        Require(hud.SelectedTreeNode == i && !hud.ConfirmingTreeReset, "Direct selection must inspect the requested node.");
                        string state = UiUpgradeView.NodeAvailability(profile, i, progression.CanSave);
                        Require(controls[2].interactable == (state == "LISTO PARA MEJORAR" || state == "CAMBIO GRATUITO DISPONIBLE"), "Confirmation follows the domain rules: " + i + " " + state);
                        CheckText(menu, resolution);
                    }
                    hud.BrowseTreeNode(selected);
                    if (controls[3].interactable) controls[3].onClick.Invoke();
                    Require(hud.ConfirmingTreeReset == progression.CanSave, "Reset needs explicit second confirmation.");
                    Require(before == JsonUtility.ToJson(progression.Profile), "First reset click cannot change allocation.");
                    hud.BrowseTreeNode(selected);
                    if (fixture == Fixture.Complete) Require(UiUpgradeView.NodeAvailability(profile, 8, true) == "LÍMITE ACTIVO ALCANZADO", "Show the 30 PM cap.");
                }
                else
                {
                    var bosses = (UiUpgradeView.JournalChoice[])typeof(UiUpgradeView).GetField("recordBosses", Private).GetValue(view);
                    var techniques = (UiUpgradeView.JournalChoice[])typeof(UiUpgradeView).GetField("recordTechniques", Private).GetValue(view);
                    foreach (var technique in techniques) UiSmithChecks.Inset((RectTransform)technique.Button.transform, technique.State.rectTransform, 8);
                    var stateRect = (RectTransform)panel.Find("TechniqueDossier/State");
                    var stateCorners = new Vector3[4]; var buttonCorners = new Vector3[4];
                    stateRect.GetWorldCorners(stateCorners); ((RectTransform)controls[2].transform).GetWorldCorners(buttonCorners);
                    Require(stateCorners[0].y >= buttonCorners[1].y + 4, "Technique status must remain above the action buttons.");
                    for (int i = 0; i < 5; i++)
                    {
                        bosses[i].Button.onClick.Invoke(); Require(hud.SelectedRecordBoss == i + 1, "Select every boss, including locked dossiers.");
                        CheckText(menu, resolution);
                    }
                    for (int i = 0; i < techniques.Length; i++)
                    {
                        techniques[i].Button.onClick.Invoke(); Require(hud.SelectedTechnique == i, "Select every implemented technique.");
                        string id = CampaignRules.AbilityId((ActiveAbility)i);
                        Require(controls[3].interactable == (progression.CanSave && profile.UnlockedAbilities.Contains(id) && profile.EquippedAbility != id), "Equipment respects save/unlock/current selection.");
                        CheckText(menu, resolution);
                    }
                    hud.BrowseRecordBoss(Mathf.Clamp(selected + 1, 1, 5)); hud.BrowseTechnique(selectedTechnique);
                }
                CheckText(menu, resolution);
                Contains(canvasRect, (RectTransform)menu);
                foreach (var button in panel.GetComponentsInChildren<UnityEngine.UI.Button>())
                { Contains(panel, (RectTransform)button.transform); Require(button.targetGraphic != null && button.targetGraphic.raycastTarget, "Choices need a raycast surface."); }
                foreach (var graphic in panel.GetComponentsInChildren<UnityEngine.UI.Graphic>())
                    Require(!graphic.raycastTarget || graphic.GetComponent<UnityEngine.UI.Button>() != null, "Decoration must not intercept input: " + graphic.name);
                foreach (var button in controls) Contains((RectTransform)menu, (RectTransform)button.transform);
                Require(before == JsonUtility.ToJson(progression.Profile), "Inspecting journal content cannot mutate a profile.");
                if (capturePath != null)
                {
                    foreach (var graphic in menu.GetComponentsInChildren<UnityEngine.UI.Graphic>()) graphic.SetAllDirty();
                    Canvas.ForceUpdateCanvases();
                    UiSmithChecks.Capture(previewCamera, resolution, capturePath);
                }
                view.RenderMenu(ExpeditionScreen.Pause, session, 0);
                Require(!panel.gameObject.activeSelf && menu.Find("Actions").GetComponentsInChildren<UnityEngine.UI.LayoutElement>(true).All(e => !e.ignoreLayout), "Restore shared layout after leaving the journal.");
            }
            finally
            {
                UiArtDirectionChecks.ReleasePreview(root);
                EditorSceneManager.ClosePreviewScene(scene);
                string absolute = Path.GetFullPath(directory);
                Require(Path.GetDirectoryName(absolute).TrimEnd(Path.DirectorySeparatorChar) == Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar) &&
                    Path.GetFileName(absolute).StartsWith("cs-journal-preview-", StringComparison.Ordinal), "Cleanup must stay inside the disposable fixture.");
                Directory.Delete(absolute, true);
            }
        }

        private static void CheckText(Transform menu, Vector2 resolution)
        {
            Canvas.ForceUpdateCanvases();
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)menu.Find("Actions"));
            var overflow = new System.Collections.Generic.List<string>();
            foreach (var text in menu.GetComponentsInChildren<TMP_Text>().Where(t => t.text.Length > 0))
            {
                text.ForceMeshUpdate();
                if (text.isTextOverflowing) overflow.Add(text.transform.parent.name + "/" + text.name + " box " + text.rectTransform.rect.size + " preferred " + text.preferredWidth + "/" + text.preferredHeight);
            }
            Require(overflow.Count == 0, "Text overflow at " + resolution + ": " + string.Join("; ", overflow));
        }
        private static void Contains(RectTransform parent, RectTransform child)
        {
            var corners = new Vector3[4]; child.GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                Vector2 point = parent.InverseTransformPoint(corner);
                Require(point.x >= parent.rect.xMin - .2f && point.x <= parent.rect.xMax + .2f && point.y >= parent.rect.yMin - .2f && point.y <= parent.rect.yMax + .2f,
                    child.name + " exceeds " + parent.name);
            }
        }
        private static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}

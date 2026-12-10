using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace ContractSlayers.Editor
{
    public static class UiPresentationChecks
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly ExpeditionScreen[] Screens =
        {
            ExpeditionScreen.Main, ExpeditionScreen.Join, ExpeditionScreen.Room, ExpeditionScreen.Pause, ExpeditionScreen.Help,
            ExpeditionScreen.Options, ExpeditionScreen.Contracts, ExpeditionScreen.ContractDetails,
            ExpeditionScreen.Smith, ExpeditionScreen.Inventory, ExpeditionScreen.Record, ExpeditionScreen.Attributes,
            ExpeditionScreen.Preparation, ExpeditionScreen.Result, ExpeditionScreen.TutorialWelcome, ExpeditionScreen.TutorialComplete
        };

        [MenuItem("Contract Slayers/UI/Validate Guild Presentation (Edit Mode)")]
        public static void Run() => Review(Screens, null);
        internal static void Run(ExpeditionScreen screen) => Review(new[] { screen }, null);
        public static void RunTutorial() =>
            Review(new[] { ExpeditionScreen.TutorialWelcome, ExpeditionScreen.TutorialComplete, ExpeditionScreen.Help }, null);

        public static void Capture(string[] names)
        {
            if (names == null || names.Length == 0) throw new ArgumentException("Provide at least one screen name.");
            Review(Array.ConvertAll(names, Enum.Parse<ExpeditionScreen>), "Temp/GuildPresentation");
        }

        public static void CaptureTechniques() =>
            Review(new[] { ExpeditionScreen.Record, ExpeditionScreen.Attributes }, "Temp/GuildPresentation", techniquesOnly: true);

        private static void Review(ExpeditionScreen[] screens, string captures, bool techniquesOnly = false)
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "UI verification requires Edit Mode.");
            var active = SceneManager.GetActiveScene();
            bool sceneDirty = active.isDirty;
            var preview = new PreviewRenderUtility();
            GameObject root = null;
            UiUpgradeView view = null;
            string save = Path.GetFullPath("Temp/guild-ui-" + Guid.NewGuid().ToString("N") + ".json");
            var problems = new HashSet<string>();
            int rounds = 0;
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionSetup.SystemsPath);
                root = preview.InstantiatePrefabInScene(prefab);
                foreach (var camera in root.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                var session = root.GetComponentInChildren<TrialSession>(true);
                var progression = new PlayerProgression(new ProfileStore(save));
                Set(session, "Progression", progression);
                progression.Profile.Coins = 650;
                progression.Profile.GuildFragments = 8;
                progression.Profile.CreditedPm = 10;
                var saved = HuntResultRules.Create(progression.Profile.ProfileId, Guid.NewGuid().ToString("N"), 1,
                    AttemptPhase.Victory, default, 1, 93.6f, true);
                saved.FeatEligible = true;
                Require(progression.TryReward(saved, out var applied), "Disposable result must save.");
                Set(session, "ConfirmedResult", saved);
                Set(session, "AppliedReward", applied);
                var defeat = HuntResultRules.Create(progression.Profile.ProfileId, Guid.NewGuid().ToString("N"), 2,
                    AttemptPhase.Defeat, default, 1, 18.5f, true);
                var ineligible = HuntResultRules.Create(progression.Profile.ProfileId, Guid.NewGuid().ToString("N"), 3,
                    AttemptPhase.Victory, default, 4, 133.2f, false);
                ineligible.EligibilityFailures = HuntEligibilityFailure.BaseMinimum;
                var abandoned = HuntResultRules.Create(progression.Profile.ProfileId, Guid.NewGuid().ToString("N"), 4,
                    AttemptPhase.Abandoned, default, 1, 27f, true);
                var results = new (string Name, RewardReceipt Confirmed, RewardReceipt Applied)[]
                {
                    ("Victory", saved, applied), ("Defeat", defeat, defeat), ("Pending", saved, null),
                    ("Ineligible", ineligible, ineligible), ("Abandoned", abandoned, abandoned), ("Unconfirmed", null, null)
                };
                Require(progression.TryEquipTechnique(HunterTechnique.BrasaVital) && progression.TryBuyNode(UpgradeTreeRules.TechniquePower, 1),
                    "The technique preview needs a confirmed specialization fixture.");
                var canvas = root.GetComponentInChildren<Canvas>(true);
                view = canvas.GetComponent<UiUpgradeView>();
                var hud = canvas.GetComponent<ExpeditionHud>();
                Field(hud, "presentation", view);
                var menu = (RectTransform)canvas.transform.Find("ExpeditionMenu");
                var expectedContracts = session.Contracts.Where(c => c != null && c.IsAvailable).ToArray();
                Require(expectedContracts.Length == 5, "Five authored campaign contracts are required.");
                var strings = new SerializedObject(view);
                Require(((TMP_FontAsset)strings.FindProperty("displayFont").objectReferenceValue).HasCharacters("ÁÉÍÓÚÑ", out uint[] _, tryAddCharacter: true),
                    "Cinzel must include Spanish capitals.");
                Require(((TMP_FontAsset)strings.FindProperty("readingFont").objectReferenceValue).HasCharacters("Fracción, cañón y técnica", out uint[] _, tryAddCharacter: true),
                    "Alegreya Sans must include Spanish lowercase text.");
                foreach (Transform child in canvas.transform) child.gameObject.SetActive(child == menu);
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.GetComponent<CanvasScaler>().enabled = false;
                var rect = (RectTransform)canvas.transform;
                rect.position = Vector3.zero;
                rect.rotation = Quaternion.identity;
                rect.localScale = Vector3.one;
                var cameraObject = new GameObject("Guild UI capture", typeof(Camera));
                SceneManager.MoveGameObjectToScene(cameraObject, canvas.gameObject.scene);
                var captureCamera = cameraObject.GetComponent<Camera>();
                captureCamera.enabled = false;
                captureCamera.orthographic = true;
                captureCamera.transform.position = new Vector3(0, 0, -100);
                captureCamera.nearClipPlane = .01f;
                captureCamera.farClipPlane = 1000;
                captureCamera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(canvas.gameObject.scene);
                captureCamera.clearFlags = CameraClearFlags.SolidColor;
                captureCamera.backgroundColor = new Color(.036f, .041f, .055f);
                canvas.worldCamera = captureCamera;
                string before = JsonUtility.ToJson(progression.Profile);

                Vector2[] resolutions = captures != null ? new[] { new Vector2(1440, 810) } :
                    new[] { new Vector2(1920, 1080), new Vector2(1024, 768), new Vector2(2560, 1080) };
                foreach (var resolution in resolutions)
                {
                    foreach (var screen in screens)
                    {
                        bool responsiveRoom = screen is ExpeditionScreen.Contracts or ExpeditionScreen.ContractDetails or ExpeditionScreen.Join or ExpeditionScreen.Room;
                        float widthScale = resolution.x / 1920f;
                        float heightScale = resolution.y / 1080f;
                        float scale = responsiveRoom ? Mathf.Sqrt(widthScale * heightScale) : Mathf.Min(widthScale, heightScale);
                        rect.sizeDelta = resolution / scale;
                        captureCamera.orthographicSize = rect.rect.height / 2;
                        captureCamera.aspect = resolution.x / resolution.y;
                        int tabs = screen switch
                        {
                            ExpeditionScreen.Options or ExpeditionScreen.Record => 4,
                            ExpeditionScreen.Smith => 3,
                            ExpeditionScreen.Join => 2,
                            ExpeditionScreen.ContractDetails => expectedContracts.Length,
                            ExpeditionScreen.Result => results.Length,
                            _ => 1
                        };
                        int firstTab = techniquesOnly && screen == ExpeditionScreen.Record ? 3 : 0;
                        for (int tab = firstTab; tab < tabs; tab++)
                        {
                            Field(hud, "screen", screen);
                            if (screen == ExpeditionScreen.Join) Field(hud, "creatingRoom", tab == 1);
                            if (screen == ExpeditionScreen.ContractDetails) Field(hud, "contractIndex", tab);
                            Field(view, "settingsTab", screen == ExpeditionScreen.Options ? tab : 0);
                            Field(view, "journalTab", screen == ExpeditionScreen.Record ? tab : 0);
                            if (screen == ExpeditionScreen.Record && tab == 3)
                                Field(hud, "selectedTechnique", HunterTechnique.PasoEspectral);
                            Field(view, "smithCategory", screen == ExpeditionScreen.Smith ? tab : 0);
                            Field(view, "smithSelection", screen == ExpeditionScreen.Smith ? 1 : 0);
                            Field(hud, "recordBoss", screen == ExpeditionScreen.Record && tab == 1 && captures == null ? 2 : 1);
                            if (screen == ExpeditionScreen.Result)
                            {
                                var fixture = results[tab];
                                Field(session, "contract", fixture.Confirmed == null ? expectedContracts[0] :
                                    expectedContracts.Single(contract => contract.Id == fixture.Confirmed.ContractId));
                                Set(session, "ConfirmedResult", fixture.Confirmed);
                                Set(session, "AppliedReward", fixture.Applied);
                                Set(session, "Status", fixture.Confirmed != null && fixture.Applied == null ? "El perfil está ocupado." : "");
                            }
                            Call(hud, "RenderScreen");
                            menu.GetComponent<UiPanelMotion>().Advance(1);
                            Canvas.ForceUpdateCanvases();
                            var sheet = menu.Find("ScreenContent/" + screen);
                            if (sheet == null || !sheet.gameObject.activeInHierarchy) problems.Add(screen + " has no visible page.");
                            string label = screen == ExpeditionScreen.Result ? "Result-" + results[tab].Name : screen + (tabs > 1 ? "-" + tab : "");
                            Inspect(menu, rect, label, problems);
                            if (screen == ExpeditionScreen.Contracts)
                            {
                                var posters = sheet.Find("Posters");
                                Require(posters.GetComponentsInChildren<Button>().Length == expectedContracts.Length, "All five contracts must have individual posters.");
                                var busts = strings.FindProperty("contractPortraits");
                                Require(busts.arraySize == expectedContracts.Length, "Every contract must have separate portrait art.");
                                for (int boss = 0; boss < busts.arraySize; boss++)
                                {
                                    var portrait = posters.Find("Poster" + boss + "/Portrait")?.GetComponent<Image>();
                                    var expected = (Sprite)busts.GetArrayElementAtIndex(boss).objectReferenceValue;
                                    Require(expected != null && portrait != null && portrait.sprite == expected,
                                        "Contract poster must display its authored bust: " + (boss + 1));
                                }
                                string selectedContract = session.Contract.Id;
                                hud.BrowseContract(2);
                                Require(hud.Screen == ExpeditionScreen.ContractDetails && session.Contract.Id == selectedContract,
                                    "Browsing a poster must open details without changing the proposal.");
                                Field(hud, "contractIndex", 0);
                                if (captures != null) { Field(hud, "screen", screen); Call(hud, "RenderScreen"); menu.GetComponent<UiPanelMotion>().Advance(1); }
                            }
                            if (screen == ExpeditionScreen.ContractDetails)
                            {
                                CheckContractDetails(sheet, hud, strings, expectedContracts[tab]);
                                if (tab == 0) CheckContractActivity(view, session, rect, captureCamera, resolution, captures, problems);
                                if (tab == tabs - 1) CheckReadyRoster(sheet, view, hud, session, expectedContracts[tab], rect, problems);
                            }
                            if (screen == ExpeditionScreen.Record)
                            {
                                if (tab == 0)
                                    CheckTechniqueIcon(sheet.Find("Leaf0/Profile/Slot3/Icon").GetComponent<Image>());
                                if (tab is 1 or 2)
                                    CheckHuntPages(sheet.Find("Leaf" + tab), hud, progression.Profile, tab == 2, rect, menu, problems);
                                if (tab == 3)
                                {
                                    CheckTechniqueCatalog(sheet, hud, resolution, rect, menu, problems);
                                    if (captures != null) hud.BrowseTechnique(HunterTechnique.Aliento);
                                }
                            }
                            if (screen == ExpeditionScreen.Preparation)
                                CheckTechniqueIcon(sheet.Find("Equipment/Slot3/Icon").GetComponent<Image>());
                            if (screen == ExpeditionScreen.Result)
                                CheckResult(sheet, strings, session);
                            if (screen == ExpeditionScreen.Attributes)
                                Require(sheet.Find("Map").GetComponentsInChildren<Button>().Length == UpgradeTreeRules.Ids.Length, "The skill tree must show all current choices.");
                            if (captures != null)
                            {
                                if (screen is ExpeditionScreen.TutorialWelcome or ExpeditionScreen.TutorialComplete)
                                {
                                    var buttons = (Button[])typeof(ExpeditionHud).GetField("actions", Fields).GetValue(hud);
                                    buttons[0].interactable = buttons[1].interactable = true;
                                    view.RenderMenu(screen, session, 0);
                                }
                                var renderer = view.GetType().GetField("previewStage", Fields)?.GetValue(view);
                                if (renderer != null) Call(renderer, "Draw", 8f, true);
                                foreach (var effect in menu.GetComponentsInChildren<UiSurfaceEffect>()) effect.Advance(.34f);
                                var backdrop = screen == ExpeditionScreen.Main ? PreviewRefuge(active, canvas, resolution) : null;
                                try { UiSmithChecks.Capture(captureCamera, resolution, Path.Combine(captures, label + ".png")); }
                                finally
                                {
                                    if (backdrop != null)
                                    {
                                        RenderTexture.ReleaseTemporary((RenderTexture)backdrop.texture);
                                        UnityEngine.Object.DestroyImmediate(backdrop.gameObject);
                                    }
                                }
                                foreach (var image in sheet.GetComponentsInChildren<UiPreviewImage>())
                                    Require(HasSilhouette(image.texture as RenderTexture), label + " has an empty preview: " + image.name);
                            }
                            rounds++;
                        }
                    }
                    if (screens.Contains(ExpeditionScreen.TutorialWelcome))
                        CheckTutorialGuide(view, menu, rect, captureCamera, resolution, captures, problems);
                }
                Require(before == JsonUtility.ToJson(progression.Profile), "Drawing UI or browsing a contract changed the fixture profile.");
                Require(active == SceneManager.GetActiveScene() && sceneDirty == active.isDirty, "UI verification changed the editing scene.");
            }
            finally
            {
                if (view != null) Call(view, "ReleasePreviews");
                UiArtDirectionChecks.ReleasePreview(root);
                preview.Cleanup();
                foreach (string path in new[] { save, save + ".bak", save + ".tmp" })
                    if (File.Exists(path)) File.Delete(path);
            }
            Require(problems.Count == 0, string.Join("\n", problems));
            Debug.Log($"Guild presentation verified in Edit Mode. {rounds} screen and tab layouts. " +
                (captures != null ? "Captures: " + captures : "Three aspect ratios."));
        }

        private static void CheckTutorialGuide(UiUpgradeView view, RectTransform menu, RectTransform canvas, Camera camera,
            Vector2 resolution, string captures, HashSet<string> problems)
        {
            menu.gameObject.SetActive(false);
            var target = new GameObject("Tutorial station fixture", typeof(RefugeInteraction), typeof(TextMeshPro));
            SceneManager.MoveGameObjectToScene(target, canvas.gameObject.scene);
            try
            {
                var station = target.GetComponent<RefugeInteraction>();
                var sign = target.GetComponent<TextMeshPro>();
                sign.color = UiPalette.Paper;
                target.transform.position = canvas.TransformPoint(new Vector3(260, 35, 4));
                for (var step = RefugeTutorialStep.Movement; step <= RefugeTutorialStep.Contracts; step++)
                {
                    bool controls = step is RefugeTutorialStep.Movement or RefugeTutorialStep.Combat;
                    station.Service = step switch
                    {
                        RefugeTutorialStep.Preparation => RefugeService.Preparation,
                        RefugeTutorialStep.Record => RefugeService.Record,
                        RefugeTutorialStep.Smith => RefugeService.Smith,
                        _ => RefugeService.Contracts
                    };
                    station.DisplayName = step switch
                    {
                        RefugeTutorialStep.Preparation => "Mesa de preparación",
                        RefugeTutorialStep.Record => "Registro del cazador",
                        RefugeTutorialStep.Smith => "Herrería",
                        _ => "Tablón de contratos"
                    };
                    Call(view, "RenderTutorialHud", step, controls ? null : station, false);
                    var guide = (RectTransform)canvas.Find("RefugeTutorial");
                    guide.GetComponent<UiPanelMotion>().Advance(1);
                    Canvas.ForceUpdateCanvases();
                    Require(guide.Find("Progress").GetComponent<TMP_Text>().text == $"{(int)step}/6" &&
                        !guide.GetComponent<CanvasGroup>().blocksRaycasts && !guide.GetComponentsInChildren<Graphic>().Any(g => g.raycastTarget),
                        "The tutorial shows progress without intercepting input.");
                    Inspect(guide, canvas, $"Tutorial {step} at {resolution.x}x{resolution.y}", problems);
                    Call(view, "RenderTutorialMarker", camera);
                    if (captures != null && step <= RefugeTutorialStep.Preparation)
                        UiSmithChecks.Capture(camera, resolution, Path.Combine(captures, "Tutorial-" + step + ".png"));
                }

                var marker = (RectTransform)canvas.Find("TutorialMarker");
                Require(marker.gameObject.activeSelf && marker.Find("Target").gameObject.activeSelf && sign.color != UiPalette.Paper,
                    "The in-view marker and highlight must follow the current station.");
                target.transform.position += camera.transform.right * canvas.rect.width;
                Call(view, "RenderTutorialMarker", camera);
                Require(marker.Find("Direction").gameObject.activeSelf && marker.anchoredPosition.x > 0 && !marker.Find("Target").gameObject.activeSelf,
                    "An off-screen station must show a rightward pointer inside the canvas.");
                if (captures != null)
                    UiSmithChecks.Capture(camera, resolution, Path.Combine(captures, "Tutorial-Offscreen.png"));
                target.transform.position = camera.transform.position - camera.transform.forward * 5 - camera.transform.right;
                Call(view, "RenderTutorialMarker", camera);
                Require(marker.Find("Direction").gameObject.activeSelf && marker.anchoredPosition.x < 0,
                    "A station behind the camera must guide the player toward the correct side.");

                Call(view, "RenderTutorialHud", RefugeTutorialStep.Contracts, station, true);
                Require(!marker.gameObject.activeSelf && sign.color == UiPalette.Paper, "Arrival removes the marker and restores the station.");
                Call(view, "HideTutorialHud");
                var card = canvas.Find("RefugeTutorial");
                card.GetComponent<UiPanelMotion>().Advance(1);
                Require(!card.gameObject.activeSelf && !marker.gameObject.activeSelf, "Leaving the guide clears its card and marker.");
            }
            finally
            {
                Call(view, "HideTutorialHud");
                UnityEngine.Object.DestroyImmediate(target);
            }
        }

        private static void CheckTechniqueCatalog(Transform sheet, ExpeditionHud hud, Vector2 resolution, RectTransform canvas,
            RectTransform menu, HashSet<string> problems)
        {
            var grid = sheet.Find("Leaf3/Techniques");
            var detail = sheet.Find("Leaf3/Technique");
            var buttons = grid.GetComponentsInChildren<Button>();
            Require(buttons.Length == 8 && buttons.All(button => button.interactable), "The journal browses all eight techniques.");
            var glyphs = buttons.Select(button => button.transform.Find("Glyph").GetComponent<Image>().sprite).ToArray();
            Require(glyphs.All(glyph => glyph != null) && glyphs.Distinct().Count() == 8, "Technique cards have eight authored glyphs.");
            foreach (var button in buttons) CheckTechniqueIcon(button.transform.Find("Glyph").GetComponent<Image>());
            CheckTechniqueIcon(detail.Find("Symbol").GetComponent<Image>());
            Require(buttons.Count(button => button.transform.Find("EquippedMark").gameObject.activeSelf) == 1,
                "Highlight exactly the confirmed technique.");
            var actions = (Button[])typeof(ExpeditionHud).GetField("actions", Fields).GetValue(hud);
            Require(!actions[2].interactable && !actions[3].interactable, "Equipment changes require an active refuge session.");
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].onClick.Invoke();
                Canvas.ForceUpdateCanvases();
                string advantage = detail.Find("Benefits/Effects").GetComponent<TMP_Text>().text;
                Require(hud.SelectedTechnique == TechniqueRules.Available[i] &&
                    detail.Find("Description").GetComponent<TMP_Text>().text.Length > 0 &&
                    (advantage.StartsWith("+") || advantage.StartsWith("−")),
                    "Every accessible card shows a definition and a signed advantage.");
                Require(detail.Find("Penalties/Effects").GetComponent<TMP_Text>().text.Length > 0 &&
                    detail.Find("Comparison/Stat0/After").GetComponent<TMP_Text>().text.Length > 0,
                    "Show drawbacks and prospective statistics.");
                Inspect(menu, canvas, $"Technique {i + 1} at {resolution.x}x{resolution.y}", problems);
            }
            hud.BrowseTechnique(HunterTechnique.BrasaVital);
            Require(detail.Find("Comparison/Stat0/After").GetComponent<TMP_Text>().text == "430" &&
                detail.Find("Specialization").GetComponent<TMP_Text>().text.Contains("Potencia"),
                "The UI displays the authored Potencia example.");
            hud.BrowseTechnique(HunterTechnique.PasoEspectral);
        }

        private static void CheckTechniqueIcon(Image icon)
        {
            var shape = icon.GetComponent<UiTechniqueIcon>();
            Require(shape != null && shape.isActiveAndEnabled && !icon.raycastTarget, "Technique art must be round and leave the underlying control interactive.");
            var mesh = icon.canvasRenderer.GetMesh();
            if (mesh != null)
                Require(mesh.vertexCount > 4 && mesh.colors32.Any(color => color.a == 0), "The rendered technique icon needs a feathered circular edge.");
        }

        private static void CheckHuntPages(Transform sheet, ExpeditionHud hud, PlayerProfile profile, bool feats, RectTransform canvas,
            RectTransform menu, HashSet<string> problems)
        {
            var chronicle = sheet.Find("Chronicle");
            int priorBoss = hud.SelectedRecordBoss;
            for (int boss = 1; boss <= CampaignRules.BossNames.Length; boss++)
            {
                sheet.Find("Targets/Boss" + (boss - 1)).GetComponent<Button>().onClick.Invoke();
                Canvas.ForceUpdateCanvases();
                string id = CampaignRules.BossIds[boss - 1];
                Require(chronicle.Find("Boss").GetComponent<TMP_Text>().text == CampaignRules.BossNames[boss - 1], "The archive must follow the selected boss.");
                if (feats)
                {
                    var rows = chronicle.Cast<Transform>().Where(child => child.name.StartsWith("FeatRow", StringComparison.Ordinal)).ToArray();
                    int shownEarned = rows.Count(row => row.Find("Status").GetComponent<TMP_Text>().text == "Obtenido");
                    int expected = HuntResultRules.PmAchievementIds.Count(key => HuntResultRules.HasAchievement(profile, id, key));
                    if (HuntResultRules.HasAchievement(profile, id, HuntMasteryRules.IdentityId(boss))) expected++;
                    if (HuntResultRules.HasAchievement(profile, id, HuntMasteryRules.FastTimeId)) expected++;
                    Require(rows.Length == 7 && shownEarned == expected && rows.All(row => row.Find("FeatGlyph").GetComponent<Image>().sprite != null),
                        "Show each feat and its personal earned state with a visible glyph.");
                }
                else
                {
                    bool available = CampaignRules.Eligible(profile, CampaignRules.ContractId(boss, 0));
                    Require(chronicle.Find("Stage/Effigy").gameObject.activeSelf == available &&
                        chronicle.Find("Stage/LockedCrest").gameObject.activeSelf != available &&
                        chronicle.Find("RankCard/Rank").GetComponent<TMP_Text>().text ==
                        (string)typeof(ExpeditionHud).GetMethod("HuntRankName", BindingFlags.Static | BindingFlags.NonPublic)
                            .Invoke(null, new object[] { HuntMasteryRules.Rank(profile, boss) }),
                        "The archive must show the personal rank and reveal only accessible models.");
                    Require(Enumerable.Range(0, 4).All(size => chronicle.Find($"Times/Time{size}/Time") != null),
                        "The archive must keep all original group sizes.");
                }
                Inspect(menu, canvas, $"Record {(feats ? "feats" : "archive")} · boss {boss}", problems);
            }
            hud.BrowseRecordBoss(priorBoss);
        }

        private static void CheckResult(Transform sheet, SerializedObject view, TrialSession session)
        {
            int boss = session.Contract.BossNumber;
            var expected = (Sprite)view.FindProperty("portraits").GetArrayElementAtIndex(boss).objectReferenceValue;
            var portrait = sheet.Find("Effigy/BossPortrait").GetComponent<Image>();
            Require(expected != null && portrait.sprite == expected && !portrait.raycastTarget,
                "Result must retain the full portrait as the contract boss preview fallback.");

            var preview = sheet.Find("Effigy/Boss").GetComponent<UiPreviewImage>();
            bool animated = session.DisplayedResult is AttemptPhase.Victory or AttemptPhase.Defeat;
            Require(preview.gameObject.activeSelf == animated && !preview.raycastTarget,
                "Victory and defeat show the model without intercepting result input.");
            if (animated)
            {
                CheckBossIdle(preview, view, boss);
                var atmosphere = sheet.Find("Effigy/Backdrop/Atmosphere").GetComponent<UiSurfaceEffect>();
                atmosphere.Advance(1.5f);
                var style = typeof(UiSurfaceEffect).GetField("style", Fields).GetValue(atmosphere);
                Require(atmosphere.enabled && !atmosphere.raycastTarget && style.Equals(session.PresentationSettings.Bosses[boss - 1].Particles),
                    "Result particles must match the contract dossier and continue after the entrance.");
            }

            var report = sheet.Find("Receipt");
            var verdict = report.Find("Verdict");
            bool saved = session.AppliedReward != null;
            bool confirmed = session.ConfirmedResult != null;
            bool paid = session.DisplayedResult == AttemptPhase.Victory && saved && session.AppliedReward.Eligible;
            bool defeat = session.DisplayedResult == AttemptPhase.Defeat;
            string expectedState = saved ? "Resultado guardado" : confirmed ? "Guardado pendiente" : "Esperando comprobante";
            Require(verdict.Find("SaveState").GetComponent<TMP_Text>().text == expectedState &&
                string.IsNullOrEmpty(verdict.Find("Time").GetComponent<TMP_Text>().text) == !confirmed,
                "The verdict must distinguish saved, pending and unconfirmed receipts.");
            Require(report.Find("Payment").gameObject.activeSelf == paid && report.Find("RetryHint").gameObject.activeSelf == defeat,
                "Only paid victories show rewards and only defeats show the retry hint.");
            if (paid)
                Require(report.Find("Payment/Reward0/Amount").GetComponent<TMP_Text>().text == "+" + session.AppliedReward.Coins,
                    "The payment must show the personal credited amount.");
            if (defeat)
            {
                string hint = report.Find("RetryHint/Advice").GetComponent<TMP_Text>().text;
                Require(!string.IsNullOrEmpty(hint) && UiUpgradeView.BossDescription(boss).EndsWith(hint, StringComparison.Ordinal) &&
                    verdict.Find("Consequence").GetComponent<TMP_Text>().text.Contains("ni pérdida de recursos"),
                    "Defeat must show the contract hint and clarify resource preservation.");
            }
        }

        private static void CheckContractDetails(Transform sheet, ExpeditionHud hud, SerializedObject view, ContractDefinition contract)
        {
            var preview = sheet.Find("BossStage/Boss").GetComponent<UiPreviewImage>();
            CheckBossIdle(preview, view, contract.BossNumber);
            Require(preview.raycastTarget, "Contract details must retain drag interaction.");
            var rewards = sheet.Find("Rewards").GetComponentsInChildren<Image>()
                .Where(image => image.name == "Icon").Select(image => image.sprite).ToArray();
            Require(rewards.Length == 3 && rewards.All(sprite => sprite != null) && rewards.Distinct().Count() == rewards.Length,
                "Coins, guild fragments and the boss material need distinct reward icons.");
            var activeActions = ((Button[])typeof(ExpeditionHud).GetField("actions", Fields).GetValue(hud))
                .Where(button => button.gameObject.activeInHierarchy).ToArray();
            Require(activeActions.Length == 1 && activeActions[0].GetComponentInChildren<TMP_Text>().text == "Iniciar expedición",
                "Solo contracts expose a single departure action.");
        }

        private static void CheckBossIdle(UiPreviewImage preview, SerializedObject view, int boss)
        {
            var model = (GameObject)view.FindProperty("previewModels").GetArrayElementAtIndex(boss).objectReferenceValue;
            Require(model != null && (GameObject)typeof(UiPreviewImage).GetField("Source", Fields).GetValue(preview) == model,
                "The preview must use the contract boss model: " + boss);
            var binding = new SerializedObject(model.GetComponent<UiPreviewModel>());
            var idle = binding.FindProperty("idle").objectReferenceValue as AnimationClip;
            Require(binding.FindProperty("animator").objectReferenceValue != null && idle != null &&
                idle.name.Contains("Idle", StringComparison.OrdinalIgnoreCase) && idle.length > 0,
                "The preview must use the existing idle clip: " + boss);
        }

        private static void CheckContractActivity(UiUpgradeView view, TrialSession session, RectTransform canvas, Camera camera,
            Vector2 resolution, string captures, HashSet<string> problems)
        {
            Call(view, "DrawProposalNotice", session, "Ágata del Gremio");
            var notice = (RectTransform)canvas.Find("ContractNotice");
            notice.GetComponent<UiPanelMotion>().Advance(1);
            Canvas.ForceUpdateCanvases();
            Inspect(notice, canvas, "ContractNotice", problems);
            Require(notice.GetComponentsInChildren<Button>().Length == 2 &&
                notice.Find("Portrait").GetComponent<Image>().sprite != null, "A proposal needs both actions and its boss portrait.");
            if (captures != null) UiSmithChecks.Capture(camera, resolution, Path.Combine(captures, "ContractNotice.png"));
            notice.gameObject.SetActive(false);

            Call(view, "DrawDepartureCountdown", session.Contract, session.PresentationSettings.Bosses[0], 2.4f, true);
            var countdown = (RectTransform)canvas.Find("DepartureCountdown");
            countdown.GetComponent<UiPanelMotion>().Advance(1);
            Canvas.ForceUpdateCanvases();
            Inspect(countdown, canvas, "DepartureCountdown", problems);
            Require(countdown.Find("Contract/Seconds").GetComponent<TMP_Text>().text == "3" &&
                countdown.Find("Contract/Cancel").GetComponent<Button>().interactable &&
                countdown.Find("Motes").GetComponent<UiSurfaceEffect>().enabled,
                "The departure presentation must show the shared countdown, themed effect and cancellation action.");
            if (captures != null) UiSmithChecks.Capture(camera, resolution, Path.Combine(captures, "DepartureCountdown.png"));
            countdown.gameObject.SetActive(false);
        }

        private static void CheckReadyRoster(Transform sheet, UiUpgradeView view, ExpeditionHud hud, TrialSession session,
            ContractDefinition contract, RectTransform canvas, HashSet<string> problems)
        {
            Set(session, "IsOnline", true);
            Call(hud, "RenderScreen");
            var roster = (RectTransform)sheet.Find("ReadyCheck");
            Require(roster.gameObject.activeSelf && !sheet.Find("SealReward").gameObject.activeSelf,
                "Online details must show the roster without the solo panel.");
            var member = PrivateRoomRules.Loadout(new PlayerProfile());
            member.ProfileReceived = true;
            member.CanSave = true;
            string missing = PrivateRoomRules.AccessBlocker(member, contract, 0);
            var row = (RectTransform)roster.Find("Hunter0");
            row.gameObject.SetActive(true);
            Call(view, "DrawContractMember", row, "Ágata del Gremio", "Anfitrión · Tú", true, false, false, missing);
            Canvas.ForceUpdateCanvases();
            Inspect(roster, canvas, "ReadyCheck", problems);
            Require(row.Find("Missing").GetComponent<TMP_Text>().text == missing,
                "Each blocked hunter must see the exact missing requirements.");
            Set(session, "IsOnline", false);
            Call(hud, "RenderScreen");
            Require(!roster.gameObject.activeSelf && sheet.Find("SealReward").gameObject.activeSelf,
                "Returning to solo must restore the solo contract layout.");
        }

        internal static RawImage PreviewRefuge(Scene active, Canvas canvas, Vector2 resolution)
        {
            var stage = active.GetRootGameObjects().FirstOrDefault(root => root.name == "RefugeTitleStage");
            if (stage == null) return null;
            var camera = stage.GetComponentInChildren<Camera>(true);
            var target = RenderTexture.GetTemporary((int)resolution.x, (int)resolution.y, 24);
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                var picture = new GameObject("Refuge background", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                picture.transform.SetParent(canvas.transform, false);
                picture.transform.SetAsFirstSibling();
                picture.rectTransform.anchorMin = Vector2.zero;
                picture.rectTransform.anchorMax = Vector2.one;
                picture.rectTransform.offsetMin = picture.rectTransform.offsetMax = Vector2.zero;
                picture.texture = target;
                picture.raycastTarget = false;
                return picture;
            }
            catch
            {
                RenderTexture.ReleaseTemporary(target);
                throw;
            }
        }

        private static bool HasSilhouette(RenderTexture target)
        {
            if (target == null || !target.IsCreated()) return false;
            var previous = RenderTexture.active;
            var copy = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = target;
                copy.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                var pixels = copy.GetPixels32();
                int visible = 0;
                for (int i = 0; i < pixels.Length; i += 13)
                    if (pixels[i].a > 12) visible++;
                return visible > pixels.Length / 1300 && visible < pixels.Length / 14;
            }
            finally
            {
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(copy);
            }
        }

        private static void Inspect(RectTransform menu, RectTransform canvas, string page, HashSet<string> problems)
        {
            var bounds = canvas.rect;
            bounds.xMin -= 2; bounds.xMax += 2; bounds.yMin -= 2; bounds.yMax += 2;
            var corners = new Vector3[4];
            var controls = menu.GetComponentsInChildren<Selectable>();
            var boxes = new Rect[controls.Length];
            for (int i = 0; i < controls.Length; i++)
            {
                ((RectTransform)controls[i].transform).GetWorldCorners(corners);
                var min = canvas.InverseTransformPoint(corners[0]);
                var max = canvas.InverseTransformPoint(corners[2]);
                boxes[i] = Rect.MinMaxRect(min.x + 2, min.y + 2, max.x - 2, max.y - 2);
                if (!bounds.Contains(min) || !bounds.Contains(max)) problems.Add(page + " control outside canvas: " + controls[i].name);
                for (int j = 0; j < i; j++)
                    if (boxes[i].Overlaps(boxes[j])) problems.Add(page + " controls overlap: " + controls[i].name + " / " + controls[j].name);
            }
            foreach (var text in menu.GetComponentsInChildren<TMP_Text>())
            {
                if (string.IsNullOrEmpty(text.text) || text.overflowMode == TextOverflowModes.Overflow) continue;
                text.ForceMeshUpdate();
                if (text.isTextOverflowing) problems.Add(page + " text truncated: " + text.name + " · " + text.text);
            }
        }

        private static object Call(object target, string method, params object[] args) => target.GetType().GetMethod(method, Fields).Invoke(target, args);
        private static void Field(object target, string name, object value) => target.GetType().GetField(name, Fields).SetValue(target, value);
        private static void Set(object target, string name, object value) => target.GetType().GetProperty(name).SetValue(target, value);
        private static void Require(bool valid, string message)
        {
            if (!valid) throw new InvalidOperationException(message);
        }
    }
}

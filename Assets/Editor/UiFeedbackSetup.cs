using System;
using System.Linq;
using ContractSlayers;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace ContractSlayers.Editor
{
    public static class UiFeedbackSetup
    {
        public const string AudioPath = "Assets/06_Audio/SFX/UI/";
        private static readonly string[] LicensedClips = { "handleCoins2", "cloth1", "cloth2", "metalClick" };

        [MenuItem("Contract Slayers/UI/Apply Audiovisual Feedback")]
        public static void Apply()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "UI feedback setup is edit-mode only.");
            for (int i = 0; i < SceneManager.sceneCount; i++) Require(!SceneManager.GetSceneAt(i).isDirty, "Save open scenes before UI feedback setup.");
            foreach (string name in LicensedClips)
            {
                var importer = AssetImporter.GetAtPath(AudioPath + name + ".ogg") as AudioImporter;
                Require(importer != null, "Import the licensed UI audio first: " + name);
                importer.forceToMono = true;
                var settings = importer.defaultSampleSettings;
                settings.preloadAudioData = true;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.Vorbis; settings.quality = .9f;
                importer.defaultSampleSettings = settings; importer.SaveAndReimport();
            }
            var root = PrefabUtility.LoadPrefabContents(ExpeditionSetup.SystemsPath);
            try
            {
                Style(root.GetComponentInChildren<Canvas>(true));
                PrefabUtility.SaveAsPrefabAsset(root, ExpeditionSetup.SystemsPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("UI audiovisual feedback saved. Original UI controls and gameplay callbacks were preserved. No audio audition or gameplay was run.");
        }

        public static void Style(Canvas canvas)
        {
            var root = canvas.transform;
            var hud = canvas.GetComponent<TrialHud>();
            var session = new SerializedObject(hud).FindProperty("session").objectReferenceValue;
            var feedback = canvas.GetComponent<UiFeedback>() ?? canvas.gameObject.AddComponent<UiFeedback>();
            TrialSetup.Set(feedback, "session", session);
            var audio = Child(root, "InterfaceAudio");
            var voices = new AudioSource[3];
            for (int i = 0; i < voices.Length; i++)
            {
                var voice = Child(audio, "Voice" + i);
                voices[i] = voice.GetComponent<AudioSource>();
                if (voices[i] == null) voices[i] = voice.gameObject.AddComponent<AudioSource>();
                voices[i].playOnAwake = false; voices[i].loop = false; voices[i].spatialBlend = 0;
                voices[i].volume = .25f; voices[i].priority = 192; voices[i].dopplerLevel = 0;
            }
            SetArray(feedback, "voices", voices);
            ConfigureAudio(feedback, BeastSetup.AudioGroup("Interface"));
            CreateNotification(root, feedback);
            foreach (var control in canvas.GetComponentsInChildren<UnityEngine.UI.Selectable>(true))
                StyleControl(control);
            foreach (var bar in canvas.GetComponentsInChildren<UiBarFeedback>(true))
            {
                var flash = Image(bar.transform, "ResourceFlash", "Surface", new Color(1, .7f, .6f, 0));
                Stretch(flash.rectTransform, Vector2.zero, Vector2.zero);
                TrialSetup.Set(bar, "changeFlash", flash);
                var so = new SerializedObject(bar);
                so.FindProperty("lossCue").enumValueIndex = (int)(bar.name == "HealthBar" ? UiSound.Damage : bar.name == "StaminaBar" ? UiSound.Stamina : UiSound.Count);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (string name in new[] { "TrialMenus", "EncounterResult" })
            {
                var panel = root.Find(name);
                if (panel != null && panel.GetComponent<UiPanelMotion>() == null) panel.gameObject.AddComponent<UiPanelMotion>();
            }
            var expedition = canvas.GetComponent<ExpeditionHud>();
            if (expedition != null)
            {
                ConfigureVolume(root, expedition);
                ConfigureAmbienceVolume(expedition);
            }
            root.Find("InterfaceNotification").SetAsLastSibling();
        }

        internal static void ConfigureAudio(UiFeedback feedback, AudioMixerGroup mixer)
        {
            var data = new SerializedObject(feedback);
            var voices = data.FindProperty("voices");
            for (int i = 0; i < voices.arraySize; i++)
            {
                var source = (AudioSource)voices.GetArrayElementAtIndex(i).objectReferenceValue;
                source.outputAudioMixerGroup = mixer;
                source.bypassReverbZones = true;
            }
            var clips = data.FindProperty("clips");
            var variations = data.FindProperty("variants");
            clips.arraySize = variations.arraySize = (int)UiSound.Count;
            for (int i = 0; i < clips.arraySize; i++)
            {
                var cue = (UiSound)i;
                var assets = cue switch
                {
                    UiSound.Reward => Licensed("handleCoins2"),
                    UiSound.Damage => Licensed("cloth1"),
                    UiSound.Stamina => Licensed("cloth2"),
                    UiSound.ForgeSelect => Licensed("metalClick"),
                    UiSound.ForgeOpen => ExpeditionAudioSetup.Takes(ExpeditionAudioSetup.Environment + "MetalHandling"),
                    _ => ExpeditionAudioSetup.Takes(ExpeditionAudioSetup.Interface + (cue switch
                    {
                        UiSound.Click or UiSound.Setting => "Select",
                        UiSound.Contract or UiSound.ContractReceived or UiSound.BoardClose => "Parchment",
                        UiSound.Purchase => "Upgrade",
                        UiSound.BoardOpen => "Board",
                        UiSound.ContractSeal or UiSound.CombatStart => "Seal",
                        UiSound.ForgeClose or UiSound.Reset => "Repair",
                        UiSound.RoomJoin => "Room",
                        UiSound.RoomLeave => "Cancel",
                        UiSound.BossTitle or UiSound.Defeat => "Warning",
                        UiSound.Victory => "Unlock",
                        UiSound.Result => "Open",
                        _ => cue.ToString()
                    }))
                };
                clips.GetArrayElementAtIndex(i).objectReferenceValue = assets[0];
                ExpeditionAudioSetup.SetClips(variations.GetArrayElementAtIndex(i).FindPropertyRelative("Clips"), assets);
            }
            data.ApplyModifiedPropertiesWithoutUndo();

            static AudioClip[] Licensed(string name) => new[] { ExpeditionAudioSetup.Clip("SFX/UI/" + name + ".ogg") };
        }

        public static void StyleControl(UnityEngine.UI.Selectable control)
        {
            var effect = control.GetComponent<UiControlFeedback>() ?? control.gameObject.AddComponent<UiControlFeedback>();
            var glow = Image(control.transform, "InteractionGlow", "Surface", new Color(UiFeedback.Gold.r, UiFeedback.Gold.g, UiFeedback.Gold.b, 0));
            Stretch(glow.rectTransform, new Vector2(3, 3), new Vector2(-3, -3));
            TrialSetup.Set(effect, "glow", glow);
            var burst = Burst(control.transform, "InteractionSparks");
            burst.rectTransform.anchorMin = burst.rectTransform.anchorMax = new Vector2(0, .5f);
            burst.rectTransform.anchoredPosition = new Vector2(28, 0);
            burst.rectTransform.sizeDelta = new Vector2(120, 64);
            TrialSetup.Set(effect, "burst", burst);
            if (control.name == "Close" || control.name == "Resume" || control.name == "StopSession") effect.Cue = UiSound.Cancel;
        }

        private static void ConfigureVolume(Transform root, ExpeditionHud hud)
        {
            var options = root.Find("ExpeditionMenu/Options");
            var volume = options.Find("InterfaceVolume");
            if (volume == null)
            {
                volume = UnityEngine.Object.Instantiate(options.Find("Slider4").gameObject, options).transform;
                volume.name = "InterfaceVolume";
                var slider = volume.GetComponent<UnityEngine.UI.Slider>();
                slider.minValue = 0; slider.maxValue = 1; slider.SetValueWithoutNotify(.75f);
                var caption = UnityEngine.Object.Instantiate(options.Find("Label4").gameObject, options).transform;
                caption.name = "InterfaceVolumeLabel";
                caption.GetComponent<TMP_Text>().text = "Sonidos de interfaz";
            }
            for (int i = 0; i < 6; i++)
            {
                var slider = i < 5 ? options.Find("Slider" + i) : volume;
                var label = options.Find(i < 5 ? "Label" + i : "InterfaceVolumeLabel");
                ((RectTransform)slider).anchoredPosition = new Vector2(490, -i * 78 - 4);
                ((RectTransform)label).anchoredPosition = new Vector2(12, -i * 78);
            }
            var invert = (RectTransform)options.Find("InvertY");
            invert.anchorMin = invert.anchorMax = invert.pivot = new Vector2(0, 1); invert.anchoredPosition = new Vector2(12, -478);
            TrialSetup.Set(hud, "interfaceVolume", volume.GetComponent<UnityEngine.UI.Slider>());
        }

        internal static void ConfigureAmbienceVolume(ExpeditionHud hud)
        {
            var options = hud.transform.Find("ExpeditionMenu/Options");
            var control = options.Find("AmbienceVolume");
            if (control == null)
            {
                control = UnityEngine.Object.Instantiate(options.Find("InterfaceVolume").gameObject, options).transform;
                control.name = "AmbienceVolume";
                var label = UnityEngine.Object.Instantiate(options.Find("InterfaceVolumeLabel").gameObject, options).transform;
                label.name = "AmbienceVolumeLabel";
                label.GetComponent<TMP_Text>().text = "Ambiente";
                ((RectTransform)control).anchoredPosition = new Vector2(490, -472);
                ((RectTransform)label).anchoredPosition = new Vector2(12, -468);
                ((RectTransform)options.Find("InvertY")).anchoredPosition = new Vector2(12, -552);
            }
            var slider = control.GetComponent<UnityEngine.UI.Slider>();
            slider.SetValueWithoutNotify(1);
            TrialSetup.Set(hud, "ambienceVolume", slider);
            StyleControl(slider);

            var view = hud.GetComponent<UiUpgradeView>();
            if (view == null || control.Find("Readout") == null) return;
            var serialized = new SerializedObject(view);
            var readouts = serialized.FindProperty("settingValues");
            readouts.arraySize = 7;
            readouts.GetArrayElementAtIndex(6).objectReferenceValue = control.Find("Readout").GetComponent<TMP_Text>();
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateNotification(Transform parent, UiFeedback feedback)
        {
            var panel = Child(parent, "InterfaceNotification");
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, 0);
            panel.anchoredPosition = new Vector2(0, 20); panel.sizeDelta = new Vector2(760, 80);
            var background = panel.GetComponent<UnityEngine.UI.Image>() ?? panel.gameObject.AddComponent<UnityEngine.UI.Image>();
            background.sprite = Sprite("Surface"); background.type = UnityEngine.UI.Image.Type.Sliced;
            background.color = new Color(.04f, .05f, .06f, .98f); background.raycastTarget = false;
            var accent = Image(panel, "NoticeFrame", "Frame", UiFeedback.Gold);
            Stretch(accent.rectTransform, Vector2.zero, Vector2.zero);
            var textRoot = Child(panel, "NoticeText");
            Stretch(textRoot, new Vector2(64, 8), new Vector2(-24, -8));
            var text = textRoot.GetComponent<TextMeshProUGUI>() ?? textRoot.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            text.fontSize = text.fontSizeMax = 20; text.fontSizeMin = 18; text.enableAutoSizing = true;
            text.color = new Color(.93f, .9f, .85f); text.raycastTarget = false; text.text = "";
            text.alignment = TextAlignmentOptions.MidlineLeft;
            var group = panel.GetComponent<CanvasGroup>();
            if (group == null) group = panel.gameObject.AddComponent<CanvasGroup>();
            group.interactable = group.blocksRaycasts = false; group.alpha = 0;
            var burst = Burst(panel, "NoticeSparks");
            burst.rectTransform.anchorMin = burst.rectTransform.anchorMax = new Vector2(0, .5f);
            burst.rectTransform.anchoredPosition = new Vector2(30, 0); burst.rectTransform.sizeDelta = new Vector2(100, 64);
            TrialSetup.Set(feedback, "notification", group); TrialSetup.Set(feedback, "notificationText", text);
            TrialSetup.Set(feedback, "notificationAccent", accent); TrialSetup.Set(feedback, "notificationBurst", burst);
            panel.gameObject.SetActive(false);
        }

        private static UiBurstGraphic Burst(Transform parent, string name)
        {
            var rect = Child(parent, name);
            if (!rect.TryGetComponent<CanvasRenderer>(out _)) rect.gameObject.AddComponent<CanvasRenderer>();
            var graphic = rect.GetComponent<UiBurstGraphic>() ?? rect.gameObject.AddComponent<UiBurstGraphic>();
            graphic.raycastTarget = false; graphic.enabled = false;
            return graphic;
        }

        private static UnityEngine.UI.Image Image(Transform parent, string name, string sprite, Color color)
        {
            var rect = Child(parent, name);
            var image = rect.GetComponent<UnityEngine.UI.Image>() ?? rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.sprite = Sprite(sprite); image.type = UnityEngine.UI.Image.Type.Sliced; image.color = color; image.raycastTarget = false;
            return image;
        }

        private static Sprite Sprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/07_UI/Icons/" + name + ".png");
        private static RectTransform Child(Transform parent, string name)
        {
            var existing = parent.Find(name) as RectTransform;
            if (existing != null) return existing;
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false); rect.gameObject.layer = 5;
            return rect;
        }
        private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
        { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = min; rect.offsetMax = max; }
        private static void SetArray(Component component, string name, UnityEngine.Object[] items)
        {
            var so = new SerializedObject(component); var field = so.FindProperty(name); field.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) { Require(items[i] != null, "Missing UI feedback asset: " + name); field.GetArrayElementAtIndex(i).objectReferenceValue = items[i]; }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}

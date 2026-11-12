using System;
using System.Linq;
using ContractSlayers;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace ContractSlayers.Editor
{
    public static class UiThemeChecks
    {
        [MenuItem("Contract Slayers/UI/Validate Presentation (Edit Mode)")]
        public static void Run()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit-mode checks only.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionSetup.SystemsPath);
            var hud = prefab.GetComponentInChildren<ExpeditionHud>(true);
            var serialized = new SerializedObject(hud);
            Check(serialized.FindProperty("actions").arraySize == 5, "Keep all five actions.");
            foreach (var type in new[] { typeof(TrialHud), typeof(ExpeditionHud) })
            {
                var fields = new SerializedObject(prefab.GetComponentInChildren(type, true)).GetIterator();
                while (fields.NextVisible(true)) if (fields.propertyType == SerializedPropertyType.ObjectReference)
                    Check(fields.objectReferenceValue != null, "Missing UI reference: " + fields.propertyPath);
            }
            foreach (var button in prefab.GetComponentsInChildren<UnityEngine.UI.Button>(true))
                Check(button.targetGraphic != null && button.GetComponentInChildren<TMP_Text>(true) != null &&
                    button.transition == UnityEngine.UI.Selectable.Transition.ColorTint, "Button presentation missing: " + button.name);
            foreach (var image in prefab.GetComponentsInChildren<UnityEngine.UI.Image>(true).Where(x =>
                x.name == "ThemeFrame" || x.name == "ActionGlyph" || x.name == "HeaderSeal" || x.name == "AshWatermark"))
                Check(!image.raycastTarget && image.sprite != null, "Decorations must never capture input.");
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/07_UI/Fonts/Oswald SDF.asset");
            Check(font != null && font.atlasPopulationMode == AtlasPopulationMode.Static && font.HasCharacters("ÁÉÍÓÚÜÑáéíóúüñ¡¿"), "Bake Spanish heading glyphs.");
            CheckMotion();
            CheckBars();
            CheckPostureFill(prefab);
            CheckLayout();
            Check(Fusion.NetworkRunner.Instances.Count() == 0, "Checks must not start a network runner.");
            Debug.Log("UI edit-mode checks passed: references, five actions, input-safe decorations, Spanish glyphs, panel reversal/closing, and independent bar feedback. Gameplay was not run.");
        }

        private static void CheckPostureFill(GameObject root)
        {
            var original = root.GetComponentsInChildren<UnityEngine.UI.Slider>(true).Single(s => s.name == "BossPosture");
            var copy = UnityEngine.Object.Instantiate(original.gameObject);
            try
            {
                var slider = copy.GetComponent<UnityEngine.UI.Slider>();
                copy.SetActive(true);
                float previousWidth = 0;
                foreach (float value in new[] { .125f, .5f, 1f })
                {
                    slider.SetValueWithoutNotify(value);
                    var fill = slider.fillRect;
                    var image = fill.GetComponent<UnityEngine.UI.Image>();
                    Check(fill.rect.height > 0 && fill.rect.width > previousWidth && image.enabled && image.color.a > 0,
                        "Boss posture fill must remain visible and grow with accumulated posture.");
                    previousWidth = fill.rect.width;
                }
                slider.SetValueWithoutNotify(0);
                Check(slider.normalizedValue == 0, "Posture reset must return the displayed value to zero.");
            }
            finally { UnityEngine.Object.DestroyImmediate(copy); }
        }

        private static void CheckMotion()
        {
            var obj = new GameObject("PanelMotionCheck", typeof(RectTransform), typeof(CanvasGroup), typeof(UiPanelMotion));
            try
            {
                var motion = obj.GetComponent<UiPanelMotion>();
                var group = obj.GetComponent<CanvasGroup>();
                motion.SetVisible(true, 1); motion.Advance(.16f);
                Check(group.alpha == 1 && obj.activeSelf, "Panel must finish opening.");
                motion.SetVisible(false, 0);
                Check(!group.blocksRaycasts && !group.interactable, "Close must release input immediately.");
                motion.Advance(.08f);
                Check(group.alpha > 0 && group.alpha < 1, "Closing must fade.");
                motion.SetVisible(true, 2); motion.Advance(.16f);
                Check(group.alpha == 1 && group.blocksRaycasts && obj.activeSelf, "Reopening during close must recover.");
                motion.SetVisible(true, 2);
                Check(group.alpha == 1, "Refreshing the same screen must not restart animation.");
                motion.SetVisible(false, 0); motion.Advance(.16f);
                Check(!obj.activeSelf, "Closing must eventually deactivate the panel.");
            }
            finally { UiArtDirectionChecks.ReleasePreview(obj); UnityEngine.Object.DestroyImmediate(obj); }
        }

        private static void CheckBars()
        {
            var obj = new GameObject("BarFeedbackCheck", typeof(RectTransform), typeof(UnityEngine.UI.Slider), typeof(UiBarFeedback));
            try
            {
                var slider = obj.GetComponent<UnityEngine.UI.Slider>();
                var feedback = obj.GetComponent<UiBarFeedback>();
                var trail = new GameObject("Trail", typeof(RectTransform)).GetComponent<RectTransform>(); trail.SetParent(obj.transform);
                TrialSetup.Set(feedback, "trail", trail);
                slider.value = 1; feedback.Advance(1, 0);
                slider.value = .2f; feedback.Advance(.1f, 0);
                Check(trail.anchorMax.x == 1 && slider.value == .2f, "Damage trail must hold without changing authoritative values.");
                feedback.Advance(2, 0);
                Check(Mathf.Approximately(trail.anchorMax.x, .2f), "Trail must catch up.");
                slider.value = .8f; feedback.Advance(0, 0);
                Check(Mathf.Approximately(trail.anchorMax.x, .8f), "Healing must display immediately.");
            }
            finally { UnityEngine.Object.DestroyImmediate(obj); }
        }

        private static void CheckLayout()
        {
            var root = PrefabUtility.LoadPrefabContents(ExpeditionSetup.SystemsPath);
            try
            {
                var canvas = root.GetComponentInChildren<Canvas>(true);
                canvas.renderMode = RenderMode.WorldSpace;
                var rect = (RectTransform)canvas.transform;
                foreach (var resolution in new[] { new Vector2(1920, 1080), new Vector2(1024, 768), new Vector2(2560, 1080) })
                {
                    float scale = Mathf.Min(resolution.x / 1920, resolution.y / 1080);
                    rect.sizeDelta = resolution / scale;
                    Canvas.ForceUpdateCanvases();
                    foreach (string name in new[] { "ExpeditionMenu", "HunterCard", "BossCard", "ControlsBand", "CooperativePanel" })
                    {
                        var panel = (RectTransform)rect.Find(name);
                        var corners = new Vector3[4]; panel.GetWorldCorners(corners);
                        foreach (var corner in corners)
                            Check(rect.rect.Contains(rect.InverseTransformPoint(corner)), name + " exceeds the canvas at " + resolution);
                    }
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}

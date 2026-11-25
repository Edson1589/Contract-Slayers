using System;
using System.Linq;
using System.Reflection;
using ContractSlayers;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ContractSlayers.Editor
{
    public static class UiFeedbackChecks
    {
        [MenuItem("Contract Slayers/UI/Validate Audiovisual Feedback (Edit Mode)")]
        public static void Run()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit-mode checks only.");
            var motionPreference = typeof(UiFeedback).GetField("reducedMotion", BindingFlags.Static | BindingFlags.NonPublic);
            var original = motionPreference.GetValue(null);
            try
            {
                motionPreference.SetValue(null, false);
                CheckAssets();
                CheckFeedback();
                CheckControls();
                CheckBurst();
                CheckSurfaceEffects(motionPreference);
                UiThemeChecks.Run();
            }
            finally { motionPreference.SetValue(null, original); }
            Debug.Log("UI feedback edit-mode checks passed: local audio bindings and throttling, receipt deduplication, focus and press, screen VFX lifetime, bounded geometry and reduced motion.");
        }

        private static void CheckAssets()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(ExpeditionSetup.SystemsPath);
            var feedback = root.GetComponentInChildren<UiFeedback>(true);
            var fields = new SerializedObject(feedback);
            var clips = fields.FindProperty("clips");
            Check(clips.arraySize == (int)UiSound.Count, "Every UI cue needs a licensed clip.");
            var distinct = new System.Collections.Generic.HashSet<AudioClip>();
            for (int i = 0; i < clips.arraySize; i++)
            {
                var clip = clips.GetArrayElementAtIndex(i).objectReferenceValue as AudioClip;
                Check(clip != null && clip.length > 0 && clip.length < 5, "Missing or excessively long UI sound.");
                if (!distinct.Add(clip)) continue;
                var data = new float[clip.samples * clip.channels];
                Check(clip.GetData(data, 0) && data.All(x => !float.IsNaN(x) && !float.IsInfinity(x)) &&
                    data.Any(x => Mathf.Abs(x) > .001f), "UI audio must decode to a non-silent finite signal: " + clip.name);
            }
            var voices = fields.FindProperty("voices");
            Check(voices.arraySize == 3, "Limit UI playback to three reusable voices.");
            for (int i = 0; i < voices.arraySize; i++)
            {
                var source = (AudioSource)voices.GetArrayElementAtIndex(i).objectReferenceValue;
                Check(source != null && source.spatialBlend == 0 && !source.playOnAwake && !source.loop && source.priority >= 128,
                    "UI sounds must remain local 2D one-shots below default combat voice priority.");
            }
            var notification = (CanvasGroup)fields.FindProperty("notification").objectReferenceValue;
            Check(notification != null && !notification.interactable && !notification.blocksRaycasts, "Notifications must never capture input.");
            foreach (var control in root.GetComponentsInChildren<UnityEngine.UI.Selectable>(true))
                Check(control.GetComponent<UiControlFeedback>() != null, "Missing feedback on " + control.name);
            foreach (var graphic in root.GetComponentsInChildren<UiBurstGraphic>(true)) Check(!graphic.raycastTarget, "Particles must never capture input.");
            var hud = root.GetComponentInChildren<ExpeditionHud>(true);
            var volume = (UnityEngine.UI.Slider)new SerializedObject(hud).FindProperty("interfaceVolume").objectReferenceValue;
            Check(volume != null && volume.minValue == 0 && volume.maxValue == 1 && volume.interactable, "UI volume needs its own 0-to-1 option.");
            Check(new ExpeditionOptions().InterfaceVolume == .75f, "Retain the quiet default UI mix.");
        }

        private static void CheckFeedback()
        {
            var obj = new GameObject("UiFeedbackCheck", typeof(RectTransform), typeof(UiFeedback));
            try
            {
                var feedback = obj.GetComponent<UiFeedback>();
                Check(feedback.AcceptSound(UiSound.Hover, 0) && !feedback.AcceptSound(UiSound.Hover, .03f) &&
                    feedback.AcceptSound(UiSound.Hover, .08f), "Rapid hover must be throttled.");
                Check(feedback.AcceptSound(UiSound.Damage, .1f) && !feedback.AcceptSound(UiSound.Damage, .3f) &&
                    feedback.AcceptSound(UiSound.Damage, .8f) && feedback.AcceptSound(UiSound.Error, .3f), "HUD noise must be bounded without blocking error cues.");
                var first = new RewardReceipt { RewardId = "ui-check-a", Coins = 100, Experience = 100 };
                Check(feedback.ShowReward(first) && !feedback.ShowReward(new RewardReceipt { RewardId = first.RewardId }) &&
                    feedback.ShowReward(new RewardReceipt { RewardId = "ui-check-b" }) && first.Coins == 100,
                    "A receipt must notify once without changing its payment data.");
                var note = new GameObject("Note", typeof(RectTransform), typeof(CanvasGroup)); note.transform.SetParent(obj.transform);
                var label = new GameObject("Label", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI)); label.transform.SetParent(note.transform);
                var accent = new GameObject("Accent", typeof(RectTransform), typeof(UnityEngine.UI.Image)); accent.transform.SetParent(note.transform);
                var sparks = new GameObject("Sparks", typeof(RectTransform), typeof(UiBurstGraphic)); sparks.transform.SetParent(note.transform);
                TrialSetup.Set(feedback, "notification", note.GetComponent<CanvasGroup>());
                TrialSetup.Set(feedback, "notificationText", label.GetComponent<TMPro.TMP_Text>());
                TrialSetup.Set(feedback, "notificationAccent", accent.GetComponent<UnityEngine.UI.Image>());
                TrialSetup.Set(feedback, "notificationBurst", sparks.GetComponent<UiBurstGraphic>());
                feedback.Notify(UiSound.Error, "Fixture"); feedback.Advance(.2f);
                Check(note.activeSelf && note.GetComponent<CanvasGroup>().alpha == 1, "A notification must finish appearing.");
                feedback.Notify(UiSound.Notice, "Replacement"); feedback.Advance(.2f);
                Check(note.activeSelf && label.GetComponent<TMPro.TMP_Text>().text == "Replacement", "A newer notification must replace its predecessor.");
                feedback.Advance(3);
                Check(!note.activeSelf, "A notification must return to its inactive state.");
                feedback.Notify(UiSound.Error, "Interrupted"); feedback.enabled = false;
                typeof(UiFeedback).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(feedback, null);
                Check(!note.activeSelf && note.GetComponent<CanvasGroup>().alpha == 0, "Disabling feedback must cancel its owned notification.");
            }
            finally { UiArtDirectionChecks.ReleasePreview(obj); UnityEngine.Object.DestroyImmediate(obj); }
        }

        private static void CheckControls()
        {
            var obj = new GameObject("ControlFeedbackCheck", typeof(RectTransform), typeof(UnityEngine.UI.Button), typeof(UiControlFeedback));
            try
            {
                var button = obj.GetComponent<UnityEngine.UI.Button>();
                var feedback = obj.GetComponent<UiControlFeedback>();
                int clicks = 0;
                button.onClick.AddListener(() => { clicks++; button.interactable = false; });
                var pointer = new PointerEventData(null) { button = PointerEventData.InputButton.Left };
                feedback.OnPointerDown(pointer); feedback.Advance(.05f);
                Check(obj.transform.localScale.x < 1 && clicks == 0, "Press feedback must not invoke the action.");
                feedback.OnPointerUp(pointer); feedback.Advance(1);
                Check(obj.transform.localScale == Vector3.one, "Release must restore the scale.");
                button.onClick.Invoke(); feedback.OnSubmit(new BaseEventData(null));
                Check(clicks == 1 && !button.interactable, "Submit feedback must not replay an action that just spent resources.");
                feedback.OnPointerDown(pointer);
                Check(clicks == 1, "Locked feedback must not activate a disabled action.");
            }
            finally { UiArtDirectionChecks.ReleasePreview(obj); UnityEngine.Object.DestroyImmediate(obj); }
        }

        private static void CheckBurst()
        {
            var obj = new GameObject("BurstCheck", typeof(RectTransform), typeof(UiBurstGraphic));
            try
            {
                var burst = obj.GetComponent<UiBurstGraphic>(); burst.Emit(UiFeedback.Gold); burst.Advance(.1f);
                Check(burst.TryGetComponent<CanvasRenderer>(out _), "Existing bursts must get a renderer on first use.");
                using (var mesh = new UnityEngine.UI.VertexHelper())
                {
                    typeof(UiBurstGraphic).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Invoke(burst, new object[] { mesh });
                    Check(mesh.currentVertCount > 0 && mesh.currentVertCount <= 32, "A burst must use a small bounded mesh.");
                }
                burst.Advance(1);
                Check(!burst.enabled && burst.Progress == 1, "Particles must stop updating after their short lifetime.");
            }
            finally { UnityEngine.Object.DestroyImmediate(obj); }
        }

        private static void CheckSurfaceEffects(FieldInfo motionPreference)
        {
            var obj = new GameObject("SurfaceEffectCheck", typeof(RectTransform), typeof(Canvas), typeof(UiPanelMotion));
            try
            {
                var rect = (RectTransform)obj.transform;
                obj.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                rect.sizeDelta = new Vector2(800, 450);
                var motion = obj.GetComponent<UiPanelMotion>();
                motion.SetVisible(true, 1, UiSurfaceEffect.Style.Embers);
                var effect = obj.GetComponentInChildren<UiSurfaceEffect>();
                Check(effect != null && !effect.raycastTarget && effect.rectTransform.anchorMin == Vector2.zero &&
                    effect.rectTransform.anchorMax == Vector2.one, "Panel VFX must follow layout without capturing input.");
                float firstPosition = InspectMesh(effect, out int firstCount);
                Check(firstCount > 100 && firstCount <= 220, "Embers need one bounded mesh.");
                Canvas.ForceUpdateCanvases();
                Check(effect.TryGetComponent<CanvasRenderer>(out var renderer) && renderer.GetMesh()?.vertexCount == firstCount,
                    "The geometry must reach the active CanvasRenderer.");
                effect.Advance(.2f);
                motion.SetVisible(true, 1, UiSurfaceEffect.Style.Embers);
                float movingPosition = InspectMesh(effect, out int movingCount);
                Check(movingCount == firstCount && movingPosition != firstPosition &&
                    obj.GetComponentsInChildren<UiSurfaceEffect>().Length == 1, "A refresh must preserve the running atmosphere.");
                motion.SetVisible(true, 2, UiSurfaceEffect.Style.Runes);
                InspectMesh(effect, out int runeCount);
                Check(runeCount > 0 && runeCount != firstCount, "A new screen must select its own presentation on the shared layer.");
                motionPreference.SetValue(null, true);
                try
                {
                    effect.Advance(.05f);
                    InspectMesh(effect, out int reducedCount);
                    Check(reducedCount == 0, "Reduced motion must hide already-running ambient effects.");
                    effect.Play(UiSurfaceEffect.Style.Pulse, UiPalette.Gold);
                    float restingPosition = InspectMesh(effect, out int restingCount);
                    effect.Advance(.15f);
                    float fadedPosition = InspectMesh(effect, out int fadedCount);
                    Check(restingCount > 0 && restingCount == fadedCount && restingPosition == fadedPosition,
                        "Reduced motion must keep a stationary local accent.");
                }
                finally { motionPreference.SetValue(null, false); }
                effect.Advance(1);
                Check(!effect.enabled, "One-shot VFX must stop updating when the accent expires.");
            }
            finally { UiArtDirectionChecks.ReleasePreview(obj); UnityEngine.Object.DestroyImmediate(obj); }
        }

        private static float InspectMesh(UiSurfaceEffect effect, out int vertexCount)
        {
            using var mesh = new UnityEngine.UI.VertexHelper();
            typeof(UiSurfaceEffect).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                .Invoke(effect, new object[] { mesh });
            vertexCount = mesh.currentVertCount;
            if (vertexCount == 0) return 0;
            var vertex = new UnityEngine.UIVertex();
            mesh.PopulateUIVertex(ref vertex, vertexCount - 1);
            return vertex.position.y;
        }

        private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}

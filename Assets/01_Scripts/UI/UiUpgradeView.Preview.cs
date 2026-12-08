using UnityEngine;
using UnityEngine.UI;

namespace ContractSlayers
{
    public sealed partial class UiUpgradeView
    {
        [SerializeField] private GameObject[] previewModels, equipmentModels;
        [SerializeField] private Sprite brezalAmulet;
        private UiPreviewStage previewStage;

        private GameObject PortraitModel(int index) => previewModels != null && index >= 0 && index < previewModels.Length ? previewModels[index] : null;
        private GameObject EquipmentModel(int index) => equipmentModels != null && index >= 0 && index < equipmentModels.Length ? equipmentModels[index] : null;

        private void PreviewModel(Transform parent, string name, float x, float y, float width, float height, GameObject model,
            Sprite fallback, RoomMember gear = default, Color? tint = null, bool rotation = true, bool interactive = true,
            Quaternion? orientation = null, Color? lightAccent = null)
        {
            var artwork = Artwork(parent, name + "Portrait", x, y, width, height, fallback, fallback != null ? Color.white : Color.clear, true);
            artwork.gameObject.SetActive(fallback != null);
            var rect = Region(parent, name, x, y, width, height);
            if (!rect.TryGetComponent<UiPreviewImage>(out var image))
            {
                image = rect.gameObject.AddComponent<UiPreviewImage>();
                image.color = Color.clear;
                image.Angle = model == PortraitModel(0) ? 5 : -12;
            }
            rect.gameObject.SetActive(model != null);
            image.Fallback = artwork;
            image.raycastTarget = interactive;
            image.Interactive = interactive;
            image.Rotate = rotation;
            image.Orientation = orientation ?? Quaternion.identity;
            var color = tint ?? Color.white;
            if (image.Source != model || image.Tint != color || !image.Gear.Equals(gear) || image.LightAccent != lightAccent)
            {
                image.Source = model;
                image.Gear = gear;
                image.Tint = color;
                image.LightAccent = lightAccent;
                image.Changed = true;
            }
            if (model == null) return;
            previewStage ??= new UiPreviewStage(transform);
            previewStage.Track(image);
        }

        private void DrawPreviews() => previewStage?.Draw(Time.unscaledTime);
        private void ReleasePreviews()
        {
            previewStage?.Release();
            previewStage = null;
        }
    }
}

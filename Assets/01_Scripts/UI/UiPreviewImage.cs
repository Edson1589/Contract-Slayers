using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ContractSlayers
{
    public sealed class UiPreviewImage : RawImage, IInitializePotentialDragHandler, IDragHandler
    {
        public const string PreviewLayer = "GuildPreview";
        internal GameObject Source;
        internal Graphic Fallback;
        internal RoomMember Gear;
        internal Color Tint = Color.white;
        internal Color? LightAccent;
        internal Quaternion Orientation = Quaternion.identity;
        internal bool Rotate;
        internal float Angle;
        internal bool Changed;
        internal bool Interactive;

        public void OnInitializePotentialDrag(PointerEventData eventData) => eventData.useDragThreshold = false;

        public void OnDrag(PointerEventData eventData)
        {
            if (!Interactive) return;
            Angle = Mathf.Repeat(Angle - eventData.delta.x * .44f, 360);
            Changed = true;
        }
    }
}

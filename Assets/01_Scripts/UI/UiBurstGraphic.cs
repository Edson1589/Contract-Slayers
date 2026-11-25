using UnityEngine;

namespace ContractSlayers
{
    [DisallowMultipleComponent]
    public sealed class UiBurstGraphic : UnityEngine.UI.MaskableGraphic
    {
        private float age = 1;
        private UiSound cue;
        public float Progress => age;

        public void Emit(Color tint, UiSound sound = UiSound.Click)
        {
            // Existing serialized bursts may predate the renderer requirement.
            if (!TryGetComponent<CanvasRenderer>(out _)) gameObject.AddComponent<CanvasRenderer>();
            color = tint;
            cue = sound;
            raycastTarget = false;
            age = 0;
            enabled = !UiFeedback.ReducedMotion;
            SetVerticesDirty();
        }

        private void LateUpdate() { if (Application.isPlaying) Advance(Time.unscaledDeltaTime); }

        public void Advance(float seconds)
        {
            age = Mathf.Clamp01(age + Mathf.Max(0, seconds) / .45f);
            SetVerticesDirty();
            if (age >= 1) enabled = false;
        }

        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();
            if (age >= 1 || UiFeedback.ReducedMotion) return;
            var tint = color;
            tint.a *= (1 - age) * (1 - age) * .65f;
            bool glint = cue == UiSound.Reward || cue == UiSound.Purchase || cue == UiSound.Confirm;
            bool paper = cue == UiSound.Contract || cue == UiSound.Open;
            bool fracture = cue == UiSound.Locked || cue == UiSound.Error;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4;
                float spread = glint ? 49 : fracture ? 21 : 36;
                var point = new Vector2(Mathf.Cos(angle) * (10 + age * spread),
                    Mathf.Sin(angle) * (7 + age * 18) + (paper ? age * 12 : -age * age * 10));
                float size = Mathf.Lerp(glint ? 4 : 2.5f, .5f, age);
                float width = size * (paper ? 1.65f : glint ? .55f : 1);
                int start = mesh.currentVertCount;
                mesh.AddVert(point + Vector2.up * size, tint, Vector2.zero);
                mesh.AddVert(point + Vector2.right * width, tint, Vector2.zero);
                mesh.AddVert(point + Vector2.down * size, tint, Vector2.zero);
                mesh.AddVert(point + Vector2.left * width, tint, Vector2.zero);
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start, start + 2, start + 3);
            }
        }
    }
}

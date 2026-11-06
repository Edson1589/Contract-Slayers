using UnityEngine;

namespace ContractSlayers
{
    [DisallowMultipleComponent]
    public sealed class UiBurstGraphic : UnityEngine.UI.MaskableGraphic
    {
        private float age = 1;
        public float Progress => age;

        public void Emit(Color tint)
        {
            color = tint;
            raycastTarget = false;
            age = 0;
            enabled = true;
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
            if (age >= 1) return;
            var tint = color;
            tint.a *= (1 - age) * (1 - age) * .65f;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4;
                var point = new Vector2(Mathf.Cos(angle) * (12 + age * 42), Mathf.Sin(angle) * (8 + age * 23) - age * age * 12);
                float size = Mathf.Lerp(2.5f, .5f, age);
                int start = mesh.currentVertCount;
                mesh.AddVert(point + Vector2.up * size, tint, Vector2.zero);
                mesh.AddVert(point + Vector2.right * size, tint, Vector2.zero);
                mesh.AddVert(point + Vector2.down * size, tint, Vector2.zero);
                mesh.AddVert(point + Vector2.left * size, tint, Vector2.zero);
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start, start + 2, start + 3);
            }
        }
    }
}

using UnityEngine;
using UnityEngine.UI;

namespace ContractSlayers
{
    [DisallowMultipleComponent]
    public sealed class UiTechniqueIcon : BaseMeshEffect
    {
        private const int Segments = 40;

        public override void ModifyMesh(VertexHelper vertices)
        {
            if (!IsActive() || vertices.currentVertCount != 4) return;

            // The Image quad keeps Unity's pixel adjustment and sprite UVs, including atlas offsets.
            UIVertex bottomLeft = default, topRight = default;
            vertices.PopulateUIVertex(ref bottomLeft, 0);
            vertices.PopulateUIVertex(ref topRight, 2);
            Vector3 center = (bottomLeft.position + topRight.position) * .5f;
            Vector2 radius = (topRight.position - bottomLeft.position) * .5f;
            Vector2 uvCenter = (bottomLeft.uv0 + topRight.uv0) * .5f;
            Vector2 uvRadius = (topRight.uv0 - bottomLeft.uv0) * .5f;
            var color = bottomLeft.color;
            var edge = color;
            edge.a = 0;
            float inner = 1f - Mathf.Min(.09f, 1.2f / Mathf.Max(1f, Mathf.Min(radius.x, radius.y)));
            vertices.Clear();
            vertices.AddVert(center, color, uvCenter);
            for (int i = 0; i < Segments; i++)
            {
                float angle = i * (2f * Mathf.PI / Segments);
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 point = Vector2.Scale(direction, radius);
                Vector2 uv = Vector2.Scale(direction, uvRadius);
                vertices.AddVert(center + (Vector3)(point * inner), color, uvCenter + uv * inner);
                vertices.AddVert(center + (Vector3)point, edge, uvCenter + uv);
            }

            for (int i = 0; i < Segments; i++)
            {
                int innerIndex = 1 + i * 2;
                int nextInner = 1 + (i + 1) % Segments * 2;
                vertices.AddTriangle(0, nextInner, innerIndex);
                vertices.AddTriangle(innerIndex, nextInner, nextInner + 1);
                vertices.AddTriangle(innerIndex, nextInner + 1, innerIndex + 1);
            }
        }
    }
}

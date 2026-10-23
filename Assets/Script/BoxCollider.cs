using System.Collections.Generic;
using UnityEngine;

namespace KawaiiCollider
{
    // All collider that can be used
    public class BoxColldier : ColliderBase, IBoxCollider
    {
        [SerializeField] private Vector3 size = new(1f, 1f, 1f);

        public Vector3 HalfExtend => size / 2;

        protected override Shape BuildShape() => shape = new BoxShape(Vector3.zero, size);

        private void OnDrawGizmos()
        {
            EnsureShape();
            List<int> indices = new()
            {
                0, 1, 1, 3, 3, 2, 2, 0, // Bottom face
                4, 5, 5, 7, 7, 6, 6, 4, // Top face
                0, 4, 1, 5, 2, 6, 3, 7
            };

            for (int i = 0; i < indices.Count - 1; i++)
            {
                Gizmos.DrawLine(transform.TransformPoint(shape.Vertices[indices[i]]), transform.TransformPoint(shape.Vertices[indices[i + 1]]));
            }
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            size = Vector3.Max(Vector3.zero, size);
            MarkDirty();
        }
#endif
    }
}
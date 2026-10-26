using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

namespace KawaiiCollider
{
    // All collider that can be used
    public class BoxColldier : ColliderBase, IBoxCollider
    {
        [SerializeField] private Vector3 size = new(1f, 1f, 1f);

        public Vector3 HalfExtend => size / 2;

        public override Vector3 FindFurthestPoint(Vector3 direction)
        {
            EnsureShape();
            Vector3 maxPoint = Vector3.zero;
            float maxDistance = float.MinValue;

            Vector3 localDirection = transform.InverseTransformDirection(direction);

            foreach (Vector3 vertex in shape.Vertices)
            {
                float distance = Vector3.Dot(vertex, localDirection);
                if (distance > maxDistance)
                {
                    maxDistance = distance;
                    maxPoint = vertex;
                }
            }
            return maxPoint;
        }

        protected override Shape BuildShape()
        {
            if (shape == null)
            {
                if (TryGetComponent(out Shape s))
                {
                    shape = s;
                }
                else
                {
                    shape = transform.AddComponent<Shape>();
                }
            }
            return shape;
        }

        private void OnDrawGizmos()
        {
            if (!debug) return;
            EnsureShape();

            // Draw mesh
            Gizmos.color = Color.white;
            for (int i = 0; i < shape.mesh.triangles.Length; i += 3)
            {
                Vector3 pA = transform.TransformPoint(shape.Vertices[shape.mesh.triangles[i]]);
                Vector3 pB = transform.TransformPoint(shape.Vertices[shape.mesh.triangles[i + 1]]);
                Vector3 pC = transform.TransformPoint(shape.Vertices[shape.mesh.triangles[i + 2]]);

                Gizmos.DrawLine(pA, pB);
                Gizmos.DrawLine(pB, pC);
                Gizmos.DrawLine(pC, pA);
            }

            List<Vector3> boundBoxVertice = new();

            Vector3 min = WorldBounds.min;
            Vector3 max = WorldBounds.max;

            List<int> indices = new()
            {
                0, 1, 1, 3, 3, 2, 2, 0, // Bottom face
                4, 5, 5, 7, 7, 6, 6, 4, // Top face
                0, 4, 1, 5, 2, 6, 3, 7
            };

            boundBoxVertice.Add(new Vector3(min.x, min.y, min.z));
            boundBoxVertice.Add(new Vector3(min.x, min.y, max.z));
            boundBoxVertice.Add(new Vector3(min.x, max.y, min.z));
            boundBoxVertice.Add(new Vector3(min.x, max.y, max.z));
            boundBoxVertice.Add(new Vector3(max.x, min.y, min.z));
            boundBoxVertice.Add(new Vector3(max.x, min.y, max.z));
            boundBoxVertice.Add(new Vector3(max.x, max.y, min.z));
            boundBoxVertice.Add(new Vector3(max.x, max.y, max.z));

            Gizmos.color = Color.blue;
            for (int i = 0; i < indices.Count - 1; i++)
            {
                Gizmos.DrawLine(boundBoxVertice[indices[i]], boundBoxVertice[indices[i + 1]]);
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
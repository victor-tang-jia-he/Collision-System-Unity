using System.Collections.Generic;
using UnityEngine;

namespace KawaiiCollider
{
    // Default Shape
    public abstract class Shape
    {
        public readonly List<Vector3> Vertices = new();

        public BoundingBox LocalBounds
        {
            get
            {
                if (Vertices.Count == 0)
                    return new BoundingBox(Vector3.zero, Vector3.zero);

                BoundingBox b = new(Vertices[0], Vector3.zero);

                for (int i = 1; i < Vertices.Count; i++)
                    b.Encapsulate(Vertices[i]);
                return b;
            }
        }
    }

    public class BoxShape : Shape
    {
        public BoxShape(Vector3 center, Vector3 size)
        {
            Vector3 halfSize = size * 0.5f;

            Vertices.Add(center + new Vector3(-halfSize.x, -halfSize.y, -halfSize.z));
            Vertices.Add(center + new Vector3(-halfSize.x, -halfSize.y, halfSize.z));
            Vertices.Add(center + new Vector3(-halfSize.x, halfSize.y, -halfSize.z));
            Vertices.Add(center + new Vector3(-halfSize.x, halfSize.y, halfSize.z));
            Vertices.Add(center + new Vector3(halfSize.x, -halfSize.y, -halfSize.z));
            Vertices.Add(center + new Vector3(halfSize.x, -halfSize.y, halfSize.z));
            Vertices.Add(center + new Vector3(halfSize.x, halfSize.y, -halfSize.z));
            Vertices.Add(center + new Vector3(halfSize.x, halfSize.y, halfSize.z));
        }
    }
}
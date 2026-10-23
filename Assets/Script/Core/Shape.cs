using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

namespace KawaiiCollider
{
    public class BoundingBox
    {
        public Vector3 min
        {
            get
            {
                return new Vector3(m_Center.x - m_Extents.x, m_Center.y - m_Extents.y, m_Center.z - m_Extents.z);
            }
            set
            {
                SetMinMax(value, max);
            }
        }
        public Vector3 max
        {
            get
            {
                return new Vector3(m_Center.x + m_Extents.x, m_Center.y + m_Extents.y, m_Center.z + m_Extents.z);
            }
            set
            {
                SetMinMax(min, value);
            }
        }

        private Vector3 m_Center;
        private Vector3 m_Extents;

        public Vector3 Center => m_Center;
        public Vector3 Extents => m_Extents;

        public BoundingBox(Vector3 center, Vector3 extents)
        {
            m_Center = center;
            m_Extents = extents;
        }

        public void Encapsulate(Vector3 point)
        {
            SetMinMax(Vector3.Min(min, point), Vector3.Max(max, point));
        }

        public bool Intersect(BoundingBox _other)
        {
            // TODO : AABB Intersect
            return true;
        }

        public void SetMinMax(Vector3 min, Vector3 max)
        {
            m_Extents.x = (max.x - min.x) * 0.5f;
            m_Extents.y = (max.y - min.y) * 0.5f;
            m_Extents.z = (max.z - min.z) * 0.5f;
            m_Center.x = min.x + m_Extents.x;
            m_Center.y = min.y + m_Extents.y;
            m_Center.z = min.z + m_Extents.z;
        }
    }

    #region Shape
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
    #endregion
}
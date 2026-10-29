using UnityEngine;

namespace KawaiiCollider
{
    public struct BoundingBox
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
            Vector3 oMin = _other.min;
            Vector3 oMax = _other.max;
            return min.x <= oMax.x && max.x >= oMin.x
                && min.y <= oMax.y && max.y >= oMin.y
                && min.z <= oMax.z && max.z >= oMin.z;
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
}
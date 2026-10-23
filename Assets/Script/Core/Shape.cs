using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEditor.Searcher.SearcherWindow.Alignment;

namespace KawaiiCollider
{
    internal class AABBBounce
    {
        public float minX;
        public float minY;
        public float minZ;

        public float maxX;
        public float maxY;
        public float maxZ;

        public void UpdateMinMax(List<Vector3> vertices)
        {
            if (vertices == null || vertices.Count == 0)
                return;

            minX = maxX = vertices[0].x;
            minY = maxY = vertices[0].y;
            minZ = maxZ = vertices[0].z;

            foreach (Vector3 v in vertices)
            {
                if (v.x < minX) minX = v.x;
                if (v.y < minX) minY = v.y;
                if (v.z < minX) minZ = v.z;

                if (v.x > maxX) maxX = v.x;
                if (v.y > maxX) maxY = v.y;
                if (v.z > maxX) maxZ = v.z;
            }
        }
    }

    #region Shape
    // Default Shape
    public class Shape
    {
        public List<Vector3> vertices;
        public List<Vector2> normals;
        public List<Color> colors;
    }
    #endregion

    // All collider should herite from this
    public abstract class Collider : MonoBehaviour
    {
        Shape shape;
        bool IsDirty = true;

        Transform mTransform;

        AABBBounce aabbBounce = new();

        public Vector3 max
        {
            get
            {
                if (IsDirty)
                {
                    aabbBounce.UpdateMinMax(shape.vertices);
                    IsDirty = false;
                }
                return new Vector3(aabbBounce.maxX, aabbBounce.maxY, aabbBounce.maxZ);
            }
        }
        public Vector3 min
        {
            get
            {
                if (IsDirty)
                {
                    aabbBounce.UpdateMinMax(shape.vertices);
                    IsDirty = false;
                }
                return new Vector3(aabbBounce.minX, aabbBounce.minY, aabbBounce.minZ);
            }
        }
    }

    // All collider that can be used
    public class BoxColldier : Collider
    {

        private void OnDrawGizmos()
        {
            // Only debug
        }
    }
    public class SphereColldier : Collider
    {
        private void OnDrawGizmos()
        {

        }
    }
}
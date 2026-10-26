using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

namespace KawaiiCollider
{
    // Default Shape
    [RequireComponent(typeof(MeshFilter))]
    public class Shape : MonoBehaviour
    {
        public Mesh mesh;
        public Vector3[] Vertices
        {
            get
            {
                if (mesh == null)
                    mesh = GetComponent<MeshFilter>().sharedMesh;

                return mesh.vertices;
            }
        }

        public BoundingBox LocalBounds
        {
            get
            {
                if (Vertices.Length == 0)
                    return new BoundingBox(Vector3.zero, Vector3.zero);

                BoundingBox b = new(Vertices[0], Vector3.zero);

                for (int i = 1; i < Vertices.Length; i++)
                    b.Encapsulate(Vertices[i]);
                return b;
            }
        }


        [SerializeField] private MeshFilter meshFilter;
        private void Reset()
        {
            meshFilter = GetComponent<MeshFilter>();
        }
    }
}
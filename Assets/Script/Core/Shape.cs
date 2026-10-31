using UnityEngine;

namespace KawaiiCollider
{
    // Default Shape
    [RequireComponent(typeof(MeshFilter))]
    public class Shape : MonoBehaviour
    {
        // Can be empty or used to set a personal mesh for collision
        public Mesh mesh;
        [SerializeField] private MeshFilter meshFilter;

        private Mesh cachedSource;
        private Vector3[] cachedVertices;
        private int[] cachedTriangles;
        private bool vertsDirty = true;
        private bool localBoundsDirty = true;
        private BoundingBox cachedLocalBounds;

        private Mesh Source
        {
            get
            {
                if (mesh != null) return mesh;
                if (meshFilter == null) meshFilter = GetComponent<MeshFilter>();
                return meshFilter != null ? meshFilter.sharedMesh : null;
            }
        }

        public Vector3[] Vertices
        {
            get
            {
                if (vertsDirty)
                {
                    cachedSource = Source;
                    if (cachedSource != null)
                    {
                        cachedVertices = cachedSource.vertices;
                    }
                    else
                    {
                        cachedVertices = System.Array.Empty<Vector3>();
                    }
                    cachedTriangles = null;
                    vertsDirty = false;
                    localBoundsDirty = true;
                }
                return cachedVertices;
            }
        }

        public int[] Triangles
        {
            get
            {
                _ = Vertices; // Keep cache updated
                if (cachedTriangles == null)
                {
                    if (cachedSource != null)
                    {
                        cachedTriangles = cachedSource.triangles;
                    }
                    else
                    {
                        cachedTriangles = System.Array.Empty<int>();
                    }

                }
                return cachedTriangles;
            }
        }

        public BoundingBox LocalBounds
        {
            get
            {
                if (localBoundsDirty)
                {
                    Vector3[] v = Vertices;
                    if (v.Length == 0)
                    {
                        cachedLocalBounds = new BoundingBox(Vector3.zero, Vector3.zero);
                    }
                    else
                    {
                        BoundingBox b = new(v[0], Vector3.zero);
                        for (int i = 1; i < v.Length; i++)
                            b.Encapsulate(v[i]);
                        cachedLocalBounds = b;
                    }
                    localBoundsDirty = false;
                }
                return cachedLocalBounds;
            }
        }

        public void Invalidate() { vertsDirty = true; }
        private void Reset() { meshFilter = GetComponent<MeshFilter>(); }
    }
}
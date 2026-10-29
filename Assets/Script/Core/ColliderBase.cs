using UnityEngine;

namespace KawaiiCollider
{
    //=========================================================================
    // ICollider - Base collider interface
    //=========================================================================
    // All collider should herite from this
    public abstract class ColliderBase : MonoBehaviour
    {
        protected Shape shape;
        bool shapeDirty = true;
        BoundingBox localBounds;
        BoundingBox worldBounds;

        // cache
        Matrix4x4 cachedMatrix;
        bool boundsDirty = true;

        public bool debug = false;

        // Cache
        PhysicsManager physicsManager;

        public BoundingBox LocalBounds { get { EnsureShape(); return localBounds; } }

        public BoundingBox WorldBounds
        {
            get
            {
                EnsureShape();
                Matrix4x4 m = transform.localToWorldMatrix;
                if (cachedMatrix != m || boundsDirty)
                {
                    cachedMatrix = m;
                    boundsDirty = false;
                    worldBounds = new(transform.TransformPoint(shape.Vertices[0]), Vector3.zero);
                    for (int i = 1; i < shape.Vertices.Length; i++)
                        worldBounds.Encapsulate(transform.TransformPoint(shape.Vertices[i]));
                }

                return worldBounds;
            }
        }
        public void InvalidateBounds() => boundsDirty = true;

        public Vector3 max => WorldBounds.max;
        public Vector3 min => WorldBounds.min;
        protected abstract Shape BuildShape();

        public void MarkDirty() => shapeDirty = true;

        protected void EnsureShape()
        {
            if (shapeDirty || shape == null)
            {
                shape = BuildShape();
                localBounds = shape.LocalBounds;
                shapeDirty = false;
            }
        }

        // Work with everything but can be optimized like for sphere Center + Radius * direction, is enough and faster.
        public abstract Vector3 FindFurthestPoint(Vector3 direction);

        #region Unity Methods
        private void Start()
        {
            if (physicsManager = PhysicsManager.Instance)
            {
                physicsManager.AddCollider(this);
            }
            else
            {
                Debug.LogError("Physics Manager is not set, the physical of this Collidier will not work", gameObject);
            }
        }
        private void OnDestroy()
        {
            if (physicsManager != null)
            {
                physicsManager.RemoveCollider(this);
            }
        }
        #endregion
    }
}
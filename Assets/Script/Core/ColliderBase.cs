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

        // Cache
        PhysicsManager physicsManager;

        public BoundingBox LocalBounds { get { EnsureShape(); return localBounds; } }

        public BoundingBox WorldBounds
        {
            get
            {
                EnsureShape();
                BoundingBox b = new(transform.TransformPoint(shape.Vertices[0]), Vector3.zero);

                for (int i = 1; i < shape.Vertices.Count; i++)
                    b.Encapsulate(transform.TransformPoint(shape.Vertices[i]));
                return b;
            }
        }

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

        #region Unity Methods
        private void OnEnable()
        {
            if (physicsManager = CoreSystem.Instance.GetService<PhysicsManager>())
            {
                physicsManager.AddCollider(this);
            }
            else
            {
                Debug.LogError("Physics Manager is not set, the physical of this Collidier will not work", gameObject);
            }
        }
        private void OnDisable()
        {
            if (physicsManager != null)
            {
                physicsManager.RemoveCollider(this);
            }
        }
        #endregion
    }
}
using UnityEngine;

namespace KawaiiCollider
{
    //=========================================================================
    // ICollider - Base collider interface
    //=========================================================================
    // All collider should herite from this
    public abstract class ColliderBase : MonoBehaviour
    {
        [Header("Friction")]
        public float StaticFriction = 0.6f;
        public float DynamicFriction = 0.4f;
        [Range(0, 1)] public float Restitution = 1f;

        [Header("Miscellaneous")]
        protected Shape shape;
        bool shapeDirty = true;
        BoundingBox localBounds;
        BoundingBox worldBounds;

        // cache
        Matrix4x4 cachedMatrix;
        bool boundsDirty = true;

        public bool debug = false;
        KawaiiRigidbody krigidbody = null;

        public KawaiiRigidbody Rigidbody => krigidbody;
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

                    BoundingBox local = shape.LocalBounds;
                    Vector3 lo = local.min;
                    Vector3 hi = local.max;

                    worldBounds = new(transform.TransformPoint(lo), Vector3.zero);
                    worldBounds.Encapsulate(transform.TransformPoint(new Vector3(lo.x, lo.y, hi.z)));
                    worldBounds.Encapsulate(transform.TransformPoint(new Vector3(lo.x, hi.y, lo.z)));
                    worldBounds.Encapsulate(transform.TransformPoint(new Vector3(lo.x, hi.y, hi.z)));
                    worldBounds.Encapsulate(transform.TransformPoint(new Vector3(hi.x, lo.y, lo.z)));
                    worldBounds.Encapsulate(transform.TransformPoint(new Vector3(hi.x, lo.y, hi.z)));
                    worldBounds.Encapsulate(transform.TransformPoint(new Vector3(hi.x, hi.y, lo.z)));
                    worldBounds.Encapsulate(transform.TransformPoint(hi));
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
        private void Awake()
        {
            physicsManager = PhysicsManager.Instance;
            krigidbody = GetComponent<KawaiiRigidbody>();
        }

        private void OnEnable()
        {
            if (krigidbody)
            {
                krigidbody.AddCollider(this);
            }
            if (physicsManager)
            {
                physicsManager.AddCollider(this);
            }
        }
        private void OnDisable()
        {
            if (krigidbody)
            {
                krigidbody.RemoveCollider(this);
            }
            if (physicsManager != null)
            {
                physicsManager.RemoveCollider(this);
            }
        }
        #endregion
    }
}
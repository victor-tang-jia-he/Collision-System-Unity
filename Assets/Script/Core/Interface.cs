using System.Collections.Generic;
using UnityEngine;

namespace KawaiiCollider
{
    #region ColliderInterface
    public interface ISphereCollider
    {
        public float Radius { get; }
    };

    public interface IBoxCollider
    {
        public Vector3 HalfExtend { get; }
    };

    public interface ICapsuleCollider
    {
        public float Radius{ get; }
        public float Height { get; }
    };


    //=========================================================================
    // ICollider - Base collider interface
    //=========================================================================
    // All collider should herite from this
    public abstract class ColliderBase : MonoBehaviour
    {
        protected Shape shape;
        bool shapeDirty = true;
        BoundingBox localBounds;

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
    }
    #endregion

}
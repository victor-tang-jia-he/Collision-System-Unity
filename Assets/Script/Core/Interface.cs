using System.Collections.Generic;
using UnityEngine;

namespace KawaiiCollider
{
    #region ColliderInterface
    public interface ISphereCollider
    {
        public void SetRadius(float _radius);
        public float GetRadius();
    };

    public interface IBoxCollider
    {
        public void SetHalfExtents(Vector3 _halfExtents);
        public Vector3 GetHalfExtents();
    };

    public interface ICapsuleCollider
    {
        public void SetRadius(float _radius);
        public void SetHeight(float _height);
        public float GetRadius();
        public float GetHeight();
    };

    public class RigidBody
    {
        public float Mass = 1f;
        public Vector3 Velocity { get; private set; }
        protected bool m_bIsDirty = true;

        List<ICollider> colliders;

        // Collider function
        public void AddCollider(ICollider _newCollider)
        {
            colliders.Add(_newCollider);
        }
        public void RemoveCollider(ICollider _collider)
        {
            colliders.Remove(_collider);
        }
    };


    //=========================================================================
    // ICollider - Base collider interface
    //=========================================================================
    public abstract class ICollider
    {
        public Vector3 Scale
        {
            get
            {
                return Scale;
            }
            set
            {
                Scale = value;
                BIsDirty = true;
            }
        }
        public Vector3 Offset
        {
            get
            {
                return Offset;
            }
            set
            {
                Offset = value;
                BIsDirty = true;
            }
        }
        public Quaternion Rotation
        {
            get
            {
                return Rotation;
            }
            set
            {
                Rotation = value;
                BIsDirty = true;
            }
        }

        AABBBounce bounce;

        public RigidBody RigidBody;

        bool BIsDirty = true;

        public abstract void SetOffset(Vector3 _offset, Quaternion _rotation);
    };

    #endregion

}
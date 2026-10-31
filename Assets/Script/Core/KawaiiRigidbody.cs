using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace KawaiiCollider
{
    public class KawaiiRigidbody : MonoBehaviour
    {
        [Header("Parameter")]
        public bool isKinematic = false;
        public bool UseGravity = true;

        public float Mass = 1f;

        public Vector3 Velocity;
        public Vector3 Forces;
        public Vector3 Torques;
        public Vector3 AngularVelocity;

        public float roll => AngularVelocity.x;
        public float pitch => AngularVelocity.y;
        public float yaw => AngularVelocity.z;

        public Vector3 inertiaTensor
        {
            get
            {
                Vector3 inertia = Vector3.zero;
                if (attachedCollider.Count >= 1)
                {
                    ColliderBase collider = attachedCollider[0];

                    float w = collider.LocalBounds.Extents.x * 2;
                    float h = collider.LocalBounds.Extents.y * 2;
                    float d = collider.LocalBounds.Extents.z * 2;

                    inertia.x = Mass / 12f * (h * h + d * d);
                    inertia.y = Mass / 12f * (w * w + d * d);
                    inertia.z = Mass / 12f * (w * w + h * h);

                }
                return inertia;
            }
        }

        public float3x3 LocalTensor
        {
            get
            {
                Vector3 inertia = inertiaTensor;
                return new(inertia.x, 0, 0, 0, inertia.y, 0, 0, 0, inertia.z);
            }
        }
        public float3x3 InvLocalTensor
        {
            get
            {
                Vector3 i = inertiaTensor;
                return new float3x3(
                    i.x > 0 ? 1f / i.x : 0, 0, 0,
                    0, i.y > 0 ? 1f / i.y : 0, 0,
                    0, 0, i.z > 0 ? 1f / i.z : 0);
            }
        }

        public float3x3 InvTensorWorld
        {
            get
            {
                float3x3 R = new(transform.rotation);
                return math.mul(math.mul(R, InvLocalTensor), math.transpose(R));
            }
        }


        public float InvMass => Mass > 0 ? 1f / Mass : 0f;

        private readonly List<ColliderBase> attachedCollider = new();

        // Cache
        PhysicsManager physicsManager = null;
        private void Awake()
        {
            physicsManager = PhysicsManager.Instance;
        }

        private void OnEnable()
        {
            if (physicsManager != null)
            {
                physicsManager.RegisterRigidbody(this);
            }

        }
        private void OnDisable()
        {
            if (physicsManager != null)
            {
                physicsManager.RemoveRigidbody(this);
            }
        }

        public void UpdateTransform(float dt)
        {
            if (isKinematic)
                return;

            if (UseGravity)
                CollisionSolver.ApplyForce(this, transform.position, physicsManager.Gravity * Mass);

            Velocity += dt * InvMass * Forces;

            float3x3 invTensorWorld = InvTensorWorld;
            AngularVelocity += (Vector3)math.mul(invTensorWorld, Torques) * dt;

            transform.position += Velocity * dt;

            float angle = AngularVelocity.magnitude * dt;

            if (angle > 0f)
            {
                Quaternion deltaRotation = Quaternion.AngleAxis(
                    angle * Mathf.Rad2Deg,
                    AngularVelocity.normalized
                );

                transform.rotation = deltaRotation * transform.rotation;
            }

            Forces = Vector3.zero;
            Torques = Vector3.zero;
        }

        public void AddCollider(ColliderBase collider)
        {
            attachedCollider.Add(collider);
        }

        public void RemoveCollider(ColliderBase collider)
        {
            attachedCollider.Remove(collider);
        }

        public Vector3 GetVelocityAtPoint(Vector3 point)
        {
            return Velocity + Vector3.Cross(AngularVelocity , (point - transform.position));
        }
        private void OnDrawGizmos()
        {
            Gizmos.DrawSphere(transform.position, 0.2f);
            Gizmos.DrawLine(transform.position, transform.position + Velocity);

            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(transform.position, transform.position + Forces);
        }
    }
}

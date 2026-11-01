using Unity.Mathematics;
using UnityEngine;

namespace KawaiiCollider
{
    public class CollisionSolver : MonoBehaviour
    {
        [SerializeField] float slop = 0.01f;
        [SerializeField] float percent = 0.8f;
        [SerializeField] bool enableFriction = true;

        [Header("Debug")]
        public bool EnableDebug = false;

        public void OnCollision(CollisionPoints collisionsInfo)
        {
            // retrieve all information from the collisionsInfo
            KawaiiRigidbody A = collisionsInfo.A.Rigidbody;
            KawaiiRigidbody B = collisionsInfo.B.Rigidbody;
            Vector3 normal = -collisionsInfo.Normal; // Should inverse Normal or A/B as maths is ordered BA and not AB
            float penetration = collisionsInfo.PenetrationDepth;
            Vector3 point = collisionsInfo.Point;

            // Bool if kinematic or not, if hitting a static or dynamics body
            bool dynA = collisionsInfo.A && !A.isKinematic;
            bool dynB = collisionsInfo.B && !B.isKinematic;

            float invMassA = dynA ? A.InvMass : 0f;
            float invMassB = dynB ? B.InvMass : 0f;
            float sumInvMass = invMassA + invMassB;
            // return if mass = 0, anyobject with 0 mass has not force
            if (sumInvMass <= 0f)
                return;

            // before correction
            Vector3 positionA = A ? A.transform.position : Vector3.zero;
            Vector3 positionB = B ? B.transform.position : Vector3.zero;

            // Correction of position
            float correction = Mathf.Max(penetration - slop, 0f) * percent / sumInvMass;

            if (dynA)
                A.transform.position += A.InvMass * correction * normal;
            if (dynB)
                B.transform.position -= B.InvMass * correction * normal;

            Vector3 angularVelocityA = dynA ? A.AngularVelocity : Vector3.zero;
            Vector3 angularVelocityB = dynB ? B.AngularVelocity : Vector3.zero;

            Vector3 velocityA = dynA ? A.Velocity : Vector3.zero;
            Vector3 velocityB = dynB ? B.Velocity : Vector3.zero;

            float3x3 invTensorWorldA = dynA ? A.InvTensorWorld : float3x3.zero;
            float3x3 invTensorWorldB = dynB ? B.InvTensorWorld : float3x3.zero;

            // Impulsion
            Vector3 rA = point - positionA;
            Vector3 rB = point - positionB;

            // Compute rotation momentum
            Vector3 vAi = velocityA + Vector3.Cross(angularVelocityA, rA);
            Vector3 vBi = velocityB + Vector3.Cross(angularVelocityB, rB);

            Vector3 momentumA = math.mul(invTensorWorldA, Vector3.Cross(rA, normal));
            Vector3 momentumB = math.mul(invTensorWorldB, Vector3.Cross(rB, normal));

            float weightRotA = Vector3.Dot(Vector3.Cross(momentumA, rA), normal);
            float weightRotB = Vector3.Dot(Vector3.Cross(momentumB, rB), normal);

            // Relative velocity, if it positive, both body is going away
            // so no need to going further. We can stop it
            float vRel = Vector3.Dot(vAi - vBi, normal);
            if (vRel >= 0)
                return;

            // If one of the body has 0 restitution, it mean it absorb everything
            float restitutionA = A ? collisionsInfo.A.Restitution : 0f;
            float restitutionB = B ? collisionsInfo.B.Restitution : 0f;

            float sumRestitution = restitutionA * restitutionB;

            // Compute the impulsion, 3 rule of newton Jn = Fa = - Fb
            float J = (-(1 + sumRestitution) * vRel) / (sumInvMass + weightRotA + weightRotB);

            // Apply linear velocity and angular velocity
            if (dynA)
            {
                A.Velocity += J * invMassA * normal;
                A.AngularVelocity += J * momentumA;
            }
            if (dynB)
            {
                B.Velocity -= J * invMassB * normal;
                B.AngularVelocity -= J * momentumB;
            }

            // ApplyFriction after, can be after, it doesn't matter
            if (enableFriction)
                ApplyFriction(collisionsInfo, J, rA, rB);
        }

        static public void ApplyForce(KawaiiRigidbody A, Vector3 localPoint, Vector3 force)
        {
            A.Forces += force;
            A.Torques += Vector3.Cross(localPoint - A.transform.position, force);

        }

        public void UpdateVelocity(KawaiiRigidbody A, float dt)
        {
            if (A.isKinematic || A.Mass == 0f) return;
            A.Velocity += A.InvMass * dt * A.Forces;

            float3x3 R = new((quaternion)A.transform.rotation);
            float3x3 invWorldTensor = math.mul(math.mul(R, math.inverse(A.LocalTensor)), math.transpose(R));

            A.AngularVelocity += (Vector3)math.mul(invWorldTensor, A.Torques) * dt;
        }

        public void ApplyFriction(CollisionPoints info, float colImpulse, Vector3 rA, Vector3 rB)
        {
            KawaiiRigidbody A = info.A.Rigidbody;
            KawaiiRigidbody B = info.B.Rigidbody;

            bool dynA = A && !A.isKinematic;
            bool dynB = B && !B.isKinematic;
            if (!dynA && !dynB) return;
            if (colImpulse <= 0f) return;

            // Should inverse Normal or A/B as maths is ordered BA and not AB
            Vector3 normal = -info.Normal;

            float invMassA = dynA ? A.InvMass : 0f;
            float invMassB = dynB ? B.InvMass : 0f;
            float3x3 invIA = dynA ? A.InvTensorWorld : float3x3.zero;
            float3x3 invIB = dynB ? B.InvTensorWorld : float3x3.zero;

            // Retrieve velocity at the point for each collider
            Vector3 vA = dynA ? A.GetVelocityAtPoint(info.Point) : Vector3.zero;
            Vector3 vB = dynB ? B.GetVelocityAtPoint(info.Point) : Vector3.zero;
            Vector3 vRel = vB - vA;

            // Same as previously,we compute only if both body goes closer
            Vector3 vt = vRel - Vector3.Dot(vRel, normal) * normal;
            if (vt.sqrMagnitude < 1e-8f) return;
            Vector3 tangent = vt.normalized;

            // Same as previously, we compute the impulsion but now with the tangent
            float weightRotA = Vector3.Dot(Vector3.Cross(ToVector3(math.mul(invIA, Vector3.Cross(rA, tangent))), rA), tangent);
            float weightRotB = Vector3.Dot(Vector3.Cross(ToVector3(math.mul(invIB, Vector3.Cross(rB, tangent))), rB), tangent);

            // If invLambda is too small, we cannot compute the impulse, so no friction.
            float invLambda = invMassA + invMassB + weightRotA + weightRotB;
            if (invLambda <= 1e-8f) return;

            float muS = Mathf.Sqrt(info.A.StaticFriction * info.B.StaticFriction);
            float muK = Mathf.Sqrt(info.A.DynamicFriction * info.B.DynamicFriction);

            float Jt = -Vector3.Dot(vRel, tangent) / invLambda;
            Vector3 frictionImpulse;

            // Check if we should apply static or dynamic friction
            if (Mathf.Abs(Jt) > Mathf.Abs(colImpulse) * muS)
                frictionImpulse = -muK * Mathf.Abs(colImpulse) * tangent;
            else
                frictionImpulse = Jt * tangent;

            // Apply the impulse to both body, friction is opposed of acceleration so A is negate and B positive
            if (dynA)
            {
                A.Velocity -= A.InvMass * frictionImpulse;
                A.AngularVelocity -= ToVector3(math.mul(invIA, Vector3.Cross(rA, frictionImpulse)));
            }
            if (dynB)
            {
                B.Velocity += B.InvMass * frictionImpulse;
                B.AngularVelocity += ToVector3(math.mul(invIB, Vector3.Cross(rB, frictionImpulse)));
            }
        }
        private Vector3 ToVector3(float3 float3)
        {
            return new Vector3(float3.x, float3.y, float3.z);
        }
    }
}
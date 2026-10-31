using Unity.Mathematics;
using UnityEngine;

namespace KawaiiCollider
{
    public class CollisionSolver : MonoBehaviour
    {
        [SerializeField] float slop = 0.01f; // hard written
        [SerializeField] float percent = 0.8f; // hard written
        [SerializeField] bool enableFriction = true;

        public void OnCollision(CollisionPoints collisionsInfo)
        {
            KawaiiRigidbody A = collisionsInfo.A.Rigidbody;
            KawaiiRigidbody B = collisionsInfo.B.Rigidbody;
            Vector3 normal = -collisionsInfo.Normal;
            float penetration = collisionsInfo.PenetrationDepth;
            Vector3 point = collisionsInfo.Point;


            bool dynA = collisionsInfo.A && !A.isKinematic;
            bool dynB = collisionsInfo.B && !B.isKinematic;

            float invMassA = dynA ? A.InvMass : 0f;
            float invMassB = dynB ? B.InvMass : 0f;
            float sumInvMass = invMassA + invMassB;
            if (sumInvMass <= 0f)
                return;

            // Correction of position
            float correction = Mathf.Max(penetration - slop, 0f) * percent / sumInvMass;

            if (dynA)
                A.transform.position += A.InvMass * correction * normal;
            if (dynB)
                B.transform.position -= B.InvMass * correction * normal;

            // before correction
            Vector3 positionA = A ? A.transform.position : Vector3.zero;
            Vector3 positionB = B ? B.transform.position : Vector3.zero;

            Vector3 angularVelocityA = dynA ? A.AngularVelocity : Vector3.zero;
            Vector3 angularVelocityB = dynB ? B.AngularVelocity : Vector3.zero;

            Vector3 velocityA = dynA ? A.Velocity : Vector3.zero;
            Vector3 velocityB = dynB ? B.Velocity : Vector3.zero;

            float3x3 invTensorWorldA = dynA ? A.InvTensorWorld : float3x3.zero;
            float3x3 invTensorWorldB = dynB ? B.InvTensorWorld : float3x3.zero;

            // Impulsion
            Vector3 rA = point - positionA;
            Vector3 rB = point - positionB;

            Vector3 vAi = velocityA + Vector3.Cross(angularVelocityA, rA);
            Vector3 vBi = velocityB + Vector3.Cross(angularVelocityB, rB);

            Vector3 momentumA = math.mul(invTensorWorldA, Vector3.Cross(rA, normal));
            Vector3 momentumB = math.mul(invTensorWorldB, Vector3.Cross(rB, normal));

            float weightRotA = Vector3.Dot(Vector3.Cross(momentumA, rA), normal);
            float weightRotB = Vector3.Dot(Vector3.Cross(momentumB, rB), normal);

            float vRel = Vector3.Dot(vAi - vBi, normal);
            if (vRel >= 0)
                return;

            float restitutionA = A ? collisionsInfo.A.Restitution : 0f;
            float restitutionB = B ? collisionsInfo.B.Restitution : 0f;

            float sumRestitution = restitutionA * restitutionB;

            float J = (-(1 + sumRestitution) * vRel) / (sumInvMass + weightRotA + weightRotB);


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

            Vector3 normal = -info.Normal;

            float invMassA = dynA ? A.InvMass : 0f;
            float invMassB = dynB ? B.InvMass : 0f;
            float3x3 invIA = dynA ? A.InvTensorWorld : float3x3.zero;
            float3x3 invIB = dynB ? B.InvTensorWorld : float3x3.zero;

            // Le sol kinematic ne participe pas : ni sa vitesse, ni son InvMass.
            Vector3 vA = dynA ? A.GetVelocityAtPoint(info.Point) : Vector3.zero;
            Vector3 vB = dynB ? B.GetVelocityAtPoint(info.Point) : Vector3.zero;
            Vector3 vRel = vB - vA;

            Vector3 vt = vRel - Vector3.Dot(vRel, normal) * normal;
            if (vt.sqrMagnitude < 1e-8f) return;
            Vector3 tangent = vt.normalized;

            // Masse effective LE LONG DE LA TANGENTE, en axes MONDE.
            float weightRotA = Vector3.Dot(
                Vector3.Cross(ToVector3(math.mul(invIA, Vector3.Cross(rA, tangent))), rA), tangent);
            float weightRotB = Vector3.Dot(
                Vector3.Cross(ToVector3(math.mul(invIB, Vector3.Cross(rB, tangent))), rB), tangent);

            float invLambda = invMassA + invMassB + weightRotA + weightRotB;
            if (invLambda <= 1e-8f) return;

            // Moyenne géométrique : un produit s'annule dès qu'un des deux vaut 0.
            float muS = Mathf.Sqrt(info.A.StaticFriction * info.B.StaticFriction);
            float muK = Mathf.Sqrt(info.A.DynamicFriction * info.B.DynamicFriction);

            float Jt = -Vector3.Dot(vRel, tangent) / invLambda;
            Vector3 frictionImpulse = Mathf.Abs(Jt) > Mathf.Abs(colImpulse) * muS
                ? -muK * Mathf.Abs(colImpulse) * tangent
                : Jt * tangent;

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
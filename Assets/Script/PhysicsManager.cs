using System;
using System.Collections.Generic;
using UnityEngine;

namespace KawaiiCollider
{
    public struct CollisionPoints
    {
        public ColliderBase A, B;
        public Vector3 Normal;
        public Vector3 Point;
        public float PenetrationDepth;
        public bool HasCollision;
    }
    public struct PotentialPairs : IEquatable<PotentialPairs>
    {
        public ColliderBase A, B;

        public PotentialPairs(ColliderBase a, ColliderBase b)
        {
            A = a;
            B = b;
        }

        public readonly bool Equals(PotentialPairs other)
        {
            return (A == other.A && B == other.B)
                || (A == other.B && B == other.A);
        }

        public override bool Equals(object obj)
        {
            return obj is PotentialPairs other && Equals(other);
        }

        public override readonly int GetHashCode()
        {
            int hashA = A != null ? A.GetHashCode() : 0;
            int hashB = B != null ? B.GetHashCode() : 0;

            return hashA ^ hashB;
        }
    }

    public struct SupportPoint
    {
        public Vector3 A, B, Point;
    }

    [RequireComponent(typeof(GJKAlgorithm))]
    [RequireComponent(typeof(SweepAndPruneAlgorithm))]
    [RequireComponent(typeof(EPAAlgorithm))]
    [RequireComponent(typeof(CollisionSolver))]
    public class PhysicsManager : MonoBehaviour
    {
        private readonly List<ColliderBase> colliders = new();
        private readonly List<KawaiiRigidbody> registeredRigidbody = new();
        private readonly List<CollisionPoints> collisionPoints = new();
        static PhysicsManager _instance;
        static bool _quitting;

        // All algorithm
        private GJKAlgorithm gJKAlgorithm;
        private SweepAndPruneAlgorithm sweepAndPruneAlgorithm;
        private EPAAlgorithm EPAalgorithm;
        private CollisionSolver collisionSolver;

        // Setting
        public Vector3 Gravity = new(0f, -9.81f, 0f);

        public static PhysicsManager Instance
        {
            get
            {
                if (_instance == null && !_quitting)
                    CreateInstance();
                return _instance;
            }
        }
        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            DontDestroyOnLoad(gameObject);

            gJKAlgorithm = GetComponent<GJKAlgorithm>();
            sweepAndPruneAlgorithm = GetComponent<SweepAndPruneAlgorithm>();
            EPAalgorithm = GetComponent<EPAAlgorithm>();
            collisionSolver = GetComponent<CollisionSolver>();
        }

        static void CreateInstance()
        {
            if (_instance != null)
                return;

            _instance = FindFirstObjectByType<PhysicsManager>();

            if (_instance == null)
            {
                GameObject go = new GameObject("[PhysicsManager]");
                _instance = go.AddComponent<PhysicsManager>();
                DontDestroyOnLoad(go);
            }
        }

        void PhysicsUpdate(float deltaTime)
        {
            // Clear cache
            collisionPoints.Clear(); // Clear all previous collision points

            //Retrive all collision pairs
            List<PotentialPairs> collisionPairs = sweepAndPruneAlgorithm.SweepAndPrune();

            // Check if there are real collision
            foreach (PotentialPairs pair in collisionPairs)
            {
                if (pair.A != null && pair.B)
                {
                    if (gJKAlgorithm.GJK(pair.A, pair.B, out Simplex simplex) && simplex.points.Count == 4)
                    {
                        // Retrive all collisionPoints if there are.
                        collisionPoints.Add(EPAalgorithm.EPA(simplex, pair.A, pair.B));
                    }
                }
            }
            CollisionRespond(deltaTime);

            foreach (KawaiiRigidbody rb in registeredRigidbody)
            {
                collisionSolver.UpdateVelocity(rb, deltaTime);
                rb.UpdateTransform(deltaTime);
            }
        }

        void CollisionRespond(float dt)
        {
            foreach (CollisionPoints cp in collisionPoints)
            {
                if (cp.A.Rigidbody == cp.B.Rigidbody) continue; // Skip collider that has the same rigidbody
                collisionSolver.OnCollision(cp);
            }
        }

        #region Collider methods
        public void RegisterRigidbody(KawaiiRigidbody rb)
        {
            registeredRigidbody.Add(rb);
        }
        public void RemoveRigidbody(KawaiiRigidbody rb)
        {
            registeredRigidbody.Remove(rb);
        }
        public void AddCollider(ColliderBase collider)
        {
            if (collider == null) return;
            colliders.Add(collider);
            sweepAndPruneAlgorithm.AddCollider(collider);
            Debug.Log($"collider has been added : {collider.name}");
        }
        public void RemoveCollider(ColliderBase collider)
        {
            if (collider == null) return;
            colliders.Remove(collider);
            sweepAndPruneAlgorithm.RemoveCollider(collider);
        }

        #endregion

        private void FixedUpdate()
        {
            PhysicsUpdate(Time.fixedDeltaTime);
        }

        void OnApplicationQuit() => _quitting = true;
        private void OnDrawGizmos()
        {
            Gizmos.color = Color.red;
            // Draw contact point
            foreach (CollisionPoints points in collisionPoints)
            {
                Vector3 n = points.Normal.normalized;

                Gizmos.color = Color.red;
                Gizmos.DrawSphere(points.Point, 0.2f);

                Gizmos.color = Color.green;
                Gizmos.DrawLine(points.Point, points.Point + n);
                Gizmos.DrawLine(points.Point, points.Point + n * points.PenetrationDepth);
            }
        }
    }
}
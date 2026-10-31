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
    [RequireComponent(typeof(SAPAlgorithm))]
    [RequireComponent(typeof(EPAAlgorithm))]
    [RequireComponent(typeof(CollisionSolver))]
    public class PhysicsManager : MonoBehaviour
    {
        private readonly List<ColliderBase> colliders = new();
        private readonly List<KawaiiRigidbody> registeredRigidbody = new();
        private readonly List<CollisionPoints> collisionPoints = new();
        static PhysicsManager _instance;
        static bool _quitting;
        private bool initialized = false;

        // All algorithm
        private GJKAlgorithm GJKAlgorithm;
        private SAPAlgorithm SAPAlgorithm;
        private EPAAlgorithm EPAAlgorithm;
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
        private void Initialize()
        {
            if (initialized) return; // already initialized
            initialized = true;

            GJKAlgorithm = GetComponent<GJKAlgorithm>();
            SAPAlgorithm = GetComponent<SAPAlgorithm>();
            EPAAlgorithm = GetComponent<EPAAlgorithm>();
            collisionSolver = GetComponent<CollisionSolver>();

        }

        static void CreateInstance()
        {
            if (_instance != null)
                return;

            PhysicsManager found = FindFirstObjectByType<PhysicsManager>();
            if (found != null)
            {
                found.Initialize();      // Scene could have not yet initialized it
                _instance = found;
                return;
            }

            if (_instance == null)
            {
                GameObject go = new("[PhysicsManager]");
                _instance = go.AddComponent<PhysicsManager>();
                DontDestroyOnLoad(go);
            }
        }

        void PhysicsUpdate(float deltaTime)
        {
            // Clear cache
            collisionPoints.Clear(); // Clear all previous collision points

            //Retrive all collision pairs
            List<PotentialPairs> collisionPairs = SAPAlgorithm.SweepAndPrune();

            // Check if there are real collision
            foreach (PotentialPairs pair in collisionPairs)
            {
                if (pair.A != null && pair.B)
                {
                    if (GJKAlgorithm.GJK(pair.A, pair.B, out Simplex simplex) && simplex.points.Count == 4)
                    {
                        // Retrive all collisionPoints if there are.
                        collisionPoints.Add(EPAAlgorithm.EPA(simplex, pair.A, pair.B));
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
            SAPAlgorithm.AddCollider(collider);
        }
        public void RemoveCollider(ColliderBase collider)
        {
            if (collider == null) return;
            colliders.Remove(collider);
            SAPAlgorithm.RemoveCollider(collider);
        }

        #endregion

        #region Unity Methods
        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            DontDestroyOnLoad(this);

            Initialize();
        }
        private void FixedUpdate()
        {
            PhysicsUpdate(Time.fixedDeltaTime);
        }

        void OnApplicationQuit() => _quitting = true;
        private void OnDrawGizmos()
        {
        }
        #endregion
    }
}
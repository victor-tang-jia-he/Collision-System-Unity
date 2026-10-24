using KawaiiCollider;
using System.Collections.Generic;
using UnityEngine;

namespace KawaiiCollider
{
    public struct CollisionPair
    {
        ColliderBase A, B;
        public Vector3 Point;
        public Vector3 Normal;
        public float Penetration;
    }
    public struct potentialPairs
    {
        public ColliderBase A, B;

        public potentialPairs(ColliderBase A, ColliderBase B)
        {
            this.A = A;
            this.B = B;
        }
    }
    public class PhysicsManager : Manager<PhysicsManager>
    {
        private readonly List<Rigidbody> rigidbodies = new();

        private readonly List<ColliderBase> colliders = new();

        void PhysicsUpdate(float deltaTime)
        {
            List<potentialPairs> collisionPairs = DetectCollisionCandidat();
            CollisionRespond(deltaTime);
        }

        // Broad Phase
        List<potentialPairs> DetectCollisionCandidat()
        {
            List<potentialPairs> potentialPairs = new List<potentialPairs>();

            // Broad Phase
            for (int i = 0; i < colliders.Count; i++)
            {
                for (int j = i + 1; j < colliders.Count; j++)
                {
                    if (colliders[i].WorldBounds.Intersect(colliders[j].WorldBounds))
                    {
                        potentialPairs.Add(new(colliders[i], colliders[j]));
                    }
                }
            }

            foreach (var pair in potentialPairs)
            {

                Debug.Log($"Potential Pair : {pair.A.name} with {pair.B.name}");
            }

            // Narrow Phase
            // TODO : GJK Collision detection method
            return potentialPairs;
        }

        void CollisionRespond(float dt)
        {
            // TODO : Collision Respond method
        }

        #region Collider methods
        public void AddCollider(ColliderBase collider)
        {
            colliders.Add(collider);
        }

        public void RemoveCollider(ColliderBase collider)
        {
            colliders.Remove(collider);
        }

        #endregion

        private void FixedUpdate()
        {
            PhysicsUpdate(Time.fixedDeltaTime);
        }

        private void OnDrawGizmos()
        {

        }
    }

}
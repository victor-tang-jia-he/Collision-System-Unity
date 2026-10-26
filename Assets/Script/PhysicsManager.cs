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
    [DefaultExecutionOrder(-1)]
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
                if (GJK(pair.A, pair.B))
                {
                    Debug.Log($"hit Pair : {pair.A.name} with {pair.B.name}");
                }
            }


            // Narrow Phase
            // TODO : GJK Collision detection method
            return potentialPairs;
        }
        #region GJK
        class Simplex
        {
            private List<Vector3> points = new(4);
            public int Size = 0;

            public Vector3 Points(int i) => points[i];

            public void Push_front(Vector3 point)
            {
                points.Insert(0, point);
                Size++;
                Size = Mathf.Min(Size, 4);
            }

            public Vector3 Begin() => Points(0);
            public Vector3 End() => Points(Size);

            public Simplex SetPoints(params Vector3[] newPoints)
            {
                points.Clear();
                Size = 0;

                foreach (Vector3 point in newPoints)
                {
                    if (Size >= 4)
                        break;

                    points.Add(point);
                    Size++;
                }
                return this;
            }
        }

        private bool GJK(ColliderBase colliderA, ColliderBase colliderB)
        {
            // Any direction can do this
            Vector3 support = Support(colliderA, colliderB, new Vector3(1f, 0f, 0f));

            Simplex points = new();
            points.Push_front(support);

            // New direction is towards the origin
            Vector3 direction = -support;

            int endWhile = 0;
            while (endWhile < 100)
            {
                support = Support(colliderA, colliderB, direction);

                // If even this most distant point has a zero or negative projection onto the search direction,
                // it means that the origin cannot be contained within the Minkowski support.
                if (Vector3.Dot(support, direction) <= 0)
                {
                    Debug.LogWarning($"no Collide");
                    return false; // No collision
                }

                // We register this new support point
                points.Push_front(support);

                if (NextSimplex(ref points, ref direction))
                {
                    Debug.LogWarning($"Collide");
                    return true;
                }
                endWhile++;
            }
            Debug.LogWarning($"something going wrong in the loop");
            return false;
        }

        bool NextSimplex(ref Simplex points, ref Vector3 direction)
        {
            switch (points.Size)
            {
                case 2: return Line(ref points, ref direction);
                case 3: return Triangle(ref points, ref direction);
                case 4: return Tetrahedron(ref points, ref direction);
            }

            // never should be here
            return false;
        }

        bool Line(ref Simplex points, ref Vector3 direction)
        {
            // Get 2 points for the segment
            Vector3 a = points.Points(0);
            Vector3 b = points.Points(1);

            // Get the ab direction
            Vector3 ab = b - a;

            // Get origin direction
            Vector3 ao = -a;

            // If same direction we try to get the normal  of the segment forwarded to the origin
            // On the next support point get, we can get the support point in this direction.
            if (SameDirection(ab, ao))
            {
                direction = Vector3.Cross(Vector3.Cross(ab, ao), ab);

                if (direction.sqrMagnitude < Mathf.Epsilon)
                {
                    return true;
                }
            }
            else
            {
                // If the direction is not the right, we swap the segment position to the next origin closest point in ours next support
                // point.
                points.SetPoints(a);
                direction = ao;

            }
            // By default it is false , because we can't determine if there are collision with only a segment.
            return false;
        }

        bool Triangle(ref Simplex points, ref Vector3 direction)
        {
            // We have now 3 points
            Vector3 a = points.Points(0);
            Vector3 b = points.Points(1);
            Vector3 c = points.Points(2);

            // get the origin direction from a point (it can be b, or c or any point of the triangle)
            Vector3 ab = b - a;
            Vector3 ac = c - a;
            Vector3 ao = -a;

            // We get the normal of the plane
            Vector3 abc = Vector3.Cross(ab, ac);

            // If same direction of the origin point from a.
            if (SameDirection(Vector3.Cross(abc, ac), ao))
            {
                // if same direction of AC then we keep AC and remove B
                if (SameDirection(ac, ao))
                {
                    points.SetPoints(a, c);
                    direction = Vector3.Cross(Vector3.Cross(ac, ao), ac);
                }
                else
                {
                    // if not same direction of AC then we keep AB and remove C because there only two 2 possible direction AC or AB.
                    points.SetPoints(a, b);
                    return Line(ref points, ref direction);
                }
            }

            else
            {
                // if not the same, then the normal should be negative -normal
                if (SameDirection(Vector3.Cross(ab, abc), ao))
                {
                    points.SetPoints(a, b);
                    // we update instanly the next search direction (optional : maybe?)
                    return Line(ref points, ref direction);
                }
                else
                {
                    // if both test failed, it mean the origin is inside the triangle , we goes to the next step : tetrahedron
                    if (SameDirection(abc, ao))
                    {
                        direction = abc;
                    }
                    else
                    {
                        points.SetPoints(a, c, b);
                        direction = -abc;
                    }
                }
            }

            return false;
        }

        bool Tetrahedron(ref Simplex points, ref Vector3 direction)
        {
            // Retrive all points (4 points)
            Vector3 a = points.Points(0);
            Vector3 b = points.Points(1);
            Vector3 c = points.Points(2);
            Vector3 d = points.Points(3);

            Vector3 ab = b - a;
            Vector3 ac = c - a;
            Vector3 ad = d - a;
            Vector3 ao = -a;

            Vector3 abc = Vector3.Cross(ab, ac);
            Vector3 acd = Vector3.Cross(ac, ad);
            Vector3 adb = Vector3.Cross(ad, ab);


            // Check if the origin is outside of on of the triangle, if so we return to the previous state
            if (SameDirection(abc, ao))
            {
                points.SetPoints(a, b, c);
                return Triangle(ref points, ref direction);
            }

            if (SameDirection(acd, ao))
            {
                points.SetPoints(a, c, d);
                return Triangle(ref points, ref direction);
            }

            if (SameDirection(adb, ao))
            {
                points.SetPoints(a, d, b);
                return Triangle(ref points, ref direction);
            }

            // All check valided , we confirm that the origins is inside the tetrahedron and so , it has collision.
            return true;
        }

        // Function helper
        bool SameDirection(Vector3 direction, Vector3 ao)
        {
            return Vector3.Dot(direction, ao) > 0;
        }

        Vector3 Support(ColliderBase colliderA, ColliderBase colliderB, Vector3 direction)
        {
            direction = Vector3.Normalize(direction);
            Vector3 localA = colliderA.FindFurthestPoint(direction);
            Vector3 localB = colliderB.FindFurthestPoint(-direction);

            return colliderA.transform.TransformPoint(localA) - colliderB.transform.TransformPoint(localB);
        }
        #endregion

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
    }

}
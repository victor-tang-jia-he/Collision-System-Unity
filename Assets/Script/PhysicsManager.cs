using System;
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

    [DefaultExecutionOrder(-1)]
    public class PhysicsManager : Manager<PhysicsManager>
    {
        private readonly List<ColliderBase> colliders = new();

        void PhysicsUpdate(float deltaTime)
        {
            List<PotentialPairs> collisionPairs = SweepAndPrune();

            foreach (PotentialPairs pair in collisionPairs)
            {
                if (pair.A != null && pair.B)
                {
                    if (GJK(pair.A,pair.B))
                    {
                        Debug.Log("Collision");
                    }
                }
            }
            CollisionRespond(deltaTime);
        }

        // Broad Phase
        #region Sweep and prune
        // Cache sweep and prune
        private List<SweepVariable> axisX = new();
        private List<SweepVariable> axisY = new();
        private List<SweepVariable> axisZ = new();

        internal enum Sweep
        {
            None,
            Begin,
            End
        }

        internal class SweepVariable : IEquatable<SweepVariable>
        {
            public ColliderBase Collider;
            public Vector3 Position;
            public Sweep Type;

            public SweepVariable(ColliderBase collider, Sweep type)
            {
                Type = type;

                switch (type)
                {
                    case Sweep.Begin:
                        Position = collider.WorldBounds.min;
                        break;
                    case Sweep.End:
                        Position = collider.WorldBounds.max;
                        break;
                    default:
                        Debug.LogWarning("Sweep and prune Type not set");
                        Position = Vector3.zero;
                        break;
                }
                Collider = collider;
            }

            public bool Equals(SweepVariable other)
            {
                if (other == null) return false;
                if (Collider == other.Collider) return true;
                return false;
            }

            public override bool Equals(object obj)
            {
                return Equals(obj as SweepVariable);
            }

            public override int GetHashCode()
            {
                return HashCode.Combine(Type, Collider.GetHashCode());
            }
        }

        internal List<PotentialPairs> SweepAndPrune()
        {
            // Clear cache
            axisX.Clear();
            axisY.Clear();
            axisZ.Clear();


            List<SweepVariable> sweepList = new();
            // Create all sweep variable
            foreach(var col in colliders)
            {
                sweepList.Add(new SweepVariable(col, Sweep.Begin));
                sweepList.Add(new SweepVariable(col, Sweep.End));
            }

            // Fill with a copy of the list
            axisX.AddRange(sweepList);
            axisY.AddRange(sweepList);
            axisZ.AddRange(sweepList);

            #region delegate compare
            int customCompareX(SweepVariable a, SweepVariable b)
            {
                if (a.Position.x < b.Position.x) return -1;
                if (a.Position.x == b.Position.x) return 0;
                if (a.Position.x > b.Position.x) return 1;
                return 0;
            }

            int customCompareY(SweepVariable a, SweepVariable b)
            {
                if (a.Position.y < b.Position.y) return -1;
                if (a.Position.y == b.Position.y) return 0;
                if (a.Position.y > b.Position.y) return 1;
                return 0;
            }

            int customCompareZ(SweepVariable a, SweepVariable b)
            {
                if (a.Position.z < b.Position.z) return -1;
                if (a.Position.z == b.Position.z) return 0;
                if (a.Position.z > b.Position.z) return 1;
                return 0;
            }
            #endregion

            // Sort range list with xyz
            axisX.Sort(customCompareX);
            axisY.Sort(customCompareY);
            axisZ.Sort(customCompareZ);

            List<PotentialPairs> sweepPairsX = new();
            List<PotentialPairs> sweepPairsY = new();
            List<PotentialPairs> sweepPairsZ = new();

            // TODO : if possible , avoid repetition
            // We ignore the last one because it will be the end of our current sweep
            for (int i = 0; i < axisX.Count - 1; i++)
            {
                // Skip all end
                if (axisX[i].Type == Sweep.End) continue;
                // Ignore all previous and itself
                for (int j = i + 1; j < axisX.Count; j++)
                {
                    // If we got the same collider it mean we hit the end point of this collider, so we break to the next collider begin
                    if (axisX[i].Collider == axisX[j].Collider) break;

                    // Ignore all ending , we are taking only the begin
                    if (axisX[j].Type != Sweep.End)
                    {
                        sweepPairsX.Add(new KawaiiCollider.PotentialPairs(axisX[i].Collider, axisX[j].Collider));
                    }
                }
            }

            // We do the same for the Y and Z
            for (int i = 0; i < axisY.Count - 1; i++)
            {
                // Skip all end
                if (axisY[i].Type == Sweep.End) continue;
                // Ignore all previous and itself
                for (int j = i + 1; j < axisY.Count; j++)
                {
                    // If we got the same collider it mean we hit the end point of this collider, so we break to the next collider begin
                    if (axisY[i].Collider == axisY[j].Collider) break;

                    // Ignore all ending , we are taking only the begin
                    if (axisY[j].Type != Sweep.End)
                    {
                        sweepPairsY.Add(new KawaiiCollider.PotentialPairs(axisY[i].Collider, axisY[j].Collider));
                    }
                }
            }
            for (int i = 0; i < axisZ.Count - 1; i++)
            {
                // Skip all end
                if (axisZ[i].Type == Sweep.End) continue;
                // Ignore all previous and itself
                for (int j = i + 1; j < axisZ.Count; j++)
                {
                    // If we got the same collider it mean we hit the end point of this collider, so we break to the next collider begin
                    if (axisZ[i].Collider == axisZ[j].Collider) break;

                    // Ignore all ending , we are taking only the begin
                    if (axisZ[j].Type != Sweep.End)
                    {
                        sweepPairsZ.Add(new KawaiiCollider.PotentialPairs(axisZ[i].Collider, axisZ[j].Collider));
                    }
                }
            }

            // Now we need to check which collider has collision
            HashSet<PotentialPairs> pairsX = new(sweepPairsX);
            HashSet<PotentialPairs> pairsY = new(sweepPairsY);
            HashSet<PotentialPairs> pairsZ = new(sweepPairsZ);

            pairsX.IntersectWith(pairsY);
            pairsX.IntersectWith(pairsZ);

            return new List<PotentialPairs>(pairsX);
        }


        #endregion

        // Narrow Phase
        #region GJK

        [Header("GJK Debug")]
        [SerializeField] private bool drawGJKDebug = true;
        [SerializeField] private float debugScale = 1f;
        [SerializeField] private float pointRadius = 0.06f;

        private Vector3 debugAnchor;
        private readonly List<Vector3> debugSupports = new();
        private readonly List<Vector3> debugSimplex = new();
        private Vector3 debugDirection;
        private bool debugHasResult;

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
            debugSupports.Clear();
            debugSimplex.Clear();
            debugHasResult = false;

            debugAnchor = (colliderA.transform.position
                         + colliderB.transform.position) * 0.5f;


            // Any direction can do this
            Vector3 support = Support(colliderA, colliderB, new Vector3(1f, 0f, 0f));

            Simplex points = new();
            points.Push_front(support);

            // New direction is towards the origin
            Vector3 direction = -support;

            debugSupports.Add(support);
            debugSimplex.Add(support);
            debugDirection = direction;

            int endWhile = 0;
            while (endWhile < 100)
            {
                support = Support(colliderA, colliderB, direction);
                debugSupports.Add(support);
                debugDirection = direction;
                // If even this most distant point has a zero or negative projection onto the search direction,
                // it means that the origin cannot be contained within the Minkowski support.
                if (Vector3.Dot(support, direction) <= 0)
                {
                    Debug.LogWarning($"no Collide");
                    return false; // No collision
                }

                // We register this new support point
                points.Push_front(support);

                bool collision = NextSimplex(ref points, ref direction);

                debugSimplex.Clear();

                for (int i = 0; i < points.Size; i++)
                    debugSimplex.Add(points.Points(i));

                debugDirection = direction;
                debugHasResult = collision;

                if (collision)
                    return true;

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
        private void OnDrawGizmos()
        {
            if (!drawGJKDebug)
                return;

            Vector3 anchor = debugAnchor;

            // Origine du simplex de Minkowski
            Gizmos.color = Color.white;
            Gizmos.DrawSphere(anchor, pointRadius * 1.5f);

            // Tous les points de support rencontrés
            Gizmos.color = Color.yellow;

            foreach (Vector3 point in debugSupports)
            {
                Gizmos.DrawSphere(
                    anchor + point * debugScale,
                    pointRadius
                );
            }

            // Simplex courant : segment, triangle ou tétraèdre
            Gizmos.color = Color.cyan;

            for (int i = 0; i < debugSimplex.Count; i++)
            {
                Vector3 a = anchor + debugSimplex[i] * debugScale;

                Gizmos.DrawSphere(a, pointRadius * 1.4f);

                for (int j = i + 1; j < debugSimplex.Count; j++)
                {
                    Vector3 b = anchor + debugSimplex[j] * debugScale;
                    Gizmos.DrawLine(a, b);
                }
            }

            // Direction de recherche courante
            if (debugDirection.sqrMagnitude > 1e-8f)
            {
                Gizmos.color = Color.magenta;

                Gizmos.DrawLine(
                    anchor,
                    anchor + debugDirection.normalized * debugScale
                );

                Gizmos.DrawSphere(
                    anchor + debugDirection.normalized * debugScale,
                    pointRadius
                );
            }
        }
    }
}
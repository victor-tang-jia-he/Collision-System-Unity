using System;
using System.Collections.Generic;
using Unity.VisualScripting;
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

    public class PhysicsManager : MonoBehaviour
    {
        private readonly List<ColliderBase> colliders = new();
        static PhysicsManager _instance;

        public static PhysicsManager Instance
        {
            get
            {
                if (_instance == null)
                    CreateInstance();
                return _instance;
            }
        }
        static void CreateInstance()
        {
            GameObject go = new GameObject("[PhysicsManager]");
            _instance = go.AddComponent<PhysicsManager>();
            DontDestroyOnLoad(go);
        }

        void PhysicsUpdate(float deltaTime)
        {
            List<PotentialPairs> collisionPairs = SweepAndPrune();

            foreach (PotentialPairs pair in collisionPairs)
            {
                if (pair.A != null && pair.B)
                {
                    if (GJK(pair.A, pair.B))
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
        private readonly List<SweepVariable> axisX = new();
        private readonly List<SweepVariable> axisY = new();
        private readonly List<SweepVariable> axisZ = new();

        private readonly HashSet<PotentialPairs> filteredPairsX = new();
        private readonly HashSet<PotentialPairs> filteredPairsY = new();
        private readonly List<PotentialPairs> finalPairs = new();

        private readonly Dictionary<ColliderBase, ColliderSweepPair> colliderPair = new(); // Use for quick remove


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

            public void Refresh()
            {
                switch (Type)
                {
                    case Sweep.Begin:
                        Position = Collider.WorldBounds.min;
                        break;
                    case Sweep.End:
                        Position = Collider.WorldBounds.max;
                        break;
                    default:
                        Debug.LogWarning("Sweep and prune Type not set");
                        Position = Vector3.zero;
                        break;
                }
            }

            public SweepVariable(ColliderBase collider, Sweep type)
            {
                Type = type;
                Collider = collider;
                Refresh();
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
        internal struct ColliderSweepPair
        {
            public SweepVariable begin;
            public SweepVariable end;

            public ColliderSweepPair(SweepVariable begin, SweepVariable end)
            {
                this.begin = begin;
                this.end = end;
            }

            public override bool Equals(object obj)
            {
                return obj is ColliderSweepPair other &&
                       EqualityComparer<SweepVariable>.Default.Equals(begin, other.begin) &&
                       EqualityComparer<SweepVariable>.Default.Equals(end, other.end);
            }

            public override int GetHashCode()
            {
                return HashCode.Combine(begin, end);
            }

            public void Deconstruct(out SweepVariable begin, out SweepVariable end)
            {
                begin = this.begin;
                end = this.end;
            }

            public static implicit operator (SweepVariable begin, SweepVariable end)(ColliderSweepPair value)
            {
                return (value.begin, value.end);
            }

            public static implicit operator ColliderSweepPair((SweepVariable begin, SweepVariable end) value)
            {
                return new ColliderSweepPair(value.begin, value.end);
            }
        }

        internal List<PotentialPairs> SweepAndPrune()
        {
            filteredPairsX.Clear();
            filteredPairsY.Clear();
            finalPairs.Clear();

            // Refresh all position
            for (int i = 0; i < axisX.Count; i++)
            {
                axisX[i].Refresh();
                axisY[i].Refresh();
                axisZ[i].Refresh();
            }
            // Sort all list
            InsertionSort(axisX, (a, b) => a.Position.x.CompareTo(b.Position.x));
            InsertionSort(axisY, (a, b) => a.Position.y.CompareTo(b.Position.y));
            InsertionSort(axisZ, (a, b) => a.Position.z.CompareTo(b.Position.z));

            for (int i = 0; i < axisX.Count - 1; i++)
            {
                // Skip all end
                SweepVariable current = axisX[i];
                if (current.Type == Sweep.End) continue;

                // Ignore all previous and itself
                for (int j = i + 1; j < axisX.Count; j++)
                {
                    // If we got the same collider it mean we hit the end point of this collider, so we break to the next collider begin
                    if (current.Collider == axisX[j].Collider) break;

                    // Ignore all ending , we are taking only the begin
                    if (axisX[j].Type == Sweep.Begin)
                    {
                        filteredPairsX.Add(new PotentialPairs(current.Collider, axisX[j].Collider));
                    }
                }
            }
            for (int i = 0; i < axisY.Count - 1; i++)
            {
                // Skip all end
                SweepVariable current = axisY[i];
                if (current.Type == Sweep.End) continue;

                // Ignore all previous and itself
                for (int j = i + 1; j < axisY.Count; j++)
                {
                    if (current.Collider == axisY[j].Collider) break;
                    if (axisY[j].Type == Sweep.Begin)
                    {
                        PotentialPairs pair = new(current.Collider, axisY[j].Collider);
                        if (filteredPairsX.Contains(pair))
                        {
                            filteredPairsY.Add(pair);
                        }
                    }
                }
            }
            for (int i = 0; i < axisZ.Count - 1; i++)
            {
                // Skip all end
                SweepVariable current = axisZ[i];
                if (current.Type == Sweep.End) continue;

                // Ignore all previous and itself
                for (int j = i + 1; j < axisZ.Count; j++)
                {
                    if (current.Collider == axisZ[j].Collider) break;
                    if (axisZ[j].Type == Sweep.Begin)
                    {
                        PotentialPairs pair = new(current.Collider, axisZ[j].Collider);
                        if (filteredPairsY.Contains(pair))
                        {
                            finalPairs.Add(pair);
                        }
                    }
                }
            }

            return finalPairs;
        }


        internal void InsertionSort(List<SweepVariable> list, Comparison<SweepVariable> comparison)
        {
            for (int i = 1; i < list.Count; i++)
            {
                SweepVariable key = list[i];
                int hole = i - 1;

                while (hole >= 0 && comparison(list[hole], key) > 0)
                {
                    list[hole + 1] = list[hole];
                    hole--;
                }

                list[hole + 1] = key;
            }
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

            while (true)
            {
                support = Support(colliderA, colliderB, direction);
                debugSupports.Add(support);
                debugDirection = direction;
                // If even this most distant point has a zero or negative projection onto the search direction,
                // it means that the origin cannot be contained within the Minkowski support.
                if (Vector3.Dot(support, direction) <= 0)
                {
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
            }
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

            SweepVariable begin = new(collider, Sweep.Begin);
            SweepVariable end = new(collider, Sweep.End);

            colliderPair.Add(collider, new ColliderSweepPair(begin, end));

            axisX.Add(begin); axisX.Add(end);
            axisY.Add(begin); axisY.Add(end);
            axisZ.Add(begin); axisZ.Add(end);

            Debug.Log($"collider has been added : {collider.name}");
        }

        public void RemoveCollider(ColliderBase collider)
        {
            colliders.Remove(collider);

            if (colliderPair.TryGetValue(collider, out ColliderSweepPair pair))
            {
                axisX.Remove(pair.begin); axisX.Remove(pair.end);
                axisY.Remove(pair.begin); axisY.Remove(pair.end);
                axisZ.Remove(pair.begin); axisZ.Remove(pair.end);
            }
            colliderPair.Remove(collider);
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
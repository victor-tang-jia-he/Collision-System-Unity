using System;
using System.Collections.Generic;
using Unity.Mathematics;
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
        public Vector3 A, B, Support;
    }

    public class PhysicsManager : MonoBehaviour
    {
        private readonly List<ColliderBase> colliders = new();
        private readonly List<KawaiiRigidbody> registeredRigidbody = new();
        private readonly List<CollisionPoints> collisionPoints = new();
        static PhysicsManager _instance;
        static bool _quitting;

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
        }

        static void CreateInstance()
        {
            GameObject go = new GameObject("[PhysicsManager]");
            _instance = go.AddComponent<PhysicsManager>();
            DontDestroyOnLoad(go);
        }

        void PhysicsUpdate(float deltaTime)
        {
            // Clear cache
            collisionPoints.Clear(); // Clear all previous collision points

            //Retrive all collision pairs
            List<PotentialPairs> collisionPairs = SweepAndPrune();

            // Check if there are real collision
            foreach (PotentialPairs pair in collisionPairs)
            {
                if (pair.A != null && pair.B)
                {
                    if (GJK(pair.A, pair.B, out Simplex simplex) && simplex.points.Count == 4)
                    {
                        // Retrive all collisionPoints if there are.
                        collisionPoints.Add(EPA(simplex, pair.A, pair.B));
                    }
                }
            }
            CollisionRespond(deltaTime);

            foreach (KawaiiRigidbody rb in registeredRigidbody)
            {
                UpdateVelocity(rb, deltaTime);
                rb.UpdateTransform(deltaTime);
            }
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
        [SerializeField] private bool drawGJKDebug = false;
        [SerializeField] private float debugScale = 1f;
        [SerializeField] private float pointRadius = 0.06f;

        private Vector3 debugAnchor;
        private readonly List<SupportPoint> debugSupports = new();
        private readonly List<SupportPoint> debugSimplex = new();
        private Vector3 debugDirection;
        private bool debugHasResult;

        internal class Simplex
        {
            public List<SupportPoint> points = new(4);

            public SupportPoint Points(int i) => points[i];

            public void Push_front(SupportPoint point)
            {
                points.Insert(0, point);
                if (points.Count > 4) points.RemoveAt(points.Count - 1);
            }

            public SupportPoint Begin() => Points(0);
            public SupportPoint End() => Points(points.Count);

            public Simplex SetPoints(params SupportPoint[] newPoints)
            {
                points.Clear();

                foreach (SupportPoint point in newPoints)
                {
                    if (points.Count >= 4)
                        break;

                    points.Add(point);
                }
                return this;
            }
        }

        private bool GJK(ColliderBase colliderA, ColliderBase colliderB, out Simplex simplex)
        {
            debugSupports.Clear();
            debugSimplex.Clear();
            debugHasResult = false;

            debugAnchor = (colliderA.transform.position
                         + colliderB.transform.position) * 0.5f;


            // Any direction can do this
            SupportPoint support = Support(colliderA, colliderB, new Vector3(1f, 0f, 0f));

            Simplex points = new();
            points.Push_front(support);

            // New direction is towards the origin
            Vector3 direction = -support.Support;

            debugSupports.Add(support);
            debugSimplex.Add(support);
            debugDirection = direction;

            int iterations = 0;
            const int maxIterations = 64;

            while (true)
            {
                if (++iterations > maxIterations)
                {
                    simplex = null;
                    return false;
                }
                support = Support(colliderA, colliderB, direction);
                debugSupports.Add(support);
                debugDirection = direction;
                // If even this most distant point has a zero or negative projection onto the search direction,
                // it means that the origin cannot be contained within the Minkowski support.
                if (Vector3.Dot(support.Support, direction) <= 0)
                {
                    simplex = null;
                    return false; // No collision
                }

                // We register this new support point
                points.Push_front(support);

                bool collision = NextSimplex(ref points, ref direction);

                debugSimplex.Clear();

                for (int i = 0; i < points.points.Count; i++)
                    debugSimplex.Add(points.Points(i));

                debugDirection = direction;
                debugHasResult = collision;

                if (collision)
                {
                    simplex = points;
                    return true;
                }
            }
        }

        bool NextSimplex(ref Simplex points, ref Vector3 direction)
        {
            switch (points.points.Count)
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
            SupportPoint a = points.Points(0);
            SupportPoint b = points.Points(1);

            // Get the ab direction
            Vector3 ab = b.Support - a.Support;

            // Get origin direction
            Vector3 ao = -a.Support;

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
            SupportPoint a = points.Points(0);
            SupportPoint b = points.Points(1);
            SupportPoint c = points.Points(2);

            // get the origin direction from a point (it can be b, or c or any point of the triangle)
            Vector3 ab = b.Support - a.Support;
            Vector3 ac = c.Support - a.Support;
            Vector3 ao = -a.Support;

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
            SupportPoint a = points.Points(0);
            SupportPoint b = points.Points(1);
            SupportPoint c = points.Points(2);
            SupportPoint d = points.Points(3);

            Vector3 ab = b.Support - a.Support;
            Vector3 ac = c.Support - a.Support;
            Vector3 ad = d.Support - a.Support;
            Vector3 ao = -a.Support;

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

        SupportPoint Support(ColliderBase colliderA, ColliderBase colliderB, Vector3 direction)
        {
            direction = Vector3.Normalize(direction);

            Vector3 worldA = colliderA.transform.TransformPoint(colliderA.FindFurthestPoint(direction));
            Vector3 worldB = colliderB.transform.TransformPoint(colliderB.FindFurthestPoint(-direction));

            return new SupportPoint { A = worldA, B = worldB, Support = worldA - worldB };
        }
        #endregion

        #region EPA
        internal CollisionPoints EPA(Simplex simplex, ColliderBase colliderA, ColliderBase colliderB)
        {
            // Copy the gjk into polytope
            List<SupportPoint> polytope = new(simplex.points);

            // index makes it easy to calculate the normal once per face
            List<int> faces = new() { 0, 1, 2, 0, 3, 1, 0, 2, 3, 1, 3, 2 };

            // Find the smallest normals face distance of the penetration.
            (List<Vector4>, int) pair = GetFaceNormals(polytope, faces);

            // Slit struct for readability
            List<Vector4> normals = pair.Item1;
            int minFace = pair.Item2;

            // Cache
            Vector3 minNormal = Vector3.zero;
            float minDistance = float.MaxValue;
            Vector3 contactPoint = Vector3.zero;

            // Limit, should never being trigger but for safety
            int limit = 0;
            int loopLimit = 200;
            while (minDistance == float.MaxValue)
            {
                // Extrat normal and distance
                minNormal = normals[minFace];
                minDistance = normals[minFace].w;

                // Get the support point from the normal direction
                SupportPoint support = Support(colliderA, colliderB, minNormal);
                float sDistance = Vector3.Dot(minNormal, support.Support); // Dot product to distance

                // Check if the support is already the furthest point
                if (Mathf.Abs(sDistance - minDistance) > 0.001f)
                {
                    minDistance = float.MaxValue;

                    List<(int, int)> uniqueEdges = new();

                    // we cannot just add a vertex in 3D, we need to repair the faces as well
                    // the aim is to remove every face that point in this direction
                    for (int i = 0; i < normals.Count; i++)
                    {
                        // If same direction , remove the face. (Note: We keep those that in the direction we want)
                        if (Vector3.Dot(normals[i], support.Support) - normals[i].w > 1e-6f)
                        {
                            int f = i * 3;

                            AddIfUniqueEdge(uniqueEdges, faces, f, f + 1);
                            AddIfUniqueEdge(uniqueEdges, faces, f + 1, f + 2);
                            AddIfUniqueEdge(uniqueEdges, faces, f + 2, f);

                            faces[f + 2] = faces[^1]; faces.RemoveAt(faces.Count - 1);
                            faces[f + 1] = faces[^1]; faces.RemoveAt(faces.Count - 1);
                            faces[f] = faces[^1]; faces.RemoveAt(faces.Count - 1);

                            normals[i] = normals[^1]; // pop-erase
                            normals.RemoveAt(normals.Count - 1);

                            i--;
                        }
                    }

                    // we create new face
                    List<int> newFaces = new();
                    foreach ((int, int) edges in uniqueEdges)
                    {
                        newFaces.Add(edges.Item1);
                        newFaces.Add(edges.Item2);
                        newFaces.Add(polytope.Count);
                    }

                    polytope.Add(support);

                    // Find the smallest normals face distance of the penetration in the new face list
                    (List<Vector4>, int) NewPair = GetFaceNormals(polytope, newFaces);

                    List<Vector4> newNormals = NewPair.Item1;
                    int newMinFace = NewPair.Item2;
                    float oldMinDistance = float.MaxValue;
                    for (int i = 0; i < normals.Count; i++)
                    {
                        if (normals[i].w < oldMinDistance)
                        {
                            oldMinDistance = normals[i].w;
                            minFace = i;
                        }
                    }

                    if (newNormals[newMinFace].w < oldMinDistance)
                    {
                        minFace = newMinFace + normals.Count;
                    }

                    faces.AddRange(newFaces);
                    normals.AddRange(newNormals);
                }
                else
                {
                    contactPoint = ComputeContact(polytope, faces, minFace, minNormal, minDistance);
                }
                if (limit >= loopLimit)
                {
                    Debug.LogWarning("EPA: hit limit ");
                    minNormal = normals[minFace];
                    minDistance = normals[minFace].w;
                    contactPoint = ComputeContact(polytope, faces, minFace, minNormal, minDistance);
                    break;
                }
                limit++;
            }
            CollisionPoints points = new()
            {
                A = colliderA,
                B = colliderB,
                Normal = minNormal,
                Point = contactPoint,
                PenetrationDepth = minDistance + 0.001f,
                HasCollision = true
            };

            return points;
        }

        // Helper function
        internal Vector3 ComputeContact(List<SupportPoint> polytope, List<int> faces, int minFace, Vector3 normal, float distance)
        {
            SupportPoint p0 = polytope[faces[minFace * 3]];
            SupportPoint p1 = polytope[faces[minFace * 3 + 1]];
            SupportPoint p2 = polytope[faces[minFace * 3 + 2]];

            Vector3 proj = normal * distance;

            // Compute barycentric coordinates (u, v, w) for
            // point p with respect to triangle (a, b, c)
            Vector3 v0 = p1.Support - p0.Support;
            Vector3 v1 = p2.Support - p0.Support;
            Vector3 v2 = proj - p0.Support;

            float d00 = Vector3.Dot(v0, v0);
            float d01 = Vector3.Dot(v0, v1);
            float d11 = Vector3.Dot(v1, v1);
            float d20 = Vector3.Dot(v2, v0);
            float d21 = Vector3.Dot(v2, v1);

            float denom = d00 * d11 - d01 * d01;

            if (Mathf.Abs(denom) < 1e-8f)
                return (p0.A + p1.A + p2.A) / 3f;

            float v = (d11 * d20 - d01 * d21) / denom;
            float w = (d00 * d21 - d01 * d20) / denom;
            float u = 1.0f - v - w;

            Vector3 contactA = u * p0.A + v * p1.A + w * p2.A;
            Vector3 contactB = u * p0.B + v * p1.B + w * p2.B;

            return (contactA + contactB) * 0.5f;
        }

        internal (List<Vector4>, int) GetFaceNormals(List<SupportPoint> polytope, List<int> faces)
        {
            List<Vector4> normals = new();
            int minTriangle = 0;
            float minDistance = float.MaxValue;

            for (int i = 0; i < faces.Count; i += 3)
            {
                Vector3 a = polytope[faces[i]].Support;
                Vector3 b = polytope[faces[i + 1]].Support;
                Vector3 c = polytope[faces[i + 2]].Support;

                Vector3 cross = Vector3.Cross(b - a, c - a);
                if (cross.sqrMagnitude < 1e-12f)
                {
                    normals.Add(new Vector4(0, 0, 0, float.MaxValue));
                    continue;
                }
                Vector3 normal = cross.normalized;

                float distance = Vector3.Dot(normal, a);

                if (distance < 0)
                {
                    normal *= -1;
                    distance *= -1;
                    (faces[i + 1], faces[i + 2]) = (faces[i + 2], faces[i + 1]);
                }

                normals.Add(new Vector4(normal.x, normal.y, normal.z, distance));

                if (distance < minDistance)
                {
                    minTriangle = i / 3;
                    minDistance = distance;
                }
            }

            return (normals, minTriangle);
        }

        internal void AddIfUniqueEdge(List<(int, int)> edges, List<int> faces, int a, int b)
        {
            // Find the reverse edge index of the edge AB (this mean we are searching for BA)
            int index = edges.FindIndex(edge => edge.Item1 == faces[b] && edge.Item2 == faces[a]);
            //      0--<--3
            //     / \ B /   A: 2-0
            //    / A \ /    B: 0-2
            //   1-->--2
            if (index != -1)
            {
                edges.RemoveAt(index);
            }
            else
            {
                edges.Add((faces[a], faces[b]));
            }
        }

        #endregion

        void CollisionRespond(float dt)
        {
            foreach (CollisionPoints cp in collisionPoints)
            {
                if (cp.A.Rigidbody == cp.B.Rigidbody) continue; // Skip collider that has the same rigidbody
                OnCollision(cp);
            }
        }


        [SerializeField] float slop = 0.01f; // hard written
        [SerializeField] float percent = 0.8f; // hard written
        [SerializeField] bool enableFriction = true;

        void OnCollision(CollisionPoints collisionsInfo)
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

        void UpdateVelocity(KawaiiRigidbody A, float dt)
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

        void OnApplicationQuit() => _quitting = true;
        private void OnDrawGizmos()
        {
            if (!drawGJKDebug)
                return;

            Vector3 anchor = debugAnchor;

            Gizmos.color = Color.white;
            Gizmos.DrawSphere(anchor, pointRadius * 1.5f);

            Gizmos.color = Color.yellow;

            foreach (SupportPoint point in debugSupports)
            {
                Gizmos.DrawSphere(
                    anchor + point.Support * debugScale,
                    pointRadius
                );
            }

            Gizmos.color = Color.cyan;

            for (int i = 0; i < debugSimplex.Count; i++)
            {
                Vector3 a = anchor + debugSimplex[i].Support * debugScale;

                Gizmos.DrawSphere(a, pointRadius * 1.4f);

                for (int j = i + 1; j < debugSimplex.Count; j++)
                {
                    Vector3 b = anchor + debugSimplex[j].Support * debugScale;
                    Gizmos.DrawLine(a, b);
                }
            }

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

            Gizmos.color = Color.red;
            // Draw contact point
            foreach (CollisionPoints points in collisionPoints)
            {
                Vector3 n = points.Normal.normalized;

                Gizmos.color = Color.red;
                Gizmos.DrawSphere(points.Point, pointRadius);

                Gizmos.color = Color.green;
                Gizmos.DrawLine(points.Point, points.Point + n);
                Gizmos.DrawLine(points.Point, points.Point + n * points.PenetrationDepth);
            }
        }
    }
}
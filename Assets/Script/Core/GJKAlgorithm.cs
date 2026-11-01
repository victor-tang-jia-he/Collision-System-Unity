using System.Collections.Generic;
using UnityEngine;

namespace KawaiiCollider
{
    public class Simplex
    {
        public List<SupportPoint> points = new(4);
        public SupportPoint Points(int i) => points[i];
        public void Push_front(SupportPoint point)
        {
            points.Insert(0, point);
            if (points.Count > 4) points.RemoveAt(points.Count - 1);
        }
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

    internal struct DebugGJKInfo
    {
        public Simplex simplex;
        public Vector3 direction;
        public Vector3 anchor;
        public bool hasResult;
    }

    public class GJKAlgorithm : MonoBehaviour
    {
        [Header("Debug")]
        public bool EnableDebug = false;
        public float PointsRadius = 0.2f;
        public float DirectionScale = 3f;
        private bool canClearDebug = false;
        public int ColliderLimitShow = 10; // Can be increased but visibility and performance will greatly decrease

        private readonly List<DebugGJKInfo> GJKDebugList = new();

        public bool GJK(ColliderBase colliderA, ColliderBase colliderB, out Simplex simplex)
        {
            if (canClearDebug)
            {
                canClearDebug = false;
                GJKDebugList.Clear();
            }
            // Any direction can do this
            SupportPoint support = Support(colliderA, colliderB, new Vector3(1f, 0f, 0f));

            // Create our first simplex
            Simplex points = new();
            points.Push_front(support);

            // New direction is towards the origin
            Vector3 direction = -support.Point;

            int iterations = 0;
            const int maxIterations = 64;

            DebugGJKInfo debugGJKInfo = new()
            {
                simplex = new(),
                anchor = (colliderA.transform.position + colliderB.transform.position) / 2f,
                hasResult = false,
            };
            while (true)
            {
                if (++iterations > maxIterations)
                {
                    simplex = null;
                    return false;
                }
                support = Support(colliderA, colliderB, direction);
                // If even this most distant point has a zero or negative projection onto the search direction,
                // it means that the origin cannot be contained within the Minkowski support.
                if (Vector3.Dot(support.Point, direction) <= 0)
                {
                    simplex = null;
                    return false; // No collision
                }

                // We register this new support point
                points.Push_front(support);

                bool collision = NextSimplex(ref points, ref direction);

                debugGJKInfo.direction = direction;
                debugGJKInfo.hasResult = collision;

                if (collision)
                {
                    // Return the simplex
                    simplex = points;
                    debugGJKInfo.simplex = simplex; // track the simplex
                    if (GJKDebugList.Count < ColliderLimitShow)
                    {
                        GJKDebugList.Add(debugGJKInfo);
                    }
                    return true;
                }
            }
        }

        bool NextSimplex(ref Simplex points, ref Vector3 direction)
        {
            return points.points.Count switch
            {
                2 => Line(ref points, ref direction),
                3 => Triangle(ref points, ref direction),
                4 => Tetrahedron(ref points, ref direction),
                // never should be here
                _ => false,
            };
        }

        bool Line(ref Simplex points, ref Vector3 direction)
        {
            // Get 2 points for the segment
            SupportPoint a = points.Points(0);
            SupportPoint b = points.Points(1);

            // Get the ab direction
            Vector3 ab = b.Point - a.Point;

            // Get origin direction
            Vector3 ao = -a.Point;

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
            Vector3 ab = b.Point - a.Point;
            Vector3 ac = c.Point - a.Point;
            Vector3 ao = -a.Point;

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

            Vector3 ab = b.Point - a.Point;
            Vector3 ac = c.Point - a.Point;
            Vector3 ad = d.Point - a.Point;
            Vector3 ao = -a.Point;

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

        static public SupportPoint Support(ColliderBase colliderA, ColliderBase colliderB, Vector3 direction)
        {
            direction = Vector3.Normalize(direction);

            // Convert local to world position with scale and rotation
            Vector3 worldA = colliderA.transform.TransformPoint(colliderA.FindFurthestPoint(direction));
            Vector3 worldB = colliderB.transform.TransformPoint(colliderB.FindFurthestPoint(-direction));

            return new SupportPoint { A = worldA, B = worldB, Point = worldA - worldB };
        }

        #region Unity Methods
        private void OnDrawGizmos()
        {
            if (!EnableDebug) return;

            foreach (DebugGJKInfo info in GJKDebugList)
            {
                if (!info.hasResult) continue;

                Gizmos.color = Color.yellow;
                // Draw A B and minkovski
                foreach (SupportPoint point in info.simplex.points)
                {
                    Gizmos.color = Color.yellow;
                    Gizmos.DrawSphere(point.Point + info.anchor, PointsRadius);

                    Gizmos.color = Color.red;
                    Gizmos.DrawSphere(point.A, PointsRadius);

                    Gizmos.color = Color.blue;
                    Gizmos.DrawSphere(point.B, PointsRadius);

                }
                DrawSimplex(info.simplex, info.anchor);

                if (info.direction.sqrMagnitude > 1e-8f)
                {
                    Gizmos.color = Color.pink;
                    Gizmos.DrawLine(info.anchor, info.anchor + info.direction.normalized * DirectionScale);
                }

                Gizmos.color = Color.purple;
                Gizmos.DrawSphere(info.anchor, PointsRadius);
            }
            // Clear the data
            canClearDebug = true;
        }
        #endregion

        #region Debug Methods
        private void DrawSimplex(Simplex simplex, Vector3 anchor)
        {
            switch (simplex.points.Count)
            {
                case 2: DrawLine(simplex, anchor); break;
                case 3: DrawTriangle(simplex, anchor); break;
                case 4: DrawTetrahedron(simplex, anchor); break;
            }
        }
        private void DrawLine(Simplex simplex, Vector3 anchor)
        {
            Gizmos.DrawLine(simplex.Points(0).Point + anchor, simplex.Points(1).Point + anchor);
        }
        private void DrawTriangle(Simplex simplex, Vector3 anchor)
        {
            Gizmos.DrawLine(simplex.points[0].Point + anchor, simplex.points[1].Point + anchor);
            Gizmos.DrawLine(simplex.points[1].Point + anchor, simplex.points[2].Point + anchor);
            Gizmos.DrawLine(simplex.points[2].Point + anchor, simplex.points[0].Point + anchor);
        }
        private void DrawTriangle(Vector3 pos1, Vector3 pos2, Vector3 pos3)
        {
            Gizmos.DrawLine(pos1, pos2);
            Gizmos.DrawLine(pos2, pos3);
            Gizmos.DrawLine(pos3, pos1);
        }
        private void DrawTetrahedron(Simplex simplex, Vector3 anchor)
        {
            Vector3 a = simplex.Points(0).Point + anchor;
            Vector3 b = simplex.Points(1).Point + anchor;
            Vector3 c = simplex.Points(2).Point + anchor;
            Vector3 d = simplex.Points(3).Point + anchor;

            DrawTriangle(a, b, c);
            DrawTriangle(a, c, d);
            DrawTriangle(a, d, b);
            DrawTriangle(b, d, c);
        }
        #endregion
    }
}
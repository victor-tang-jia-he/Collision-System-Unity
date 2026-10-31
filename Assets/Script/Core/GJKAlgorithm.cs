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

    public class GJKAlgorithm : MonoBehaviour
    {
        [Header("GJK Debug")]
        [SerializeField] private bool drawGJKDebug = false;
        [SerializeField] private float debugScale = 1f;
        [SerializeField] private float pointRadius = 0.06f;

        private Vector3 debugAnchor;
        private readonly List<SupportPoint> debugSupports = new();
        private readonly List<SupportPoint> debugSimplex = new();
        private Vector3 debugDirection;
        private bool debugHasResult;

        public bool GJK(ColliderBase colliderA, ColliderBase colliderB, out Simplex simplex)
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
            Vector3 direction = -support.Point;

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
                if (Vector3.Dot(support.Point, direction) <= 0)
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

            Vector3 worldA = colliderA.transform.TransformPoint(colliderA.FindFurthestPoint(direction));
            Vector3 worldB = colliderB.transform.TransformPoint(colliderB.FindFurthestPoint(-direction));

            return new SupportPoint { A = worldA, B = worldB, Point = worldA - worldB };
        }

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
                    anchor + point.Point * debugScale,
                    pointRadius
                );
            }

            Gizmos.color = Color.cyan;

            for (int i = 0; i < debugSimplex.Count; i++)
            {
                Vector3 a = anchor + debugSimplex[i].Point * debugScale;

                Gizmos.DrawSphere(a, pointRadius * 1.4f);

                for (int j = i + 1; j < debugSimplex.Count; j++)
                {
                    Vector3 b = anchor + debugSimplex[j].Point * debugScale;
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
        }
    }
}
using System.Collections.Generic;
using UnityEngine;

namespace KawaiiCollider
{
    public class EPAAlgorithm : MonoBehaviour
    {
        [Header("Debug")]
        public bool EnableDebug = false;

        public CollisionPoints EPA(Simplex simplex, ColliderBase colliderA, ColliderBase colliderB)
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
                SupportPoint support = GJKAlgorithm.Support(colliderA, colliderB, minNormal);
                float sDistance = Vector3.Dot(minNormal, support.Point); // Dot product to distance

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
                        if (Vector3.Dot(normals[i], support.Point) - normals[i].w > 1e-6f)
                        {
                            int f = i * 3;

                            // We want only A to B edge , so we remove the B to A edge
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

                    // Get the smallest Normal
                    for (int i = 0; i < normals.Count; i++)
                    {
                        if (normals[i].w < oldMinDistance)
                        {
                            oldMinDistance = normals[i].w;
                            minFace = i;
                        }
                    }

                    // Prevent degenerate edge
                    if (newNormals.Count == 0)
                    {
                        minDistance = normals[minFace].w;
                        minNormal = normals[minFace];
                        contactPoint = ComputeContact(polytope, faces, minFace, minNormal, minDistance);
                        break;
                    }

                    // Update the index of the face
                    if (newNormals[newMinFace].w < oldMinDistance)
                    {
                        // add the normals count to shift the new min face index correctly
                        // old normals count 4 , new face index is 1 then the index is 4 + 1 = 5
                        minFace = newMinFace + normals.Count;
                    }

                    // Add to the back new normals and faces
                    faces.AddRange(newFaces);
                    normals.AddRange(newNormals);
                }
                else
                {
                    // Find the contact point
                    contactPoint = ComputeContact(polytope, faces, minFace, minNormal, minDistance);
                }
                if (limit >= loopLimit)
                {
                    // If hitting the limit, we break and push out the last saved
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
            Vector3 v0 = p1.Point - p0.Point;
            Vector3 v1 = p2.Point - p0.Point;
            Vector3 v2 = proj - p0.Point;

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
                // retrieve abc points
                Vector3 a = polytope[faces[i]].Point;
                Vector3 b = polytope[faces[i + 1]].Point;
                Vector3 c = polytope[faces[i + 2]].Point;

                // Cross product , if the normal is close to 0, we skip this face
                Vector3 normal = Vector3.Cross(b - a, c - a);
                if (normal.sqrMagnitude < 1e-12f)
                {
                    normals.Add(new Vector4(0, 0, 0, float.MaxValue));
                    continue;
                }
                normal.Normalize();

                float distance = Vector3.Dot(normal, a);

                // if distance is negate , with swap the position of 2 points and the distance + normal
                if (distance < 0)
                {
                    normal *= -1;
                    distance *= -1;
                    (faces[i + 1], faces[i + 2]) = (faces[i + 2], faces[i + 1]);
                }

                // register this normal
                normals.Add(new Vector4(normal.x, normal.y, normal.z, distance));

                // check if it is the closest one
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
    }
}
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace KawaiiCollider
{
    public class SAPAlgorithm : MonoBehaviour
    {
        #region Debug option
        [Header("Debug")]
        public bool EnableDebug = false;
        public int ColliderLimitShow = 10; // Can be increased but visibility will greatly decrease

        public bool ShowAxisX = false;
        public bool ShowAxisY = false;
        public bool ShowAxisZ = false;
        public bool DrawOriginToBoxEdges = false;
        private readonly List<ColliderBase> colliders = new(); // Only for debug

        [Header("SAP axis view")]
        public Vector3 axisViewOrigin = new Vector3(0f, 0f, 0f);
        public float rowSpacing = 0.25f;
        public float axisLength = 20f;
        public float maxShowAxisDistance = 100f;
        #endregion

        // Cache sweep and prune
        private readonly List<SweepVariable> axisX = new();
        private readonly List<SweepVariable> axisY = new();
        private readonly List<SweepVariable> axisZ = new();

        private readonly HashSet<PotentialPairs> filteredPairsX = new();
        private readonly HashSet<PotentialPairs> filteredPairsY = new();
        private readonly List<PotentialPairs> finalPairs = new();

        private readonly Dictionary<ColliderBase, ColliderSweepPair> colliderPair = new(); // Use for quick remove

        #region Internal Miscellaneous declaration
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
        #endregion

        #region Unity Methods
        private void OnDrawGizmos()
        {
            if (!EnableDebug) return;

            // Draw line only if one of the option is enable
            if (ShowAxisX || ShowAxisY || ShowAxisZ)
            {
                if (colliders.Count > ColliderLimitShow)
                {
                    Debug.LogWarning("Collider limit hit, try to increase if you need to ignore it or use axis show with less collider");
                    ShowAxisX = ShowAxisY = ShowAxisZ = false;
                    return;
                }
                for (int i = 0; i < colliders.Count - 1; i++)
                {
                    for (int j = i + 1; j < colliders.Count; j++)
                    {
                        // Skip all that too far ( better visibility)
                        if (Vector3.Distance(colliders[i].WorldBounds.Center, colliders[j].WorldBounds.Center) >= maxShowAxisDistance) continue;

                        PotentialPairs pair = new(colliders[i], colliders[j]);
                        if (ShowAxisZ && finalPairs.Contains(pair))
                        {
                            DrawPair(pair, Color.blue);
                            continue;
                        }
                        if (ShowAxisY && filteredPairsY.Contains(pair))
                        {
                            DrawPair(pair, Color.green);
                            continue;
                        }
                        if (ShowAxisX && filteredPairsX.Contains(pair))
                        {
                            DrawPair(pair, Color.red);
                            continue;
                        }

                        DrawPair(pair, new Color(0.5f, 0.5f, 0.5f, 0.15f));
                    }
                }
            }

            if (ShowAxisX) DrawAxisGizmo(axisX, Vector3.right, Vector3.up);
            if (ShowAxisY) DrawAxisGizmo(axisY, Vector3.up, Vector3.right);
            if (ShowAxisZ) DrawAxisGizmo(axisZ, Vector3.forward, Vector3.up);

            if (DrawOriginToBoxEdges)
            {
                Gizmos.color = new Color(1f, 1f, 1f, 0.25f);
                for (int i = 0; i < colliders.Count; i++)
                {
                    BoundingBox wb = colliders[i].WorldBounds;
                    Gizmos.DrawWireCube(wb.Center, wb.Extents * 2f);
                }
            }
        }

        private void DrawPair(PotentialPairs pair, Color color)
        {
            Gizmos.color = color;
            Vector3 a = pair.A.WorldBounds.Center;
            Vector3 b = pair.B.WorldBounds.Center;
            Gizmos.DrawLine(a, b);
            Gizmos.DrawWireSphere(a, 0.04f);
            Gizmos.DrawWireSphere(b, 0.04f);
        }

        private void DrawAxisGizmo(List<SweepVariable> sorted, Vector3 dir, Vector3 rowDir)
        {
            Vector3 origin = axisViewOrigin;

            Gizmos.color = new Color(1f, 1f, 1f, 0.35f);
            Gizmos.DrawLine(origin, origin + dir * axisLength);

            int row = 0;
            for (int i = 0; i < sorted.Count; i++)
            {
                if (sorted[i].Type != Sweep.Begin) continue;

                BoundingBox wb = sorted[i].Collider.WorldBounds;
                Vector3 offset = rowDir * (row * rowSpacing);

                float lo = Vector3.Dot(wb.min, dir);
                float hi = Vector3.Dot(wb.max, dir);

                Vector3 p0 = origin + offset + dir * lo;
                Vector3 p1 = origin + offset + dir * hi;


                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(p0, p1);

                Gizmos.color = Color.yellow;
                Gizmos.DrawSphere(p0, 0.04f);   // Begin
                Gizmos.DrawSphere(p1, 0.04f);   // End

                row++;
            }
        }
        #endregion
        public List<PotentialPairs> SweepAndPrune()
        {
            filteredPairsX.Clear();
            filteredPairsY.Clear();
            finalPairs.Clear();

            // Refresh all position
            for (int i = 0; i < axisX.Count; i++)
            {
                axisX[i].Refresh(); // No need to update Y and Z bcs they are the same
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
                        filteredPairsX.Add(new(current.Collider, axisX[j].Collider));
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


        public void AddCollider(ColliderBase other)
        {
            if (other == null) return;

            // add to debug
            colliders.Add(other);

            // create the begin and end of the collider
            SweepVariable begin = new(other, Sweep.Begin);
            SweepVariable end = new(other, Sweep.End);

            // Keep a track of it for remove
            colliderPair.Add(other, new ColliderSweepPair(begin, end));

            // add them in the cache list used for the SAP
            axisX.Add(begin); axisX.Add(end);
            axisY.Add(begin); axisY.Add(end);
            axisZ.Add(begin); axisZ.Add(end);
        }

        public void RemoveCollider(ColliderBase other)
        {
            if (other == null) return;

            // Remove from debug
            colliders.Remove(other);
            // Clear the collider from all internal reference
            if (colliderPair.TryGetValue(other, out ColliderSweepPair pair))
            {
                axisX.Remove(pair.begin); axisX.Remove(pair.end);
                axisY.Remove(pair.begin); axisY.Remove(pair.end);
                axisZ.Remove(pair.begin); axisZ.Remove(pair.end);
            }
            colliderPair.Remove(other);
        }

        #region Helper Methods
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
    }
}
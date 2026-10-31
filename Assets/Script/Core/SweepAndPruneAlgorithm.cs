using System;
using System.Collections.Generic;
using UnityEngine;

namespace KawaiiCollider
{
    public class SweepAndPruneAlgorithm : MonoBehaviour
    {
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

        public List<PotentialPairs> SweepAndPrune()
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

        public void AddCollider(ColliderBase other)
        {
            if (other == null) return;

            SweepVariable begin = new(other, Sweep.Begin);
            SweepVariable end = new(other, Sweep.End);

            colliderPair.Add(other, new ColliderSweepPair(begin, end));

            axisX.Add(begin); axisX.Add(end);
            axisY.Add(begin); axisY.Add(end);
            axisZ.Add(begin); axisZ.Add(end);
        }

        public void RemoveCollider(ColliderBase other)
        {
            if (other == null) return;

            if (colliderPair.TryGetValue(other, out ColliderSweepPair pair))
            {
                axisX.Remove(pair.begin); axisX.Remove(pair.end);
                axisY.Remove(pair.begin); axisY.Remove(pair.end);
                axisZ.Remove(pair.begin); axisZ.Remove(pair.end);
            }
            colliderPair.Remove(other);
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
    }
}
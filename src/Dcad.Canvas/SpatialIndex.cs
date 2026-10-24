// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;

namespace Dcad.Canvas;

/// <summary>
/// R-tree over item bounds: hit-test, visible-set query, snap candidates.
/// See docs/03-architecture.md section 4.
/// </summary>
public sealed class SpatialIndex<T>
{
    private const int MaxEntriesPerNode = 8;

    private sealed class Node
    {
        public Rect2 Bounds;
        public List<Node>? Children;
        public List<(Rect2 Bounds, T Value)>? Leaves;
        public bool HasBounds;

        public bool IsLeaf => Leaves is not null;

        public void Grow(Rect2 bounds)
        {
            Bounds = HasBounds ? Bounds.Union(bounds) : bounds;
            HasBounds = true;
        }
    }

    private Node _root = new() { Leaves = [] };

    public int Count { get; private set; }

    public void Insert(Rect2 bounds, T value)
    {
        Count++;

        // Walk root-to-leaf, growing every ancestor's bounds on the way down (O(depth), not O(n)).
        var path = new List<Node> { _root };
        var node = _root;
        while (!node.IsLeaf)
        {
            node = ChooseChild(node, bounds);
            node.Grow(bounds);
            path.Add(node);
        }

        node.Grow(bounds);
        node.Leaves!.Add((bounds, value));

        if (node.Leaves.Count > MaxEntriesPerNode)
        {
            Split(path);
        }
    }

    public bool Remove(Rect2 bounds, T value)
    {
        var removed = RemoveFrom(_root, bounds, value);
        if (removed)
        {
            Count--;
            // Ancestor bounds are left conservative (not shrunk) on removal: correctness-first for v1
            // (docs/03-architecture.md section 3). Query/Nearest still only return exact leaf matches.
        }

        return removed;
    }

    /// <summary>Returns every stored value whose bounds intersect <paramref name="query"/>.</summary>
    public IEnumerable<T> Query(Rect2 query)
    {
        var results = new List<T>();
        QueryNode(_root, query, results);
        return results;
    }

    /// <summary>Returns the stored value closest to <paramref name="point"/>, or <c>default</c> if the index is empty.</summary>
    public T? Nearest(Point2 point)
    {
        var best = default(T);
        var bestDistance = double.PositiveInfinity;
        CollectNearest(_root, point, ref best, ref bestDistance);
        return best;
    }

    public void Clear()
    {
        _root = new Node { Leaves = [] };
        Count = 0;
    }

    private static Node ChooseChild(Node node, Rect2 bounds)
    {
        var children = node.Children!;
        var best = children[0];
        var bestEnlargement = EnlargementArea(best, bounds);
        for (var i = 1; i < children.Count; i++)
        {
            var candidate = children[i];
            var enlargement = EnlargementArea(candidate, bounds);
            if (enlargement < bestEnlargement)
            {
                best = candidate;
                bestEnlargement = enlargement;
            }
        }

        return best;
    }

    private static double EnlargementArea(Node existing, Rect2 added)
    {
        if (!existing.HasBounds)
        {
            return 0;
        }

        var union = existing.Bounds.Union(added);
        return union.Width * union.Height - existing.Bounds.Width * existing.Bounds.Height;
    }

    /// <summary>
    /// Orders <paramref name="items"/> by their centres along the axis on which the centres spread the most, so a split
    /// in the middle separates them in space. Splitting always along X made a vertical column of items (an ECU's pin
    /// column, a terminal strip) produce two nodes covering the same area, and queries then visited both.
    /// </summary>
    private static void SortAlongWidestAxis<TItem>(List<TItem> items, Func<TItem, Rect2> bounds)
    {
        double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
        foreach (var item in items)
        {
            var b = bounds(item);
            var x = (b.MinX + b.MaxX) / 2;
            var y = (b.MinY + b.MaxY) / 2;
            minX = Math.Min(minX, x);
            maxX = Math.Max(maxX, x);
            minY = Math.Min(minY, y);
            maxY = Math.Max(maxY, y);
        }

        if (maxX - minX >= maxY - minY)
        {
            items.Sort((a, b) => (bounds(a).MinX + bounds(a).MaxX).CompareTo(bounds(b).MinX + bounds(b).MaxX));
        }
        else
        {
            items.Sort((a, b) => (bounds(a).MinY + bounds(a).MaxY).CompareTo(bounds(b).MinY + bounds(b).MaxY));
        }
    }

    /// <summary>Splits the overflowing leaf at the end of <paramref name="path"/>, propagating internal-node splits upward as needed.</summary>
    private void Split(List<Node> path)
    {
        var index = path.Count - 1;
        var overflowing = path[index];

        while (true)
        {
            Node left, right;
            if (overflowing.IsLeaf)
            {
                var entries = overflowing.Leaves!;
                SortAlongWidestAxis(entries, e => e.Bounds);
                var mid = entries.Count / 2;
                left = new Node { Leaves = entries.GetRange(0, mid) };
                right = new Node { Leaves = entries.GetRange(mid, entries.Count - mid) };
                foreach (var (b, _) in left.Leaves) left.Grow(b);
                foreach (var (b, _) in right.Leaves) right.Grow(b);
            }
            else
            {
                var children = overflowing.Children!;
                SortAlongWidestAxis(children, c => c.Bounds);
                var mid = children.Count / 2;
                left = new Node { Children = children.GetRange(0, mid) };
                right = new Node { Children = children.GetRange(mid, children.Count - mid) };
                foreach (var c in left.Children) left.Grow(c.Bounds);
                foreach (var c in right.Children) right.Grow(c.Bounds);
            }

            if (index == 0)
            {
                _root = new Node { Children = [left, right] };
                _root.Grow(left.Bounds);
                _root.Grow(right.Bounds);
                return;
            }

            var parent = path[index - 1];
            var slot = parent.Children!.IndexOf(overflowing);
            parent.Children[slot] = left;
            parent.Children.Insert(slot + 1, right);

            if (parent.Children.Count <= MaxEntriesPerNode)
            {
                return;
            }

            overflowing = parent;
            index--;
        }
    }

    private static bool RemoveFrom(Node node, Rect2 bounds, T value)
    {
        if (node.IsLeaf)
        {
            var entries = node.Leaves!;
            for (var i = 0; i < entries.Count; i++)
            {
                if (entries[i].Bounds.Equals(bounds) && Equals(entries[i].Value, value))
                {
                    entries.RemoveAt(i);
                    return true;
                }
            }

            return false;
        }

        foreach (var child in node.Children!)
        {
            if (child.HasBounds && child.Bounds.Intersects(bounds) && RemoveFrom(child, bounds, value))
            {
                return true;
            }
        }

        return false;
    }

    private static void QueryNode(Node node, Rect2 query, List<T> results)
    {
        if (node.IsLeaf)
        {
            foreach (var (bounds, value) in node.Leaves!)
            {
                if (bounds.Intersects(query))
                {
                    results.Add(value);
                }
            }

            return;
        }

        foreach (var child in node.Children!)
        {
            if (child.HasBounds && child.Bounds.Intersects(query))
            {
                QueryNode(child, query, results);
            }
        }
    }

    private static void CollectNearest(Node node, Point2 point, ref T? best, ref double bestDistance)
    {
        if (node.IsLeaf)
        {
            foreach (var (bounds, value) in node.Leaves!)
            {
                var distance = DistanceSquared(bounds, point);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = value;
                }
            }

            return;
        }

        foreach (var child in node.Children!)
        {
            if (child.HasBounds)
            {
                CollectNearest(child, point, ref best, ref bestDistance);
            }
        }
    }

    private static double DistanceSquared(Rect2 rect, Point2 point)
    {
        var dx = Math.Max(Math.Max(rect.MinX - point.X, 0), point.X - rect.MaxX);
        var dy = Math.Max(Math.Max(rect.MinY - point.Y, 0), point.Y - rect.MaxY);
        return dx * dx + dy * dy;
    }
}

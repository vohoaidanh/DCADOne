// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace Dcad.Core.Collections;

/// <summary>
/// Immutable list with structural equality, so records that contain it compare by content.
/// Supports collection expressions: <c>ValueList&lt;int&gt; list = [1, 2];</c>.
/// </summary>
[CollectionBuilder(typeof(ValueList), nameof(ValueList.Create))]
public sealed class ValueList<T> : IReadOnlyList<T>, IEquatable<ValueList<T>>
{
    private readonly ImmutableArray<T> _items;

    private ValueList(ImmutableArray<T> items) => _items = items;

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1000", Justification = "Same pattern as ImmutableArray<T>.Empty.")]
    public static ValueList<T> Empty { get; } = new(ImmutableArray<T>.Empty);

    public int Count => _items.Length;

    public T this[int index] => _items[index];

    public ValueList<T> Add(T item) => new(_items.Add(item));

    public ValueList<T> AddRange(IEnumerable<T> items) => Wrap(_items.AddRange(items));

    public ValueList<T> Remove(T item) => Wrap(_items.Remove(item));

    public ValueList<T> RemoveAll(Predicate<T> match)
    {
        var result = _items.RemoveAll(match);
        return result.Length == _items.Length ? this : Wrap(result);
    }

    public ValueList<T> SetItem(int index, T item) => new(_items.SetItem(index, item));

    /// <summary>Applies <paramref name="update"/> to every item; returns this instance if nothing changed.</summary>
    public ValueList<T> UpdateAll(Func<T, T> update)
    {
        ArgumentNullException.ThrowIfNull(update);
        ImmutableArray<T>.Builder? builder = null;
        for (var i = 0; i < _items.Length; i++)
        {
            var updated = update(_items[i]);
            if (EqualityComparer<T>.Default.Equals(updated, _items[i]))
            {
                continue;
            }

            builder ??= _items.ToBuilder();
            builder[i] = updated;
        }

        return builder is null ? this : Wrap(builder.ToImmutable());
    }

    public bool Contains(T item) => _items.Contains(item);

    public int IndexOf(T item) => _items.IndexOf(item);

    public ImmutableArray<T>.Enumerator GetEnumerator() => _items.GetEnumerator();

    IEnumerator<T> IEnumerable<T>.GetEnumerator() => ((IEnumerable<T>)_items).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable)_items).GetEnumerator();

    public bool Equals(ValueList<T>? other)
    {
        if (other is null || other.Count != Count)
        {
            return false;
        }

        if (ReferenceEquals(this, other))
        {
            return true;
        }

        var comparer = EqualityComparer<T>.Default;
        for (var i = 0; i < _items.Length; i++)
        {
            if (!comparer.Equals(_items[i], other._items[i]))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => Equals(obj as ValueList<T>);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var item in _items)
        {
            hash.Add(item);
        }

        return hash.ToHashCode();
    }

    public override string ToString() => "[" + string.Join(", ", _items) + "]";

    internal static ValueList<T> Wrap(ImmutableArray<T> items) => items.IsDefaultOrEmpty ? Empty : new(items);
}

/// <summary>Factory methods for <see cref="ValueList{T}"/>.</summary>
public static class ValueList
{
    public static ValueList<T> Create<T>(ReadOnlySpan<T> items) =>
        items.IsEmpty ? ValueList<T>.Empty : ValueList<T>.Wrap(ImmutableArray.Create(items));

    public static ValueList<T> From<T>(IEnumerable<T> items) => ValueList<T>.Wrap([.. items]);
}

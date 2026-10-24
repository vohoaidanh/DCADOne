// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace Dcad.Core.Collections;

/// <summary>
/// Immutable, key-sorted dictionary with structural equality. Enumeration order is deterministic
/// (ordinal for string keys), which keeps saved files and derived results stable.
/// </summary>
public sealed class ValueDictionary<TKey, TValue> : IReadOnlyDictionary<TKey, TValue>, IEquatable<ValueDictionary<TKey, TValue>>
    where TKey : notnull
{
    private readonly ImmutableSortedDictionary<TKey, TValue> _items;

    private ValueDictionary(ImmutableSortedDictionary<TKey, TValue> items) => _items = items;

    [SuppressMessage("Design", "CA1000", Justification = "Same pattern as ImmutableDictionary<TKey, TValue>.Empty.")]
    public static ValueDictionary<TKey, TValue> Empty { get; } =
        new(ImmutableSortedDictionary.Create<TKey, TValue>(KeyComparer.For<TKey>()));

    public int Count => _items.Count;

    public IEnumerable<TKey> Keys => _items.Keys;

    public IEnumerable<TValue> Values => _items.Values;

    public TValue this[TKey key] => _items[key];

    public bool ContainsKey(TKey key) => _items.ContainsKey(key);

    public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue value) => _items.TryGetValue(key, out value);

    /// <summary>Adds an entry; throws if the key already exists.</summary>
    public ValueDictionary<TKey, TValue> Add(TKey key, TValue value) =>
        _items.ContainsKey(key)
            ? throw new ArgumentException($"An item with the key '{key}' already exists.", nameof(key))
            : new(_items.Add(key, value));

    public ValueDictionary<TKey, TValue> SetItem(TKey key, TValue value) => new(_items.SetItem(key, value));

    /// <summary>Sets many entries at once (adding or replacing). Uses one builder, so each tree node is copied at most
    /// once for the whole batch instead of once per entry, as repeated <see cref="SetItem"/> calls would.</summary>
    public ValueDictionary<TKey, TValue> SetItems(IEnumerable<KeyValuePair<TKey, TValue>> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var builder = _items.ToBuilder();
        foreach (var (key, value) in items)
        {
            builder[key] = value;
        }

        return new(builder.ToImmutable());
    }

    public ValueDictionary<TKey, TValue> Remove(TKey key) => _items.ContainsKey(key) ? new(_items.Remove(key)) : this;

    public ValueDictionary<TKey, TValue> RemoveRange(IEnumerable<TKey> keys)
    {
        var result = _items.RemoveRange(keys);
        return result.Count == _items.Count ? this : new(result);
    }

    /// <summary>Replaces the value of an existing key.</summary>
    public ValueDictionary<TKey, TValue> Update(TKey key, Func<TValue, TValue> update)
    {
        ArgumentNullException.ThrowIfNull(update);
        return SetItem(key, update(_items[key]));
    }

    /// <summary>Applies <paramref name="update"/> to every value; unchanged values keep their identity.</summary>
    public ValueDictionary<TKey, TValue> UpdateAll(Func<TValue, TValue> update)
    {
        ArgumentNullException.ThrowIfNull(update);
        ImmutableSortedDictionary<TKey, TValue>.Builder? builder = null;
        foreach (var (key, value) in _items)
        {
            var updated = update(value);
            if (EqualityComparer<TValue>.Default.Equals(updated, value))
            {
                continue;
            }

            builder ??= _items.ToBuilder();
            builder[key] = updated;
        }

        return builder is null ? this : new(builder.ToImmutable());
    }

    /// <summary>Removes every entry matching <paramref name="match"/>.</summary>
    public ValueDictionary<TKey, TValue> RemoveWhere(Func<KeyValuePair<TKey, TValue>, bool> match)
    {
        ArgumentNullException.ThrowIfNull(match);
        var keys = _items.Where(match).Select(kv => kv.Key).ToList();
        return keys.Count == 0 ? this : new(_items.RemoveRange(keys));
    }

    public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator() => _items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public bool Equals(ValueDictionary<TKey, TValue>? other)
    {
        if (other is null || other.Count != Count)
        {
            return false;
        }

        if (ReferenceEquals(this, other) || ReferenceEquals(_items, other._items))
        {
            return true;
        }

        var keyComparer = EqualityComparer<TKey>.Default;
        var valueComparer = EqualityComparer<TValue>.Default;
        using var mine = _items.GetEnumerator();
        using var theirs = other._items.GetEnumerator();
        while (mine.MoveNext() && theirs.MoveNext())
        {
            if (!keyComparer.Equals(mine.Current.Key, theirs.Current.Key)
                || !valueComparer.Equals(mine.Current.Value, theirs.Current.Value))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => Equals(obj as ValueDictionary<TKey, TValue>);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var (key, value) in _items)
        {
            hash.Add(key);
            hash.Add(value);
        }

        return hash.ToHashCode();
    }

    public override string ToString() => "{" + string.Join(", ", _items.Select(kv => $"{kv.Key}: {kv.Value}")) + "}";

    internal static ValueDictionary<TKey, TValue> Wrap(ImmutableSortedDictionary<TKey, TValue> items) => new(items);
}

/// <summary>Factory methods for <see cref="ValueDictionary{TKey, TValue}"/>.</summary>
[SuppressMessage("Naming", "CA1711", Justification = "Factory companion of ValueDictionary<TKey, TValue>, like System.Collections.Immutable.ImmutableDictionary.")]
public static class ValueDictionary
{
    /// <summary>Creates a dictionary; throws on duplicate keys.</summary>
    public static ValueDictionary<TKey, TValue> Create<TKey, TValue>(IEnumerable<KeyValuePair<TKey, TValue>> items)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(items);
        var builder = ImmutableSortedDictionary.CreateBuilder<TKey, TValue>(KeyComparer.For<TKey>());
        foreach (var (key, value) in items)
        {
            if (builder.ContainsKey(key))
            {
                throw new ArgumentException($"An item with the key '{key}' already exists.", nameof(items));
            }

            builder.Add(key, value);
        }

        return ValueDictionary<TKey, TValue>.Wrap(builder.ToImmutable());
    }

    /// <summary>Creates a dictionary keyed by <paramref name="keySelector"/>; throws on duplicate keys.</summary>
    public static ValueDictionary<TKey, TValue> FromValues<TKey, TValue>(IEnumerable<TValue> values, Func<TValue, TKey> keySelector)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(keySelector);
        return Create(values.Select(v => new KeyValuePair<TKey, TValue>(keySelector(v), v)));
    }
}

// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Tests;

public sealed class ValueCollectionsTests
{
    private sealed record Holder(ValueList<int> Items, ValueDictionary<string, int> Map);

    [Fact]
    public void RecordsContainingValueCollections_CompareByContent()
    {
        var a = new Holder([1, 2], ValueDictionary.Create([new KeyValuePair<string, int>("x", 1)]));
        var b = new Holder(ValueList.From([1, 2]), ValueDictionary<string, int>.Empty.Add("x", 1));

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, b with { Items = [2, 1] });
    }

    [Fact]
    public void ValueList_OperationsReturnNewInstances()
    {
        ValueList<int> list = [1, 2, 3];

        Assert.Equal([1, 2, 3, 4], list.Add(4));
        Assert.Equal([1, 3], list.Remove(2));
        Assert.Equal([1, 9, 3], list.SetItem(1, 9));
        Assert.Equal([1, 2, 3, 4, 5], list.AddRange([4, 5]));
        Assert.Equal([1, 3], list.RemoveAll(i => i == 2));
        Assert.Same(list, list.RemoveAll(i => i > 10));
        Assert.Same(list, list.UpdateAll(i => i));
        Assert.Equal([2, 4, 6], list.UpdateAll(i => i * 2));
        Assert.True(list.Contains(2));
        Assert.Equal(2, list.IndexOf(3));
        Assert.Equal(3, list[2]);
        Assert.Equal("[1, 2, 3]", list.ToString());
        Assert.Equal(6, list.Sum());
        Assert.Same(ValueList<int>.Empty, ValueList.Create<int>([]));
        Assert.False(list.Equals(null));
        Assert.False(list.Equals((object)"other"));
        Assert.True(list.Equals((object)ValueList.From([1, 2, 3])));
        Assert.Empty(ValueList.From<int>([]).Remove(1));
    }

    [Fact]
    public void ValueDictionary_SortsStringKeysOrdinally()
    {
        var map = ValueDictionary.Create([
            new KeyValuePair<string, int>("b", 2),
            new KeyValuePair<string, int>("B", 1),
            new KeyValuePair<string, int>("a", 3),
        ]);

        Assert.Equal(["B", "a", "b"], map.Keys.ToArray());
        Assert.Equal([1, 3, 2], map.Values.ToArray());
    }

    [Fact]
    public void ValueDictionary_SetItems_AddsAndReplaces_LikeRepeatedSetItem()
    {
        var map = ValueDictionary.FromValues(["one", "three"], s => s.Length);
        KeyValuePair<int, string>[] changes = [new(3, "uno"), new(4, "four"), new(3, "tres")];

        var batched = map.SetItems(changes);
        var oneByOne = changes.Aggregate(map, (m, c) => m.SetItem(c.Key, c.Value));

        Assert.Equal(oneByOne, batched);
        Assert.Equal("tres", batched[3]);
        Assert.Equal(3, batched.Count);
        Assert.Equal("one", map[3]); // the original is unchanged
        Assert.Equal(map, map.SetItems([]));
    }

    [Fact]
    public void ValueDictionary_Operations()
    {
        var map = ValueDictionary.FromValues(["one", "three"], s => s.Length);

        Assert.Equal(2, map.Count);
        Assert.Equal("one", map[3]);
        Assert.True(map.ContainsKey(5));
        Assert.True(map.TryGetValue(5, out var value) && value == "three");
        Assert.Same(map, map.Remove(42));
        Assert.Same(map, map.RemoveRange([42]));
        Assert.Single(map.RemoveRange([3]));
        Assert.Equal("ONE", map.Update(3, s => s.ToUpperInvariant())[3]);
        Assert.Same(map, map.UpdateAll(s => s));
        Assert.Equal("ONE", map.UpdateAll(s => s.Length == 3 ? s.ToUpperInvariant() : s)[3]);
        Assert.Same(map, map.RemoveWhere(kv => kv.Key > 10));
        Assert.Single(map.RemoveWhere(kv => kv.Key == 3));
        Assert.Throws<ArgumentException>(() => map.Add(3, "dup"));
        Assert.Throws<ArgumentException>(() => map.Add(3, "one"));
        Assert.Throws<ArgumentException>(() => ValueDictionary.FromValues(["same", "same"], s => s));
        Assert.Equal("{3: one, 5: three}", map.ToString());
        Assert.Equal(2, map.ToList().Count);
        Assert.False(map.Equals(null));
        Assert.False(map.Equals(map.SetItem(3, "uno")));
        Assert.True(map.Equals((object)ValueDictionary.FromValues(["one", "three"], s => s.Length)));
        Assert.Throws<ArgumentException>(() => ValueDictionary.FromValues(["a", "b"], _ => 1));
    }
}

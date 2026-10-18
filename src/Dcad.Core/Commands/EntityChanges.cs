// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Commands;

/// <summary>Ids added, removed and modified in one entity collection.</summary>
public sealed record EntityChanges<TId>(ValueList<TId> Added, ValueList<TId> Removed, ValueList<TId> Modified)
    where TId : notnull
{
    public bool IsEmpty => Added.Count == 0 && Removed.Count == 0 && Modified.Count == 0;

    internal static EntityChanges<TId> Compute<TValue>(ValueDictionary<TId, TValue> before, ValueDictionary<TId, TValue> after)
    {
        if (ReferenceEquals(before, after))
        {
            return new([], [], []);
        }

        var added = new List<TId>();
        var modified = new List<TId>();
        foreach (var (id, value) in after)
        {
            if (!before.TryGetValue(id, out var old))
            {
                added.Add(id);
            }
            else if (!ReferenceEquals(old, value) && !EqualityComparer<TValue>.Default.Equals(old, value))
            {
                modified.Add(id);
            }
        }

        var removed = before.Keys.Where(id => !after.ContainsKey(id)).ToList();
        return new(ValueList.From(added), ValueList.From(removed), ValueList.From(modified));
    }
}

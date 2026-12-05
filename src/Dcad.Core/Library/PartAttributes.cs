// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Library;

/// <summary>
/// CR-19: what an attribute of a part is - the library definition of its key (one for the part's category first), else the
/// part's own (<see cref="Part.OwnAttributes"/>), else a standard one (<see cref="StandardAttributes"/>), else none (a free
/// text) - and how its value reads. The standard ones keep a project readable where its libraries are not installed.
/// </summary>
public static class PartAttributes
{
    public static AttributeDef? DefinitionOf(Part part, IEnumerable<AttributeDef> library, string key)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(library);
        AttributeDef? any = null;
        foreach (var def in library)
        {
            if (def.Key != key)
            {
                continue;
            }

            if (def.AppliesTo(part.Category))
            {
                return def;
            }

            any ??= def;
        }

        return any ?? part.OwnAttributes.FirstOrDefault(d => d.Key == key) ?? StandardAttributes.Find(key);
    }

    /// <summary>
    /// The keys of the part, in the order a form lists them: the library definitions of its category, then its own
    /// definitions, then any other key it has a value for.
    /// </summary>
    public static IReadOnlyList<string> Keys(Part part, IEnumerable<AttributeDef> library)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(library);
        var keys = new List<string>();
        void Add(string key)
        {
            if (!keys.Contains(key))
            {
                keys.Add(key);
            }
        }

        foreach (var def in library.Where(d => d.AppliesTo(part.Category)))
        {
            Add(def.Key);
        }

        foreach (var def in part.OwnAttributes)
        {
            Add(def.Key);
        }

        foreach (var key in part.Attributes.Keys.Order(StringComparer.Ordinal))
        {
            Add(key);
        }

        return keys;
    }

    /// <summary>The name of <paramref name="key"/> in <paramref name="language"/>; the key itself when no definition names it.</summary>
    public static string NameOf(Part part, IEnumerable<AttributeDef> library, string key, string language) =>
        DefinitionOf(part, library, key)?.NameIn(language) ?? key;

    /// <summary>
    /// ADR 0023 §4: the part's stored value of <paramref name="key"/> (base-unit numbers, CR-19); null when it has none. Read a
    /// part's values here or through <see cref="ValueOf"/>, never from <see cref="Part.Attributes"/> directly.
    /// </summary>
    public static string? Stored(Part part, string key)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.Attributes.TryGetValue(key, out var stored) && stored.Length > 0 ? stored : null;
    }

    /// <summary>Every stored value of the part (a search looks in them).</summary>
    public static IEnumerable<string> StoredValues(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.Attributes.Values;
    }

    /// <summary>The part's value of <paramref name="key"/> as shown (<c>20 mA</c>) - in the unit <paramref name="settings"/>
    /// give its quantity (CR-24); empty when it has none.</summary>
    public static string ValueOf(Part part, IEnumerable<AttributeDef> library, string key, ProjectSettings? settings = null)
    {
        ArgumentNullException.ThrowIfNull(part);
        if (!part.Attributes.TryGetValue(key, out var stored) || stored.Length == 0)
        {
            return string.Empty;
        }

        return DefinitionOf(part, library, key) is { } definition
            ? definition.FormatValue(stored, settings is not null && definition.QuantityOf() is { } quantity ? DisplayUnits.For(settings, quantity) : null)
            : stored;
    }
}

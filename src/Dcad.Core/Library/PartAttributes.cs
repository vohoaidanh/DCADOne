// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Library;

/// <summary>
/// CR-19, ADR 0023 §8: what an attribute of a part is - the library definition of its key, else the part's own
/// (<see cref="Part.FreeProperties"/>), else a standard one (<see cref="StandardAttributes"/>), else none (a free text) - which
/// fields a part has (its group's and its blocks') and how a value reads. The standard ones keep a project readable where its
/// libraries are not installed.
/// </summary>
public static class PartAttributes
{
    public static AttributeDef? DefinitionOf(Part part, IEnumerable<AttributeDef> library, string key)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(library);
        return library.FirstOrDefault(d => d.Key == key) ?? part.FreeProperties.FirstOrDefault(d => d.Key == key) ?? StandardAttributes.Find(key);
    }

    /// <summary>
    /// ADR 0023 §8: the part's fields, each once - its group's (the whole item, parents first), then the fields of its blocks
    /// (the blocks its group starts with while it has no functions).
    /// </summary>
    public static IReadOnlyList<string> FieldsOf(Part part, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(catalog);
        var blocks = part.Functions.Count > 0
            ? part.Functions.Select(f => f.Type)
            : ProductGroups.Path(catalog, part.Group).LastOrDefault(g => g.Functions.Count > 0)?.Functions ?? [];
        return
        [
            .. ProductGroups.PropertiesOf(catalog, part.Group)
                .Concat(blocks.Distinct().SelectMany(id => FunctionTypes.Find(catalog, id)?.Properties ?? []))
                .Distinct(StringComparer.Ordinal),
        ];
    }

    /// <summary>The definitions in <paramref name="library"/> of the part's fields (<see cref="FieldsOf"/>), in that order.</summary>
    public static IReadOnlyList<AttributeDef> DefinitionsOf(Part part, IPartCatalog catalog, IEnumerable<AttributeDef> library)
    {
        ArgumentNullException.ThrowIfNull(library);
        var defs = library.ToList();
        return [.. FieldsOf(part, catalog).Select(key => defs.FirstOrDefault(d => d.Key == key)).OfType<AttributeDef>()];
    }

    /// <summary>
    /// The keys of the part, in the order a form lists them: its fields (<see cref="FieldsOf"/>), then its own definitions,
    /// then any other key it has a value for.
    /// </summary>
    public static IReadOnlyList<string> Keys(Part part, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(catalog);
        return
        [
            .. FieldsOf(part, catalog)
                .Concat(part.FreeProperties.Select(d => d.Key))
                .Concat(part.Properties.Keys.Order(StringComparer.Ordinal))
                .Concat(part.Functions.SelectMany(f => f.Values.Keys).Order(StringComparer.Ordinal))
                .Distinct(StringComparer.Ordinal),
        ];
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
        if (part.Properties.TryGetValue(key, out var stored) && stored.Length > 0)
        {
            return stored;
        }

        // ADR 0023 §8: a piece's value (a coil's voltage) lives on its function; the part's value is its first piece's.
        return part.Functions.Select(f => f.Values.GetValueOrDefault(key)).FirstOrDefault(v => v is { Length: > 0 });
    }

    /// <summary>
    /// P9: the part with <paramref name="key"/> stored as <paramref name="value"/> (as kept, base units; empty removes it) where
    /// <see cref="Stored"/> reads it - on the first function whose block has the field (a coil's voltage), else on the part
    /// (its group's fields and any other key).
    /// </summary>
    public static Part WithValue(Part part, IPartCatalog catalog, string key, string value)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);
        var groupField = ProductGroups.PropertiesOf(catalog, part.Group).Contains(key);
        var functions = PartFunctions.Of(part, catalog);
        var at = groupField ? -1 : functions.ToList().FindIndex(f => f.Values.ContainsKey(key) || (FunctionTypes.Find(catalog, f.Type)?.Properties.Contains(key) ?? false));
        if (at < 0)
        {
            return part with { Properties = value.Length == 0 ? part.Properties.Remove(key) : part.Properties.SetItem(key, value) };
        }

        // A one-block part keeps its values on the part (its function is not stored); its value changes there.
        if (part.Functions.Count == 0)
        {
            return part with { Properties = value.Length == 0 ? part.Properties.Remove(key) : part.Properties.SetItem(key, value) };
        }

        var function = functions[at];
        var changed = function with { Values = value.Length == 0 ? function.Values.Remove(key) : function.Values.SetItem(key, value) };
        return part with
        {
            Properties = part.Properties.Remove(key),
            Functions = [.. functions.Select((f, i) => i == at ? changed : f)],
        };
    }

    /// <summary>The fields the part defines itself (CR-19), in their order.</summary>
    public static IReadOnlyList<AttributeDef> OwnDefinitions(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.FreeProperties;
    }

    /// <summary>CR-19, P9: the part with a field of its own (<paramref name="definition"/>, replacing one of the same key) set
    /// to <paramref name="value"/> as kept.</summary>
    public static Part WithOwnField(Part part, AttributeDef definition, string value)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(value);
        return part with
        {
            FreeProperties = [.. part.FreeProperties.Where(d => d.Key != definition.Key), definition],
            Properties = part.Properties.SetItem(definition.Key, value),
        };
    }

    /// <summary>CR-19, P9: the part without <paramref name="key"/> - its value, its own definition and its text on the page.</summary>
    public static Part WithoutField(Part part, string key)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(key);
        return part with
        {
            Properties = part.Properties.Remove(key),
            FreeProperties = [.. part.FreeProperties.Where(d => d.Key != key)],
            ShownTexts = [.. part.ShownTexts.Where(f => f != Model.TextField.Attribute(key))],
        };
    }

    /// <summary>Every stored value of the part, its pieces' included (a search looks in them).</summary>
    public static IEnumerable<string> StoredValues(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.Properties.Values.Concat(part.Functions.SelectMany(f => f.Values.Values));
    }

    /// <summary>The part's value of <paramref name="key"/> as shown (<c>20 mA</c>) - in the unit <paramref name="settings"/>
    /// give its quantity (CR-24); empty when it has none.</summary>
    public static string ValueOf(Part part, IEnumerable<AttributeDef> library, string key, ProjectSettings? settings = null)
    {
        ArgumentNullException.ThrowIfNull(part);
        if (Stored(part, key) is not { } stored)
        {
            return string.Empty;
        }

        return DefinitionOf(part, library, key) is { } definition
            ? definition.FormatValue(stored, settings is not null && definition.QuantityOf() is { } quantity ? DisplayUnits.For(settings, quantity) : null)
            : stored;
    }
}

// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Validation;

namespace Dcad.Core.Library;

/// <summary>
/// ADR 0023 §2: what kind of thing a part is, which decides the sections it has - an open value: <c>device</c>,
/// <c>housing</c>, <c>terminal</c>, <c>seal</c>, <c>wire</c>, <c>cable</c>, <c>accessory</c>; a plugin adds its own
/// (<c>panel.enclosure</c>).
/// </summary>
public readonly record struct PartKind
{
    private readonly string? _value;

    private PartKind(string value) => _value = value;

    public static PartKind Device { get; } = new("device");

    public static PartKind Housing { get; } = new("housing");

    public static PartKind Terminal { get; } = new("terminal");

    public static PartKind Seal { get; } = new("seal");

    public static PartKind Wire { get; } = new("wire");

    public static PartKind Cable { get; } = new("cable");

    public static PartKind Accessory { get; } = new("accessory");

    public static IReadOnlyList<PartKind> Known { get; } = [Device, Housing, Terminal, Seal, Wire, Cable, Accessory];

    public string Value => _value ?? string.Empty;

    public static PartKind Parse(string text) =>
        TryParse(text, out var kind) ? kind : throw new FormatException($"'{text}' is not a valid part kind.");

    public static bool TryParse(string? text, out PartKind kind)
    {
        kind = default;
        if (string.IsNullOrEmpty(text) || !char.IsAsciiLetterLower(text[0])
            || !text.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '.' or '-'))
        {
            return false;
        }

        kind = new PartKind(text);
        return true;
    }

    public override string ToString() => Value;
}

/// <summary>
/// ADR 0023 §2: a class of parts (EPLAN's product group) - library data in <c>library/product-groups.json</c>. A group may
/// leave its kind, tag prefix and starting functions to its parent; its technical-data fields add to the parent's.
/// </summary>
public sealed record ProductGroup
{
    public required PartCategory Id { get; init; }

    public PartCategory? Parent { get; init; }

    public ValueDictionary<string, string> Names { get; init; } = ValueDictionary<string, string>.Empty;

    public PartKind? Kind { get; init; }

    public string? TagPrefix { get; init; }

    /// <summary>The technical-data fields of the group's parts, by property id (<c>coilVoltage</c>).</summary>
    public ValueList<string> Properties { get; init; } = [];

    /// <summary>The functions a new part of the group starts with.</summary>
    public ValueList<FunctionTypeId> Functions { get; init; } = [];

    public ValueDictionary<string, string> Ext { get; init; } = ValueDictionary<string, string>.Empty;

    public string NameIn(string language) =>
        Names.TryGetValue(language, out var name) && name.Length > 0 ? name
        : Names.TryGetValue("en", out var english) && english.Length > 0 ? english
        : Id.Value;
}

/// <summary>ADR 0023 §4: the one place that reads product groups and what a group takes from its parents.</summary>
public static class ProductGroups
{
    public static ProductGroup? Find(IPartCatalog catalog, PartCategory id)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.ProductGroups.FirstOrDefault(g => g.Id == id);
    }

    /// <summary>The group and its parents, the root first; a parent loop stops at the first group seen again.</summary>
    public static IReadOnlyList<ProductGroup> Path(IPartCatalog catalog, PartCategory id)
    {
        var path = new List<ProductGroup>();
        var seen = new HashSet<PartCategory>();
        for (var group = Find(catalog, id); group is not null && seen.Add(group.Id); group = group.Parent is { } parent ? Find(catalog, parent) : null)
        {
            path.Insert(0, group);
        }

        return path;
    }

    public static PartKind? KindOf(IPartCatalog catalog, PartCategory id) => Path(catalog, id).LastOrDefault(g => g.Kind is not null)?.Kind;

    public static string? TagPrefixOf(IPartCatalog catalog, PartCategory id) => Path(catalog, id).LastOrDefault(g => g.TagPrefix is not null)?.TagPrefix;

    /// <summary>The technical-data fields of the group: its parents' first, then its own, each once.</summary>
    public static IReadOnlyList<string> PropertiesOf(IPartCatalog catalog, PartCategory id) =>
        [.. Path(catalog, id).SelectMany(g => g.Properties).Distinct(StringComparer.Ordinal)];

    /// <summary>The functions a new part of the group starts with: the nearest group that names some.</summary>
    public static IReadOnlyList<FunctionTypeId> FunctionsOf(IPartCatalog catalog, PartCategory id) =>
        Path(catalog, id).LastOrDefault(g => g.Functions.Count > 0)?.Functions ?? [];

    /// <summary>What is wrong with the catalog's groups: an id twice, a missing parent, a parent loop, a root with no kind.</summary>
    public static IReadOnlyList<ValidationError> Validate(IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var errors = new List<ValidationError>();
        var groups = catalog.ProductGroups;
        foreach (var twice in groups.GroupBy(g => g.Id).Where(g => g.Count() > 1))
        {
            errors.Add(new("GROUP_DUPLICATE", $"Product group '{twice.Key}' is defined more than once.", $"group:{twice.Key}"));
        }

        foreach (var group in groups)
        {
            var subject = $"group:{group.Id}";
            if (group.Parent is { } parent && Find(catalog, parent) is null)
            {
                errors.Add(new("GROUP_PARENT_MISSING", $"Product group '{group.Id}' names a parent '{parent}' that does not exist.", subject));
            }

            var path = Path(catalog, group.Id);
            if (path[0].Parent is { } loopParent && Find(catalog, loopParent) is not null)
            {
                errors.Add(new("GROUP_PARENT_LOOP", $"Product group '{group.Id}' is its own parent through '{loopParent}'.", subject));
            }
            else if (path.All(g => g.Kind is null))
            {
                errors.Add(new("GROUP_KIND_MISSING", $"Product group '{group.Id}' and its parents give no kind (device, housing, …).", subject));
            }
        }

        return errors;
    }
}

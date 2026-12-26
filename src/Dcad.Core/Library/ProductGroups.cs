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
/// ADR 0023 §2: a class of parts (EPLAN's product group) - library data in <c>library/product-groups.json</c>. Its parent is
/// the group whose id is its path less the last segment; a group may leave its kind, tag prefix and starting functions to
/// its parents, and its technical-data fields add to theirs.
/// </summary>
public sealed record ProductGroup
{
    public required ProductGroupId Id { get; init; }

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
        : Id.Name;
}

/// <summary>ADR 0023 §4: the one place that reads product groups and what a group takes from its parents.</summary>
public static class ProductGroups
{
    public static ProductGroup? Find(IPartCatalog catalog, ProductGroupId id)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.ProductGroups.FirstOrDefault(g => g.Id == id);
    }

    /// <summary>The groups on the way to <paramref name="id"/> that the catalog has, the domain first.</summary>
    public static IReadOnlyList<ProductGroup> Path(IPartCatalog catalog, ProductGroupId id)
    {
        var path = new List<ProductGroup>();
        for (ProductGroupId? at = id; at is { } step; at = step.Parent)
        {
            if (Find(catalog, step) is { } group)
            {
                path.Insert(0, group);
            }
        }

        return path;
    }

    /// <summary>The group's name in <paramref name="language"/>, else its last segment.</summary>
    public static string NameOf(IPartCatalog catalog, ProductGroupId id, string language) =>
        Find(catalog, id)?.NameIn(language) ?? id.Name;

    public static PartKind? KindOf(IPartCatalog catalog, ProductGroupId id) => Path(catalog, id).LastOrDefault(g => g.Kind is not null)?.Kind;

    public static string? TagPrefixOf(IPartCatalog catalog, ProductGroupId id) => Path(catalog, id).LastOrDefault(g => g.TagPrefix is not null)?.TagPrefix;

    /// <summary>The technical-data fields of the group: its parents' first, then its own, each once.</summary>
    public static IReadOnlyList<string> PropertiesOf(IPartCatalog catalog, ProductGroupId id) =>
        [.. Path(catalog, id).SelectMany(g => g.Properties).Distinct(StringComparer.Ordinal)];

    /// <summary>The functions a new part of <paramref name="id"/> starts with: the nearest group on its path that names some.</summary>
    public static IReadOnlyList<FunctionTypeId> StartingFunctionsOf(IPartCatalog catalog, ProductGroupId id) =>
        Path(catalog, id).LastOrDefault(g => g.Functions.Count > 0)?.Functions ?? [];

    /// <summary>
    /// P9 (EPLAN's "new part in a product group"): a part of <paramref name="group"/> with its starting functions, each point of
    /// each block a pin of one port <c>P</c> numbered 1…n in order (a dynamic block its least points); no values yet.
    /// </summary>
    public static Part NewPart(IPartCatalog catalog, ProductGroupId group, PartId id, string maker, string mpn)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(maker);
        ArgumentNullException.ThrowIfNull(mpn);
        var pins = new List<PinDef>();
        var functions = new List<PartFunction>();
        PortKind? connection = null; // CR-54: a new battery starts with studs, a new relay with blades
        foreach (var type in StartingFunctionsOf(catalog, group))
        {
            var block = FunctionTypes.Find(catalog, type);
            connection ??= block?.Connection;
            var points = block?.PointNames(block.MinPoints ?? 0) ?? [];
            var map = new List<KeyValuePair<string, LocalPinRef>>();
            foreach (var point in points)
            {
                var pin = (pins.Count + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                pins.Add(new PinDef { Id = pin });
                map.Add(new(point, new LocalPinRef("P", pin)));
            }

            functions.Add(new PartFunction
            {
                Id = $"f{functions.Count + 1}",
                Type = type,
                Name = block?.NameIn("en") ?? type.Id,
                Points = ValueDictionary.Create(map),
            });
        }

        return new Part
        {
            Id = id,
            Manufacturer = maker.Trim(),
            Mpn = mpn.Trim(),
            Group = group,
            Provenance = new Provenance("manual"),
            ConnectionPoints = pins.Count == 0 ? [] : [new PortDef { Id = "P", Kind = connection ?? PortKind.Connector, Pins = [.. pins] }],
            Functions = [.. functions],
        };
    }

    /// <summary>
    /// ADR 0023 §8: the group a new part made of <paramref name="block"/> starts in - the shallowest group whose starting
    /// functions list it (catalog order breaks a tie), else the one the block names (<see cref="FunctionDefinition.StartsIn"/>); null when
    /// nothing says.
    /// </summary>
    public static ProductGroupId? StartingWith(IPartCatalog catalog, FunctionTypeId block)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.ProductGroups.Where(g => g.Functions.Contains(block)).OrderBy(g => g.Id.Value.Count(c => c == '/')).FirstOrDefault()?.Id
            ?? catalog.FunctionTypes.FirstOrDefault(t => t.Id == block)?.StartsIn;
    }

    /// <summary>What is wrong with the catalog's groups: an id twice, a missing parent, a group with no kind on its path.</summary>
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
            if (group.Id.Parent is { } parent && Find(catalog, parent) is null)
            {
                errors.Add(new("GROUP_PARENT_MISSING", $"Product group '{group.Id}' has no parent group '{parent}'.", subject));
            }

            if (Path(catalog, group.Id).All(g => g.Kind is null))
            {
                errors.Add(new("GROUP_KIND_MISSING", $"Product group '{group.Id}' and its parents give no kind (device, housing, …).", subject));
            }
        }

        return errors;
    }
}

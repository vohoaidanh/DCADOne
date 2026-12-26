// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Dcad.Core.Collections;
using Dcad.Core.Model;
using Dcad.Core.Validation;

namespace Dcad.Core.Library;

/// <summary>A link between two connection points of a function block, by the points' names (ADR 0023 §8).</summary>
public sealed record FunctionLink(string A, string B, InternalLinkKind Kind);

/// <summary>
/// ADR 0023 §2, §8: a function type, the function block - what one piece of a device means (EPLAN's function definition):
/// its connection points with their standard names, how they are linked, its technical-data fields, whether it is the main
/// piece of its device and which I/O channel it is. Library data (<c>library/functions/&lt;namespace&gt;.json</c>); a symbol
/// draws one, a part lists the ones it is made of with their values.
/// </summary>
public sealed record FunctionDefinition
{
    public required FunctionTypeId Id { get; init; }

    /// <summary>The name by language code (<c>en</c>, <c>vi</c>).</summary>
    public ValueDictionary<string, string> Names { get; init; } = ValueDictionary<string, string>.Empty;

    /// <summary>The connection points in order, by their default names; empty for a dynamic type.</summary>
    public ValueList<string> Points { get; init; } = [];

    /// <summary>Points a function of this type may leave out (an alternator's D+, an I/O block's spare channels).</summary>
    public ValueList<string> Optional { get; init; } = [];

    /// <summary>Set for a dynamic type (a splice, a black box): any number of points from this many, named 1…n.</summary>
    public int? MinPoints { get; init; }

    /// <summary>The links of a fixed type, by point name.</summary>
    public ValueList<FunctionLink> Links { get; init; } = [];

    /// <summary>The block's technical-data fields, by property id (<c>coilVoltage</c>); a part function's values fill them.</summary>
    public ValueList<string> Properties { get; init; } = [];

    /// <summary>Every point is shorted to the first (a splice, a ground point).</summary>
    public bool ShortAll { get; init; }

    /// <summary>The main piece of its device (a coil), whose place the auxiliary pieces (contacts) refer to.</summary>
    public bool Main { get; init; }

    /// <summary>It supplies current (a battery, an alternator): what stands behind it in a net is fed from here (ELEC005).</summary>
    public bool Source { get; init; }

    /// <summary>The product group a part or a device made of this type starts in, for a type no group names among its starting
    /// functions (an NC contact: a new relay starts with a changeover, yet what it starts is a relay) -
    /// <see cref="ProductGroups.StartingWith"/> asks it.</summary>
    public ProductGroupId? StartsIn { get; init; }

    /// <summary>CR-54: what a wire lands on at a device of this type that has no part yet (a battery's studs, a fuse's blades);
    /// null = a connector. A part says it itself, by its ports (<see cref="PortDef.Kind"/>).</summary>
    public PortKind? Connection { get; init; }

    /// <summary>The I/O channel kind this type is (ADR 0015); null for any other piece.</summary>
    public IoKind? Io { get; init; }

    /// <summary>Plugin extension data keyed by <c>pluginId.type</c> (ADR 0013).</summary>
    public ValueDictionary<string, string> Ext { get; init; } = ValueDictionary<string, string>.Empty;

    public bool IsDynamic => MinPoints is not null;

    /// <summary>
    /// True when a piece with these points is of this type: points are matched by name (a symbol's pin ids, a part function's
    /// keys) - every required point present, none unknown; a dynamic type takes any.
    /// </summary>
    public bool Accepts(IEnumerable<string> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        var given = points.ToHashSet(StringComparer.Ordinal);
        return IsDynamic
            ? given.Count >= MinPoints
            : given.IsSubsetOf(Points) && Points.Where(p => !Optional.Contains(p)).All(given.Contains);
    }

    /// <summary>The default names of <paramref name="count"/> points: the type's own, or 1…n for a dynamic type.</summary>
    public IReadOnlyList<string> PointNames(int count) =>
        IsDynamic ? [.. Enumerable.Range(1, Math.Max(0, count)).Select(i => i.ToString(CultureInfo.InvariantCulture))] : Points;

    /// <summary>
    /// The links of a function of this type that has <paramref name="points"/> (by name): every point shorted to the first,
    /// or the type's links between two points the function has.
    /// </summary>
    public IReadOnlyList<FunctionLink> LinksFor(IReadOnlyList<string> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        return ShortAll ? [.. points.Skip(1).Select(p => new FunctionLink(points[0], p, InternalLinkKind.Short))]
            : [.. Links.Where(l => points.Contains(l.A) && points.Contains(l.B))];
    }

    public string NameIn(string language) =>
        Names.TryGetValue(language, out var name) && name.Length > 0 ? name
        : Names.TryGetValue("en", out var english) && english.Length > 0 ? english
        : Id.Id;
}

/// <summary>
/// ADR 0023 §4: the one place that says what a function type is - the project's copies
/// (<see cref="ProjectDocument.LocalFunctionTypes"/>), the catalog's, then the few types Core itself needs (<see cref="BuiltIn"/>);
/// every other type is library data.
/// </summary>
public static class FunctionTypes
{
    public static FunctionTypeId Splice { get; } = FunctionTypeId.Parse("dcad/splice");

    public static FunctionTypeId GroundPoint { get; } = FunctionTypeId.Parse("dcad/ground-point");

    public static FunctionTypeId InlineConnector { get; } = FunctionTypeId.Parse("dcad/inline-connector");

    public static FunctionTypeId BlackBox { get; } = FunctionTypeId.Parse("dcad/black-box");

    /// <summary>
    /// ADR 0023 §2, §8: every function of <paramref name="part"/> has a type <paramref name="find"/> or the built-ins know,
    /// names only points that type accepts, has values only for the block's fields - a number one in its base unit when
    /// <paramref name="definitions"/> say the field is a number (CR-19) - and alternatives that take the same points; the
    /// part's own links repeat no link a block gives.
    /// </summary>
    public static IReadOnlyList<ValidationError> CheckPart(Part part, Func<FunctionTypeId, FunctionDefinition?> find, IEnumerable<AttributeDef>? definitions = null)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(find);
        var errors = new List<ValidationError>();
        foreach (var function in part.Functions)
        {
            if ((find(function.Type) ?? BuiltIn.FirstOrDefault(t => t.Id == function.Type)) is not { } type)
            {
                errors.Add(new("PART_FUNCTION_TYPE_UNKNOWN", $"Function '{function.Id}' is of unknown type '{function.Type}'.", $"part:{part.Id}"));
                continue;
            }

            if (!type.Accepts(function.Points.Keys))
            {
                errors.Add(new("PART_FUNCTION_POINTS_TYPE", $"Function '{function.Id}' names points ({string.Join(", ", function.Points.Keys)}) that type '{type.Id}' does not take.", $"part:{part.Id}"));
            }

            CheckValues(part, function, type, definitions ?? [], errors);
            foreach (var alternative in function.Alternatives)
            {
                if ((find(alternative) ?? BuiltIn.FirstOrDefault(t => t.Id == alternative)) is not { } other)
                {
                    errors.Add(new("PART_FUNCTION_TYPE_UNKNOWN", $"Function '{function.Id}' has unknown alternative '{alternative}'.", $"part:{part.Id}"));
                }
                else if (!other.Accepts(function.Points.Keys))
                {
                    errors.Add(new("PART_FUNCTION_ALTERNATIVE_POINTS", $"Function '{function.Id}' may be a '{alternative}', which does not take its points ({string.Join(", ", function.Points.Keys)}).", $"part:{part.Id}"));
                }
            }
        }

        // ADR 0023 §8: the part's own links are only the bridges no block gives.
        var given = PartFunctions.Links(part.Functions, id => find(id) ?? BuiltIn.FirstOrDefault(t => t.Id == id)).Select(LinkKey).ToHashSet();
        foreach (var link in part.InternalLinks.Where(l => given.Contains(LinkKey(l))))
        {
            errors.Add(new("PART_LINK_FROM_FUNCTION", $"The link {link.A}-{link.B} ({link.Kind}) is given by a function block of the part; remove it.", $"part:{part.Id}"));
        }

        return errors;
    }

    private static (string, string, InternalLinkKind) LinkKey(InternalLink link)
    {
        var (a, b) = (link.A.ToString(), link.B.ToString());
        return string.CompareOrdinal(a, b) <= 0 ? (a, b, link.Kind) : (b, a, link.Kind);
    }

    private static void CheckValues(Part part, PartFunction function, FunctionDefinition type, IEnumerable<AttributeDef> definitions, List<ValidationError> errors)
    {
        foreach (var (key, value) in function.Values)
        {
            if (!type.Properties.Contains(key))
            {
                errors.Add(new("PART_FUNCTION_VALUE_UNKNOWN", $"Function '{function.Id}' has a value for '{key}', which is not a field of type '{type.Id}'.", $"part:{part.Id}"));
            }
            else if (definitions.FirstOrDefault(d => d.Key == key) is { Kind: AttributeKind.Number }
                && !double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
            {
                errors.Add(new("PART_FUNCTION_VALUE_INVALID", $"Function '{function.Id}' stores '{value}' for '{key}', which is not a number in its base unit.", $"part:{part.Id}"));
            }
        }
    }

    /// <summary>The type a function drawn by <paramref name="symbol"/> has: the symbol's, else a black box.</summary>
    public static FunctionTypeId ForSymbol(LibrarySymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        return symbol.Function ?? BlackBox;
    }

    public static IReadOnlyList<FunctionDefinition> BuiltIn { get; } =
    [
        Dynamic(Splice, "Splice", "Mối nối", 2, shortAll: true) with { Connection = PortKind.Solder },
        Dynamic(GroundPoint, "Ground point", "Điểm nối mát", 1, shortAll: true) with { Connection = PortKind.Stud },
        new()
        {
            // One mated cavity of an inline connector: point 1 on one half, point 2 on the other (EPLAN's plug / socket pin).
            Id = InlineConnector,
            Names = ValueDictionary<string, string>.Empty.SetItem("en", "Inline connector").SetItem("vi", "Giắc nối giữa"),
            Points = ["1", "2"],
            Links = [new FunctionLink("1", "2", InternalLinkKind.Short)],
        },
        Dynamic(BlackBox, "Black box", "Hộp đen", 1, shortAll: false),
    ];

    /// <summary>A function type from the catalog, else the built-in ones; null when neither has it.</summary>
    public static FunctionDefinition? Find(IPartCatalog catalog, FunctionTypeId id)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.FunctionTypes.FirstOrDefault(t => t.Id == id) ?? BuiltIn.FirstOrDefault(t => t.Id == id);
    }

    /// <summary>
    /// CR-54: what a wire lands on at a piece of type <paramref name="id"/> with no part. A project's copy made before the types
    /// said so has nothing: then the catalog's is asked, so an old drawing knows it too.
    /// </summary>
    public static PortKind ConnectionOf(ProjectDocument document, IPartCatalog catalog, FunctionTypeId id)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.LocalFunctionTypes.GetValueOrDefault(id)?.Connection ?? Find(catalog, id)?.Connection ?? PortKind.Connector;
    }

    /// <summary>A function type from the project's copies, else the catalog, else the built-in ones.</summary>
    public static bool TryFind(ProjectDocument document, IPartCatalog catalog, FunctionTypeId id, [NotNullWhen(true)] out FunctionDefinition? type)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        type = document.LocalFunctionTypes.GetValueOrDefault(id) ?? catalog.FunctionTypes.FirstOrDefault(t => t.Id == id) ?? BuiltIn.FirstOrDefault(t => t.Id == id);
        return type is not null;
    }

    /// <summary>
    /// What is wrong with a type: no points, a point named twice, fixed and dynamic at once, a link that does not join two of
    /// its points, a field listed twice.
    /// </summary>
    public static IReadOnlyList<ValidationError> Validate(FunctionDefinition type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var subject = $"function:{type.Id}";
        var errors = new List<ValidationError>();
        if (type.Points.Count == 0 && type.MinPoints is null)
        {
            errors.Add(new("FUNCTION_POINTS_NONE", "A function type needs its connection points, or a least count when it is dynamic.", subject));
        }

        if (type.Points.Count > 0 && type.MinPoints is not null)
        {
            errors.Add(new("FUNCTION_POINTS_FIXED_AND_DYNAMIC", "A function type lists its points or gives a least count, not both.", subject));
        }

        if (type.MinPoints is < 1)
        {
            errors.Add(new("FUNCTION_MIN_POINTS", "A dynamic function type needs at least one point.", subject));
        }

        foreach (var group in type.Points.GroupBy(p => p, StringComparer.Ordinal).Where(g => g.Count() > 1 || g.Key.Length == 0))
        {
            errors.Add(new("FUNCTION_POINT_DUPLICATE", $"Connection point '{group.Key}' is empty or named more than once.", subject));
        }

        foreach (var optional in type.Optional.Where(o => !type.Points.Contains(o)))
        {
            errors.Add(new("FUNCTION_OPTIONAL_UNKNOWN", $"Optional point '{optional}' is not one of the type's points.", subject));
        }

        if (!type.IsDynamic || type.Points.Count > 0)
        {
            foreach (var link in type.Links.Where(l => !type.Points.Contains(l.A) || !type.Points.Contains(l.B) || l.A == l.B))
            {
                errors.Add(new("FUNCTION_LINK_POINT_UNKNOWN", $"Link {link.A}-{link.B} does not join two of the type's points.", subject));
            }
        }

        foreach (var twice in type.Properties.GroupBy(p => p, StringComparer.Ordinal).Where(g => g.Count() > 1 || g.Key.Length == 0))
        {
            errors.Add(new("FUNCTION_PROPERTY_DUPLICATE", $"Field '{twice.Key}' is empty or listed more than once.", subject));
        }

        foreach (var language in type.Names.Keys.Where(k => !(k.Length == 2 && k.All(c => c is >= 'a' and <= 'z'))))
        {
            errors.Add(new("FUNCTION_NAME_LANGUAGE_INVALID", $"'{language}' is not a language code (two lower-case letters, e.g. 'en').", subject));
        }

        return errors;
    }

    private static FunctionDefinition Dynamic(FunctionTypeId id, string english, string vietnamese, int min, bool shortAll) => new()
    {
        Id = id,
        Names = ValueDictionary<string, string>.Empty.SetItem("en", english).SetItem("vi", vietnamese),
        MinPoints = min,
        ShortAll = shortAll,
    };
}

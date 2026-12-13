// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Core.Library;

/// <summary>
/// ADR 0023 §4: which functions a part has - the one place that answers it. A part lists its functions; a part that lists
/// none and is made of one block has that one function (the one-block rule, ADR 0023 §2): its group starts with exactly one
/// block, of fixed points, and the part has as many pins as the block has points. The function's id is the block's name,
/// its points follow the pins in order, its values are the part's values of the block's fields - so a lamp, a fuse or a horn
/// is written as pins and values only. Read a part's functions only here (architecture test).
/// </summary>
public static class PartFunctions
{
    /// <summary>The functions of a library part (the catalog's groups and blocks).</summary>
    public static IReadOnlyList<PartFunction> Of(Part part, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return Of(part, id => ProductGroups.Find(catalog, id), id => FunctionTypes.Find(catalog, id));
    }

    /// <summary>The functions of a part used in <paramref name="document"/> (the project's groups and blocks first).</summary>
    public static IReadOnlyList<PartFunction> Of(ProjectDocument document, IPartCatalog catalog, Part part)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        return Of(part, GroupLookup(document, catalog), BlockLookup(document, catalog));
    }

    /// <summary>The functions of <paramref name="part"/> with the groups and blocks given by the caller.</summary>
    public static IReadOnlyList<PartFunction> Of(Part part, Func<ProductGroupId, ProductGroup?> group, Func<FunctionTypeId, FunctionDefinition?> find)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(find);
        if (part.Functions.Count > 0)
        {
            return part.Functions;
        }

        return OneBlock(part, group, find) is { } only ? [only] : [];
    }

    /// <summary>
    /// The part with its functions stored on it, for an edit of its shape or values: a one-block part's function (which holds
    /// only while the pins match the block) is written out, and the values it took move off the part's own values - each
    /// value is stored once. A part that lists its functions is returned as it is.
    /// </summary>
    public static Part WrittenOut(Part part, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(catalog);
        if (part.Functions.Count > 0 || Of(part, catalog) is not [var only])
        {
            return part;
        }

        return part with { Functions = [only], Properties = part.Properties.RemoveRange(only.Values.Keys) };
    }

    /// <summary>The function <paramref name="id"/> of a part used in <paramref name="document"/>; null when it has none.</summary>
    public static PartFunction? Find(ProjectDocument document, IPartCatalog catalog, Part part, string id) =>
        Of(document, catalog, part).FirstOrDefault(f => f.Id == id);

    /// <summary>
    /// The block a part of <paramref name="groupId"/> starts with when its group (or the nearest parent that names starting
    /// blocks) names exactly one; null otherwise.
    /// </summary>
    public static FunctionTypeId? StartingBlock(ProductGroupId groupId, Func<ProductGroupId, ProductGroup?> group)
    {
        ArgumentNullException.ThrowIfNull(group);
        for (ProductGroupId? at = groupId; at is { } step; at = step.Parent)
        {
            if (group(step) is { Functions.Count: > 0 } found)
            {
                return found.Functions.Count == 1 ? found.Functions[0] : null;
            }
        }

        return null;
    }

    /// <summary>
    /// ADR 0023 §3, §8: the links the blocks of <paramref name="functions"/> give, through their points (a coil's A1-A2, a
    /// contact's 11-14). A link whose two points are not both given is left out; a block that is not found gives none. The
    /// functions of one block that shorts all its points (the connections of a ground point drawn in several places) are
    /// shorted to each other: one node.
    /// </summary>
    public static IEnumerable<InternalLink> Links(IEnumerable<PartFunction> functions, Func<FunctionTypeId, FunctionDefinition?> find)
    {
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentNullException.ThrowIfNull(find);
        var firstOfType = new Dictionary<FunctionTypeId, LocalPinRef>();
        foreach (var function in functions)
        {
            if (find(function.Type) is not { } block)
            {
                continue;
            }

            var points = block.IsDynamic ? [.. function.Points.Keys.Order(DynamicOrder.Instance)] : block.Points.Where(function.Points.ContainsKey).ToList();
            foreach (var link in block.LinksFor(points))
            {
                yield return new InternalLink(function.Points[link.A], function.Points[link.B], link.Kind);
            }

            if (block.ShortAll && points.Count > 0)
            {
                var first = function.Points[points[0]];
                if (!firstOfType.TryAdd(block.Id, first))
                {
                    yield return new InternalLink(firstOfType[block.Id], first, InternalLinkKind.Short);
                }
            }
        }
    }

    /// <summary>Dynamic point names in number order (2 before 10), others after them by text.</summary>
    internal sealed class DynamicOrder : IComparer<string>
    {
        public static DynamicOrder Instance { get; } = new();

        public int Compare(string? x, string? y)
        {
            var a = int.TryParse(x, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var i);
            var b = int.TryParse(y, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var j);
            return a && b ? i.CompareTo(j) : a ? -1 : b ? 1 : string.CompareOrdinal(x, y);
        }
    }

    /// <summary>A group lookup over the project's copies, then the catalog.</summary>
    public static Func<ProductGroupId, ProductGroup?> GroupLookup(ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        return id => document.LocalProductGroups.GetValueOrDefault(id) ?? ProductGroups.Find(catalog, id);
    }

    /// <summary>A block lookup over the project's copies, then the catalog, then the built-in blocks.</summary>
    public static Func<FunctionTypeId, FunctionDefinition?> BlockLookup(ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        return id => FunctionTypes.TryFind(document, catalog, id, out var type) ? type : null;
    }

    private static PartFunction? OneBlock(Part part, Func<ProductGroupId, ProductGroup?> group, Func<FunctionTypeId, FunctionDefinition?> find)
    {
        if (StartingBlock(part.Group, group) is not { } id || find(id) is not { IsDynamic: false } block)
        {
            return null;
        }

        var pins = PartPins.Fixed(part).Select(p => p.Pin).ToList();
        if (pins.Count != block.Points.Count)
        {
            return null;
        }

        return new PartFunction
        {
            Id = id.Id,
            Type = id,
            Points = ValueDictionary.Create(block.Points.Select((point, i) => new KeyValuePair<string, LocalPinRef>(point, pins[i]))),
            Values = ValueDictionary.Create(part.Properties.Where(e => block.Properties.Contains(e.Key))),
        };
    }
}
